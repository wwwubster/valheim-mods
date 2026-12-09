using System;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;

namespace PoisonSurvival
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class PoisonSurvivalPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.wwwubster.poisonsurvival";
        public const string PluginName = "Never Die From Poison";
        public const string PluginVersion = "1.0.0";

        internal static ConfigEntry<float> MinimumHP;
        internal static ConfigEntry<bool> ProtectPoison;
        internal static ConfigEntry<bool> ProtectBurning;
        internal static ConfigEntry<bool> ProtectFreezing;
        internal static ConfigEntry<bool> ProtectSmoke;

        private Harmony _harmony;

        private void Awake()
        {
            MinimumHP = Config.Bind(
                "General",
                "MinimumHP",
                1f,
                "Minimum HP damage-over-time status effects can leave the player at (default 1 HP)."
            );

            ProtectPoison = Config.Bind(
                "StatusEffects",
                "ProtectPoison",
                true,
                "Prevent Poison damage-over-time ticks from reducing HP below MinimumHP."
            );

            ProtectBurning = Config.Bind(
                "StatusEffects",
                "ProtectBurning",
                true,
                "Prevent Burning (fire) damage-over-time ticks from reducing HP below MinimumHP."
            );

            ProtectFreezing = Config.Bind(
                "StatusEffects",
                "ProtectFreezing",
                true,
                "Prevent Freezing damage-over-time ticks from reducing HP below MinimumHP."
            );

            ProtectSmoke = Config.Bind(
                "StatusEffects",
                "ProtectSmoke",
                true,
                "Prevent Smoke suffocation ticks from reducing HP below MinimumHP."
            );

            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll(typeof(PoisonPatches));

            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded.");
        }

        private void OnDestroy()
        {
            _harmony?.UnpatchSelf();
        }
    }

    internal static class PoisonPatches
    {
        private static bool IsProtectedStatusHit(HitData.HitType hitType)
        {
            return hitType switch
            {
                HitData.HitType.Poisoned => PoisonSurvivalPlugin.ProtectPoison.Value,
                HitData.HitType.Burning => PoisonSurvivalPlugin.ProtectBurning.Value,
                HitData.HitType.Freezing => PoisonSurvivalPlugin.ProtectFreezing.Value,
                HitData.HitType.Smoke => PoisonSurvivalPlugin.ProtectSmoke.Value,
                _ => false
            };
        }

        [HarmonyPatch(typeof(Character), nameof(Character.ApplyDamage))]
        [HarmonyPrefix]
        private static bool ApplyDamagePrefix(Character __instance, HitData hit)
        {
            if (__instance == null || __instance != Player.m_localPlayer || hit == null)
                return true;

            if (!IsProtectedStatusHit(hit.m_hitType))
                return true;

            float minHp = Math.Max(0.1f, PoisonSurvivalPlugin.MinimumHP.Value);
            float currentHp = __instance.GetHealth();

            if (currentHp <= minHp)
                return false;

            float totalDamage = hit.GetTotalDamage();
            float maxAllowedDamage = currentHp - minHp;
            if (totalDamage > maxAllowedDamage && totalDamage > 0f)
            {
                hit.m_damage.Modify(maxAllowedDamage / totalDamage);
            }

            return true;
        }
    }
}
