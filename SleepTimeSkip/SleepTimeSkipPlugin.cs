using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace SleepTimeSkip
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class SleepTimeSkipPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.wwwubster.sleeptimeskip";
        public const string PluginName = "Sleep Time Skip & Majority Sleep (Server-Side)";
        public const string PluginVersion = "1.0.12";

        internal static ManualLogSource Log;

        // 1. Sleep Time Skip
        internal static ConfigEntry<float> SleepTimeMultiplier;
        internal static ConfigEntry<bool> AffectFermentersAndSmelters;
        internal static ConfigEntry<bool> AffectBeesAndSap;
        internal static ConfigEntry<bool> AffectPlants;
        internal static ConfigEntry<bool> AffectPickables;
        internal static ConfigEntry<bool> AffectBreedingAndEggs;
        internal static ConfigEntry<bool> AffectTaming;

        // 2. Partial / Majority Sleep
        internal static ConfigEntry<bool> EnablePartialSleep;
        internal static ConfigEntry<float> RequiredSleepPercentage;
        internal static ConfigEntry<float> SleepCountdownSeconds;
        internal static ConfigEntry<bool> BroadcastSleepMessages;

        // 3. Server Tree Regrowth
        internal static ConfigEntry<bool> EnableTreeRegrowth;
        internal static ConfigEntry<float> SaplingReplantDelaySeconds;
        internal static ConfigEntry<float> RegrowMinutesWithoutSapling;
        internal static ConfigEntry<float> ReplantChance;
        internal static ConfigEntry<bool> SkipInsidePlayerBase;
        internal static ConfigEntry<float> BaseProtectionRadius;
        internal static ConfigEntry<bool> EnableStumpsWithoutSaplings;

        private Harmony _harmony;
        private float _regrowthTickTimer;

        private void Awake()
        {
            Log = Logger;

            SleepTimeMultiplier = Config.Bind(
                "TimeSkip",
                "SleepTimeMultiplier",
                1.0f,
                "Effective time multiplier during sleep (1.0 = exact 1:1 in-game time elapsed overnight, ~900s; >1.0 speeds up timers further)."
            );

            AffectFermentersAndSmelters = Config.Bind("Categories", "AffectFermentersAndSmelters", true, "Advance Fermenter and Smelter timers on sleep.");
            AffectBeesAndSap = Config.Bind("Categories", "AffectBeesAndSap", true, "Advance Beehive and Sap Collector timers on sleep.");
            AffectPlants = Config.Bind("Categories", "AffectPlants", true, "Advance planted crops and saplings on sleep.");
            AffectPickables = Config.Bind("Categories", "AffectPickables", true, "Advance pickable respawn timers on sleep.");
            AffectBreedingAndEggs = Config.Bind("Categories", "AffectBreedingAndEggs", true, "Advance pregnancy, egg hatching, and baby growth timers on sleep.");
            AffectTaming = Config.Bind("Categories", "AffectTaming", true, "Advance taming timers on sleep.");

            EnablePartialSleep = Config.Bind(
                "MajoritySleep",
                "EnablePartialSleep",
                true,
                "Allow skipping night when at least RequiredSleepPercentage of online players are in bed."
            );

            RequiredSleepPercentage = Config.Bind(
                "MajoritySleep",
                "RequiredSleepPercentage",
                0.5f,
                "Fraction of online players required in bed to skip night (e.g. 0.5 = 50% rounded up)."
            );

            SleepCountdownSeconds = Config.Bind(
                "MajoritySleep",
                "SleepCountdownSeconds",
                5.0f,
                "Grace countdown (seconds) before skipping night when only part of the server is in bed."
            );

            BroadcastSleepMessages = Config.Bind(
                "MajoritySleep",
                "BroadcastSleepMessages",
                true,
                "Broadcast sleep count and countdown messages to players."
            );

            _harmony = new Harmony(PluginGuid);
            EnableTreeRegrowth = Config.Bind("TreeRegrowth", "Enabled", true, "Enable 100% server-side tree regrowth when tree stumps are cleared.");
            SaplingReplantDelaySeconds = Config.Bind("TreeRegrowth", "SaplingReplantDelaySeconds", 5.0f, "Delay (real seconds) after a stump is cleared before planting its vanilla sapling.");
            ReplantChance = Config.Bind("TreeRegrowth", "ReplantChance", 1.0f, "Probability (0.0 to 1.0) that a cleared stump schedules regrowth.");
            EnableStumpsWithoutSaplings = Config.Bind("TreeRegrowth", "EnableStumpsWithoutSaplings", true, "Allow stumps whose tree types have no vanilla sapling prefab to regrow on an in-game timer using 100% vanilla tree prefabs.");
            RegrowMinutesWithoutSapling = Config.Bind("TreeRegrowth", "RegrowMinutesWithoutSapling", 50.0f, "In-game minutes (ZNet world clock; advances overnight during sleep) before a sapling-less stump regrows its vanilla tree.");
            SkipInsidePlayerBase = Config.Bind("TreeRegrowth", "SkipInsidePlayerBase", true, "Do not replant or regrow trees inside player base protection areas (workbenches, campfires, wards, portals).");
            BaseProtectionRadius = Config.Bind("TreeRegrowth", "BaseProtectionRadius", 20.0f, "Protection radius (m) around player-base pieces where automatic tree regrowth is suppressed.");

            _harmony.PatchAll(typeof(SleepPatches));
            _harmony.PatchAll(typeof(RegrowthPatches));

            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded (runs server-side only; clients do not need this mod).");
        }

        private void Update()
        {
            if (!EnableTreeRegrowth.Value || ZNet.instance == null || !ZNet.instance.IsServer())
                return;

            _regrowthTickTimer += Time.unscaledDeltaTime;
            if (_regrowthTickTimer >= 1.0f)
            {
                _regrowthTickTimer = 0f;
                RegrowthManager.ProcessPending();
            }
        }

        private void OnDestroy()
        {
            RegrowthManager.SavePendingIfDirty();
            _harmony?.UnpatchSelf();
        }
    }

    internal static class SleepPatches
    {
        private static readonly FieldInfo GameSleepingField = AccessTools.Field(typeof(Game), "m_sleeping");
        private static readonly FieldInfo ZdoObjectsField = AccessTools.Field(typeof(ZDOMan), "m_objectsByID");

        private static bool _wasSleeping;
        private static double _sleepStartNetTime;
        private static int _lastSleepingCount = -1;
        private static int _lastTotalCount = -1;
        private static float _partialSleepTimer = -1f;
        private static bool _announcedCountdown;

        [HarmonyPatch(typeof(Game), "EverybodyIsTryingToSleep")]
        [HarmonyPrefix]
        private static bool EverybodyIsTryingToSleepPrefix(ref bool __result)
        {
            if (!SleepTimeSkipPlugin.EnablePartialSleep.Value)
                return true;

            if (ZNet.instance == null || !ZNet.instance.IsServer())
                return true;

            List<ZDO> charZdos = ZNet.instance.GetAllCharacterZDOS();
            if (charZdos == null || charZdos.Count == 0)
            {
                ResetPartialSleep();
                __result = false;
                return false;
            }

            int total = charZdos.Count;
            int sleeping = 0;
            foreach (ZDO zdo in charZdos)
            {
                if (zdo != null && zdo.GetBool(ZDOVars.s_inBed, false))
                    sleeping++;
            }

            if (sleeping == total)
            {
                ResetPartialSleep();
                __result = true;
                return false;
            }

            int required = Mathf.Clamp(
                Mathf.CeilToInt(total * Mathf.Clamp(SleepTimeSkipPlugin.RequiredSleepPercentage.Value, 0.01f, 1.0f)),
                1,
                total
            );

            if (sleeping < required)
            {
                if (sleeping > 0 && (sleeping != _lastSleepingCount || total != _lastTotalCount))
                {
                    Broadcast($"Sleep vote: {sleeping}/{total} in bed (need {required})");
                }
                _lastSleepingCount = sleeping;
                _lastTotalCount = total;
                _partialSleepTimer = -1f;
                _announcedCountdown = false;
                __result = false;
                return false;
            }

            // Threshold met! Keep returning true while sleeping or once countdown hits 0.
            bool currentlySleeping = GameSleepingField != null && Game.instance != null && (bool)GameSleepingField.GetValue(Game.instance);
            if (currentlySleeping || _partialSleepTimer == 0f)
            {
                _lastSleepingCount = sleeping;
                _lastTotalCount = total;
                __result = true;
                return false;
            }

            if (_partialSleepTimer < 0f)
            {
                _partialSleepTimer = Mathf.Max(0f, SleepTimeSkipPlugin.SleepCountdownSeconds.Value);
                _announcedCountdown = false;
            }
            else
            {
                _partialSleepTimer = Mathf.Max(0f, _partialSleepTimer - Time.deltaTime);
            }

            if (!_announcedCountdown && _partialSleepTimer > 0.5f)
            {
                _announcedCountdown = true;
                Broadcast($"{sleeping}/{total} players in bed — skipping night in {Mathf.CeilToInt(_partialSleepTimer)}s...");
            }

            _lastSleepingCount = sleeping;
            _lastTotalCount = total;

            if (_partialSleepTimer <= 0f)
            {
                _partialSleepTimer = 0f;
                __result = true;
                return false;
            }

            __result = false;
            return false;
        }

        private static void ResetPartialSleep()
        {
            _lastSleepingCount = -1;
            _lastTotalCount = -1;
            _partialSleepTimer = -1f;
            _announcedCountdown = false;
        }

        private static void Broadcast(string msg)
        {
            if (!SleepTimeSkipPlugin.BroadcastSleepMessages.Value || ZRoutedRpc.instance == null)
                return;

            ZRoutedRpc.instance.InvokeRoutedRPC(
                ZRoutedRpc.Everybody,
                "ShowMessage",
                (int)MessageHud.MessageType.TopLeft,
                msg
            );
        }

        [HarmonyPatch(typeof(Game), "UpdateSleeping")]
        [HarmonyPrefix]
        private static void UpdateSleepingPrefix(Game __instance)
        {
            if (ZNet.instance == null || !ZNet.instance.IsServer() || GameSleepingField == null)
                return;

            bool isSleeping = (bool)GameSleepingField.GetValue(__instance);
            if (isSleeping && !_wasSleeping)
            {
                _wasSleeping = true;
                _sleepStartNetTime = ZNet.instance.GetTimeSeconds();
            }
        }

        [HarmonyPatch(typeof(Game), "UpdateSleeping")]
        [HarmonyPostfix]
        private static void UpdateSleepingPostfix(Game __instance)
        {
            if (ZNet.instance == null || !ZNet.instance.IsServer() || GameSleepingField == null)
                return;

            bool isSleeping = (bool)GameSleepingField.GetValue(__instance);
            if (!isSleeping && _wasSleeping)
            {
                _wasSleeping = false;
                ResetPartialSleep();
                double sleptSeconds = Math.Max(0.0, ZNet.instance.GetTimeSeconds() - _sleepStartNetTime);
                float mult = Mathf.Max(1.0f, SleepTimeSkipPlugin.SleepTimeMultiplier.Value);
                if (sleptSeconds > 1.0)
                {
                    double extraSeconds = sleptSeconds * (mult - 1.0f);
                    double tameSeconds = sleptSeconds * mult;
                    AdvanceAllWorldTimers(extraSeconds, tameSeconds);
                    if (extraSeconds > 0.0)
                        RegrowthManager.AdvancePendingBySeconds(extraSeconds);
                }
            }
        }

        private static void AdvanceAllWorldTimers(double extraSeconds, double tameSeconds)
        {
            if (ZDOMan.instance == null || ZdoObjectsField == null)
                return;

            if (ZdoObjectsField.GetValue(ZDOMan.instance) is not Dictionary<ZDOID, ZDO> zdoMap)
                return;

            long extraTicks = TimeSpan.FromSeconds(extraSeconds).Ticks;
            float extraSecF = (float)extraSeconds;
            float tameSecF = (float)tameSeconds;

            bool doStart = extraTicks > 0 && SleepTimeSkipPlugin.AffectFermentersAndSmelters.Value;
            bool doBees = extraTicks > 0 && SleepTimeSkipPlugin.AffectBeesAndSap.Value;
            bool doPlants = extraTicks > 0 && SleepTimeSkipPlugin.AffectPlants.Value;
            bool doPickables = extraTicks > 0 && SleepTimeSkipPlugin.AffectPickables.Value;
            bool doBreed = extraTicks > 0 && SleepTimeSkipPlugin.AffectBreedingAndEggs.Value;
            bool doTame = tameSecF > 0f && SleepTimeSkipPlugin.AffectTaming.Value;

            foreach (ZDO zdo in zdoMap.Values)
            {
                if (zdo == null || !zdo.IsValid())
                    continue;

                if (doStart) RewindLong(zdo, ZDOVars.s_startTime, extraTicks);
                if (doBees) RewindLong(zdo, ZDOVars.s_lastTime, extraTicks);
                if (doPlants) RewindLong(zdo, ZDOVars.s_plantTime, extraTicks);
                if (doPickables) RewindLong(zdo, ZDOVars.s_pickedTime, extraTicks);

                if (doBreed)
                {
                    RewindLong(zdo, ZDOVars.s_pregnant, extraTicks);
                    RewindLong(zdo, ZDOVars.s_spawnTime, extraTicks);
                    RewindFloat(zdo, ZDOVars.s_growStart, extraSecF);
                }

                if (doTame)
                {
                    float tameLeft = zdo.GetFloat(ZDOVars.s_tameTimeLeft, -1f);
                    if (tameLeft > 0f)
                        zdo.Set(ZDOVars.s_tameTimeLeft, Math.Max(0.01f, tameLeft - tameSecF));
                }
            }
        }

        private static void RewindLong(ZDO zdo, int key, long extraTicks)
        {
            long val = zdo.GetLong(key, 0L);
            if (val > 0L)
                zdo.Set(key, Math.Max(1L, val - extraTicks));
        }

        private static void RewindFloat(ZDO zdo, int key, float extraSec)
        {
            float val = zdo.GetFloat(key, 0f);
            if (val > 0f)
                zdo.Set(key, Math.Max(1f, val - extraSec));
        }
    }

    internal sealed class StumpRule
    {
        public string StumpName;
        public bool IsPlantSapling;
        public List<string> TargetPrefabNames = new();
    }

    internal sealed class PendingRegrowth
    {
        public string PrefabName;
        public Vector3 Position;
        public float RotY;
        public int SectorIndex;
        public bool IsPlantSapling;
        public double DueWorldTimeSeconds;
        public float DueRealtime;
        public bool UseWorldClock;
    }

    internal static class RegrowthManager
    {
        private static readonly FieldInfo ObjectsBySectorField = AccessTools.Field(typeof(ZDOMan), "m_objectsBySector");

        internal static readonly Dictionary<int, StumpRule> StumpRules = new();
        internal static readonly HashSet<int> LiveTreeHashes = new();
        internal static readonly HashSet<int> PlayerBasePieceHashes = new();

        private static readonly List<PendingRegrowth> Pending = new();
        private static bool _dirty;
        private static string _loadedWorldName;

        private static readonly (string Stump, string Sapling)[] ExplicitSaplingFallbacks =
        {
            ("Beech_Stub", "Beech_Sapling"),
            ("Beech1_Stub", "Beech_Sapling"),
            ("FirTree_Stub", "FirTree_Sapling"),
            ("Pinetree_01_Stub", "PineTree_Sapling"),
            ("BirchStub", "Birch_Sapling"),
            ("Birch_stub", "Birch_Sapling"),
            ("OakStub", "Oak_Sapling"),
            ("Oak_stub", "Oak_Sapling")
        };

        public static void BuildRulesFromZNetScene(ZNetScene scene)
        {
            StumpRules.Clear();
            LiveTreeHashes.Clear();
            PlayerBasePieceHashes.Clear();

            if (scene == null || scene.m_prefabs == null)
                return;

            var byNameCI = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
            foreach (GameObject p in scene.m_prefabs)
            {
                if (p == null) continue;
                byNameCI[p.name] = p;

                if (p.GetComponent<TreeBase>() != null)
                    LiveTreeHashes.Add(p.name.GetStableHashCode());

                foreach (EffectArea ea in p.GetComponentsInChildren<EffectArea>(true))
                {
                    if (ea != null && (ea.m_type & EffectArea.Type.PlayerBase) != 0)
                    {
                        PlayerBasePieceHashes.Add(p.name.GetStableHashCode());
                        break;
                    }
                }
            }

            foreach (GameObject p in scene.m_prefabs)
            {
                if (p == null) continue;
                Plant plant = p.GetComponent<Plant>();
                if (plant == null || plant.m_grownPrefabs == null) continue;

                foreach (GameObject grown in plant.m_grownPrefabs)
                {
                    if (grown == null) continue;
                    TreeBase tb = grown.GetComponent<TreeBase>();
                    if (tb == null || tb.m_stubPrefab == null) continue;

                    RegisterSaplingRule(tb.m_stubPrefab.name, p.name);
                }
            }

            foreach (var (stumpKey, saplingKey) in ExplicitSaplingFallbacks)
            {
                if (byNameCI.TryGetValue(stumpKey, out GameObject stumpPrefab) &&
                    byNameCI.TryGetValue(saplingKey, out GameObject saplingPrefab) &&
                    stumpPrefab.GetComponent<TreeBase>() == null)
                {
                    RegisterSaplingRule(stumpPrefab.name, saplingPrefab.name);
                }
            }

            var saplinglessMap = new Dictionary<int, StumpRule>();
            foreach (GameObject p in scene.m_prefabs)
            {
                if (p == null) continue;
                TreeBase tb = p.GetComponent<TreeBase>();
                if (tb == null || tb.m_stubPrefab == null) continue;

                string stubName = tb.m_stubPrefab.name;
                int stubHash = stubName.GetStableHashCode();

                if (StumpRules.ContainsKey(stubHash) || LiveTreeHashes.Contains(stubHash))
                    continue;

                if (!saplinglessMap.TryGetValue(stubHash, out StumpRule rule))
                {
                    rule = new StumpRule { StumpName = stubName, IsPlantSapling = false };
                    saplinglessMap[stubHash] = rule;
                }

                if (!rule.TargetPrefabNames.Contains(p.name))
                    rule.TargetPrefabNames.Add(p.name);
            }

            foreach (var kvp in saplinglessMap)
            {
                if (kvp.Value.TargetPrefabNames.Count > 0)
                    StumpRules[kvp.Key] = kvp.Value;
            }
        }

        private static void RegisterSaplingRule(string exactStumpName, string exactSaplingName)
        {
            int stubHash = exactStumpName.GetStableHashCode();
            if (LiveTreeHashes.Contains(stubHash))
                return;

            if (!StumpRules.TryGetValue(stubHash, out StumpRule rule) || !rule.IsPlantSapling)
            {
                rule = new StumpRule { StumpName = exactStumpName, IsPlantSapling = true };
                StumpRules[stubHash] = rule;
            }

            if (!rule.TargetPrefabNames.Contains(exactSaplingName))
                rule.TargetPrefabNames.Add(exactSaplingName);
        }

        public static void OnZdoDestroying(ZDO zdo)
        {
            if (!SleepTimeSkipPlugin.EnableTreeRegrowth.Value || zdo == null)
                return;

            int prefabHash = zdo.GetPrefab();
            if (LiveTreeHashes.Contains(prefabHash))
                return;

            if (!StumpRules.TryGetValue(prefabHash, out StumpRule rule) || rule.TargetPrefabNames.Count == 0)
                return;

            if (!rule.IsPlantSapling && !SleepTimeSkipPlugin.EnableStumpsWithoutSaplings.Value)
                return;

            float chance = Mathf.Clamp01(SleepTimeSkipPlugin.ReplantChance.Value);
            if (chance <= 0f || (chance < 1f && UnityEngine.Random.value > chance))
                return;

            Vector3 pos = zdo.GetPosition();
            ZoneSystem.SectorIndex si = zdo.GetSectorIndex();
            int sectorIndex = si.Sector < int.MaxValue ? (int)si.Sector : -1;
            if (IsNearPlayerBase(pos, sectorIndex))
                return;

            EnsureWorldLoaded();

            string chosenPrefab = rule.TargetPrefabNames[UnityEngine.Random.Range(0, rule.TargetPrefabNames.Count)];
            float rotY = UnityEngine.Random.Range(0f, 360f);

            if (rule.IsPlantSapling)
            {
                float delay = Mathf.Max(0.2f, SleepTimeSkipPlugin.SaplingReplantDelaySeconds.Value);
                Pending.Add(new PendingRegrowth
                {
                    PrefabName = chosenPrefab,
                    Position = pos,
                    RotY = rotY,
                    SectorIndex = sectorIndex,
                    IsPlantSapling = true,
                    UseWorldClock = false,
                    DueRealtime = Time.realtimeSinceStartup + delay,
                    DueWorldTimeSeconds = (ZNet.instance != null ? ZNet.instance.GetTimeSeconds() : 0.0) + delay
                });
            }
            else
            {
                double regrowSec = Math.Max(5.0, SleepTimeSkipPlugin.RegrowMinutesWithoutSapling.Value * 60.0);
                double nowWorld = ZNet.instance != null ? ZNet.instance.GetTimeSeconds() : 0.0;
                Pending.Add(new PendingRegrowth
                {
                    PrefabName = chosenPrefab,
                    Position = pos,
                    RotY = rotY,
                    SectorIndex = sectorIndex,
                    IsPlantSapling = false,
                    UseWorldClock = true,
                    DueWorldTimeSeconds = nowWorld + regrowSec,
                    DueRealtime = 0f
                });
                _dirty = true;
            }
        }

        public static void AdvancePendingBySeconds(double extraSeconds)
        {
            if (extraSeconds <= 0.0 || Pending.Count == 0)
                return;
            for (int i = 0; i < Pending.Count; i++)
            {
                if (Pending[i].UseWorldClock)
                {
                    Pending[i].DueWorldTimeSeconds -= extraSeconds;
                    _dirty = true;
                }
            }
            SavePendingIfDirty();
        }

        public static void ProcessPending()
        {
            if (ZNet.instance == null || !ZNet.instance.IsServer() || ZNetScene.instance == null || ZDOMan.instance == null)
                return;

            EnsureWorldLoaded();
            if (Pending.Count == 0)
                return;

            double nowWorld = ZNet.instance.GetTimeSeconds();
            float nowReal = Time.realtimeSinceStartup;

            for (int i = Pending.Count - 1; i >= 0; i--)
            {
                PendingRegrowth item = Pending[i];
                bool due = item.UseWorldClock
                    ? (nowWorld >= item.DueWorldTimeSeconds)
                    : (nowReal >= item.DueRealtime || (item.DueRealtime <= 0f && nowWorld >= item.DueWorldTimeSeconds));

                if (!due)
                    continue;

                Pending.RemoveAt(i);
                if (item.UseWorldClock)
                    _dirty = true;

                if (IsNearPlayerBase(item.Position, item.SectorIndex))
                    continue;

                SpawnVanillaPrefabServerSide(item.PrefabName, item.Position, Quaternion.Euler(0f, item.RotY, 0f), item.IsPlantSapling);
            }

            SavePendingIfDirty();
        }

        public static bool SpawnVanillaPrefabServerSide(string prefabName, Vector3 pos, Quaternion rot, bool isPlantSapling)
        {
            if (ZNetScene.instance == null || ZDOMan.instance == null)
                return false;

            GameObject prefab = ZNetScene.instance.GetPrefab(prefabName);
            if (prefab == null)
                return false;

            bool zoneLoaded = ZoneSystem.instance != null && ZoneSystem.instance.IsZoneLoaded(pos);
            if (zoneLoaded)
            {
                GameObject go = UnityEngine.Object.Instantiate(prefab, pos, rot);
                if (go == null)
                    return false;

                if (!isPlantSapling)
                {
                    ZNetView nv = go.GetComponent<ZNetView>();
                    nv?.SetLocalScale(Vector3.one * UnityEngine.Random.Range(0.9f, 1.1f));
                    go.GetComponent<TreeBase>()?.Grow();
                }
                return true;
            }

            int hash = prefab.name.GetStableHashCode();
            ZNetView prefabNv = prefab.GetComponent<ZNetView>();
            ZDO zdo = ZDOMan.instance.CreateNewZDO(pos, hash);
            if (zdo == null)
                return false;

            zdo.Persistent = prefabNv == null || prefabNv.m_persistent;
            zdo.Type = prefabNv != null ? prefabNv.m_type : ZDO.ObjectType.Default;
            zdo.Distant = prefabNv != null && prefabNv.m_distant;
            zdo.SetPrefab(hash);
            zdo.SetRotation(rot);
            if (isPlantSapling)
                zdo.Set(ZDOVars.s_plantTime, ZNet.instance.GetTime().Ticks);

            return true;
        }

        public static bool IsNearPlayerBase(Vector3 pos, int sectorIndex)
        {
            if (!SleepTimeSkipPlugin.SkipInsidePlayerBase.Value)
                return false;

            float radius = Mathf.Max(1f, SleepTimeSkipPlugin.BaseProtectionRadius.Value);
            if (ZoneSystem.instance != null && ZoneSystem.instance.IsZoneLoaded(pos))
            {
                if (EffectArea.IsPointInsideArea(pos, EffectArea.Type.PlayerBase, 0f))
                    return true;
            }

            if (ZDOMan.instance != null && sectorIndex >= 0 && PlayerBasePieceHashes.Count > 0 &&
                ObjectsBySectorField?.GetValue(ZDOMan.instance) is List<ZDO>[] sectors &&
                sectorIndex < sectors.Length)
            {
                List<ZDO> list = sectors[sectorIndex];
                if (list != null)
                {
                    float rSq = radius * radius;
                    for (int i = 0; i < list.Count; i++)
                    {
                        ZDO z = list[i];
                        if (z != null && PlayerBasePieceHashes.Contains(z.GetPrefab()) &&
                            (z.GetPosition() - pos).sqrMagnitude <= rSq)
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        private static string GetSaveFilePath(string worldName)
        {
            string safe = string.IsNullOrEmpty(worldName) ? "default" : worldName;
            foreach (char c in Path.GetInvalidFileNameChars())
                safe = safe.Replace(c, '_');
            return Path.Combine(Paths.ConfigPath, $"ServerTreeRegrowth_{safe}.dat");
        }

        private static void EnsureWorldLoaded()
        {
            string worldName = ZNet.instance != null ? ZNet.instance.GetWorldName() : null;
            if (string.IsNullOrEmpty(worldName) || string.Equals(_loadedWorldName, worldName, StringComparison.Ordinal))
                return;

            _loadedWorldName = worldName;
            Pending.Clear();
            _dirty = false;

            string path = GetSaveFilePath(worldName);
            if (!File.Exists(path))
                return;

            try
            {
                foreach (string line in File.ReadAllLines(path))
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    string[] parts = line.Split('|');
                    if (parts.Length < 7) continue;

                    if (float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float x) &&
                        float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float y) &&
                        float.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float z) &&
                        float.TryParse(parts[4], NumberStyles.Float, CultureInfo.InvariantCulture, out float rotY) &&
                        double.TryParse(parts[5], NumberStyles.Float, CultureInfo.InvariantCulture, out double dueWorld) &&
                        bool.TryParse(parts[6], out bool isPlant))
                    {
                        int sectorIdx = parts.Length >= 8 && int.TryParse(parts[7], out int sIdx) ? sIdx : -1;
                        Pending.Add(new PendingRegrowth
                        {
                            PrefabName = parts[0],
                            Position = new Vector3(x, y, z),
                            RotY = rotY,
                            SectorIndex = sectorIdx,
                            IsPlantSapling = isPlant,
                            UseWorldClock = true,
                            DueWorldTimeSeconds = dueWorld,
                            DueRealtime = 0f
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                SleepTimeSkipPlugin.Log?.LogWarning($"Failed reading pending regrowth file: {ex.Message}");
            }
        }

        public static void SavePendingIfDirty(bool force = false)
        {
            if ((!_dirty && !force) || string.IsNullOrEmpty(_loadedWorldName))
                return;

            _dirty = false;
            string path = GetSaveFilePath(_loadedWorldName);
            try
            {
                var lines = new List<string>(Pending.Count);
                foreach (PendingRegrowth p in Pending)
                {
                    lines.Add(string.Format(
                        CultureInfo.InvariantCulture,
                        "{0}|{1:R}|{2:R}|{3:R}|{4:R}|{5:R}|{6}|{7}",
                        p.PrefabName, p.Position.x, p.Position.y, p.Position.z,
                        p.RotY, p.DueWorldTimeSeconds, p.IsPlantSapling, p.SectorIndex
                    ));
                }
                File.WriteAllLines(path, lines);
            }
            catch (Exception ex)
            {
                SleepTimeSkipPlugin.Log?.LogWarning($"Failed saving pending regrowth file: {ex.Message}");
            }
        }

        internal static void ClearPendingForTesting()
        {
            Pending.Clear();
            _dirty = false;
        }

        internal static int GetPendingCount() => Pending.Count;
    }

    internal static class RegrowthPatches
    {
        [HarmonyPatch(typeof(ZNetScene), "Awake")]
        [HarmonyPostfix]
        private static void ZNetSceneAwakePostfix(ZNetScene __instance)
        {
            RegrowthManager.BuildRulesFromZNetScene(__instance);
        }

        [HarmonyPatch(typeof(ZDOMan), "HandleDestroyedZDO")]
        [HarmonyPrefix]
        private static void HandleDestroyedZdoPrefix(ZDOMan __instance, ZDOID uid)
        {
            if (__instance == null || ZNet.instance == null || !ZNet.instance.IsServer())
                return;

            if (Game.instance != null && Game.instance.IsShuttingDown())
                return;

            ZDO zdo = __instance.GetZDO(uid);
            if (zdo != null)
                RegrowthManager.OnZdoDestroying(zdo);
        }

        [HarmonyPatch(typeof(ZNet), "SaveWorld")]
        [HarmonyPostfix]
        private static void SaveWorldPostfix()
        {
            if (ZNet.instance != null && ZNet.instance.IsServer())
                RegrowthManager.SavePendingIfDirty(force: true);
        }
    }
}
