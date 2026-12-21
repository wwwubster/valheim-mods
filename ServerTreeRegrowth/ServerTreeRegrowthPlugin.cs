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

namespace ServerTreeRegrowth
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class ServerTreeRegrowthPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.wwwubster.servertreeregrowth";
        public const string PluginName = "Server Tree Regrowth (Server-Side)";
        public const string PluginVersion = "1.0.4";

        internal static ManualLogSource Log;

        internal static ConfigEntry<bool> ModEnabled;
        internal static ConfigEntry<bool> AutoRemoveStump;
        internal static ConfigEntry<float> AutoRemoveStumpDelaySeconds;
        internal static ConfigEntry<float> SaplingReplantDelaySeconds;
        internal static ConfigEntry<float> RegrowMinutesWithoutSapling;
        internal static ConfigEntry<float> ReplantChance;
        internal static ConfigEntry<bool> SkipInsidePlayerBase;
        internal static ConfigEntry<float> BaseProtectionRadius;
        internal static ConfigEntry<bool> EnableStumpsWithoutSaplings;

        private Harmony _harmony;
        private float _tickTimer;

        private void Awake()
        {
            Log = Logger;

            ModEnabled = Config.Bind(
                "1_General",
                "Enabled",
                true,
                "Enable 100% server-side tree regrowth when tree stumps are cleared."
            );

            AutoRemoveStump = Config.Bind(
                "1_General",
                "AutoRemoveStump",
                true,
                "Automatically remove the leftover tree stump shortly after a tree is knocked down and schedule regrowth."
            );

            AutoRemoveStumpDelaySeconds = Config.Bind(
                "1_General",
                "AutoRemoveStumpDelaySeconds",
                1.5f,
                "Delay (real seconds) after a tree is knocked down before auto-removing its stump."
            );

            SaplingReplantDelaySeconds = Config.Bind(
                "1_General",
                "SaplingReplantDelaySeconds",
                2.5f,
                "Delay (real seconds) after a tree is knocked down (or stump cleared) before planting its vanilla sapling."
            );

            ReplantChance = Config.Bind(
                "1_General",
                "ReplantChance",
                1.0f,
                "Probability (0.0 to 1.0) that a cleared stump schedules regrowth."
            );

            EnableStumpsWithoutSaplings = Config.Bind(
                "2_TimedRegrowth",
                "EnableStumpsWithoutSaplings",
                true,
                "Allow stumps whose tree types have no vanilla sapling prefab to regrow on an in-game timer using 100% vanilla tree prefabs."
            );

            RegrowMinutesWithoutSapling = Config.Bind(
                "2_TimedRegrowth",
                "RegrowMinutesWithoutSapling",
                50.0f,
                "In-game minutes (ZNet world clock; advances overnight during sleep) before a sapling-less stump regrows its vanilla tree."
            );

            SkipInsidePlayerBase = Config.Bind(
                "3_BaseProtection",
                "SkipInsidePlayerBase",
                true,
                "Do not replant or regrow trees inside player base protection areas (workbenches, campfires, wards, portals)."
            );

            BaseProtectionRadius = Config.Bind(
                "3_BaseProtection",
                "BaseProtectionRadius",
                20.0f,
                "Protection radius (m) around player-base pieces where automatic tree regrowth is suppressed."
            );

            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll(typeof(RegrowthPatches));

            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded (runs server-side only; clients do not need this mod).");
        }

        private void Update()
        {
            if (!ModEnabled.Value || ZNet.instance == null || !ZNet.instance.IsServer())
                return;

            _tickTimer += Time.unscaledDeltaTime;
            if (_tickTimer >= 0.25f)
            {
                _tickTimer = 0f;
                RegrowthManager.ProcessPending();
            }
        }

        private void OnDestroy()
        {
            RegrowthManager.SavePendingIfDirty();
            _harmony?.UnpatchSelf();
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

    internal sealed class PendingStumpRemoval
    {
        public int StumpHash;
        public Vector3 Position;
        public int SectorIndex;
        public float DueRealtime;
        public float ExpiresRealtime;
    }

    internal static class RegrowthManager
    {
        private static readonly FieldInfo ObjectsBySectorField = AccessTools.Field(typeof(ZDOMan), "m_objectsBySector");

        // Stump prefab hash -> rule, and live TreeBase hash -> its stump prefab hash
        internal static readonly Dictionary<int, StumpRule> StumpRules = new();
        internal static readonly Dictionary<int, int> TreeToStumpHash = new();
        internal static readonly HashSet<int> LiveTreeHashes = new();
        internal static readonly HashSet<int> PlayerBasePieceHashes = new();

        private static readonly List<PendingRegrowth> Pending = new();
        private static readonly List<PendingStumpRemoval> PendingStumps = new();
        private static readonly HashSet<ZDOID> AutoRemovedStumpIds = new();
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
            TreeToStumpHash.Clear();
            LiveTreeHashes.Clear();
            PlayerBasePieceHashes.Clear();

            if (scene == null || scene.m_prefabs == null)
                return;

            var byNameCI = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
            foreach (GameObject p in scene.m_prefabs)
            {
                if (p == null) continue;
                byNameCI[p.name] = p;

                TreeBase tb = p.GetComponent<TreeBase>();
                if (tb != null)
                {
                    int treeHash = p.name.GetStableHashCode();
                    LiveTreeHashes.Add(treeHash);
                    if (tb.m_stubPrefab != null)
                        TreeToStumpHash[treeHash] = tb.m_stubPrefab.name.GetStableHashCode();
                }

                foreach (EffectArea ea in p.GetComponentsInChildren<EffectArea>(true))
                {
                    if (ea != null && (ea.m_type & EffectArea.Type.PlayerBase) != 0)
                    {
                        PlayerBasePieceHashes.Add(p.name.GetStableHashCode());
                        break;
                    }
                }
            }

            // 1. Discover all vanilla Plant saplings that grow into TreeBase trees with a stump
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

            // Explicit case-insensitive fallbacks for any vanilla stump variants (e.g. Beech1_Stub)
            foreach (var (stumpKey, saplingKey) in ExplicitSaplingFallbacks)
            {
                if (byNameCI.TryGetValue(stumpKey, out GameObject stumpPrefab) &&
                    byNameCI.TryGetValue(saplingKey, out GameObject saplingPrefab) &&
                    stumpPrefab.GetComponent<TreeBase>() == null)
                {
                    RegisterSaplingRule(stumpPrefab.name, saplingPrefab.name);
                }
            }

            // 2. Discover stumps from TreeBase prefabs that lack a vanilla Plant sapling (e.g. ShootStump, SwampTree1_Stub)
            var saplinglessMap = new Dictionary<int, StumpRule>();
            foreach (GameObject p in scene.m_prefabs)
            {
                if (p == null) continue;
                TreeBase tb = p.GetComponent<TreeBase>();
                if (tb == null || tb.m_stubPrefab == null) continue;

                string stubName = tb.m_stubPrefab.name;
                int stubHash = stubName.GetStableHashCode();

                // Never overwrite a real vanilla sapling rule, and ensure the stub itself is not a live TreeBase
                if (StumpRules.ContainsKey(stubHash) || LiveTreeHashes.Contains(stubHash))
                    continue;

                if (!saplinglessMap.TryGetValue(stubHash, out StumpRule rule))
                {
                    rule = new StumpRule
                    {
                        StumpName = stubName,
                        IsPlantSapling = false
                    };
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

            ServerTreeRegrowthPlugin.Log?.LogInfo(
                $"Mapped {StumpRules.Count} vanilla stump types for server-side regrowth ({PlayerBasePieceHashes.Count} player-base pieces tracked)."
            );
        }

        private static void RegisterSaplingRule(string exactStumpName, string exactSaplingName)
        {
            int stubHash = exactStumpName.GetStableHashCode();
            if (LiveTreeHashes.Contains(stubHash))
                return;

            if (!StumpRules.TryGetValue(stubHash, out StumpRule rule) || !rule.IsPlantSapling)
            {
                rule = new StumpRule
                {
                    StumpName = exactStumpName,
                    IsPlantSapling = true
                };
                StumpRules[stubHash] = rule;
            }

            if (!rule.TargetPrefabNames.Contains(exactSaplingName))
                rule.TargetPrefabNames.Add(exactSaplingName);
        }

        public static void OnZdoDestroying(ZDO zdo)
        {
            if (!ServerTreeRegrowthPlugin.ModEnabled.Value || zdo == null)
                return;

            int prefabHash = zdo.GetPrefab();
            Vector3 pos = zdo.GetPosition();
            ZoneSystem.SectorIndex si = zdo.GetSectorIndex();
            int sectorIndex = si.Sector < int.MaxValue ? (int)si.Sector : -1;

            // Case 1: A live TreeBase was felled -> queue auto stump removal + regrowth
            if (LiveTreeHashes.Contains(prefabHash))
            {
                if (!ServerTreeRegrowthPlugin.AutoRemoveStump.Value)
                    return;

                if (!TreeToStumpHash.TryGetValue(prefabHash, out int stubHash))
                    return;

                if (!StumpRules.TryGetValue(stubHash, out StumpRule treeRule) || treeRule.TargetPrefabNames.Count == 0)
                    return;

                if (!treeRule.IsPlantSapling && !ServerTreeRegrowthPlugin.EnableStumpsWithoutSaplings.Value)
                    return;

                float treeChance = Mathf.Clamp01(ServerTreeRegrowthPlugin.ReplantChance.Value);
                if (treeChance <= 0f || (treeChance < 1f && UnityEngine.Random.value > treeChance))
                    return;

                if (IsNearPlayerBase(pos, sectorIndex))
                    return;

                float stumpDelay = Mathf.Max(0.25f, ServerTreeRegrowthPlugin.AutoRemoveStumpDelaySeconds.Value);
                PendingStumps.Add(new PendingStumpRemoval
                {
                    StumpHash = stubHash,
                    Position = pos,
                    SectorIndex = sectorIndex,
                    DueRealtime = Time.realtimeSinceStartup + stumpDelay,
                    ExpiresRealtime = Time.realtimeSinceStartup + stumpDelay + 12.0f
                });

                ScheduleRegrowth(treeRule, pos, sectorIndex, stumpDelay + 0.5f);
                return;
            }

            // Case 2: A stump was cleared manually (skip if we just auto-removed it above)
            if (AutoRemovedStumpIds.Remove(zdo.m_uid))
                return;

            if (!StumpRules.TryGetValue(prefabHash, out StumpRule rule) || rule.TargetPrefabNames.Count == 0)
                return;

            if (!rule.IsPlantSapling && !ServerTreeRegrowthPlugin.EnableStumpsWithoutSaplings.Value)
                return;

            float chance = Mathf.Clamp01(ServerTreeRegrowthPlugin.ReplantChance.Value);
            if (chance <= 0f || (chance < 1f && UnityEngine.Random.value > chance))
                return;

            if (IsNearPlayerBase(pos, sectorIndex))
                return;

            ScheduleRegrowth(rule, pos, sectorIndex, 0f);
        }

        private static void ScheduleRegrowth(StumpRule rule, Vector3 pos, int sectorIndex, float minRealtimeDelay)
        {
            EnsureWorldLoaded();

            string chosenPrefab = rule.TargetPrefabNames[UnityEngine.Random.Range(0, rule.TargetPrefabNames.Count)];
            float rotY = UnityEngine.Random.Range(0f, 360f);

            if (rule.IsPlantSapling)
            {
                float delay = Mathf.Max(minRealtimeDelay, Mathf.Max(0.2f, ServerTreeRegrowthPlugin.SaplingReplantDelaySeconds.Value));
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
                double regrowSec = Math.Max(5.0, ServerTreeRegrowthPlugin.RegrowMinutesWithoutSapling.Value * 60.0);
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

        public static void ProcessPending()
        {
            if (ZNet.instance == null || !ZNet.instance.IsServer() || ZNetScene.instance == null || ZDOMan.instance == null)
                return;

            EnsureWorldLoaded();
            double nowWorld = ZNet.instance.GetTimeSeconds();
            float nowReal = Time.realtimeSinceStartup;

            // 1. Auto-remove leftover stumps from felled trees
            for (int i = PendingStumps.Count - 1; i >= 0; i--)
            {
                PendingStumpRemoval s = PendingStumps[i];
                if (nowReal < s.DueRealtime)
                    continue;

                if (TryRemoveStumpAt(s.Position, s.StumpHash, s.SectorIndex) || nowReal >= s.ExpiresRealtime)
                    PendingStumps.RemoveAt(i);
            }

            if (Pending.Count == 0)
                return;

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

        private static bool TryRemoveStumpAt(Vector3 pos, int stumpHash, int sectorIndex)
        {
            if (ZDOMan.instance == null || ObjectsBySectorField?.GetValue(ZDOMan.instance) is not List<ZDO>[] sectors)
                return false;

            ZDO found = null;
            float bestDistSq = 3.5f * 3.5f;

            void ScanList(List<ZDO> list)
            {
                if (list == null) return;
                for (int i = 0; i < list.Count; i++)
                {
                    ZDO z = list[i];
                    if (z == null || z.GetPrefab() != stumpHash) continue;
                    float dSq = (z.GetPosition() - pos).sqrMagnitude;
                    if (dSq <= bestDistSq)
                    {
                        bestDistSq = dSq;
                        found = z;
                    }
                }
            }

            if (sectorIndex >= 0 && sectorIndex < sectors.Length)
                ScanList(sectors[sectorIndex]);

            if (found == null)
            {
                for (int s = 0; s < sectors.Length; s++)
                {
                    if (s != sectorIndex && sectors[s] != null)
                        ScanList(sectors[s]);
                }
            }

            if (found == null)
                return false;

            AutoRemovedStumpIds.Add(found.m_uid);
            if (!found.IsOwner())
                found.SetOwner(ZDOMan.GetSessionID());

            ZNetView nv = ZNetScene.instance != null ? ZNetScene.instance.FindInstance(found) : null;
            if (nv != null)
                ZNetScene.instance.Destroy(nv.gameObject);
            else
                ZDOMan.instance.DestroyZDO(found);

            return true;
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

            // Distant / unloaded zone (dedicated server or remote player's chunk): create persistent ZDO directly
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
            if (!ServerTreeRegrowthPlugin.SkipInsidePlayerBase.Value)
                return false;

            float radius = Mathf.Max(1f, ServerTreeRegrowthPlugin.BaseProtectionRadius.Value);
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
                ServerTreeRegrowthPlugin.Log?.LogWarning($"Failed reading pending regrowth file: {ex.Message}");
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
                ServerTreeRegrowthPlugin.Log?.LogWarning($"Failed saving pending regrowth file: {ex.Message}");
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
