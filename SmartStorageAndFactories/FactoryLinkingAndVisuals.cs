using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace SmartStorageAndFactories
{
    internal enum LinkModeKind
    {
        None,
        SelectFactory,
        Input,
        Output,
        Unlink
    }

    internal static class FactoryLinkingManager
    {
        private const string LinkInKey = "SSF_LinkIn";
        private const string LinkOutKey = "SSF_LinkOut";
        private const string AutoOutKey = "SSF_AutoOut";
        private const string AnimalTypesKey = "SSF_AnimalTypes";

        private static readonly Color InputColor = new Color(0.30f, 0.79f, 0.94f, 0.95f);
        private static readonly Color OutputColor = new Color(1.00f, 0.72f, 0.05f, 0.95f);

        private static ZNetView _linkingFactory;
        private static string _linkingFactoryName;
        private static LinkModeKind _linkMode = LinkModeKind.None;
        private static bool _quickSequenceMode;
        private static Container _pendingInputChest;
        private static ZNetView _pendingInputFactory;
        private static string _pendingInputName;

        private static Material _lineMat;
        private static readonly List<GameObject> _activeVisuals = new List<GameObject>();
        private static ZNetView _lastVisualFactory;
        private static float _lastVisualRefresh;

        public static bool IsLinking => _linkMode != LinkModeKind.None && (_quickSequenceMode || _linkMode == LinkModeKind.SelectFactory || (_linkingFactory != null && _linkingFactory.IsValid()));

        private static readonly System.Reflection.FieldInfo WispSpawnerNViewField = AccessTools.Field(typeof(WispSpawner), "m_nview");

        public static ZNetView GetWispSpawnerNView(WispSpawner ws)
        {
            return ws != null && WispSpawnerNViewField != null
                ? WispSpawnerNViewField.GetValue(ws) as ZNetView
                : null;
        }

        public static ZNetView GetFactoryNView(GameObject hoverGo)
        {
            if (hoverGo == null)
                return null;

            Smelter sm = hoverGo.GetComponentInParent<Smelter>();
            if (sm != null) return sm.m_nview;
            CookingStation cs = hoverGo.GetComponentInParent<CookingStation>();
            if (cs != null) return cs.m_nview;
            Fermenter fm = hoverGo.GetComponentInParent<Fermenter>();
            if (fm != null) return fm.m_nview;
            Beehive bh = hoverGo.GetComponentInParent<Beehive>();
            if (bh != null) return bh.m_nview;
            SapCollector sc = hoverGo.GetComponentInParent<SapCollector>();
            if (sc != null) return sc.m_nview;
            WispSpawner ws = hoverGo.GetComponentInParent<WispSpawner>();
            if (ws != null) return GetWispSpawnerNView(ws);
            Fireplace fp = hoverGo.GetComponentInParent<Fireplace>();
            if (fp != null) return Traverse.Create(fp).Field("m_nview").GetValue<ZNetView>();
            return null;
        }

        public static ZNetView FindNearestFactory(Vector3 origin, float radius, out string displayName)
        {
            displayName = "Factory";
            // Prefer a factory the player is actively looking at before falling back to proximity
            Player p = Player.m_localPlayer;
            if (p != null)
            {
                GameObject hover = p.GetHoverObject();
                ZNetView hnv = GetFactoryNView(hover);
                if (hnv != null && hnv.IsValid() && Vector3.Distance(hnv.transform.position, origin) <= radius)
                {
                    displayName = GetFactoryDisplayName(hover);
                    return hnv;
                }
            }

            int count = ContainerAccess.OverlapNearby(origin, radius);
            ZNetView best = null;
            float bestDist = float.MaxValue;
            ZNetView bestFireplace = null;
            float bestFpDist = float.MaxValue;
            string fpName = "Fireplace";

            for (int i = 0; i < count; i++)
            {
                Collider hit = ContainerAccess.Hits[i];
                if (hit == null) continue;
                ZNetView nv = GetFactoryNView(hit.gameObject);
                if (nv == null || !nv.IsValid()) continue;
                float d = (nv.transform.position - origin).sqrMagnitude;
                bool isFireplaceOnly = hit.GetComponentInParent<Fireplace>() != null
                    && hit.GetComponentInParent<CookingStation>() == null
                    && hit.GetComponentInParent<Smelter>() == null
                    && hit.GetComponentInParent<Fermenter>() == null;

                if (isFireplaceOnly)
                {
                    if (d < bestFpDist)
                    {
                        bestFpDist = d;
                        bestFireplace = nv;
                        fpName = GetFactoryDisplayName(hit.gameObject);
                    }
                    continue;
                }

                if (d < bestDist)
                {
                    bestDist = d;
                    best = nv;
                    displayName = GetFactoryDisplayName(hit.gameObject);
                }
            }

            if (best != null)
                return best;
            if (bestFireplace != null)
            {
                displayName = fpName;
                return bestFireplace;
            }
            return null;
        }

        public static void StartLinkMode(ZNetView factoryNView, string factoryName, LinkModeKind mode, Player player)
        {
            if (factoryNView == null || !factoryNView.IsValid()) return;
            _linkingFactory = factoryNView;
            _linkingFactoryName = factoryName;
            _linkMode = mode;
            _quickSequenceMode = false;
            string kind = mode == LinkModeKind.Input ? "In" : "Out";
            player?.Message(MessageHud.MessageType.Center, $"Link {kind}: [E] Chest");
            RefreshVisualsNow(_linkingFactory);
        }

        public static void StartUnlinkMode(Player player)
        {
            _linkingFactory = null;
            _linkingFactoryName = null;
            _pendingInputChest = null;
            _pendingInputFactory = null;
            _pendingInputName = null;
            _quickSequenceMode = false;
            _linkMode = LinkModeKind.Unlink;
            CleanupVisuals();
            player?.Message(MessageHud.MessageType.Center, "Unlink: [E] Chest or Factory  ([RMB] Cancel)");
        }

        public static bool UnlinkAllFromFactory(ZNetView factoryNView, Player player)
        {
            if (factoryNView == null || !factoryNView.IsValid())
                return false;
            int inCount = GetLinkedIds(factoryNView, true).Count;
            int outCount = GetLinkedIds(factoryNView, false).Count;
            if (inCount == 0 && outCount == 0)
            {
                player?.Message(MessageHud.MessageType.Center, "Factory has no links");
                return false;
            }
            if (!ContainerAccess.TryClaimWriteAccess(factoryNView))
                return false;

            factoryNView.GetZDO().Set(LinkInKey, string.Empty);
            factoryNView.GetZDO().Set(LinkOutKey, string.Empty);
            RefreshVisualsNow(factoryNView);
            player?.Message(MessageHud.MessageType.Center, $"Unlinked factory ({inCount} In, {outCount} Out)");
            return true;
        }

        public static void StartQuickLinkSequence(Player player)
        {
            _linkingFactory = null;
            _linkingFactoryName = null;
            _pendingInputChest = null;
            _pendingInputFactory = null;
            _pendingInputName = null;
            _linkMode = LinkModeKind.Input;
            _quickSequenceMode = true;
            CleanupVisuals();
            player?.Message(MessageHud.MessageType.Center, "Link: [E] Input (chest or factory)");
        }

        public static void StartQuickLinkSequence(ZNetView factoryNView, string factoryName, Player player)
        {
            if (factoryNView == null || !factoryNView.IsValid()) return;
            _linkingFactory = factoryNView;
            _linkingFactoryName = factoryName;
            _pendingInputChest = null;
            _pendingInputFactory = null;
            _pendingInputName = null;
            _linkMode = LinkModeKind.Input;
            _quickSequenceMode = true;
            player?.Message(MessageHud.MessageType.Center, $"Link {factoryName} Input: [E] Chest");
            RefreshVisualsNow(_linkingFactory);
        }

        public static bool TryHandleFactoryInteractInLinkMode(ZNetView factoryNView, GameObject factoryGo, Humanoid user)
        {
            if (!IsLinking || factoryNView == null || !factoryNView.IsValid() || user != Player.m_localPlayer)
                return false;

            Player player = Player.m_localPlayer;
            string fname = GetFactoryDisplayName(factoryGo);

            if (_linkMode == LinkModeKind.Unlink)
            {
                UnlinkAllFromFactory(factoryNView, player);
                FinishQuickSequence(player, string.Empty);
                return true;
            }

            if (_quickSequenceMode)
            {
                if (_linkMode == LinkModeKind.Input)
                {
                    if (!FactorySupportsOutput(factoryNView))
                    {
                        CancelLinking(player, $"{fname} has no output");
                        return true;
                    }
                    _pendingInputFactory = factoryNView;
                    _pendingInputChest = null;
                    _pendingInputName = fname;
                    _linkingFactory = factoryNView;
                    _linkingFactoryName = fname;
                    _linkMode = LinkModeKind.Output;
                    player?.Message(MessageHud.MessageType.Center, $"From {fname} -> [E] Output chest");
                    RefreshVisualsNow(factoryNView);
                    return true;
                }

                // Output step: if user clicked an Input chest first, link chest -> this factory!
                if (_pendingInputChest != null)
                {
                    if (!FactorySupportsInput(factoryNView))
                    {
                        CancelLinking(player, $"{fname} has no input");
                        return true;
                    }
                    ToggleChestLink(factoryNView, _pendingInputChest, true, player);
                    FinishQuickSequence(player, $"Linked Chest -> {fname}");
                    return true;
                }

                CancelLinking(player, "Link a chest to a factory (or factory to a chest)");
                return true;
            }

            if (_linkMode == LinkModeKind.SelectFactory)
            {
                _linkingFactory = factoryNView;
                _linkingFactoryName = fname;
                _linkMode = LinkModeKind.Input;
                player?.Message(MessageHud.MessageType.Center, $"Link {_linkingFactoryName} Input: [E] Chest");
                RefreshVisualsNow(_linkingFactory);
                return true;
            }

            if (factoryNView == _linkingFactory)
            {
                CancelLinking(player);
                return true;
            }
            return false;
        }

        private static void FinishQuickSequence(Player player, string message)
        {
            _quickSequenceMode = false;
            _linkMode = LinkModeKind.None;
            _linkingFactory = null;
            _linkingFactoryName = null;
            _pendingInputChest = null;
            _pendingInputFactory = null;
            _pendingInputName = null;
            CleanupVisuals();
            if (!string.IsNullOrEmpty(message))
                player?.Message(MessageHud.MessageType.Center, message);
            else if (MessageHud.instance != null)
                MessageHud.instance.ShowMessage(MessageHud.MessageType.Center, string.Empty);
        }

        public static LinkModeKind CurrentLinkMode => _linkMode;

        public static bool IsLinkingThisFactory(ZNetView nview) => IsLinking && nview == _linkingFactory;

        public static string GetFactoryDisplayName(GameObject hoverGo)
        {
            if (hoverGo == null) return "Factory";
            Piece p = hoverGo.GetComponentInParent<Piece>();
            return p != null ? Localization.instance.Localize(p.m_name) : "Factory";
        }

        public static bool FactorySupportsInput(ZNetView factoryNView)
        {
            if (factoryNView == null || !factoryNView.IsValid())
                return true;
            GameObject go = factoryNView.gameObject;
            // Output-only generators never accept inputs.
            if (go.GetComponent<Beehive>() != null ||
                go.GetComponent<SapCollector>() != null ||
                go.GetComponent<WispSpawner>() != null)
            {
                return false;
            }
            return true;
        }

        public static bool FactorySupportsOutput(ZNetView factoryNView)
        {
            if (factoryNView == null || !factoryNView.IsValid())
                return true;
            GameObject go = factoryNView.gameObject;
            // Fireplaces/torches/braziers are fuel-input-only unless they are also a cooking station/smelter.
            if (go.GetComponent<Fireplace>() != null &&
                go.GetComponent<CookingStation>() == null &&
                go.GetComponent<Smelter>() == null &&
                go.GetComponent<Fermenter>() == null)
            {
                return false;
            }
            return true;
        }

        public static bool IsAutoOutputEnabled(ZNetView factoryNView)
        {
            if (!SmartStoragePlugin.GlobalAutoOutputEnabled.Value)
                return false;
            if (factoryNView == null || !factoryNView.IsValid())
                return true;
            return factoryNView.GetZDO().GetInt(AutoOutKey, 1) != 0;
        }

        public static void ToggleAutoOutput(ZNetView factoryNView, Player player)
        {
            if (factoryNView == null || !factoryNView.IsValid())
                return;
            if (!ContainerAccess.TryClaimWriteAccess(factoryNView))
                return;

            bool next = factoryNView.GetZDO().GetInt(AutoOutKey, 1) == 0;
            factoryNView.GetZDO().Set(AutoOutKey, next ? 1 : 0);
            player?.Message(MessageHud.MessageType.Center, $"Auto-Output: {(next ? "ON" : "OFF")}");
        }

        public static List<ZDOID> GetLinkedIds(ZNetView factoryNView, bool input)
        {
            var result = new List<ZDOID>();
            if (factoryNView == null || !factoryNView.IsValid())
                return result;

            string raw = factoryNView.GetZDO().GetString(input ? LinkInKey : LinkOutKey, string.Empty);
            if (string.IsNullOrEmpty(raw))
                return result;

            foreach (string part in raw.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] segs = part.Split(':');
                if (segs.Length == 2 && long.TryParse(segs[0], out long uid) && uint.TryParse(segs[1], out uint id))
                    result.Add(new ZDOID(uid, id));
            }
            if (!input && result.Count > 1)
            {
                ZDOID latest = result[result.Count - 1];
                result.Clear();
                result.Add(latest);
            }
            return result;
        }

        public static bool ToggleChestLink(ZNetView factoryNView, Container chest, bool input, Player player)
        {
            if (factoryNView == null || !factoryNView.IsValid() || chest == null || chest.m_nview == null || !chest.m_nview.IsValid())
                return false;
            if (!ContainerAccess.TryClaimWriteAccess(factoryNView))
                return false;

            ZDOID chestId = chest.m_nview.GetZDO().m_uid;
            var ids = GetLinkedIds(factoryNView, input);
            bool removed = false;
            bool replaced = false;
            for (int i = ids.Count - 1; i >= 0; i--)
            {
                if (ids[i] == chestId)
                {
                    ids.RemoveAt(i);
                    removed = true;
                }
            }
            if (!removed)
            {
                if (!input && ids.Count > 0)
                {
                    ids.Clear();
                    replaced = true;
                }
                ids.Add(chestId);
            }

            var serialized = new List<string>(ids.Count);
            for (int i = 0; i < ids.Count; i++)
                serialized.Add($"{ids[i].UserID}:{ids[i].ID}");

            factoryNView.GetZDO().Set(input ? LinkInKey : LinkOutKey, string.Join(",", serialized));
            if (input)
            {
                player?.Message(MessageHud.MessageType.Center,
                    removed ? $"Unlinked chest from Input ({ids.Count} left)" : $"Linked chest to Input ({ids.Count} total)");
            }
            else
            {
                player?.Message(MessageHud.MessageType.Center,
                    removed ? "Unlinked Output chest" : (replaced ? "Replaced Output chest" : "Linked Output chest"));
            }
            RefreshVisualsNow(factoryNView);
            return true;
        }

        private static readonly Dictionary<ZDOID, string> _pauseReasons = new Dictionary<ZDOID, string>();

        public static void SetPauseReason(ZNetView factoryNView, string reason)
        {
            if (factoryNView == null || !factoryNView.IsValid())
                return;
            ZDOID id = factoryNView.GetZDO().m_uid;
            if (string.IsNullOrEmpty(reason))
                _pauseReasons.Remove(id);
            else
                _pauseReasons[id] = reason;
        }

        public static bool CanPullForOutput(ZNetView factoryNView, Player player, ItemDrop outputItemPrefab, bool isBurningStation, out string pauseReason)
        {
            var outputs = ResolveLinkedContainers(factoryNView, false, player);
            bool hasLinkedOutput = outputs != null && outputs.Count > 0;

            if (!hasLinkedOutput)
            {
                if (isBurningStation && SmartStoragePlugin.RequireOutputChestForCooking.Value)
                {
                    pauseReason = "No Output — paused";
                    SetPauseReason(factoryNView, pauseReason);
                    return false;
                }
                pauseReason = null;
                SetPauseReason(factoryNView, null);
                return true;
            }

            if (!IsAutoOutputEnabled(factoryNView) || !SmartStoragePlugin.PauseWhenOutputFull.Value)
            {
                pauseReason = null;
                SetPauseReason(factoryNView, null);
                return true;
            }

            if (HasRoomInAnyContainer(outputs, outputItemPrefab))
            {
                pauseReason = null;
                SetPauseReason(factoryNView, null);
                return true;
            }

            pauseReason = "Output FULL — paused";
            SetPauseReason(factoryNView, pauseReason);
            return false;
        }

        private static bool HasRoomInAnyContainer(List<Container> containers, ItemDrop outputItemPrefab)
        {
            string itemName = outputItemPrefab?.m_itemData?.m_shared?.m_name;
            int maxStack = outputItemPrefab?.m_itemData?.m_shared?.m_maxStackSize ?? 1;
            int quality = outputItemPrefab?.m_itemData?.m_quality ?? 1;

            for (int i = 0; i < containers.Count; i++)
            {
                Inventory inv = containers[i]?.GetInventory();
                if (inv == null) continue;
                if (inv.FindEmptySlot(false).x >= 0)
                    return true;
                if (!string.IsNullOrEmpty(itemName) && maxStack > 1)
                {
                    var items = inv.GetAllItems();
                    for (int j = 0; j < items.Count; j++)
                    {
                        var it = items[j];
                        if (it != null && it.m_shared.m_name == itemName && it.m_quality == quality && it.m_stack < it.m_shared.m_maxStackSize)
                            return true;
                    }
                }
            }
            return false;
        }

        public static List<Container> ResolveInputContainers(ZNetView factoryNView, Vector3 origin, float fallbackRadius, Player player)
        {
            var linked = ResolveLinkedContainers(factoryNView, true, player);
            if (linked != null)
                return linked;

            if (!SmartStoragePlugin.AllowUnlinkedAutoFallback.Value)
                return new List<Container>();

            return ContainerAccess.Find(origin, fallbackRadius, player);
        }

        public static List<Container> ResolveOutputContainers(ZNetView factoryNView, Vector3 origin, float fallbackRadius, Player player, string itemName)
        {
            var linked = ResolveLinkedContainers(factoryNView, false, player);
            if (linked != null)
                return OrderOutputPreferSorted(linked, itemName);

            if (!SmartStoragePlugin.AllowUnlinkedAutoFallback.Value)
                return new List<Container>();

            return OrderOutputPreferSorted(ContainerAccess.Find(origin, fallbackRadius, player), itemName);
        }

        private static List<Container> ResolveLinkedContainers(ZNetView factoryNView, bool input, Player player)
        {
            var ids = GetLinkedIds(factoryNView, input);
            if (ids.Count == 0)
                return null;

            long pid = player != null ? player.GetPlayerID() : 0L;
            var list = new List<Container>(ids.Count);
            if (ZNetScene.instance == null)
                return list;

            for (int i = 0; i < ids.Count; i++)
            {
                GameObject go = ZNetScene.instance.FindInstance(ids[i]);
                if (go == null) continue;
                Container c = go.GetComponent<Container>();
                if (c != null && ContainerAccess.IsUsableBy(c, pid))
                    list.Add(c);
            }
            return list;
        }

        private static List<Container> OrderOutputPreferSorted(List<Container> candidates, string itemName)
        {
            if (candidates == null || candidates.Count <= 1 || string.IsNullOrEmpty(itemName))
                return candidates;

            var sorted = new List<Container>(candidates.Count);
            var rest = new List<Container>(candidates.Count);
            for (int i = 0; i < candidates.Count; i++)
            {
                Container c = candidates[i];
                if (c == null) continue;
                if (HoldsItem(c.GetInventory(), itemName))
                    sorted.Add(c);
                else
                    rest.Add(c);
            }
            sorted.AddRange(rest);
            return sorted;
        }

        private static bool HoldsItem(Inventory inv, string itemName)
        {
            if (inv == null) return false;
            var items = inv.GetAllItems();
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] != null && items[i].m_shared.m_name == itemName)
                    return true;
            }
            return false;
        }

        public static string GetAnimalTypeKey(Character ch)
        {
            if (ch == null) return string.Empty;
            string prefab = Utils.GetPrefabName(ch.gameObject);
            return string.IsNullOrEmpty(prefab) ? string.Empty : prefab.Trim();
        }

        public static List<string> GetLinkedAnimalTypes(Container chest)
        {
            var result = new List<string>();
            if (chest == null || chest.m_nview == null || !chest.m_nview.IsValid())
                return result;

            string raw = chest.m_nview.GetZDO().GetString(AnimalTypesKey, string.Empty);
            if (string.IsNullOrEmpty(raw))
                return result;

            foreach (string part in raw.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string trimmed = part.Trim();
                if (!string.IsNullOrEmpty(trimmed))
                    result.Add(trimmed);
            }
            return result;
        }

        public static bool ChestLinksAnimalType(Container chest, string animalType)
        {
            if (chest == null || string.IsNullOrEmpty(animalType))
                return false;
            var list = GetLinkedAnimalTypes(chest);
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i], animalType, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private static ZDOID _cachedCountChestId;
        private static int _cachedFactoryLinkCount;
        private static float _cachedFactoryLinkTime = -10f;

        public static int CountFactoryLinksForChest(Container chest)
        {
            if (chest == null || chest.m_nview == null || !chest.m_nview.IsValid() || ZNetScene.instance == null)
                return 0;
            ZDOID chestId = chest.m_nview.GetZDO().m_uid;
            if (chestId == _cachedCountChestId && Time.unscaledTime - _cachedFactoryLinkTime < 0.5f)
                return _cachedFactoryLinkCount;

            int count = 0;
            var views = UnityEngine.Object.FindObjectsByType<ZNetView>(FindObjectsSortMode.None);
            string token = $"{chestId.UserID}:{chestId.ID}";
            for (int i = 0; i < views.Length; i++)
            {
                ZNetView nv = views[i];
                if (nv == null || !nv.IsValid()) continue;
                ZDO zdo = nv.GetZDO();
                string linkIn = zdo.GetString(LinkInKey, string.Empty);
                string linkOut = zdo.GetString(LinkOutKey, string.Empty);
                if ((!string.IsNullOrEmpty(linkIn) && linkIn.Contains(token)) ||
                    (!string.IsNullOrEmpty(linkOut) && linkOut.Contains(token)))
                {
                    count++;
                }
            }
            _cachedCountChestId = chestId;
            _cachedFactoryLinkCount = count;
            _cachedFactoryLinkTime = Time.unscaledTime;
            return count;
        }

        public static bool UnlinkAllFromChest(Container chest, Player player)
        {
            if (chest == null || chest.m_nview == null || !chest.m_nview.IsValid())
                return false;

            ZDOID chestId = chest.m_nview.GetZDO().m_uid;
            int factoryRemoved = 0;
            int animalRemoved = 0;

            var animals = GetLinkedAnimalTypes(chest);
            if (animals.Count > 0 && ContainerAccess.TryClaimWriteAccess(chest.m_nview))
            {
                animalRemoved = animals.Count;
                chest.m_nview.GetZDO().Set(AnimalTypesKey, string.Empty);
            }

            var views = UnityEngine.Object.FindObjectsByType<ZNetView>(FindObjectsSortMode.None);
            for (int i = 0; i < views.Length; i++)
            {
                ZNetView nv = views[i];
                if (nv == null || !nv.IsValid()) continue;
                bool touched = false;
                if (RemoveChestIdFromKey(nv, chestId, true)) touched = true;
                if (RemoveChestIdFromKey(nv, chestId, false)) touched = true;
                if (touched)
                {
                    factoryRemoved++;
                    if (_lastVisualFactory == nv)
                        RefreshVisualsNow(nv);
                }
            }

            if (factoryRemoved == 0 && animalRemoved == 0)
            {
                player?.Message(MessageHud.MessageType.Center, "Chest has no links");
                return false;
            }

            var parts = new List<string>(2);
            if (factoryRemoved > 0) parts.Add($"{factoryRemoved} factor{(factoryRemoved == 1 ? "y" : "ies")}");
            if (animalRemoved > 0) parts.Add($"{animalRemoved} animal type{(animalRemoved == 1 ? "" : "s")}");
            player?.Message(MessageHud.MessageType.Center, $"Unlinked chest from {string.Join(" & ", parts)}");
            return true;
        }

        private static bool RemoveChestIdFromKey(ZNetView factoryNView, ZDOID chestId, bool input)
        {
            var ids = GetLinkedIds(factoryNView, input);
            if (ids.Count == 0) return false;
            int before = ids.Count;
            ids.RemoveAll(id => id == chestId);
            if (ids.Count == before) return false;
            if (!ContainerAccess.TryClaimWriteAccess(factoryNView)) return false;

            var serialized = new List<string>(ids.Count);
            for (int i = 0; i < ids.Count; i++)
                serialized.Add($"{ids[i].UserID}:{ids[i].ID}");
            factoryNView.GetZDO().Set(input ? LinkInKey : LinkOutKey, string.Join(",", serialized));
            return true;
        }

        public static bool ToggleAnimalTypeLink(Container chest, Character animal, Player player)
        {
            if (chest == null || chest.m_nview == null || !chest.m_nview.IsValid() || animal == null)
                return false;
            string animalType = GetAnimalTypeKey(animal);
            if (string.IsNullOrEmpty(animalType))
                return false;
            if (!ContainerAccess.TryClaimWriteAccess(chest.m_nview))
                return false;

            var list = GetLinkedAnimalTypes(chest);
            bool removed = false;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (string.Equals(list[i], animalType, StringComparison.OrdinalIgnoreCase))
                {
                    list.RemoveAt(i);
                    removed = true;
                }
            }
            if (!removed)
                list.Add(animalType);

            chest.m_nview.GetZDO().Set(AnimalTypesKey, string.Join(",", list));
            string display = !string.IsNullOrEmpty(animalType) ? animalType : animal.GetHoverName();
            player?.Message(MessageHud.MessageType.Center,
                removed ? $"Unlinked chest from {display}" : $"Linked chest to {display} (all {display}s)");
            return true;
        }

        public static bool TryHandleAnimalInteractInLinkMode(Character animal, Humanoid user)
        {
            if (!IsLinking || animal == null || user != Player.m_localPlayer)
                return false;

            Player player = Player.m_localPlayer;
            if (_quickSequenceMode && _linkMode == LinkModeKind.Output && _pendingInputChest != null)
            {
                if (ToggleAnimalTypeLink(_pendingInputChest, animal, player))
                {
                    string display = GetAnimalTypeKey(animal);
                    FinishQuickSequence(player, $"Linked Chest -> {display}");
                }
                return true;
            }
            return false;
        }

        public static string GetLinkHintActionLabel()
        {
            if (_quickSequenceMode)
            {
                if (_linkMode == LinkModeKind.Input)
                    return "Pick Input";
                if (_pendingInputChest != null)
                    return "Pick Factory / Animal";
                if (_pendingInputFactory != null)
                    return "Pick Output Chest";
                return "Pick Output";
            }
            if (_linkMode == LinkModeKind.Unlink)
                return "Unlink";
            if (_linkMode == LinkModeKind.SelectFactory)
                return "Pick Factory";
            if (_linkMode == LinkModeKind.Input)
                return "Link In Chest";
            if (_linkMode == LinkModeKind.Output)
                return "Link Out Chest";
            return "Link";
        }

        public static string BuildHoverSuffix(ZNetView factoryNView)
        {
            if (factoryNView == null || !factoryNView.IsValid())
                return string.Empty;

            bool hasIn = FactorySupportsInput(factoryNView);
            bool hasOut = FactorySupportsOutput(factoryNView);
            string pauseTxt = _pauseReasons.TryGetValue(factoryNView.GetZDO().m_uid, out string reason) && !string.IsNullOrEmpty(reason)
                ? $"  <color=#FF6B6B>({reason})</color>"
                : string.Empty;

            var parts = new List<string>(3);
            if (hasIn)
                parts.Add($"<color=#4CC9F0>In: {GetLinkedIds(factoryNView, true).Count}</color>");
            if (hasOut)
            {
                parts.Add($"<color=#FFB703>Out: {GetLinkedIds(factoryNView, false).Count}</color>");
                bool autoOut = IsAutoOutputEnabled(factoryNView);
                string autoTxt = autoOut ? "<color=#90EE90>ON</color>" : "<color=#FF6B6B>OFF</color>";
                parts.Add($"Auto-Out: {autoTxt}");
            }

            if (parts.Count == 0)
                return string.Empty;

            return "\n" + string.Join("  ", parts) + pauseTxt;
        }

        public static void Update(Player player)
        {
            if (IsLinking && Input.GetMouseButtonDown(1))
            {
                CancelLinking(player, "Linking cancelled");
                return;
            }

            GameObject hover = player.GetHoverObject();
            ZNetView hoverFactory = GetFactoryNView(hover);

            if (player.TakeInput())
            {
                if (Input.GetKeyDown(SmartStoragePlugin.LinkInputKey.Value))
                    HandleLinkKey(player, hover, hoverFactory, LinkModeKind.Input);
                else if (Input.GetKeyDown(SmartStoragePlugin.LinkOutputKey.Value))
                    HandleLinkKey(player, hover, hoverFactory, LinkModeKind.Output);
                else if (hoverFactory != null && Input.GetKeyDown(SmartStoragePlugin.ToggleAutoOutputKey.Value) && FactorySupportsOutput(hoverFactory))
                    ToggleAutoOutput(hoverFactory, player);
                else if (Input.GetKeyDown(SmartStoragePlugin.UnlinkKey.Value))
                {
                    if (hoverFactory != null)
                        UnlinkAllFromFactory(hoverFactory, player);
                    else
                    {
                        Container hoverChest = hover != null ? hover.GetComponentInParent<Container>() : null;
                        if (hoverChest != null)
                            UnlinkAllFromChest(hoverChest, player);
                        else if (IsLinking && _linkMode == LinkModeKind.Unlink)
                            CancelLinking(player, "Unlinking cancelled");
                        else
                            StartUnlinkMode(player);
                    }
                }
                else if (IsLinking && hover != null && ZInput.GetButtonDown("Use"))
                {
                    WispSpawner hoverWisp = hover.GetComponentInParent<WispSpawner>();
                    if (hoverWisp != null)
                    {
                        ZNetView wsNv = GetWispSpawnerNView(hoverWisp);
                        if (wsNv != null)
                            TryHandleFactoryInteractInLinkMode(wsNv, hoverWisp.gameObject, player);
                    }
                    else if (_quickSequenceMode && _linkMode == LinkModeKind.Output && _pendingInputChest != null)
                    {
                        Character hoverChar = hover.GetComponentInParent<Character>();
                        if (hoverChar != null && hoverChar != player && (hoverChar.IsTamed() || hoverChar.GetComponent<Tameable>() != null))
                            TryHandleAnimalInteractInLinkMode(hoverChar, player);
                    }
                }
            }

            ZNetView targetForVisuals = IsLinking ? _linkingFactory : hoverFactory;
            if (targetForVisuals != _lastVisualFactory)
                RefreshVisualsNow(targetForVisuals);
        }

        private static void HandleLinkKey(Player player, GameObject hover, ZNetView hoverFactory, LinkModeKind mode)
        {
            if (IsLinking)
            {
                Container hoverChest = hover != null ? hover.GetComponentInParent<Container>() : null;
                if (hoverChest != null)
                {
                    ToggleChestLink(_linkingFactory, hoverChest, _linkMode == LinkModeKind.Input, player);
                    return;
                }

                if (_linkMode == mode && hoverFactory == _linkingFactory)
                {
                    CancelLinking(player);
                    return;
                }
            }

            if (hoverFactory != null && hoverFactory.IsValid())
            {
                string fname = GetFactoryDisplayName(hover);
                if (mode == LinkModeKind.Input && !FactorySupportsInput(hoverFactory))
                {
                    player.Message(MessageHud.MessageType.Center, $"{fname} has no input");
                    return;
                }
                if (mode == LinkModeKind.Output && !FactorySupportsOutput(hoverFactory))
                {
                    player.Message(MessageHud.MessageType.Center, $"{fname} has no output");
                    return;
                }
                _linkingFactory = hoverFactory;
                _linkingFactoryName = fname;
                _linkMode = mode;
                string kind = mode == LinkModeKind.Input ? "In" : "Out";
                player.Message(MessageHud.MessageType.Center, $"Link {kind}: [E] Chest");
                RefreshVisualsNow(_linkingFactory);
            }
            else if (IsLinking)
            {
                CancelLinking(player);
            }
        }

        public static void CancelLinking(Player player = null, string message = "Factory linking finished")
        {
            _linkMode = LinkModeKind.None;
            _quickSequenceMode = false;
            _linkingFactory = null;
            _linkingFactoryName = null;
            _pendingInputChest = null;
            _pendingInputFactory = null;
            _pendingInputName = null;
            CleanupVisuals();
            if (!string.IsNullOrEmpty(message))
                player?.Message(MessageHud.MessageType.Center, message);
            else if (MessageHud.instance != null)
                MessageHud.instance.ShowMessage(MessageHud.MessageType.Center, string.Empty);
        }

        public static bool TryHandleChestInteractInLinkMode(Container chest, Humanoid user)
        {
            if (!IsLinking || chest == null || user != Player.m_localPlayer)
                return false;

            Player player = Player.m_localPlayer;

            if (_linkMode == LinkModeKind.Unlink)
            {
                UnlinkAllFromChest(chest, player);
                FinishQuickSequence(player, string.Empty);
                return true;
            }

            if (_quickSequenceMode)
            {
                if (_linkMode == LinkModeKind.Input)
                {
                    _pendingInputChest = chest;
                    _pendingInputFactory = null;
                    _pendingInputName = "Chest";
                    _linkMode = LinkModeKind.Output;
                    player?.Message(MessageHud.MessageType.Center, "From Chest -> [E] Factory or Animal");
                    return true;
                }

                // Output step: if user clicked a factory first, link that factory -> this chest!
                if (_pendingInputFactory != null && _pendingInputFactory.IsValid())
                {
                    ToggleChestLink(_pendingInputFactory, chest, false, player);
                    FinishQuickSequence(player, $"Linked {_pendingInputName} -> Chest");
                    return true;
                }

                CancelLinking(player, "Link a chest to a factory (or factory to a chest)");
                return true;
            }

            if (_linkMode == LinkModeKind.SelectFactory)
            {
                player?.Message(MessageHud.MessageType.Center, "Select a factory first ([E] Factory)");
                return true;
            }

            bool wasInput = _linkMode == LinkModeKind.Input;
            ToggleChestLink(_linkingFactory, chest, wasInput, player);
            return true;
        }

        private static Material GetLineMaterial()
        {
            if (_lineMat == null)
            {
                Shader sh = Shader.Find("Sprites/Default");
                _lineMat = new Material(sh != null ? sh : Shader.Find("Standard"));
            }
            return _lineMat;
        }

        private static Vector3 GetFactoryAnchorPoint(ZNetView factoryNView, bool input)
        {
            Vector3 fallback = factoryNView.transform.position + Vector3.up * 1.15f;
            GameObject go = factoryNView.gameObject;

            Smelter sm = go.GetComponent<Smelter>();
            if (sm != null)
            {
                if (input)
                {
                    if (sm.m_addOreSwitch != null) return sm.m_addOreSwitch.transform.position;
                    if (sm.m_addWoodSwitch != null) return sm.m_addWoodSwitch.transform.position;
                }
                else
                {
                    if (sm.m_outputPoint != null) return sm.m_outputPoint.position;
                    if (sm.m_emptyOreSwitch != null) return sm.m_emptyOreSwitch.transform.position;
                }
                return fallback;
            }

            CookingStation cs = go.GetComponent<CookingStation>();
            if (cs != null)
            {
                if (input)
                {
                    if (cs.m_addFoodSwitch != null) return cs.m_addFoodSwitch.transform.position;
                    if (cs.m_slots != null && cs.m_slots.Length > 0 && cs.m_slots[0] != null) return cs.m_slots[0].position;
                }
                else
                {
                    if (cs.m_spawnPoint != null) return cs.m_spawnPoint.position;
                    if (cs.m_slots != null && cs.m_slots.Length > 0 && cs.m_slots[0] != null) return cs.m_slots[0].position;
                }
                return fallback;
            }

            Fermenter fm = go.GetComponent<Fermenter>();
            if (fm != null)
            {
                if (input)
                {
                    if (fm.m_addSwitch != null) return fm.m_addSwitch.transform.position;
                }
                else
                {
                    if (fm.m_outputPoint != null) return fm.m_outputPoint.position;
                    if (fm.m_tapSwitch != null) return fm.m_tapSwitch.transform.position;
                }
                return fallback;
            }

            Beehive bh = go.GetComponent<Beehive>();
            if (bh != null && !input && bh.m_spawnPoint != null)
                return bh.m_spawnPoint.position;

            SapCollector sc = go.GetComponent<SapCollector>();
            if (sc != null && !input && sc.m_spawnPoint != null)
                return sc.m_spawnPoint.position;

            WispSpawner ws = go.GetComponent<WispSpawner>();
            if (ws != null && !input && ws.m_spawnPoint != null)
                return ws.m_spawnPoint.position;

            Fireplace fp = go.GetComponent<Fireplace>();
            if (fp != null && input)
                return fp.transform.position + Vector3.up * 0.45f;

            return fallback;
        }

        private static void RefreshVisualsNow(ZNetView factoryNView)
        {
            CleanupVisuals();
            _lastVisualFactory = factoryNView;
            _lastVisualRefresh = Time.time;

            if (factoryNView == null || !factoryNView.IsValid() || ZNetScene.instance == null)
                return;

            Vector3 inputAnchor = GetFactoryAnchorPoint(factoryNView, true);
            Vector3 outputAnchor = GetFactoryAnchorPoint(factoryNView, false);
            var inIds = GetLinkedIds(factoryNView, true);
            var outIds = GetLinkedIds(factoryNView, false);

            SpawnLinkDots(inputAnchor, inIds, InputColor, 0f);
            SpawnLinkDots(outputAnchor, outIds, OutputColor, 0.14f);
        }

        private static GameObject _connectionPrefab;

        private static GameObject GetConnectionPrefab()
        {
            if (_connectionPrefab != null)
                return _connectionPrefab;

            if (ZNetScene.instance != null)
            {
                GameObject direct = ZNetScene.instance.GetPrefab("vfx_ExtensionConnection");
                if (direct != null)
                {
                    _connectionPrefab = direct;
                    return _connectionPrefab;
                }

                foreach (string name in new[] { "piece_workbench_ext1", "piece_workbench_ext2", "piece_workbench_ext3", "piece_forge_ext1", "piece_cauldron_ext1_spice" })
                {
                    GameObject pf = ZNetScene.instance.GetPrefab(name);
                    var ext = pf != null ? pf.GetComponent<StationExtension>() : null;
                    if (ext != null && ext.m_connectionPrefab != null)
                    {
                        _connectionPrefab = ext.m_connectionPrefab;
                        return _connectionPrefab;
                    }
                }
            }

            var allExt = Traverse.Create(typeof(StationExtension)).Field("m_allExtensions").GetValue<List<StationExtension>>();
            if (allExt != null)
            {
                for (int i = 0; i < allExt.Count; i++)
                {
                    if (allExt[i] != null && allExt[i].m_connectionPrefab != null)
                    {
                        _connectionPrefab = allExt[i].m_connectionPrefab;
                        return _connectionPrefab;
                    }
                }
            }
            return null;
        }

        private static void SpawnLinkDots(Vector3 factoryPos, List<ZDOID> ids, Color color, float heightOffset)
        {
            GameObject prefab = GetConnectionPrefab();
            bool isInput = heightOffset == 0f;

            for (int i = 0; i < ids.Count; i++)
            {
                GameObject chestGo = ZNetScene.instance.FindInstance(ids[i]);
                if (chestGo == null) continue;

                Vector3 chestPos = chestGo.transform.position + Vector3.up * (0.65f + heightOffset);
                Vector3 fromPos = isInput ? chestPos : factoryPos;
                Vector3 toPos = isInput ? factoryPos : chestPos;
                Vector3 delta = toPos - fromPos;
                float dist = delta.magnitude;
                if (dist < 0.05f) continue;

                if (prefab != null)
                {
                    GameObject conn = UnityEngine.Object.Instantiate(prefab, fromPos, Quaternion.LookRotation(delta.normalized));
                    conn.transform.localScale = new Vector3(1f, 1f, dist);

                    foreach (var ps in conn.GetComponentsInChildren<ParticleSystem>(true))
                    {
                        var main = ps.main;
                        main.startColor = new ParticleSystem.MinMaxGradient(color);
                    }
                    foreach (var r in conn.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r is ParticleSystemRenderer || r.material == null)
                            continue;
                        if (r.material.HasProperty("_Color"))
                        {
                            Color orig = r.material.color;
                            r.material.color = new Color(color.r, color.g, color.b, orig.a);
                        }
                        if (r.material.HasProperty("_TintColor"))
                        {
                            Color orig = r.material.GetColor("_TintColor");
                            r.material.SetColor("_TintColor", new Color(color.r, color.g, color.b, orig.a));
                        }
                    }
                    _activeVisuals.Add(conn);
                }
                else
                {
                    // Fallback if no StationExtension prefab is loaded yet
                    var lineGo = new GameObject("SSF_LinkLine");
                    var lr = lineGo.AddComponent<LineRenderer>();
                    lr.sharedMaterial = GetLineMaterial();
                    lr.startColor = color;
                    lr.endColor = color;
                    lr.startWidth = 0.03f;
                    lr.endWidth = 0.03f;
                    lr.positionCount = 2;
                    lr.SetPosition(0, fromPos);
                    lr.SetPosition(1, toPos);
                    _activeVisuals.Add(lineGo);
                }
            }
        }

        public static void CleanupVisuals()
        {
            for (int i = 0; i < _activeVisuals.Count; i++)
            {
                GameObject go = _activeVisuals[i];
                if (go == null) continue;
                var systems = go.GetComponentsInChildren<ParticleSystem>(true);
                for (int j = 0; j < systems.Length; j++)
                    systems[j].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                go.SetActive(false);
                UnityEngine.Object.Destroy(go);
            }
            _activeVisuals.Clear();
            _lastVisualFactory = null;
        }
    }

    internal static class FactoryLinkingPatches
    {
        [HarmonyPatch(typeof(Container), nameof(Container.Interact))]
        private static class ContainerInteractPatch
        {
            private static bool Prefix(Container __instance, Humanoid character, bool hold, bool alt, ref bool __result)
            {
                if (hold || alt)
                    return true;

                bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
                if (character == Player.m_localPlayer && (shift || ctrl))
                {
                    __result = true;
                    return false;
                }

                if (FactoryLinkingManager.TryHandleChestInteractInLinkMode(__instance, character))
                {
                    __result = true;
                    return false;
                }
                return true;
            }
        }

        [HarmonyPatch(typeof(Fermenter), nameof(Fermenter.Interact))]
        private static class FermenterFinishLinkPatch
        {
            private static bool Prefix(Fermenter __instance, Humanoid user, bool hold, ref bool __result)
            {
                if (!hold && __instance != null && FactoryLinkingManager.TryHandleFactoryInteractInLinkMode(__instance.m_nview, __instance.gameObject, user))
                {
                    __result = true;
                    return false;
                }
                return true;
            }
        }

        [HarmonyPatch(typeof(Beehive), nameof(Beehive.Interact))]
        private static class BeehiveFinishLinkPatch
        {
            private static bool Prefix(Beehive __instance, Humanoid character, bool repeat, ref bool __result)
            {
                if (!repeat && __instance != null && FactoryLinkingManager.TryHandleFactoryInteractInLinkMode(__instance.m_nview, __instance.gameObject, character))
                {
                    __result = true;
                    return false;
                }
                return true;
            }
        }

        [HarmonyPatch(typeof(SapCollector), nameof(SapCollector.Interact))]
        private static class SapCollectorFinishLinkPatch
        {
            private static bool Prefix(SapCollector __instance, Humanoid character, bool repeat, ref bool __result)
            {
                if (!repeat && __instance != null && FactoryLinkingManager.TryHandleFactoryInteractInLinkMode(__instance.m_nview, __instance.gameObject, character))
                {
                    __result = true;
                    return false;
                }
                return true;
            }
        }

        [HarmonyPatch(typeof(Fireplace), nameof(Fireplace.Interact))]
        private static class FireplaceFinishLinkPatch
        {
            private static bool Prefix(Fireplace __instance, Humanoid user, bool hold, ref bool __result)
            {
                if (!hold && __instance != null && FactoryLinkingManager.TryHandleFactoryInteractInLinkMode(__instance.m_nview, __instance.gameObject, user))
                {
                    __result = true;
                    return false;
                }
                return true;
            }
        }

        [HarmonyPatch(typeof(Smelter), "OnAddOre")]
        private static class SmelterFinishLinkPatch
        {
            private static bool Prefix(Smelter __instance, Humanoid user, ref bool __result)
            {
                if (__instance != null && FactoryLinkingManager.TryHandleFactoryInteractInLinkMode(__instance.m_nview, __instance.gameObject, user))
                {
                    __result = true;
                    return false;
                }
                return true;
            }
        }

        [HarmonyPatch(typeof(Smelter), "OnAddFuel")]
        private static class SmelterFuelLinkPatch
        {
            private static bool Prefix(Smelter __instance, Humanoid user, ref bool __result)
            {
                if (__instance != null && FactoryLinkingManager.TryHandleFactoryInteractInLinkMode(__instance.m_nview, __instance.gameObject, user))
                {
                    __result = true;
                    return false;
                }
                return true;
            }
        }

        [HarmonyPatch(typeof(CookingStation), "OnAddFoodSwitch")]
        private static class CookingFinishLinkPatch
        {
            private static bool Prefix(CookingStation __instance, Humanoid user, ref bool __result)
            {
                if (__instance != null && FactoryLinkingManager.TryHandleFactoryInteractInLinkMode(__instance.m_nview, __instance.gameObject, user))
                {
                    __result = true;
                    return false;
                }
                return true;
            }
        }

        [HarmonyPatch(typeof(CookingStation), "OnAddFuelSwitch")]
        private static class CookingFuelLinkPatch
        {
            private static bool Prefix(CookingStation __instance, Humanoid user, ref bool __result)
            {
                if (__instance != null && FactoryLinkingManager.TryHandleFactoryInteractInLinkMode(__instance.m_nview, __instance.gameObject, user))
                {
                    __result = true;
                    return false;
                }
                return true;
            }
        }

        [HarmonyPatch(typeof(Smelter), "OnHoverAddOre")]
        private static class SmelterHoverOrePatch
        {
            private static void Postfix(Smelter __instance, ref string __result)
            {
                if (__instance != null && !string.IsNullOrEmpty(__result))
                    __result += FactoryLinkingManager.BuildHoverSuffix(__instance.m_nview);
            }
        }

        [HarmonyPatch(typeof(Smelter), "OnHoverAddFuel")]
        private static class SmelterHoverFuelPatch
        {
            private static void Postfix(Smelter __instance, ref string __result)
            {
                if (__instance != null && !string.IsNullOrEmpty(__result))
                    __result += FactoryLinkingManager.BuildHoverSuffix(__instance.m_nview);
            }
        }

        [HarmonyPatch(typeof(CookingStation), nameof(CookingStation.GetHoverText))]
        private static class CookingHoverPatch
        {
            private static void Postfix(CookingStation __instance, ref string __result)
            {
                if (__instance != null && !string.IsNullOrEmpty(__result))
                    __result += FactoryLinkingManager.BuildHoverSuffix(__instance.m_nview);
            }
        }

        [HarmonyPatch(typeof(Fermenter), nameof(Fermenter.GetHoverText))]
        private static class FermenterHoverPatch
        {
            private static void Postfix(Fermenter __instance, ref string __result)
            {
                if (__instance != null && !string.IsNullOrEmpty(__result))
                    __result += FactoryLinkingManager.BuildHoverSuffix(__instance.m_nview);
            }
        }

        [HarmonyPatch(typeof(Beehive), nameof(Beehive.GetHoverText))]
        private static class BeehiveHoverPatch
        {
            private static void Postfix(Beehive __instance, ref string __result)
            {
                if (__instance != null && !string.IsNullOrEmpty(__result))
                    __result += FactoryLinkingManager.BuildHoverSuffix(__instance.m_nview);
            }
        }

        [HarmonyPatch(typeof(SapCollector), nameof(SapCollector.GetHoverText))]
        private static class SapCollectorHoverPatch
        {
            private static void Postfix(SapCollector __instance, ref string __result)
            {
                if (__instance != null && !string.IsNullOrEmpty(__result))
                    __result += FactoryLinkingManager.BuildHoverSuffix(__instance.m_nview);
            }
        }

        [HarmonyPatch(typeof(WispSpawner), nameof(WispSpawner.GetHoverText))]
        private static class WispSpawnerHoverPatch
        {
            private static void Postfix(WispSpawner __instance, ref string __result)
            {
                if (__instance != null && !string.IsNullOrEmpty(__result))
                    __result += FactoryLinkingManager.BuildHoverSuffix(FactoryLinkingManager.GetWispSpawnerNView(__instance));
            }
        }

        [HarmonyPatch(typeof(Fireplace), nameof(Fireplace.GetHoverText))]
        private static class FireplaceHoverPatch
        {
            private static void Postfix(Fireplace __instance, ref string __result)
            {
                if (__instance != null && !string.IsNullOrEmpty(__result))
                {
                    ZNetView nview = Traverse.Create(__instance).Field("m_nview").GetValue<ZNetView>();
                    __result += FactoryLinkingManager.BuildHoverSuffix(nview);
                }
            }
        }

        [HarmonyPatch(typeof(Tameable), nameof(Tameable.Interact))]
        private static class TameableLinkInteractPatch
        {
            private static bool Prefix(Tameable __instance, Humanoid user, bool alt, ref bool __result)
            {
                if (alt || __instance == null)
                    return true;
                Character ch = __instance.GetComponent<Character>();
                if (FactoryLinkingManager.TryHandleAnimalInteractInLinkMode(ch, user))
                {
                    __result = true;
                    return false;
                }
                return true;
            }
        }

        [HarmonyPatch(typeof(Container), nameof(Container.GetHoverText))]
        private static class ContainerAnimalHoverPatch
        {
            private static void Postfix(Container __instance, ref string __result)
            {
                if (__instance == null)
                    return;

                var types = FactoryLinkingManager.GetLinkedAnimalTypes(__instance);
                int factoryCount = FactoryLinkingManager.CountFactoryLinksForChest(__instance);
                if (types.Count > 0)
                    __result += $"\n<color=#4CC9F0>Feed: {string.Join(", ", types)}</color>";
                if (factoryCount > 0 || types.Count > 0)
                {
                    string label = factoryCount > 0
                        ? $"Linked: {factoryCount} factor{(factoryCount == 1 ? "y" : "ies")}"
                        : "Linked";
                    __result += $"\n<color=#FFB703>{label}</color> <color=#CCCCCC>(re-link to unlink)</color>";
                }
            }
        }
    }
}
