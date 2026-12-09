using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace BaseOptimizer
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class BaseOptimizerPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.wwwubster.baseoptimizer";
        public const string PluginName = "Base Frametime Optimizer";
        public const string PluginVersion = "1.0.0";

        internal static ConfigEntry<int> MaxShadowLights;
        internal static ConfigEntry<float> ShadowLightDistance;
        internal static ConfigEntry<float> LightFlickerDistance;
        internal static ConfigEntry<float> WearUpdateInterval;
        internal static ConfigEntry<int> MaxWearUpdatesPerFrame;
        internal static ConfigEntry<int> MaxSmokeCount;
        internal static ConfigEntry<int> MaxObjectsCreatedPerFrame;

        private Harmony _harmony;
        private float _lightScanTimer;

        private void Awake()
        {
            MaxShadowLights = Config.Bind(
                "Lighting",
                "MaxShadowLights",
                4,
                "Maximum number of nearby base lights (torches, sconces, braziers, hearths) allowed to cast shadows simultaneously."
            );

            ShadowLightDistance = Config.Bind(
                "Lighting",
                "ShadowLightDistance",
                20f,
                "Maximum distance (in meters) from the player for base lights to cast shadows."
            );

            LightFlickerDistance = Config.Bind(
                "Lighting",
                "LightFlickerDistance",
                35f,
                "Maximum distance (in meters) at which LightFlicker animates base lights."
            );

            WearUpdateInterval = Config.Bind(
                "Building",
                "WearUpdateInterval",
                5.0f,
                "Seconds between structural/wear updates on settled building pieces (newly placed pieces still update immediately)."
            );

            MaxWearUpdatesPerFrame = Config.Bind(
                "Building",
                "MaxWearUpdatesPerFrame",
                30,
                "Maximum number of settled building pieces allowed to run WearNTear.UpdateWear per frame (0 = unlimited)."
            );

            MaxSmokeCount = Config.Bind(
                "Effects",
                "MaxSmokeCount",
                30,
                "Soft cap on active smoke spheres; above this, new smoke fades out much faster to save physics CPU."
            );

            MaxObjectsCreatedPerFrame = Config.Bind(
                "Streaming",
                "MaxObjectsCreatedPerFrame",
                10,
                "Maximum ZNetScene objects instantiated per frame while playing (smooths stutters when approaching huge bases; 0 = vanilla)."
            );

            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll(typeof(OptimizerPatches));

            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded.");
        }

        private void Update()
        {
            OptimizerPatches.ResetFrameBudget();

            _lightScanTimer += Time.unscaledDeltaTime;
            if (_lightScanTimer >= 0.5f)
            {
                _lightScanTimer = 0f;
                LightShadowManager.UpdateShadowBudget();
            }
        }

        private void OnDestroy()
        {
            _harmony?.UnpatchSelf();
        }
    }

    internal static class LightShadowManager
    {
        private sealed class ShadowBackup
        {
            public LightShadows Original;
        }

        private static readonly ConditionalWeakTable<Light, ShadowBackup> Backups = new();
        private static readonly List<(Light Light, float DistSq)> Candidates = new(64);

        public static void UpdateShadowBudget()
        {
            Player player = Player.m_localPlayer;
            if (player == null)
                return;

            List<IMonoUpdater> flickers = LightFlicker.Instances;
            if (flickers == null || flickers.Count == 0)
                return;

            Vector3 playerPos = player.transform.position;
            float maxDistSq = BaseOptimizerPlugin.ShadowLightDistance.Value * BaseOptimizerPlugin.ShadowLightDistance.Value;
            int maxShadows = Math.Max(0, BaseOptimizerPlugin.MaxShadowLights.Value);

            Candidates.Clear();

            for (int i = 0; i < flickers.Count; i++)
            {
                if (flickers[i] is not LightFlicker lf || lf == null)
                    continue;

                Light light = lf.GetComponent<Light>();
                if (light == null || light.type == LightType.Directional)
                    continue;

                if (!Backups.TryGetValue(light, out ShadowBackup backup))
                {
                    backup = new ShadowBackup { Original = light.shadows };
                    Backups.Add(light, backup);
                }

                if (backup.Original == LightShadows.None)
                    continue;

                float distSq = (lf.transform.position - playerPos).sqrMagnitude;
                if (distSq <= maxDistSq)
                {
                    Candidates.Add((light, distSq));
                }
                else if (light.shadows != LightShadows.None)
                {
                    light.shadows = LightShadows.None;
                }
            }

            if (Candidates.Count > 1)
                Candidates.Sort((a, b) => a.DistSq.CompareTo(b.DistSq));

            for (int i = 0; i < Candidates.Count; i++)
            {
                Light light = Candidates[i].Light;
                if (i < maxShadows)
                {
                    if (Backups.TryGetValue(light, out ShadowBackup backup) && light.shadows != backup.Original)
                        light.shadows = backup.Original;
                }
                else if (light.shadows != LightShadows.None)
                {
                    light.shadows = LightShadows.None;
                }
            }
        }
    }

    internal static class OptimizerPatches
    {
        private sealed class WearTimer
        {
            public float NextAllowedTime;
        }

        private static readonly ConditionalWeakTable<WearNTear, WearTimer> WearTimers = new();
        private static readonly FieldInfo WearCreateTimeField = AccessTools.Field(typeof(WearNTear), "m_createTime");
        private static readonly FieldInfo WearClearCachedField = AccessTools.Field(typeof(WearNTear), "m_clearCachedSupport");
        private static readonly FieldInfo SmokeFadeTimeField = AccessTools.Field(typeof(Smoke), "m_fadetime");
        private static readonly FieldInfo SmokeTimeField = AccessTools.Field(typeof(Smoke), "m_time");

        private static int _wearUpdatesThisFrame;
        private static int _lastFrame = -1;

        public static void ResetFrameBudget()
        {
            int frame = Time.frameCount;
            if (frame != _lastFrame)
            {
                _lastFrame = frame;
                _wearUpdatesThisFrame = 0;
            }
        }

        [HarmonyPatch(typeof(WearNTear), nameof(WearNTear.UpdateWear))]
        [HarmonyPrefix]
        private static bool UpdateWearPrefix(WearNTear __instance, float time)
        {
            if (__instance == null)
                return true;

            // Always let newly placed pieces and pieces with invalidated support update immediately.
            if (WearCreateTimeField != null)
            {
                float createTime = (float)WearCreateTimeField.GetValue(__instance);
                if (createTime < 0f || (time - createTime) <= 35f)
                    return true;
            }

            if (WearClearCachedField != null && (bool)WearClearCachedField.GetValue(__instance))
                return true;

            ResetFrameBudget();

            int maxPerFrame = BaseOptimizerPlugin.MaxWearUpdatesPerFrame.Value;
            if (maxPerFrame > 0 && _wearUpdatesThisFrame >= maxPerFrame)
                return false;

            if (!WearTimers.TryGetValue(__instance, out WearTimer timer))
            {
                // Stagger initial update across the interval so pieces don't all spike on the same frame.
                float interval = Math.Max(0.5f, BaseOptimizerPlugin.WearUpdateInterval.Value);
                float stagger = (Math.Abs(__instance.GetInstanceID()) % 100) * 0.01f * interval;
                timer = new WearTimer { NextAllowedTime = time + stagger };
                WearTimers.Add(__instance, timer);
                return false;
            }

            if (time < timer.NextAllowedTime)
                return false;

            timer.NextAllowedTime = time + Math.Max(0.5f, BaseOptimizerPlugin.WearUpdateInterval.Value);
            _wearUpdatesThisFrame++;
            return true;
        }

        [HarmonyPatch(typeof(LightFlicker), nameof(LightFlicker.CustomUpdate))]
        [HarmonyPrefix]
        private static bool LightFlickerUpdatePrefix(LightFlicker __instance)
        {
            Player player = Player.m_localPlayer;
            if (player == null || __instance == null)
                return true;

            float maxDist = BaseOptimizerPlugin.LightFlickerDistance.Value;
            if (maxDist <= 0f)
                return true;

            return (__instance.transform.position - player.transform.position).sqrMagnitude <= (maxDist * maxDist);
        }

        [HarmonyPatch(typeof(Smoke), "Awake")]
        [HarmonyPostfix]
        private static void SmokeAwakePostfix(Smoke __instance)
        {
            if (__instance == null)
                return;

            int cap = BaseOptimizerPlugin.MaxSmokeCount.Value;
            if (cap > 0 && Smoke.GetTotalSmoke() > cap)
            {
                if (SmokeTimeField != null)
                    SmokeTimeField.SetValue(__instance, 1.5f);
                if (SmokeFadeTimeField != null)
                    SmokeFadeTimeField.SetValue(__instance, 0.75f);
            }
        }

        [HarmonyPatch(typeof(ZNetScene), "CreateObjectsSorted")]
        [HarmonyPrefix]
        private static void CreateObjectsSortedPrefix(ref int maxCreatedPerFrame)
        {
            ClampObjectCreation(ref maxCreatedPerFrame);
        }

        [HarmonyPatch(typeof(ZNetScene), "CreateDistantObjects")]
        [HarmonyPrefix]
        private static void CreateDistantObjectsPrefix(ref int maxCreatedPerFrame)
        {
            ClampObjectCreation(ref maxCreatedPerFrame);
        }

        private static void ClampObjectCreation(ref int maxCreatedPerFrame)
        {
            if (Player.m_localPlayer == null || Player.m_localPlayer.IsTeleporting())
                return;

            int cap = BaseOptimizerPlugin.MaxObjectsCreatedPerFrame.Value;
            if (cap > 0 && maxCreatedPerFrame > cap)
                maxCreatedPerFrame = cap;
        }
    }
}
