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
        public const string PluginVersion = "1.0.27";

        // Map Text Toggle
        internal static ConfigEntry<bool> MapVisualsEnabled;
        internal static ConfigEntry<PinTextMode> TextMode;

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

        // Ship & Cart Pins
        internal static ConfigEntry<bool> ShipPinsEnabled;
        internal static ConfigEntry<Minimap.PinType> ShipPinIcon;
        internal static ConfigEntry<bool> CartPinsEnabled;
        internal static ConfigEntry<Minimap.PinType> CartPinIcon;
        internal static ConfigEntry<float> ShipUpdateDistanceThreshold;

        // Sight-Based Mapping
        internal static ConfigEntry<bool> LineOfSightMappingEnabled;
        internal static ConfigEntry<float> SightMappingMaxRange;
        internal static ConfigEntry<float> SightMappingFieldOfView;
        internal static ConfigEntry<int> SightMappingRayCount;

        // Quick Jump (Players & Recent Locations)
        internal static ConfigEntry<bool> QuickJumpEnabled;
        internal static ConfigEntry<int> QuickJumpMaxRecent;
        internal static ConfigEntry<float> QuickJumpMinDistance;

        // Portal Tag Dropdown (100% client-side, optional for players)
        internal static ConfigEntry<bool> PortalDropdownEnabled;
        internal static ConfigEntry<bool> PortalDropdownPreviewEnabled;

        private Harmony _harmony;
        private float _portalSyncTimer;
        private float _portalWorldPollTimer;
        private float _shipUpdateTimer;

        private void Awake()
        {
            // 1. Map Text Toggle
            MapVisualsEnabled = Config.Bind("1_MapVisuals", "Enabled", true, "Enable in-map marker text toggle button.");
            TextMode = Config.Bind("1_MapVisuals", "MarkerTextMode", PinTextMode.Vanilla, "Marker text mode: Vanilla, AlwaysShow, or AlwaysHide.");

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

            // 4. Ship & Cart Pins
            ShipPinsEnabled = Config.Bind("4_ShipPins", "Enabled", true, "Automatically pin ships on the map and update as you sail.");
            ShipPinIcon = Config.Bind("4_ShipPins", "ShipPinIcon", Minimap.PinType.Icon3, "Map pin icon type for ships.");
            CartPinsEnabled = Config.Bind("4_ShipPins", "CartPinsEnabled", true, "Automatically pin carts on the map and update live as you pull them.");
            CartPinIcon = Config.Bind("4_ShipPins", "CartPinIcon", Minimap.PinType.Icon3, "Map pin icon type for carts.");
            ShipUpdateDistanceThreshold = Config.Bind("4_ShipPins", "UpdateDistanceThreshold", 8f, "Minimum distance (m) a ship or cart moves before updating its pin.");

            // 5. Sight-Based Mapping
            LineOfSightMappingEnabled = Config.Bind("5_SightMapping", "Enabled", true, "Reveal map terrain and ocean as far as you can physically see in front of you (occluded by hills, cliffs, interiors, and fog/mist).");
            SightMappingMaxRange = Config.Bind("5_SightMapping", "MaxRange", 400f, "Maximum clear-weather line-of-sight mapping distance (m).");
            SightMappingFieldOfView = Config.Bind("5_SightMapping", "FieldOfView", 100f, "Horizontal field-of-view cone (degrees) in front of the camera that gets mapped.");
            SightMappingRayCount = Config.Bind("5_SightMapping", "RayCount", 15, "Number of sight rays sampled across the forward field-of-view cone.");

            // 6. Map Quick Jump
            QuickJumpEnabled = Config.Bind("6_MapQuickJump", "Enabled", true, "Add a compact Jump menu on the large map to center instantly on players or recent locations.");
            QuickJumpMaxRecent = Config.Bind("6_MapQuickJump", "MaxRecentLocations", 6, "Maximum number of recent locations remembered in the Jump menu.");
            QuickJumpMinDistance = Config.Bind("6_MapQuickJump", "MinLocationDistance", 150f, "Minimum distance (m) between distinct recent locations.");

            // 7. Portal Tag Dropdown
            PortalDropdownEnabled = Config.Bind("7_PortalDropdown", "Enabled", true, "Show a clickable dropdown of existing world portal tags when renaming a portal. 100% client-side (not required for other players).");
            PortalDropdownPreviewEnabled = Config.Bind("7_PortalDropdown", "ShowMapPreview", true, "Show a compact mini-map preview window beside the portal dropdown when hovering a destination tag (respects explored fog-of-war).");

            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll(typeof(MapVisualsPatches));
            _harmony.PatchAll(typeof(CrossDeathPatches));
            _harmony.PatchAll(typeof(PortalPatches));
            _harmony.PatchAll(typeof(ShipPatches));
            _harmony.PatchAll(typeof(SightMappingPatches));
            _harmony.PatchAll(typeof(MapQuickJumpInitPatch));
            _harmony.PatchAll(typeof(MapQuickJumpTeleportPatch));
            _harmony.PatchAll(typeof(MapLivePlayerPinsPatch));
            _harmony.PatchAll(typeof(PortalDropdownRequestTextPatch));
            _harmony.PatchAll(typeof(PortalDropdownHidePatch));

            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded.");
        }

        private void Update()
        {
            if (AutoPortalPinsEnabled.Value)
            {
                _portalWorldPollTimer += Time.unscaledDeltaTime;
                if (_portalWorldPollTimer >= 3.0f)
                {
                    _portalWorldPollTimer = 0f;
                    PortalPatches.NeedsSync = true;
                }

                if (PortalPatches.NeedsSync)
                {
                    _portalSyncTimer += Time.unscaledDeltaTime;
                    if (_portalSyncTimer >= 0.35f)
                    {
                        _portalSyncTimer = 0f;
                        PortalPatches.NeedsSync = false;
                        PortalPinManager.SyncActivePortals();
                    }
                }
            }

            if (ShipPinsEnabled.Value || CartPinsEnabled.Value)
            {
                _shipUpdateTimer += Time.unscaledDeltaTime;
                if (_shipUpdateTimer >= 1.5f)
                {
                    _shipUpdateTimer = 0f;
                    VehiclePinManager.SyncAllActiveVehicles();
                }
            }

            MapQuickJumpManager.TickRecord();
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
        public static readonly FieldInfo ShowNamesZoomField = AccessTools.Field(typeof(Minimap), "m_showNamesZoom");
    }

    internal class MapVisualsUI : MonoBehaviour
    {
        private Minimap _minimap;
        private float _vanillaShowNamesZoom = 0.25f;
        private TMP_Text _textModeLabel;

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

            var textModeBtn = CreateButton(minimap.m_largeRoot.transform, "TextModeBtn", 210f, 26f, new Color(0.11f, 0.10f, 0.09f, 0.92f), out _textModeLabel);
            var textModeOutline = textModeBtn.gameObject.AddComponent<Outline>();
            textModeOutline.effectColor = new Color(0.72f, 0.58f, 0.30f, 0.65f);
            textModeOutline.effectDistance = new Vector2(1f, -1f);
            var btnRt = textModeBtn.GetComponent<RectTransform>();
            btnRt.anchorMin = new Vector2(0f, 1f);
            btnRt.anchorMax = new Vector2(0f, 1f);
            btnRt.pivot = new Vector2(0f, 1f);
            btnRt.anchoredPosition = new Vector2(14f, -14f);
            textModeBtn.onClick.AddListener(CycleTextMode);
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

        internal void ApplyAllSettings() => ApplyTextMode();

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

        internal void RefreshUI()
        {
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
        private struct PortalEntry
        {
            public Vector3 Pos;
            public string Tag;
        }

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
            PortalPatches.NeedsSync = true;
        }

        public static void SyncActivePortals()
        {
            Minimap minimap = Minimap.instance;
            if (minimap == null || Player.m_localPlayer == null || MinimapReflection.PinsField == null)
                return;

            ActivePortals.RemoveAll(p => p == null);

            // Gather every portal in the entire world (including unloaded zones & portals placed by other players).
            var portalMap = new Dictionary<ZDOID, PortalEntry>();
            var portalsList = new List<PortalEntry>();

            if (ZDOMan.instance != null)
            {
                List<ZDO> zdos = ZDOMan.instance.GetPortalList();
                if (zdos != null)
                {
                    for (int i = 0; i < zdos.Count; i++)
                    {
                        ZDO zdo = zdos[i];
                        if (zdo == null || !zdo.IsValid())
                            continue;
                        string tag = (zdo.GetString(ZDOVars.s_tag, string.Empty) ?? string.Empty).Trim();
                        portalMap[zdo.m_uid] = new PortalEntry { Pos = zdo.GetPosition(), Tag = tag };
                    }
                }
            }

            // Overlay loaded TeleportWorld instances so immediate local tag edits reflect before ZDO sync.
            for (int i = 0; i < ActivePortals.Count; i++)
            {
                TeleportWorld p = ActivePortals[i];
                if (p == null) continue;
                string tag = (p.GetText() ?? string.Empty).Trim();
                ZNetView nv = p.GetComponent<ZNetView>();
                if (nv != null && nv.IsValid())
                    portalMap[nv.GetZDO().m_uid] = new PortalEntry { Pos = p.transform.position, Tag = tag };
                else
                    portalsList.Add(new PortalEntry { Pos = p.transform.position, Tag = tag });
            }

            foreach (var entry in portalMap.Values)
                portalsList.Add(entry);

            // Build clusters across all world portals.
            float clusterDist = Mathf.Max(1f, MapAndMarkersPlugin.PortalClusterRadius.Value);
            var visited = new bool[portalsList.Count];
            var clusters = new List<List<PortalEntry>>();

            for (int i = 0; i < portalsList.Count; i++)
            {
                if (visited[i]) continue;
                var cluster = new List<PortalEntry> { portalsList[i] };
                visited[i] = true;

                for (int c = 0; c < cluster.Count; c++)
                {
                    Vector3 anchor = cluster[c].Pos;
                    for (int j = 0; j < portalsList.Count; j++)
                    {
                        if (!visited[j] && Utils.DistanceXZ(anchor, portalsList[j].Pos) <= clusterDist)
                        {
                            visited[j] = true;
                            cluster.Add(portalsList[j]);
                        }
                    }
                }
                clusters.Add(cluster);
            }

            var pins = MinimapReflection.PinsField.GetValue(minimap) as List<Minimap.PinData>;
            var keptPins = new HashSet<Minimap.PinData>();
            bool changed = false;

            foreach (List<PortalEntry> cluster in clusters)
            {
                Vector3 centroid = Vector3.zero;
                var tags = new List<string>(cluster.Count);
                for (int i = 0; i < cluster.Count; i++)
                {
                    centroid += cluster[i].Pos;
                    string tag = cluster[i].Tag;
                    tags.Add(string.IsNullOrEmpty(tag) ? MapAndMarkersPlugin.UntaggedPortalLabel.Value : tag);
                }
                centroid /= cluster.Count;

                string label = BuildClusterLabel(tags);
                Minimap.PinData existing = FindMatchingClusterPin(pins, cluster, centroid, clusterDist);
                if (existing != null && existing.m_name == label && Utils.DistanceXZ(existing.m_pos, centroid) <= 3f)
                {
                    ManagedPins.Add(existing);
                    keptPins.Add(existing);
                    continue;
                }

                for (int i = 0; i < cluster.Count; i++)
                    RemovePinsNear(cluster[i].Pos, clusterDist);
                RemovePinsNear(centroid, clusterDist);

                // save: false prevents stale zombie pins from persisting in the map file across sessions.
                Minimap.PinData added = minimap.AddPin(centroid, Minimap.PinType.Icon4, label, false, false);
                if (added != null)
                {
                    ManagedPins.Add(added);
                    keptPins.Add(added);
                    changed = true;
                }
            }

            // Remove any managed pin whose portal/cluster no longer exists anywhere in the world.
            if (ManagedPins.Count > 0)
            {
                var toRemove = new List<Minimap.PinData>();
                foreach (Minimap.PinData pin in ManagedPins)
                {
                    if (!keptPins.Contains(pin))
                        toRemove.Add(pin);
                }
                for (int i = 0; i < toRemove.Count; i++)
                {
                    Minimap.PinData dead = toRemove[i];
                    ManagedPins.Remove(dead);
                    if (dead != null && pins != null && pins.Contains(dead))
                    {
                        minimap.RemovePin(dead);
                        changed = true;
                    }
                }
            }

            if (changed)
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

        private static Minimap.PinData FindMatchingClusterPin(List<Minimap.PinData> pins, List<PortalEntry> cluster, Vector3 centroid, float clusterDist)
        {
            if (pins == null)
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

        private static bool IsPinInCluster(Minimap.PinData pin, List<PortalEntry> cluster, Vector3 centroid, float clusterDist)
        {
            if (Utils.DistanceXZ(pin.m_pos, centroid) <= clusterDist)
                return true;

            for (int i = 0; i < cluster.Count; i++)
            {
                if (Utils.DistanceXZ(pin.m_pos, cluster[i].Pos) <= 4f)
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

    internal static class VehiclePinManager
    {
        private sealed class TrackedVehicle
        {
            public MonoBehaviour Vehicle;
            public ZDOID ZdoId;
            public bool IsCart;
            public Minimap.PinData Pin;
        }

        private static readonly Dictionary<MonoBehaviour, TrackedVehicle> ActiveVehiclePins = new();
        private static readonly Dictionary<ZDOID, TrackedVehicle> TrackedByZdoId = new();

        public static void RegisterVehicle(MonoBehaviour vehicle, bool isCart)
        {
            if (vehicle == null)
                return;

            ZNetView nv = vehicle.GetComponent<ZNetView>();
            ZDOID uid = (nv != null && nv.IsValid()) ? nv.GetZDO().m_uid : ZDOID.None;

            if (!ActiveVehiclePins.TryGetValue(vehicle, out TrackedVehicle entry))
            {
                entry = new TrackedVehicle { Vehicle = vehicle, ZdoId = uid, IsCart = isCart, Pin = null };
                ActiveVehiclePins[vehicle] = entry;
            }
            else if (entry.ZdoId.IsNone() && !uid.IsNone())
            {
                entry.ZdoId = uid;
            }

            if (!uid.IsNone())
                TrackedByZdoId[uid] = entry;

            SyncVehicle(vehicle, entry);
        }

        public static void OnVehicleDestroyed(MonoBehaviour vehicle, bool isCart)
        {
            if (vehicle == null)
                return;

            Minimap minimap = Minimap.instance;
            if (ActiveVehiclePins.TryGetValue(vehicle, out TrackedVehicle tracked))
            {
                if (minimap != null)
                {
                    if (tracked.Pin != null)
                        minimap.RemovePin(tracked.Pin);
                    RemoveMatchingPinNear(vehicle.transform.position, GetVehicleLabel(vehicle, isCart), GetPinType(isCart), 20f, keepPin: null);
                    MinimapReflection.UpdateRequiredField?.SetValue(minimap, true);
                }
                if (!tracked.ZdoId.IsNone())
                    TrackedByZdoId.Remove(tracked.ZdoId);
                ActiveVehiclePins.Remove(vehicle);
                return;
            }

            if (minimap != null)
            {
                RemoveMatchingPinNear(vehicle.transform.position, GetVehicleLabel(vehicle, isCart), GetPinType(isCart), 20f, keepPin: null);
                MinimapReflection.UpdateRequiredField?.SetValue(minimap, true);
            }
        }

        public static void OnZdoDestroyed(ZDO zdo)
        {
            if (zdo == null || Minimap.instance == null)
                return;

            if (TrackedByZdoId.TryGetValue(zdo.m_uid, out TrackedVehicle tracked))
            {
                if (tracked.Pin != null)
                    Minimap.instance.RemovePin(tracked.Pin);
                string label = tracked.Vehicle != null ? GetVehicleLabel(tracked.Vehicle, tracked.IsCart) : (tracked.IsCart ? "Cart" : "Ship");
                RemoveMatchingPinNear(zdo.GetPosition(), label, GetPinType(tracked.IsCart), 20f, keepPin: null);
                MinimapReflection.UpdateRequiredField?.SetValue(Minimap.instance, true);
                TrackedByZdoId.Remove(zdo.m_uid);
                if (tracked.Vehicle != null)
                    ActiveVehiclePins.Remove(tracked.Vehicle);
                return;
            }
        }

        public static void SyncAllActiveVehicles()
        {
            if (Minimap.instance == null || Player.m_localPlayer == null)
                return;

            var keys = new List<MonoBehaviour>(ActiveVehiclePins.Keys);
            foreach (MonoBehaviour vehicle in keys)
            {
                if (vehicle == null)
                {
                    // Unloaded (zone out of range) — stop tracking MonoBehaviour, keep ZDOID -> Pin mapping so remote destruction still cleans it up!
                    ActiveVehiclePins.Remove(vehicle);
                    continue;
                }
                TrackedVehicle entry = ActiveVehiclePins[vehicle];
                if ((entry.IsCart && !MapAndMarkersPlugin.CartPinsEnabled.Value) ||
                    (!entry.IsCart && !MapAndMarkersPlugin.ShipPinsEnabled.Value))
                    continue;

                SyncVehicle(vehicle, entry);
            }
        }

        private static Minimap.PinType GetPinType(bool isCart)
        {
            return isCart ? MapAndMarkersPlugin.CartPinIcon.Value : MapAndMarkersPlugin.ShipPinIcon.Value;
        }

        private static void SyncVehicle(MonoBehaviour vehicle, TrackedVehicle entry)
        {
            Minimap minimap = Minimap.instance;
            if (minimap == null || Player.m_localPlayer == null || vehicle == null)
                return;

            if (entry.ZdoId.IsNone())
            {
                ZNetView nv = vehicle.GetComponent<ZNetView>();
                if (nv != null && nv.IsValid())
                {
                    entry.ZdoId = nv.GetZDO().m_uid;
                    TrackedByZdoId[entry.ZdoId] = entry;
                }
            }

            Vector3 pos = vehicle.transform.position;
            string label = GetVehicleLabel(vehicle, entry.IsCart);
            Minimap.PinType pinType = GetPinType(entry.IsCart);
            float threshold = Math.Max(1f, MapAndMarkersPlugin.ShipUpdateDistanceThreshold.Value);
            var pins = MinimapReflection.PinsField?.GetValue(minimap) as List<Minimap.PinData>;

            if (entry.Pin != null && pins != null && !pins.Contains(entry.Pin))
                entry.Pin = null;

            if (entry.Pin == null)
                entry.Pin = FindExistingVehiclePin(minimap, pos, label, pinType, 60f);

            if (entry.Pin != null)
            {
                if (entry.Pin.m_type != pinType)
                {
                    minimap.RemovePin(entry.Pin);
                    entry.Pin = null;
                }
                else if (Utils.DistanceXZ(entry.Pin.m_pos, pos) >= threshold)
                {
                    // Update pin position in-place so moving boats/carts never leave stale pins behind
                    entry.Pin.m_pos = pos;
                    RemoveMatchingPinNear(pos, label, pinType, 30f, keepPin: entry.Pin);
                    MinimapReflection.UpdateRequiredField?.SetValue(minimap, true);
                    return;
                }
                else
                {
                    return;
                }
            }

            entry.Pin = minimap.AddPin(pos, pinType, label, true, false);
            RemoveMatchingPinNear(pos, label, pinType, 30f, keepPin: entry.Pin);
            MinimapReflection.UpdateRequiredField?.SetValue(minimap, true);
        }

        private static string GetVehicleLabel(MonoBehaviour vehicle, bool isCart)
        {
            Piece piece = vehicle.GetComponent<Piece>();
            if (piece != null && !string.IsNullOrEmpty(piece.m_name))
                return Localization.instance != null ? Localization.instance.Localize(piece.m_name) : piece.m_name;

            return isCart ? "Cart" : "Ship";
        }

        private static Minimap.PinData FindExistingVehiclePin(Minimap minimap, Vector3 pos, string label, Minimap.PinType pinType, float radius)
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

        private static void RemoveMatchingPinNear(Vector3 pos, string label, Minimap.PinType pinType, float radius, Minimap.PinData keepPin)
        {
            Minimap minimap = Minimap.instance;
            if (minimap == null || MinimapReflection.PinsField?.GetValue(minimap) is not List<Minimap.PinData> pins)
                return;

            for (int i = pins.Count - 1; i >= 0; i--)
            {
                Minimap.PinData pin = pins[i];
                if (pin != null && pin != keepPin && pin.m_type == pinType &&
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
        private static void ShipAwakePostfix(Ship __instance)
        {
            if (MapAndMarkersPlugin.ShipPinsEnabled.Value)
                VehiclePinManager.RegisterVehicle(__instance, isCart: false);
        }

        [HarmonyPatch(typeof(Vagon), "Awake")]
        [HarmonyPostfix]
        private static void CartAwakePostfix(Vagon __instance)
        {
            if (MapAndMarkersPlugin.CartPinsEnabled.Value)
                VehiclePinManager.RegisterVehicle(__instance, isCart: true);
        }

        [HarmonyPatch(typeof(ZDOMan), "HandleDestroyedZDO")]
        [HarmonyPrefix]
        private static void HandleDestroyedZdoPrefix(ZDOMan __instance, ZDOID uid)
        {
            if (__instance == null || (Game.instance != null && Game.instance.IsShuttingDown()))
                return;
            ZDO zdo = __instance.GetZDO(uid);
            if (zdo != null)
                VehiclePinManager.OnZdoDestroyed(zdo);
        }

        [HarmonyPatch(typeof(WearNTear), nameof(WearNTear.Remove))]
        [HarmonyPrefix]
        private static void WearRemovePrefix(WearNTear __instance)
        {
            HandleVehicleCleanup(__instance != null ? __instance.gameObject : null);
        }

        [HarmonyPatch(typeof(WearNTear), nameof(WearNTear.Destroy))]
        [HarmonyPrefix]
        private static void WearDestroyPrefix(WearNTear __instance)
        {
            HandleVehicleCleanup(__instance != null ? __instance.gameObject : null);
        }

        [HarmonyPatch(typeof(ZNetScene), nameof(ZNetScene.Destroy))]
        [HarmonyPrefix]
        private static void ZNetSceneDestroyPrefix(GameObject go)
        {
            HandleVehicleCleanup(go);
        }

        private static void HandleVehicleCleanup(GameObject go)
        {
            if (go == null) return;
            if (MapAndMarkersPlugin.ShipPinsEnabled.Value && go.TryGetComponent(out Ship ship))
                VehiclePinManager.OnVehicleDestroyed(ship, isCart: false);
            if (MapAndMarkersPlugin.CartPinsEnabled.Value && go.TryGetComponent(out Vagon cart))
                VehiclePinManager.OnVehicleDestroyed(cart, isCart: true);
        }
    }

    internal static class SightMappingPatches
    {
        private static readonly MethodInfo ExploreMethod = AccessTools.Method(typeof(Minimap), "Explore", new[] { typeof(Vector3), typeof(float) });
        private static float _nextSweepTime;
        private static int _blockLayerMask = -1;

        [HarmonyPatch(typeof(Minimap), "UpdateExplore")]
        [HarmonyPostfix]
        private static void UpdateExplorePostfix(Minimap __instance, Player player)
        {
            if (!MapAndMarkersPlugin.LineOfSightMappingEnabled.Value ||
                __instance == null ||
                player == null ||
                player.IsDead() ||
                player.IsTeleporting() ||
                ExploreMethod == null ||
                WorldGenerator.instance == null)
            {
                return;
            }

            // Do not x-ray map the surface while inside elevated crypts/caves/dungeons
            if (player.transform.position.y > 3000f)
                return;

            float now = Time.realtimeSinceStartup;
            if (now < _nextSweepTime)
                return;
            _nextSweepTime = now + 0.25f;

            if (_blockLayerMask < 0)
                _blockLayerMask = LayerMask.GetMask("terrain", "static_solid");

            float maxRange = Mathf.Clamp(MapAndMarkersPlugin.SightMappingMaxRange.Value, 60f, 800f);
            maxRange = ApplyWeatherAndBiomeSightLimit(player, maxRange);

            Vector3 eyePos = player.transform.position + Vector3.up * 1.8f;
            Camera cam = Utils.GetMainCamera();
            Vector3 fwd = cam != null ? cam.transform.forward : player.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f)
            {
                fwd = player.transform.forward;
                fwd.y = 0f;
            }
            if (fwd.sqrMagnitude < 0.001f)
                fwd = Vector3.forward;
            fwd.Normalize();

            float baseAngle = Mathf.Atan2(fwd.z, fwd.x);
            float halfFovRad = Mathf.Clamp(MapAndMarkersPlugin.SightMappingFieldOfView.Value, 20f, 180f) * 0.5f * Mathf.Deg2Rad;
            int rays = Mathf.Clamp(MapAndMarkersPlugin.SightMappingRayCount.Value, 5, 45);
            const float step = 25f;
            const float revealRadius = 34f;
            const float waterLevel = 30f;

            object[] args = new object[2];
            for (int i = 0; i < rays; i++)
            {
                float t = rays == 1 ? 0.5f : i / (float)(rays - 1);
                float angle = baseAngle + Mathf.Lerp(-halfFovRad, halfFovRad, t);
                Vector3 dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));

                float rayMax = maxRange;
                if (_blockLayerMask != 0 &&
                    Physics.Raycast(eyePos, dir, out RaycastHit hit, Mathf.Min(80f, maxRange), _blockLayerMask, QueryTriggerInteraction.Ignore) &&
                    hit.collider.GetComponentInParent<Ship>() == null)
                {
                    rayMax = Mathf.Min(rayMax, hit.distance + 12f);
                }

                float maxElevAngle = -Mathf.PI * 0.5f;
                for (float d = 50f; d <= rayMax; d += step)
                {
                    float wx = eyePos.x + dir.x * d;
                    float wz = eyePos.z + dir.z * d;
                    float terrainY = WorldGenerator.instance.GetHeight(wx, wz);
                    float surfaceY = Mathf.Max(terrainY, waterLevel);
                    float elevAngle = Mathf.Atan2(surfaceY - eyePos.y, d);

                    if (elevAngle >= maxElevAngle - 0.015f)
                    {
                        args[0] = new Vector3(wx, surfaceY, wz);
                        args[1] = revealRadius;
                        ExploreMethod.Invoke(__instance, args);
                        if (elevAngle > maxElevAngle)
                            maxElevAngle = elevAngle;
                    }
                }
            }
        }

        private static float ApplyWeatherAndBiomeSightLimit(Player player, float maxRange)
        {
            if (player.GetCurrentBiome() == Heightmap.Biome.Mistlands && player.transform.position.y < 80f)
                return Mathf.Min(maxRange, 100f);

            if (EnvMan.instance == null)
                return maxRange;

            EnvSetup env = EnvMan.instance.GetCurrentEnvironment();
            string envName = env != null ? (env.m_name ?? string.Empty) : string.Empty;
            if (envName.IndexOf("Fog", StringComparison.OrdinalIgnoreCase) >= 0 ||
                envName.IndexOf("Misty", StringComparison.OrdinalIgnoreCase) >= 0 ||
                envName.IndexOf("SnowStorm", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return Mathf.Min(maxRange, 150f);
            }

            if (envName.IndexOf("Storm", StringComparison.OrdinalIgnoreCase) >= 0 ||
                envName.IndexOf("Rain", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return Mathf.Min(maxRange, 250f);
            }

            return maxRange;
        }
    }
}
