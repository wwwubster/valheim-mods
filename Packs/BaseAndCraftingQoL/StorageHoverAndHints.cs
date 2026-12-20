using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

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
            var lines = new List<string>();
            for (int i = 0; i < take; i += 2)
            {
                string first = $"{sorted[i].Key.Replace(' ', '\u00A0')}\u00A0{sorted[i].Value}";
                if (i + 1 < take)
                {
                    string second = $"{sorted[i + 1].Key.Replace(' ', '\u00A0')}\u00A0{sorted[i + 1].Value}";
                    lines.Add($"{first} \u2022 {second}");
                }
                else
                {
                    lines.Add(first);
                }
            }

            string result = string.Join("\n", lines);
            int more = sorted.Count - take;
            if (more > 0)
                result += $" (+{more})";
            return result;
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
        private static LayoutElement _keyLayout;
        private static TextMeshProUGUI _keyText;
        private static TextMeshProUGUI _labelText;
        private static KeyHints _owner;
        private static readonly FieldInfo KeyHintsEnabledField = AccessTools.Field(typeof(KeyHints), "m_keyHintsEnabled");
        private static readonly MethodInfo DisableAllExceptMethod = AccessTools.Method(typeof(KeyHints), "DisableAllExcept", new[] { typeof(GameObject) });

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
            }
            if (_panel != null)
                return true;
            if (hints == null)
                return false;

            GameObject templateRow = null;
            string[] paths = new[] { "Keyboard/PrimaryAttack", "Keyboard/Block", "Keyboard/Place", "Keyboard/Remove" };
            foreach (var c in new[] { hints.m_combatHints, hints.m_buildHints })
            {
                if (c == null) continue;
                foreach (var p in paths)
                {
                    Transform t = c.transform.Find(p);
                    if (t != null && t.Find("key_bkg/Key") != null && t.Find("Text") != null)
                    {
                        templateRow = t.gameObject;
                        break;
                    }
                }
                if (templateRow != null) break;
            }
            GameObject nativeKb = hints.m_combatHints?.transform.Find("Keyboard")?.gameObject
                ?? hints.m_buildHints?.transform.Find("Keyboard")?.gameObject;
            if (templateRow == null || nativeKb == null)
                return false;

            _panel = new GameObject("BCQ_StorageHints", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
            _panel.transform.SetParent(hints.transform, false);

            // Hard-anchor bottom-right matching Valheim's native right-side KeyHints corner (never bottom-left over HP/food).
            var rt = _panel.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(-24f, 18f);

            var hlg = _panel.GetComponent<HorizontalLayoutGroup>();
            var nhlg = nativeKb.GetComponent<HorizontalLayoutGroup>();
            hlg.childAlignment = TextAnchor.MiddleRight;
            hlg.spacing = nhlg != null ? nhlg.spacing : 40f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var fitter = _panel.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            GameObject clone = UnityEngine.Object.Instantiate(templateRow, _panel.transform, false);
            clone.name = "BCQ_VanillaStorageRow";
            clone.SetActive(true);
            foreach (var loc in clone.GetComponentsInChildren<Localize>(true))
                UnityEngine.Object.Destroy(loc);

            _labelText = clone.transform.Find("Text")?.GetComponent<TextMeshProUGUI>();
            _keyText = clone.transform.Find("key_bkg/Key")?.GetComponent<TextMeshProUGUI>();
            if (_labelText != null)
            {
                _labelText.textWrappingMode = TextWrappingModes.NoWrap;
                _labelText.overflowMode = TextOverflowModes.Overflow;
            }
            if (_keyText != null)
            {
                _keyText.textWrappingMode = TextWrappingModes.NoWrap;
                _keyText.overflowMode = TextOverflowModes.Overflow;
                _keyLayout = _keyText.transform.parent?.GetComponent<LayoutElement>();
            }

            _panel.SetActive(false);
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
            _keyLayout = null;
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

            Transform ssfHints = __instance.transform.Find("SSF_FactoryHints");
            if (ssfHints != null && ssfHints.gameObject.activeSelf)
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
            string keyLabel = FormatKey(BaseAndCraftingQoLPlugin.ToggleStorageHoverKey.Value);
            if (_keyText != null)
                _keyText.text = keyLabel;
            if (_keyLayout != null)
            {
                float width = keyLabel.Length >= 3 ? 54f : (keyLabel.Length == 2 ? 40f : 30f);
                _keyLayout.minWidth = width;
                _keyLayout.preferredWidth = width;
                _keyLayout.minHeight = 28f;
                _keyLayout.preferredHeight = 28f;
            }
            if (_labelText != null)
                _labelText.text = on ? "Contents: ON" : "Contents: OFF";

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
