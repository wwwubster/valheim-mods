using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SmartStorageAndFactories
{
    /// <summary>
    /// Displays bottom-right factory KeyHints by cloning Valheim's actual built-in KeyHints
    /// keyboard row GameObject (exact native keycap sprite, bevel, font, material, shadow, and layout).
    /// </summary>
    internal static class FactoryKeyHintsUI
    {
        private class HintRow
        {
            public GameObject Root;
            public TextMeshProUGUI KeyText;
            public TextMeshProUGUI LabelText;
            public LayoutElement KeyLayout;
        }

        private static GameObject _panel;
        private static HintRow[] _rows;
        private static KeyHints _owner;
        private const int MaxRows = 4;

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

        /// <summary>
        /// Finds a genuine vanilla keyboard KeyHints row GameObject (containing a keycap TMP inside an Image
        /// plus a sibling label TMP) so we clone Valheim's exact visual interface.
        /// </summary>
        private static bool FindVanillaRowTemplate(KeyHints hints, out GameObject rowTemplate, out TextMeshProUGUI keyRefInTemplate, out TextMeshProUGUI labelRefInTemplate)
        {
            rowTemplate = null;
            keyRefInTemplate = null;
            labelRefInTemplate = null;

            TextMeshProUGUI[] candidates = new[]
            {
                hints.m_buildRotateKey,
                hints.m_buildMenuKey,
                hints.m_cycleSnapKey,
                hints.m_dodgeKey
            };

            foreach (var keyTmp in candidates)
            {
                if (keyTmp == null) continue;
                Transform keyCap = keyTmp.transform.parent;
                if (keyCap == null) continue;
                Transform row = keyCap.parent;
                if (row == null || row == hints.transform) continue;
                if (keyCap.GetComponent<Image>() == null) continue;

                // Confirm row has a distinct sibling label TMP
                TextMeshProUGUI labelTmp = null;
                foreach (var t in row.GetComponentsInChildren<TextMeshProUGUI>(true))
                {
                    if (t != keyTmp)
                    {
                        labelTmp = t;
                        break;
                    }
                }
                if (labelTmp == null) continue;

                rowTemplate = row.gameObject;
                keyRefInTemplate = keyTmp;
                labelRefInTemplate = labelTmp;
                return true;
            }
            return false;
        }

        private static HintRow CloneVanillaRow(Transform parent, GameObject rowTemplate, TextMeshProUGUI keyRef, TextMeshProUGUI labelRef, int index)
        {
            GameObject clone = Object.Instantiate(rowTemplate, parent, false);
            clone.name = $"SSF_VanillaHintRow_{index}";
            clone.SetActive(true);

            // Destroy Localize components so Valheim never overwrites our text.
            foreach (var loc in clone.GetComponentsInChildren<Localize>(true))
                Object.Destroy(loc);

            // Match key & label TMP components inside the clone using relative names/hierarchy path.
            TextMeshProUGUI keyTmp = null;
            TextMeshProUGUI labelTmp = null;
            var allTmps = clone.GetComponentsInChildren<TextMeshProUGUI>(true);
            foreach (var t in allTmps)
            {
                if (t == null) continue;
                if (keyRef != null && t.gameObject.name == keyRef.gameObject.name && t.transform.parent?.name == keyRef.transform.parent?.name)
                    keyTmp = t;
                else if (labelRef != null && t.gameObject.name == labelRef.gameObject.name)
                    labelTmp = t;
            }
            if (keyTmp == null && allTmps.Length > 0) keyTmp = allTmps[0];
            if (labelTmp == null && allTmps.Length > 1) labelTmp = allTmps[1] != keyTmp ? allTmps[1] : allTmps[0];

            // Ensure the keyboard branch is visible and hide any gamepad-only child icons.
            if (keyTmp != null)
            {
                keyTmp.gameObject.SetActive(true);
                keyTmp.transform.parent?.gameObject.SetActive(true);
                keyTmp.textWrappingMode = TextWrappingModes.NoWrap;
                keyTmp.overflowMode = TextOverflowModes.Overflow;
            }
            if (labelTmp != null)
            {
                labelTmp.gameObject.SetActive(true);
                labelTmp.textWrappingMode = TextWrappingModes.NoWrap;
                labelTmp.overflowMode = TextOverflowModes.Overflow;
            }

            LayoutElement keyLayout = null;
            if (keyTmp?.transform.parent != null)
            {
                keyLayout = keyTmp.transform.parent.GetComponent<LayoutElement>();
                if (keyLayout == null)
                    keyLayout = keyTmp.transform.parent.gameObject.AddComponent<LayoutElement>();
            }

            // Keep native LayoutGroup clean and predictable for variable row widths.
            var hlg = clone.GetComponent<HorizontalLayoutGroup>();
            if (hlg != null)
            {
                hlg.childAlignment = TextAnchor.MiddleRight;
                hlg.childForceExpandWidth = false;
                hlg.childForceExpandHeight = false;
            }

            return new HintRow
            {
                Root = clone,
                KeyText = keyTmp,
                LabelText = labelTmp,
                KeyLayout = keyLayout
            };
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

            if (!FindVanillaRowTemplate(hints, out GameObject rowTemplate, out TextMeshProUGUI keyRef, out TextMeshProUGUI labelRef))
                return false;

            // Mirror the exact anchor/pivot/position of Valheim's built-in m_buildHints / m_combatHints container.
            GameObject nativeContainer = hints.m_buildHints ?? hints.m_combatHints;
            _panel = new GameObject("SSF_FactoryHints", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            _panel.transform.SetParent(hints.transform, false);

            var rt = _panel.GetComponent<RectTransform>();
            if (nativeContainer != null && nativeContainer.GetComponent<RectTransform>() is RectTransform nrt)
            {
                rt.anchorMin = nrt.anchorMin;
                rt.anchorMax = nrt.anchorMax;
                rt.pivot = nrt.pivot;
                rt.anchoredPosition = nrt.anchoredPosition;
            }
            else
            {
                rt.anchorMin = new Vector2(1f, 0f);
                rt.anchorMax = new Vector2(1f, 0f);
                rt.pivot = new Vector2(1f, 0f);
                rt.anchoredPosition = new Vector2(-28f, 24f);
            }

            var vlg = _panel.GetComponent<VerticalLayoutGroup>();
            var nativeVlg = nativeContainer != null ? nativeContainer.GetComponent<VerticalLayoutGroup>() : null;
            vlg.childAlignment = TextAnchor.LowerRight;
            vlg.spacing = nativeVlg != null ? nativeVlg.spacing : 6f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = false;
            vlg.childForceExpandHeight = false;

            var fitter = _panel.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _rows = new HintRow[MaxRows];
            for (int i = 0; i < MaxRows; i++)
                _rows[i] = CloneVanillaRow(_panel.transform, rowTemplate, keyRef, labelRef, i);

            _panel.SetActive(false);
            return true;
        }

        private static void SetRow(int index, bool active, string keyText = "", string labelText = "")
        {
            if (_rows == null || index < 0 || index >= _rows.Length) return;
            HintRow row = _rows[index];
            if (row?.Root == null) return;
            row.Root.SetActive(active);
            if (!active) return;

            if (row.KeyText != null)
                row.KeyText.text = keyText;
            if (row.KeyLayout != null)
            {
                float width = keyText.Length >= 3 ? 56f : (keyText.Length == 2 ? 42f : 32f);
                row.KeyLayout.minWidth = width;
                row.KeyLayout.preferredWidth = width;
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
                (Chat.instance != null && Chat.instance.HasFocus()))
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

            int row = 0;
            if (linking)
            {
                SetRow(row++, true, "E", FactoryLinkingManager.GetLinkHintActionLabel());
                SetRow(row++, true, "RMB", "Cancel");
            }
            else
            {
                bool hasIn = FactoryLinkingManager.FactorySupportsInput(hoverFactory);
                bool hasOut = FactoryLinkingManager.FactorySupportsOutput(hoverFactory);
                if (hasIn)
                    SetRow(row++, true, FormatKey(SmartStoragePlugin.LinkInputKey.Value), "Link In");
                if (hasOut)
                {
                    bool autoOut = FactoryLinkingManager.IsAutoOutputEnabled(hoverFactory);
                    SetRow(row++, true, FormatKey(SmartStoragePlugin.LinkOutputKey.Value), "Link Out");
                    SetRow(row++, true, FormatKey(SmartStoragePlugin.ToggleAutoOutputKey.Value), $"Auto-Out: {(autoOut ? "ON" : "OFF")}");
                }
                SetRow(row++, true, FormatKey(SmartStoragePlugin.UnlinkKey.Value), "Unlink");
            }

            for (; row < MaxRows; row++)
                SetRow(row, false);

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
