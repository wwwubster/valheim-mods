using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SmartStorageAndFactories
{
    internal static class ItemFlags
    {
        private const string LockedKey = "SSF_Locked";

        public static bool IsLocked(ItemDrop.ItemData item)
        {
            return item != null && item.m_customData != null
                && item.m_customData.TryGetValue(LockedKey, out string val) && val == "1";
        }

        public static void SetLocked(ItemDrop.ItemData item, bool locked)
        {
            if (item == null || item.m_customData == null)
                return;

            if (locked)
                item.m_customData[LockedKey] = "1";
            else
                item.m_customData.Remove(LockedKey);
        }

        public static void ToggleLocked(ItemDrop.ItemData item) => SetLocked(item, !IsLocked(item));
    }

    internal static class RestockList
    {
        private const string CustomDataKey = "SSF_RestockList";
        private const char Separator = '|';

        private static string _cachedRaw;
        private static long _cachedPlayerId;
        private static readonly HashSet<string> CachedSet = new HashSet<string>(StringComparer.Ordinal);

        public static bool Contains(Player player, string itemName)
        {
            return !string.IsNullOrEmpty(itemName) && GetSet(player).Contains(itemName);
        }

        public static void Set(Player player, string itemName, bool enabled)
        {
            if (player == null || string.IsNullOrEmpty(itemName))
                return;

            var list = new List<string>(GetAll(player));
            bool exists = list.Contains(itemName);
            if (enabled && !exists)
                list.Add(itemName);
            else if (!enabled && exists)
                list.Remove(itemName);
            else
                return;

            player.m_customData[CustomDataKey] = string.Join(Separator.ToString(), list);
            _cachedRaw = null;
        }

        public static IReadOnlyList<string> GetAll(Player player)
        {
            if (player == null || !player.m_customData.TryGetValue(CustomDataKey, out string raw) || string.IsNullOrEmpty(raw))
                return Array.Empty<string>();
            return raw.Split(new[] { Separator }, StringSplitOptions.RemoveEmptyEntries);
        }

        public static HashSet<string> GetSet(Player player)
        {
            if (player == null)
            {
                CachedSet.Clear();
                _cachedRaw = null;
                _cachedPlayerId = 0;
                return CachedSet;
            }

            long pid = player.GetPlayerID();
            player.m_customData.TryGetValue(CustomDataKey, out string raw);
            if (pid == _cachedPlayerId && string.Equals(raw, _cachedRaw, StringComparison.Ordinal))
                return CachedSet;

            _cachedPlayerId = pid;
            _cachedRaw = raw;
            CachedSet.Clear();
            if (!string.IsNullOrEmpty(raw))
            {
                foreach (string s in raw.Split(new[] { Separator }, StringSplitOptions.RemoveEmptyEntries))
                    CachedSet.Add(s);
            }
            return CachedSet;
        }
    }

    internal static class ChestCountCache
    {
        private static readonly Dictionary<Query, int> Totals = new Dictionary<Query, int>(QueryComparer.Instance);
        private static int _frame = -1;

        public static bool TryGet(string name, int quality, bool matchWorldLevel, out int chestTotal)
        {
            ExpireIfFrameChanged();
            return Totals.TryGetValue(new Query(name, quality, matchWorldLevel), out chestTotal);
        }

        public static void Store(string name, int quality, bool matchWorldLevel, int chestTotal)
        {
            ExpireIfFrameChanged();
            Totals[new Query(name, quality, matchWorldLevel)] = chestTotal;
        }

        public static void Invalidate()
        {
            if (Totals.Count > 0)
                Totals.Clear();
        }

        private static void ExpireIfFrameChanged()
        {
            int frame = Time.frameCount;
            if (frame != _frame)
            {
                _frame = frame;
                Invalidate();
            }
        }

        private readonly struct Query : IEquatable<Query>
        {
            private readonly string _name;
            private readonly int _quality;
            private readonly bool _matchWorldLevel;

            public Query(string name, int quality, bool matchWorldLevel)
            {
                _name = name;
                _quality = quality;
                _matchWorldLevel = matchWorldLevel;
            }

            public bool Equals(Query other) =>
                _quality == other._quality && _matchWorldLevel == other._matchWorldLevel && string.Equals(_name, other._name, StringComparison.Ordinal);

            public override bool Equals(object obj) => obj is Query other && Equals(other);

            public override int GetHashCode()
            {
                int hash = _name != null ? _name.GetHashCode() : 0;
                hash = (hash * 397) ^ _quality;
                return (hash * 397) ^ (_matchWorldLevel ? 1 : 0);
            }
        }

        private sealed class QueryComparer : IEqualityComparer<Query>
        {
            public static readonly QueryComparer Instance = new QueryComparer();
            public bool Equals(Query a, Query b) => a.Equals(b);
            public int GetHashCode(Query q) => q.GetHashCode();
        }
    }

    internal static class ContainerAccess
    {
        private const float CacheSeconds = 0.25f;
        private const float CacheMoveToleranceSqr = 0.25f;
        private const int CacheSlots = 32;
        private const int MaxHits = 8192;

        private static int _queryMask;
        private static bool _queryMaskResolved;
        private static int _vehicleLayer = -1;
        private static Collider[] _hits = new Collider[512];
        private static readonly CacheEntry[] Cache = CreateCache();
        private static readonly HashSet<Container> Seen = new HashSet<Container>();
        private static readonly DistanceComparer Comparer = new DistanceComparer();
        private static readonly MethodInfo CheckForChangesMethod = AccessTools.Method(typeof(Container), "CheckForChanges");

        private static int QueryMask
        {
            get
            {
                if (_queryMaskResolved)
                    return _queryMask;

                _queryMask = LayerMask.GetMask("piece", "piece_nonsolid", "vehicle", "Default", "static_solid", "Default_small");
                _vehicleLayer = LayerMask.NameToLayer("vehicle");
                _queryMaskResolved = true;
                if (_queryMask == 0)
                    _queryMask = ~0;
                return _queryMask;
            }
        }

        public static List<Container> Find(Vector3 origin, float radius, Player player, bool invalidateChestCountOnMiss = false)
        {
            var entry = GetCached(origin, radius);
            if (entry != null)
            {
                PruneDestroyed(entry.Containers);
                return entry.Containers;
            }

            if (invalidateChestCountOnMiss)
                ChestCountCache.Invalidate();

            entry = TakeOldestSlot();
            entry.Origin = origin;
            entry.Radius = radius;
            entry.Time = Time.time;

            var result = entry.Containers;
            result.Clear();
            Seen.Clear();

            long playerId = player != null ? player.GetPlayerID() : 0L;
            int hitCount = OverlapNearby(origin, radius);

            for (int i = 0; i < hitCount; i++)
            {
                Collider hit = _hits[i];
                if (hit == null)
                    continue;

                Container container = hit.GetComponentInParent<Container>();
                if (container == null && hit.gameObject.layer == _vehicleLayer)
                {
                    Vagon vagon = hit.GetComponentInParent<Vagon>();
                    if (vagon != null)
                        container = vagon.m_container;
                }

                if (container == null || !Seen.Add(container))
                    continue;

                if (!IsUsableBy(container, playerId))
                    continue;

                result.Add(container);
            }

            Comparer.Origin = origin;
            result.Sort(Comparer);
            return result;
        }

        public static Collider[] Hits => _hits;

        public static int OverlapNearby(Vector3 origin, float radius)
        {
            while (true)
            {
                int count = Physics.OverlapSphereNonAlloc(origin, radius, _hits, QueryMask);
                if (count < _hits.Length || _hits.Length >= MaxHits)
                    return count;
                _hits = new Collider[Mathf.Min(_hits.Length * 2, MaxHits)];
            }
        }

        public static bool HasRoomFor(Inventory inventory, string itemName)
        {
            if (inventory == null || string.IsNullOrEmpty(itemName))
                return false;
            return inventory.HaveEmptySlot() || inventory.FindFreeStackSpace(itemName, Game.m_worldLevel) > 0;
        }

        public static bool TryGetFreshWriteInventory(Container container, out Inventory inventory)
        {
            inventory = null;
            Player player = Player.m_localPlayer;
            if (container == null || player == null)
                return false;

            if (!IsUsableBy(container, player.GetPlayerID()))
                return false;

            ZNetView nview = container.m_nview;
            if (nview == null || !nview.IsValid())
                return false;

            if (CheckForChangesMethod != null)
            {
                try
                {
                    CheckForChangesMethod.Invoke(container, null);
                }
                catch
                {
                    return false;
                }
            }

            if (!IsUsableBy(container, player.GetPlayerID()))
                return false;

            if (!nview.IsOwner())
            {
                nview.ClaimOwnership();
                if (!nview.IsOwner())
                    return false;
            }

            ChestCountCache.Invalidate();
            inventory = container.GetInventory();
            return inventory != null;
        }

        public static bool TryClaimWriteAccess(ZNetView nview)
        {
            if (nview == null || !nview.IsValid())
                return false;
            if (nview.IsOwner())
                return true;
            nview.ClaimOwnership();
            return nview.IsOwner();
        }

        public static bool IsUsableBy(Container container, long playerId)
        {
            if (container == null || container.GetInventory() == null)
                return false;
            if (container.GetComponent<TombStone>() != null)
                return false;
            if (container.GetComponentInParent<Incinerator>() != null)
                return false;
            if (IsInUseByAnyone(container))
                return false;
            if (playerId != 0L && !container.CheckAccess(playerId))
                return false;
            return PrivateArea.CheckAccess(container.transform.position, 0f, false);
        }

        private static bool IsInUseByAnyone(Container container)
        {
            if (container.IsInUse())
                return true;
            return container.m_nview != null && container.m_nview.IsValid()
                && container.m_nview.GetZDO().GetInt(ZDOVars.s_inUse) == 1;
        }

        private static CacheEntry GetCached(Vector3 origin, float radius)
        {
            float now = Time.time;
            for (int i = 0; i < Cache.Length; i++)
            {
                CacheEntry entry = Cache[i];
                if (entry.Radius == radius
                    && now - entry.Time <= CacheSeconds
                    && (entry.Origin - origin).sqrMagnitude <= CacheMoveToleranceSqr)
                {
                    return entry;
                }
            }
            return null;
        }

        private static CacheEntry TakeOldestSlot()
        {
            CacheEntry oldest = Cache[0];
            for (int i = 1; i < Cache.Length; i++)
            {
                if (Cache[i].Time < oldest.Time)
                    oldest = Cache[i];
            }
            return oldest;
        }

        private static void PruneDestroyed(List<Container> containers)
        {
            for (int i = containers.Count - 1; i >= 0; i--)
            {
                if (containers[i] == null)
                    containers.RemoveAt(i);
            }
        }

        private static CacheEntry[] CreateCache()
        {
            var cache = new CacheEntry[CacheSlots];
            for (int i = 0; i < cache.Length; i++)
                cache[i] = new CacheEntry();
            return cache;
        }

        private sealed class CacheEntry
        {
            public Vector3 Origin;
            public float Radius = -1f;
            public float Time = float.NegativeInfinity;
            public readonly List<Container> Containers = new List<Container>();
        }

        private sealed class DistanceComparer : IComparer<Container>
        {
            public Vector3 Origin;
            public int Compare(Container a, Container b) =>
                (a.transform.position - Origin).sqrMagnitude.CompareTo((b.transform.position - Origin).sqrMagnitude);
        }
    }

    internal static class UnlockedInventory
    {
        public static int CountItems(Inventory inventory, string name, int quality = -1, bool matchWorldLevel = true)
        {
            if (inventory == null)
                return 0;

            int total = 0;
            var items = inventory.GetAllItems();
            for (int i = 0; i < items.Count; i++)
            {
                ItemDrop.ItemData item = items[i];
                if (item != null && !ItemFlags.IsLocked(item)
                    && (name == null || item.m_shared.m_name == name)
                    && (quality < 0 || item.m_quality == quality)
                    && (!matchWorldLevel || item.m_worldLevel >= Game.m_worldLevel))
                {
                    total += item.m_stack;
                }
            }
            return total;
        }

        public static bool HaveItem(Inventory inventory, string name, bool matchWorldLevel = true)
        {
            return FindItem(inventory, name, matchWorldLevel) != null;
        }

        public static ItemDrop.ItemData FindItem(Inventory inventory, string name, bool matchWorldLevel = true)
        {
            if (inventory == null)
                return null;

            var items = inventory.GetAllItems();
            for (int i = 0; i < items.Count; i++)
            {
                ItemDrop.ItemData item = items[i];
                if (item != null && !ItemFlags.IsLocked(item)
                    && item.m_shared.m_name == name
                    && (!matchWorldLevel || item.m_worldLevel >= Game.m_worldLevel))
                {
                    return item;
                }
            }
            return null;
        }

        public static int RemoveItems(Inventory inventory, string name, int amount, int quality = -1, bool matchWorldLevel = true)
        {
            if (inventory == null || amount <= 0)
                return 0;

            int removed = 0;
            var snapshot = new List<ItemDrop.ItemData>(inventory.GetAllItems());
            for (int i = 0; i < snapshot.Count && removed < amount; i++)
            {
                ItemDrop.ItemData item = snapshot[i];
                if (item != null && !ItemFlags.IsLocked(item)
                    && item.m_shared.m_name == name
                    && (quality < 0 || item.m_quality == quality)
                    && (!matchWorldLevel || item.m_worldLevel >= Game.m_worldLevel))
                {
                    removed += RemoveItem(inventory, item, amount - removed);
                }
            }
            return removed;
        }

        public static int RemoveItem(Inventory inventory, ItemDrop.ItemData item, int amount)
        {
            if (inventory == null || item == null || amount <= 0 || ItemFlags.IsLocked(item) || !inventory.ContainsItem(item))
                return 0;

            int before = item.m_stack;
            int requested = Math.Min(amount, before);
            if (!inventory.RemoveItem(item, requested))
                return 0;

            int after = inventory.ContainsItem(item) ? item.m_stack : 0;
            return Math.Min(requested, Math.Max(0, before - after));
        }
    }
}
