using System;
using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SmartStorageAndFactories
{
    internal static class QuickStackService
    {
        public static void Execute(Player player)
        {
            if (player == null)
                return;

            Inventory playerInv = player.GetInventory();
            var containers = new List<Container>(ContainerAccess.Find(player.transform.position, SmartStoragePlugin.QuickStackRadius.Value, player));
            if (containers.Count == 0)
            {
                player.Message(MessageHud.MessageType.Center, "No chests nearby");
                return;
            }

            int movedTotal = 0;
            var snapshot = new List<ItemDrop.ItemData>(playerInv.GetAllItems());
            foreach (ItemDrop.ItemData item in snapshot)
            {
                if (item == null || item.m_equipped || item.m_stack <= 0)
                    continue;

                int maxToMove = int.MaxValue;
                if (ItemFlags.IsLocked(item))
                {
                    int target = ItemFlags.GetTargetCount(item);
                    if (target <= 0)
                        continue;

                    maxToMove = item.m_stack - target;
                    if (maxToMove <= 0)
                        continue;
                }

                movedTotal += MoveItem(playerInv, item, containers, maxToMove);
            }

            ChestCountCache.Invalidate();
            player.Message(MessageHud.MessageType.Center,
                movedTotal > 0 ? $"Quick-stacked {movedTotal} item(s)" : "Nothing to quick-stack");
        }

        private static int MoveItem(Inventory playerInv, ItemDrop.ItemData item, List<Container> containers, int maxToMove = int.MaxValue)
        {
            int startStack = item.m_stack;
            int remaining = maxToMove;
            var matchingContainers = new List<Container>();

            // Pass 1: Top up existing partial stacks across all matching chests first
            foreach (Container c in containers)
            {
                if (item.m_stack <= 0 || remaining <= 0)
                    break;

                Inventory previewInv = c.GetInventory();
                if (!HasMatchingItem(previewInv, item))
                    continue;

                matchingContainers.Add(c);

                if (!ContainerAccess.TryGetFreshWriteInventory(c, out Inventory chestInv))
                    continue;

                var matches = chestInv.GetAllItems().FindAll(i =>
                    i != null && i.m_shared.m_name == item.m_shared.m_name && i.m_quality == item.m_quality);

                foreach (ItemDrop.ItemData stack in matches)
                {
                    if (item.m_stack <= 0 || remaining <= 0)
                        break;

                    int free = stack.m_shared.m_maxStackSize - stack.m_stack;
                    if (free <= 0)
                        continue;

                    int take = Mathf.Min(free, Mathf.Min(item.m_stack, remaining));
                    int before = item.m_stack;
                    if (!chestInv.MoveItemToThis(playerInv, item, take, stack.m_gridPos.x, stack.m_gridPos.y) || item.m_stack >= before)
                        continue;
                    remaining -= (before - item.m_stack);
                }
            }

            // Pass 2: Spill remainder into empty slots of chests that already hold this item
            foreach (Container c in matchingContainers)
            {
                if (item.m_stack <= 0 || remaining <= 0)
                    break;

                if (!ContainerAccess.TryGetFreshWriteInventory(c, out Inventory chestInv))
                    continue;

                while (item.m_stack > 0 && remaining > 0)
                {
                    Vector2i slot = chestInv.FindEmptySlot(false);
                    if (slot.x < 0)
                        break;

                    int take = Mathf.Min(item.m_shared.m_maxStackSize, Mathf.Min(item.m_stack, remaining));
                    int before = item.m_stack;
                    if (!chestInv.MoveItemToThis(playerInv, item, take, slot.x, slot.y) || item.m_stack >= before)
                        return startStack - item.m_stack;
                    remaining -= (before - item.m_stack);
                }
            }

            return startStack - item.m_stack;
        }

        private static bool HasMatchingItem(Inventory inv, ItemDrop.ItemData item)
        {
            if (inv == null)
                return false;
            var items = inv.GetAllItems();
            for (int i = 0; i < items.Count; i++)
            {
                ItemDrop.ItemData x = items[i];
                if (x != null && x.m_shared.m_name == item.m_shared.m_name && x.m_quality == item.m_quality)
                    return true;
            }
            return false;
        }
    }

    internal static class RestockService
    {
        public static void Execute(Player player)
        {
            if (player == null)
                return;

            var itemNames = RestockList.GetAll(player);
            if (itemNames.Count == 0)
            {
                player.Message(MessageHud.MessageType.Center, "No restock items marked (Shift+Alt+Click an item)");
                return;
            }

            Inventory playerInv = player.GetInventory();
            var containers = new List<Container>(ContainerAccess.Find(player.transform.position, SmartStoragePlugin.QuickStackRadius.Value, player));
            int restocked = 0;

            foreach (string itemName in itemNames)
                restocked += RestockOne(player, playerInv, itemName, containers);

            ChestCountCache.Invalidate();
            player.Message(MessageHud.MessageType.Center,
                restocked > 0 ? $"Restocked {restocked} item(s)" : "Nothing to restock");
        }

        private static int RestockOne(Player player, Inventory playerInv, string itemName, List<Container> containers)
        {
            int maxStack = FindMaxStackSize(playerInv, itemName, containers);
            if (maxStack <= 0)
                return 0;

            int desired = RestockList.GetTargetCount(player, itemName);
            if (desired <= 0)
                desired = maxStack;

            int owned = CountPlayerOwned(playerInv, itemName);
            int needed = desired - owned;
            if (needed <= 0)
                return 0;

            int moved = 0;
            foreach (Container c in containers)
            {
                if (needed <= 0)
                    break;

                if (!HasUnlockedNamed(c.GetInventory(), itemName))
                    continue;

                if (!ContainerAccess.TryGetFreshWriteInventory(c, out Inventory chestInv))
                    continue;

                var stacks = chestInv.GetAllItems().FindAll(i =>
                    i != null && !ItemFlags.IsLocked(i) && i.m_shared.m_name == itemName && i.m_stack > 0);

                foreach (ItemDrop.ItemData stackInChest in stacks)
                {
                    if (needed <= 0)
                        break;

                    while (needed > 0 && stackInChest.m_stack > 0)
                    {
                        Vector2i target = FindTargetSlot(playerInv, stackInChest, out int slotCapacity);
                        if (target.x < 0 || slotCapacity <= 0)
                            return moved;

                        int take = Math.Min(needed, Math.Min(stackInChest.m_stack, slotCapacity));
                        int beforeChest = stackInChest.m_stack;
                        if (!playerInv.MoveItemToThis(chestInv, stackInChest, take, target.x, target.y)
                            || stackInChest.m_stack >= beforeChest)
                        {
                            break;
                        }

                        int actual = beforeChest - stackInChest.m_stack;
                        needed -= actual;
                        moved += actual;
                    }
                }
            }

            return moved;
        }

        private static Vector2i FindTargetSlot(Inventory playerInv, ItemDrop.ItemData source, out int capacity)
        {
            var items = playerInv.GetAllItems();
            for (int i = 0; i < items.Count; i++)
            {
                ItemDrop.ItemData pItem = items[i];
                if (pItem != null
                    && pItem.m_shared.m_name == source.m_shared.m_name
                    && pItem.m_quality == source.m_quality
                    && pItem.m_worldLevel == source.m_worldLevel
                    && pItem.m_stack < pItem.m_shared.m_maxStackSize)
                {
                    capacity = pItem.m_shared.m_maxStackSize - pItem.m_stack;
                    return pItem.m_gridPos;
                }
            }

            Vector2i empty = playerInv.FindEmptySlot(false);
            capacity = empty.x >= 0 ? source.m_shared.m_maxStackSize : 0;
            return empty;
        }

        private static bool HasUnlockedNamed(Inventory inv, string itemName)
        {
            if (inv == null)
                return false;
            var items = inv.GetAllItems();
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] != null && !ItemFlags.IsLocked(items[i]) && items[i].m_shared.m_name == itemName)
                    return true;
            }
            return false;
        }

        private static int CountPlayerOwned(Inventory inv, string itemName)
        {
            int total = 0;
            var items = inv.GetAllItems();
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] != null && items[i].m_shared.m_name == itemName)
                    total += items[i].m_stack;
            }
            return total;
        }

        private static int FindMaxStackSize(Inventory playerInv, string itemName, List<Container> containers)
        {
            var p = playerInv.GetItem(itemName);
            if (p != null)
                return p.m_shared.m_maxStackSize;

            foreach (Container c in containers)
            {
                var inv = c.GetInventory();
                if (inv == null) continue;
                var item = inv.GetItem(itemName);
                if (item != null)
                    return item.m_shared.m_maxStackSize;
            }
            return 0;
        }
    }

    internal static class InventoryUIAndLockPatches
    {
        private static int _brushMode; // 0 = off, 1 = Lock/Restock cycle, 3 = Target Slider
        private static Image _lockBtnBg;
        private static Image _targetBtnBg;
        private static GameObject _factoryPopup;
        private static ZNetView _popupFactory;
        private static Sprite _dotSprite;
        private static Sprite[] _iconSprites;
        private static TMP_FontAsset _cachedFont;

        // State for reusing Valheim's native SplitDialog as a target-count slider
        private static bool _targetDialogActive;
        private static ItemDrop.ItemData _targetDialogItem;
        private static Inventory _targetDialogInv;
        private static bool _targetDialogSetRestock;
        private static TMP_Text _splitHeaderText;
        private static string _origSplitHeaderText;

        private static Sprite[] GetButtonIcons()
        {
            if (_iconSprites != null)
                return _iconSprites;

            _iconSprites = new Sprite[6];
            for (int k = 0; k < 6; k++)
            {
                var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
                tex.SetPixels(new Color[64 * 64]);
                Color col = k == 0 ? new Color(0.95f, 0.85f, 0.55f, 1f)
                          : k == 1 ? new Color(0.45f, 0.88f, 0.55f, 1f)
                          : k == 2 ? new Color(1.00f, 0.72f, 0.15f, 1f)
                          : k == 3 ? new Color(0.30f, 0.80f, 0.95f, 1f)
                          : k == 4 ? new Color(0.95f, 0.85f, 0.60f, 1f)
                                   : new Color(0.82f, 0.58f, 1.00f, 1f);

                void FillRect(int x0, int y0, int x1, int y1, Color c)
                {
                    for (int y = Mathf.Max(0, y0); y < Mathf.Min(64, y1); y++)
                        for (int x = Mathf.Max(0, x0); x < Mathf.Min(64, x1); x++)
                            tex.SetPixel(x, y, c);
                }

                void FillCircle(float cx, float cy, float r, Color c)
                {
                    for (int y = 0; y < 64; y++)
                        for (int x = 0; x < 64; x++)
                            if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r)
                                tex.SetPixel(x, y, c);
                }

                if (k == 0 || k == 1)
                {
                    FillRect(14, 12, 50, 20, col);
                    FillRect(14, 12, 20, 28, col);
                    FillRect(44, 12, 50, 28, col);
                    FillRect(29, 26, 35, 50, col);
                    if (k == 0)
                    {
                        for (int i = 0; i < 11; i++)
                            FillRect(32 - i, 24 + i, 33 + i, 25 + i, col);
                    }
                    else
                    {
                        for (int i = 0; i < 11; i++)
                            FillRect(32 - i, 52 - i, 33 + i, 53 - i, col);
                    }
                }
                else if (k == 2 || k == 3)
                {
                    FillRect(18, 12, 46, 34, col);
                    FillRect(22, 34, 27, 48, col);
                    FillRect(37, 34, 42, 48, col);
                    FillRect(22, 44, 42, 50, col);
                }
                else if (k == 4)
                {
                    FillCircle(18, 22, 9, new Color(0.30f, 0.80f, 0.95f, 1f));
                    FillCircle(46, 42, 9, new Color(1.00f, 0.72f, 0.15f, 1f));
                    for (int t = 0; t <= 20; t++)
                    {
                        float f = t / 20f;
                        FillCircle(18 + 28 * f, 22 + 20 * f, 3.2f, col);
                    }
                }
                else
                {
                    // Dual horizontal sliders icon (VR Target Count Slider)
                    FillRect(10, 20, 54, 26, new Color(0.82f, 0.58f, 1.00f, 0.65f));
                    FillRect(10, 38, 54, 44, new Color(0.82f, 0.58f, 1.00f, 0.65f));
                    FillCircle(40, 23, 7.5f, col);
                    FillCircle(24, 41, 7.5f, new Color(1.00f, 0.82f, 0.25f, 1f));
                }

                tex.Apply();
                _iconSprites[k] = Sprite.Create(tex, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f));
            }
            return _iconSprites;
        }

        private static Sprite GetDotSprite()
        {
            if (_dotSprite != null)
                return _dotSprite;

            var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
            var center = new Vector2(7.5f, 7.5f);
            for (int y = 0; y < 16; y++)
            {
                for (int x = 0; x < 16; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), center);
                    float a = Mathf.Clamp01(1f - Mathf.Max(0f, d - 5.2f) / 1.8f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            _dotSprite = Sprite.Create(tex, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f));
            return _dotSprite;
        }

        private static GameObject _toolbar;

        [HarmonyPatch(typeof(InventoryGui), "Update")]
        private static class InventoryGuiUpdatePatch
        {
            private static void Postfix(InventoryGui __instance)
            {
                if (_toolbar != null || __instance == null || __instance.m_player == null)
                    return;

                EnsureButtons(__instance);
            }
        }

        [HarmonyPatch(typeof(InventoryGui), "Awake")]
        private static class InventoryGuiAwakePatch
        {
            private static void Postfix(InventoryGui __instance)
            {
                if (__instance == null || __instance.m_player == null)
                    return;

                EnsureButtons(__instance);
            }
        }

        [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.Show))]
        private static class InventoryGuiShowPatch
        {
            private static void Postfix(InventoryGui __instance)
            {
                if (__instance == null || __instance.m_player == null)
                    return;

                EnsureButtons(__instance);
                RefreshToolbarLabels();
            }
        }

        [HarmonyPatch(typeof(InventoryGui), "Hide")]
        private static class InventoryGuiHidePatch
        {
            private static void Postfix()
            {
                _brushMode = 0;
                ClearTargetDialogState();
                UpdateBrushLabels();
                if (_factoryPopup != null)
                    _factoryPopup.SetActive(false);
            }
        }

        private static void ClearTargetDialogState()
        {
            if (_splitHeaderText != null && _origSplitHeaderText != null)
                _splitHeaderText.text = _origSplitHeaderText;
            _splitHeaderText = null;
            _origSplitHeaderText = null;
            _targetDialogActive = false;
            _targetDialogItem = null;
            _targetDialogInv = null;
            _targetDialogSetRestock = false;
        }

        private static bool OpenTargetCountDialog(ItemDrop.ItemData item, Inventory inv, bool setRestock)
        {
            InventoryGui gui = InventoryGui.instance;
            if (gui == null || gui.m_splitDialog == null || item == null || inv == null)
                return false;

            int maxStack = item.m_shared.m_maxStackSize;
            if (maxStack <= 1)
                return false;

            Player player = Player.m_localPlayer;
            int current = ItemFlags.GetTargetCount(item);
            if (current <= 0 && player != null && setRestock)
                current = RestockList.GetTargetCount(player, item.m_shared.m_name);
            int initialValue = current > 0 ? Mathf.Clamp(current, 1, maxStack) : Mathf.Clamp(item.m_stack, 1, maxStack);

            _targetDialogActive = true;
            _targetDialogItem = item;
            _targetDialogInv = inv;
            _targetDialogSetRestock = setRestock;

            gui.m_splitItem = item;
            gui.m_splitInventory = inv;

            string displayName = Localization.instance != null
                ? Localization.instance.Localize(item.m_shared.m_name)
                : item.m_shared.m_name;
            gui.m_splitDialog.UpdateIcon(item.GetIcon(), displayName + " (Keep)");
            gui.m_splitDialog.UpdateLimits(maxStack, false);
            if (gui.m_splitDialog.m_panel != null)
            {
                var okTxt = gui.m_splitDialog.m_splitOkButton?.GetComponentInChildren<TMP_Text>(true);
                var cancelTxt = gui.m_splitDialog.m_splitCancelButton?.GetComponentInChildren<TMP_Text>(true);
                foreach (var t in gui.m_splitDialog.m_panel.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (t == null || t == gui.m_splitDialog.m_splitAmount || t == gui.m_splitDialog.m_splitIconName
                        || t == okTxt || t == cancelTxt)
                        continue;
                    _splitHeaderText = t;
                    _origSplitHeaderText = t.text;
                    t.text = "SET TARGET COUNT";
                    break;
                }
            }
            if (gui.m_splitDialog.m_splitSlider != null)
            {
                gui.m_splitDialog.m_splitSlider.minValue = 1f;
                gui.m_splitDialog.m_splitSlider.maxValue = maxStack;
                gui.m_splitDialog.m_splitSlider.wholeNumbers = true;
            }
            gui.m_splitDialog.SliderValue = initialValue;
            gui.m_splitDialog.SetActive(true);
            return true;
        }

        [HarmonyPatch(typeof(InventoryGui), "OnSplitOk")]
        private static class SplitOkTargetPatch
        {
            private static bool Prefix(InventoryGui __instance)
            {
                if (!_targetDialogActive)
                    return true;

                ItemDrop.ItemData item = _targetDialogItem;
                Inventory inv = _targetDialogInv;
                bool setRestock = _targetDialogSetRestock;
                ClearTargetDialogState();

                if (__instance != null && __instance.m_splitDialog != null && item != null)
                {
                    int maxStack = Math.Max(1, item.m_shared.m_maxStackSize);
                    int target = Mathf.Clamp(Mathf.RoundToInt(__instance.m_splitDialog.SliderValue), 1, maxStack);

                    ItemFlags.SetLocked(item, true);
                    ItemFlags.SetTargetCount(item, target);

                    Player player = Player.m_localPlayer;
                    if (player != null && (setRestock || RestockList.Contains(player, item.m_shared.m_name)))
                    {
                        RestockList.Set(player, item.m_shared.m_name, true, target);
                    }

                    inv?.Changed();
                    ChestCountCache.Invalidate();
                    player?.Message(MessageHud.MessageType.Center, $"Target count set to {target}");
                }

                __instance?.HideSplitDialog();
                return false;
            }
        }

        [HarmonyPatch(typeof(InventoryGui), "OnSplitCancel")]
        private static class SplitCancelTargetPatch
        {
            private static void Prefix()
            {
                if (_targetDialogActive)
                    ClearTargetDialogState();
            }
        }

        [HarmonyPatch(typeof(InventoryGui), "HideSplitDialog")]
        private static class HideSplitDialogTargetPatch
        {
            private static void Prefix()
            {
                if (_targetDialogActive)
                    ClearTargetDialogState();
            }
        }

        private static void UpdateBrushLabels()
        {
            if (_lockBtnBg != null)
                _lockBtnBg.color = _brushMode == 1 ? new Color(1.00f, 0.72f, 0.15f, 1f) : Color.white;
            if (_targetBtnBg != null)
                _targetBtnBg.color = _brushMode == 3 ? new Color(0.82f, 0.58f, 1.00f, 1f) : Color.white;
        }

        private static void RefreshToolbarLabels()
        {
            if (_toolbar == null)
                return;
            bool show = SmartStoragePlugin.ShowToolbarButtonLabels.Value;
            foreach (Transform child in _toolbar.transform)
            {
                Transform lbl = child.Find("SSF_BtnLabel");
                if (lbl != null)
                    lbl.gameObject.SetActive(show);
            }
        }

        private static void EnsureButtons(InventoryGui gui)
        {
            if (gui.m_player.Find("SSF_Toolbar") != null)
                return;

            var bar = new GameObject("SSF_Toolbar", typeof(RectTransform));
            _toolbar = bar;
            bar.transform.SetParent(gui.m_player, false);
            var barRt = bar.GetComponent<RectTransform>();
            barRt.anchorMin = new Vector2(1f, 0f);
            barRt.anchorMax = new Vector2(1f, 0f);
            barRt.pivot = new Vector2(1f, 1f);
            barRt.anchoredPosition = new Vector2(-8f, -4f);
            barRt.sizeDelta = new Vector2(256f, 48f);
            barRt.SetAsLastSibling();

            TMP_FontAsset font = null;
            TMP_Text templateTxt = gui.m_player.GetComponentInChildren<TMP_Text>(true);
            if (templateTxt != null)
                font = templateTxt.font;
            if (font != null)
                _cachedFont = font;

            GameObject templateBtn = gui.m_tabCraft != null ? gui.m_tabCraft.gameObject : null;
            Sprite[] icons = GetButtonIcons();

            CreateIconButton(bar.transform, templateBtn, "StockBtn", icons[0], "Stock", "Quick Stack (Shift+E)", new Vector2(0f, 0f), () =>
            {
                Player p = Player.m_localPlayer;
                if (p != null) QuickStackService.Execute(p);
            });

            CreateIconButton(bar.transform, templateBtn, "RestockBtn", icons[1], "Restock", "Restock (Ctrl+E)", new Vector2(52f, 0f), () =>
            {
                Player p = Player.m_localPlayer;
                if (p != null) RestockService.Execute(p);
            });

            _lockBtnBg = CreateIconButton(bar.transform, templateBtn, "LockBtn", icons[2], "Lock", "Lock / Restock-Lock Brush (click cycles: Lock -> Restock-Lock -> Unlock; Alt+Click)", new Vector2(104f, 0f), () =>
            {
                _brushMode = _brushMode == 1 ? 0 : 1;
                UpdateBrushLabels();
            });

            _targetBtnBg = CreateIconButton(bar.transform, templateBtn, "TargetBtn", icons[5], "Target", "Set Target Count Slider (click item to adjust; VR-friendly)", new Vector2(156f, 0f), () =>
            {
                _brushMode = _brushMode == 3 ? 0 : 3;
                UpdateBrushLabels();
            });

            CreateIconButton(bar.transform, templateBtn, "LinkBtn", icons[4], "Link", "Link Factory (click Input chest, then Output chest)", new Vector2(208f, 0f), () =>
            {
                Player p = Player.m_localPlayer;
                if (p == null) return;
                ZNetView nearest = FactoryLinkingManager.FindNearestFactory(p.transform.position, 6f, out string fName);
                if (nearest == null)
                {
                    p.Message(MessageHud.MessageType.Center, "Stand near a factory (within 6m) to link");
                    return;
                }
                InventoryGui.instance?.Hide();
                FactoryLinkingManager.StartQuickLinkSequence(nearest, fName, p);
            });
            RefreshToolbarLabels();
        }

        private static void ToggleFactoryPopup(InventoryGui gui, TMP_FontAsset font)
        {
            Player p = Player.m_localPlayer;
            if (p == null) return;

            if (_factoryPopup != null && _factoryPopup.activeSelf)
            {
                _factoryPopup.SetActive(false);
                return;
            }

            _popupFactory = FactoryLinkingManager.FindNearestFactory(p.transform.position, 6f, out string fName);
            if (_popupFactory == null)
            {
                p.Message(MessageHud.MessageType.Center, "Stand near a factory (within 6m) to link");
                return;
            }

            if (_factoryPopup == null)
            {
                _factoryPopup = new GameObject("SSF_FactoryPopup", typeof(RectTransform), typeof(Image));
                _factoryPopup.transform.SetParent(gui.m_player, false);
                var rt = _factoryPopup.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(1f, 0f);
                rt.anchorMax = new Vector2(1f, 0f);
                rt.pivot = new Vector2(1f, 1f);
                rt.anchoredPosition = new Vector2(-8f, -54f);
                rt.sizeDelta = new Vector2(280f, 32f);
                _factoryPopup.GetComponent<Image>().color = new Color(0.10f, 0.09f, 0.08f, 0.94f);
                GameObject templateBtn = gui.m_tabCraft != null ? gui.m_tabCraft.gameObject : null;

                CreateTextButton(_factoryPopup.transform, templateBtn, "LinkInBtn", "Link In", new Vector2(4f, -2f), 86f, font, () =>
                {
                    if (_popupFactory != null)
                    {
                        FactoryLinkingManager.StartLinkMode(_popupFactory, fName, LinkModeKind.Input, Player.m_localPlayer);
                        InventoryGui.instance?.Hide();
                    }
                });
                CreateTextButton(_factoryPopup.transform, templateBtn, "LinkOutBtn", "Link Out", new Vector2(96f, -2f), 90f, font, () =>
                {
                    if (_popupFactory != null)
                    {
                        FactoryLinkingManager.StartLinkMode(_popupFactory, fName, LinkModeKind.Output, Player.m_localPlayer);
                        InventoryGui.instance?.Hide();
                    }
                });
                CreateTextButton(_factoryPopup.transform, templateBtn, "AutoOutBtn", "Auto-Out", new Vector2(192f, -2f), 84f, font, () =>
                {
                    if (_popupFactory != null)
                        FactoryLinkingManager.ToggleAutoOutput(_popupFactory, Player.m_localPlayer);
                });
            }

            _factoryPopup.SetActive(true);
        }

        private static Image CreateIconButton(Transform parent, GameObject templateBtn, string name, Sprite iconSprite, string shortLabel, string tooltip, Vector2 pos, Action onClick)
        {
            GameObject go;
            if (templateBtn != null)
            {
                go = UnityEngine.Object.Instantiate(templateBtn, parent);
                go.name = name;
                go.SetActive(true);
                var le = go.GetComponent<LayoutElement>();
                if (le != null) UnityEngine.Object.Destroy(le);
                var tip = go.GetComponent<UITooltip>();
                if (tip != null) tip.m_text = tooltip;
            }
            else
            {
                go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
                go.transform.SetParent(parent, false);
                go.GetComponent<Image>().color = new Color(0.16f, 0.13f, 0.10f, 0.90f);
            }

            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(46f, 46f);

            var btn = go.GetComponent<Button>();
            btn.interactable = true;
            btn.onClick = new Button.ButtonClickedEvent();
            btn.onClick.AddListener(() => onClick());

            TMP_Text tmp = go.GetComponentInChildren<TMP_Text>(true);
            if (tmp != null) tmp.gameObject.SetActive(false);

            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(go.transform, false);
            var irt = iconGo.GetComponent<RectTransform>();
            irt.anchorMin = Vector2.zero;
            irt.anchorMax = Vector2.one;
            irt.offsetMin = new Vector2(4f, 4f);
            irt.offsetMax = new Vector2(-4f, -4f);
            var iconImg = iconGo.GetComponent<Image>();
            iconImg.sprite = iconSprite;
            iconImg.raycastTarget = false;

            var lblGo = new GameObject("SSF_BtnLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
            lblGo.transform.SetParent(go.transform, false);
            var lrt = lblGo.GetComponent<RectTransform>();
            lrt.anchorMin = new Vector2(0.5f, 0f);
            lrt.anchorMax = new Vector2(0.5f, 0f);
            lrt.pivot = new Vector2(0.5f, 1f);
            lrt.anchoredPosition = new Vector2(0f, -2f);
            lrt.sizeDelta = new Vector2(54f, 16f);
            var ltxt = lblGo.GetComponent<TextMeshProUGUI>();
            if (_cachedFont != null) ltxt.font = _cachedFont;
            ltxt.text = shortLabel;
            ltxt.fontSize = 10.5f;
            ltxt.fontStyle = FontStyles.Bold;
            ltxt.alignment = TextAlignmentOptions.Top;
            ltxt.color = new Color(0.96f, 0.90f, 0.72f, 1f);
            ltxt.textWrappingMode = TextWrappingModes.NoWrap;
            ltxt.raycastTarget = false;
            ltxt.outlineWidth = 0.24f;
            ltxt.outlineColor = new Color32(0, 0, 0, 235);
            lblGo.SetActive(SmartStoragePlugin.ShowToolbarButtonLabels.Value);

            return go.GetComponent<Image>();
        }

        private static TMP_Text CreateTextButton(Transform parent, GameObject templateBtn, string name, string label, Vector2 pos, float width, TMP_FontAsset font, Action onClick)
        {
            GameObject go;
            if (templateBtn != null)
            {
                go = UnityEngine.Object.Instantiate(templateBtn, parent);
                go.name = name;
                go.SetActive(true);
                var le = go.GetComponent<LayoutElement>();
                if (le != null) UnityEngine.Object.Destroy(le);
                var tip = go.GetComponent<UITooltip>();
                if (tip != null) UnityEngine.Object.Destroy(tip);
            }
            else
            {
                go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
                go.transform.SetParent(parent, false);
                go.GetComponent<Image>().color = new Color(0.16f, 0.13f, 0.10f, 0.90f);
            }

            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(width, 26f);

            var btn = go.GetComponent<Button>();
            btn.interactable = true;
            btn.onClick = new Button.ButtonClickedEvent();
            btn.onClick.AddListener(() => onClick());

            TMP_Text tmp = go.GetComponentInChildren<TMP_Text>(true);
            if (tmp == null)
            {
                var txtGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                txtGo.transform.SetParent(go.transform, false);
                var txtRt = txtGo.GetComponent<RectTransform>();
                txtRt.anchorMin = Vector2.zero;
                txtRt.anchorMax = Vector2.one;
                txtRt.offsetMin = Vector2.zero;
                txtRt.offsetMax = Vector2.zero;
                tmp = txtGo.GetComponent<TextMeshProUGUI>();
            }
            if (font != null) tmp.font = font;
            tmp.text = label;
            tmp.fontSize = 13f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(0.95f, 0.85f, 0.60f, 1f);
            tmp.raycastTarget = false;
            return tmp;
        }

        [HarmonyPatch(typeof(InventoryGrid), "OnLeftDown")]
        private static class GridClickLockPatch
        {
            private static bool Prefix(InventoryGrid __instance, UIInputHandler clickHandler)
            {
                if (__instance == null || clickHandler == null)
                    return true;

                bool restockMarkHeld = AreAllKeysHeld(SmartStoragePlugin.RestockMarkClickShortcut.Value);
                bool lockHeld = AreAllKeysHeld(SmartStoragePlugin.LockClickShortcut.Value);
                if (!restockMarkHeld && !lockHeld && _brushMode == 0)
                    return true;

                Inventory inv = __instance.GetInventory();
                Player player = Player.m_localPlayer;
                if (inv == null || player == null)
                    return true;

                Vector2i pos = __instance.GetButtonPos(clickHandler.gameObject);
                ItemDrop.ItemData item = inv.GetItemAt(pos.x, pos.y);
                if (item == null)
                    return true;

                if (_brushMode == 3)
                {
                    if (item.m_shared.m_maxStackSize <= 1)
                    {
                        player.Message(MessageHud.MessageType.Center, "Stackable items only");
                        return false;
                    }
                    bool setRestock = RestockList.Contains(player, item.m_shared.m_name);
                    OpenTargetCountDialog(item, inv, setRestock);
                    return false;
                }

                if (restockMarkHeld)
                {
                    bool newRestock = !RestockList.Contains(player, item.m_shared.m_name);
                    int target = (newRestock && item.m_shared.m_maxStackSize > 1) ? item.m_stack : 0;
                    RestockList.Set(player, item.m_shared.m_name, newRestock, target);
                    ItemFlags.SetLocked(item, newRestock);
                    if (newRestock && target > 0)
                        ItemFlags.SetTargetCount(item, target);
                    inv.Changed();
                    ChestCountCache.Invalidate();
                    if (newRestock && target > 0)
                        player.Message(MessageHud.MessageType.Center, $"Restock target set to {target}");
                }
                else
                {
                    // Unified cycle: Unlocked -> Lock -> Restock-Lock -> Unlocked
                    bool isLocked = ItemFlags.IsLocked(item);
                    bool isRestock = RestockList.Contains(player, item.m_shared.m_name);
                    int stackTarget = item.m_shared.m_maxStackSize > 1 ? item.m_stack : 0;

                    if (!isLocked)
                    {
                        ItemFlags.SetLocked(item, true);
                        if (stackTarget > 0)
                            ItemFlags.SetTargetCount(item, stackTarget);
                        player.Message(MessageHud.MessageType.Center,
                            stackTarget > 0 ? $"Locked (keep {stackTarget})" : "Locked");
                    }
                    else if (!isRestock)
                    {
                        int target = ItemFlags.GetTargetCount(item);
                        if (target <= 0) target = stackTarget;
                        RestockList.Set(player, item.m_shared.m_name, true, target);
                        ItemFlags.SetLocked(item, true);
                        if (target > 0)
                            ItemFlags.SetTargetCount(item, target);
                        player.Message(MessageHud.MessageType.Center,
                            target > 0 ? $"Restock-Lock (target {target})" : "Restock-Lock");
                    }
                    else
                    {
                        RestockList.Set(player, item.m_shared.m_name, false);
                        ItemFlags.SetLocked(item, false);
                        player.Message(MessageHud.MessageType.Center, "Unlocked");
                    }

                    inv.Changed();
                    ChestCountCache.Invalidate();
                }

                return false;
            }

            internal static bool AreAllKeysHeld(BepInEx.Configuration.KeyboardShortcut shortcut)
            {
                if (shortcut.MainKey == KeyCode.None || !ZInput.GetKey(shortcut.MainKey))
                    return false;
                foreach (KeyCode mod in shortcut.Modifiers)
                {
                    if (!ZInput.GetKey(mod))
                        return false;
                }
                return true;
            }
        }

        [HarmonyPatch(typeof(InventoryGrid), "OnRightDown")]
        private static class GridRightClickTargetPatch
        {
            private static bool Prefix(InventoryGrid __instance, UIInputHandler element)
            {
                if (__instance == null || element == null)
                    return true;

                bool restockMarkHeld = GridClickLockPatch.AreAllKeysHeld(SmartStoragePlugin.RestockMarkClickShortcut.Value);
                bool lockHeld = GridClickLockPatch.AreAllKeysHeld(SmartStoragePlugin.LockClickShortcut.Value);
                if (!restockMarkHeld && !lockHeld && _brushMode == 0)
                    return true;

                Inventory inv = __instance.GetInventory();
                Player player = Player.m_localPlayer;
                if (inv == null || player == null)
                    return true;

                Vector2i pos = __instance.GetButtonPos(element.gameObject);
                ItemDrop.ItemData item = inv.GetItemAt(pos.x, pos.y);
                if (item == null || item.m_shared.m_maxStackSize <= 1)
                    return true;

                bool setRestock = _brushMode == 2 || restockMarkHeld || RestockList.Contains(player, item.m_shared.m_name);
                return !OpenTargetCountDialog(item, inv, setRestock);
            }
        }

        [HarmonyPatch(typeof(InventoryGrid), "UpdateGui")]
        private static class GridOverlayPatch
        {
            private static void Postfix(InventoryGrid __instance, Player player)
            {
                if (__instance == null)
                    return;

                Inventory inv = __instance.GetInventory();
                if (inv == null)
                    return;

                var elements = __instance.m_elements;
                if (elements == null)
                    return;

                int w = inv.GetWidth();
                int h = inv.GetHeight();
                HashSet<string> restockSet = (player != null && inv == player.GetInventory())
                    ? RestockList.GetSet(player)
                    : null;

                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        int idx = y * w + x;
                        if (idx < 0 || idx >= elements.Count)
                            continue;

                        var el = elements[idx];
                        if (el == null || el.gameObject == null)
                            continue;

                        ItemDrop.ItemData item = inv.GetItemAt(x, y);
                        bool locked = item != null && ItemFlags.IsLocked(item);
                        bool restock = item != null && restockSet != null && restockSet.Contains(item.m_shared.m_name);
                        int targetCount = 0;
                        if (item != null)
                        {
                            if (locked)
                                targetCount = ItemFlags.GetTargetCount(item);
                            if (targetCount <= 0 && restock && player != null)
                                targetCount = RestockList.GetTargetCount(player, item.m_shared.m_name);
                        }

                        UpdateDot(el.gameObject.transform, "SSF_LockDot", locked, new Vector2(6f, -6f), new Color(1f, 0.72f, 0.05f, 0.95f));
                        UpdateDot(el.gameObject.transform, "SSF_RestockDot", restock, new Vector2(18f, -6f), new Color(0.30f, 0.80f, 0.95f, 0.95f));
                        UpdateTargetText(
                            el.gameObject.transform,
                            targetCount,
                            new Vector2(restock ? 26f : 15f, -0.5f),
                            restock ? new Color(0.35f, 0.88f, 1.0f, 1f) : new Color(1f, 0.82f, 0.25f, 1f));
                    }
                }
            }

            private static void UpdateTargetText(Transform slotTf, int targetCount, Vector2 pos, Color color)
            {
                Transform existing = slotTf.Find("SSF_TargetText");
                if (targetCount <= 0)
                {
                    if (existing != null) existing.gameObject.SetActive(false);
                    return;
                }

                TMP_Text txt;
                if (existing == null)
                {
                    var go = new GameObject("SSF_TargetText", typeof(RectTransform), typeof(TextMeshProUGUI));
                    go.transform.SetParent(slotTf, false);
                    var rt = go.GetComponent<RectTransform>();
                    rt.anchorMin = new Vector2(0f, 1f);
                    rt.anchorMax = new Vector2(0f, 1f);
                    rt.pivot = new Vector2(0f, 1f);
                    rt.anchoredPosition = pos;
                    rt.sizeDelta = new Vector2(36f, 14f);
                    txt = go.GetComponent<TextMeshProUGUI>();
                    if (_cachedFont != null) txt.font = _cachedFont;
                    txt.fontSize = 13f;
                    txt.fontStyle = FontStyles.Bold;
                    txt.alignment = TextAlignmentOptions.TopLeft;
                    txt.textWrappingMode = TextWrappingModes.NoWrap;
                    txt.raycastTarget = false;
                    txt.outlineWidth = 0.25f;
                    txt.outlineColor = new Color32(0, 0, 0, 235);
                }
                else
                {
                    existing.gameObject.SetActive(true);
                    existing.GetComponent<RectTransform>().anchoredPosition = pos;
                    txt = existing.GetComponent<TMP_Text>();
                }
                txt.text = targetCount.ToString();
                txt.color = color;
            }

            private static void UpdateDot(Transform slotTf, string dotName, bool active, Vector2 pos, Color color)
            {
                Transform existing = slotTf.Find(dotName);
                if (!active)
                {
                    if (existing != null) existing.gameObject.SetActive(false);
                    return;
                }

                Image img;
                if (existing == null)
                {
                    var go = new GameObject(dotName, typeof(RectTransform), typeof(Image));
                    go.transform.SetParent(slotTf, false);
                    var rt = go.GetComponent<RectTransform>();
                    rt.anchorMin = new Vector2(0f, 1f);
                    rt.anchorMax = new Vector2(0f, 1f);
                    rt.pivot = new Vector2(0.5f, 0.5f);
                    rt.anchoredPosition = pos;
                    rt.sizeDelta = new Vector2(9f, 9f);
                    img = go.GetComponent<Image>();
                    img.sprite = GetDotSprite();
                    img.raycastTarget = false;
                }
                else
                {
                    existing.gameObject.SetActive(true);
                    img = existing.GetComponent<Image>();
                }
                img.color = color;
            }
        }
    }
}
