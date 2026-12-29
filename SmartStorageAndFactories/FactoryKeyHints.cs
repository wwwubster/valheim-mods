using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SmartStorageAndFactories
{
    /// <summary>
    /// Displays factory hotkeys using Valheim's exact built-in CombatHints/Keyboard/PrimaryAttack
    /// row prefab (literal key_base 9-slice sprite, font, material, padding, shadow, and horizontal bar layout).
    /// </summary>
    internal static class FactoryKeyHintsUI
    {
        private class HintRow
        {
            public GameObject Root;
            public TMP_Text KeyText;
            public TMP_Text LabelText;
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

        private static GameObject FindVanillaKeyboardRow(KeyHints hints)
        {
            if (hints == null) return null;
            string[] paths = new[]
            {
                "Keyboard/PrimaryAttack",
                "Keyboard/Block",
                "Keyboard/Place",
                "Keyboard/Remove"
            };
            GameObject[] containers = new[] { hints.m_combatHints, hints.m_buildHints };
            foreach (var c in containers)
            {
                if (c == null) continue;
                foreach (var p in paths)
                {
                    Transform t = c.transform.Find(p);
                    if (t != null && t.Find("key_bkg/Key") != null && t.Find("Text") != null)
                        return t.gameObject;
                }
            }
            return null;
        }

        private static HintRow CloneVanillaRow(Transform parent, GameObject templateRow, int index)
        {
            GameObject clone = Object.Instantiate(templateRow, parent, false);
            clone.name = $"SSF_VanillaHintRow_{index}";
            clone.SetActive(true);

            foreach (var loc in clone.GetComponentsInChildren<Localize>(true))
                Object.Destroy(loc);

            TMP_Text labelTmp = clone.transform.Find("Text")?.GetComponent<TMP_Text>();
            TMP_Text keyTmp = clone.transform.Find("key_bkg/Key")?.GetComponent<TMP_Text>();
            if (labelTmp != null)
            {
                labelTmp.textWrappingMode = TextWrappingModes.NoWrap;
                labelTmp.overflowMode = TextOverflowModes.Overflow;
            }
            if (keyTmp != null)
            {
                keyTmp.textWrappingMode = TextWrappingModes.NoWrap;
                keyTmp.overflowMode = TextOverflowModes.Overflow;
            }

            return new HintRow
            {
                Root = clone,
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

            GameObject templateRow = FindVanillaKeyboardRow(hints);
            GameObject nativeKb = hints?.m_combatHints?.transform.Find("Keyboard")?.gameObject
                ?? hints?.m_buildHints?.transform.Find("Keyboard")?.gameObject;
            if (templateRow == null || nativeKb == null)
                return false;

            // Match Valheim's exact bottom-right horizontal Keyboard hint bar layout.
            _panel = new GameObject("SSF_FactoryHints", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
            _panel.layer = hints.gameObject.layer;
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

            _rows = new HintRow[MaxRows];
            for (int i = 0; i < MaxRows; i++)
                _rows[i] = CloneVanillaRow(_panel.transform, templateRow, i);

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
