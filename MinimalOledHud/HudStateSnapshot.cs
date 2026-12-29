using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MinimalOledHud
{
    /// <summary>
    /// Snapshots original vanilla UI component properties before MinimalOledHud styles them,
    /// so disabling the mod or changing visual settings live in ConfigurationManager (F1)
    /// restores Valheim's exact vanilla HUD cleanly with zero leftovers.
    /// </summary>
    internal static class HudStateSnapshot
    {
        private struct ImageState
        {
            public bool Enabled;
            public Sprite Sprite;
            public Material Material;
            public Color Color;
            public Image.Type Type;
        }

        private struct RawImageState
        {
            public Color Color;
        }

        private struct RectState
        {
            public Vector3 LocalScale;
            public Vector2 SizeDelta;
        }

        private struct TextState
        {
            public bool Enabled;
            public Color Color;
            public float FontSize;
            public float OutlineWidth;
            public Color32 OutlineColor;
        }

        private static readonly Dictionary<int, (Image img, ImageState state)> Images = new Dictionary<int, (Image, ImageState)>();
        private static readonly Dictionary<int, (RawImage img, RawImageState state)> RawImages = new Dictionary<int, (RawImage, RawImageState)>();
        private static readonly Dictionary<int, (RectTransform rt, RectState state)> Rects = new Dictionary<int, (RectTransform, RectState)>();
        private static readonly Dictionary<int, (TMP_Text txt, TextState state)> Texts = new Dictionary<int, (TMP_Text, TextState)>();
        private static readonly Dictionary<int, (Behaviour beh, bool enabled)> Effects = new Dictionary<int, (Behaviour, bool)>();
        private static readonly Dictionary<int, (RectTransform rt, Vector2 appliedShift)> AppliedShifts = new Dictionary<int, (RectTransform, Vector2)>();
        private static readonly Dictionary<int, (CanvasGroup cg, float origAlpha, bool createdByMod)> ManagedGroups = new Dictionary<int, (CanvasGroup, float, bool)>();

        private static Sprite _flatSprite;
        private static Sprite _thinBorderSprite;

        public static Sprite GetFlatSprite()
        {
            if (_flatSprite != null)
                return _flatSprite;

            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false)
            {
                name = "MinimalOledHud_Flat",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            Color[] px = { Color.white, Color.white, Color.white, Color.white };
            tex.SetPixels(px);
            tex.Apply(false, true);
            _flatSprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 100f);
            return _flatSprite;
        }

        /// <summary>
        /// Crisp 64x64 hollow 3px border sprite (inset 1px from edges so nothing clips top/bottom)
        /// rendered with Image.Type.Simple for a guaranteed closed 4-sided neutral rim.
        /// </summary>
        public static Sprite GetThinBorderSprite()
        {
            if (_thinBorderSprite != null)
                return _thinBorderSprite;

            const int sz = 64;
            const int inset = 1;
            const int bw = 3;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
            {
                name = "MinimalOledHud_ThinBorder",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            var px = new Color32[sz * sz];
            var white = new Color32(255, 255, 255, 255);
            var clear = new Color32(0, 0, 0, 0);
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    bool inOuter = x >= inset && y >= inset && x < sz - inset && y < sz - inset;
                    bool inInner = x >= inset + bw && y >= inset + bw && x < sz - inset - bw && y < sz - inset - bw;
                    px[y * sz + x] = (inOuter && !inInner) ? white : clear;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _thinBorderSprite = Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), 100f);
            return _thinBorderSprite;
        }

        public static void CaptureImage(Image img)
        {
            if (img == null) return;
            int id = img.GetInstanceID();
            if (!Images.ContainsKey(id))
            {
                Images[id] = (img, new ImageState
                {
                    Enabled = img.enabled,
                    Sprite = img.sprite,
                    Material = img.material,
                    Color = img.color,
                    Type = img.type
                });
            }
        }

        public static bool TryGetOriginalImageColor(Image img, out Color color)
        {
            color = Color.white;
            if (img == null) return false;
            if (Images.TryGetValue(img.GetInstanceID(), out var entry))
            {
                color = entry.state.Color;
                return true;
            }
            return false;
        }

        public static void CaptureRawImage(RawImage img)
        {
            if (img == null) return;
            int id = img.GetInstanceID();
            if (!RawImages.ContainsKey(id))
                RawImages[id] = (img, new RawImageState { Color = img.color });
        }

        public static bool TryGetOriginalRawColor(RawImage img, out Color color)
        {
            color = Color.white;
            if (img == null) return false;
            if (RawImages.TryGetValue(img.GetInstanceID(), out var entry))
            {
                color = entry.state.Color;
                return true;
            }
            return false;
        }

        public static void CaptureRect(RectTransform rt)
        {
            if (rt == null) return;
            int id = rt.GetInstanceID();
            if (!Rects.ContainsKey(id))
            {
                Rects[id] = (rt, new RectState
                {
                    LocalScale = rt.localScale,
                    SizeDelta = rt.sizeDelta
                });
            }
        }

        public static bool TryGetOriginalRectScale(RectTransform rt, out Vector3 scale)
        {
            scale = Vector3.one;
            if (rt == null) return false;
            if (Rects.TryGetValue(rt.GetInstanceID(), out var entry))
            {
                scale = entry.state.LocalScale;
                return true;
            }
            return false;
        }

        public static void CaptureText(TMP_Text txt)
        {
            if (txt == null) return;
            int id = txt.GetInstanceID();
            if (!Texts.ContainsKey(id))
            {
                Texts[id] = (txt, new TextState
                {
                    Enabled = txt.enabled,
                    Color = txt.color,
                    FontSize = txt.fontSize,
                    OutlineWidth = txt.outlineWidth,
                    OutlineColor = txt.outlineColor
                });
            }
        }

        public static bool TryGetOriginalTextColor(TMP_Text txt, out Color color)
        {
            color = Color.white;
            if (txt == null) return false;
            if (Texts.TryGetValue(txt.GetInstanceID(), out var entry))
            {
                color = entry.state.Color;
                return true;
            }
            return false;
        }

        public static void CaptureAndDisableEffect(Behaviour beh)
        {
            if (beh == null) return;
            int id = beh.GetInstanceID();
            if (!Effects.ContainsKey(id))
                Effects[id] = (beh, beh.enabled);
            if (beh.enabled)
                beh.enabled = false;
        }

        public static CanvasGroup GetOrCreateCanvasGroup(GameObject go)
        {
            if (go == null) return null;
            int id = go.GetInstanceID();
            if (ManagedGroups.TryGetValue(id, out var existing) && existing.cg != null)
                return existing.cg;

            CanvasGroup cg = go.GetComponent<CanvasGroup>();
            bool created = false;
            if (cg == null)
            {
                cg = go.AddComponent<CanvasGroup>();
                created = true;
            }
            ManagedGroups[id] = (cg, cg.alpha, created);
            return cg;
        }

        /// <summary>
        /// Applies a bounded pixel shift delta relative to whatever anchoredPosition Valheim set,
        /// never accumulating drift and cleanly undoing on restore.
        /// </summary>
        public static void ApplyPixelShift(RectTransform rt, Vector2 newShift)
        {
            if (rt == null) return;
            int id = rt.GetInstanceID();
            Vector2 prev = Vector2.zero;
            if (AppliedShifts.TryGetValue(id, out var entry) && entry.rt != null)
                prev = entry.appliedShift;

            Vector2 delta = newShift - prev;
            if (delta.sqrMagnitude > 0.0001f)
                rt.anchoredPosition += delta;

            AppliedShifts[id] = (rt, newShift);
        }

        public static void ClearPixelShifts()
        {
            foreach (var kv in AppliedShifts)
            {
                if (kv.Value.rt != null && kv.Value.appliedShift.sqrMagnitude > 0.0001f)
                    kv.Value.rt.anchoredPosition -= kv.Value.appliedShift;
            }
            AppliedShifts.Clear();
        }

        public static void RestoreVisualStylesOnly()
        {
            foreach (var kv in Images)
            {
                if (kv.Value.img == null) continue;
                kv.Value.img.enabled = kv.Value.state.Enabled;
                kv.Value.img.sprite = kv.Value.state.Sprite;
                kv.Value.img.material = kv.Value.state.Material;
                kv.Value.img.color = kv.Value.state.Color;
                kv.Value.img.type = kv.Value.state.Type;
            }
            Images.Clear();

            foreach (var kv in RawImages)
            {
                if (kv.Value.img == null) continue;
                kv.Value.img.color = kv.Value.state.Color;
            }
            RawImages.Clear();

            foreach (var kv in Rects)
            {
                if (kv.Value.rt == null) continue;
                kv.Value.rt.localScale = kv.Value.state.LocalScale;
                kv.Value.rt.sizeDelta = kv.Value.state.SizeDelta;
            }
            Rects.Clear();

            foreach (var kv in Texts)
            {
                if (kv.Value.txt == null) continue;
                kv.Value.txt.enabled = kv.Value.state.Enabled;
                kv.Value.txt.color = kv.Value.state.Color;
                kv.Value.txt.fontSize = kv.Value.state.FontSize;
                kv.Value.txt.outlineWidth = kv.Value.state.OutlineWidth;
                kv.Value.txt.outlineColor = kv.Value.state.OutlineColor;
            }
            Texts.Clear();

            foreach (var kv in Effects)
            {
                if (kv.Value.beh != null)
                    kv.Value.beh.enabled = kv.Value.enabled;
            }
            Effects.Clear();
        }

        public static void RestoreAll()
        {
            ClearPixelShifts();
            RestoreVisualStylesOnly();

            foreach (var kv in ManagedGroups)
            {
                if (kv.Value.cg == null) continue;
                kv.Value.cg.alpha = kv.Value.origAlpha;
            }
            ManagedGroups.Clear();
        }
    }
}
