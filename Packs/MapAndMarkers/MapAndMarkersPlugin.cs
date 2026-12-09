using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MapAndMarkers
{
    public enum PinTextMode
    {
        Vanilla,
        AlwaysShow,
        AlwaysHide
    }

    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class MapAndMarkersPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.wwwubster.mapandmarkers";
        public const string PluginName = "Map And Markers QoL";
        public const string PluginVersion = "1.0.9";

        // Map Visuals
        internal static ConfigEntry<bool> MapVisualsEnabled;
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
            ("Quest", new[] { Minimap.PinType.Hildir1, Minimap.PinType.Hildir2, Minimap.PinType.Hildir3 })
        };

        // Cross Death Pin
        internal static ConfigEntry<bool> CrossDeathPinEnabled;
        internal static ConfigEntry<float> DeathMaxSearchRadius;
        internal static ConfigEntry<bool> GreyOutPastDeaths;

        // Auto Portal Pins
        internal static ConfigEntry<bool> AutoPortalPinsEnabled;
        internal static ConfigEntry<float> PortalClusterRadius;
        internal static ConfigEntry<int> PortalMaxInlineLabels;
        internal static ConfigEntry<string> PortalHubLabelFormat;
        internal static ConfigEntry<string> UntaggedPortalLabel;

        // Ship Pins
        internal static ConfigEntry<bool> ShipPinsEnabled;
        internal static ConfigEntry<Minimap.PinType> ShipPinIcon;
        internal static ConfigEntry<float> ShipUpdateDistanceThreshold;

        private Harmony _harmony;
        private float _portalSyncTimer;
        private float _shipUpdateTimer;

        private void Awake()
        {
            // 1. Map Visuals
            MapVisualsEnabled = Config.Bind("1_MapVisuals", "Enabled", true, "Enable in-map marker text & filter panel.");
            TextMode = Config.Bind("1_MapVisuals", "MarkerTextMode", PinTextMode.Vanilla, "Marker text mode: Vanilla, AlwaysShow, or AlwaysHide.");
            PanelExpanded = Config.Bind("1_MapVisuals", "PanelExpanded", true, "Start Map Visuals panel expanded on large map.");
            foreach (var (label, types) in MarkerGroups)
            {
                ConfigEntry<bool> entry = Config.Bind("1_MapVisuals_Markers", $"Show_{label}", true, $"Show {label} markers.");
                foreach (Minimap.PinType type in types)
                    PinVisibilityConfigs[type] = entry;
            }

            // 2. Cross Death Pin
            CrossDeathPinEnabled = Config.Bind("2_CrossDeathPin", "Enabled", true, "Auto-cross death pins when headstones are cleared and grey out past death markers.");
            DeathMaxSearchRadius = Config.Bind("2_CrossDeathPin", "MaxSearchRadius", 50f, "Max horizontal distance (m) to match cleared headstone to death pin.");
            GreyOutPastDeaths = Config.Bind("2_CrossDeathPin", "GreyOutPastDeaths", true, "Keep only your latest unrecovered death marker bright white; grey out older/crossed ones.");

            // 3. Auto Portal Pins
            AutoPortalPinsEnabled = Config.Bind("3_AutoPortalPins", "Enabled", true, "Auto-pin portals on the map with clustering to prevent base clutter.");
            PortalClusterRadius = Config.Bind("3_AutoPortalPins", "ClusterRadius", 25f, "Portals within this horizontal distance (m) are grouped into one pin.");
            PortalMaxInlineLabels = Config.Bind("3_AutoPortalPins", "MaxInlineLabels", 2, "List portal tags inline up to this count; above this, use HubLabelFormat.");
            PortalHubLabelFormat = Config.Bind("3_AutoPortalPins", "HubLabelFormat", "Portal Hub ({0})", "Label format for clustered base hubs.");
            UntaggedPortalLabel = Config.Bind("3_AutoPortalPins", "UntaggedPortalLabel", "Portal", "Label for an untagged single portal.");

            // 4. Ship Pins
            ShipPinsEnabled = Config.Bind("4_ShipPins", "Enabled", true, "Automatically pin ships on the map and update as you sail.");
            ShipPinIcon = Config.Bind("4_ShipPins", "ShipPinIcon", Minimap.PinType.Icon3, "Map pin icon type for ships.");
            ShipUpdateDistanceThreshold = Config.Bind("4_ShipPins", "UpdateDistanceThreshold", 8f, "Minimum distance (m) a ship moves before updating its pin.");

            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll(typeof(MapVisualsPatches));
            _harmony.PatchAll(typeof(CrossDeathPatches));
            _harmony.PatchAll(typeof(PortalPatches));
            _harmony.PatchAll(typeof(ShipPatches));

            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded.");
        }

        private void Update()
        {
            if (AutoPortalPinsEnabled.Value && PortalPatches.NeedsSync)
            {
                _portalSyncTimer += Time.unscaledDeltaTime;
                if (_portalSyncTimer >= 0.35f)
                {
                    _portalSyncTimer = 0f;
                    PortalPatches.NeedsSync = false;
                    PortalPinManager.SyncActivePortals();
                }
            }

            if (ShipPinsEnabled.Value)
            {
                _shipUpdateTimer += Time.unscaledDeltaTime;
                if (_shipUpdateTimer >= 1.5f)
                {
                    _shipUpdateTimer = 0f;
                    ShipPinManager.SyncAllActiveShips();
                }
            }
        }

        private void OnDestroy()
        {
            _harmony?.UnpatchSelf();
        }
    }

    internal static class MinimapReflection
    {
        public static readonly FieldInfo PinsField = AccessTools.Field(typeof(Minimap), "m_pins");
        public static readonly FieldInfo UpdateRequiredField = AccessTools.Field(typeof(Minimap), "m_pinUpdateRequired");
        public static readonly FieldInfo DeathPinField = AccessTools.Field(typeof(Minimap), "m_deathPin");
        public static readonly FieldInfo VisibleIconTypesField = AccessTools.Field(typeof(Minimap), "m_visibleIconTypes");
        public static readonly FieldInfo ShowNamesZoomField = AccessTools.Field(typeof(Minimap), "m_showNamesZoom");
        public static readonly MethodInfo GetSpriteMethod = AccessTools.Method(typeof(Minimap), "GetSprite", new[] { typeof(Minimap.PinType) });
    }

    internal class MapVisualsUI : MonoBehaviour
    {
        private Minimap _minimap;
        private float _vanillaShowNamesZoom = 0.25f;
        private GameObject _panelBody;
        private TMP_Text _headerToggleLabel;
        private TMP_Text _textModeLabel;
        private Sprite _eyeOpenSprite;
        private Sprite _eyeClosedSprite;
        private readonly List<(Minimap.PinType[] Types, Image Eye, Image Bg)> _eyeRows = new();

        public void Initialize(Minimap minimap)
        {
            _minimap = minimap;
            if (MinimapReflection.ShowNamesZoomField != null)
                _vanillaShowNamesZoom = (float)MinimapReflection.ShowNamesZoomField.GetValue(minimap);

            BuildUI(minimap);
            ApplyAllSettings();
            RefreshUI();
        }

        private void BuildUI(Minimap minimap)
        {
            if (minimap.m_largeRoot == null)
                return;

            _eyeOpenSprite = CreateEyeSprite(crossed: false);
            _eyeClosedSprite = CreateEyeSprite(crossed: true);

            // 1. Attach [Only] [Eye] directly to the left of each existing right-side pin icon
            AttachSideControl(minimap.m_selectedIconDeath, new[] { Minimap.PinType.Death }, "Death");
            AttachSideControl(minimap.m_selectedIconBoss, new[] { Minimap.PinType.Boss }, "Boss");
            AttachSideControl(minimap.m_selectedIcon0, new[] { Minimap.PinType.Icon0 }, "Fire");
            AttachSideControl(minimap.m_selectedIcon1, new[] { Minimap.PinType.Icon1 }, "House");
            AttachSideControl(minimap.m_selectedIcon2, new[] { Minimap.PinType.Icon2 }, "Hammer");
            AttachSideControl(minimap.m_selectedIcon3, new[] { Minimap.PinType.Icon3 }, "Dot");
            AttachSideControl(minimap.m_selectedIcon4, new[] { Minimap.PinType.Icon4 }, "Portal");

            // 2. Compact top-right bar for Text Mode, All/None, and the 3 markers not in the right palette (Bed, Player, Quest)
            var root = new GameObject("MapVisualsContainer", typeof(RectTransform));
            root.transform.SetParent(minimap.m_largeRoot.transform, false);

            var rootRt = root.GetComponent<RectTransform>();
            rootRt.anchorMin = new Vector2(1f, 1f);
            rootRt.anchorMax = new Vector2(1f, 1f);
            rootRt.pivot = new Vector2(1f, 1f);
            rootRt.anchoredPosition = new Vector2(-14f, -14f);
            rootRt.sizeDelta = new Vector2(142f, 40f);

            var headerBtn = CreateButton(root.transform, "MapVisualsHeader", 142f, 26f, new Color(0.10f, 0.10f, 0.12f, 0.92f), out _headerToggleLabel);
            var headerRt = headerBtn.GetComponent<RectTransform>();
            headerRt.anchorMin = new Vector2(1f, 1f);
            headerRt.anchorMax = new Vector2(1f, 1f);
            headerRt.pivot = new Vector2(1f, 1f);
            headerRt.anchoredPosition = Vector2.zero;
            headerBtn.onClick.AddListener(ToggleExpanded);

            _panelBody = new GameObject("MapVisualsBody", typeof(RectTransform), typeof(Image));
            _panelBody.transform.SetParent(root.transform, false);

            var bodyRt = _panelBody.GetComponent<RectTransform>();
            bodyRt.anchorMin = new Vector2(1f, 1f);
            bodyRt.anchorMax = new Vector2(1f, 1f);
            bodyRt.pivot = new Vector2(1f, 1f);
            bodyRt.anchoredPosition = new Vector2(0f, -30f);
            bodyRt.sizeDelta = new Vector2(142f, 148f);

            _panelBody.GetComponent<Image>().color = new Color(0.06f, 0.06f, 0.08f, 0.90f);

            var textModeBtn = CreateButton(_panelBody.transform, "TextModeBtn", 130f, 24f, new Color(0.18f, 0.18f, 0.22f, 0.95f), out _textModeLabel);
            SetTopLeft(textModeBtn.GetComponent<RectTransform>(), 6f, -6f);
            textModeBtn.onClick.AddListener(CycleTextMode);

            var showAllBtn = CreateButton(_panelBody.transform, "ShowAllBtn", 63f, 22f, new Color(0.16f, 0.28f, 0.18f, 0.95f), out TMP_Text showAllTxt);
            SetTopLeft(showAllBtn.GetComponent<RectTransform>(), 6f, -34f);
            showAllTxt.text = "All";
            showAllBtn.onClick.AddListener(() => SetAllMarkers(true));

            var hideAllBtn = CreateButton(_panelBody.transform, "HideAllBtn", 63f, 22f, new Color(0.30f, 0.16f, 0.16f, 0.95f), out TMP_Text hideAllTxt);
            SetTopLeft(hideAllBtn.GetComponent<RectTransform>(), 73f, -34f);
            hideAllTxt.text = "None";
            hideAllBtn.onClick.AddListener(() => SetAllMarkers(false));

            var extraGroups = new (string Label, Minimap.PinType[] Types)[]
            {
                ("Bed", new[] { Minimap.PinType.Bed }),
                ("Player", new[] { Minimap.PinType.Player }),
                ("Quest", new[] { Minimap.PinType.Hildir1, Minimap.PinType.Hildir2, Minimap.PinType.Hildir3 })
            };

            float y = 60f;
            foreach (var (label, types) in extraGroups)
            {
                var toggleBtn = CreateButton(_panelBody.transform, $"Toggle_{label}", 80f, 24f, new Color(0.15f, 0.15f, 0.18f, 0.95f), out TMP_Text rowLabel);
                SetTopLeft(toggleBtn.GetComponent<RectTransform>(), 6f, -y);
                rowLabel.gameObject.SetActive(false);
                Image toggleBg = toggleBtn.GetComponent<Image>();

                var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                iconGo.transform.SetParent(toggleBtn.transform, false);
                var iconRt = iconGo.GetComponent<RectTransform>();
                iconRt.anchorMin = new Vector2(0f, 0.5f);
                iconRt.anchorMax = new Vector2(0f, 0.5f);
                iconRt.pivot = new Vector2(0f, 0.5f);
                iconRt.sizeDelta = new Vector2(18f, 18f);
                iconRt.anchoredPosition = new Vector2(10f, 0f);

                Image iconImg = iconGo.GetComponent<Image>();
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;
                Sprite sprite = MinimapReflection.GetSpriteMethod != null
                    ? MinimapReflection.GetSpriteMethod.Invoke(_minimap, new object[] { types[0] }) as Sprite
                    : null;
                iconImg.sprite = sprite;
                iconImg.enabled = sprite != null;

                var eyeGo = new GameObject("EyeIcon", typeof(RectTransform), typeof(Image));
                eyeGo.transform.SetParent(toggleBtn.transform, false);
                var eyeRt = eyeGo.GetComponent<RectTransform>();
                eyeRt.anchorMin = new Vector2(1f, 0.5f);
                eyeRt.anchorMax = new Vector2(1f, 0.5f);
                eyeRt.pivot = new Vector2(1f, 0.5f);
                eyeRt.sizeDelta = new Vector2(18f, 18f);
                eyeRt.anchoredPosition = new Vector2(-10f, 0f);

                Image eyeImg = eyeGo.GetComponent<Image>();
                eyeImg.preserveAspect = true;
                eyeImg.raycastTarget = false;
                eyeImg.sprite = _eyeOpenSprite;

                Minimap.PinType[] capturedTypes = types;
                toggleBtn.onClick.AddListener(() => ToggleGroup(capturedTypes));

                var onlyBtn = CreateButton(_panelBody.transform, $"Only_{label}", 44f, 24f, new Color(0.22f, 0.20f, 0.14f, 0.95f), out TMP_Text onlyTxt);
                SetTopLeft(onlyBtn.GetComponent<RectTransform>(), 90f, -y);
                onlyTxt.text = "Only";
                onlyTxt.fontSize = 12f;
                onlyBtn.onClick.AddListener(() => SoloGroup(capturedTypes));

                _eyeRows.Add((types, eyeImg, toggleBg));
                y += 28f;
            }

            _panelBody.SetActive(MapAndMarkersPlugin.PanelExpanded.Value);
        }

        private void AttachSideControl(Image selectedIcon, Minimap.PinType[] types, string label)
        {
            if (selectedIcon == null)
                return;

            Transform anchor = selectedIcon.transform.parent != null ? selectedIcon.transform.parent : selectedIcon.transform;

            var holder = new GameObject($"MapVisualsSide_{label}", typeof(RectTransform));
            holder.transform.SetParent(anchor, false);
            var hRt = holder.GetComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0f, 0.5f);
            hRt.anchorMax = new Vector2(0f, 0.5f);
            hRt.pivot = new Vector2(1f, 0.5f);
            hRt.sizeDelta = new Vector2(72f, 24f);
            hRt.anchoredPosition = new Vector2(-8f, 0f);

            var eyeBtn = CreateButton(holder.transform, $"EyeBtn_{label}", 26f, 22f, new Color(0.12f, 0.12f, 0.15f, 0.90f), out TMP_Text eyeTxt);
            SetTopLeft(eyeBtn.GetComponent<RectTransform>(), 44f, -1f);
            eyeTxt.gameObject.SetActive(false);
            Image eyeBg = eyeBtn.GetComponent<Image>();

            var eyeGo = new GameObject("EyeIcon", typeof(RectTransform), typeof(Image));
            eyeGo.transform.SetParent(eyeBtn.transform, false);
            var eyeRt = eyeGo.GetComponent<RectTransform>();
            eyeRt.anchorMin = new Vector2(0.5f, 0.5f);
            eyeRt.anchorMax = new Vector2(0.5f, 0.5f);
            eyeRt.pivot = new Vector2(0.5f, 0.5f);
            eyeRt.sizeDelta = new Vector2(18f, 18f);
            eyeRt.anchoredPosition = Vector2.zero;

            Image eyeImg = eyeGo.GetComponent<Image>();
            eyeImg.preserveAspect = true;
            eyeImg.raycastTarget = false;
            eyeImg.sprite = _eyeOpenSprite;

            eyeBtn.onClick.AddListener(() => ToggleGroup(types));

            var onlyBtn = CreateButton(holder.transform, $"OnlyBtn_{label}", 40f, 22f, new Color(0.22f, 0.20f, 0.14f, 0.90f), out TMP_Text onlyTxt);
            SetTopLeft(onlyBtn.GetComponent<RectTransform>(), 0f, -1f);
            onlyTxt.text = "Only";
            onlyTxt.fontSize = 11f;
            onlyBtn.onClick.AddListener(() => SoloGroup(types));

            _eyeRows.Add((types, eyeImg, eyeBg));
        }

        private static Sprite CreateEyeSprite(bool crossed)
        {
            const int size = 24;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = new Color32(0, 0, 0, 0);

            Color32 col = crossed ? new Color32(190, 120, 120, 230) : new Color32(235, 240, 245, 255);
            Color32 slashCol = new Color32(235, 95, 95, 255);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - 11.5f) / 10.0f;
                    float ny = (y - 11.5f) / 6.0f;
                    float r = nx * nx + ny * ny;

                    // Almond eye outline
                    if (r >= 0.58f && r <= 1.02f)
                        pixels[y * size + x] = col;

                    // Pupil
                    float dx = x - 11.5f;
                    float dy = y - 11.5f;
                    if (!crossed && (dx * dx + dy * dy) <= 9.0f)
                        pixels[y * size + x] = col;

                    // Diagonal cross-out slash
                    if (crossed && Mathf.Abs(x - y) <= 1.4f && x >= 3 && x <= 20)
                        pixels[y * size + x] = slashCol;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        private static void SetTopLeft(RectTransform rt, float x, float y)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, y);
        }

        private void ToggleExpanded()
        {
            bool next = !MapAndMarkersPlugin.PanelExpanded.Value;
            MapAndMarkersPlugin.PanelExpanded.Value = next;
            if (_panelBody != null)
                _panelBody.SetActive(next);
            RefreshUI();
        }

        private void CycleTextMode()
        {
            MapAndMarkersPlugin.TextMode.Value = MapAndMarkersPlugin.TextMode.Value switch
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
            bool next = !IsGroupVisible(types);
            foreach (Minimap.PinType t in types)
            {
                if (MapAndMarkersPlugin.PinVisibilityConfigs.TryGetValue(t, out ConfigEntry<bool> cfg))
                    cfg.Value = next;
            }
            ApplyMarkerVisibility();
            RefreshUI();
        }

        private void SoloGroup(Minimap.PinType[] soloTypes)
        {
            var soloSet = new HashSet<Minimap.PinType>(soloTypes);
            foreach (var (_, types) in MapAndMarkersPlugin.MarkerGroups)
            {
                bool enable = false;
                foreach (Minimap.PinType t in types)
                {
                    if (soloSet.Contains(t)) { enable = true; break; }
                }
                foreach (Minimap.PinType t in types)
                {
                    if (MapAndMarkersPlugin.PinVisibilityConfigs.TryGetValue(t, out ConfigEntry<bool> cfg))
                        cfg.Value = enable;
                }
            }
            ApplyMarkerVisibility();
            RefreshUI();
        }

        private void SetAllMarkers(bool visible)
        {
            foreach (var (_, types) in MapAndMarkersPlugin.MarkerGroups)
            {
                foreach (Minimap.PinType t in types)
                {
                    if (MapAndMarkersPlugin.PinVisibilityConfigs.TryGetValue(t, out ConfigEntry<bool> cfg))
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
            if (_minimap == null || MinimapReflection.ShowNamesZoomField == null)
                return;

            float zoomThreshold = MapAndMarkersPlugin.TextMode.Value switch
            {
                PinTextMode.AlwaysShow => 9999f,
                PinTextMode.AlwaysHide => -1f,
                _ => _vanillaShowNamesZoom
            };

            MinimapReflection.ShowNamesZoomField.SetValue(_minimap, zoomThreshold);
            MinimapReflection.UpdateRequiredField?.SetValue(_minimap, true);
        }

        private void ApplyMarkerVisibility()
        {
            if (_minimap == null || MinimapReflection.VisibleIconTypesField == null)
                return;

            if (MinimapReflection.VisibleIconTypesField.GetValue(_minimap) is not bool[] visibleArr)
                return;

            foreach (var kvp in MapAndMarkersPlugin.PinVisibilityConfigs)
            {
                int idx = (int)kvp.Key;
                if (idx >= 0 && idx < visibleArr.Length)
                    visibleArr[idx] = kvp.Value.Value;
            }

            MinimapReflection.UpdateRequiredField?.SetValue(_minimap, true);
        }

        private static bool IsGroupVisible(Minimap.PinType[] types)
        {
            foreach (Minimap.PinType t in types)
            {
                if (MapAndMarkersPlugin.PinVisibilityConfigs.TryGetValue(t, out ConfigEntry<bool> cfg) && cfg.Value)
                    return true;
            }
            return false;
        }

        internal void RefreshUI()
        {
            if (_headerToggleLabel != null)
                _headerToggleLabel.text = MapAndMarkersPlugin.PanelExpanded.Value ? "Map Visuals [-]" : "Map Visuals [+]";

            if (_textModeLabel != null)
            {
                string modeStr = MapAndMarkersPlugin.TextMode.Value switch
                {
                    PinTextMode.AlwaysShow => "Always Show",
                    PinTextMode.AlwaysHide => "Hidden",
                    _ => "Vanilla"
                };
                _textModeLabel.text = $"Text: {modeStr}";
            }

            foreach (var (types, eye, bg) in _eyeRows)
            {
                bool active = IsGroupVisible(types);
                bg.color = active ? new Color(0.18f, 0.24f, 0.18f, 0.95f) : new Color(0.12f, 0.12f, 0.14f, 0.70f);
                eye.sprite = active ? _eyeOpenSprite : _eyeClosedSprite;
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
            go.GetComponent<RectTransform>().sizeDelta = new Vector2(width, height);
            go.GetComponent<Image>().color = bgColor;

            var btn = go.GetComponent<Button>();
            ColorBlock colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.18f, 1.18f, 1.18f, 1f);
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            btn.colors = colors;

            GameObject txtGo;
            TMP_Text tmp;
            if (_minimap != null && _minimap.m_biomeNameLarge != null)
            {
                txtGo = Instantiate(_minimap.m_biomeNameLarge.gameObject, go.transform, false);
                txtGo.name = "Label";
                var clonedLe = txtGo.GetComponent<LayoutElement>();
                if (clonedLe != null) Destroy(clonedLe);
                var clonedFitter = txtGo.GetComponent<ContentSizeFitter>();
                if (clonedFitter != null) Destroy(clonedFitter);
                tmp = txtGo.GetComponent<TMP_Text>();
            }
            else
            {
                txtGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
                txtGo.transform.SetParent(go.transform, false);
                tmp = txtGo.GetComponent<TextMeshProUGUI>();
            }

            var txtRt = txtGo.GetComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.pivot = new Vector2(0.5f, 0.5f);
            txtRt.offsetMin = new Vector2(4f, 0f);
            txtRt.offsetMax = new Vector2(-4f, 0f);

            tmp.enableAutoSizing = false;
            tmp.fontSize = 14f;
            tmp.color = Color.white;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            tmp.raycastTarget = false;

            label = tmp;
            return btn;
        }
    }

    internal static class MapVisualsPatches
    {
        [HarmonyPatch(typeof(Minimap), "Start")]
        [HarmonyPostfix]
        private static void StartPostfix(Minimap __instance)
        {
            if (__instance == null || !MapAndMarkersPlugin.MapVisualsEnabled.Value)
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
            if (mode == Minimap.MapMode.Large && MapAndMarkersPlugin.MapVisualsEnabled.Value)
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

    internal static class CrossDeathPatches
    {
        private static readonly Color PastDeathColor = new Color(0.55f, 0.55f, 0.55f, 0.65f);

        private static void CrossClosestDeathPin(Vector3 tombStonePos)
        {
            if (!MapAndMarkersPlugin.CrossDeathPinEnabled.Value)
                return;

            Minimap minimap = Minimap.instance;
            if (minimap == null || MinimapReflection.PinsField == null)
                return;

            if (MinimapReflection.PinsField.GetValue(minimap) is not List<Minimap.PinData> pins || pins.Count == 0)
                return;

            float bestDist = MapAndMarkersPlugin.DeathMaxSearchRadius.Value;
            Minimap.PinData bestPin = null;

            foreach (Minimap.PinData pin in pins)
            {
                if (pin == null || pin.m_type != Minimap.PinType.Death || pin.m_checked)
                    continue;

                float dist = Utils.DistanceXZ(tombStonePos, pin.m_pos);
                if (dist <= bestDist)
                {
                    bestDist = dist;
                    bestPin = pin;
                }
            }

            if (bestPin != null)
            {
                bestPin.m_checked = true;
                MinimapReflection.UpdateRequiredField?.SetValue(minimap, true);
            }
        }

        [HarmonyPatch(typeof(TombStone), nameof(TombStone.Interact))]
        [HarmonyPostfix]
        private static void InteractPostfix(TombStone __instance, Humanoid character)
        {
            if (__instance == null || character != Player.m_localPlayer)
                return;

            Container container = __instance.GetComponent<Container>();
            Inventory inv = container != null ? container.GetInventory() : null;
            if (inv != null && inv.NrOfItems() <= 0)
                CrossClosestDeathPin(__instance.transform.position);
        }

        [HarmonyPatch(typeof(TombStone), "OnTakeAllSuccess")]
        [HarmonyPostfix]
        private static void OnTakeAllSuccessPostfix(TombStone __instance)
        {
            if (__instance != null)
                CrossClosestDeathPin(__instance.transform.position);
        }

        [HarmonyPatch(typeof(TombStone), "UpdateDespawn")]
        [HarmonyPrefix]
        private static void UpdateDespawnPrefix(TombStone __instance)
        {
            if (__instance == null)
                return;

            ZNetView nview = __instance.GetComponent<ZNetView>();
            if (nview == null || !nview.IsValid() || !nview.IsOwner())
                return;

            Container container = __instance.GetComponent<Container>();
            if (container == null || container.IsInUse())
                return;

            Inventory inv = container.GetInventory();
            if (inv != null && inv.NrOfItems() <= 0)
                CrossClosestDeathPin(__instance.transform.position);
        }

        [HarmonyPatch(typeof(Minimap), "UpdatePins")]
        [HarmonyPostfix]
        private static void UpdatePinsPostfix(Minimap __instance)
        {
            if (__instance == null || !MapAndMarkersPlugin.CrossDeathPinEnabled.Value ||
                !MapAndMarkersPlugin.GreyOutPastDeaths.Value || MinimapReflection.PinsField == null)
                return;

            if (MinimapReflection.PinsField.GetValue(__instance) is not List<Minimap.PinData> pins || pins.Count == 0)
                return;

            Minimap.PinData latestDeath = MinimapReflection.DeathPinField?.GetValue(__instance) as Minimap.PinData;
            if (latestDeath == null)
            {
                for (int i = pins.Count - 1; i >= 0; i--)
                {
                    if (pins[i] != null && pins[i].m_type == Minimap.PinType.Death)
                    {
                        latestDeath = pins[i];
                        break;
                    }
                }
            }

            foreach (Minimap.PinData pin in pins)
            {
                if (pin == null || pin.m_type != Minimap.PinType.Death)
                    continue;

                bool isPastOrCleared = pin != latestDeath || pin.m_checked;
                Color targetColor = isPastOrCleared ? PastDeathColor : Color.white;

                if (pin.m_iconElement != null && pin.m_iconElement.color != targetColor)
                    pin.m_iconElement.color = targetColor;

                if (pin.m_NamePinData != null && pin.m_NamePinData.PinNameText != null &&
                    pin.m_NamePinData.PinNameText.color != targetColor)
                {
                    pin.m_NamePinData.PinNameText.color = targetColor;
                }
            }
        }
    }

    internal static class PortalPinManager
    {
        private static readonly List<TeleportWorld> ActivePortals = new();
        private static readonly HashSet<Minimap.PinData> ManagedPins = new();

        public static void RegisterPortal(TeleportWorld portal)
        {
            if (portal != null && !ActivePortals.Contains(portal))
                ActivePortals.Add(portal);
            PortalPatches.NeedsSync = true;
        }

        public static void OnPortalDestroyed(TeleportWorld portal)
        {
            if (portal == null)
                return;

            Vector3 destroyedPos = portal.transform.position;
            ActivePortals.Remove(portal);
            RemovePinsNear(destroyedPos, Mathf.Max(4f, MapAndMarkersPlugin.PortalClusterRadius.Value));
            SyncActivePortals();
        }

        public static void SyncActivePortals()
        {
            Minimap minimap = Minimap.instance;
            if (minimap == null || Player.m_localPlayer == null || MinimapReflection.PinsField == null)
                return;

            ActivePortals.RemoveAll(p => p == null);
            if (ActivePortals.Count == 0)
                return;

            float clusterDist = Mathf.Max(1f, MapAndMarkersPlugin.PortalClusterRadius.Value);
            var visited = new bool[ActivePortals.Count];
            var clusters = new List<List<TeleportWorld>>();

            for (int i = 0; i < ActivePortals.Count; i++)
            {
                if (visited[i]) continue;
                var cluster = new List<TeleportWorld> { ActivePortals[i] };
                visited[i] = true;

                for (int c = 0; c < cluster.Count; c++)
                {
                    Vector3 anchor = cluster[c].transform.position;
                    for (int j = 0; j < ActivePortals.Count; j++)
                    {
                        if (!visited[j] && Utils.DistanceXZ(anchor, ActivePortals[j].transform.position) <= clusterDist)
                        {
                            visited[j] = true;
                            cluster.Add(ActivePortals[j]);
                        }
                    }
                }
                clusters.Add(cluster);
            }

            foreach (List<TeleportWorld> cluster in clusters)
            {
                Vector3 centroid = Vector3.zero;
                var tags = new List<string>();
                foreach (TeleportWorld p in cluster)
                {
                    centroid += p.transform.position;
                    string tag = (p.GetText() ?? string.Empty).Trim();
                    tags.Add(string.IsNullOrEmpty(tag) ? MapAndMarkersPlugin.UntaggedPortalLabel.Value : tag);
                }
                centroid /= cluster.Count;

                string label = BuildClusterLabel(tags);
                Minimap.PinData existing = FindMatchingClusterPin(minimap, cluster, centroid, clusterDist);
                if (existing != null && existing.m_name == label && Utils.DistanceXZ(existing.m_pos, centroid) <= 3f)
                {
                    ManagedPins.Add(existing);
                    continue;
                }

                foreach (TeleportWorld p in cluster)
                    RemovePinsNear(p.transform.position, clusterDist);

                Minimap.PinData added = minimap.AddPin(centroid, Minimap.PinType.Icon4, label, true, false);
                if (added != null)
                    ManagedPins.Add(added);
            }

            MinimapReflection.UpdateRequiredField?.SetValue(minimap, true);
        }

        private static string BuildClusterLabel(List<string> tags)
        {
            if (tags.Count == 1)
                return tags[0];

            int maxInline = Math.Max(1, MapAndMarkersPlugin.PortalMaxInlineLabels.Value);
            if (tags.Count <= maxInline)
                return string.Join(", ", tags);

            return string.Format(MapAndMarkersPlugin.PortalHubLabelFormat.Value, tags.Count);
        }

        private static Minimap.PinData FindMatchingClusterPin(Minimap minimap, List<TeleportWorld> cluster, Vector3 centroid, float clusterDist)
        {
            if (MinimapReflection.PinsField.GetValue(minimap) is not List<Minimap.PinData> pins)
                return null;

            Minimap.PinData match = null;
            int countInCluster = 0;

            foreach (Minimap.PinData pin in pins)
            {
                if (pin == null || pin.m_type != Minimap.PinType.Icon4)
                    continue;

                if (IsPinInCluster(pin, cluster, centroid, clusterDist))
                {
                    countInCluster++;
                    match = pin;
                }
            }

            return countInCluster == 1 ? match : null;
        }

        private static void RemovePinsNear(Vector3 pos, float radius)
        {
            Minimap minimap = Minimap.instance;
            if (minimap == null || MinimapReflection.PinsField == null)
                return;

            if (MinimapReflection.PinsField.GetValue(minimap) is not List<Minimap.PinData> pins)
                return;

            for (int i = pins.Count - 1; i >= 0; i--)
            {
                Minimap.PinData pin = pins[i];
                if (pin == null || pin.m_type != Minimap.PinType.Icon4)
                    continue;

                bool isManaged = ManagedPins.Contains(pin);
                float dist = Utils.DistanceXZ(pos, pin.m_pos);

                if ((isManaged && dist <= radius) || (!isManaged && dist <= 4f))
                {
                    ManagedPins.Remove(pin);
                    minimap.RemovePin(pin);
                }
            }
        }

        private static bool IsPinInCluster(Minimap.PinData pin, List<TeleportWorld> cluster, Vector3 centroid, float clusterDist)
        {
            if (Utils.DistanceXZ(pin.m_pos, centroid) <= clusterDist)
                return true;

            foreach (TeleportWorld p in cluster)
            {
                if (Utils.DistanceXZ(pin.m_pos, p.transform.position) <= 4f)
                    return true;
            }
            return false;
        }
    }

    internal static class PortalPatches
    {
        public static bool NeedsSync;

        [HarmonyPatch(typeof(TeleportWorld), "Awake")]
        [HarmonyPostfix]
        private static void AwakePostfix(TeleportWorld __instance)
        {
            if (MapAndMarkersPlugin.AutoPortalPinsEnabled.Value)
                PortalPinManager.RegisterPortal(__instance);
        }

        [HarmonyPatch(typeof(TeleportWorld), nameof(TeleportWorld.SetText))]
        [HarmonyPostfix]
        private static void SetTextPostfix()
        {
            if (MapAndMarkersPlugin.AutoPortalPinsEnabled.Value)
                NeedsSync = true;
        }

        [HarmonyPatch(typeof(TeleportWorld), "RPC_SetTag")]
        [HarmonyPostfix]
        private static void RPCSetTagPostfix()
        {
            if (MapAndMarkersPlugin.AutoPortalPinsEnabled.Value)
                NeedsSync = true;
        }

        [HarmonyPatch(typeof(WearNTear), nameof(WearNTear.Remove))]
        [HarmonyPrefix]
        private static void WearRemovePrefix(WearNTear __instance)
        {
            if (MapAndMarkersPlugin.AutoPortalPinsEnabled.Value && __instance != null && __instance.TryGetComponent(out TeleportWorld portal))
                PortalPinManager.OnPortalDestroyed(portal);
        }

        [HarmonyPatch(typeof(WearNTear), nameof(WearNTear.Destroy))]
        [HarmonyPrefix]
        private static void WearDestroyPrefix(WearNTear __instance)
        {
            if (MapAndMarkersPlugin.AutoPortalPinsEnabled.Value && __instance != null && __instance.TryGetComponent(out TeleportWorld portal))
                PortalPinManager.OnPortalDestroyed(portal);
        }
    }

    internal static class ShipPinManager
    {
        private static readonly Dictionary<Ship, Minimap.PinData> ActiveShipPins = new();

        public static void RegisterShip(Ship ship)
        {
            if (ship == null)
                return;

            if (!ActiveShipPins.ContainsKey(ship))
                ActiveShipPins[ship] = null;

            SyncShip(ship);
        }

        public static void OnShipDestroyed(Ship ship)
        {
            if (ship == null)
                return;

            Minimap minimap = Minimap.instance;
            if (minimap != null)
            {
                if (ActiveShipPins.TryGetValue(ship, out Minimap.PinData tracked) && tracked != null)
                    minimap.RemovePin(tracked);
                else
                    RemoveMatchingPinNear(ship.transform.position, GetShipLabel(ship), 15f);

                MinimapReflection.UpdateRequiredField?.SetValue(minimap, true);
            }

            ActiveShipPins.Remove(ship);
        }

        public static void SyncAllActiveShips()
        {
            if (Minimap.instance == null || Player.m_localPlayer == null)
                return;

            var keys = new List<Ship>(ActiveShipPins.Keys);
            foreach (Ship ship in keys)
            {
                if (ship == null)
                {
                    ActiveShipPins.Remove(ship);
                    continue;
                }
                SyncShip(ship);
            }
        }

        private static void SyncShip(Ship ship)
        {
            Minimap minimap = Minimap.instance;
            if (minimap == null || Player.m_localPlayer == null || ship == null)
                return;

            Vector3 pos = ship.transform.position;
            string label = GetShipLabel(ship);
            Minimap.PinType pinType = MapAndMarkersPlugin.ShipPinIcon.Value;
            float threshold = Math.Max(1f, MapAndMarkersPlugin.ShipUpdateDistanceThreshold.Value);

            ActiveShipPins.TryGetValue(ship, out Minimap.PinData existing);
            if (existing == null)
            {
                existing = FindExistingShipPin(minimap, pos, label, pinType, 25f);
                if (existing != null)
                    ActiveShipPins[ship] = existing;
            }

            if (existing != null)
            {
                if (Utils.DistanceXZ(existing.m_pos, pos) < threshold && existing.m_type == pinType)
                    return;
                minimap.RemovePin(existing);
            }

            Minimap.PinData created = minimap.AddPin(pos, pinType, label, true, false);
            ActiveShipPins[ship] = created;
            MinimapReflection.UpdateRequiredField?.SetValue(minimap, true);
        }

        private static string GetShipLabel(Ship ship)
        {
            Piece piece = ship.GetComponent<Piece>();
            if (piece != null && !string.IsNullOrEmpty(piece.m_name))
            {
                return Localization.instance != null ? Localization.instance.Localize(piece.m_name) : piece.m_name;
            }
            return "Ship";
        }

        private static Minimap.PinData FindExistingShipPin(Minimap minimap, Vector3 pos, string label, Minimap.PinType pinType, float radius)
        {
            if (MinimapReflection.PinsField?.GetValue(minimap) is not List<Minimap.PinData> pins)
                return null;

            Minimap.PinData best = null;
            float bestDist = radius;

            foreach (Minimap.PinData pin in pins)
            {
                if (pin == null || pin.m_type != pinType || !string.Equals(pin.m_name, label, StringComparison.Ordinal))
                    continue;

                float dist = Utils.DistanceXZ(pos, pin.m_pos);
                if (dist <= bestDist)
                {
                    bestDist = dist;
                    best = pin;
                }
            }

            return best;
        }

        private static void RemoveMatchingPinNear(Vector3 pos, string label, float radius)
        {
            Minimap minimap = Minimap.instance;
            if (minimap == null || MinimapReflection.PinsField?.GetValue(minimap) is not List<Minimap.PinData> pins)
                return;

            Minimap.PinType pinType = MapAndMarkersPlugin.ShipPinIcon.Value;
            for (int i = pins.Count - 1; i >= 0; i--)
            {
                Minimap.PinData pin = pins[i];
                if (pin != null && pin.m_type == pinType &&
                    string.Equals(pin.m_name, label, StringComparison.Ordinal) &&
                    Utils.DistanceXZ(pos, pin.m_pos) <= radius)
                {
                    minimap.RemovePin(pin);
                }
            }
        }
    }

    internal static class ShipPatches
    {
        [HarmonyPatch(typeof(Ship), "Awake")]
        [HarmonyPostfix]
        private static void AwakePostfix(Ship __instance)
        {
            if (MapAndMarkersPlugin.ShipPinsEnabled.Value)
                ShipPinManager.RegisterShip(__instance);
        }

        [HarmonyPatch(typeof(WearNTear), nameof(WearNTear.Remove))]
        [HarmonyPrefix]
        private static void WearRemovePrefix(WearNTear __instance)
        {
            if (MapAndMarkersPlugin.ShipPinsEnabled.Value && __instance != null && __instance.TryGetComponent(out Ship ship))
                ShipPinManager.OnShipDestroyed(ship);
        }

        [HarmonyPatch(typeof(WearNTear), nameof(WearNTear.Destroy))]
        [HarmonyPrefix]
        private static void WearDestroyPrefix(WearNTear __instance)
        {
            if (MapAndMarkersPlugin.ShipPinsEnabled.Value && __instance != null && __instance.TryGetComponent(out Ship ship))
                ShipPinManager.OnShipDestroyed(ship);
        }
    }
}
