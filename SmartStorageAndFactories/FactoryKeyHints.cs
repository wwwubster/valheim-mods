using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SmartStorageAndFactories
{
    /// <summary>
    /// Displays a clean, standalone, native-styled Valheim bottom-right KeyHints stack
    /// (with big bordered key-cap icons) when hovering a factory or actively linking chests.
    /// Does NOT clone or mutate Valheim's m_buildHints bar.
    /// </summary>
    internal static class FactoryKeyHintsUI
    {
        private class HintRow
        {
            public GameObject Root;
            public RectTransform KeyRect;
            public LayoutElement KeyLayout;
            public TextMeshProUGUI KeyText;
            public TextMeshProUGUI LabelText;
        }

        private static GameObject _panel;
        private static HintRow[] _rows;
        private static KeyHints _owner;
        private static TMP_FontAsset _cachedFont;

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

        private static TMP_FontAsset ResolveFont(KeyHints hints)
        {
            if (_cachedFont != null) return _cachedFont;
            if (hints != null)
            {
                var allFonts = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
                TMP_FontAsset fallbackAveria = null;
                for (int i = 0; i < allFonts.Length; i++)
                {
                    if (allFonts[i] == null) continue;
                    string n = allFonts[i].name;
                    if (n.IndexOf("AveriaSerifLibre-Bold", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        _cachedFont = allFonts[i];
                        return _cachedFont;
                    }
                    if (fallbackAveria == null && n.IndexOf("AveriaSerifLibre", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        fallbackAveria = allFonts[i];
                }
                if (fallbackAveria != null)
                {
                    _cachedFont = fallbackAveria;
                    return _cachedFont;
                }
                TextMeshProUGUI[] candidates =
                {
                    hints.m_dodgeKey,
                    hints.m_buildRotateKey,
                    hints.m_buildMenuKey,
                    hints.m_cycleSnapKey
                };
                for (int i = 0; i < candidates.Length; i++)
                {
                    if (candidates[i] != null && candidates[i].font != null)
                    {
                        _cachedFont = candidates[i].font;
                        return _cachedFont;
                    }
                }
                var any = hints.GetComponentInChildren<TextMeshProUGUI>(true);
                if (any != null && any.font != null)
                {
                    _cachedFont = any.font;
                    return _cachedFont;
                }
            }
            return TMP_Settings.defaultFontAsset;
        }

        private static HintRow CreateRow(Transform parent, TMP_FontAsset font, int index)
        {
            var rowGo = new GameObject($"SSF_HintRow_{index}", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
            rowGo.transform.SetParent(parent, false);

            var scrim = rowGo.GetComponent<Image>();
            scrim.color = new Color(0.04f, 0.04f, 0.05f, 0.82f);
            scrim.raycastTarget = false;

            var hlg = rowGo.GetComponent<HorizontalLayoutGroup>();
            hlg.childAlignment = TextAnchor.MiddleRight;
            hlg.spacing = 10f;
            hlg.padding = new RectOffset(12, 2, 2, 2);
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var fitter = rowGo.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Label on left (right-aligned against the key cap)
            var labelGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            labelGo.transform.SetParent(rowGo.transform, false);
            var labelTmp = labelGo.GetComponent<TextMeshProUGUI>();
            if (font != null) labelTmp.font = font;
            labelTmp.fontSize = 18f;
            labelTmp.fontStyle = FontStyles.Bold;
            labelTmp.color = new Color(0.96f, 0.94f, 0.89f, 1f);
            labelTmp.alignment = TextAlignmentOptions.MidlineRight;
            labelTmp.textWrappingMode = TextWrappingModes.NoWrap;
            labelTmp.overflowMode = TextOverflowModes.Overflow;
            labelTmp.richText = true;
            labelTmp.outlineWidth = 0.24f;
            labelTmp.outlineColor = new Color32(0, 0, 0, 255);

            var labelLayout = labelGo.GetComponent<LayoutElement>();
            labelLayout.preferredHeight = 34f;

            // Symmetrical 2px gold-bordered key-cap box (outer gold fill + inset dark fill)
            var keyGo = new GameObject("KeyCap", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            keyGo.transform.SetParent(rowGo.transform, false);
            var keyRect = keyGo.GetComponent<RectTransform>();
            var keyBorder = keyGo.GetComponent<Image>();
            keyBorder.color = new Color(0.84f, 0.70f, 0.42f, 0.98f);
            keyBorder.raycastTarget = false;

            var keyLayout = keyGo.GetComponent<LayoutElement>();
            keyLayout.minWidth = 36f;
            keyLayout.preferredWidth = 36f;
            keyLayout.minHeight = 34f;
            keyLayout.preferredHeight = 34f;

            var innerGo = new GameObject("Inner", typeof(RectTransform), typeof(Image));
            innerGo.transform.SetParent(keyGo.transform, false);
            var innerRect = innerGo.GetComponent<RectTransform>();
            innerRect.anchorMin = Vector2.zero;
            innerRect.anchorMax = Vector2.one;
            innerRect.offsetMin = new Vector2(2f, 2f);
            innerRect.offsetMax = new Vector2(-2f, -2f);
            var innerBg = innerGo.GetComponent<Image>();
            innerBg.color = new Color(0.08f, 0.08f, 0.09f, 0.94f);
            innerBg.raycastTarget = false;

            var keyTextGo = new GameObject("KeyText", typeof(RectTransform), typeof(TextMeshProUGUI));
            keyTextGo.transform.SetParent(innerGo.transform, false);
            var keyTextRect = keyTextGo.GetComponent<RectTransform>();
            keyTextRect.anchorMin = Vector2.zero;
            keyTextRect.anchorMax = Vector2.one;
            keyTextRect.offsetMin = new Vector2(2f, 0f);
            keyTextRect.offsetMax = new Vector2(-2f, 0f);

            var keyTmp = keyTextGo.GetComponent<TextMeshProUGUI>();
            if (font != null) keyTmp.font = font;
            keyTmp.fontSize = 18f;
            keyTmp.fontStyle = FontStyles.Bold;
            keyTmp.color = Color.white;
            keyTmp.alignment = TextAlignmentOptions.Center;
            keyTmp.textWrappingMode = TextWrappingModes.NoWrap;
            keyTmp.overflowMode = TextOverflowModes.Overflow;
            keyTmp.outlineWidth = 0.2f;
            keyTmp.outlineColor = new Color32(0, 0, 0, 245);

            return new HintRow
            {
                Root = rowGo,
                KeyRect = keyRect,
                KeyLayout = keyLayout,
                KeyText = keyTmp,
                LabelText = labelTmp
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

            TMP_FontAsset font = ResolveFont(hints);

            _panel = new GameObject("SSF_FactoryHints", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            _panel.transform.SetParent(hints.transform, false);

            var rt = _panel.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(-28f, 24f);

            var vlg = _panel.GetComponent<VerticalLayoutGroup>();
            vlg.childAlignment = TextAnchor.LowerRight;
            vlg.spacing = 8f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = false;
            vlg.childForceExpandHeight = false;

            var fitter = _panel.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _rows = new HintRow[3];
            for (int i = 0; i < 3; i++)
                _rows[i] = CreateRow(_panel.transform, font, i);

            _panel.SetActive(false);
            return true;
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
                row.KeyText.color = keyColor ?? Color.white;
            }
            if (row.KeyLayout != null)
            {
                float width = keyText.Length >= 3 ? 58f : (keyText.Length == 2 ? 44f : 34f);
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

            if (linking)
            {
                SetRow(0, true, "E", FactoryLinkingManager.GetLinkHintActionLabel(), new Color(0.95f, 0.85f, 0.55f));
                SetRow(1, true, "ESC", "Done", Color.white);
                SetRow(2, false);
            }
            else
            {
                bool autoOut = FactoryLinkingManager.IsAutoOutputEnabled(hoverFactory);
                string autoTxt = autoOut ? "<color=#FFE066>ON</color>" : "<color=#FF7B7B>OFF</color>";
                SetRow(0, true, FormatKey(SmartStoragePlugin.LinkInputKey.Value), "Link In", new Color(0.42f, 0.82f, 0.95f));
                SetRow(1, true, FormatKey(SmartStoragePlugin.LinkOutputKey.Value), "Link Out", new Color(1.00f, 0.80f, 0.25f));
                SetRow(2, true, FormatKey(SmartStoragePlugin.ToggleAutoOutputKey.Value), $"Auto-Out: {autoTxt}", new Color(0.68f, 0.95f, 0.68f));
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
