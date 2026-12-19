using System;
using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace SmartStorageAndFactories
{
    internal static class CraftingAccessPatches
    {
        private const string FoodPrepTableName = "$piece_preptable";

        private static bool IsCraftingOrBuildingContext(Inventory instance, out Player player)
        {
            player = Player.m_localPlayer;
            if (!SmartStoragePlugin.CraftFromChestsEnabled.Value || player == null || instance != player.GetInventory())
                return false;

            if (player.GetCurrentCraftingStation() != null || player.InPlaceMode())
                return true;

            InventoryGui gui = InventoryGui.instance;
            return gui != null
                && InventoryGui.IsVisible()
                && gui.InCraftTab()
                && CraftingStation.HaveBuildStationInRange(FoodPrepTableName, player.transform.position) != null;
        }

        [HarmonyPatch(typeof(Player), nameof(Player.GetFirstRequiredItem))]
        private static class GetFirstRequiredItemPatch
        {
            private static void Postfix(Player __instance, Inventory inventory, Recipe recipe, int qualityLevel,
                ref int amount, ref int extraAmount, int craftMultiplier, ref ItemDrop.ItemData __result)
            {
                if (__result != null || recipe == null || !recipe.m_requireOnlyOneIngredient || recipe.m_resources == null)
                    return;

                if (!IsCraftingOrBuildingContext(inventory, out Player player) || player != __instance)
                    return;

                CraftingStation station = player.GetCurrentCraftingStation();
                foreach (Piece.Requirement req in recipe.m_resources)
                {
                    if (req == null || req.m_resItem == null)
                        continue;
                    if (station != null && station.m_upgrader != req.m_upgraderResource)
                        continue;
                    if (station == null && req.m_upgraderResource)
                        continue;

                    string itemName = req.m_resItem.m_itemData.m_shared.m_name;
                    int requiredAmount = req.GetAmount(qualityLevel) * craftMultiplier;
                    for (int q = 0; q <= req.m_resItem.m_itemData.m_shared.m_maxQuality; q++)
                    {
                        if (inventory.GetItem(itemName, q) != null)
                            continue;

                        ItemDrop.ItemData candidate = null;
                        int available = 0;
                        foreach (Container c in ContainerAccess.Find(player.transform.position, SmartStoragePlugin.CraftingChestRadius.Value, player, true))
                        {
                            foreach (ItemDrop.ItemData item in c.GetInventory().GetAllItems())
                            {
                                if (item != null && !ItemFlags.IsLocked(item)
                                    && item.m_shared.m_name == itemName && item.m_quality == q
                                    && item.m_stack > 0 && item.m_worldLevel >= Game.m_worldLevel)
                                {
                                    candidate ??= item;
                                    available += item.m_stack;
                                }
                            }
                        }

                        if (available >= requiredAmount && candidate != null)
                        {
                            amount = requiredAmount;
                            extraAmount = req.m_extraAmountOnlyOneIngredient;
                            __result = candidate;
                            return;
                        }
                    }
                }
            }
        }

        [HarmonyPatch(typeof(Inventory), nameof(Inventory.CountItems), new[] { typeof(string), typeof(int), typeof(bool) })]
        private static class CountItemsPatch
        {
            private static void Postfix(Inventory __instance, string name, int quality, bool matchWorldLevel, ref int __result)
            {
                if (!IsCraftingOrBuildingContext(__instance, out Player player))
                    return;

                if (ChestCountCache.TryGet(name, quality, matchWorldLevel, out int cached))
                {
                    __result += cached;
                    return;
                }

                int chestTotal = 0;
                var containers = ContainerAccess.Find(player.transform.position, SmartStoragePlugin.CraftingChestRadius.Value, player, true);
                for (int i = 0; i < containers.Count; i++)
                    chestTotal += UnlockedInventory.CountItems(containers[i].GetInventory(), name, quality, matchWorldLevel);

                ChestCountCache.Store(name, quality, matchWorldLevel, chestTotal);
                __result += chestTotal;
            }
        }

        [HarmonyPatch(typeof(Inventory), nameof(Inventory.HaveItem), new[] { typeof(string), typeof(bool) })]
        private static class HaveItemPatch
        {
            private static void Postfix(Inventory __instance, string name, bool matchWorldLevel, ref bool __result)
            {
                if (__result || !IsCraftingOrBuildingContext(__instance, out Player player))
                    return;

                var containers = ContainerAccess.Find(player.transform.position, SmartStoragePlugin.CraftingChestRadius.Value, player, true);
                for (int i = 0; i < containers.Count; i++)
                {
                    if (UnlockedInventory.HaveItem(containers[i].GetInventory(), name, matchWorldLevel))
                    {
                        __result = true;
                        return;
                    }
                }
            }
        }

        [HarmonyPatch(typeof(Inventory), nameof(Inventory.RemoveItem), new[] { typeof(string), typeof(int), typeof(int), typeof(bool) })]
        private static class RemoveItemPatch
        {
            private static void Prefix(Inventory __instance, string name, ref int amount, int itemQuality, bool worldLevelBased)
            {
                if (amount <= 0 || !IsCraftingOrBuildingContext(__instance, out Player player))
                    return;

                int haveInPlayer = SumPlayerMatching(__instance, name, itemQuality, worldLevelBased);
                if (amount <= haveInPlayer)
                    return;

                int neededFromChests = amount - haveInPlayer;
                var containers = ContainerAccess.Find(player.transform.position, SmartStoragePlugin.CraftingChestRadius.Value, player, true);

                // Phase 1: Claim & verify total available across chests BEFORE mutating any chest
                var plan = new List<(Inventory inv, int take)>();
                int secured = 0;
                for (int i = 0; i < containers.Count && secured < neededFromChests; i++)
                {
                    if (!ContainerAccess.TryGetFreshWriteInventory(containers[i], out Inventory chestInv))
                        continue;

                    int inChest = UnlockedInventory.CountItems(chestInv, name, itemQuality, worldLevelBased);
                    if (inChest <= 0)
                        continue;

                    int take = Math.Min(neededFromChests - secured, inChest);
                    plan.Add((chestInv, take));
                    secured += take;
                }

                if (secured < neededFromChests)
                {
                    // Not enough in claimable chests; do not partially consume any chest.
                    return;
                }

                // Phase 2: Commit removals from chests, and pass ONLY haveInPlayer to vanilla RemoveItem
                int actuallyRemoved = 0;
                for (int i = 0; i < plan.Count; i++)
                {
                    int rem = UnlockedInventory.RemoveItems(plan[i].inv, name, plan[i].take, itemQuality, worldLevelBased);
                    actuallyRemoved += rem;
                }

                if (actuallyRemoved >= neededFromChests)
                    amount = haveInPlayer;
            }

            private static int SumPlayerMatching(Inventory inv, string name, int quality, bool matchWorldLevel)
            {
                int total = 0;
                var items = inv.GetAllItems();
                for (int i = 0; i < items.Count; i++)
                {
                    ItemDrop.ItemData item = items[i];
                    if (item != null && item.m_shared.m_name == name
                        && (quality < 0 || item.m_quality == quality)
                        && (!matchWorldLevel || item.m_worldLevel >= Game.m_worldLevel))
                    {
                        total += item.m_stack;
                    }
                }
                return total;
            }
        }

        [HarmonyPatch(typeof(InventoryGui), "SetupRequirement")]
        private static class SetupRequirementPatch
        {
            private static void Postfix(Transform elementRoot, Piece.Requirement req, Player player, bool craft, int quality, int craftMultiplier)
            {
                if (!SmartStoragePlugin.CraftFromChestsEnabled.Value || !SmartStoragePlugin.ShowRequirementChestCount.Value)
                    return;
                if (elementRoot == null || req == null || req.m_resItem == null || player == null)
                    return;

                Transform amtTf = elementRoot.Find("res_amount");
                if (amtTf == null)
                    return;

                TMP_Text text = amtTf.GetComponent<TMP_Text>();
                if (text == null)
                    return;

                string itemName = req.m_resItem.m_itemData.m_shared.m_name;
                int totalHave = player.GetInventory().CountItems(itemName, -1, true);
                int required = req.GetAmount(quality) * craftMultiplier;
                text.text = $"{totalHave}/{required}";
            }
        }

        [HarmonyPatch(typeof(InventoryGui), "RepairOneItem")]
        private static class RepairAllPatch
        {
            private static bool Prefix(InventoryGui __instance)
            {
                if (!SmartStoragePlugin.RepairAllEnabled.Value || Player.m_localPlayer == null)
                    return true;

                Player p = Player.m_localPlayer;
                CraftingStation station = p.GetCurrentCraftingStation();
                if ((station == null && !p.NoCostCheat()) || (station != null && !station.CheckUsable(p, false)))
                    return true;

                var worn = new List<ItemDrop.ItemData>();
                p.GetInventory().GetWornItems(worn);
                foreach (ItemDrop.ItemData item in worn)
                {
                    if (!__instance.CanRepair(item))
                        continue;

                    p.RaiseSkill(Skills.SkillType.Crafting, 1f - item.m_durability / item.GetMaxDurability());
                    item.m_durability = item.GetMaxDurability();
                    if (station != null)
                        station.m_repairItemDoneEffects.Create(station.transform.position, Quaternion.identity);
                }
                return false;
            }
        }
    }
}
