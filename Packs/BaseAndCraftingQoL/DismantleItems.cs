using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BaseAndCraftingQoL
{
    internal static class DismantleItemsManager
    {
        private struct RefundEntry
        {
            public ItemDrop Resource;
            public int Amount;
        }

        private static Button _tabDismantle;
        private static InventoryGui _ownerGui;
        private static bool _inDismantleTab;
        private static float _tabLeftEdge;
        private static float _tabTotalWidth;
        private static readonly FieldInfo AvailableRecipesField = AccessTools.Field(typeof(InventoryGui), "m_availableRecipes");
        private static readonly FieldInfo SelectedRecipeField = AccessTools.Field(typeof(InventoryGui), "m_selectedRecipe");
        private static readonly FieldInfo RecipeListBaseSizeField = AccessTools.Field(typeof(InventoryGui), "m_recipeListBaseSize");
        private static readonly MethodInfo UpdateCraftingPanelMethod = AccessTools.Method(typeof(InventoryGui), "UpdateCraftingPanel", new[] { typeof(bool) });
        private static readonly MethodInfo OnSelectedRecipeMethod = AccessTools.Method(typeof(InventoryGui), "OnSelectedRecipe", new[] { typeof(GameObject) });
        private static readonly MethodInfo SetRecipeMethod = AccessTools.Method(typeof(InventoryGui), "SetRecipe", new[] { typeof(int), typeof(bool) });

        private static readonly Type RecipeDataPairType = typeof(InventoryGui).GetNestedType("RecipeDataPair", BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo PairRecipeField = RecipeDataPairType?.GetField("<Recipe>k__BackingField", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly FieldInfo PairItemField = RecipeDataPairType?.GetField("<ItemData>k__BackingField", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly FieldInfo PairElementField = RecipeDataPairType?.GetField("<InterfaceElement>k__BackingField", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly FieldInfo PairCanCraftField = RecipeDataPairType?.GetField("<CanCraft>k__BackingField", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly PropertyInfo PairRecipeProp = RecipeDataPairType?.GetProperty("Recipe");
        private static readonly PropertyInfo PairItemProp = RecipeDataPairType?.GetProperty("ItemData");
        private static readonly PropertyInfo PairElementProp = RecipeDataPairType?.GetProperty("InterfaceElement");

        private static object CreatePair(Recipe recipe, ItemDrop.ItemData item, GameObject element, bool canCraft)
        {
            if (RecipeDataPairType == null)
                return null;
            object pair = Activator.CreateInstance(RecipeDataPairType);
            PairRecipeField?.SetValue(pair, recipe);
            PairItemField?.SetValue(pair, item);
            PairElementField?.SetValue(pair, element);
            PairCanCraftField?.SetValue(pair, canCraft);
            return pair;
        }

        private static (Recipe recipe, ItemDrop.ItemData item) ReadSelectedPair(InventoryGui gui)
        {
            object pair = SelectedRecipeField?.GetValue(gui);
            if (pair == null)
                return (null, null);
            return (PairRecipeProp?.GetValue(pair, null) as Recipe, PairItemProp?.GetValue(pair, null) as ItemDrop.ItemData);
        }

        public static bool IsDismantleTabActive(InventoryGui gui)
        {
            return BaseAndCraftingQoLPlugin.DismantleItemsEnabled.Value && _inDismantleTab && gui == _ownerGui;
        }

        public static void EnsureTab(InventoryGui gui)
        {
            if (!BaseAndCraftingQoLPlugin.DismantleItemsEnabled.Value || gui == null || gui.m_tabCraft == null || gui.m_tabUpgrade == null)
                return;

            if (_ownerGui == gui && _tabDismantle != null)
                return;

            _ownerGui = gui;
            _inDismantleTab = false;

            RectTransform craftRt = gui.m_tabCraft.GetComponent<RectTransform>();
            RectTransform upgRt = gui.m_tabUpgrade.GetComponent<RectTransform>();
            Transform parent = gui.m_tabUpgrade.transform.parent;
            if (craftRt == null || upgRt == null || parent == null)
                return;

            // Compute total horizontal span covered by Craft + Upgrade tabs so tabs fill cleanly.
            float leftEdge = Mathf.Min(craftRt.anchoredPosition.x - craftRt.rect.width * craftRt.pivot.x,
                                       upgRt.anchoredPosition.x - upgRt.rect.width * upgRt.pivot.x);
            float rightEdge = Mathf.Max(craftRt.anchoredPosition.x + craftRt.rect.width * (1f - craftRt.pivot.x),
                                        upgRt.anchoredPosition.x + upgRt.rect.width * (1f - upgRt.pivot.x));
            _tabLeftEdge = leftEdge;
            _tabTotalWidth = Mathf.Max(180f, rightEdge - leftEdge);

            GameObject clone = UnityEngine.Object.Instantiate(gui.m_tabUpgrade.gameObject, parent, false);
            clone.name = "Dismantle";
            clone.SetActive(true);

            _tabDismantle = clone.GetComponent<Button>();
            _tabDismantle.onClick = new Button.ButtonClickedEvent();
            _tabDismantle.onClick.AddListener(() => OnTabDismantlePressed(gui));
            _tabDismantle.interactable = true;

            TMP_Text label = clone.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                // Remove Localize component if present so Valheim doesn't overwrite our label.
                Localize loc = label.GetComponent<Localize>();
                if (loc != null)
                    UnityEngine.Object.Destroy(loc);
                label.text = "DISMANTLE";
                label.margin = new Vector4(4f, 0f, 4f, 0f);
                label.enableAutoSizing = true;
                label.fontSizeMin = 8f;
                label.fontSizeMax = 13f;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.overflowMode = TextOverflowModes.Truncate;
            }

            // Enable auto-sizing gently on sibling tab labels so 3-tab width never truncates.
            TMP_Text craftLbl = gui.m_tabCraft.GetComponentInChildren<TMP_Text>(true);
            if (craftLbl != null) { craftLbl.margin = new Vector4(4f, 0f, 4f, 0f); craftLbl.enableAutoSizing = true; craftLbl.fontSizeMin = 8f; craftLbl.fontSizeMax = 13f; }
            TMP_Text upgLbl = gui.m_tabUpgrade.GetComponentInChildren<TMP_Text>(true);
            if (upgLbl != null) { upgLbl.margin = new Vector4(4f, 0f, 4f, 0f); upgLbl.enableAutoSizing = true; upgLbl.fontSizeMin = 8f; upgLbl.fontSizeMax = 13f; }

            ReflowTabs(gui);
        }

        public static void ReflowTabs(InventoryGui gui)
        {
            if (gui == null || _tabDismantle == null || gui.m_tabCraft == null || gui.m_tabUpgrade == null)
                return;
            if (!BaseAndCraftingQoLPlugin.DismantleItemsEnabled.Value)
            {
                _tabDismantle.gameObject.SetActive(false);
                return;
            }

            _tabDismantle.gameObject.SetActive(true);
            RectTransform craftRt = gui.m_tabCraft.GetComponent<RectTransform>();
            RectTransform upgRt = gui.m_tabUpgrade.GetComponent<RectTransform>();
            RectTransform disRt = _tabDismantle.GetComponent<RectTransform>();
            if (craftRt == null || upgRt == null || disRt == null)
                return;

            float gap = 0f;
            if (gui.m_tabUpgrade.gameObject.activeSelf)
            {
                float tabWidth = (_tabTotalWidth - gap * 2f) / 3f;
                SetTabRect(craftRt, _tabLeftEdge + tabWidth * craftRt.pivot.x, tabWidth);
                SetTabRect(upgRt, _tabLeftEdge + tabWidth + gap + tabWidth * upgRt.pivot.x, tabWidth);
                SetTabRect(disRt, _tabLeftEdge + (tabWidth + gap) * 2f + tabWidth * disRt.pivot.x, tabWidth);
            }
            else
            {
                // Hand-crafting hides Upgrade; span Craft + Dismantle cleanly with zero gap.
                float tabWidth = (_tabTotalWidth - gap) / 2f;
                SetTabRect(craftRt, _tabLeftEdge + tabWidth * craftRt.pivot.x, tabWidth);
                SetTabRect(disRt, _tabLeftEdge + tabWidth + gap + tabWidth * disRt.pivot.x, tabWidth);
            }
        }

        private static void SetTabRect(RectTransform rt, float anchoredX, float width)
        {
            Vector2 pos = rt.anchoredPosition;
            pos.x = anchoredX;
            rt.anchoredPosition = pos;
            Vector2 size = rt.sizeDelta;
            size.x = width;
            rt.sizeDelta = size;
        }

        public static void OnTabDismantlePressed(InventoryGui gui)
        {
            if (gui == null || !BaseAndCraftingQoLPlugin.DismantleItemsEnabled.Value)
                return;

            EnsureTab(gui);
            _inDismantleTab = true;
            gui.m_tabCraft.interactable = true;
            gui.m_tabUpgrade.interactable = true;
            if (_tabDismantle != null)
            {
                _tabDismantle.gameObject.SetActive(true);
                _tabDismantle.interactable = false;
            }

            UpdateCraftingPanelMethod?.Invoke(gui, new object[] { false });
        }

        public static void DeactivateDismantleTab(InventoryGui gui)
        {
            if (!_inDismantleTab)
                return;
            _inDismantleTab = false;
            if (_tabDismantle != null)
                _tabDismantle.interactable = true;
        }

        private static List<RefundEntry> ComputeRefunds(Recipe recipe, ItemDrop.ItemData item)
        {
            var result = new List<RefundEntry>();
            if (recipe == null || item == null || recipe.m_resources == null)
                return result;

            float ratio = Mathf.Clamp01(BaseAndCraftingQoLPlugin.DismantleRefundRatio.Value);
            if (ratio <= 0f)
                return result;

            var totals = new Dictionary<ItemDrop, int>();
            for (int i = 0; i < recipe.m_resources.Length; i++)
            {
                Piece.Requirement req = recipe.m_resources[i];
                if (req == null || req.m_resItem == null)
                    continue;

                int total = Mathf.Max(0, req.m_amount);
                for (int q = 2; q <= item.m_quality; q++)
                    total += Mathf.Max(0, req.GetAmount(q));

                if (total <= 0)
                    continue;

                if (totals.TryGetValue(req.m_resItem, out int existing))
                    totals[req.m_resItem] = existing + total;
                else
                    totals[req.m_resItem] = total;
            }

            foreach (var kv in totals)
            {
                int refund = Mathf.FloorToInt(kv.Value * ratio);
                if (refund <= 0 && ratio >= 0.5f && kv.Value >= 1)
                    refund = 1;
                if (refund > 0)
                    result.Add(new RefundEntry { Resource = kv.Key, Amount = refund });
            }

            return result;
        }

        private static Recipe FindMatchingRecipe(ItemDrop.ItemData item, CraftingStation currentStation)
        {
            if (item == null || item.m_shared == null || ObjectDB.instance == null || ObjectDB.instance.m_recipes == null)
                return null;

            string sharedName = item.m_shared.m_name;
            if (string.IsNullOrEmpty(sharedName))
                return null;

            List<Recipe> all = ObjectDB.instance.m_recipes;
            for (int i = 0; i < all.Count; i++)
            {
                Recipe r = all[i];
                if (r == null || r.m_item == null || r.m_item.m_itemData?.m_shared == null)
                    continue;
                if (!string.Equals(r.m_item.m_itemData.m_shared.m_name, sharedName, StringComparison.Ordinal))
                    continue;

                bool stationMatches;
                if (currentStation == null)
                {
                    stationMatches = r.m_craftingStation == null;
                }
                else
                {
                    stationMatches =
                        (r.m_craftingStation != null && string.Equals(r.m_craftingStation.m_name, currentStation.m_name, StringComparison.Ordinal)) ||
                        (r.m_repairStation != null && string.Equals(r.m_repairStation.m_name, currentStation.m_name, StringComparison.Ordinal));
                }

                if (!stationMatches)
                    continue;

                if (item.m_stack < Mathf.Max(1, r.m_amount))
                    continue;

                if (ComputeRefunds(r, item).Count > 0)
                    return r;
            }

            return null;
        }

        public static bool PopulateDismantleList(InventoryGui gui)
        {
            if (!IsDismantleTabActive(gui) || gui.m_recipeListRoot == null || gui.m_recipeElementPrefab == null)
                return true;

            Player player = Player.m_localPlayer;
            if (player == null)
                return false;

            var avail = AvailableRecipesField?.GetValue(gui) as System.Collections.IList;
            if (avail == null || RecipeDataPairType == null)
                return true;

            // Destroy existing list elements cleanly
            for (int i = 0; i < avail.Count; i++)
            {
                GameObject oldEl = avail[i] != null ? PairElementProp?.GetValue(avail[i], null) as GameObject : null;
                if (oldEl != null)
                    UnityEngine.Object.Destroy(oldEl);
            }
            avail.Clear();

            CraftingStation station = player.GetCurrentCraftingStation();
            bool allowConsumables = BaseAndCraftingQoLPlugin.DismantleAllowConsumables.Value;
            List<ItemDrop.ItemData> items = player.GetInventory().GetAllItems();

            for (int i = 0; i < items.Count; i++)
            {
                ItemDrop.ItemData item = items[i];
                if (item == null || item.m_equipped || item.m_shared == null)
                    continue;
                if (item.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Trophy)
                    continue;
                if (!allowConsumables && item.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Consumable)
                    continue;

                Recipe recipe = FindMatchingRecipe(item, station);
                if (recipe == null)
                    continue;

                GameObject element = UnityEngine.Object.Instantiate(gui.m_recipeElementPrefab, gui.m_recipeListRoot);
                element.SetActive(true);
                RectTransform rt = element.GetComponent<RectTransform>();
                float rowY = avail.Count * -gui.m_recipeListSpace;
                rt.anchoredPosition = new Vector2(0f, rowY);

                Image icon = element.transform.Find("icon")?.GetComponent<Image>();
                if (icon != null)
                {
                    icon.sprite = item.GetIcon();
                    icon.color = Color.white;
                }

                TMP_Text nameText = element.transform.Find("name")?.GetComponent<TMP_Text>();
                if (nameText != null)
                {
                    string localized = Localization.instance.Localize(item.m_shared.m_name);
                    if (recipe.m_amount > 1)
                        localized += $" x{recipe.m_amount}";
                    else if (item.m_quality > 1)
                        localized += $" ({item.m_quality})";
                    nameText.text = localized;
                    nameText.color = Color.white;
                }

                GameObject durGo = element.transform.Find("Durability")?.gameObject;
                if (durGo != null)
                    durGo.SetActive(item.m_shared.m_useDurability && item.m_durability < item.GetMaxDurability());
                GuiBar durBar = durGo != null ? durGo.GetComponent<GuiBar>() : null;
                if (durBar != null && item.m_shared.m_useDurability)
                    durBar.SetValue(item.GetDurabilityPercentage());

                TMP_Text qualityText = element.transform.Find("QualityLevel")?.GetComponent<TMP_Text>();
                if (qualityText != null)
                {
                    qualityText.gameObject.SetActive(item.m_quality > 1);
                    qualityText.text = item.m_quality.ToString();
                }

                Button btn = element.GetComponent<Button>();
                if (btn != null)
                {
                    GameObject capturedEl = element;
                    btn.onClick.AddListener(() => OnSelectedRecipeMethod?.Invoke(gui, new object[] { capturedEl }));
                }

                object pair = CreatePair(recipe, item, element, true);
                if (pair != null)
                    avail.Add(pair);
            }

            float baseSize = RecipeListBaseSizeField != null ? (float)RecipeListBaseSizeField.GetValue(gui) : 0f;
            float newHeight = Mathf.Max(baseSize, avail.Count * gui.m_recipeListSpace);
            gui.m_recipeListRoot.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, newHeight);

            if (avail.Count > 0)
                SetRecipeMethod?.Invoke(gui, new object[] { 0, false });
            else
                SetRecipeMethod?.Invoke(gui, new object[] { -1, false });

            return false;
        }

        public static void UpdateDismantleRecipeView(InventoryGui gui)
        {
            if (!IsDismantleTabActive(gui))
                return;

            var (recipe, item) = ReadSelectedPair(gui);

            if (gui.m_itemCraftType != null)
            {
                gui.m_itemCraftType.gameObject.SetActive(true);
                gui.m_itemCraftType.text = "Refunds";
            }

            TMP_Text btnLabel = gui.m_craftButton != null ? gui.m_craftButton.GetComponentInChildren<TMP_Text>(true) : null;
            if (btnLabel != null)
                btnLabel.text = "Dismantle";

            if (gui.m_upgradeItemQualityArrow != null)
                gui.m_upgradeItemQualityArrow.SetActive(false);
            if (gui.m_upgradeItemNextQuality != null)
                gui.m_upgradeItemNextQuality.gameObject.SetActive(false);

            if (recipe == null || item == null)
            {
                if (gui.m_craftButton != null)
                    gui.m_craftButton.interactable = false;
                if (btnLabel != null)
                    btnLabel.color = new Color(0.55f, 0.52f, 0.46f, 1f);
                HideRequirements(gui);
                return;
            }

            List<RefundEntry> refunds = ComputeRefunds(recipe, item);
            bool canDis = !item.m_equipped && refunds.Count > 0;
            if (gui.m_craftButton != null)
                gui.m_craftButton.interactable = canDis;
            if (btnLabel != null)
                btnLabel.color = canDis ? new Color(1f, 0.78f, 0.25f, 1f) : new Color(0.55f, 0.52f, 0.46f, 1f);

            if (gui.m_recipeRequirementList == null)
                return;

            for (int i = 0; i < gui.m_recipeRequirementList.Length; i++)
            {
                GameObject slot = gui.m_recipeRequirementList[i];
                if (slot == null) continue;

                if (i >= refunds.Count)
                {
                    slot.SetActive(false);
                    continue;
                }

                RefundEntry r = refunds[i];
                slot.SetActive(true);

                Image icon = slot.transform.Find("res_icon")?.GetComponent<Image>();
                if (icon != null)
                {
                    icon.sprite = r.Resource.m_itemData.GetIcon();
                    icon.color = Color.white;
                }

                TMP_Text name = slot.transform.Find("res_name")?.GetComponent<TMP_Text>();
                if (name != null)
                    name.text = Localization.instance.Localize(r.Resource.m_itemData.m_shared.m_name);

                TMP_Text amt = slot.transform.Find("res_amount")?.GetComponent<TMP_Text>();
                if (amt != null)
                {
                    amt.text = $"+{r.Amount}";
                    amt.color = new Color(0.56f, 0.93f, 0.56f, 1f);
                }

                UITooltip tip = slot.GetComponent<UITooltip>();
                if (tip != null)
                    tip.m_text = Localization.instance.Localize(r.Resource.m_itemData.m_shared.m_name);
            }
        }

        private static void HideRequirements(InventoryGui gui)
        {
            if (gui.m_recipeRequirementList == null) return;
            for (int i = 0; i < gui.m_recipeRequirementList.Length; i++)
            {
                if (gui.m_recipeRequirementList[i] != null)
                    gui.m_recipeRequirementList[i].SetActive(false);
            }
        }

        public static bool HandleDismantleClick(InventoryGui gui)
        {
            if (!IsDismantleTabActive(gui))
                return true;

            Player player = Player.m_localPlayer;
            if (player == null)
                return false;

            var (recipe, item) = ReadSelectedPair(gui);
            if (recipe == null || item == null || item.m_equipped)
                return false;

            Inventory inv = player.GetInventory();
            if (inv == null || !inv.ContainsItem(item))
                return false;

            int removeCount = Mathf.Max(1, recipe.m_amount);
            if (item.m_stack < removeCount)
                return false;

            List<RefundEntry> refunds = ComputeRefunds(recipe, item);
            if (refunds.Count == 0)
                return false;

            inv.RemoveItem(item, removeCount);

            Vector3 dropOrigin = player.transform.position + player.transform.forward * 0.8f + Vector3.up * 0.8f;
            for (int i = 0; i < refunds.Count; i++)
            {
                RefundEntry r = refunds[i];
                int remaining = r.Amount;
                int maxStack = Mathf.Max(1, r.Resource.m_itemData.m_shared.m_maxStackSize);
                string prefabName = r.Resource.gameObject.name;

                while (remaining > 0)
                {
                    int give = Mathf.Min(remaining, maxStack);
                    ItemDrop.ItemData added = inv.AddItem(prefabName, give, 1, 0, 0L, string.Empty, false, false);
                    if (added == null)
                    {
                        GameObject go = UnityEngine.Object.Instantiate(r.Resource.gameObject, dropOrigin, Quaternion.identity);
                        ItemDrop drop = go.GetComponent<ItemDrop>();
                        if (drop != null)
                            drop.SetStack(give);
                    }
                    remaining -= give;
                }
            }

            if (gui.m_craftItemDoneEffects != null)
                gui.m_craftItemDoneEffects.Create(player.transform.position, Quaternion.identity);

            UpdateCraftingPanelMethod?.Invoke(gui, new object[] { false });
            return false;
        }
    }

    [HarmonyPatch(typeof(InventoryGui), "Awake")]
    internal static class DismantleTabAwakePatch
    {
        private static void Postfix(InventoryGui __instance)
        {
            DismantleItemsManager.EnsureTab(__instance);
        }
    }

    [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.OnTabCraftPressed))]
    internal static class DismantleTabOnCraftTabPatch
    {
        private static void Prefix(InventoryGui __instance)
        {
            DismantleItemsManager.DeactivateDismantleTab(__instance);
        }
    }

    [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.OnTabUpgradePressed))]
    internal static class DismantleTabOnUpgradeTabPatch
    {
        private static void Prefix(InventoryGui __instance)
        {
            DismantleItemsManager.DeactivateDismantleTab(__instance);
        }
    }

    [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.Hide))]
    internal static class DismantleTabHidePatch
    {
        private static void Postfix(InventoryGui __instance)
        {
            DismantleItemsManager.DeactivateDismantleTab(__instance);
        }
    }

    [HarmonyPatch(typeof(InventoryGui), "UpdateCraftingPanel")]
    internal static class DismantleUpdateCraftingPanelPatch
    {
        private static void Postfix(InventoryGui __instance)
        {
            DismantleItemsManager.ReflowTabs(__instance);
        }
    }

    [HarmonyPatch(typeof(InventoryGui), "UpdateRecipeList")]
    internal static class DismantleUpdateRecipeListPatch
    {
        private static bool Prefix(InventoryGui __instance)
        {
            return DismantleItemsManager.PopulateDismantleList(__instance);
        }
    }

    [HarmonyPatch(typeof(InventoryGui), "UpdateRecipe")]
    internal static class DismantleUpdateRecipePatch
    {
        private static void Postfix(InventoryGui __instance)
        {
            DismantleItemsManager.UpdateDismantleRecipeView(__instance);
        }
    }

    [HarmonyPatch(typeof(InventoryGui), "OnCraftPressed")]
    internal static class DismantleOnCraftPressedPatch
    {
        private static bool Prefix(InventoryGui __instance)
        {
            return DismantleItemsManager.HandleDismantleClick(__instance);
        }
    }
}
