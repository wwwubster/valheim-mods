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
            var containers = ContainerAccess.Find(player.transform.position, SmartStoragePlugin.QuickStackRadius.Value, player);
            if (containers.Count == 0)
            {
                player.Message(MessageHud.MessageType.Center, "No chests nearby");
                return;
            }

            // Collect movable player items once and build a lookup of wanted (itemName, quality) pairs.
            var snapshot = new List<ItemDrop.ItemData>(playerInv.GetAllItems());
            var wantedKeys = new HashSet<ItemKey>();
            var movable = new List<(ItemDrop.ItemData item, int maxToMove)>(snapshot.Count);
            var restockSet = RestockList.GetSet(player);

            for (int i = 0; i < snapshot.Count; i++)
            {
                ItemDrop.ItemData item = snapshot[i];
                if (item == null || item.m_equipped || item.m_stack <= 0)
                    continue;

                int maxToMove = int.MaxValue;
                bool isLocked = ItemFlags.IsLocked(item);
                int target = isLocked ? ItemFlags.GetTargetCount(item) : 0;
                if (target <= 0)
                    target = RestockList.GetTargetCount(player, item.m_shared.m_name);

                if (isLocked || restockSet.Contains(item.m_shared.m_name))
                {
                    if (target <= 0)
                        continue;

                    maxToMove = item.m_stack - target;
                    if (maxToMove <= 0)
                        continue;
                }

                movable.Add((item, maxToMove));
                wantedKeys.Add(new ItemKey(item.m_shared.m_name, item.m_quality));
            }

            if (movable.Count == 0)
            {
                player.Message(MessageHud.MessageType.Center, "Nothing to quick-stack");
                return;
            }

            // Single pass over nearby chests: build (itemName, quality) -> matching chests (distance order)
            // and call TryGetFreshWriteInventory at most once per chest that actually holds a wanted item.
            var matchingByKey = new Dictionary<ItemKey, List<Container>>();
            var freshInvs = new Dictionary<Container, Inventory>();
            var partialByChestAndKey = new Dictionary<(Container, ItemKey), List<ItemDrop.ItemData>>();

            for (int ci = 0; ci < containers.Count; ci++)
            {
                Container c = containers[ci];
                if (c == null)
                    continue;

                Inventory previewInv = c.GetInventory();
                if (previewInv == null)
                    continue;

                var previewItems = previewInv.GetAllItems();
                bool hasAnyWanted = false;
                for (int ii = 0; ii < previewItems.Count; ii++)
                {
                    ItemDrop.ItemData x = previewItems[ii];
                    if (x != null && wantedKeys.Contains(new ItemKey(x.m_shared.m_name, x.m_quality)))
                    {
                        hasAnyWanted = true;
                        break;
                    }
                }
                if (!hasAnyWanted)
                    continue;

                if (!ContainerAccess.TryGetFreshWriteInventory(c, out Inventory freshInv))
                    continue;

                freshInvs[c] = freshInv;
                var freshItems = freshInv.GetAllItems();
                var seenKeysInChest = new HashSet<ItemKey>();

                for (int ii = 0; ii < freshItems.Count; ii++)
                {
                    ItemDrop.ItemData x = freshItems[ii];
                    if (x == null)
                        continue;

                    var key = new ItemKey(x.m_shared.m_name, x.m_quality);
                    if (!wantedKeys.Contains(key))
                        continue;

                    if (seenKeysInChest.Add(key))
                    {
                        if (!matchingByKey.TryGetValue(key, out var list))
                        {
                            list = new List<Container>();
                            matchingByKey[key] = list;
                        }
                        list.Add(c);
                    }

                    if (x.m_stack < x.m_shared.m_maxStackSize)
                    {
                        var pk = (c, key);
                        if (!partialByChestAndKey.TryGetValue(pk, out var partials))
                        {
                            partials = new List<ItemDrop.ItemData>();
                            partialByChestAndKey[pk] = partials;
                        }
                        partials.Add(x);
                    }
                }
            }

            int movedTotal = 0;
            QuickStackBatcher.Begin();
            try
            {
                for (int i = 0; i < movable.Count; i++)
                {
                    var (item, maxToMove) = movable[i];
                    var key = new ItemKey(item.m_shared.m_name, item.m_quality);
                    if (!matchingByKey.TryGetValue(key, out var matchingContainers))
                        continue;

                    movedTotal += MoveItem(playerInv, item, key, matchingContainers, freshInvs, partialByChestAndKey, maxToMove);
                }
            }
            finally
            {
                QuickStackBatcher.EndAndFlush();
            }

            if (movedTotal > 0)
                ChestCountCache.Invalidate();

            player.Message(MessageHud.MessageType.Center,
                movedTotal > 0 ? $"Quick-stacked {movedTotal} item(s)" : "Nothing to quick-stack");
        }

        internal static class QuickStackBatcher
        {
            private static bool _batching;
            private static readonly HashSet<Inventory> Dirty = new HashSet<Inventory>();

            public static void Begin()
            {
                Dirty.Clear();
                _batching = true;
            }

            public static void EndAndFlush()
            {
                _batching = false;
                if (Dirty.Count == 0)
                    return;

                var toFlush = new List<Inventory>(Dirty);
                Dirty.Clear();
                for (int i = 0; i < toFlush.Count; i++)
                    toFlush[i]?.Changed();
            }

            [HarmonyPatch(typeof(Inventory), "Changed")]
            [HarmonyPrefix]
            private static bool ChangedPrefix(Inventory __instance)
            {
                if (!_batching || __instance == null)
                    return true;
                Dirty.Add(__instance);
                return false;
            }
        }

        private readonly struct ItemKey : IEquatable<ItemKey>
        {
            public readonly string Name;
            public readonly int Quality;

            public ItemKey(string name, int quality)
            {
                Name = name;
                Quality = quality;
            }

            public bool Equals(ItemKey other) => Quality == other.Quality && string.Equals(Name, other.Name, StringComparison.Ordinal);
            public override bool Equals(object obj) => obj is ItemKey other && Equals(other);
            public override int GetHashCode() => ((Name != null ? Name.GetHashCode() : 0) * 397) ^ Quality;
        }

        private static int MoveItem(
            Inventory playerInv,
            ItemDrop.ItemData item,
            ItemKey key,
            List<Container> matchingContainers,
            Dictionary<Container, Inventory> freshInvs,
            Dictionary<(Container, ItemKey), List<ItemDrop.ItemData>> partialByChestAndKey,
            int maxToMove)
        {
            int startStack = item.m_stack;
            int remaining = maxToMove;

            // Pass 1: Top up existing partial stacks across all matching chests first
            for (int ci = 0; ci < matchingContainers.Count; ci++)
            {
                if (item.m_stack <= 0 || remaining <= 0)
                    break;

                Container c = matchingContainers[ci];
                if (!partialByChestAndKey.TryGetValue((c, key), out var partials))
                    continue;
                if (!freshInvs.TryGetValue(c, out Inventory chestInv))
                    continue;

                for (int pi = 0; pi < partials.Count; pi++)
                {
                    if (item.m_stack <= 0 || remaining <= 0)
                        break;

                    ItemDrop.ItemData stack = partials[pi];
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
            for (int ci = 0; ci < matchingContainers.Count; ci++)
            {
                if (item.m_stack <= 0 || remaining <= 0)
                    break;

                Container c = matchingContainers[ci];
                if (!freshInvs.TryGetValue(c, out Inventory chestInv))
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
    }

    internal static class RestockService
    {
        public static void Execute(Player player)
        {
            if (player == null)
                return;

            Inventory playerInv = player.GetInventory();
            var playerItems = playerInv.GetAllItems();
            var itemNames = new HashSet<string>(RestockList.GetAll(player), StringComparer.Ordinal);
            var playerTotals = new Dictionary<string, int>(StringComparer.Ordinal);
            var playerTargets = new Dictionary<string, int>(StringComparer.Ordinal);
            var playerMaxStacks = new Dictionary<string, int>(StringComparer.Ordinal);

            // Single pass over player inventory: unify locked items, sum totals, cache targets & max stack sizes.
            for (int i = 0; i < playerItems.Count; i++)
            {
                ItemDrop.ItemData it = playerItems[i];
                if (it == null || it.m_shared == null || string.IsNullOrEmpty(it.m_shared.m_name))
                    continue;
                string name = it.m_shared.m_name;
                playerTotals[name] = playerTotals.TryGetValue(name, out int prev) ? prev + it.m_stack : it.m_stack;
                if (!playerMaxStacks.ContainsKey(name) && it.m_shared.m_maxStackSize > 0)
                    playerMaxStacks[name] = it.m_shared.m_maxStackSize;

                if (ItemFlags.IsLocked(it))
                {
                    itemNames.Add(name);
                    if (!playerTargets.ContainsKey(name))
                    {
                        int t = ItemFlags.GetTargetCount(it);
                        if (t > 0)
                            playerTargets[name] = t;
                    }
                }
            }

            if (itemNames.Count == 0)
            {
                player.Message(MessageHud.MessageType.Center, "No locked items to restock");
                return;
            }

            var containers = ContainerAccess.Find(player.transform.position, SmartStoragePlugin.QuickStackRadius.Value, player);
            if (containers.Count == 0)
            {
                player.Message(MessageHud.MessageType.Center, "Nothing to restock");
                return;
            }

            // Single pass over nearby chests: index all unlocked stacks for wanted itemNames (distance order).
            var stacksByItem = new Dictionary<string, List<(Inventory inv, ItemDrop.ItemData stack)>>(StringComparer.Ordinal);
            for (int ci = 0; ci < containers.Count; ci++)
            {
                Container c = containers[ci];
                if (c == null) continue;
                Inventory previewInv = c.GetInventory();
                if (previewInv == null) continue;

                var previewItems = previewInv.GetAllItems();
                bool hasAnyWanted = false;
                for (int ii = 0; ii < previewItems.Count; ii++)
                {
                    ItemDrop.ItemData x = previewItems[ii];
                    if (x != null && !ItemFlags.IsLocked(x) && x.m_stack > 0 && itemNames.Contains(x.m_shared.m_name))
                    {
                        hasAnyWanted = true;
                        break;
                    }
                }
                if (!hasAnyWanted)
                    continue;

                if (!ContainerAccess.TryGetFreshWriteInventory(c, out Inventory freshInv))
                    continue;

                var freshItems = freshInv.GetAllItems();
                for (int ii = 0; ii < freshItems.Count; ii++)
                {
                    ItemDrop.ItemData x = freshItems[ii];
                    if (x == null || ItemFlags.IsLocked(x) || x.m_stack <= 0)
                        continue;
                    string name = x.m_shared.m_name;
                    if (!itemNames.Contains(name))
                        continue;
                    if (!playerMaxStacks.ContainsKey(name) && x.m_shared.m_maxStackSize > 0)
                        playerMaxStacks[name] = x.m_shared.m_maxStackSize;

                    if (!stacksByItem.TryGetValue(name, out var list))
                    {
                        list = new List<(Inventory, ItemDrop.ItemData)>();
                        stacksByItem[name] = list;
                    }
                    list.Add((freshInv, x));
                }
            }

            int restocked = 0;
            QuickStackService.QuickStackBatcher.Begin();
            try
            {
                foreach (string itemName in itemNames)
                {
                    if (!stacksByItem.TryGetValue(itemName, out var sources))
                        continue;
                    if (!playerMaxStacks.TryGetValue(itemName, out int maxStack) || maxStack <= 0)
                        continue;

                    int desired = RestockList.GetTargetCount(player, itemName);
                    if (desired <= 0 && playerTargets.TryGetValue(itemName, out int pt))
                        desired = pt;
                    if (desired <= 0)
                        desired = maxStack;

                    int owned = playerTotals.TryGetValue(itemName, out int cur) ? cur : 0;
                    int needed = desired - owned;
                    if (needed <= 0)
                        continue;

                    for (int si = 0; si < sources.Count && needed > 0; si++)
                    {
                        var (chestInv, stackInChest) = sources[si];
                        while (needed > 0 && stackInChest.m_stack > 0)
                        {
                            Vector2i target = FindTargetSlot(playerInv, stackInChest, out int slotCapacity);
                            if (target.x < 0 || slotCapacity <= 0)
                                break;

                            int take = Math.Min(needed, Math.Min(stackInChest.m_stack, slotCapacity));
                            int beforeChest = stackInChest.m_stack;
                            if (!playerInv.MoveItemToThis(chestInv, stackInChest, take, target.x, target.y)
                                || stackInChest.m_stack >= beforeChest)
                            {
                                break;
                            }

                            int actual = beforeChest - stackInChest.m_stack;
                            needed -= actual;
                            restocked += actual;
                        }
                    }
                }
            }
            finally
            {
                QuickStackService.QuickStackBatcher.EndAndFlush();
            }

            if (restocked > 0)
                ChestCountCache.Invalidate();

            player.Message(MessageHud.MessageType.Center,
                restocked > 0 ? $"Restocked {restocked} item(s)" : "Nothing to restock");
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

        private static TMP_FontAsset ResolveFont(InventoryGui gui = null)
        {
            if (_cachedFont != null)
                return _cachedFont;

            if (gui != null)
            {
                if (gui.m_playerGrid?.m_elements != null && gui.m_playerGrid.m_elements.Count > 0)
                {
                    var f = gui.m_playerGrid.m_elements[0]?.m_amount?.font;
                    if (f != null) { _cachedFont = f; return _cachedFont; }
                }
                if (gui.m_tabCraft != null)
                {
                    var f = gui.m_tabCraft.GetComponentInChildren<TMP_Text>(true)?.font;
                    if (f != null) { _cachedFont = f; return _cachedFont; }
                }
                var any = gui.GetComponentInChildren<TMP_Text>(true)?.font;
                if (any != null) { _cachedFont = any; return _cachedFont; }
            }

            if (InventoryGui.instance != null && InventoryGui.instance != gui)
                return ResolveFont(InventoryGui.instance);

            return null;
        }

        private static Sprite[] GetButtonIcons()
        {
            if (_iconSprites != null)
                return _iconSprites;

            // Render at 128x128 with SDF anti-aliasing for smooth, native Valheim-style warm gold icons
            const int S = 128;
            Color gold = new Color(0.95f, 0.80f, 0.44f, 1f);
            Color goldDim = new Color(0.76f, 0.61f, 0.32f, 0.85f);

            float SmoothStep(float edge0, float edge1, float x)
            {
                float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
                return t * t * (3f - 2f * t);
            }

            float SdRoundBox(Vector2 p, Vector2 b, float r)
            {
                Vector2 q = new Vector2(Mathf.Abs(p.x) - b.x + r, Mathf.Abs(p.y) - b.y + r);
                return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
            }

            float SdSegment(Vector2 p, Vector2 a, Vector2 b)
            {
                Vector2 pa = p - a, ba = b - a;
                float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
                return (pa - ba * h).magnitude;
            }

            void Blend(Color[] buf, int idx, Color src, float alpha)
            {
                if (alpha <= 0.001f) return;
                float a = Mathf.Clamp01(alpha * src.a);
                Color dst = buf[idx];
                float outA = a + dst.a * (1f - a);
                if (outA <= 0.001f) return;
                buf[idx] = new Color(
                    (src.r * a + dst.r * dst.a * (1f - a)) / outA,
                    (src.g * a + dst.g * dst.a * (1f - a)) / outA,
                    (src.b * a + dst.b * dst.a * (1f - a)) / outA,
                    outA);
            }

            _iconSprites = new Sprite[7];
            for (int k = 0; k < 7; k++)
            {
                var buf = new Color[S * S];
                for (int y = 0; y < S; y++)
                {
                    for (int x = 0; x < S; x++)
                    {
                        Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                        Vector2 c = p - new Vector2(64f, 64f);
                        float d = 100f;
                        float dDim = 100f;

                        if (k == 0 || k == 1)
                        {
                            // Clean rounded tray/chest base + smooth arrow (0 = down/Stock, 1 = up/Restock)
                            float trayL = SdSegment(c, new Vector2(-38, -14), new Vector2(-38, -34)) - 5f;
                            float trayR = SdSegment(c, new Vector2(38, -14), new Vector2(38, -34)) - 5f;
                            float trayB = SdSegment(c, new Vector2(-38, -34), new Vector2(38, -34)) - 5f;
                            dDim = Mathf.Min(trayL, Mathf.Min(trayR, trayB));

                            float shaft = SdSegment(c, new Vector2(0, -10), new Vector2(0, 38)) - 6f;
                            float headL, headR;
                            if (k == 0)
                            {
                                headL = SdSegment(c, new Vector2(0, -14), new Vector2(-22, 8)) - 6f;
                                headR = SdSegment(c, new Vector2(0, -14), new Vector2(22, 8)) - 6f;
                            }
                            else
                            {
                                headL = SdSegment(c, new Vector2(0, 42), new Vector2(-22, 20)) - 6f;
                                headR = SdSegment(c, new Vector2(0, 42), new Vector2(22, 20)) - 6f;
                            }
                            d = Mathf.Min(shaft, Mathf.Min(headL, headR));
                        }
                        else if (k == 2 || k == 3)
                        {
                            // Clean outlined padlock glyph (unified weight & brightness matching the other 4 icons)
                            float outerBody = SdRoundBox(c - new Vector2(0, -14), new Vector2(28, 22), 7f);
                            float bodyRing = Mathf.Abs(outerBody) - 4.8f;
                            float keyhole = (c - new Vector2(0, -12)).magnitude - 5.5f;
                            float arcDist = Mathf.Abs((c - new Vector2(0, 12)).magnitude - 17f) - 4.8f;
                            float shackle = c.y >= 6f ? arcDist : 100f;
                            d = Mathf.Min(bodyRing, Mathf.Min(keyhole, shackle));
                        }
                        else if (k == 4)
                        {
                            // Clean interlocking chain link glyph
                            float link1 = Mathf.Abs(SdRoundBox(new Vector2(
                                (c.x + 14) * 0.707f - (c.y - 12) * 0.707f,
                                (c.x + 14) * 0.707f + (c.y - 12) * 0.707f), new Vector2(22, 13), 12f)) - 4.8f;
                            float link2 = Mathf.Abs(SdRoundBox(new Vector2(
                                (c.x - 14) * 0.707f - (c.y + 12) * 0.707f,
                                (c.x - 14) * 0.707f + (c.y + 12) * 0.707f), new Vector2(22, 13), 12f)) - 4.8f;
                            d = link1;
                            dDim = link2;
                        }
                        else if (k == 5)
                        {
                            // Clean bullseye / crosshair glyph matching the "Target" label
                            float outerRing = Mathf.Abs(c.magnitude - 30f) - 4.8f;
                            float centerDot = c.magnitude - 8.5f;
                            float tN = SdSegment(c, new Vector2(0, 18), new Vector2(0, 40)) - 4.2f;
                            float tS = SdSegment(c, new Vector2(0, -18), new Vector2(0, -40)) - 4.2f;
                            float tE = SdSegment(c, new Vector2(18, 0), new Vector2(40, 0)) - 4.2f;
                            float tW = SdSegment(c, new Vector2(-18, 0), new Vector2(-40, 0)) - 4.2f;
                            dDim = Mathf.Min(Mathf.Min(tN, tS), Mathf.Min(tE, tW));
                            d = Mathf.Min(outerRing, centerDot);
                        }
                        else
                        {
                            // Unlink: broken chain links with a clean diagonal slash
                            float link1 = Mathf.Abs(SdRoundBox(new Vector2(
                                (c.x + 16) * 0.707f + (c.y - 14) * 0.707f,
                                (c.x + 16) * 0.707f - (c.y - 14) * 0.707f), new Vector2(20, 12), 11f)) - 4.5f;
                            float link2 = Mathf.Abs(SdRoundBox(new Vector2(
                                (c.x - 16) * 0.707f - (c.y + 14) * 0.707f,
                                (c.x - 16) * 0.707f + (c.y + 14) * 0.707f), new Vector2(20, 12), 11f)) - 4.5f;
                            float slash = SdSegment(c, new Vector2(-36, -36), new Vector2(36, 36)) - 5.0f;
                            dDim = Mathf.Min(link1, link2);
                            d = slash;
                        }

                        int idx = y * S + x;
                        Blend(buf, idx, goldDim, 1f - SmoothStep(-1.0f, 1.4f, dDim));
                        Blend(buf, idx, gold, 1f - SmoothStep(-1.0f, 1.4f, d));
                    }
                }

                var tex = new Texture2D(S, S, TextureFormat.RGBA32, true);
                tex.SetPixels(buf);
                tex.filterMode = FilterMode.Bilinear;
                tex.Apply(true);
                _iconSprites[k] = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f));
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
        private static bool _toolbarOnContainer;

        private static void UpdateToolbarAnchor(InventoryGui gui)
        {
            if (_toolbar == null || gui == null || gui.m_player == null)
                return;

            bool containerOpen = gui.IsContainerOpen() && gui.m_container != null;
            Transform desiredParent = containerOpen ? (Transform)gui.m_container : (Transform)gui.m_player;
            if (_toolbar.transform.parent == desiredParent && _toolbarOnContainer == containerOpen)
                return;

            _toolbarOnContainer = containerOpen;
            _toolbar.transform.SetParent(desiredParent, false);
            var barRt = _toolbar.GetComponent<RectTransform>();
            barRt.anchorMin = new Vector2(1f, 0f);
            barRt.anchorMax = new Vector2(1f, 0f);
            barRt.pivot = new Vector2(1f, 1f);
            barRt.anchoredPosition = new Vector2(-4f, -12f);
            barRt.SetAsLastSibling();
        }

        [HarmonyPatch(typeof(InventoryGui), "Update")]
        private static class InventoryGuiUpdatePatch
        {
            private static void Postfix(InventoryGui __instance)
            {
                if (__instance == null || __instance.m_player == null)
                    return;

                if (_toolbar == null)
                    EnsureButtons(__instance);

                UpdateToolbarAnchor(__instance);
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
                UpdateToolbarAnchor(__instance);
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

        private static void ApplyTargetDialogOk(InventoryGui gui)
        {
            ItemDrop.ItemData item = _targetDialogItem;
            Inventory inv = _targetDialogInv;
            ClearTargetDialogState();

            if (gui != null && gui.m_splitDialog != null && item != null)
            {
                int maxStack = Math.Max(1, item.m_shared.m_maxStackSize);
                float rawVal = gui.m_splitDialog.m_splitSlider != null
                    ? gui.m_splitDialog.m_splitSlider.value
                    : gui.m_splitDialog.SliderValue;
                int target = Mathf.Clamp(Mathf.RoundToInt(rawVal), 1, maxStack);

                ItemFlags.SetLocked(item, true);
                ItemFlags.SetTargetCount(item, target);

                Player player = Player.m_localPlayer;
                if (player != null)
                {
                    RestockList.Set(player, item.m_shared.m_name, true, target);
                }

                inv?.Changed();
                ChestCountCache.Invalidate();
                player?.Message(MessageHud.MessageType.Center, $"Target count set to {target}");
            }

            gui?.HideSplitDialog();
        }

        [HarmonyPatch(typeof(SplitDialog), "SplitOk")]
        private static class SplitDialogOkButtonPatch
        {
            private static bool Prefix()
            {
                if (!_targetDialogActive)
                    return true;
                ApplyTargetDialogOk(InventoryGui.instance);
                return false;
            }
        }

        [HarmonyPatch(typeof(InventoryGui), "OnSplitOk")]
        private static class SplitOkTargetPatch
        {
            private static bool Prefix(InventoryGui __instance)
            {
                if (!_targetDialogActive)
                    return true;
                ApplyTargetDialogOk(__instance);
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
                _lockBtnBg.color = _brushMode == 1 ? new Color(1.00f, 0.78f, 0.30f, 1f) : Color.white;
            if (_targetBtnBg != null)
                _targetBtnBg.color = _brushMode == 3 ? new Color(1.00f, 0.78f, 0.30f, 1f) : Color.white;
        }

        private static void SetLayerRecursive(GameObject go, int layer)
        {
            if (go == null)
                return;
            go.layer = layer;
            Transform t = go.transform;
            for (int i = 0; i < t.childCount; i++)
                SetLayerRecursive(t.GetChild(i).gameObject, layer);
        }

        private static void StripClonedInteractiveComponents(GameObject go, bool destroyTooltipIfNoPrefab, bool destroyAllTooltips)
        {
            if (go == null)
                return;

            foreach (var c in go.GetComponentsInChildren<LayoutElement>(true))
                UnityEngine.Object.DestroyImmediate(c);
            foreach (var c in go.GetComponentsInChildren<UIGamePad>(true))
                UnityEngine.Object.DestroyImmediate(c);
            foreach (var c in go.GetComponentsInChildren<UIInputHandler>(true))
                UnityEngine.Object.DestroyImmediate(c);
            foreach (var c in go.GetComponentsInChildren<UIDragHandler>(true))
                UnityEngine.Object.DestroyImmediate(c);
            foreach (var c in go.GetComponentsInChildren<GraphicRaycaster>(true))
                UnityEngine.Object.DestroyImmediate(c);
            foreach (var c in go.GetComponentsInChildren<Canvas>(true))
                UnityEngine.Object.DestroyImmediate(c);

            foreach (var tip in go.GetComponentsInChildren<UITooltip>(true))
            {
                if (destroyAllTooltips || (destroyTooltipIfNoPrefab && tip.m_tooltipPrefab == null))
                    UnityEngine.Object.DestroyImmediate(tip);
            }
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
            var barRt = _toolbar.GetComponent<RectTransform>();
            if (barRt != null)
                barRt.sizeDelta = new Vector2(328f, show ? 70f : 56f);
        }

        private static void EnsureButtons(InventoryGui gui)
        {
            if (gui == null || gui.m_player == null)
                return;
            if (_toolbar != null)
                return;

            Transform existing = gui.m_player.Find("SSF_Toolbar")
                ?? (gui.m_container != null ? gui.m_container.Find("SSF_Toolbar") : null);
            if (existing != null)
            {
                _toolbar = existing.gameObject;
                return;
            }

            int uiLayer = gui.m_player.gameObject.layer;
            var bar = new GameObject("SSF_Toolbar", typeof(RectTransform));
            bar.layer = uiLayer;
            _toolbar = bar;
            bar.transform.SetParent(gui.m_player, false);

            var barRt = bar.GetComponent<RectTransform>();
            // Start cleanly BELOW the player inventory grid (never collides with Forsaken Power above);
            // UpdateToolbarAnchor moves it cleanly BELOW the open chest container whenever a chest is open.
            barRt.anchorMin = new Vector2(1f, 0f);
            barRt.anchorMax = new Vector2(1f, 0f);
            barRt.pivot = new Vector2(1f, 1f);
            barRt.anchoredPosition = new Vector2(-4f, -12f);
            barRt.sizeDelta = new Vector2(328f, SmartStoragePlugin.ShowToolbarButtonLabels.Value ? 70f : 56f);
            barRt.SetAsLastSibling();
            _toolbarOnContainer = false;

            TMP_FontAsset font = ResolveFont(gui);

            GameObject templateBtn = gui.m_tabCraft != null ? gui.m_tabCraft.gameObject : null;
            Sprite[] icons = GetButtonIcons();

            CreateIconButton(bar.transform, templateBtn, font, "StockBtn", icons[0], "Stock", "Quick Stack (Shift+E)", new Vector2(10f, -6f), () =>
            {
                Player p = Player.m_localPlayer;
                if (p != null) QuickStackService.Execute(p);
            });

            CreateIconButton(bar.transform, templateBtn, font, "RestockBtn", icons[1], "Restock", "Restock (Ctrl+E)", new Vector2(62f, -6f), () =>
            {
                Player p = Player.m_localPlayer;
                if (p != null) RestockService.Execute(p);
            });

            _lockBtnBg = CreateIconButton(bar.transform, templateBtn, font, "LockBtn", icons[2], "Lock", "Lock / Restock-Lock Brush (click cycles: Lock -> Restock-Lock -> Unlock; Alt+Click)", new Vector2(114f, -6f), () =>
            {
                _brushMode = _brushMode == 1 ? 0 : 1;
                UpdateBrushLabels();
            });

            _targetBtnBg = CreateIconButton(bar.transform, templateBtn, font, "TargetBtn", icons[5], "Target", "Set Target Count Slider (click item to adjust; VR-friendly)", new Vector2(166f, -6f), () =>
            {
                _brushMode = _brushMode == 3 ? 0 : 3;
                UpdateBrushLabels();
            });

            CreateIconButton(bar.transform, templateBtn, font, "LinkBtn", icons[4], "Link", "Link Input -> Output (Chest -> Factory or Factory -> Chest; click again or RMB to cancel)", new Vector2(218f, -6f), () =>
            {
                Player p = Player.m_localPlayer;
                if (p == null) return;
                InventoryGui.instance?.Hide();
                if (FactoryLinkingManager.IsLinking && FactoryLinkingManager.CurrentLinkMode != LinkModeKind.Unlink)
                    FactoryLinkingManager.CancelLinking(p, "Linking cancelled");
                else
                    FactoryLinkingManager.StartQuickLinkSequence(p);
            });

            CreateIconButton(bar.transform, templateBtn, font, "UnlinkBtn", icons[6], "Unlink", "Unlink a chest or factory ([E] Chest or Factory; click again or RMB to cancel)", new Vector2(270f, -6f), () =>
            {
                Player p = Player.m_localPlayer;
                if (p == null) return;
                InventoryGui.instance?.Hide();
                if (FactoryLinkingManager.CurrentLinkMode == LinkModeKind.Unlink)
                    FactoryLinkingManager.CancelLinking(p, "Unlinking cancelled");
                else
                    FactoryLinkingManager.StartUnlinkMode(p);
            });
            SetLayerRecursive(bar, uiLayer);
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
                int uiLayer = gui.m_player.gameObject.layer;
                _factoryPopup = new GameObject("SSF_FactoryPopup", typeof(RectTransform), typeof(Image));
                _factoryPopup.layer = uiLayer;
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

        private static Image CreateIconButton(Transform parent, GameObject templateBtn, TMP_FontAsset font, string name, Sprite iconSprite, string shortLabel, string tooltip, Vector2 pos, Action onClick)
        {
            int uiLayer = parent != null ? parent.gameObject.layer : 5;
            GameObject go;
            if (templateBtn != null)
            {
                go = UnityEngine.Object.Instantiate(templateBtn, parent);
                go.name = name;
                go.SetActive(true);
                StripClonedInteractiveComponents(go, destroyTooltipIfNoPrefab: true, destroyAllTooltips: false);
                var tip = go.GetComponent<UITooltip>();
                if (tip != null) tip.m_text = tooltip;

                // Deactivate any pre-existing cloned child objects (Text, Selected, gamepad hints, etc.)
                // and disable raycastTarget on their Graphics so they cannot intercept VR/mouse pointer hits.
                for (int i = 0; i < go.transform.childCount; i++)
                {
                    Transform child = go.transform.GetChild(i);
                    child.gameObject.SetActive(false);
                    foreach (var g in child.GetComponentsInChildren<Graphic>(true))
                        g.raycastTarget = false;
                }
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
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            btn.onClick = new Button.ButtonClickedEvent();
            btn.onClick.AddListener(() => onClick());

            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconGo.layer = uiLayer;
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
            lblGo.layer = uiLayer;
            lblGo.transform.SetParent(go.transform, false);
            var lrt = lblGo.GetComponent<RectTransform>();
            lrt.anchorMin = new Vector2(0.5f, 0f);
            lrt.anchorMax = new Vector2(0.5f, 0f);
            lrt.pivot = new Vector2(0.5f, 1f);
            lrt.anchoredPosition = new Vector2(0f, -1f);
            lrt.sizeDelta = new Vector2(54f, 16f);
            var ltxt = lblGo.GetComponent<TextMeshProUGUI>();
            TMP_FontAsset resolvedLblFont = font ?? ResolveFont();
            if (resolvedLblFont != null) ltxt.font = resolvedLblFont;
            ltxt.text = shortLabel;
            ltxt.fontSize = 11f;
            ltxt.fontStyle = FontStyles.Bold;
            ltxt.alignment = TextAlignmentOptions.Top;
            ltxt.color = new Color(0.98f, 0.92f, 0.72f, 1f);
            ltxt.textWrappingMode = TextWrappingModes.NoWrap;
            ltxt.raycastTarget = false;
            ltxt.outlineWidth = 0.25f;
            ltxt.outlineColor = new Color32(0, 0, 0, 235);
            lblGo.SetActive(SmartStoragePlugin.ShowToolbarButtonLabels.Value);

            SetLayerRecursive(go, uiLayer);
            return go.GetComponent<Image>();
        }

        private static TMP_Text CreateTextButton(Transform parent, GameObject templateBtn, string name, string label, Vector2 pos, float width, TMP_FontAsset font, Action onClick)
        {
            int uiLayer = parent != null ? parent.gameObject.layer : 5;
            GameObject go;
            if (templateBtn != null)
            {
                go = UnityEngine.Object.Instantiate(templateBtn, parent);
                go.name = name;
                go.SetActive(true);
                StripClonedInteractiveComponents(go, destroyTooltipIfNoPrefab: true, destroyAllTooltips: true);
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
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            btn.onClick = new Button.ButtonClickedEvent();
            btn.onClick.AddListener(() => onClick());

            TMP_Text tmp = go.GetComponentInChildren<TMP_Text>(true);
            if (tmp == null)
            {
                var txtGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                txtGo.layer = uiLayer;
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
            SetLayerRecursive(go, uiLayer);
            return tmp;
        }

        [HarmonyPatch(typeof(InventoryGrid), "OnLeftDown")]
        private static class GridClickLockPatch
        {
            private static bool Prefix(InventoryGrid __instance, UIInputHandler clickHandler)
            {
                try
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
                        bool locked = ItemFlags.IsLocked(item) || RestockList.Contains(player, item.m_shared.m_name);
                        if (!locked)
                        {
                            ItemFlags.SetLocked(item, true);
                            RestockList.Set(player, item.m_shared.m_name, true, 0);
                        }
                        OpenTargetCountDialog(item, inv, true);
                        return false;
                    }

                    if (restockMarkHeld)
                    {
                        bool newLocked = !(ItemFlags.IsLocked(item) || RestockList.Contains(player, item.m_shared.m_name));
                        RestockList.Set(player, item.m_shared.m_name, newLocked, 0);
                        ItemFlags.SetLocked(item, newLocked);
                        inv.Changed();
                        ChestCountCache.Invalidate();
                        player.Message(MessageHud.MessageType.Center, newLocked ? "Locked" : "Unlocked");
                    }
                    else
                    {
                        // Single unified toggle: Lock === Restock-Lock (no specific count unless set via Target slider)
                        bool isLocked = ItemFlags.IsLocked(item) || RestockList.Contains(player, item.m_shared.m_name);
                        if (!isLocked)
                        {
                            ItemFlags.SetLocked(item, true);
                            ItemFlags.SetTargetCount(item, 0);
                            RestockList.Set(player, item.m_shared.m_name, true, 0);
                            player.Message(MessageHud.MessageType.Center, "Locked");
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
                catch
                {
                    return true;
                }
            }

            internal static bool AreAllKeysHeld(BepInEx.Configuration.KeyboardShortcut shortcut)
            {
                try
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
                catch
                {
                    return false;
                }
            }
        }

        [HarmonyPatch(typeof(InventoryGrid), "OnRightDown")]
        private static class GridRightClickTargetPatch
        {
            private static bool Prefix(InventoryGrid __instance, UIInputHandler element)
            {
                try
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
                catch
                {
                    return true;
                }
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

                        bool hasLock = locked || restock;
                        UpdateDot(
                            el.gameObject.transform,
                            "SSF_LockDot",
                            hasLock,
                            new Vector2(6f, -6f),
                            new Color(1f, 0.72f, 0.05f, 0.95f));
                        UpdateDot(el.gameObject.transform, "SSF_RestockDot", false, Vector2.zero, Color.clear);
                        UpdateTargetText(
                            el.gameObject.transform,
                            targetCount,
                            new Vector2(15f, -0.5f),
                            new Color(1f, 0.85f, 0.30f, 1f),
                            el.m_amount?.font ?? ResolveFont());
                    }
                }
            }

            private static void UpdateTargetText(Transform slotTf, int targetCount, Vector2 pos, Color color, TMP_FontAsset slotFont)
            {
                Transform existing = slotTf.Find("SSF_TargetText");
                if (targetCount <= 0)
                {
                    if (existing != null && existing.gameObject.activeSelf)
                        existing.gameObject.SetActive(false);
                    return;
                }

                int uiLayer = slotTf.gameObject.layer;
                TMP_Text txt;
                if (existing == null)
                {
                    var go = new GameObject("SSF_TargetText", typeof(RectTransform), typeof(TextMeshProUGUI));
                    go.layer = uiLayer;
                    go.transform.SetParent(slotTf, false);
                    var rt = go.GetComponent<RectTransform>();
                    rt.anchorMin = new Vector2(0f, 1f);
                    rt.anchorMax = new Vector2(0f, 1f);
                    rt.pivot = new Vector2(0f, 1f);
                    rt.anchoredPosition = pos;
                    rt.sizeDelta = new Vector2(36f, 16f);
                    txt = go.GetComponent<TextMeshProUGUI>();
                    if (slotFont != null) txt.font = slotFont;
                    txt.fontSize = 13f;
                    txt.fontStyle = FontStyles.Bold;
                    txt.alignment = TextAlignmentOptions.TopLeft;
                    txt.textWrappingMode = TextWrappingModes.NoWrap;
                    txt.raycastTarget = false;
                    txt.outlineWidth = 0.25f;
                    txt.outlineColor = new Color32(0, 0, 0, 235);
                    go.transform.SetAsLastSibling();
                }
                else
                {
                    if (existing.gameObject.layer != uiLayer)
                        existing.gameObject.layer = uiLayer;
                    if (!existing.gameObject.activeSelf)
                        existing.gameObject.SetActive(true);
                    txt = existing.GetComponent<TMP_Text>();
                    if (txt.font == null && slotFont != null) txt.font = slotFont;
                }
                string newText = targetCount.ToString();
                if (txt.text != newText)
                    txt.text = newText;
                if (txt.color != color)
                    txt.color = color;
            }

            private static void UpdateDot(Transform slotTf, string dotName, bool active, Vector2 pos, Color color)
            {
                Transform existing = slotTf.Find(dotName);
                if (!active)
                {
                    if (existing != null && existing.gameObject.activeSelf)
                        existing.gameObject.SetActive(false);
                    return;
                }

                int uiLayer = slotTf.gameObject.layer;
                Image img;
                if (existing == null)
                {
                    var go = new GameObject(dotName, typeof(RectTransform), typeof(Image));
                    go.layer = uiLayer;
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
                    if (existing.gameObject.layer != uiLayer)
                        existing.gameObject.layer = uiLayer;
                    if (!existing.gameObject.activeSelf)
                        existing.gameObject.SetActive(true);
                    img = existing.GetComponent<Image>();
                }
                if (img.color != color)
                    img.color = color;
            }
        }
    }
}
