using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace BaseAndCraftingQoL
{
    #region 14. Storage Hover Contents + Toggleable KeyHints
    internal static class StorageHoverPatches
    {
        private const string SummaryZdoKey = "BCQ_Summary";
        private static readonly FieldInfo NViewField = AccessTools.Field(typeof(Container), "m_nview");
        private static readonly MethodInfo TakeInputMethod = AccessTools.Method(typeof(Player), "TakeInput");

        private static ZNetView GetNView(Container c)
        {
            if (c == null) return null;
            return NViewField != null ? NViewField.GetValue(c) as ZNetView : c.GetComponent<ZNetView>();
        }

        private static bool PlayerCanTakeInput(Player p)
        {
            return p != null && TakeInputMethod != null && (bool)TakeInputMethod.Invoke(p, null);
        }

        public static Container GetHoveredContainer(Player player)
        {
            if (player == null) return null;
            GameObject hover = player.GetHoverObject();
            if (hover == null) return null;
            Container c = hover.GetComponentInParent<Container>();
            if (c == null)
            {
                Vagon vagon = hover.GetComponentInParent<Vagon>();
                if (vagon != null)
                    c = vagon.m_container;
            }
            return c;
        }

        public static void UpdateToggleHotkey()
        {
            if (!BaseAndCraftingQoLPlugin.ShowStorageHoverKeyHint.Value)
                return;

            Player player = Player.m_localPlayer;
            if (player == null || !PlayerCanTakeInput(player))
                return;

            if (!Input.GetKeyDown(BaseAndCraftingQoLPlugin.ToggleStorageHoverKey.Value))
                return;

            if (GetHoveredContainer(player) == null)
                return;

            bool next = !BaseAndCraftingQoLPlugin.ShowContainerHoverContents.Value;
            BaseAndCraftingQoLPlugin.ShowContainerHoverContents.Value = next;
            player.Message(MessageHud.MessageType.TopLeft,
                next ? "Storage hover preview: ON" : "Storage hover preview: OFF");
        }

        private static string BuildInventorySummary(Inventory inv)
        {
            if (inv == null)
                return string.Empty;
            var items = inv.GetAllItems();
            if (items == null || items.Count == 0)
                return string.Empty;

            var totals = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < items.Count; i++)
            {
                ItemDrop.ItemData item = items[i];
                if (item == null || item.m_shared == null || item.m_stack <= 0)
                    continue;
                string rawName = item.m_shared.m_name;
                string display = Localization.instance != null ? Localization.instance.Localize(rawName) : rawName;
                if (totals.TryGetValue(display, out int prev))
                    totals[display] = prev + item.m_stack;
                else
                    totals[display] = item.m_stack;
            }

            if (totals.Count == 0)
                return string.Empty;

            var sorted = new List<KeyValuePair<string, int>>(totals);
            sorted.Sort((a, b) =>
            {
                int cmp = b.Value.CompareTo(a.Value);
                return cmp != 0 ? cmp : string.Compare(a.Key, b.Key, StringComparison.OrdinalIgnoreCase);
            });

            int maxItems = Mathf.Clamp(BaseAndCraftingQoLPlugin.MaxContainerHoverItems.Value, 1, 10);
            int take = Math.Min(maxItems, sorted.Count);
            var parts = new List<string>(take);
            for (int i = 0; i < take; i++)
                parts.Add($"{sorted[i].Key} {sorted[i].Value}");

            string line = string.Join(" \u2022 ", parts);
            int more = sorted.Count - take;
            if (more > 0)
                line += $" (+{more})";
            return line;
        }

        [HarmonyPatch(typeof(Container), "Save")]
        [HarmonyPostfix]
        private static void SavePostfix(Container __instance)
        {
            ZNetView nview = GetNView(__instance);
            if (nview == null || !nview.IsValid() || !nview.IsOwner())
                return;
            string summary = BuildInventorySummary(__instance.GetInventory());
            nview.GetZDO().Set(SummaryZdoKey, summary);
        }

        [HarmonyPatch(typeof(Container), nameof(Container.GetHoverText))]
        [HarmonyPostfix]
        private static void GetHoverTextPostfix(Container __instance, ref string __result)
        {
            if (__instance == null || !BaseAndCraftingQoLPlugin.ShowContainerHoverContents.Value)
                return;

            string summary = BuildInventorySummary(__instance.GetInventory());
            if (string.IsNullOrEmpty(summary))
            {
                ZNetView nview = GetNView(__instance);
                if (nview != null && nview.IsValid())
                    summary = nview.GetZDO().GetString(SummaryZdoKey, string.Empty);
            }

            if (!string.IsNullOrEmpty(summary))
                __result += $"\n<color=#E0E0E0>{summary}</color>";
        }
    }

    internal static class StorageKeyHintsPatches
    {
        private static GameObject _panel;
        private static TextMeshProUGUI _keyText;
        private static TextMeshProUGUI _labelText;
        private static KeyHints _owner;
        private static bool _initFailed;
        private static readonly FieldInfo KeyHintsEnabledField = AccessTools.Field(typeof(KeyHints), "m_keyHintsEnabled");
        private static readonly MethodInfo DisableAllExceptMethod = AccessTools.Method(typeof(KeyHints), "DisableAllExcept", new[] { typeof(GameObject) });

        private static Transform FindDirectChildOf(Transform target, Transform parent)
        {
            Transform cur = target;
            while (cur != null && cur.parent != parent)
                cur = cur.parent;
            return cur;
        }

        private static string GetRelativePath(Transform root, Transform target)
        {
            if (root == null || target == null || root == target)
                return string.Empty;
            string path = target.name;
            Transform cur = target.parent;
            while (cur != null && cur != root)
            {
                path = cur.name + "/" + path;
                cur = cur.parent;
            }
            return cur == root ? path : string.Empty;
        }

        private static string FormatKey(KeyCode key)
        {
            switch (key)
            {
                case KeyCode.Escape: return "ESC";
                case KeyCode.LeftControl:
                case KeyCode.RightControl: return "CTRL";
                case KeyCode.LeftShift:
                case KeyCode.RightShift: return "SHIFT";
                case KeyCode.LeftAlt:
                case KeyCode.RightAlt: return "ALT";
                default: return key.ToString().ToUpperInvariant();
            }
        }

        private static bool EnsurePanel(KeyHints hints)
        {
            if (_owner != hints)
            {
                DestroyPanel();
                _owner = hints;
                _initFailed = false;
            }
            if (_panel != null)
                return true;
            if (_initFailed || hints == null)
                return false;

            GameObject templateGroup = hints.m_buildHints != null ? hints.m_buildHints : hints.m_combatHints;
            if (templateGroup == null)
            {
                _initFailed = true;
                return false;
            }

            Transform rowTemplate = null;
            TextMeshProUGUI keyRef = null;
            TextMeshProUGUI[] candidates = { hints.m_buildRotateKey, hints.m_buildMenuKey, hints.m_cycleSnapKey, hints.m_dodgeKey };
            for (int i = 0; i < candidates.Length; i++)
            {
                if (candidates[i] == null) continue;
                Transform c = FindDirectChildOf(candidates[i].transform, templateGroup.transform);
                if (c != null)
                {
                    rowTemplate = c;
                    keyRef = candidates[i];
                    break;
                }
            }

            if (rowTemplate == null || keyRef == null)
            {
                _initFailed = true;
                return false;
            }

            _panel = UnityEngine.Object.Instantiate(templateGroup, hints.transform);
            _panel.name = "BCQ_StorageHints";
            _panel.SetActive(false);

            int idx = rowTemplate.GetSiblingIndex();
            Transform clonedRow = idx < _panel.transform.childCount ? _panel.transform.GetChild(idx) : _panel.transform.GetChild(0);
            string keyPath = GetRelativePath(rowTemplate, keyRef.transform);

            GameObject cleanRow = UnityEngine.Object.Instantiate(clonedRow.gameObject);
            cleanRow.SetActive(false);
            for (int i = _panel.transform.childCount - 1; i >= 0; i--)
                UnityEngine.Object.DestroyImmediate(_panel.transform.GetChild(i).gameObject);

            GameObject rowGo = UnityEngine.Object.Instantiate(cleanRow, _panel.transform);
            rowGo.name = "BCQ_StorageHintRow";
            rowGo.SetActive(true);
            UnityEngine.Object.DestroyImmediate(cleanRow);

            Transform keyTf = !string.IsNullOrEmpty(keyPath) ? rowGo.transform.Find(keyPath) : null;
            _keyText = keyTf != null ? keyTf.GetComponent<TextMeshProUGUI>() : null;
            _labelText = null;
            var allTmps = rowGo.GetComponentsInChildren<TextMeshProUGUI>(true);
            for (int i = 0; i < allTmps.Length; i++)
            {
                allTmps[i].richText = true;
                if (_keyText == null) _keyText = allTmps[i];
                else if (allTmps[i] != _keyText && _labelText == null) _labelText = allTmps[i];
            }

            foreach (var loc in rowGo.GetComponentsInChildren<Localize>(true))
                UnityEngine.Object.Destroy(loc);

            return true;
        }

        private static void Hide()
        {
            if (_panel != null && _panel.activeSelf)
                _panel.SetActive(false);
        }

        private static void DestroyPanel()
        {
            if (_panel != null)
                UnityEngine.Object.Destroy(_panel);
            _panel = null;
            _keyText = null;
            _labelText = null;
            _owner = null;
        }

        [HarmonyPatch(typeof(KeyHints), "UpdateHints")]
        [HarmonyPostfix]
        private static void UpdateHintsPostfix(KeyHints __instance)
        {
            bool enabled = KeyHintsEnabledField == null || (bool)KeyHintsEnabledField.GetValue(__instance);
            if (!BaseAndCraftingQoLPlugin.ShowStorageHoverKeyHint.Value ||
                __instance == null ||
                !enabled)
            {
                Hide();
                return;
            }

            Player player = Player.m_localPlayer;
            if (player == null ||
                player.InPlaceMode() ||
                InventoryGui.IsVisible() ||
                Minimap.IsOpen() ||
                Menu.IsVisible() ||
                TextInput.IsVisible() ||
                StoreGui.IsVisible() ||
                (Chat.instance != null && Chat.instance.HasFocus()))
            {
                Hide();
                return;
            }

            if (StorageHoverPatches.GetHoveredContainer(player) == null)
            {
                Hide();
                return;
            }

            if (!EnsurePanel(__instance))
                return;

            bool on = BaseAndCraftingQoLPlugin.ShowContainerHoverContents.Value;
            if (_keyText != null)
            {
                _keyText.text = FormatKey(BaseAndCraftingQoLPlugin.ToggleStorageHoverKey.Value);
                _keyText.color = new Color(0.95f, 0.85f, 0.55f);
            }
            if (_labelText != null)
            {
                string state = on ? "<color=#90EE90>ON</color>" : "<color=#FF6B6B>OFF</color>";
                _labelText.text = $"Contents: {state}";
            }

            DisableAllExceptMethod?.Invoke(__instance, new object[] { _panel });
            if (!_panel.activeSelf)
                _panel.SetActive(true);
        }

        [HarmonyPatch(typeof(KeyHints), "DisableAll")]
        [HarmonyPostfix]
        private static void DisableAllPostfix()
        {
            Hide();
        }

        [HarmonyPatch(typeof(KeyHints), "OnDestroy")]
        [HarmonyPostfix]
        private static void OnDestroyPostfix()
        {
            DestroyPanel();
        }
    }
    #endregion
}
