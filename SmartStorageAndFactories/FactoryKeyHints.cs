using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SmartStorageAndFactories
{
    /// <summary>
    /// Displays native Valheim bottom-right KeyHints (with the big key-cap icon)
    /// when hovering a factory or actively linking Input/Output chests.
    /// </summary>
    internal static class FactoryKeyHintsUI
    {
        private class HintRow
        {
            public GameObject Root;
            public TextMeshProUGUI KeyText;
            public TextMeshProUGUI LabelText;
        }

        private static GameObject _panel;
        private static HintRow[] _rows;
        private static bool _initFailed;
        private static KeyHints _owner;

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
                case KeyCode.Return: return "ENTER";
                default: return key.ToString().ToUpperInvariant();
            }
        }

        private static Transform FindDirectChildOf(Transform target, Transform parent)
        {
            Transform cur = target;
            while (cur != null && cur.parent != parent)
                cur = cur.parent;
            return cur;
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

            // Pick a known single-key row inside templateGroup so we get the authentic big key icon + label layout.
            Transform rowTemplate = null;
            TextMeshProUGUI keyRef = null;
            TextMeshProUGUI[] candidateKeys = new[]
            {
                hints.m_buildRotateKey,
                hints.m_buildMenuKey,
                hints.m_cycleSnapKey,
                hints.m_buildAlternativePlacingKey,
                hints.m_dodgeKey
            };

            for (int i = 0; i < candidateKeys.Length; i++)
            {
                if (candidateKeys[i] == null) continue;
                Transform candidate = FindDirectChildOf(candidateKeys[i].transform, templateGroup.transform);
                if (candidate != null)
                {
                    rowTemplate = candidate;
                    keyRef = candidateKeys[i];
                    break;
                }
            }

            // Fallback: find any child row with at least 2 TMP texts (one inside a key-cap Image, one label).
            if (rowTemplate == null)
            {
                for (int i = 0; i < templateGroup.transform.childCount; i++)
                {
                    Transform child = templateGroup.transform.GetChild(i);
                    var tmps = child.GetComponentsInChildren<TextMeshProUGUI>(true);
                    if (tmps.Length >= 2)
                    {
                        rowTemplate = child;
                        keyRef = tmps[0];
                        break;
                    }
                }
            }

            if (rowTemplate == null || keyRef == null)
            {
                Debug.LogWarning("[SmartStorageAndFactories] Could not find Valheim KeyHints row template.");
                _initFailed = true;
                return false;
            }

            // Clone the group container so anchor, pivot, padding, spacing, and bottom-right alignment match Valheim exactly.
            _panel = Object.Instantiate(templateGroup, hints.transform);
            _panel.name = "SSF_FactoryHints";
            _panel.SetActive(false);

            // Capture the cloned row matching rowTemplate before clearing other rows.
            int templateIndex = rowTemplate.GetSiblingIndex();
            Transform clonedRow = templateIndex < _panel.transform.childCount
                ? _panel.transform.GetChild(templateIndex)
                : _panel.transform.GetChild(0);

            string keyPath = GetRelativePath(rowTemplate, keyRef.transform);

            // Detach our row template temporarily, remove all other cloned rows, then create 3 clean rows.
            GameObject cleanRowPrefab = Object.Instantiate(clonedRow.gameObject);
            cleanRowPrefab.name = "SSF_HintRowPrefab";
            cleanRowPrefab.SetActive(false);

            for (int i = _panel.transform.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(_panel.transform.GetChild(i).gameObject);

            _rows = new HintRow[3];
            for (int i = 0; i < 3; i++)
            {
                GameObject rowGo = Object.Instantiate(cleanRowPrefab, _panel.transform);
                rowGo.name = $"SSF_HintRow_{i}";
                rowGo.SetActive(true);

                // Find the key TMP text by relative path (or fallback to first TMP inside a smaller/key box).
                Transform keyTf = !string.IsNullOrEmpty(keyPath) ? rowGo.transform.Find(keyPath) : null;
                TextMeshProUGUI keyTmp = keyTf != null ? keyTf.GetComponent<TextMeshProUGUI>() : null;
                TextMeshProUGUI labelTmp = null;

                var allTmps = rowGo.GetComponentsInChildren<TextMeshProUGUI>(true);
                for (int t = 0; t < allTmps.Length; t++)
                {
                    if (keyTmp == null)
                    {
                        keyTmp = allTmps[t];
                    }
                    else if (allTmps[t] != keyTmp && labelTmp == null)
                    {
                        labelTmp = allTmps[t];
                    }
                }

                // Clear any leftover Localize component so Valheim doesn't overwrite our text.
                foreach (var loc in rowGo.GetComponentsInChildren<Localize>(true))
                    Object.Destroy(loc);
                foreach (var loc in rowGo.GetComponentsInChildren<TextMeshProUGUI>(true))
                {
                    loc.richText = true;
                }

                // Ensure any button/gamepad-only icon siblings are hidden so only the keyboard key cap shows cleanly.
                var layout = rowGo.GetComponent<LayoutElement>();
                if (layout != null)
                    layout.ignoreLayout = false;

                _rows[i] = new HintRow
                {
                    Root = rowGo,
                    KeyText = keyTmp,
                    LabelText = labelTmp
                };
            }

            Object.DestroyImmediate(cleanRowPrefab);
            return true;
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

        private static void SetRow(int index, bool active, string keyText = "", string labelText = "", Color? keyColor = null)
        {
            if (_rows == null || index < 0 || index >= _rows.Length) return;
            HintRow row = _rows[index];
            if (row?.Root == null) return;
            row.Root.SetActive(active);
            if (!active) return;
            if (row.KeyText != null)
            {
                row.KeyText.text = keyText;
                if (keyColor.HasValue)
                    row.KeyText.color = keyColor.Value;
                else
                    row.KeyText.color = Color.white;
            }
            if (row.LabelText != null)
                row.LabelText.text = labelText;
        }

        public static void Hide()
        {
            if (_panel != null && _panel.activeSelf)
                _panel.SetActive(false);
        }

        public static void DestroyPanel()
        {
            if (_panel != null)
                Object.Destroy(_panel);
            _panel = null;
            _rows = null;
            _owner = null;
        }

        public static void Update(KeyHints hints)
        {
            if (hints == null || !hints.m_keyHintsEnabled)
            {
                Hide();
                return;
            }

            Player player = Player.m_localPlayer;
            if (player == null ||
                InventoryGui.IsVisible() ||
                Minimap.IsOpen() ||
                Menu.IsVisible() ||
                TextInput.IsVisible() ||
                StoreGui.IsVisible() ||
                Chat.instance != null && Chat.instance.HasFocus())
            {
                Hide();
                return;
            }

            bool linking = FactoryLinkingManager.IsLinking;
            ZNetView hoverFactory = (!linking && !player.InPlaceMode())
                ? FactoryLinkingManager.GetFactoryNView(player.GetHoverObject())
                : null;

            if (!linking && hoverFactory == null)
            {
                Hide();
                return;
            }

            if (!EnsurePanel(hints))
                return;

            if (linking)
            {
                SetRow(0, true, "E", FactoryLinkingManager.GetLinkHintActionLabel(), new Color(0.95f, 0.85f, 0.55f));
                SetRow(1, true, "ESC", "Done", Color.white);
                SetRow(2, false);
            }
            else
            {
                bool autoOut = FactoryLinkingManager.IsAutoOutputEnabled(hoverFactory);
                string autoTxt = autoOut ? "<color=#90EE90>ON</color>" : "<color=#FF6B6B>OFF</color>";
                SetRow(0, true, FormatKey(SmartStoragePlugin.LinkInputKey.Value), "Link In", new Color(0.30f, 0.79f, 0.94f));
                SetRow(1, true, FormatKey(SmartStoragePlugin.LinkOutputKey.Value), "Link Out", new Color(1.00f, 0.72f, 0.01f));
                SetRow(2, true, FormatKey(SmartStoragePlugin.ToggleAutoOutputKey.Value), $"Auto-Out: {autoTxt}", new Color(0.56f, 0.93f, 0.56f));
            }

            hints.DisableAllExcept(_panel);
            if (!_panel.activeSelf)
                _panel.SetActive(true);
        }
    }

    [HarmonyPatch(typeof(KeyHints), nameof(KeyHints.UpdateHints))]
    internal static class KeyHints_UpdateHints_Patch
    {
        private static void Postfix(KeyHints __instance)
        {
            FactoryKeyHintsUI.Update(__instance);
        }
    }

    [HarmonyPatch(typeof(KeyHints), nameof(KeyHints.DisableAll))]
    internal static class KeyHints_DisableAll_Patch
    {
        private static void Postfix()
        {
            FactoryKeyHintsUI.Hide();
        }
    }

    [HarmonyPatch(typeof(KeyHints), nameof(KeyHints.OnDestroy))]
    internal static class KeyHints_OnDestroy_Patch
    {
        private static void Postfix()
        {
            FactoryKeyHintsUI.DestroyPanel();
        }
    }
}
