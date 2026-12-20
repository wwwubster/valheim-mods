using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SmartStorageAndFactories
{
    /// <summary>
    /// Displays bottom-right factory KeyHints using Valheim's exact default keycap sprite,
    /// colors, font, and material copied from KeyHints — inside a clean isolated root so
    /// native m_buildHints layout/gamepad icons never leak or collide.
    /// </summary>
    internal static class FactoryKeyHintsUI
    {
        private class HintRow
        {
            public GameObject Root;
            public LayoutElement KeyLayout;
            public TextMeshProUGUI KeyText;
            public TextMeshProUGUI LabelText;
        }

        private struct NativeKeyStyle
        {
            public Sprite KeySprite;
            public Image.Type KeyImageType;
            public float KeyPpu;
            public Color KeyBgColor;
            public Vector2 KeySize;
            public TMP_FontAsset KeyFont;
            public Material KeyMat;
            public float KeyFontSize;
            public Color KeyTextColor;
            public TMP_FontAsset LabelFont;
            public Material LabelMat;
            public float LabelFontSize;
            public Color LabelColor;
        }

        private static GameObject _panel;
        private static HintRow[] _rows;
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

        private static NativeKeyStyle CaptureNativeStyle(KeyHints hints)
        {
            var s = new NativeKeyStyle
            {
                KeyImageType = Image.Type.Sliced,
                KeyPpu = 1f,
                KeyBgColor = new Color(0.14f, 0.14f, 0.14f, 0.94f),
                KeySize = new Vector2(30f, 28f),
                KeyFontSize = 16f,
                KeyTextColor = new Color(0.98f, 0.98f, 0.98f, 1f),
                LabelFontSize = 18f,
                LabelColor = new Color(0.97f, 0.96f, 0.93f, 1f)
            };

            // Valheim's real compact keycap pills live inside m_combatHints / m_buildHints / m_dodgeKey.
            // Walk candidates and prefer an Image with a sprite and compact height (20-40 px).
            TextMeshProUGUI[] keyCandidates = new[]
            {
                hints.m_dodgeKey,
                hints.m_buildRotateKey,
                hints.m_buildMenuKey,
                hints.m_cycleSnapKey
            };

            TextMeshProUGUI bestKeyRef = null;
            Image bestKeyImg = null;
            foreach (var cand in keyCandidates)
            {
                if (cand == null) continue;
                if (bestKeyRef == null) bestKeyRef = cand;

                Transform p = cand.transform.parent;
                if (p != null)
                {
                    Image bg = p.GetComponent<Image>();
                    var rt = p.GetComponent<RectTransform>();
                    if (bg != null && bg.sprite != null && rt != null)
                    {
                        bestKeyRef = cand;
                        bestKeyImg = bg;
                        if (rt.rect.height >= 20f && rt.rect.height <= 40f)
                            break;
                    }
                }
            }

            if (bestKeyRef != null)
            {
                s.KeyFont = bestKeyRef.font;
                s.KeyMat = bestKeyRef.fontSharedMaterial;
                s.KeyFontSize = bestKeyRef.fontSize > 0f ? Mathf.Clamp(bestKeyRef.fontSize, 13f, 18f) : 16f;
                s.KeyTextColor = bestKeyRef.color;

                if (bestKeyImg != null)
                {
                    s.KeySprite = bestKeyImg.sprite;
                    s.KeyImageType = bestKeyImg.type;
                    s.KeyPpu = bestKeyImg.pixelsPerUnitMultiplier;
                    // Keep Valheim's dark charcoal keycap fill so solid white key text always pops sharply.
                    s.KeyBgColor = new Color(0.14f, 0.14f, 0.14f, 0.94f);
                }

                // Always keep keycaps compact horizontal pills matching Valheim's Mouse-1 / Esc / Space hints.
                s.KeySize = new Vector2(30f, 28f);

                // Grab sibling label TMP font/material/color from the same hint row.
                Transform rowRoot = bestKeyRef.transform.parent?.parent;
                if (rowRoot != null)
                {
                    foreach (var tmp in rowRoot.GetComponentsInChildren<TextMeshProUGUI>(true))
                    {
                        if (tmp != bestKeyRef && tmp.font != null)
                        {
                            s.LabelFont = tmp.font;
                            s.LabelMat = tmp.fontSharedMaterial;
                            s.LabelFontSize = tmp.fontSize > 0f ? Mathf.Clamp(tmp.fontSize, 15f, 20f) : 18f;
                            s.LabelColor = tmp.color;
                            break;
                        }
                    }
                }
            }

            if (s.LabelFont == null)
            {
                s.LabelFont = s.KeyFont;
                s.LabelMat = s.KeyMat;
            }
            return s;
        }

        private static HintRow CreateRow(Transform parent, NativeKeyStyle style, int index)
        {
            var rowGo = new GameObject($"SSF_HintRow_{index}", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
            rowGo.transform.SetParent(parent, false);

            var hlg = rowGo.GetComponent<HorizontalLayoutGroup>();
            hlg.childAlignment = TextAnchor.MiddleRight;
            hlg.spacing = 8f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var fitter = rowGo.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Label on left (matches Valheim's exact native TMP font/material/shadow)
            var labelGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            labelGo.transform.SetParent(rowGo.transform, false);
            var labelTmp = labelGo.GetComponent<TextMeshProUGUI>();
            if (style.LabelFont != null) labelTmp.font = style.LabelFont;
            if (style.LabelMat != null) labelTmp.fontSharedMaterial = style.LabelMat;
            labelTmp.fontSize = style.LabelFontSize;
            labelTmp.color = style.LabelColor;
            labelTmp.alignment = TextAlignmentOptions.MidlineRight;
            labelTmp.textWrappingMode = TextWrappingModes.NoWrap;
            labelTmp.overflowMode = TextOverflowModes.Overflow;
            labelTmp.richText = true;
            var labelLayout = labelGo.GetComponent<LayoutElement>();
            labelLayout.preferredHeight = style.KeySize.y;

            // Exact native Valheim keycap Image sprite on right
            var keyGo = new GameObject("KeyCap", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            keyGo.transform.SetParent(rowGo.transform, false);
            var keyImg = keyGo.GetComponent<Image>();
            if (style.KeySprite != null)
            {
                keyImg.sprite = style.KeySprite;
                keyImg.type = style.KeyImageType;
                keyImg.pixelsPerUnitMultiplier = style.KeyPpu;
            }
            keyImg.color = style.KeyBgColor;
            keyImg.raycastTarget = false;
            var keyRim = keyGo.AddComponent<Outline>();
            keyRim.effectColor = new Color(0.68f, 0.68f, 0.68f, 0.78f);
            keyRim.effectDistance = new Vector2(1f, -1f);

            var keyLayout = keyGo.GetComponent<LayoutElement>();
            keyLayout.minWidth = style.KeySize.x;
            keyLayout.preferredWidth = style.KeySize.x;
            keyLayout.minHeight = style.KeySize.y;
            keyLayout.preferredHeight = style.KeySize.y;

            var keyTextGo = new GameObject("KeyText", typeof(RectTransform), typeof(TextMeshProUGUI));
            keyTextGo.transform.SetParent(keyGo.transform, false);
            var krt = keyTextGo.GetComponent<RectTransform>();
            krt.anchorMin = Vector2.zero;
            krt.anchorMax = Vector2.one;
            krt.offsetMin = new Vector2(4f, 0f);
            krt.offsetMax = new Vector2(-4f, 0f);

            var keyTmp = keyTextGo.GetComponent<TextMeshProUGUI>();
            if (style.KeyFont != null) keyTmp.font = style.KeyFont;
            if (style.KeyMat != null) keyTmp.fontSharedMaterial = style.KeyMat;
            keyTmp.fontSize = style.KeyFontSize;
            keyTmp.color = style.KeyTextColor;
            keyTmp.alignment = TextAlignmentOptions.Center;
            keyTmp.textWrappingMode = TextWrappingModes.NoWrap;
            keyTmp.overflowMode = TextOverflowModes.Overflow;

            return new HintRow
            {
                Root = rowGo,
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

            NativeKeyStyle style = CaptureNativeStyle(hints);

            _panel = new GameObject("SSF_FactoryHints", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            _panel.transform.SetParent(hints.transform, false);

            var rt = _panel.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(-28f, 24f);

            var vlg = _panel.GetComponent<VerticalLayoutGroup>();
            vlg.childAlignment = TextAnchor.LowerRight;
            vlg.spacing = 6f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = false;
            vlg.childForceExpandHeight = false;

            var fitter = _panel.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _rows = new HintRow[3];
            for (int i = 0; i < 3; i++)
                _rows[i] = CreateRow(_panel.transform, style, i);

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
                float width = keyText.Length >= 3 ? 54f : (keyText.Length == 2 ? 40f : 30f);
                row.KeyLayout.minWidth = width;
                row.KeyLayout.preferredWidth = width;
                row.KeyLayout.minHeight = 28f;
                row.KeyLayout.preferredHeight = 28f;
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
                SetRow(0, true, "E", FactoryLinkingManager.GetLinkHintActionLabel());
                SetRow(1, true, "RMB", "Cancel");
                SetRow(2, false);
            }
            else
            {
                bool hasIn = FactoryLinkingManager.FactorySupportsInput(hoverFactory);
                bool hasOut = FactoryLinkingManager.FactorySupportsOutput(hoverFactory);
                int row = 0;
                if (hasIn)
                    SetRow(row++, true, FormatKey(SmartStoragePlugin.LinkInputKey.Value), "Link In");
                if (hasOut)
                {
                    bool autoOut = FactoryLinkingManager.IsAutoOutputEnabled(hoverFactory);
                    string autoTxt = autoOut ? "ON" : "OFF";
                    SetRow(row++, true, FormatKey(SmartStoragePlugin.LinkOutputKey.Value), "Link Out");
                    SetRow(row++, true, FormatKey(SmartStoragePlugin.ToggleAutoOutputKey.Value), $"Auto-Out: {autoTxt}");
                }
                for (; row < 3; row++)
                    SetRow(row, false);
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
