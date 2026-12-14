using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace FriendlyAnimalSafeBuilds
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class FriendlyAnimalSafeBuildsPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.wwwubster.friendlyanimalsafebuilds";
        public const string PluginName = "Friendly Animal Safe Builds";
        public const string PluginVersion = "1.0.0";

        internal static ConfigEntry<bool> ModEnabled;
        internal static ConfigEntry<bool> ProtectBuildingsAndConstructions;
        internal static ConfigEntry<bool> ProtectVehicles;
        internal static ConfigEntry<bool> ProtectPlantedCrops;
        internal static ConfigEntry<bool> IncludePlayerFactionAllies;
        internal static ConfigEntry<bool> AllowDamageWhileRidden;

        private Harmony _harmony;

        private void Awake()
        {
            ModEnabled = Config.Bind(
                "1_General",
                "Enabled",
                true,
                "Prevent tamed and friendly animals from damaging player-created buildings and constructions."
            );

            ProtectBuildingsAndConstructions = Config.Bind(
                "1_General",
                "ProtectBuildingsAndConstructions",
                true,
                "Protect all player-built pieces (walls, fences, pens, gates, crafting stations, chests, decorations)."
            );

            ProtectVehicles = Config.Bind(
                "1_General",
                "ProtectVehicles",
                true,
                "Protect carts and boats from friendly animal damage."
            );

            ProtectPlantedCrops = Config.Bind(
                "1_General",
                "ProtectPlantedCrops",
                true,
                "Protect player-planted crops and saplings from being trampled or broken by friendly animals."
            );

            IncludePlayerFactionAllies = Config.Bind(
                "2_Behavior",
                "IncludePlayerFactionAllies",
                true,
                "Also prevent player-allied/summoned friendly creatures (Character.Faction.Players) from damaging player constructions."
            );

            AllowDamageWhileRidden = Config.Bind(
                "2_Behavior",
                "AllowDamageWhileRidden",
                false,
                "If true, allows a tamed mount to damage player structures while actively ridden by a player."
            );

            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll(typeof(FriendlyStructurePatches));

            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded.");
        }

        private void OnDestroy()
        {
            _harmony?.UnpatchSelf();
        }
    }

    internal static class FriendlyStructurePatches
    {
        public static bool ShouldBlockDamage(Component target, HitData hit)
        {
            if (!FriendlyAnimalSafeBuildsPlugin.ModEnabled.Value || target == null || hit == null)
                return false;

            if (!IsProtectedConstruction(target))
                return false;

            return IsFriendlyAnimalHit(hit);
        }

        public static bool IsProtectedConstruction(Component target)
        {
            if (target == null)
                return false;

            if (FriendlyAnimalSafeBuildsPlugin.ProtectVehicles.Value)
            {
                if (target.GetComponentInParent<Ship>() != null || target.GetComponentInParent<Vagon>() != null)
                    return true;
            }

            Piece piece = target.GetComponent<Piece>() ?? target.GetComponentInParent<Piece>();
            Plant plant = target.GetComponent<Plant>() ?? target.GetComponentInParent<Plant>();

            if (plant != null)
                return FriendlyAnimalSafeBuildsPlugin.ProtectPlantedCrops.Value;

            if (piece != null && IsPlayerCreatedPiece(piece))
                return FriendlyAnimalSafeBuildsPlugin.ProtectBuildingsAndConstructions.Value;

            return false;
        }

        private static bool IsPlayerCreatedPiece(Piece piece)
        {
            if (piece == null)
                return false;

            if (piece.IsPlacedByPlayer())
                return true;

            ZNetView nview = piece.GetComponent<ZNetView>();
            ZDO zdo = nview != null && nview.IsValid() ? nview.GetZDO() : null;
            return zdo != null && zdo.GetLong(ZDOVars.s_creator, 0L) != 0L;
        }

        public static bool IsFriendlyAnimalHit(HitData hit)
        {
            if (hit == null || hit.m_attacker.IsNone())
                return false;

            Character attacker = hit.GetAttacker();
            if (attacker != null)
            {
                // Players themselves remain able to damage things normally
                if (attacker.IsPlayer())
                    return false;

                bool isFriendly = attacker.IsTamed() ||
                                  (FriendlyAnimalSafeBuildsPlugin.IncludePlayerFactionAllies.Value &&
                                   attacker.GetFaction() == Character.Faction.Players);

                if (!isFriendly)
                    return false;

                if (FriendlyAnimalSafeBuildsPlugin.AllowDamageWhileRidden.Value)
                {
                    Sadle saddle = attacker.GetComponentInChildren<Sadle>();
                    if (saddle != null && saddle.HaveValidUser())
                        return false;
                }

                return true;
            }

            // Fallback when attacker GameObject isn't resolved locally yet: inspect ZDO directly
            if (ZDOMan.instance != null)
            {
                ZDO attackerZdo = ZDOMan.instance.GetZDO(hit.m_attacker);
                if (attackerZdo != null && attackerZdo.GetBool(ZDOVars.s_tamed, false))
                    return true;
            }

            return false;
        }

        [HarmonyPatch(typeof(WearNTear), nameof(WearNTear.Damage))]
        [HarmonyPrefix]
        private static bool WearNTearDamagePrefix(WearNTear __instance, HitData hit)
        {
            return !ShouldBlockDamage(__instance, hit);
        }

        [HarmonyPatch(typeof(WearNTear), "RPC_Damage")]
        [HarmonyPrefix]
        private static bool WearNTearRpcDamagePrefix(WearNTear __instance, HitData hit)
        {
            return !ShouldBlockDamage(__instance, hit);
        }

        [HarmonyPatch(typeof(Destructible), nameof(Destructible.Damage))]
        [HarmonyPrefix]
        private static bool DestructibleDamagePrefix(Destructible __instance, HitData hit)
        {
            return !ShouldBlockDamage(__instance, hit);
        }

        [HarmonyPatch(typeof(Destructible), "RPC_Damage")]
        [HarmonyPrefix]
        private static bool DestructibleRpcDamagePrefix(Destructible __instance, HitData hit)
        {
            return !ShouldBlockDamage(__instance, hit);
        }
    }
}
