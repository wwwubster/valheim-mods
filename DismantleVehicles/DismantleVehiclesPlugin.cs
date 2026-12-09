using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace DismantleVehicles
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class DismantleVehiclesPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.wwwubster.dismantlevehicles";
        public const string PluginName = "Dismantle Vehicles";
        public const string PluginVersion = "1.0.0";

        internal static ConfigEntry<bool> IgnoreCraftingStationForVehicles;
        internal static ConfigEntry<bool> AllowDismantleWhileOnBoard;
        internal static ConfigEntry<bool> CollectPartsToInventory;

        private Harmony _harmony;

        private void Awake()
        {
            IgnoreCraftingStationForVehicles = Config.Bind(
                "General",
                "IgnoreCraftingStationForVehicles",
                true,
                "If true, boats and carts can be dismantled with the Hammer anywhere without needing a nearby Workbench."
            );

            AllowDismantleWhileOnBoard = Config.Bind(
                "General",
                "AllowDismantleWhileOnBoard",
                true,
                "If true, you can dismantle a boat even while standing on it (still blocked if another player is onboard)."
            );

            CollectPartsToInventory = Config.Bind(
                "General",
                "CollectPartsToInventory",
                true,
                "If true, dismantled boat and cart parts are placed directly into your inventory (overflow drops at your feet instead of sinking in water)."
            );

            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll(typeof(DismantlePatches));

            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded.");
        }

        private void OnDestroy()
        {
            _harmony?.UnpatchSelf();
        }
    }

    internal static class DismantlePatches
    {
        private static readonly FieldInfo ShipPlayersField = AccessTools.Field(typeof(Ship), "m_players");
        private static bool _isHammerRemoving;

        private static bool IsVehiclePiece(Piece piece)
        {
            if (piece == null)
                return false;

            return piece.GetComponentInChildren<Ship>() != null
                || piece.GetComponentInParent<Ship>() != null
                || piece.GetComponentInChildren<Vagon>() != null
                || piece.GetComponentInParent<Vagon>() != null;
        }

        [HarmonyPatch(typeof(Player), "RemovePiece")]
        [HarmonyPrefix]
        private static void RemovePiecePrefix()
        {
            _isHammerRemoving = true;
        }

        [HarmonyPatch(typeof(Player), "RemovePiece")]
        [HarmonyPostfix]
        private static void RemovePiecePostfix()
        {
            _isHammerRemoving = false;
        }

        [HarmonyPatch(typeof(Player), "CheckCanRemovePiece")]
        [HarmonyPrefix]
        private static bool CheckCanRemovePiecePrefix(Piece piece, ref bool __result)
        {
            if (!DismantleVehiclesPlugin.IgnoreCraftingStationForVehicles.Value)
                return true;

            if (IsVehiclePiece(piece))
            {
                __result = true;
                return false;
            }

            return true;
        }

        [HarmonyPatch(typeof(Ship), nameof(Ship.CanBeRemoved))]
        [HarmonyPrefix]
        private static bool ShipCanBeRemovedPrefix(Ship __instance, ref bool __result)
        {
            if (!DismantleVehiclesPlugin.AllowDismantleWhileOnBoard.Value || __instance == null)
                return true;

            Player local = Player.m_localPlayer;
            if (local == null)
                return true;

            var players = ShipPlayersField?.GetValue(__instance) as List<Player>;
            if (players != null)
            {
                foreach (Player p in players)
                {
                    if (p != null && p != local)
                    {
                        __result = false;
                        return false;
                    }
                }
            }

            __result = true;
            return false;
        }

        [HarmonyPatch(typeof(Piece), nameof(Piece.DropResources))]
        [HarmonyPrefix]
        private static bool DropResourcesPrefix(Piece __instance, HitData hitData)
        {
            if (!_isHammerRemoving || hitData != null)
                return true;

            if (!DismantleVehiclesPlugin.CollectPartsToInventory.Value)
                return true;

            if (!IsVehiclePiece(__instance))
                return true;

            Player player = Player.m_localPlayer;
            if (player == null || __instance.m_resources == null)
                return true;

            Inventory inv = player.GetInventory();
            if (inv == null)
                return true;

            Vector3 dropPos = player.transform.position + player.transform.forward * 0.5f + Vector3.up * 0.5f;

            foreach (Piece.Requirement req in __instance.m_resources)
            {
                if (req == null || req.m_resItem == null || req.m_amount <= 0)
                    continue;

                int remaining = req.m_amount;
                GameObject prefab = req.m_resItem.gameObject;

                // Try adding full stack, or item-by-item if partially full.
                if (inv.CanAddItem(prefab, remaining) && inv.AddItem(prefab, remaining))
                {
                    remaining = 0;
                }
                else
                {
                    while (remaining > 0 && inv.CanAddItem(prefab, 1) && inv.AddItem(prefab, 1))
                        remaining--;
                }

                if (remaining > 0)
                {
                    ItemDrop.ItemData template = req.m_resItem.m_itemData;
                    int maxStack = Math.Max(1, template.m_shared.m_maxStackSize);
                    while (remaining > 0)
                    {
                        int dropCount = Math.Min(remaining, maxStack);
                        ItemDrop.DropItem(template, dropCount, dropPos, Quaternion.identity);
                        remaining -= dropCount;
                    }
                }
            }

            return false;
        }
    }
}
