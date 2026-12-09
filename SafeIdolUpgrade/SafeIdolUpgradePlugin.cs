using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using HarmonyLib;
using UnityEngine;

namespace SafeIdolUpgrade
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class SafeIdolUpgradePlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.wwwubster.safeidolupgrade";
        public const string PluginName = "Safe Idol Upgrade";
        public const string PluginVersion = "1.0.0";

        private Harmony _harmony;

        private void Awake()
        {
            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll(typeof(IdolUpgradePatches));

            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded.");
        }

        private void OnDestroy()
        {
            _harmony?.UnpatchSelf();
        }
    }

    internal static class IdolUpgradePatches
    {
        private static readonly FieldInfo CraftRecipeField = AccessTools.Field(typeof(InventoryGui), "m_craftRecipe");
        private static readonly FieldInfo CraftUpgradeItemField = AccessTools.Field(typeof(InventoryGui), "m_craftUpgradeItem");
        private static readonly FieldInfo UpgradeSeedsField = AccessTools.Field(typeof(Player), "m_itemUpgradeSeeds");
        private static readonly MethodInfo UpdateCraftingPanelMethod = AccessTools.Method(typeof(InventoryGui), "UpdateCraftingPanel", new[] { typeof(bool) });

        [HarmonyPatch(typeof(InventoryGui), "DoCrafting")]
        [HarmonyPrefix]
        private static bool DoCraftingPrefix(InventoryGui __instance, Player player)
        {
            if (__instance == null || player == null)
                return true;

            CraftingStation station = player.GetCurrentCraftingStation();
            if (station == null || !station.m_upgrader)
                return true;

            var recipe = CraftRecipeField?.GetValue(__instance) as Recipe;
            var upgradeItem = CraftUpgradeItemField?.GetValue(__instance) as ItemDrop.ItemData;
            if (recipe == null || upgradeItem == null || recipe.m_item == null || recipe.m_resources == null)
                return true;

            int nextQuality = upgradeItem.m_quality + 1;
            if (!player.NoCostCheat() && !player.HaveRequirements(recipe, false, nextQuality))
                return true;

            // Find the idol requirement.
            Piece.Requirement idolReq = null;
            foreach (Piece.Requirement req in recipe.m_resources)
            {
                if (req != null && req.m_upgraderResource && req.m_resItem != null)
                {
                    idolReq = req;
                    break;
                }
            }

            if (idolReq == null)
                return true;

            int seedKey = recipe.m_item.gameObject.name.GetStableHashCode() + nextQuality;
            var seeds = UpgradeSeedsField?.GetValue(player) as Dictionary<int, int>;
            int previousSeed = 0;
            bool hadPreviousSeed = seeds != null && seeds.TryGetValue(seedKey, out previousSeed);

            float roll = player.GetItemUpgradeChance(seedKey);
            float chance = idolReq.m_resItem.m_itemData.m_shared.m_upgradeChance;

            if (chance >= roll)
            {
                // Success: restore the seed so vanilla DoCrafting performs the exact same roll and upgrades normally.
                if (seeds != null)
                {
                    if (hadPreviousSeed)
                        seeds[seedKey] = previousSeed;
                    else
                        seeds.Remove(seedKey);
                }
                return true;
            }

            // Failed: keep the new seed, consume ONLY the idol, and leave the item untouched.
            if (!player.NoCostCheat())
            {
                int amount = idolReq.GetAmount(nextQuality);
                if (amount > 0)
                {
                    player.GetInventory().RemoveItem(idolReq.m_resItem.m_itemData.m_shared.m_name, amount);
                }
            }

            if (station.m_craftItemDoneFailEffects != null)
            {
                station.m_craftItemDoneFailEffects.Create(player.transform.position, Quaternion.identity);
            }

            string itemName = Localization.instance != null
                ? Localization.instance.Localize(upgradeItem.m_shared.m_name)
                : upgradeItem.m_shared.m_name;
            string idolName = Localization.instance != null
                ? Localization.instance.Localize(idolReq.m_resItem.m_itemData.m_shared.m_name)
                : idolReq.m_resItem.m_itemData.m_shared.m_name;

            player.Message(MessageHud.MessageType.Center, $"Upgrade failed! {idolName} was consumed, {itemName} is safe.");

            UpdateCraftingPanelMethod?.Invoke(__instance, new object[] { false });
            return false;
        }
    }
}
