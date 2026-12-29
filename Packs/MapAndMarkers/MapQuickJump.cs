using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MapAndMarkers
{
    internal static class MapQuickJumpManager
    {
        public struct JumpEntry
        {
            public string Label;
            public Vector3 WorldPos;
            public bool IsPlayer;
        }

        private static readonly List<JumpEntry> RecentLocations = new List<JumpEntry>();
        private static readonly FieldInfo MapOffsetField = AccessTools.Field(typeof(Minimap), "m_mapOffset");
        private static readonly FieldInfo LargeZoomField = AccessTools.Field(typeof(Minimap), "m_largeZoom");
        private static readonly FieldInfo TempPlayerInfoField = AccessTools.Field(typeof(Minimap), "m_tempPlayerInfo");
        private static readonly FieldInfo PlayerPinsField = AccessTools.Field(typeof(Minimap), "m_playerPins");
        private static readonly FieldInfo PinUpdateRequiredField = AccessTools.Field(typeof(Minimap), "m_pinUpdateRequired");
        private static readonly MethodInfo WorldToMapPointMethod = AccessTools.Method(typeof(Minimap), "WorldToMapPoint",
            new[] { typeof(Vector3), typeof(float).MakeByRefType(), typeof(float).MakeByRefType() });
        private static float _sampleTimer;

        private static bool IsValidWorldPos(Vector3 pos)
        {
            return !float.IsNaN(pos.x) && !float.IsNaN(pos.y) && !float.IsNaN(pos.z)
                && pos.y > -1000f && pos.y < 10000f;
        }

        internal static Vector3 ResolveLivePlayerPosition(ZNet.PlayerInfo info)
        {
            // Never read ZDOMan.GetZDO(info.m_characterID) for remote players: once a player teleports
            // outside our local ZDO interest zones, their cached ZDO freezes at the old portal while
            // info.m_position (synced globally via ZNet) is already at the destination.
            // Only prefer a live transform if the player is actively loaded nearby and agrees with info.m_position.
            if (info.m_publicPosition && info.m_characterID != ZDOID.None)
            {
                var loaded = Player.GetAllPlayers();
                for (int i = 0; i < loaded.Count; i++)
                {
                    Player p = loaded[i];
                    if (p == null || p.IsTeleporting() || p.GetZDOID() != info.m_characterID)
                        continue;
                    Vector3 live = p.transform.position;
                    if (IsValidWorldPos(live) && (live - info.m_position).sqrMagnitude <= 2500f)
                        return live;
                    break;
                }
            }
            return info.m_position;
        }

        internal static void SyncLivePlayerPins(Minimap minimap)
        {
            if (minimap == null || TempPlayerInfoField == null || PlayerPinsField == null)
                return;

            var infos = TempPlayerInfoField.GetValue(minimap) as List<ZNet.PlayerInfo>;
            var pins = PlayerPinsField.GetValue(minimap) as List<Minimap.PinData>;
            if (infos == null || pins == null || infos.Count == 0 || pins.Count == 0)
                return;

            int count = Mathf.Min(infos.Count, pins.Count);
            bool snappedAny = false;
            for (int i = 0; i < count; i++)
            {
                ZNet.PlayerInfo info = infos[i];
                Minimap.PinData pin = pins[i];
                if (pin == null || !info.m_publicPosition || info.m_characterID == ZDOID.None)
                    continue;

                Vector3 targetPos = info.m_position;
                if (!IsValidWorldPos(targetPos))
                    continue;

                // Vanilla UpdatePlayerPins moves pins at 200 m/s, causing long portal jumps to slowly slide
                // across the map for 15-30s. Snap directly to ZNet's authoritative info.m_position on >50m jumps.
                if ((targetPos - pin.m_pos).sqrMagnitude > 2500f)
                {
                    pin.m_pos = targetPos;
                    snappedAny = true;
                }
            }

            if (snappedAny && PinUpdateRequiredField != null)
                PinUpdateRequiredField.SetValue(minimap, true);
        }

        public static void TickRecord()
        {
            if (!MapAndMarkersPlugin.QuickJumpEnabled.Value)
                return;

            _sampleTimer += Time.unscaledDeltaTime;
            if (_sampleTimer < 5f)
                return;
            _sampleTimer = 0f;

            Player p = Player.m_localPlayer;
            if (p == null || p.IsDead() || p.InInterior() || p.IsTeleporting())
                return;

            RecordLocation(p.transform.position, null);
        }

        public static void RecordLocation(Vector3 worldPos, string customLabel)
        {
            if (!MapAndMarkersPlugin.QuickJumpEnabled.Value)
                return;

            float minDist = Mathf.Max(25f, MapAndMarkersPlugin.QuickJumpMinDistance.Value);
            for (int i = 0; i < RecentLocations.Count; i++)
            {
                Vector3 d = RecentLocations[i].WorldPos - worldPos;
                d.y = 0f;
                if (d.magnitude < minDist)
                {
                    // Move existing spot to the front (most recent)
                    var existing = RecentLocations[i];
                    existing.WorldPos = worldPos;
                    if (!string.IsNullOrEmpty(customLabel))
                        existing.Label = customLabel;
                    RecentLocations.RemoveAt(i);
                    RecentLocations.Insert(0, existing);
                    return;
                }
            }

            string label = customLabel;
            if (string.IsNullOrEmpty(label))
            {
                string biome = WorldGenerator.instance != null
                    ? WorldGenerator.instance.GetBiome(worldPos).ToString()
                    : "Wilderness";
                label = $"{biome} ({Mathf.RoundToInt(worldPos.x)}, {Mathf.RoundToInt(worldPos.z)})";
            }

            RecentLocations.Insert(0, new JumpEntry
            {
                Label = label,
                WorldPos = worldPos,
                IsPlayer = false
            });

            int max = Mathf.Clamp(MapAndMarkersPlugin.QuickJumpMaxRecent.Value, 2, 16);
            while (RecentLocations.Count > max)
                RecentLocations.RemoveAt(RecentLocations.Count - 1);
        }

        public static List<JumpEntry> GetPlayerEntries()
        {
            var list = new List<JumpEntry>();
            Player local = Player.m_localPlayer;
            if (local != null)
            {
                list.Add(new JumpEntry
                {
                    Label = $"Me ({local.GetPlayerName()})",
                    WorldPos = local.transform.position,
                    IsPlayer = true
                });
            }

            if (ZNet.instance != null)
            {
                var players = ZNet.instance.GetPlayerList();
                string myName = local != null ? local.GetPlayerName() : string.Empty;
                for (int i = 0; i < players.Count; i++)
                {
                    ZNet.PlayerInfo info = players[i];
                    if (!info.m_publicPosition)
                        continue;
                    if (!string.IsNullOrEmpty(myName) && string.Equals(info.m_name, myName, StringComparison.Ordinal))
                        continue;
                    list.Add(new JumpEntry
                    {
                        Label = info.m_name,
                        WorldPos = ResolveLivePlayerPosition(info),
                        IsPlayer = true
                    });
                }
            }
            return list;
        }

        public static IReadOnlyList<JumpEntry> GetRecentEntries() => RecentLocations;

        public static void CenterMapOn(Minimap minimap, Vector3 worldPos)
        {
            if (minimap == null || MapOffsetField == null || WorldToMapPointMethod == null)
                return;

            // Convert world position to minimap normalized offset (centered at 0,0)
            object[] args = new object[] { worldPos, 0f, 0f };
            WorldToMapPointMethod.Invoke(minimap, args);
            float mx = (float)args[1];
            float my = (float)args[2];
            MapOffsetField.SetValue(minimap, new Vector3(mx - 0.5f, my - 0.5f, 0f));

            // Keep zoom reasonable when jumping so the destination area is immediately legible
            if (LargeZoomField != null)
            {
                float zoom = (float)LargeZoomField.GetValue(minimap);
                if (zoom > 0.35f)
                    LargeZoomField.SetValue(minimap, 0.25f);
            }

            MinimapReflection.UpdateRequiredField?.SetValue(minimap, true);
        }
    }

    internal class MapQuickJumpUI : MonoBehaviour
    {
        private Minimap _minimap;
        private Button _toggleBtn;
        private TMP_Text _toggleLabel;
        private GameObject _drawer;
        private Transform _content;
        private bool _open;
        private float _refreshTimer;

        public void Initialize(Minimap minimap)
        {
            _minimap = minimap;
            if (minimap?.m_largeRoot == null)
                return;

            // Place cleanly below TextModeBtn (top-left of large map) with unified 210px width
            _toggleBtn = CreateBtn(minimap.m_largeRoot.transform, "QuickJumpToggle", 210f, 26f,
                new Color(0.11f, 0.10f, 0.09f, 0.92f), out _toggleLabel);
            var toggleOutline = _toggleBtn.gameObject.AddComponent<Outline>();
            toggleOutline.effectColor = new Color(0.72f, 0.58f, 0.30f, 0.65f);
            toggleOutline.effectDistance = new Vector2(1f, -1f);
            var trt = _toggleBtn.GetComponent<RectTransform>();
            trt.anchorMin = new Vector2(0f, 1f);
            trt.anchorMax = new Vector2(0f, 1f);
            trt.pivot = new Vector2(0f, 1f);
            trt.anchoredPosition = new Vector2(14f, -44f);
            _toggleLabel.text = "Jump: v";
            _toggleBtn.onClick.AddListener(ToggleDrawer);

            _drawer = new GameObject("QuickJumpDrawer", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            _drawer.transform.SetParent(minimap.m_largeRoot.transform, false);
            var drt = _drawer.GetComponent<RectTransform>();
            drt.anchorMin = new Vector2(0f, 1f);
            drt.anchorMax = new Vector2(0f, 1f);
            drt.pivot = new Vector2(0f, 1f);
            drt.anchoredPosition = new Vector2(14f, -74f);
            drt.sizeDelta = new Vector2(210f, 20f);

            var bg = _drawer.GetComponent<Image>();
            bg.color = new Color(0.09f, 0.08f, 0.07f, 0.92f);
            var drawerOutline = _drawer.AddComponent<Outline>();
            drawerOutline.effectColor = new Color(0.72f, 0.58f, 0.30f, 0.65f);
            drawerOutline.effectDistance = new Vector2(1f, -1f);

            var vlg = _drawer.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(6, 6, 5, 8);
            vlg.spacing = 2f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var fitter = _drawer.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _content = _drawer.transform;
            _drawer.SetActive(false);
        }

        private void Update()
        {
            if (!_open || _drawer == null || !_drawer.activeInHierarchy)
                return;
            _refreshTimer += Time.unscaledDeltaTime;
            if (_refreshTimer >= 1.5f)
            {
                _refreshTimer = 0f;
                RebuildList();
            }
        }

        private void ToggleDrawer()
        {
            _open = !_open;
            if (_drawer != null)
                _drawer.SetActive(_open);
            if (_toggleLabel != null)
                _toggleLabel.text = _open ? "Jump: ^" : "Jump: v";
            if (_open)
                RebuildList();
        }

        private void RebuildList()
        {
            if (_content == null)
                return;
            for (int i = _content.childCount - 1; i >= 0; i--)
                Destroy(_content.GetChild(i).gameObject);

            var players = MapQuickJumpManager.GetPlayerEntries();
            AddHeader("PLAYERS");
            for (int i = 0; i < players.Count; i++)
                AddJumpButton(players[i], new Color(0.16f, 0.24f, 0.30f, 0.95f));

            var recents = MapQuickJumpManager.GetRecentEntries();
            if (recents.Count > 0)
            {
                AddHeader("RECENT");
                for (int i = 0; i < recents.Count; i++)
                    AddJumpButton(recents[i], new Color(0.16f, 0.16f, 0.18f, 0.95f));
            }
        }

        private void AddHeader(string title)
        {
            var go = new GameObject($"Hdr_{title}", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            go.transform.SetParent(_content, false);
            var hrt = go.GetComponent<RectTransform>();
            hrt.sizeDelta = new Vector2(198f, 18f);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            if (_minimap?.m_biomeNameLarge != null)
                tmp.font = _minimap.m_biomeNameLarge.font;
            tmp.text = title;
            tmp.fontSize = 11f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = new Color(0.92f, 0.78f, 0.42f, 1f);
            tmp.alignment = TextAlignmentOptions.MidlineLeft;
            go.GetComponent<LayoutElement>().preferredHeight = 18f;
            go.GetComponent<LayoutElement>().minHeight = 18f;
        }

        private void AddJumpButton(MapQuickJumpManager.JumpEntry entry, Color color)
        {
            Button btn = CreateBtn(_content, $"Jump_{entry.Label}", 198f, 24f, color, out TMP_Text label);
            var le = btn.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 24f;
            le.minHeight = 24f;
            label.text = entry.Label;
            label.fontSize = 12f;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            Vector3 targetPos = entry.WorldPos;
            btn.onClick.AddListener(() => MapQuickJumpManager.CenterMapOn(_minimap, targetPos));
        }

        private Button CreateBtn(Transform parent, string name, float width, float height, Color bgColor, out TMP_Text label)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            go.GetComponent<RectTransform>().sizeDelta = new Vector2(width, height);
            go.GetComponent<Image>().color = bgColor;

            var btn = go.GetComponent<Button>();
            ColorBlock colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.22f, 1.22f, 1.22f, 1f);
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            btn.colors = colors;

            var txtGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtGo.transform.SetParent(go.transform, false);
            var rt = txtGo.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(6f, 0f);
            rt.offsetMax = new Vector2(-6f, 0f);

            label = txtGo.GetComponent<TextMeshProUGUI>();
            if (_minimap?.m_biomeNameLarge != null)
                label.font = _minimap.m_biomeNameLarge.font;
            label.fontSize = 13f;
            label.color = new Color(0.95f, 0.94f, 0.90f, 1f);
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            return btn;
        }
    }

    [HarmonyPatch(typeof(Minimap), "Start")]
    internal static class MapQuickJumpInitPatch
    {
        private static void Postfix(Minimap __instance)
        {
            if (!MapAndMarkersPlugin.QuickJumpEnabled.Value || __instance == null)
                return;
            if (__instance.GetComponent<MapQuickJumpUI>() == null)
                __instance.gameObject.AddComponent<MapQuickJumpUI>().Initialize(__instance);
        }
    }

    [HarmonyPatch(typeof(Player), "TeleportTo")]
    internal static class MapQuickJumpTeleportPatch
    {
        private static void Prefix(Player __instance, Vector3 pos)
        {
            if (__instance == Player.m_localPlayer)
            {
                MapQuickJumpManager.RecordLocation(__instance.transform.position, null);
                MapQuickJumpManager.RecordLocation(pos, null);
            }
        }
    }

    [HarmonyPatch(typeof(Minimap), "UpdatePlayerPins")]
    internal static class MapLivePlayerPinsPatch
    {
        private static void Postfix(Minimap __instance)
        {
            MapQuickJumpManager.SyncLivePlayerPins(__instance);
        }
    }
}
