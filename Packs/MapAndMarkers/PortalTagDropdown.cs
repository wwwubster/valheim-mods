using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MapAndMarkers
{
    internal static class PortalTagDropdownManager
    {
        public struct PortalTagEntry
        {
            public string Tag;
            public int Count;
            public Vector3 PreviewPos;
            public bool HasPreviewPos;
        }

        private static readonly int TagHash = "tag".GetStableHashCode();

        public static List<PortalTagEntry> CollectPortalTags(Vector3 currentPortalPos, bool hasCurrentPos)
        {
            var groups = new Dictionary<string, List<Vector3>>(StringComparer.Ordinal);
            if (ZDOMan.instance != null)
            {
                List<ZDO> zdos = ZDOMan.instance.GetPortalList();
                if (zdos != null)
                {
                    for (int i = 0; i < zdos.Count; i++)
                    {
                        ZDO zdo = zdos[i];
                        if (zdo == null) continue;
                        string tag = zdo.GetString(TagHash, string.Empty);
                        if (string.IsNullOrEmpty(tag)) continue;

                        if (!groups.TryGetValue(tag, out var positions))
                        {
                            positions = new List<Vector3>(2);
                            groups[tag] = positions;
                        }
                        positions.Add(zdo.GetPosition());
                    }
                }
            }

            // Overlay loaded TeleportWorld instances so newly placed or renamed portals appear immediately.
            foreach (var tw in UnityEngine.Object.FindObjectsByType<TeleportWorld>(FindObjectsSortMode.None))
            {
                if (tw == null) continue;
                string tag = tw.GetText();
                if (string.IsNullOrEmpty(tag)) continue;
                Vector3 pos = tw.transform.position;
                if (!groups.TryGetValue(tag, out var positions))
                {
                    positions = new List<Vector3>(2);
                    groups[tag] = positions;
                }
                bool alreadyListed = false;
                for (int i = 0; i < positions.Count; i++)
                {
                    if ((positions[i] - pos).sqrMagnitude < 4f) { alreadyListed = true; break; }
                }
                if (!alreadyListed)
                    positions.Add(pos);
            }

            var list = new List<PortalTagEntry>(groups.Count);
            foreach (var kv in groups)
            {
                Vector3 bestPos = kv.Value[0];
                bool hasPos = kv.Value.Count > 0;
                if (hasCurrentPos && kv.Value.Count > 1)
                {
                    // Pick the portal farthest from the one we're currently editing so preview shows the OTHER end.
                    float bestDistSq = -1f;
                    for (int i = 0; i < kv.Value.Count; i++)
                    {
                        float dSq = (kv.Value[i] - currentPortalPos).sqrMagnitude;
                        if (dSq > bestDistSq)
                        {
                            bestDistSq = dSq;
                            bestPos = kv.Value[i];
                        }
                    }
                }

                list.Add(new PortalTagEntry
                {
                    Tag = kv.Key,
                    Count = kv.Value.Count,
                    PreviewPos = bestPos,
                    HasPreviewPos = hasPos
                });
            }

            // Unpaired portals (count == 1) first so open destinations are immediately reachable.
            list.Sort((a, b) =>
            {
                bool aOpen = a.Count == 1;
                bool bOpen = b.Count == 1;
                if (aOpen != bOpen) return aOpen ? -1 : 1;
                return string.Compare(a.Tag, b.Tag, StringComparison.OrdinalIgnoreCase);
            });
            return list;
        }
    }

    internal class PortalRowHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public Action OnEnter;
        public Action OnExit;

        public void OnPointerEnter(PointerEventData eventData) => OnEnter?.Invoke();
        public void OnPointerExit(PointerEventData eventData) => OnExit?.Invoke();
    }

    internal class PortalTagDropdownUI : MonoBehaviour
    {
        private static PortalTagDropdownUI _instance;
        private TextInput _owner;
        private GameObject _panel;
        private RectTransform _content;
        private TMP_FontAsset _font;

        // Compact mini-map preview panel (shows where the hovered portal sits on the explored world map)
        private GameObject _previewPanel;
        private RawImage _previewMapImg;
        private RawImage _previewFogImg;
        private TMP_Text _previewLabel;

        private static readonly FieldInfo FogTexField = AccessTools.Field(typeof(Minimap), "m_fogTexture");
        private static readonly FieldInfo MapTexField = AccessTools.Field(typeof(Minimap), "m_mapTexture");
        private static readonly MethodInfo WorldToMapPointMethod = AccessTools.Method(typeof(Minimap), "WorldToMapPoint",
            new[] { typeof(Vector3), typeof(float).MakeByRefType(), typeof(float).MakeByRefType() });

        private const float PanelWidth = 300f;
        private const float RowHeight = 26f;
        private const float RowSpacing = 2f;
        private const float MaxScrollHeight = 200f;
        private const float PreviewSize = 148f;
        private const float PreviewUvSpan = 0.035f;

        public static void ShowForPortal(TextInput input, TeleportWorld portal)
        {
            if (input == null || input.m_panel == null || !MapAndMarkersPlugin.PortalDropdownEnabled.Value)
                return;

            if (_instance == null || _instance._owner != input)
            {
                var existing = input.GetComponent<PortalTagDropdownUI>();
                if (existing == null)
                    existing = input.gameObject.AddComponent<PortalTagDropdownUI>();
                existing.Initialize(input);
                _instance = existing;
            }

            string currentTag = portal != null ? portal.GetText() : string.Empty;
            Vector3 currentPos = portal != null ? portal.transform.position : Vector3.zero;
            _instance.RebuildAndShow(currentTag, currentPos, portal != null);
        }

        public static void HideDropdown()
        {
            if (_instance?._previewPanel != null && _instance._previewPanel.activeSelf)
                _instance._previewPanel.SetActive(false);
            if (_instance?._panel != null && _instance._panel.activeSelf)
                _instance._panel.SetActive(false);
        }

        private void Initialize(TextInput input)
        {
            _owner = input;
            if (_panel != null)
                return;

            if (input.m_topic != null)
                _font = input.m_topic.font;

            RectTransform inputPanelRt = input.m_panel.GetComponent<RectTransform>();
            float width = inputPanelRt != null && inputPanelRt.rect.width >= 200f
                ? Mathf.Min(inputPanelRt.rect.width, 380f)
                : PanelWidth;

            _panel = new GameObject("PortalTagDropdown", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            _panel.transform.SetParent(input.m_panel.transform, false);

            var prt = _panel.GetComponent<RectTransform>();
            prt.anchorMin = new Vector2(0.5f, 0f);
            prt.anchorMax = new Vector2(0.5f, 0f);
            prt.pivot = new Vector2(0.5f, 1f);
            prt.anchoredPosition = new Vector2(0f, -6f);
            prt.sizeDelta = new Vector2(width, 40f);

            var bg = _panel.GetComponent<Image>();
            bg.color = new Color(0.09f, 0.08f, 0.07f, 0.94f);

            var outline = _panel.GetComponent<Outline>();
            outline.effectColor = new Color(0.72f, 0.58f, 0.30f, 0.75f);
            outline.effectDistance = new Vector2(1f, -1f);

            var vlg = _panel.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(6, 6, 6, 6);
            vlg.spacing = 4f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var fitter = _panel.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Content container placed directly inside _panel so RectMask2D can never clip rows to 0px on frame 0
            var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(_panel.transform, false);
            _content = contentGo.GetComponent<RectTransform>();

            var cvlg = contentGo.GetComponent<VerticalLayoutGroup>();
            cvlg.spacing = RowSpacing;
            cvlg.childControlWidth = true;
            cvlg.childControlHeight = true;
            cvlg.childForceExpandWidth = true;
            cvlg.childForceExpandHeight = false;

            var cfitter = contentGo.GetComponent<ContentSizeFitter>();
            cfitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            cfitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Mini-map preview card positioned immediately to the right of the dropdown
            BuildPreviewPanel(input.m_panel.transform, width);

            _panel.SetActive(false);
        }

        private void BuildPreviewPanel(Transform parent, float dropdownWidth)
        {
            _previewPanel = new GameObject("PortalMapPreview", typeof(RectTransform), typeof(Image), typeof(Outline));
            _previewPanel.transform.SetParent(parent, false);
            var rt = _previewPanel.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(dropdownWidth * 0.5f + 8f, -6f);
            rt.sizeDelta = new Vector2(PreviewSize + 10f, PreviewSize + 28f);

            var bg = _previewPanel.GetComponent<Image>();
            bg.color = new Color(0.09f, 0.08f, 0.07f, 0.94f);
            bg.raycastTarget = false;

            var rim = _previewPanel.GetComponent<Outline>();
            rim.effectColor = new Color(0.72f, 0.58f, 0.30f, 0.75f);
            rim.effectDistance = new Vector2(1f, -1f);

            // Base map RawImage
            var mapGo = new GameObject("MapTex", typeof(RectTransform), typeof(RawImage));
            mapGo.transform.SetParent(_previewPanel.transform, false);
            var mrt = mapGo.GetComponent<RectTransform>();
            mrt.anchorMin = new Vector2(0.5f, 1f);
            mrt.anchorMax = new Vector2(0.5f, 1f);
            mrt.pivot = new Vector2(0.5f, 1f);
            mrt.anchoredPosition = new Vector2(0f, -5f);
            mrt.sizeDelta = new Vector2(PreviewSize, PreviewSize);
            _previewMapImg = mapGo.GetComponent<RawImage>();
            _previewMapImg.raycastTarget = false;

            // Fog overlay RawImage (preserves unexplored fog-of-war — zero spoilers)
            var fogGo = new GameObject("FogTex", typeof(RectTransform), typeof(RawImage));
            fogGo.transform.SetParent(mapGo.transform, false);
            var frt = fogGo.GetComponent<RectTransform>();
            frt.anchorMin = Vector2.zero;
            frt.anchorMax = Vector2.one;
            frt.offsetMin = Vector2.zero;
            frt.offsetMax = Vector2.zero;
            _previewFogImg = fogGo.GetComponent<RawImage>();
            _previewFogImg.raycastTarget = false;

            // Center dot marker showing exact portal position
            var dotGo = new GameObject("PortalDot", typeof(RectTransform), typeof(Image), typeof(Outline));
            dotGo.transform.SetParent(mapGo.transform, false);
            var drt = dotGo.GetComponent<RectTransform>();
            drt.anchorMin = new Vector2(0.5f, 0.5f);
            drt.anchorMax = new Vector2(0.5f, 0.5f);
            drt.pivot = new Vector2(0.5f, 0.5f);
            drt.sizeDelta = new Vector2(8f, 8f);
            drt.anchoredPosition = Vector2.zero;
            var dotImg = dotGo.GetComponent<Image>();
            dotImg.color = new Color(1f, 0.72f, 0.18f, 1f);
            dotImg.raycastTarget = false;
            var dotRim = dotGo.GetComponent<Outline>();
            dotRim.effectColor = new Color(0f, 0f, 0f, 0.9f);
            dotRim.effectDistance = new Vector2(1f, -1f);

            // Compact biome caption below map
            var lblGo = new GameObject("BiomeLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
            lblGo.transform.SetParent(_previewPanel.transform, false);
            var lrt = lblGo.GetComponent<RectTransform>();
            lrt.anchorMin = new Vector2(0f, 0f);
            lrt.anchorMax = new Vector2(1f, 0f);
            lrt.pivot = new Vector2(0.5f, 0f);
            lrt.offsetMin = new Vector2(4f, 3f);
            lrt.offsetMax = new Vector2(-4f, 21f);
            _previewLabel = lblGo.GetComponent<TextMeshProUGUI>();
            if (_font != null) _previewLabel.font = _font;
            _previewLabel.fontSize = 12f;
            _previewLabel.color = new Color(0.95f, 0.92f, 0.84f, 1f);
            _previewLabel.alignment = TextAlignmentOptions.Center;
            _previewLabel.textWrappingMode = TextWrappingModes.NoWrap;
            _previewLabel.overflowMode = TextOverflowModes.Ellipsis;
            _previewLabel.raycastTarget = false;

            _previewPanel.SetActive(false);
        }

        private void ShowPreview(PortalTagDropdownManager.PortalTagEntry entry)
        {
            if (_previewPanel == null || !MapAndMarkersPlugin.PortalDropdownPreviewEnabled.Value ||
                !entry.HasPreviewPos || Minimap.instance == null || WorldToMapPointMethod == null)
            {
                if (_previewPanel != null) _previewPanel.SetActive(false);
                return;
            }

            Texture mapTex = (MapTexField?.GetValue(Minimap.instance) as Texture)
                ?? (Minimap.instance.m_mapImageSmall != null ? Minimap.instance.m_mapImageSmall.texture : null);
            if (mapTex == null)
            {
                _previewPanel.SetActive(false);
                return;
            }

            object[] args = new object[] { entry.PreviewPos, 0f, 0f };
            WorldToMapPointMethod.Invoke(Minimap.instance, args);
            float mx = (float)args[1];
            float my = (float)args[2];

            float half = PreviewUvSpan * 0.5f;
            float rx = Mathf.Clamp(mx - half, 0f, 1f - PreviewUvSpan);
            float ry = Mathf.Clamp(my - half, 0f, 1f - PreviewUvSpan);
            Rect uv = new Rect(rx, ry, PreviewUvSpan, PreviewUvSpan);

            // Use Valheim's real rendered minimap material (combines biome, height, forest, and fog-of-war shaders).
            RawImage smallMap = Minimap.instance.m_mapImageSmall;
            if (smallMap != null && smallMap.material != null)
            {
                _previewMapImg.texture = smallMap.texture;
                _previewMapImg.material = smallMap.material;
                _previewMapImg.color = Color.white;
                _previewMapImg.uvRect = uv;
                _previewFogImg.gameObject.SetActive(false);
            }
            else
            {
                _previewMapImg.texture = mapTex;
                _previewMapImg.uvRect = uv;
                Texture fogTex = FogTexField?.GetValue(Minimap.instance) as Texture;
                if (fogTex != null)
                {
                    _previewFogImg.texture = fogTex;
                    _previewFogImg.uvRect = uv;
                    _previewFogImg.gameObject.SetActive(true);
                }
                else
                {
                    _previewFogImg.gameObject.SetActive(false);
                }
            }

            string biome = WorldGenerator.instance != null
                ? WorldGenerator.instance.GetBiome(entry.PreviewPos).ToString()
                : "";
            if (_previewLabel != null)
                _previewLabel.text = $"{biome} ({Mathf.RoundToInt(entry.PreviewPos.x)}, {Mathf.RoundToInt(entry.PreviewPos.z)})";

            _previewPanel.SetActive(true);
        }

        private void RebuildAndShow(string currentTag, Vector3 currentPos, bool hasCurrentPos)
        {
            if (_panel == null || _content == null)
                return;

            for (int i = _content.childCount - 1; i >= 0; i--)
                Destroy(_content.GetChild(i).gameObject);

            if (_previewPanel != null)
                _previewPanel.SetActive(false);

            List<PortalTagDropdownManager.PortalTagEntry> tags = PortalTagDropdownManager.CollectPortalTags(currentPos, hasCurrentPos);
            if (tags.Count == 0)
            {
                _panel.SetActive(false);
                return;
            }

            for (int i = 0; i < tags.Count; i++)
            {
                var entry = tags[i];
                AddTagRow(entry, string.Equals(entry.Tag, currentTag, StringComparison.Ordinal));
            }

            _panel.SetActive(true);
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(_content);
            LayoutRebuilder.ForceRebuildLayoutImmediate(_panel.GetComponent<RectTransform>());
        }

        private void AddTagRow(PortalTagDropdownManager.PortalTagEntry entry, bool isCurrent)
        {
            var go = new GameObject($"Tag_{entry.Tag}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(_content, false);

            var le = go.GetComponent<LayoutElement>();
            le.preferredHeight = RowHeight;
            le.minHeight = RowHeight;

            var img = go.GetComponent<Image>();
            img.color = isCurrent
                ? new Color(0.24f, 0.21f, 0.14f, 0.96f)
                : (entry.Count == 1
                    ? new Color(0.14f, 0.18f, 0.14f, 0.94f)
                    : new Color(0.15f, 0.14f, 0.13f, 0.94f));

            var btn = go.GetComponent<Button>();
            ColorBlock colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.25f, 1.22f, 1.15f, 1f);
            colors.pressedColor = new Color(0.85f, 0.82f, 0.78f, 1f);
            btn.colors = colors;

            // Tag name (left)
            var nameGo = new GameObject("Name", typeof(RectTransform), typeof(TextMeshProUGUI));
            nameGo.transform.SetParent(go.transform, false);
            var nrt = nameGo.GetComponent<RectTransform>();
            nrt.anchorMin = Vector2.zero;
            nrt.anchorMax = Vector2.one;
            nrt.offsetMin = new Vector2(8f, 0f);
            nrt.offsetMax = new Vector2(-42f, 0f);

            var nameTmp = nameGo.GetComponent<TextMeshProUGUI>();
            if (_font != null) nameTmp.font = _font;
            nameTmp.text = entry.Tag;
            nameTmp.fontSize = 14f;
            nameTmp.color = isCurrent ? new Color(0.98f, 0.85f, 0.45f, 1f) : new Color(0.95f, 0.94f, 0.90f, 1f);
            nameTmp.alignment = TextAlignmentOptions.MidlineLeft;
            nameTmp.textWrappingMode = TextWrappingModes.NoWrap;
            nameTmp.overflowMode = TextOverflowModes.Ellipsis;
            nameTmp.raycastTarget = false;

            // Count badge (right)
            var cntGo = new GameObject("Count", typeof(RectTransform), typeof(TextMeshProUGUI));
            cntGo.transform.SetParent(go.transform, false);
            var crt = cntGo.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(1f, 0f);
            crt.anchorMax = new Vector2(1f, 1f);
            crt.pivot = new Vector2(1f, 0.5f);
            crt.sizeDelta = new Vector2(36f, 0f);
            crt.anchoredPosition = new Vector2(-6f, 0f);

            var cntTmp = cntGo.GetComponent<TextMeshProUGUI>();
            if (_font != null) cntTmp.font = _font;
            cntTmp.text = $"({entry.Count})";
            cntTmp.fontSize = 12f;
            cntTmp.color = entry.Count == 1
                ? new Color(0.58f, 0.90f, 0.58f, 1f)
                : new Color(0.68f, 0.66f, 0.62f, 1f);
            cntTmp.alignment = TextAlignmentOptions.MidlineRight;
            cntTmp.textWrappingMode = TextWrappingModes.NoWrap;
            cntTmp.raycastTarget = false;

            var hover = go.AddComponent<PortalRowHover>();
            PortalTagDropdownManager.PortalTagEntry capturedEntry = entry;
            hover.OnEnter = () => ShowPreview(capturedEntry);
            hover.OnExit = () =>
            {
                if (_previewPanel != null) _previewPanel.SetActive(false);
            };

            string selectedTag = entry.Tag;
            btn.onClick.AddListener(() =>
            {
                if (_owner == null) return;
                AccessTools.Method(typeof(TextInput), "setText", new[] { typeof(string) })?.Invoke(_owner, new object[] { selectedTag });
                _owner.Hide();
                HideDropdown();
            });
        }
    }

    [HarmonyPatch(typeof(TextInput), nameof(TextInput.RequestText))]
    internal static class PortalDropdownRequestTextPatch
    {
        private static void Postfix(TextInput __instance, TextReceiver sign)
        {
            if (sign is TeleportWorld portal)
                PortalTagDropdownUI.ShowForPortal(__instance, portal);
            else
                PortalTagDropdownUI.HideDropdown();
        }
    }

    [HarmonyPatch(typeof(TextInput), nameof(TextInput.Hide))]
    internal static class PortalDropdownHidePatch
    {
        private static void Postfix()
        {
            PortalTagDropdownUI.HideDropdown();
        }
    }
}
