using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace SmartStorageAndFactories
{
    internal static class FactoryAutomationPatches
    {
        private static bool IsKiln(Smelter smelter)
        {
            return smelter != null && smelter.m_fuelItem == null && smelter.m_maxFuel <= 0
                && smelter.m_conversion != null && smelter.m_conversion.Count > 0
                && smelter.m_conversion[0].m_to != null
                && smelter.m_conversion[0].m_to.m_itemData.m_shared.m_name == "$item_coal";
        }

        private static bool PushItemToChests(ZNetView factoryNView, Vector3 origin, float radius, GameObject itemPrefab, int amount, Player player, out int pushed)
        {
            pushed = 0;
            if (itemPrefab == null || amount <= 0 || !FactoryLinkingManager.IsAutoOutputEnabled(factoryNView))
                return false;

            ItemDrop dropComp = itemPrefab.GetComponent<ItemDrop>();
            if (dropComp == null)
                return false;

            string itemName = dropComp.m_itemData.m_shared.m_name;
            var chests = FactoryLinkingManager.ResolveOutputContainers(factoryNView, origin, radius, player, itemName);

            int remaining = amount;
            for (int i = 0; i < chests.Count && remaining > 0; i++)
            {
                // Always refresh ZDO BEFORE checking HasRoomFor
                if (!ContainerAccess.TryGetFreshWriteInventory(chests[i], out Inventory chestInv))
                    continue;

                if (!ContainerAccess.HasRoomFor(chestInv, itemName))
                    continue;

                int before = chestInv.CountItems(itemName);
                chestInv.AddItem(itemPrefab, remaining);
                int added = chestInv.CountItems(itemName) - before;
                if (added > 0)
                {
                    remaining -= added;
                    pushed += added;
                }
            }

            return pushed > 0;
        }

        // =====================================================================
        // 1. SMELTER / BLAST FURNACE / KILN / WINDMILL / SPINNING WHEEL / EITR
        // =====================================================================
        [HarmonyPatch(typeof(Smelter), "UpdateSmelter")]
        private static class SmelterUpdatePatch
        {
            private static void Postfix(Smelter __instance)
            {
                if (!SmartStoragePlugin.GlobalAutoInputEnabled.Value || __instance == null)
                    return;
                if (__instance.m_nview == null || !__instance.m_nview.IsValid() || !__instance.m_nview.IsOwner())
                    return;

                bool isKiln = IsKiln(__instance);
                if (isKiln ? !SmartStoragePlugin.KilnAutoEnabled.Value : !SmartStoragePlugin.SmelterAutoEnabled.Value)
                    return;

                Player player = Player.m_localPlayer;
                if (player == null)
                    return;

                bool wantsOre = __instance.GetQueueSize() < __instance.m_maxOre;
                bool wantsFuel = __instance.m_maxFuel > 0 && __instance.m_fuelItem != null && __instance.GetFuel() < __instance.m_maxFuel;
                if (!wantsOre && !wantsFuel)
                    return;

                var inputs = FactoryLinkingManager.ResolveInputContainers(
                    __instance.m_nview, __instance.transform.position, SmartStoragePlugin.FactoryChestRadius.Value, player);
                if (inputs.Count == 0)
                    return;

                if (wantsOre)
                    RefuelOre(__instance, isKiln, inputs, player);
                if (wantsFuel)
                    RefuelFuel(__instance, inputs);
            }

            private static void RefuelOre(Smelter smelter, bool isKiln, List<Container> inputs, Player player)
            {
                string coalName = isKiln ? smelter.m_conversion[0].m_to.m_itemData.m_shared.m_name : null;
                int cap = isKiln ? SmartStoragePlugin.KilnCoalCap.Value : 0;

                int safety = smelter.m_maxOre;
                while (smelter.GetQueueSize() < smelter.m_maxOre && safety-- > 0)
                {
                    if (isKiln && cap > 0)
                    {
                        int coalTotal = 0;
                        for (int i = 0; i < inputs.Count; i++)
                            coalTotal += UnlockedInventory.CountItems(inputs[i].GetInventory(), coalName, -1, false);
                        if (coalTotal >= cap)
                            break;
                    }

                    bool pulled = false;
                    for (int i = 0; i < inputs.Count; i++)
                    {
                        // Preview first to avoid claiming unrelated chests
                        ItemDrop.ItemData previewOre = FindCookableOre(smelter, isKiln, inputs[i].GetInventory());
                        if (previewOre == null)
                            continue;

                        // Non-burning processors allow dropping on ground if NO Output is linked;
                        // pause when an Output chest IS linked, Auto-Out is ON, and it has no room.
                        ItemDrop outPrefab = FindSmelterOutputPrefab(smelter, previewOre);
                        if (!FactoryLinkingManager.CanPullForOutput(smelter.m_nview, player, outPrefab, false, out _))
                            return;

                        // Claim & refresh ZDO, THEN re-lookup fresh ItemData!
                        if (!ContainerAccess.TryGetFreshWriteInventory(inputs[i], out Inventory freshInv))
                            continue;

                        ItemDrop.ItemData freshItem = FindCookableOre(smelter, isKiln, freshInv, out string prefabName);
                        if (freshItem == null || string.IsNullOrEmpty(prefabName))
                            continue;

                        bool cheated = freshItem.m_cheated;
                        if (UnlockedInventory.RemoveItem(freshInv, freshItem, 1) != 1)
                            continue;

                        smelter.m_nview.InvokeRPC("RPC_AddOre", prefabName, cheated);
                        pulled = true;
                        break;
                    }

                    if (!pulled)
                        break;
                }
            }

            private static ItemDrop FindSmelterOutputPrefab(Smelter smelter, ItemDrop.ItemData inputItem)
            {
                if (smelter?.m_conversion == null || inputItem?.m_shared == null)
                    return null;
                string name = inputItem.m_shared.m_name;
                for (int i = 0; i < smelter.m_conversion.Count; i++)
                {
                    var conv = smelter.m_conversion[i];
                    if (conv?.m_from?.m_itemData?.m_shared?.m_name == name)
                        return conv.m_to;
                }
                return null;
            }

            private static void RefuelFuel(Smelter smelter, List<Container> inputs)
            {
                string fuelName = smelter.m_fuelItem.m_itemData.m_shared.m_name;
                int safety = smelter.m_maxFuel;
                while (smelter.GetFuel() < smelter.m_maxFuel && safety-- > 0)
                {
                    bool pulled = false;
                    for (int i = 0; i < inputs.Count; i++)
                    {
                        if (!UnlockedInventory.HaveItem(inputs[i].GetInventory(), fuelName, true))
                            continue;

                        if (!ContainerAccess.TryGetFreshWriteInventory(inputs[i], out Inventory freshInv))
                            continue;

                        ItemDrop.ItemData freshFuel = UnlockedInventory.FindItem(freshInv, fuelName, true);
                        if (freshFuel == null)
                            continue;

                        if (UnlockedInventory.RemoveItem(freshInv, freshFuel, 1) != 1)
                            continue;

                        smelter.m_nview.InvokeRPC("RPC_AddFuel");
                        pulled = true;
                        break;
                    }
                    if (!pulled)
                        break;
                }
            }

            private static bool HasAnyCookableOre(Smelter smelter, bool isKiln, Inventory inv) => FindCookableOre(smelter, isKiln, inv) != null;

            private static ItemDrop.ItemData FindCookableOre(Smelter smelter, bool isKiln, Inventory inv)
            {
                return FindCookableOre(smelter, isKiln, inv, out _);
            }

            private static ItemDrop.ItemData FindCookableOre(Smelter smelter, bool isKiln, Inventory inv, out string prefabName)
            {
                prefabName = null;
                if (inv == null || smelter.m_conversion == null)
                    return null;

                if (isKiln && SmartStoragePlugin.KilnRegularWoodOnly.Value)
                {
                    foreach (var conv in smelter.m_conversion)
                    {
                        if (conv?.m_from != null && conv.m_from.gameObject.name == "Wood")
                        {
                            var wood = UnlockedInventory.FindItem(inv, conv.m_from.m_itemData.m_shared.m_name, true);
                            if (wood != null)
                                prefabName = wood.m_dropPrefab != null ? wood.m_dropPrefab.name : conv.m_from.gameObject.name;
                            return wood;
                        }
                    }
                }

                foreach (var conv in smelter.m_conversion)
                {
                    if (conv?.m_from == null) continue;
                    var found = UnlockedInventory.FindItem(inv, conv.m_from.m_itemData.m_shared.m_name, true);
                    if (found == null) continue;
                    string candidateName = found.m_dropPrefab != null ? found.m_dropPrefab.name : conv.m_from.gameObject.name;
                    if (!string.IsNullOrEmpty(candidateName) && smelter.IsItemAllowed(candidateName))
                    {
                        prefabName = candidateName;
                        return found;
                    }
                }
                return null;
            }
        }

        [HarmonyPatch(typeof(Smelter), "Spawn")]
        private static class SmelterSpawnPatch
        {
            private static bool Prefix(Smelter __instance, string ore, ref int stack)
            {
                if (__instance == null || stack <= 0 || __instance.m_nview == null || !__instance.m_nview.IsValid())
                    return true;

                bool isKiln = IsKiln(__instance);
                if (isKiln ? !SmartStoragePlugin.KilnAutoEnabled.Value : !SmartStoragePlugin.SmelterAutoEnabled.Value)
                    return true;

                Player player = Player.m_localPlayer;
                if (player == null)
                    return true;

                Smelter.ItemConversion conv = null;
                foreach (var c in __instance.m_conversion)
                {
                    if (c?.m_from != null && c.m_from.gameObject.name == ore)
                    {
                        conv = c;
                        break;
                    }
                }
                if (conv == null || conv.m_to == null)
                    return true;

                PushItemToChests(__instance.m_nview, __instance.transform.position,
                    SmartStoragePlugin.FactoryChestRadius.Value, conv.m_to.gameObject, stack, player, out int pushed);

                stack -= pushed;
                return stack > 0;
            }
        }

        // =====================================================================
        // 2. COOKING STATION & OVEN
        // =====================================================================
        [HarmonyPatch(typeof(CookingStation), "UpdateCooking")]
        private static class CookingUpdatePatch
        {
            private static void Prefix(CookingStation __instance)
            {
                if (!SmartStoragePlugin.GlobalAutoOutputEnabled.Value ||
                    !SmartStoragePlugin.CookingStationAutoEnabled.Value ||
                    __instance == null ||
                    __instance.m_slots == null ||
                    __instance.m_nview == null ||
                    !__instance.m_nview.IsValid() ||
                    !__instance.m_nview.IsOwner() ||
                    !FactoryLinkingManager.IsAutoOutputEnabled(__instance.m_nview))
                {
                    return;
                }

                Player player = Player.m_localPlayer;
                if (player == null || ZNetScene.instance == null)
                    return;

                // Only auto-harvest cooked items BEFORE UpdateCooking can burn them if an Output chest is linked.
                var linkedOutputs = FactoryLinkingManager.GetLinkedIds(__instance.m_nview, false);
                if (linkedOutputs.Count == 0)
                    return;

                for (int i = 0; i < __instance.m_slots.Length; i++)
                {
                    __instance.GetSlot(i, out string slotItem, out float cookedTime, out CookingStation.Status status, out _);
                    if (string.IsNullOrEmpty(slotItem))
                        continue;

                    if (status == CookingStation.Status.Done)
                    {
                        GameObject donePrefab = ZNetScene.instance.GetPrefab(slotItem);
                        if (donePrefab != null &&
                            PushItemToChests(__instance.m_nview, __instance.transform.position,
                                SmartStoragePlugin.FactoryChestRadius.Value, donePrefab, 1, player, out int pushed) &&
                            pushed >= 1)
                        {
                            __instance.SetSlot(i, string.Empty, 0f, CookingStation.Status.NotDone, false, 0L);
                        }
                    }
                    else if (status == CookingStation.Status.NotDone)
                    {
                        var conv = FindConversionByFromName(__instance, slotItem);
                        if (conv != null && conv.m_to != null && cookedTime >= conv.m_cookTime)
                        {
                            if (PushItemToChests(__instance.m_nview, __instance.transform.position,
                                    SmartStoragePlugin.FactoryChestRadius.Value, conv.m_to.gameObject, 1, player, out int pushed) &&
                                pushed >= 1)
                            {
                                __instance.SetSlot(i, string.Empty, 0f, CookingStation.Status.NotDone, false, 0L);
                            }
                        }
                    }
                }
            }

            private static CookingStation.ItemConversion FindConversionByFromName(CookingStation cs, string fromPrefabName)
            {
                if (cs?.m_conversion == null || string.IsNullOrEmpty(fromPrefabName))
                    return null;
                for (int i = 0; i < cs.m_conversion.Count; i++)
                {
                    var conv = cs.m_conversion[i];
                    if (conv?.m_from != null && conv.m_from.gameObject.name == fromPrefabName)
                        return conv;
                }
                return null;
            }

            private static void Postfix(CookingStation __instance)
            {
                if (!SmartStoragePlugin.GlobalAutoInputEnabled.Value || !SmartStoragePlugin.CookingStationAutoEnabled.Value || __instance == null)
                    return;
                if (__instance.m_nview == null || !__instance.m_nview.IsValid() || !__instance.m_nview.IsOwner())
                    return;

                Player player = Player.m_localPlayer;
                if (player == null)
                    return;

                var inputs = FactoryLinkingManager.ResolveInputContainers(
                    __instance.m_nview, __instance.transform.position, SmartStoragePlugin.FactoryChestRadius.Value, player);
                if (inputs.Count == 0)
                    return;

                if (__instance.m_fuelItem != null && __instance.m_maxFuel > 0 && __instance.GetFuel() < __instance.m_maxFuel)
                {
                    string fuelName = __instance.m_fuelItem.m_itemData.m_shared.m_name;
                    int safety = __instance.m_maxFuel;
                    while (__instance.GetFuel() < __instance.m_maxFuel && safety-- > 0)
                    {
                        bool pulled = false;
                        for (int i = 0; i < inputs.Count; i++)
                        {
                            if (!UnlockedInventory.HaveItem(inputs[i].GetInventory(), fuelName, true))
                                continue;
                            if (!ContainerAccess.TryGetFreshWriteInventory(inputs[i], out Inventory freshInv))
                                continue;
                            var freshFuel = UnlockedInventory.FindItem(freshInv, fuelName, true);
                            if (freshFuel == null || UnlockedInventory.RemoveItem(freshInv, freshFuel, 1) != 1)
                                continue;
                            __instance.m_nview.InvokeRPC("RPC_AddFuel");
                            pulled = true;
                            break;
                        }
                        if (!pulled) break;
                    }
                }

                // Pull raw food into free slots
                int slotSafety = __instance.m_slots != null ? __instance.m_slots.Length : 4;
                while (HasFreeCookingSlot(__instance) && slotSafety-- > 0)
                {
                    bool pulled = false;
                    for (int i = 0; i < inputs.Count; i++)
                    {
                        ItemDrop.ItemData previewFood = FindCookable(__instance, inputs[i].GetInventory());
                        if (previewFood == null)
                            continue;

                        // Burning stations (Cooking Station & Stone Oven): pause pulling raw food
                        // if no Output chest is linked (RequireOutputChestForCooking) or linked Output is FULL.
                        ItemDrop outPrefab = FindCookingOutputPrefab(__instance, previewFood);
                        if (!FactoryLinkingManager.CanPullForOutput(__instance.m_nview, player, outPrefab, true, out _))
                            return;

                        if (!ContainerAccess.TryGetFreshWriteInventory(inputs[i], out Inventory freshInv))
                            continue;
                        var freshFood = FindCookable(__instance, freshInv, out string prefabName);
                        if (freshFood == null || string.IsNullOrEmpty(prefabName))
                            continue;
                        bool cheated = freshFood.m_cheated;
                        if (UnlockedInventory.RemoveItem(freshInv, freshFood, 1) != 1)
                            continue;
                        __instance.m_nview.InvokeRPC("RPC_AddItem", prefabName, cheated);
                        pulled = true;
                        break;
                    }
                    if (!pulled) break;
                }
            }

            private static ItemDrop FindCookingOutputPrefab(CookingStation cs, ItemDrop.ItemData inputItem)
            {
                if (cs?.m_conversion == null || inputItem?.m_shared == null)
                    return null;
                string name = inputItem.m_shared.m_name;
                for (int i = 0; i < cs.m_conversion.Count; i++)
                {
                    var conv = cs.m_conversion[i];
                    if (conv?.m_from?.m_itemData?.m_shared?.m_name == name)
                        return conv.m_to;
                }
                return null;
            }

            private static bool HasFreeCookingSlot(CookingStation cs)
            {
                if (cs.m_slots == null || cs.m_nview == null || !cs.m_nview.IsValid())
                    return false;
                ZDO zdo = cs.m_nview.GetZDO();
                for (int i = 0; i < cs.m_slots.Length; i++)
                {
                    if (string.IsNullOrEmpty(zdo.GetString("slot" + i, string.Empty)))
                        return true;
                }
                return false;
            }

            private static ItemDrop.ItemData FindCookable(CookingStation cs, Inventory inv)
            {
                return FindCookable(cs, inv, out _);
            }

            private static ItemDrop.ItemData FindCookable(CookingStation cs, Inventory inv, out string prefabName)
            {
                prefabName = null;
                if (inv == null || cs.m_conversion == null)
                    return null;
                foreach (var conv in cs.m_conversion)
                {
                    if (conv?.m_from == null) continue;
                    var item = UnlockedInventory.FindItem(inv, conv.m_from.m_itemData.m_shared.m_name, true);
                    if (item == null) continue;
                    string candidateName = item.m_dropPrefab != null ? item.m_dropPrefab.name : conv.m_from.gameObject.name;
                    if (!string.IsNullOrEmpty(candidateName) && cs.IsItemAllowed(candidateName))
                    {
                        prefabName = candidateName;
                        return item;
                    }
                }
                return null;
            }
        }

        [HarmonyPatch(typeof(CookingStation), "SpawnItem")]
        private static class CookingSpawnPatch
        {
            private static bool Prefix(CookingStation __instance, string name)
            {
                if (!SmartStoragePlugin.CookingStationAutoEnabled.Value || __instance == null || string.IsNullOrEmpty(name))
                    return true;
                if (__instance.m_nview == null || !__instance.m_nview.IsValid() || ZNetScene.instance == null)
                    return true;

                Player player = Player.m_localPlayer;
                GameObject prefab = ZNetScene.instance.GetPrefab(name);
                if (player == null || prefab == null)
                    return true;

                if (PushItemToChests(__instance.m_nview, __instance.transform.position,
                    SmartStoragePlugin.FactoryChestRadius.Value, prefab, 1, player, out int pushed) && pushed >= 1)
                {
                    return false;
                }
                return true;
            }
        }

        // =====================================================================
        // 3. FERMENTER
        // =====================================================================
        [HarmonyPatch(typeof(Fermenter), "SlowUpdate")]
        private static class FermenterUpdatePatch
        {
            private static void Postfix(Fermenter __instance)
            {
                if (!SmartStoragePlugin.FermenterAutoEnabled.Value || __instance == null)
                    return;
                if (__instance.m_nview == null || !__instance.m_nview.IsValid() || !__instance.m_nview.IsOwner())
                    return;

                Player player = Player.m_localPlayer;
                if (player == null)
                    return;

                ZDO zdo = __instance.m_nview.GetZDO();
                string content = zdo.GetString(ZDOVars.s_content, string.Empty);
                Fermenter.Status status = __instance.GetStatus();

                if (!string.IsNullOrEmpty(content) && status == Fermenter.Status.Ready && FactoryLinkingManager.IsAutoOutputEnabled(__instance.m_nview))
                {
                    foreach (var conv in __instance.m_conversion)
                    {
                        if (conv?.m_from != null && conv.m_to != null && conv.m_from.gameObject.name == content)
                        {
                            if (PushItemToChests(__instance.m_nview, __instance.transform.position,
                                SmartStoragePlugin.FactoryChestRadius.Value, conv.m_to.gameObject, conv.m_producedItems, player, out int pushed)
                                && pushed >= conv.m_producedItems)
                            {
                                zdo.Set(ZDOVars.s_content, string.Empty);
                                zdo.Set("status", (int)Fermenter.Status.Empty);
                                zdo.Set(ZDOVars.s_startTime, 0L);
                                content = string.Empty;
                            }
                            break;
                        }
                    }
                }

                if (string.IsNullOrEmpty(content) && SmartStoragePlugin.GlobalAutoInputEnabled.Value)
                {
                    var inputs = FactoryLinkingManager.ResolveInputContainers(
                        __instance.m_nview, __instance.transform.position, SmartStoragePlugin.FactoryChestRadius.Value, player);
                    for (int i = 0; i < inputs.Count; i++)
                    {
                        if (FindFermentable(__instance, inputs[i].GetInventory()) == null)
                            continue;
                        if (!ContainerAccess.TryGetFreshWriteInventory(inputs[i], out Inventory freshInv))
                            continue;
                        var freshItem = FindFermentable(__instance, freshInv, out string prefabName);
                        if (freshItem == null || string.IsNullOrEmpty(prefabName))
                            continue;
                        int hash = prefabName.GetStableHashCode();
                        bool cheated = freshItem.m_cheated;
                        if (UnlockedInventory.RemoveItem(freshInv, freshItem, 1) != 1)
                            continue;
                        __instance.m_nview.InvokeRPC("RPC_AddItem", hash, cheated);
                        break;
                    }
                }
            }

            private static ItemDrop.ItemData FindFermentable(Fermenter f, Inventory inv)
            {
                return FindFermentable(f, inv, out _);
            }

            private static ItemDrop.ItemData FindFermentable(Fermenter f, Inventory inv, out string prefabName)
            {
                prefabName = null;
                if (inv == null || f.m_conversion == null)
                    return null;
                foreach (var conv in f.m_conversion)
                {
                    if (conv?.m_from == null) continue;
                    var item = UnlockedInventory.FindItem(inv, conv.m_from.m_itemData.m_shared.m_name, true);
                    if (item != null && f.IsItemAllowed(item))
                    {
                        prefabName = item.m_dropPrefab != null ? item.m_dropPrefab.name : conv.m_from.gameObject.name;
                        return item;
                    }
                }
                return null;
            }
        }

        // =====================================================================
        // 4. BEEHIVE
        // =====================================================================
        [HarmonyPatch(typeof(Beehive), "UpdateBees")]
        private static class BeehiveUpdatePatch
        {
            private static void Postfix(Beehive __instance)
            {
                if (!SmartStoragePlugin.BeehiveAutoEnabled.Value || __instance == null)
                    return;
                if (__instance.m_nview == null || !__instance.m_nview.IsValid() || !__instance.m_nview.IsOwner())
                    return;

                int level = __instance.GetHoneyLevel();
                Player player = Player.m_localPlayer;
                if (level <= 0 || player == null || __instance.m_honeyItem == null)
                    return;

                if (PushItemToChests(__instance.m_nview, __instance.transform.position,
                    SmartStoragePlugin.FactoryChestRadius.Value, __instance.m_honeyItem.gameObject, level, player, out int pushed)
                    && pushed > 0)
                {
                    if (pushed >= level)
                        AccessTools.Method(typeof(Beehive), "ResetLevel")?.Invoke(__instance, null);
                    else
                        __instance.m_nview.GetZDO().Set(ZDOVars.s_level, level - pushed);
                }
            }
        }

        // =====================================================================
        // 5. SAP COLLECTOR (MISTLANDS)
        // =====================================================================
        [HarmonyPatch(typeof(SapCollector), "UpdateTick")]
        private static class SapCollectorUpdatePatch
        {
            private static void Postfix(SapCollector __instance)
            {
                if (!SmartStoragePlugin.SapCollectorAutoEnabled.Value || __instance == null)
                    return;
                if (__instance.m_nview == null || !__instance.m_nview.IsValid() || !__instance.m_nview.IsOwner())
                    return;

                int level = __instance.GetLevel();
                Player player = Player.m_localPlayer;
                if (level <= 0 || player == null || __instance.m_spawnItem == null)
                    return;

                if (PushItemToChests(__instance.m_nview, __instance.transform.position,
                    SmartStoragePlugin.FactoryChestRadius.Value, __instance.m_spawnItem.gameObject, level, player, out int pushed)
                    && pushed > 0)
                {
                    if (pushed >= level)
                        AccessTools.Method(typeof(SapCollector), "ResetLevel")?.Invoke(__instance, null);
                    else
                        __instance.m_nview.GetZDO().Set(ZDOVars.s_level, level - pushed);
                }
            }
        }

        // =====================================================================
        // 5b. WISP FOUNTAIN (MISTLANDS)
        // =====================================================================
        [HarmonyPatch(typeof(WispSpawner), "UpdateDemister")]
        private static class WispSpawnerUpdatePatch
        {
            private static readonly System.Collections.Generic.Dictionary<int, float> LastScanTime = new();
            private static readonly Collider[] WispHits = new Collider[64];

            private static void Postfix(WispSpawner __instance)
            {
                if (!SmartStoragePlugin.WispSpawnerAutoEnabled.Value || !SmartStoragePlugin.GlobalAutoOutputEnabled.Value || __instance == null)
                    return;

                ZNetView nview = FactoryLinkingManager.GetWispSpawnerNView(__instance);
                if (nview == null || !nview.IsValid() || !nview.IsOwner())
                    return;

                int id = __instance.GetInstanceID();
                float now = Time.time;
                if (LastScanTime.TryGetValue(id, out float prev) && now - prev < 1.0f)
                    return;
                LastScanTime[id] = now;

                if (!FactoryLinkingManager.IsAutoOutputEnabled(nview))
                    return;

                bool hasLinkedOutput = FactoryLinkingManager.GetLinkedIds(nview, input: false).Count > 0;
                if (!hasLinkedOutput && !SmartStoragePlugin.AllowUnlinkedAutoFallback.Value)
                    return;

                Player player = Player.m_localPlayer;
                if (player == null)
                    return;

                Vector3 origin = __instance.m_spawnPoint != null ? __instance.m_spawnPoint.position : __instance.transform.position;
                float searchRadius = Mathf.Max(8f, __instance.m_maxSpawnedArea);
                int count = Physics.OverlapSphereNonAlloc(origin, searchRadius, WispHits, ~0, QueryTriggerInteraction.Collide);

                for (int i = 0; i < count; i++)
                {
                    Collider col = WispHits[i];
                    if (col == null)
                        continue;

                    Pickable pickable = col.GetComponentInParent<Pickable>();
                    if (pickable != null && pickable.m_itemPrefab != null && pickable.m_nview != null && pickable.m_nview.IsValid() && !pickable.GetPicked())
                    {
                        string itemName = pickable.m_itemPrefab.name;
                        if (!string.Equals(itemName, "Wisp", StringComparison.OrdinalIgnoreCase))
                            continue;

                        int amount = Mathf.Max(1, pickable.m_amount);
                        if (PushItemToChests(nview, origin, SmartStoragePlugin.FactoryChestRadius.Value,
                            pickable.m_itemPrefab, amount, player, out int pushed) && pushed > 0)
                        {
                            pickable.m_nview.ClaimOwnership();
                            if (ZNetScene.instance != null)
                                ZNetScene.instance.Destroy(pickable.gameObject);
                        }
                        continue;
                    }

                    ItemDrop drop = col.GetComponentInParent<ItemDrop>();
                    if (drop != null && drop.m_itemData != null && drop.m_nview != null && drop.m_nview.IsValid())
                    {
                        GameObject prefab = drop.m_itemData.m_dropPrefab ?? (ZNetScene.instance != null ? ZNetScene.instance.GetPrefab("Wisp") : null);
                        if (prefab == null || !string.Equals(prefab.name, "Wisp", StringComparison.OrdinalIgnoreCase))
                            continue;

                        int stack = Mathf.Max(1, drop.m_itemData.m_stack);
                        if (PushItemToChests(nview, origin, SmartStoragePlugin.FactoryChestRadius.Value,
                            prefab, stack, player, out int pushed) && pushed > 0)
                        {
                            drop.m_nview.ClaimOwnership();
                            if (pushed >= stack)
                            {
                                if (ZNetScene.instance != null)
                                    ZNetScene.instance.Destroy(drop.gameObject);
                            }
                            else
                            {
                                drop.SetStack(stack - pushed);
                            }
                        }
                    }
                }
            }
        }

        // =====================================================================
        // 6. FIREPLACE / HEARTH / BONFIRE / TORCHES
        // =====================================================================
        [HarmonyPatch(typeof(Fireplace), "UpdateFireplace")]
        private static class FireplaceUpdatePatch
        {
            private static void Postfix(Fireplace __instance)
            {
                if (!SmartStoragePlugin.GlobalAutoInputEnabled.Value || !SmartStoragePlugin.FireplaceAutoEnabled.Value || __instance == null)
                    return;

                ZNetView nview = Traverse.Create(__instance).Field("m_nview").GetValue<ZNetView>();
                if (nview == null || !nview.IsValid() || !nview.IsOwner() || __instance.m_fuelItem == null)
                    return;

                float curFuel = nview.GetZDO().GetFloat(ZDOVars.s_fuel, 0f);
                if (curFuel >= __instance.m_maxFuel - 0.99f)
                    return;

                Player player = Player.m_localPlayer;
                if (player == null)
                    return;

                string fuelName = __instance.m_fuelItem.m_itemData.m_shared.m_name;
                var inputs = FactoryLinkingManager.ResolveInputContainers(
                    nview, __instance.transform.position, SmartStoragePlugin.FactoryChestRadius.Value, player);

                for (int i = 0; i < inputs.Count; i++)
                {
                    if (!UnlockedInventory.HaveItem(inputs[i].GetInventory(), fuelName, true))
                        continue;
                    if (!ContainerAccess.TryGetFreshWriteInventory(inputs[i], out Inventory freshInv))
                        continue;
                    var freshFuel = UnlockedInventory.FindItem(freshInv, fuelName, true);
                    if (freshFuel == null || UnlockedInventory.RemoveItem(freshInv, freshFuel, 1) != 1)
                        continue;
                    nview.InvokeRPC("RPC_AddFuel");
                    break;
                }
            }
        }

        // =====================================================================
        // 7. TAMED ANIMAL FEEDER (RESPECTS LOCKED ITEMS & POST-CLAIM REFRESH)
        // =====================================================================
        [HarmonyPatch(typeof(MonsterAI), "UpdateConsumeItem")]
        private static class AnimalFeederPatch
        {
            private static void Postfix(MonsterAI __instance)
            {
                if (!SmartStoragePlugin.AnimalFeederEnabled.Value
                    || __instance == null
                    || __instance.m_consumeTarget != null)
                    return;

                Character ch = __instance.GetComponent<Character>();
                if (ch == null || (!ch.IsTamed() && ch.GetComponent<Tameable>() == null))
                    return;

                Player player = Player.m_localPlayer;
                if (player == null)
                    return;

                string animalType = FactoryLinkingManager.GetAnimalTypeKey(ch);
                bool allowFallback = SmartStoragePlugin.AllowUnlinkedAutoFallback.Value;

                var chests = ContainerAccess.Find(__instance.transform.position, SmartStoragePlugin.AnimalFeederRadius.Value, player);
                for (int i = 0; i < chests.Count; i++)
                {
                    bool explicitlyLinked = FactoryLinkingManager.ChestLinksAnimalType(chests[i], animalType);
                    if (!explicitlyLinked && !allowFallback)
                        continue;

                    if (!HasEdibleUnlocked(__instance, chests[i].GetInventory()))
                        continue;

                    if (!ContainerAccess.TryGetFreshWriteInventory(chests[i], out Inventory freshInv))
                        continue;

                    ItemDrop.ItemData freshFood = FindEdibleUnlocked(__instance, freshInv);
                    if (freshFood == null || freshFood.m_dropPrefab == null)
                        continue;

                    if (UnlockedInventory.RemoveItem(freshInv, freshFood, 1) != 1)
                        continue;

                    ItemDrop spawned = ItemDrop.DropItem(freshFood, 1, __instance.transform.position + Vector3.up * 0.5f, Quaternion.identity);
                    if (spawned != null)
                    {
                        spawned.OnPlayerDrop();
                        __instance.m_consumeTarget = spawned;
                    }
                    return;
                }
            }

            private static bool HasEdibleUnlocked(MonsterAI ai, Inventory inv) => FindEdibleUnlocked(ai, inv) != null;

            private static ItemDrop.ItemData FindEdibleUnlocked(MonsterAI ai, Inventory inv)
            {
                if (inv == null) return null;
                var items = inv.GetAllItems();
                for (int i = 0; i < items.Count; i++)
                {
                    ItemDrop.ItemData item = items[i];
                    if (item != null && !ItemFlags.IsLocked(item) && item.m_dropPrefab != null && ai.CanConsume(item))
                        return item;
                }
                return null;
            }
        }
    }
}
