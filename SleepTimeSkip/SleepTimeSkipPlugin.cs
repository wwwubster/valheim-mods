using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace SleepTimeSkip
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class SleepTimeSkipPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.wwwubster.sleeptimeskip";
        public const string PluginName = "Sleep Time Skip & Majority Sleep (Server-Side)";
        public const string PluginVersion = "1.0.18";

        // 1. Sleep Time Skip
        internal static ConfigEntry<float> SleepTimeMultiplier;
        internal static ConfigEntry<bool> AffectFermentersAndSmelters;
        internal static ConfigEntry<bool> AffectBeesAndSap;
        internal static ConfigEntry<bool> AffectPlants;
        internal static ConfigEntry<bool> AffectPickables;
        internal static ConfigEntry<bool> AffectBreedingAndEggs;
        internal static ConfigEntry<bool> AffectTaming;
        internal static ConfigEntry<bool> AffectForsakenPowerCooldown;

        // 2. Partial / Majority Sleep
        internal static ConfigEntry<bool> EnablePartialSleep;
        internal static ConfigEntry<float> RequiredSleepPercentage;
        internal static ConfigEntry<float> SleepCountdownSeconds;
        internal static ConfigEntry<bool> BroadcastSleepMessages;
        internal static ConfigEntry<bool> OnlySleepInBedPlayers;
        internal static ConfigEntry<bool> ProtectSleepingPlayers;

        private Harmony _harmony;

        private void Awake()
        {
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
            AffectForsakenPowerCooldown = Config.Bind("Categories", "AffectForsakenPowerCooldown", true, "Decrease Forsaken Power cooldown by the skipped overnight duration on sleep.");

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

            OnlySleepInBedPlayers = Config.Bind(
                "MajoritySleep",
                "OnlySleepInBedPlayers",
                true,
                "Keep players who are NOT in bed able to see, move, and fight normally while the night skips (prevents black screen/freeze on awake players)."
            );

            ProtectSleepingPlayers = Config.Bind(
                "MajoritySleep",
                "ProtectSleepingPlayers",
                true,
                "Make sleeping players invulnerable to damage while asleep (plus a 2s wake-up grace window)."
            );

            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll(typeof(SleepPatches));

            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded (runs server-side only; clients do not need this mod).");
        }

        private void Update()
        {
            SleepPatches.TickServerCountdown();
        }

        private void OnDestroy()
        {
            _harmony?.UnpatchSelf();
        }
    }

    internal static class SleepPatches
    {
        private const string PowerCooldownRpcName = "SleepTimeSkip_PowerCooldown";
        private const string AppliedPowerCdShaderKey = "_StsAppliedPowerCd";
        private static readonly FieldInfo GameSleepingField = AccessTools.Field(typeof(Game), "m_sleeping");
        private static readonly MethodInfo UpdateSleepingMethod = AccessTools.Method(typeof(Game), "UpdateSleeping");
        private static readonly FieldInfo ZdoObjectsField = AccessTools.Field(typeof(ZDOMan), "m_objectsByID");

        private static bool _wasSleeping;
        private static double _sleepStartNetTime;
        private static double _localSleepStartNetTime;
        private static bool _localSleepActive;
        private static float _wakeGraceUntilRealtime;
        private static int _lastSleepingCount = -1;
        private static int _lastTotalCount = -1;
        private static float _partialSleepReadyAt = -1f;
        private static bool _countdownActive;
        private static bool _announcedCountdown;
        private static readonly HashSet<long> _sleepingPeerUids = new HashSet<long>();

        internal static void TickServerCountdown()
        {
            if (!_countdownActive || _partialSleepReadyAt < 0f)
                return;
            if (Time.unscaledTime < _partialSleepReadyAt)
                return;
            if (ZNet.instance == null || !ZNet.instance.IsServer() || Game.instance == null || GameSleepingField == null)
                return;
            if ((bool)GameSleepingField.GetValue(Game.instance))
                return;

            UpdateSleepingMethod?.Invoke(Game.instance, null);
        }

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
                if (_countdownActive)
                {
                    Broadcast($"Sleep skip cancelled ({sleeping}/{total} in bed, need {required}).");
                }
                else if (sleeping > 0 && (sleeping != _lastSleepingCount || total != _lastTotalCount))
                {
                    Broadcast($"Sleep vote: {sleeping}/{total} in bed (need {required})");
                }
                _lastSleepingCount = sleeping;
                _lastTotalCount = total;
                _partialSleepReadyAt = -1f;
                _countdownActive = false;
                _announcedCountdown = false;
                __result = false;
                return false;
            }

            // Threshold met! Keep returning true while sleeping or once wall-clock countdown reaches _partialSleepReadyAt.
            bool currentlySleeping = GameSleepingField != null && Game.instance != null && (bool)GameSleepingField.GetValue(Game.instance);
            if (currentlySleeping)
            {
                _lastSleepingCount = sleeping;
                _lastTotalCount = total;
                __result = true;
                return false;
            }

            if (!_countdownActive)
            {
                float delay = Mathf.Max(0f, SleepTimeSkipPlugin.SleepCountdownSeconds.Value);
                _countdownActive = true;
                _partialSleepReadyAt = Time.unscaledTime + delay;
                _announcedCountdown = false;
            }

            float remaining = _partialSleepReadyAt - Time.unscaledTime;
            if (!_announcedCountdown && remaining > 0.25f)
            {
                _announcedCountdown = true;
                Broadcast($"{sleeping}/{total} players in bed — skipping night in {Mathf.CeilToInt(remaining)}s...");
            }

            _lastSleepingCount = sleeping;
            _lastTotalCount = total;

            if (remaining <= 0f)
            {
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
            _partialSleepReadyAt = -1f;
            _countdownActive = false;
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
        [HarmonyPostfix]
        private static void UpdateSleepingPostfix(Game __instance)
        {
            if (ZNet.instance == null || !ZNet.instance.IsServer() || GameSleepingField == null)
                return;

            bool isSleeping = (bool)GameSleepingField.GetValue(__instance);
            if (isSleeping && !_wasSleeping)
            {
                _wasSleeping = true;
                _sleepStartNetTime = ZNet.instance.GetTimeSeconds();
            }
            else if (!isSleeping && _wasSleeping)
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

                    if (SleepTimeSkipPlugin.AffectForsakenPowerCooldown.Value)
                    {
                        float cdAdvance = (float)(sleptSeconds * mult);
                        ApplyLocalPowerCooldownTarget(cdAdvance);
                        ZRoutedRpc.instance?.InvokeRoutedRPC(ZRoutedRpc.Everybody, PowerCooldownRpcName, cdAdvance);
                    }
                }
            }
        }

        [HarmonyPatch(typeof(Game), "Start")]
        [HarmonyPostfix]
        private static void RegisterPowerCooldownRpc()
        {
            if (ZRoutedRpc.instance == null) return;
            try
            {
                ZRoutedRpc.instance.Register<float>(PowerCooldownRpcName, OnPowerCooldownRpc);
            }
            catch
            {
                // Already registered by companion client mod in the same session
            }
        }

        [HarmonyPatch(typeof(Game), "SleepStart")]
        [HarmonyPostfix]
        private static void OnLocalSleepStart()
        {
            Shader.SetGlobalFloat(AppliedPowerCdShaderKey, 0f);
            _localSleepActive = true;
            _localSleepStartNetTime = ZNet.instance != null ? ZNet.instance.GetTimeSeconds() : 0.0;
        }

        [HarmonyPatch(typeof(ZRoutedRpc), nameof(ZRoutedRpc.InvokeRoutedRPC), new[] { typeof(long), typeof(string), typeof(object[]) })]
        [HarmonyPrefix]
        private static bool RouteSleepRpcsOnlyToInBedPlayers(ZRoutedRpc __instance, long targetPeerID, string methodName)
        {
            if (!SleepTimeSkipPlugin.OnlySleepInBedPlayers.Value ||
                targetPeerID != ZRoutedRpc.Everybody ||
                (methodName != "SleepStart" && methodName != "SleepStop") ||
                ZNet.instance == null || !ZNet.instance.IsServer() || ZDOMan.instance == null)
            {
                return true;
            }

            if (methodName == "SleepStart")
            {
                _sleepingPeerUids.Clear();

                // Host player: only trigger SleepStart if Host's local player is actually in bed
                if (Player.m_localPlayer != null)
                {
                    ZDOID hostCharId = Player.m_localPlayer.GetZDOID();
                    if (!hostCharId.IsNone())
                    {
                        ZDO hostZdo = ZDOMan.instance.GetZDO(hostCharId);
                        if (hostZdo != null && hostZdo.GetBool(ZDOVars.s_inBed, false))
                        {
                            long hostUid = ZNet.GetUID();
                            _sleepingPeerUids.Add(hostUid);
                            __instance.InvokeRoutedRPC(hostUid, "SleepStart");
                        }
                    }
                }

                // Remote peers: only trigger SleepStart for peers whose character ZDO is in bed
                List<ZNetPeer> peers = ZNet.instance.GetPeers();
                if (peers != null)
                {
                    for (int i = 0; i < peers.Count; i++)
                    {
                        ZNetPeer peer = peers[i];
                        if (peer == null || !peer.IsReady() || peer.m_characterID.IsNone())
                            continue;

                        ZDO peerZdo = ZDOMan.instance.GetZDO(peer.m_characterID);
                        if (peerZdo != null && peerZdo.GetBool(ZDOVars.s_inBed, false))
                        {
                            _sleepingPeerUids.Add(peer.m_uid);
                            __instance.InvokeRoutedRPC(peer.m_uid, "SleepStart");
                        }
                    }
                }

                return false;
            }

            // SleepStop: only wake / grant Rested to players who actually went to bed!
            foreach (long uid in _sleepingPeerUids)
            {
                __instance.InvokeRoutedRPC(uid, "SleepStop");
            }
            _sleepingPeerUids.Clear();
            return false;
        }

        [HarmonyPatch(typeof(Game), "SleepStop")]
        [HarmonyPrefix]
        private static void OnLocalSleepStopPrefix()
        {
            if (_localSleepActive)
                _wakeGraceUntilRealtime = Time.realtimeSinceStartup + 2.0f;

            if (!_localSleepActive) return;
            _localSleepActive = false;
            if (!SleepTimeSkipPlugin.AffectForsakenPowerCooldown.Value || ZNet.instance == null) return;

            double elapsed = Math.Max(0.0, ZNet.instance.GetTimeSeconds() - _localSleepStartNetTime);
            float mult = ZNet.instance.IsServer() ? Mathf.Max(1.0f, SleepTimeSkipPlugin.SleepTimeMultiplier.Value) : 1.0f;
            if (elapsed > 1.0)
                ApplyLocalPowerCooldownTarget((float)(elapsed * mult));
        }

        [HarmonyPatch(typeof(Character), nameof(Character.Damage))]
        [HarmonyPrefix]
        private static bool ProtectSleepingDamagePrefix(Character __instance)
        {
            return !ShouldBlockSleepDamage(__instance);
        }

        [HarmonyPatch(typeof(Character), "RPC_Damage")]
        [HarmonyPrefix]
        private static bool ProtectSleepingRpcDamagePrefix(Character __instance)
        {
            return !ShouldBlockSleepDamage(__instance);
        }

        private static bool ShouldBlockSleepDamage(Character ch)
        {
            if (!SleepTimeSkipPlugin.ProtectSleepingPlayers.Value || ch is not Player p)
                return false;

            if (p.IsSleeping())
                return true;

            if (p == Player.m_localPlayer && Time.realtimeSinceStartup < _wakeGraceUntilRealtime)
                return true;

            return false;
        }

        private static void OnPowerCooldownRpc(long sender, float targetAdvanceSeconds)
        {
            if (!SleepTimeSkipPlugin.AffectForsakenPowerCooldown.Value || targetAdvanceSeconds <= 0f)
                return;
            ApplyLocalPowerCooldownTarget(targetAdvanceSeconds);
        }

        internal static void ApplyLocalPowerCooldownTarget(float targetAdvanceSeconds)
        {
            Player p = Player.m_localPlayer;
            if (p == null || targetAdvanceSeconds <= 0f)
                return;

            float alreadyApplied = Mathf.Max(0f, Shader.GetGlobalFloat(AppliedPowerCdShaderKey));
            float toApply = targetAdvanceSeconds - alreadyApplied;
            if (toApply <= 0.01f)
                return;

            Shader.SetGlobalFloat(AppliedPowerCdShaderKey, alreadyApplied + toApply);
            if (p.m_guardianPowerCooldown > 0f)
                p.m_guardianPowerCooldown = Mathf.Max(0f, p.m_guardianPowerCooldown - toApply);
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
}
