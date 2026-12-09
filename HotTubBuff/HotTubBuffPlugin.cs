using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace HotTubBuff
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class HotTubBuffPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.wwwubster.hottubbuff";
        public const string PluginName = "Hot Tub Healing & Comfort";
        public const string PluginVersion = "1.0.0";

        internal static ConfigEntry<float> HealPerSecond;
        internal static ConfigEntry<int> BonusComfort;
        internal static ConfigEntry<bool> RequireHotTubLit;
        internal static ConfigEntry<float> SoakRadius;

        private Harmony _harmony;
        private float _healTimer;

        private void Awake()
        {
            HealPerSecond = Config.Bind(
                "General",
                "HealPerSecond",
                5.0f,
                "HP healed per second while sitting or standing inside a hot tub."
            );

            BonusComfort = Config.Bind(
                "General",
                "BonusComfort",
                10,
                "Extra Comfort granted while inside a hot tub."
            );

            RequireHotTubLit = Config.Bind(
                "General",
                "RequireHotTubLit",
                true,
                "If true, the hot tub must have fuel/fire burning to heal and grant bonus comfort."
            );

            SoakRadius = Config.Bind(
                "General",
                "SoakRadius",
                1.6f,
                "Horizontal radius (meters) from a hot tub center that counts as standing/soaking inside it."
            );

            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll(typeof(HotTubPatches));

            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded.");
        }

        private void Update()
        {
            Player player = Player.m_localPlayer;
            if (player == null || player.IsDead())
            {
                _healTimer = 0f;
                return;
            }

            if (!HotTubTracker.IsPlayerInHotTub(player))
            {
                _healTimer = 0f;
                return;
            }

            float healRate = HealPerSecond.Value;
            if (healRate <= 0f)
                return;

            _healTimer += Time.deltaTime;
            if (_healTimer >= 1.0f)
            {
                _healTimer -= 1.0f;
                if (player.GetHealth() < player.GetMaxHealth())
                {
                    player.Heal(healRate, true);
                }
            }
        }

        private void OnDestroy()
        {
            _harmony?.UnpatchSelf();
        }
    }

    internal static class HotTubTracker
    {
        private static readonly List<Fireplace> ActiveHotTubs = new();
        private static Chair _satChair;

        public static bool IsHotTubObject(Component comp)
        {
            if (comp == null)
                return false;

            string name = comp.name;
            if (!string.IsNullOrEmpty(name) && name.IndexOf("bathtub", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;

            Piece piece = comp.GetComponentInParent<Piece>();
            if (piece != null && !string.IsNullOrEmpty(piece.m_name) &&
                piece.m_name.IndexOf("bathtub", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;

            return false;
        }

        public static void RegisterFireplace(Fireplace fp)
        {
            if (fp != null && IsHotTubObject(fp) && !ActiveHotTubs.Contains(fp))
                ActiveHotTubs.Add(fp);
        }

        public static void UnregisterFireplace(Fireplace fp)
        {
            ActiveHotTubs.Remove(fp);
        }

        public static void SetSatChair(Chair chair)
        {
            _satChair = chair;
        }

        public static bool IsPlayerInHotTub(Player player)
        {
            if (player == null)
                return false;

            bool requireLit = HotTubBuffPlugin.RequireHotTubLit.Value;

            // 1. Check if sitting in a hot tub chair.
            if (player.IsAttached() && _satChair != null && IsHotTubObject(_satChair))
            {
                if (!requireLit)
                    return true;

                Fireplace fp = _satChair.GetComponentInParent<Fireplace>();
                if (fp != null && fp.IsBurning())
                    return true;
            }

            // 2. Check if standing/soaking inside any nearby hot tub.
            ActiveHotTubs.RemoveAll(f => f == null);
            float radius = Math.Max(0.5f, HotTubBuffPlugin.SoakRadius.Value);
            Vector3 playerPos = player.transform.position;

            foreach (Fireplace fp in ActiveHotTubs)
            {
                if (requireLit && !fp.IsBurning())
                    continue;

                if (Utils.DistanceXZ(playerPos, fp.transform.position) <= radius &&
                    Mathf.Abs(playerPos.y - fp.transform.position.y) <= 1.8f)
                {
                    return true;
                }
            }

            return false;
        }
    }

    internal static class HotTubPatches
    {
        [HarmonyPatch(typeof(Fireplace), "Awake")]
        [HarmonyPostfix]
        private static void FireplaceAwakePostfix(Fireplace __instance)
        {
            HotTubTracker.RegisterFireplace(__instance);
        }

        [HarmonyPatch(typeof(Chair), nameof(Chair.Interact))]
        [HarmonyPostfix]
        private static void ChairInteractPostfix(Chair __instance, Humanoid human, bool __result)
        {
            if (__result && human == Player.m_localPlayer)
            {
                HotTubTracker.SetSatChair(__instance);
            }
        }

        [HarmonyPatch(typeof(SE_Rested), nameof(SE_Rested.CalculateComfortLevel), new[] { typeof(Player) })]
        [HarmonyPostfix]
        private static void CalculateComfortLevelPostfix(Player player, ref int __result)
        {
            if (player != null && player == Player.m_localPlayer && HotTubTracker.IsPlayerInHotTub(player))
            {
                __result += Math.Max(0, HotTubBuffPlugin.BonusComfort.Value);
            }
        }
    }
}
