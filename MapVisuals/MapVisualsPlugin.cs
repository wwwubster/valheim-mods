using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MapVisuals
{
    public enum PinTextMode
    {
        Vanilla,
        AlwaysShow,
        AlwaysHide
    }

    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class MapVisualsPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.wwwubster.mapvisuals";
        public const string PluginName = "Map Visuals";
        public const string PluginVersion = "1.0.0";

        internal static ConfigEntry<PinTextMode> TextMode;
        internal static ConfigEntry<bool> PanelExpanded;
        internal static readonly Dictionary<Minimap.PinType, ConfigEntry<bool>> PinVisibilityConfigs = new();

        internal static readonly (string Label, Minimap.PinType[] Types)[] MarkerGroups =
        {
            ("Fire", new[] { Minimap.PinType.Icon0 }),
            ("House", new[] { Minimap.PinType.Icon1 }),
            ("Hammer", new[] { Minimap.PinType.Icon2 }),
            ("Dot", new[] { Minimap.PinType.Icon3 }),
            ("Portal", new[] { Minimap.PinType.Icon4 }),
            ("Death", new[] { Minimap.PinType.Death }),
            ("Bed", new[] { Minimap.PinType.Bed }),
            ("Boss", new[] { Minimap.PinType.Boss }),
            ("Player", new[] { Minimap.PinType.Player }),
            ("Hildir", new[] { Minimap.PinType.Hildir1, Minimap.PinType.Hildir2, Minimap.PinType.Hildir3 })
        };

        private Harmony _harmony;

        private void Awake()
        {
            TextMode = Config.Bind(
                "General",
                "MarkerTextMode",
                PinTextMode.Vanilla,
                "Controls marker text visibility on the map: Vanilla, AlwaysShow, or AlwaysHide."
            );

            PanelExpanded = Config.Bind(
                "UI",
                "PanelExpanded",
                true,
                "Whether the Map Visuals filter panel starts expanded on the large map."
            );

            foreach (var (label, types) in MarkerGroups)
            {
                ConfigEntry<bool> entry = Config.Bind(
                    "Markers",
                    $"Show_{label}",
                    true,
                    $"Show {label} markers on the map."
                );
                foreach (Minimap.PinType type in types)
                    PinVisibilityConfigs[type] = entry;
            }

            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll(typeof(MinimapPatches));

            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded.");
        }

        private void OnDestroy()
        {
            _harmony?.UnpatchSelf();
        }
    }

    internal class MapVisualsUI : MonoBehaviour
    {
        private static readonly FieldInfo VisibleIconTypesField = AccessTools.Field(typeof(Minimap), "m_visibleIconTypes");
        private static readonly FieldInfo ShowNamesZoomField = AccessTools.Field(typeof(Minimap), "m_showNamesZoom");
        private static readonly FieldInfo PinUpdateRequiredField = AccessTools.Field(typeof(Minimap), "m_pinUpdateRequired");
        private static readonly MethodInfo GetSpriteMethod = AccessTools.Method(typeof(Minimap), "GetSprite", new[] { typeof(Minimap.PinType) });

        private Minimap _minimap;
        private float _vanillaShowNamesZoom = 0.25f;

        private TMP_FontAsset _font;
        private Material _fontMaterial;

        private GameObject _panelBody;
        private TMP_Text _headerToggleLabel;
        private TMP_Text _textModeLabel;
        private readonly List<(string Label, Minimap.PinType[] Types, Image Icon, TMP_Text Text, Image Bg)> _rows = new();

        public void Initialize(Minimap minimap)
        {
            _minimap = minimap;
            if (ShowNamesZoomField != null)
                _vanillaShowNamesZoom = (float)ShowNamesZoomField.GetValue(minimap);

            if (minimap.m_biomeNameLarge != null)
            {
                _font = minimap.m_biomeNameLarge.font;
                _fontMaterial = minimap.m_biomeNameLarge.fontMaterial;
            }

            BuildUI(minimap);
            ApplyAllSettings();
            RefreshUI();
        }

        private void BuildUI(Minimap minimap)
        {
            if (minimap.m_largeRoot == null)
                return;

            var root = new GameObject("MapVisualsContainer", typeof(RectTransform));
            root.transform.SetParent(minimap.m_largeRoot.transform, false);

            var rootRt = root.GetComponent<RectTransform>();
            rootRt.anchorMin = new Vector2(0f, 1f);
            rootRt.anchorMax = new Vector2(0f, 1f);
            rootRt.pivot = new Vector2(0f, 1f);
            rootRt.anchoredPosition = new Vector2(18f, -18f);
            rootRt.sizeDelta = new Vector2(210f, 40f);

            // Header collapse/expand button
            var headerBtn = CreateButton(root.transform, "MapVisualsHeader", 210f, 30f, new Color(0.10f, 0.10f, 0.12f, 0.92f), out _headerToggleLabel);
            var headerRt = headerBtn.GetComponent<RectTransform>();
            headerRt.anchorMin = new Vector2(0f, 1f);
            headerRt.anchorMax = new Vector2(0f, 1f);
            headerRt.pivot = new Vector2(0f, 1f);
            headerRt.anchoredPosition = Vector2.zero;
            headerBtn.onClick.AddListener(ToggleExpanded);

            // Collapsible body
            _panelBody = new GameObject("MapVisualsBody", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            _panelBody.transform.SetParent(root.transform, false);

            var bodyRt = _panelBody.GetComponent<RectTransform>();
            bodyRt.anchorMin = new Vector2(0f, 1f);
            bodyRt.anchorMax = new Vector2(0f, 1f);
            bodyRt.pivot = new Vector2(0f, 1f);
            bodyRt.anchoredPosition = new Vector2(0f, -34f);
            bodyRt.sizeDelta = new Vector2(210f, 0f);

            var bodyBg = _panelBody.GetComponent<Image>();
            bodyBg.color = new Color(0.06f, 0.06f, 0.08f, 0.90f);

            var layout = _panelBody.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(6, 6, 6, 6);
            layout.spacing = 4f;
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var fitter = _panelBody.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Marker Text Mode button
            var textModeBtn = CreateLayoutButton(_panelBody.transform, "TextModeBtn", 28f, new Color(0.18f, 0.18f, 0.22f, 0.95f), out _textModeLabel);
            textModeBtn.onClick.AddListener(CycleTextMode);

            // Show All / Hide All row
            var quickRow = new GameObject("QuickRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            quickRow.transform.SetParent(_panelBody.transform, false);
            quickRow.GetComponent<LayoutElement>().preferredHeight = 26f;
            var qLayout = quickRow.GetComponent<HorizontalLayoutGroup>();
            qLayout.spacing = 4f;
            qLayout.childControlWidth = true;
            qLayout.childControlHeight = true;
            qLayout.childForceExpandWidth = true;
            qLayout.childForceExpandHeight = true;

            var showAllBtn = CreateButton(quickRow.transform, "ShowAllBtn", 96f, 26f, new Color(0.16f, 0.28f, 0.18f, 0.95f), out TMP_Text showAllTxt);
            showAllTxt.text = "Show All";
            showAllBtn.onClick.AddListener(() => SetAllMarkers(true));

            var hideAllBtn = CreateButton(quickRow.transform, "HideAllBtn", 96f, 26f, new Color(0.30f, 0.16f, 0.16f, 0.95f), out TMP_Text hideAllTxt);
            hideAllTxt.text = "Hide All";
            hideAllBtn.onClick.AddListener(() => SetAllMarkers(false));

            // Marker rows (Toggle + Only)
            foreach (var (label, types) in MapVisualsPlugin.MarkerGroups)
            {
                var rowGo = new GameObject($"Row_{label}", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
                rowGo.transform.SetParent(_panelBody.transform, false);
                rowGo.GetComponent<LayoutElement>().preferredHeight = 26f;

                var hLayout = rowGo.GetComponent<HorizontalLayoutGroup>();
                hLayout.spacing = 4f;
                hLayout.childControlWidth = false;
                hLayout.childControlHeight = true;
                hLayout.childForceExpandWidth = false;
                hLayout.childForceExpandHeight = true;

                // Main toggle button (Icon + Name)
                var toggleBtn = CreateButton(rowGo.transform, $"Toggle_{label}", 146f, 26f, new Color(0.15f, 0.15f, 0.18f, 0.95f), out TMP_Text rowLabel);
                Image toggleBg = toggleBtn.GetComponent<Image>();

                var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                iconGo.transform.SetParent(toggleBtn.transform, false);
                var iconRt = iconGo.GetComponent<RectTransform>();
                iconRt.anchorMin = new Vector2(0f, 0.5f);
                iconRt.anchorMax = new Vector2(0f, 0.5f);
                iconRt.pivot = new Vector2(0f, 0.5f);
                iconRt.sizeDelta = new Vector2(18f, 18f);
                iconRt.anchoredPosition = new Vector2(5f, 0f);

                Image iconImg = iconGo.GetComponent<Image>();
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;
                Sprite sprite = GetSpriteMethod != null ? GetSpriteMethod.Invoke(_minimap, new object[] { types[0] }) as Sprite : null;
                iconImg.sprite = sprite;
                iconImg.enabled = sprite != null;

                RectTransform lblRt = rowLabel.rectTransform;
                lblRt.offsetMin = new Vector2(28f, 0f);
                lblRt.offsetMax = new Vector2(-4f, 0f);
                rowLabel.alignment = TextAlignmentOptions.MidlineLeft;
                rowLabel.text = label;

                Minimap.PinType[] capturedTypes = types;
                toggleBtn.onClick.AddListener(() => ToggleGroup(capturedTypes));

                // "Only" solo button
                var onlyBtn = CreateButton(rowGo.transform, $"Only_{label}", 48f, 26f, new Color(0.22f, 0.20f, 0.14f, 0.95f), out TMP_Text onlyTxt);
                onlyTxt.text = "Only";
                onlyTxt.fontSize = 12f;
                onlyBtn.onClick.AddListener(() => SoloGroup(capturedTypes));

                _rows.Add((label, types, iconImg, rowLabel, toggleBg));
            }

            _panelBody.SetActive(MapVisualsPlugin.PanelExpanded.Value);
        }

        private void ToggleExpanded()
        {
            bool next = !MapVisualsPlugin.PanelExpanded.Value;
            MapVisualsPlugin.PanelExpanded.Value = next;
            if (_panelBody != null)
                _panelBody.SetActive(next);
            RefreshUI();
        }

        private void CycleTextMode()
        {
            MapVisualsPlugin.TextMode.Value = MapVisualsPlugin.TextMode.Value switch
            {
                PinTextMode.Vanilla => PinTextMode.AlwaysShow,
                PinTextMode.AlwaysShow => PinTextMode.AlwaysHide,
                _ => PinTextMode.Vanilla
            };
            ApplyTextMode();
            RefreshUI();
        }

        private void ToggleGroup(Minimap.PinType[] types)
        {
            bool current = IsGroupVisible(types);
            bool next = !current;
            foreach (Minimap.PinType t in types)
            {
                if (MapVisualsPlugin.PinVisibilityConfigs.TryGetValue(t, out ConfigEntry<bool> cfg))
                    cfg.Value = next;
            }
            ApplyMarkerVisibility();
            RefreshUI();
        }

        private void SoloGroup(Minimap.PinType[] soloTypes)
        {
            var soloSet = new HashSet<Minimap.PinType>(soloTypes);
            foreach (var (_, types) in MapVisualsPlugin.MarkerGroups)
            {
                bool enable = false;
                foreach (Minimap.PinType t in types)
                {
                    if (soloSet.Contains(t))
                    {
                        enable = true;
                        break;
                    }
                }
                foreach (Minimap.PinType t in types)
                {
                    if (MapVisualsPlugin.PinVisibilityConfigs.TryGetValue(t, out ConfigEntry<bool> cfg))
                        cfg.Value = enable;
                }
            }
            ApplyMarkerVisibility();
            RefreshUI();
        }

        private void SetAllMarkers(bool visible)
        {
            foreach (var (_, types) in MapVisualsPlugin.MarkerGroups)
            {
                foreach (Minimap.PinType t in types)
                {
                    if (MapVisualsPlugin.PinVisibilityConfigs.TryGetValue(t, out ConfigEntry<bool> cfg))
                        cfg.Value = visible;
                }
            }
            ApplyMarkerVisibility();
            RefreshUI();
        }

        internal void ApplyAllSettings()
        {
            ApplyTextMode();
            ApplyMarkerVisibility();
        }

        private void ApplyTextMode()
        {
            if (_minimap == null || ShowNamesZoomField == null)
                return;

            float zoomThreshold = MapVisualsPlugin.TextMode.Value switch
            {
                PinTextMode.AlwaysShow => 9999f,
                PinTextMode.AlwaysHide => -1f,
                _ => _vanillaShowNamesZoom
            };

            ShowNamesZoomField.SetValue(_minimap, zoomThreshold);
            PinUpdateRequiredField?.SetValue(_minimap, true);
        }

        private void ApplyMarkerVisibility()
        {
            if (_minimap == null || VisibleIconTypesField == null)
                return;

            if (VisibleIconTypesField.GetValue(_minimap) is not bool[] visibleArr)
                return;

            foreach (var kvp in MapVisualsPlugin.PinVisibilityConfigs)
            {
                int idx = (int)kvp.Key;
                if (idx >= 0 && idx < visibleArr.Length)
                    visibleArr[idx] = kvp.Value.Value;
            }

            PinUpdateRequiredField?.SetValue(_minimap, true);
        }

        private static bool IsGroupVisible(Minimap.PinType[] types)
        {
            foreach (Minimap.PinType t in types)
            {
                if (MapVisualsPlugin.PinVisibilityConfigs.TryGetValue(t, out ConfigEntry<bool> cfg) && cfg.Value)
                    return true;
            }
            return false;
        }

        internal void RefreshUI()
        {
            if (_headerToggleLabel != null)
                _headerToggleLabel.text = MapVisualsPlugin.PanelExpanded.Value ? "Map Visuals [-]" : "Map Visuals [+]";

            if (_textModeLabel != null)
            {
                string modeStr = MapVisualsPlugin.TextMode.Value switch
                {
                    PinTextMode.AlwaysShow => "Always Show",
                    PinTextMode.AlwaysHide => "Hidden",
                    _ => "Vanilla"
                };
                _textModeLabel.text = $"Text: {modeStr}";
            }

            foreach (var (_, types, icon, text, bg) in _rows)
            {
                bool active = IsGroupVisible(types);
                bg.color = active
                    ? new Color(0.18f, 0.24f, 0.18f, 0.95f)
                    : new Color(0.12f, 0.12f, 0.14f, 0.70f);
                text.color = active ? Color.white : new Color(0.55f, 0.55f, 0.55f, 0.85f);
                icon.color = active ? Color.white : new Color(0.45f, 0.45f, 0.45f, 0.65f);
            }
        }

        private Button CreateLayoutButton(Transform parent, string name, float height, Color bgColor, out TMP_Text label)
        {
            Button btn = CreateButton(parent, name, 198f, height, bgColor, out label);
            var le = btn.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;
            return btn;
        }

        private Button CreateButton(Transform parent, string name, float width, float height, Color bgColor, out TMP_Text label)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);

            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(width, height);

            var img = go.GetComponent<Image>();
            img.color = bgColor;

            var btn = go.GetComponent<Button>();
            ColorBlock colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.18f, 1.18f, 1.18f, 1f);
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            btn.colors = colors;

            var txtGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtGo.transform.SetParent(go.transform, false);
            var txtRt = txtGo.GetComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = new Vector2(4f, 0f);
            txtRt.offsetMax = new Vector2(-4f, 0f);

            var tmp = txtGo.GetComponent<TextMeshProUGUI>();
            if (_font != null)
                tmp.font = _font;
            if (_fontMaterial != null)
                tmp.fontSharedMaterial = _fontMaterial;
            tmp.fontSize = 14f;
            tmp.color = Color.white;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;

            label = tmp;
            return btn;
        }
    }

    internal static class MinimapPatches
    {
        [HarmonyPatch(typeof(Minimap), "Start")]
        [HarmonyPostfix]
        private static void StartPostfix(Minimap __instance)
        {
            if (__instance == null)
                return;

            var ui = __instance.GetComponent<MapVisualsUI>();
            if (ui == null)
            {
                ui = __instance.gameObject.AddComponent<MapVisualsUI>();
                ui.Initialize(__instance);
            }
        }

        [HarmonyPatch(typeof(Minimap), nameof(Minimap.SetMapMode))]
        [HarmonyPostfix]
        private static void SetMapModePostfix(Minimap __instance, Minimap.MapMode mode)
        {
            if (mode == Minimap.MapMode.Large)
            {
                var ui = __instance?.GetComponent<MapVisualsUI>();
                if (ui != null)
                {
                    ui.ApplyAllSettings();
                    ui.RefreshUI();
                }
            }
        }
    }
}
