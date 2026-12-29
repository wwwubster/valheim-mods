using System;
using System.Collections.Generic;
using BepInEx.Bootstrap;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MinimalOledHud
{
    /// <summary>
    /// Core Minimal OLED HUD runtime:
    /// - Context-aware ultra-minimal auto-fade (0% idle by default = true OLED pixel-off)
    /// - Pure-black translucent minimalist visuals + dimmed OLED-safe palette
    /// - Slim/compact health, stamina, eitr, adrenaline, food, and minimap redesign
    /// - Static clutter removal (KeyHints, empty slots, hotkey numbers, idle Forsaken Power)
    /// - Continuous sub-perceptual Lissajous OLED pixel-shift with zero anchor drift
    /// - 100% live toggleable ON/OFF with full vanilla restore and VR safety
    /// </summary>
    internal static class OledHudController
    {
        private static bool _styleDirty = true;
        private static bool _wasActive;
        private static bool? _vrActiveCached;
        private static float _vrRecheckTime;

        // Track ALL HotkeyBar instances (vanilla 1-8 bar + EquipmentAndQuickSlots Z/V/B bar)
        private static readonly List<HotkeyBar> HotkeyBars = new List<HotkeyBar>();
        private static Hud _lastHud;
        private static GameObject _healthIconObj;
        private static GameObject _foodForkIconObj;
        private static GameObject _mapDimOverlay;
        private static readonly List<GameObject> SlotBgOverlays = new List<GameObject>();
        private static readonly List<GameObject> FoodSlotObjects = new List<GameObject>();

        // Activity timestamps (Time.unscaledTime)
        private static float _healthWakeUntil;
        private static float _staminaWakeUntil;
        private static float _eitrWakeUntil;
        private static float _adrenalineWakeUntil;
        private static float _foodWakeUntil;
        private static float _hotbarWakeUntil;
        private static float _minimapWakeUntil;
        private static float _statusWakeUntil;
        private static float _combatUntil;

        // Delta trackers
        private static float _lastHealth = -1f;
        private static float _lastStamina = -1f;
        private static float _lastEitr = -1f;
        private static float _lastAdrenaline = -1f;
        private static int _lastFoodCount = -1;
        private static int _lastHotbarHash = int.MinValue;
        private static float _lastSmallZoom = -1f;
        private static int _lastStatusHash = int.MinValue;
        private static float _nextHostileCheckTime;
        private static bool _hostileNearby;

        // Tracked current alphas for smooth lerping
        private static readonly Dictionary<int, float> CurrentAlphas = new Dictionary<int, float>();

        // Hazards/debuffs that should ALWAYS remain visible even when idle (excludes long 10m SoftDeath/No skill drain)
        private static readonly string[] AlwaysShowStatusSubstrings =
        {
            "cold", "freezing", "wet", "poison", "burning", "smoked", "encumbered",
            "tared", "frost", "lightning", "spirit", "puke", "immobilized", "tangled"
        };

        public static void MarkStyleDirty()
        {
            _styleDirty = true;
        }

        public static void RestoreAll()
        {
            DestroyMapDimOverlay();
            DestroySlotBgOverlays();
            HudStateSnapshot.RestoreAll();
            CurrentAlphas.Clear();
            _wasActive = false;
            _styleDirty = true;
            RestoreHotbarVisibility();
            RestoreFoodSlotVisibility();
        }

        private static void DestroySlotBgOverlays()
        {
            for (int i = 0; i < SlotBgOverlays.Count; i++)
            {
                if (SlotBgOverlays[i] != null)
                    UnityEngine.Object.DestroyImmediate(SlotBgOverlays[i]);
            }
            SlotBgOverlays.Clear();
        }

        private static void EnsureSlotBlackBg(GameObject slotGo)
        {
            if (slotGo == null) return;
            Transform existing = slotGo.transform.Find("MinimalOledHud_SlotBg");
            GameObject bgGo;
            if (existing != null)
            {
                bgGo = existing.gameObject;
            }
            else
            {
                bgGo = new GameObject("MinimalOledHud_SlotBg", typeof(RectTransform), typeof(Image));
                bgGo.layer = slotGo.layer;
                bgGo.transform.SetParent(slotGo.transform, false);
                var rt = bgGo.GetComponent<RectTransform>();
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                bgGo.transform.SetAsFirstSibling();
                SlotBgOverlays.Add(bgGo);
            }
            Image im = bgGo.GetComponent<Image>();
            im.sprite = null;
            im.material = null;
            im.type = Image.Type.Simple;
            im.raycastTarget = false;
            im.color = Color.black;
            if (!bgGo.activeSelf)
                bgGo.SetActive(true);
        }

        private static void DestroyMapDimOverlay()
        {
            if (_mapDimOverlay != null)
            {
                UnityEngine.Object.DestroyImmediate(_mapDimOverlay);
                _mapDimOverlay = null;
            }
        }

        private static void EnsureMapDimOverlay(Minimap minimap, float dim)
        {
            if (minimap == null || minimap.m_mapImageSmall == null)
                return;

            Transform parent = minimap.m_mapImageSmall.transform;
            if (_mapDimOverlay == null)
            {
                Transform existing = parent.Find("MinimalOledHud_MapDim");
                if (existing != null)
                {
                    _mapDimOverlay = existing.gameObject;
                }
                else
                {
                    _mapDimOverlay = new GameObject("MinimalOledHud_MapDim", typeof(RectTransform), typeof(Image));
                    _mapDimOverlay.layer = parent.gameObject.layer;
                    _mapDimOverlay.transform.SetParent(parent, false);
                    var rt = _mapDimOverlay.GetComponent<RectTransform>();
                    rt.anchorMin = Vector2.zero;
                    rt.anchorMax = Vector2.one;
                    // Oversize by 2px so non-integer MinimapScale (0.78x) never leaks a 1px bright tan perimeter hairline
                    rt.offsetMin = new Vector2(-2f, -2f);
                    rt.offsetMax = new Vector2(2f, 2f);
                    // Draw directly over the map parchment, underneath player_marker and pins
                    _mapDimOverlay.transform.SetAsFirstSibling();
                }
            }

            Image ovImg = _mapDimOverlay.GetComponent<Image>();
            ovImg.sprite = null; // Unity built-in solid white quad
            ovImg.material = null; // Default UI shader (bypasses Custom/MapShader)
            ovImg.type = Image.Type.Simple;
            ovImg.raycastTarget = false;
            // Valheim renders in Linear color space: alpha ~0.95 over bright tan parchment brings sRGB ~181 down to ~50 (~28% brightness)
            float darkAlpha = Mathf.Clamp(1.0f - dim * 0.07f, 0.88f, 0.96f);
            ovImg.color = new Color(0f, 0f, 0f, darkAlpha);
            _mapDimOverlay.SetActive(true);
        }

        private static bool IsVrActive()
        {
            if (!MinimalOledHudPlugin.SkipInVR.Value)
                return false;

            float now = Time.unscaledTime;
            if (_vrActiveCached.HasValue && now < _vrRecheckTime)
                return _vrActiveCached.Value;

            _vrRecheckTime = now + 5f;
            bool vr = false;
            try
            {
                // Detect VHVR_Fork / ValheimVRMod plugin loaded AND actually in VR mode (not flatscreen desktop)
                if (Chainloader.PluginInfos != null &&
                    (Chainloader.PluginInfos.ContainsKey("org.bepinex.plugins.valheimvrmod") ||
                     Chainloader.PluginInfos.ContainsKey("com.brandonmousseau.valheimvrmod")))
                {
                    Type cfgType = AccessTools.TypeByName("ValheimVRMod.Utilities.VHVRConfig");
                    var nonVrMethod = cfgType != null ? AccessTools.Method(cfgType, "NonVrPlayer") : null;
                    if (nonVrMethod != null)
                        vr = !(bool)nonVrMethod.Invoke(null, null);
                }
            }
            catch
            {
                vr = false;
            }
            _vrActiveCached = vr;
            return vr;
        }

        internal static bool ShouldRun()
        {
            return MinimalOledHudPlugin.Enabled.Value && !IsVrActive();
        }

        private static void RegisterHotkeyBar(HotkeyBar bar)
        {
            if (bar == null) return;
            for (int i = HotkeyBars.Count - 1; i >= 0; i--)
            {
                if (HotkeyBars[i] == null) HotkeyBars.RemoveAt(i);
            }
            if (!HotkeyBars.Contains(bar))
                HotkeyBars.Add(bar);
        }

        private static void ResetTrackersForNewHud(Hud hud)
        {
            _lastHud = hud;
            HotkeyBars.Clear();
            FoodSlotObjects.Clear();
            if (hud != null)
            {
                foreach (var bar in hud.GetComponentsInChildren<HotkeyBar>(true))
                    RegisterHotkeyBar(bar);
                _healthIconObj = hud.m_healthPanel != null ? hud.m_healthPanel.Find("healthicon")?.gameObject : null;
                _foodForkIconObj = hud.m_healthPanel != null ? hud.m_healthPanel.Find("foodicon (1)")?.gameObject : null;
                if (hud.m_foodIcons != null)
                {
                    for (int i = 0; i < hud.m_foodIcons.Length; i++)
                    {
                        GameObject slot = hud.m_foodIcons[i] != null && hud.m_foodIcons[i].transform.parent != null
                            ? hud.m_foodIcons[i].transform.parent.gameObject
                            : null;
                        if (slot != null && !FoodSlotObjects.Contains(slot))
                            FoodSlotObjects.Add(slot);
                    }
                }
            }
            else
            {
                _healthIconObj = null;
                _foodForkIconObj = null;
            }
            _lastHealth = -1f;
            _lastStamina = -1f;
            _lastEitr = -1f;
            _lastAdrenaline = -1f;
            _lastFoodCount = -1;
            _lastHotbarHash = int.MinValue;
            _lastSmallZoom = -1f;
            _lastStatusHash = int.MinValue;
            _styleDirty = true;
        }

        private static bool IsPeeking(Hud hud)
        {
            if (InventoryGui.IsVisible())
                return true;
            if (Minimap.instance != null && Minimap.instance.m_mode == Minimap.MapMode.Large)
                return true;
            if (hud != null && hud.m_buildHud != null && hud.m_buildHud.activeSelf)
                return true;
            KeyCode peek = MinimalOledHudPlugin.PeekKey.Value;
            if (peek != KeyCode.None && Input.GetKey(peek))
                return true;
            return false;
        }

        private static void UpdateHostileScan(Player player, float now)
        {
            if (now < _nextHostileCheckTime)
                return;
            _nextHostileCheckTime = now + 0.35f;
            _hostileNearby = false;

            try
            {
                var chars = Character.GetAllCharacters();
                Vector3 pPos = player.transform.position;
                for (int i = 0; i < chars.Count; i++)
                {
                    Character c = chars[i];
                    if (c == null || c == player || c.IsPlayer() || c.IsTamed() || c.GetHealth() <= 0f)
                        continue;
                    if ((c.transform.position - pPos).sqrMagnitude > 22f * 22f)
                        continue;
                    BaseAI ai = c.GetBaseAI();
                    if (ai != null && ai.IsAlerted())
                    {
                        _hostileNearby = true;
                        break;
                    }
                }
            }
            catch
            {
                _hostileNearby = false;
            }
        }

        private static void UpdateActivityTrackers(Hud hud, Player player, float now)
        {
            float delay = MinimalOledHudPlugin.IdleHideDelay.Value;

            // Health
            float hp = player.GetHealth();
            float maxHp = Mathf.Max(1f, player.GetMaxHealth());
            if (_lastHealth >= 0f && Mathf.Abs(hp - _lastHealth) > 0.25f)
            {
                _healthWakeUntil = now + delay;
                if (hp < _lastHealth - 0.5f)
                    _combatUntil = now + Mathf.Max(delay, 6f);
            }
            _lastHealth = hp;
            if (hp / maxHp < 0.985f)
                _healthWakeUntil = Mathf.Max(_healthWakeUntil, now + delay);

            // Stamina
            float stam = player.GetStamina();
            float maxStam = Mathf.Max(1f, player.GetMaxStamina());
            if (_lastStamina >= 0f && Mathf.Abs(stam - _lastStamina) > 0.4f)
                _staminaWakeUntil = now + delay;
            _lastStamina = stam;
            if (stam / maxStam < 0.985f || player.IsRunning() || player.IsSneaking() || player.IsSwimming() || player.IsBlocking() || player.InAttack())
                _staminaWakeUntil = Mathf.Max(_staminaWakeUntil, now + delay);

            // Eitr
            float eitr = player.GetEitr();
            float maxEitr = player.GetMaxEitr();
            if (_lastEitr >= 0f && Mathf.Abs(eitr - _lastEitr) > 0.25f)
                _eitrWakeUntil = now + delay;
            _lastEitr = eitr;
            if (maxEitr > 0.5f && eitr / maxEitr < 0.985f)
                _eitrWakeUntil = Mathf.Max(_eitrWakeUntil, now + delay);

            // Adrenaline (Valheim Ashlands/Call To Arms+)
            float adrenaline = player.GetAdrenaline();
            if (_lastAdrenaline >= 0f && Mathf.Abs(adrenaline - _lastAdrenaline) > 0.25f)
                _adrenalineWakeUntil = now + delay;
            _lastAdrenaline = adrenaline;
            if (adrenaline > 0.5f)
                _adrenalineWakeUntil = Mathf.Max(_adrenalineWakeUntil, now + delay);

            // Combat state
            UpdateHostileScan(player, now);
            bool targeted = (hud.m_targetedAlert != null && hud.m_targetedAlert.activeSelf)
                || (hud.m_targeted != null && hud.m_targeted.activeSelf);
            if (_hostileNearby || targeted || player.InAttack() || player.IsBlocking() || player.IsDrawingBow())
                _combatUntil = Mathf.Max(_combatUntil, now + delay);

            // Food
            var foods = player.GetFoods();
            int foodCount = foods != null ? foods.Count : 0;
            if (_lastFoodCount >= 0 && foodCount != _lastFoodCount)
                _foodWakeUntil = now + Mathf.Max(delay, 4.5f);
            _lastFoodCount = foodCount;
            if (foods != null)
            {
                for (int i = 0; i < foods.Count; i++)
                {
                    var f = foods[i];
                    if (f != null && f.CanEatAgain())
                    {
                        _foodWakeUntil = Mathf.Max(_foodWakeUntil, now + 1.0f);
                        break;
                    }
                }
            }

            // Hotbar (wake on selection/equip/item count change or number keys 1-8)
            int hbHash = ComputeHotbarHash(player);
            if (_lastHotbarHash != int.MinValue && hbHash != _lastHotbarHash)
                _hotbarWakeUntil = now + delay;
            _lastHotbarHash = hbHash;
            for (KeyCode k = KeyCode.Alpha1; k <= KeyCode.Alpha8; k++)
            {
                if (Input.GetKeyDown(k))
                {
                    _hotbarWakeUntil = now + delay;
                    break;
                }
            }
            if (player.InPlaceMode())
                _hotbarWakeUntil = Mathf.Max(_hotbarWakeUntil, now + delay);
            else if (now < _combatUntil)
                _hotbarWakeUntil = Mathf.Max(_hotbarWakeUntil, _combatUntil);

            // Minimap
            if (Minimap.instance != null)
            {
                float zoom = Minimap.instance.m_smallZoom;
                if (_lastSmallZoom >= 0f && Mathf.Abs(zoom - _lastSmallZoom) > 0.001f)
                    _minimapWakeUntil = now + delay;
                _lastSmallZoom = zoom;
            }
            if (player.GetControlledShip() != null || (hud.m_eventBar != null && hud.m_eventBar.activeSelf))
                _minimapWakeUntil = Mathf.Max(_minimapWakeUntil, now + 1.5f);
            if (MinimalOledHudPlugin.MinimapWakeOnMove.Value && player.GetVelocity().sqrMagnitude > 2.25f)
                _minimapWakeUntil = Mathf.Max(_minimapWakeUntil, now + delay);

            // Status effects
            var seman = player.GetSEMan();
            if (seman != null)
            {
                var effects = seman.GetStatusEffects();
                int stHash = effects.Count * 397;
                bool hasUrgent = false;
                for (int i = 0; i < effects.Count; i++)
                {
                    StatusEffect se = effects[i];
                    if (se == null) continue;
                    stHash = (stHash * 31) ^ (se.name != null ? se.name.GetHashCode() : 0);
                    if (IsUrgentStatusEffect(se))
                        hasUrgent = true;
                }
                if (_lastStatusHash != int.MinValue && stHash != _lastStatusHash)
                    _statusWakeUntil = now + delay;
                _lastStatusHash = stHash;
                if (hasUrgent)
                    _statusWakeUntil = Mathf.Max(_statusWakeUntil, now + 1.0f);
            }
        }

        private static int ComputeHotbarHash(Player player)
        {
            int h = 0;
            for (int i = 0; i < HotkeyBars.Count; i++)
            {
                if (HotkeyBars[i] != null)
                    h = (h * 31) ^ (HotkeyBars[i].m_selected * 7919);
            }
            ItemDrop.ItemData right = player.GetRightItem();
            ItemDrop.ItemData left = player.GetLeftItem();
            if (right != null) h = (h * 31) ^ right.m_shared.m_name.GetHashCode() ^ right.m_stack;
            if (left != null) h = (h * 31) ^ left.m_shared.m_name.GetHashCode() ^ left.m_stack;
            Inventory inv = player.GetInventory();
            if (inv != null)
            {
                for (int x = 0; x < 8; x++)
                {
                    ItemDrop.ItemData it = inv.GetItemAt(x, 0);
                    h = (h * 31) ^ (it != null ? (it.m_shared.m_name.GetHashCode() ^ (it.m_stack * 17) ^ (it.m_equipped ? 1 : 0)) : 0);
                }
            }
            return h;
        }

        private static bool IsUrgentStatusEffect(StatusEffect se)
        {
            if (se == null) return false;
            // Expiring soon (< 45s remaining on a timed effect)
            if (se.m_ttl > 0f && se.GetRemaningTime() < 45f)
                return true;
            string n = (se.name ?? string.Empty).ToLowerInvariant();
            for (int i = 0; i < AlwaysShowStatusSubstrings.Length; i++)
            {
                if (n.Contains(AlwaysShowStatusSubstrings[i]))
                    return true;
            }
            return false;
        }

        private static Color DimColor(Color orig, float mult)
        {
            return new Color(orig.r * mult, orig.g * mult, orig.b * mult, orig.a);
        }

        private static void StripDecorativeImages(Transform root, HashSet<Image> keepImages, Color backingColor, bool keepBackingFlat)
        {
            if (root == null) return;
            var imgs = root.GetComponentsInChildren<Image>(true);
            Sprite flat = HudStateSnapshot.GetFlatSprite();
            for (int i = 0; i < imgs.Length; i++)
            {
                Image img = imgs[i];
                if (img == null || keepImages.Contains(img))
                    continue;
                if (img.GetComponent<Mask>() != null || img.GetComponent<RectMask2D>() != null)
                    continue;

                HudStateSnapshot.CaptureImage(img);
                string n = img.gameObject.name.ToLowerInvariant();
                bool isBacking = n.Contains("bkg") || n.Contains("background") || n.Contains("panel") || n.Contains("base");
                bool isBorderOrFrame = n.Contains("border") || n.Contains("frame") || n.Contains("ornament") || n.Contains("fork") || n.Contains("trim") || n.Contains("glow") || n.Contains("shadow") || n.Contains("darken");

                if (isBorderOrFrame)
                {
                    img.enabled = false;
                }
                else if (isBacking && keepBackingFlat)
                {
                    img.enabled = true;
                    img.sprite = null;
                    img.material = null;
                    img.type = Image.Type.Simple;
                    img.color = backingColor;
                }
                else if (isBacking)
                {
                    img.enabled = false;
                }
            }
        }

        private static void DisableShadowEffects(Transform root)
        {
            if (root == null) return;
            foreach (var s in root.GetComponentsInChildren<Shadow>(true))
                HudStateSnapshot.CaptureAndDisableEffect(s);
        }

        private static void StyleSlimBar(RectTransform root, GuiBar fastBar, GuiBar slowBar, TMP_Text label, Color oledFillTint)
        {
            if (root == null) return;
            float dim = MinimalOledHudPlugin.ColorDimMultiplier.Value;

            if (MinimalOledHudPlugin.SlimBarsEnabled.Value)
            {
                HudStateSnapshot.CaptureRect(root);
                if (HudStateSnapshot.TryGetOriginalRectScale(root, out Vector3 origScale))
                {
                    float sy = MinimalOledHudPlugin.BarThicknessScale.Value;
                    root.localScale = new Vector3(origScale.x, origScale.y * sy, origScale.z);
                    if (label != null && sy > 0.05f)
                    {
                        RectTransform lrt = label.rectTransform;
                        HudStateSnapshot.CaptureRect(lrt);
                        if (HudStateSnapshot.TryGetOriginalRectScale(lrt, out Vector3 origLblScale))
                        {
                            // Valheim's Health bar is rotated 90deg so its child HealthText is rotated -90deg:
                            // counter-scale X when label is perpendicular to parent, Y when aligned.
                            float relAngle = Mathf.Abs(Mathf.DeltaAngle(lrt.localEulerAngles.z, 0f));
                            bool perpendicular = relAngle > 45f && relAngle < 135f;
                            lrt.localScale = perpendicular
                                ? new Vector3(origLblScale.x / sy, origLblScale.y, origLblScale.z)
                                : new Vector3(origLblScale.x, origLblScale.y / sy, origLblScale.z);
                        }
                    }
                }
            }

            if (MinimalOledHudPlugin.MinimalistStyleEnabled.Value)
            {
                var keep = new HashSet<Image>();
                Sprite flat = HudStateSnapshot.GetFlatSprite();

                if (fastBar != null && fastBar.m_barImage != null)
                {
                    keep.Add(fastBar.m_barImage);
                    HudStateSnapshot.CaptureImage(fastBar.m_barImage);
                    fastBar.m_barImage.sprite = flat;
                    fastBar.m_barImage.type = Image.Type.Simple;
                    fastBar.m_barImage.color = DimColor(oledFillTint, dim);
                }
                if (slowBar != null && slowBar.m_barImage != null)
                {
                    keep.Add(slowBar.m_barImage);
                    HudStateSnapshot.CaptureImage(slowBar.m_barImage);
                    slowBar.m_barImage.sprite = flat;
                    slowBar.m_barImage.type = Image.Type.Simple;
                    Color slowCol = new Color(oledFillTint.r * 0.55f, oledFillTint.g * 0.55f, oledFillTint.b * 0.55f, 0.72f);
                    slowBar.m_barImage.color = DimColor(slowCol, dim);
                }

                StripDecorativeImages(root, keep, new Color(0f, 0f, 0f, 1.0f), keepBackingFlat: true);
                DisableShadowEffects(root);

                if (label != null)
                {
                    HudStateSnapshot.CaptureText(label);
                    if (MinimalOledHudPlugin.SlimBarsEnabled.Value && MinimalOledHudPlugin.HideBarNumbers.Value)
                    {
                        label.enabled = false;
                    }
                    else
                    {
                        label.enabled = true;
                        label.color = new Color(0.95f * dim, 0.95f * dim, 0.95f * dim, 0.96f);
                        label.outlineWidth = 0.25f;
                        label.outlineColor = new Color32(0, 0, 0, 235);
                        if (MinimalOledHudPlugin.SlimBarsEnabled.Value)
                            label.fontSize = Mathf.Max(11f, label.fontSize * 0.88f);
                    }
                }
            }
        }

        private static void ApplyStyles(Hud hud)
        {
            DestroyMapDimOverlay();
            DestroySlotBgOverlays();
            HudStateSnapshot.RestoreVisualStylesOnly();

            if (hud == null)
                return;

            float dim = MinimalOledHudPlugin.ColorDimMultiplier.Value;
            Sprite flat = HudStateSnapshot.GetFlatSprite();

            // 1. Health, Stamina, Eitr, Adrenaline bars
            if (MinimalOledHudPlugin.MinimalistStyleEnabled.Value && hud.m_healthPanel != null)
            {
                // Strip decorative frame/vignette directly on m_healthPanel (without touching bar/food children)
                for (int i = 0; i < hud.m_healthPanel.childCount; i++)
                {
                    Transform ch = hud.m_healthPanel.GetChild(i);
                    if (ch == null || ch == hud.m_healthBarRoot || ch == hud.m_foodBarRoot)
                        continue;
                    string n = ch.name.ToLowerInvariant();
                    if (n.Contains("border") || n.Contains("frame") || n.Contains("bkg") || n.Contains("darken") || n.Contains("fork") || n.Contains("ornament"))
                    {
                        Image im = ch.GetComponent<Image>();
                        if (im != null)
                        {
                            HudStateSnapshot.CaptureImage(im);
                            im.enabled = false;
                        }
                    }
                }
                Image panelBg = hud.m_healthPanel.GetComponent<Image>();
                if (panelBg != null)
                {
                    HudStateSnapshot.CaptureImage(panelBg);
                    panelBg.enabled = false;
                }
                // Hide static decorative red heart (healthicon) and orange fork (foodicon (1)) clutter in minimalist mode
                if (_healthIconObj != null)
                {
                    Image hi = _healthIconObj.GetComponent<Image>();
                    if (hi != null)
                    {
                        HudStateSnapshot.CaptureImage(hi);
                        hi.enabled = false;
                    }
                }
                if (_foodForkIconObj != null)
                {
                    Image fi = _foodForkIconObj.GetComponent<Image>();
                    if (fi != null)
                    {
                        HudStateSnapshot.CaptureImage(fi);
                        fi.enabled = false;
                    }
                }
            }

            StyleSlimBar(hud.m_healthBarRoot, hud.m_healthBarFast, hud.m_healthBarSlow, hud.m_healthText,
                new Color(0.76f, 0.18f, 0.18f, 0.92f));
            StyleSlimBar(hud.m_staminaBar2Root, hud.m_staminaBar2Fast, hud.m_staminaBar2Slow, hud.m_staminaText,
                new Color(0.84f, 0.66f, 0.22f, 0.92f));
            StyleSlimBar(hud.m_eitrBarRoot, hud.m_eitrBarFast, hud.m_eitrBarSlow, hud.m_eitrText,
                new Color(0.62f, 0.34f, 0.78f, 0.92f));
            StyleSlimBar(hud.m_adrenalineBarRoot, hud.m_adrenalineBarFast, hud.m_adrenalineBarSlow, hud.m_adrenalineText,
                new Color(0.82f, 0.44f, 0.18f, 0.92f));

            // 2. Food slots (modern Valheim: food0/food1/food2 directly under m_healthPanel)
            if (MinimalOledHudPlugin.CompactFoodEnabled.Value)
            {
                for (int i = 0; i < FoodSlotObjects.Count; i++)
                {
                    GameObject slot = FoodSlotObjects[i];
                    if (slot == null) continue;
                    RectTransform srt = slot.transform as RectTransform;
                    if (srt != null)
                    {
                        HudStateSnapshot.CaptureRect(srt);
                        if (HudStateSnapshot.TryGetOriginalRectScale(srt, out Vector3 origScale))
                            srt.localScale = new Vector3(origScale.x * 0.88f, origScale.y * 0.88f, origScale.z);
                    }
                    Image bg = slot.GetComponent<Image>();
                    if (bg != null)
                    {
                        HudStateSnapshot.CaptureImage(bg);
                        bg.sprite = null;
                        bg.material = null;
                        bg.type = Image.Type.Simple;
                        bg.color = new Color(0f, 0f, 0f, 1.0f);
                    }
                    DisableShadowEffects(slot.transform);
                }
                if (hud.m_foodIcons != null)
                {
                    foreach (var icon in hud.m_foodIcons)
                    {
                        if (icon == null) continue;
                        HudStateSnapshot.CaptureImage(icon);
                        icon.color = new Color(dim, dim, dim, 0.90f);
                    }
                }
                if (hud.m_foodIcon != null)
                {
                    HudStateSnapshot.CaptureImage(hud.m_foodIcon);
                    hud.m_foodIcon.enabled = false;
                }
                if (hud.m_foodTime != null)
                {
                    foreach (var t in hud.m_foodTime)
                    {
                        if (t == null) continue;
                        HudStateSnapshot.CaptureText(t);
                        t.color = new Color(0.95f * dim, 0.95f * dim, 0.95f * dim, 0.96f);
                        t.outlineWidth = 0.25f;
                        t.outlineColor = new Color32(0, 0, 0, 235);
                    }
                }
            }

            // 3. Forsaken Power icon (clean pure-black backing & crisp legible text on Peek)
            if (MinimalOledHudPlugin.MinimalistStyleEnabled.Value && hud.m_gpRoot != null)
            {
                var keepGp = new HashSet<Image>();
                if (hud.m_gpIcon != null)
                {
                    keepGp.Add(hud.m_gpIcon);
                    HudStateSnapshot.CaptureImage(hud.m_gpIcon);
                    hud.m_gpIcon.color = new Color(dim, dim, dim, 0.92f);
                }
                StripDecorativeImages(hud.m_gpRoot, keepGp, new Color(0f, 0f, 0f, 1.0f), keepBackingFlat: true);
                // Extend Bkg pill slightly so Eikthyr name + Ready sit cleanly over jet-black backing with high contrast
                Transform gpBkg = hud.m_gpRoot.Find("Bkg");
                if (gpBkg is RectTransform gpBkgRt)
                {
                    HudStateSnapshot.CaptureRect(gpBkgRt);
                    gpBkgRt.sizeDelta = new Vector2(74f, 88f);
                }
                if (hud.m_gpName != null)
                {
                    HudStateSnapshot.CaptureText(hud.m_gpName);
                    hud.m_gpName.color = new Color(0.96f * dim, 0.96f * dim, 0.96f * dim, 1.0f);
                }
                if (hud.m_gpCooldown != null)
                {
                    HudStateSnapshot.CaptureText(hud.m_gpCooldown);
                    hud.m_gpCooldown.color = new Color(0.98f * dim, 0.90f * dim, 0.68f * dim, 1.0f);
                }
            }

            // 4. Compact OLED Minimap (strip ornate ring, dim brightness, compact scale)
            if (MinimalOledHudPlugin.CompactMinimapEnabled.Value && Minimap.instance != null && Minimap.instance.m_smallRoot != null)
            {
                RectTransform smallRt = Minimap.instance.m_smallRoot.GetComponent<RectTransform>();
                if (smallRt != null)
                {
                    HudStateSnapshot.CaptureRect(smallRt);
                    if (HudStateSnapshot.TryGetOriginalRectScale(smallRt, out Vector3 origScale))
                    {
                        float ms = MinimalOledHudPlugin.MinimapScale.Value;
                        smallRt.localScale = new Vector3(origScale.x * ms, origScale.y * ms, origScale.z);
                    }
                }

                if (Minimap.instance.m_mapImageSmall != null)
                {
                    HudStateSnapshot.CaptureRawImage(Minimap.instance.m_mapImageSmall);
                    if (HudStateSnapshot.TryGetOriginalRawColor(Minimap.instance.m_mapImageSmall, out Color origRaw))
                        Minimap.instance.m_mapImageSmall.color = new Color(origRaw.r * dim, origRaw.g * dim, origRaw.b * dim, origRaw.a);
                }

                // Hide heavy wooden minimap border ring while preserving the circular Mask image!
                var keepMap = new HashSet<Image>();
                if (Minimap.instance.m_smallMarker != null)
                {
                    foreach (var im in Minimap.instance.m_smallMarker.GetComponentsInChildren<Image>(true))
                        keepMap.Add(im);
                }
                if (Minimap.instance.m_smallShipMarker != null)
                {
                    foreach (var im in Minimap.instance.m_smallShipMarker.GetComponentsInChildren<Image>(true))
                        keepMap.Add(im);
                }
                if (Minimap.instance.m_windMarker != null)
                {
                    foreach (var im in Minimap.instance.m_windMarker.GetComponentsInChildren<Image>(true))
                        keepMap.Add(im);
                }
                if (Minimap.instance.m_pinRootSmall != null)
                {
                    foreach (var im in Minimap.instance.m_pinRootSmall.GetComponentsInChildren<Image>(true))
                        keepMap.Add(im);
                }

                foreach (var img in Minimap.instance.m_smallRoot.GetComponentsInChildren<Image>(true))
                {
                    if (img == null || keepMap.Contains(img)) continue;
                    if (img.GetComponent<Mask>() != null || img.GetComponent<RectMask2D>() != null) continue;
                    string n = img.gameObject.name.ToLowerInvariant();
                    if (n.Contains("border") || n.Contains("frame") || n.Contains("ring") || n.Contains("bkg") || n.Contains("shadow"))
                    {
                        HudStateSnapshot.CaptureImage(img);
                        img.enabled = false;
                    }
                }

                // Truly borderless + genuinely OLED-dimmed minimap (Custom/MapShader ignores RawImage.color RGB)
                EnsureMapDimOverlay(Minimap.instance, dim);

                Image smallBg = Minimap.instance.m_smallRoot.GetComponent<Image>();
                if (smallBg != null)
                {
                    HudStateSnapshot.CaptureImage(smallBg);
                    smallBg.enabled = false;
                }
                if (Minimap.instance.m_smallMarker != null)
                {
                    Image pm = Minimap.instance.m_smallMarker.GetComponent<Image>();
                    if (pm != null)
                    {
                        HudStateSnapshot.CaptureImage(pm);
                        pm.color = DimColor(pm.color, dim);
                    }
                }
                if (Minimap.instance.m_windMarker != null)
                {
                    Image wm = Minimap.instance.m_windMarker.GetComponent<Image>();
                    if (wm != null)
                    {
                        HudStateSnapshot.CaptureImage(wm);
                        wm.enabled = false;
                    }
                }

                if (Minimap.instance.m_biomeNameSmall != null)
                {
                    HudStateSnapshot.CaptureText(Minimap.instance.m_biomeNameSmall);
                    Minimap.instance.m_biomeNameSmall.enabled = false;
                }
                DisableShadowEffects(Minimap.instance.m_smallRoot.transform);
            }

            // 5. HotkeyBar minimalist pure-black styling
            StyleHotkeyBarElements();

            // 6. Crosshair dim
            if (MinimalOledHudPlugin.MinimalistStyleEnabled.Value && hud.m_crosshair != null)
            {
                HudStateSnapshot.CaptureImage(hud.m_crosshair);
                hud.m_crosshair.color = new Color(dim, dim, dim, 0.65f);
            }

            _styleDirty = false;
        }

        internal static void StyleHotkeyBarElements()
        {
            for (int b = 0; b < HotkeyBars.Count; b++)
                StyleSingleHotkeyBar(HotkeyBars[b]);
        }

        private static void StyleSingleHotkeyBar(HotkeyBar bar)
        {
            if (bar == null || bar.m_elements == null)
                return;

            bool minimalist = MinimalOledHudPlugin.MinimalistStyleEnabled.Value;
            bool hideNumbers = MinimalOledHudPlugin.HideHotbarNumbers.Value;
            bool hideEmpty = MinimalOledHudPlugin.HideEmptyHotbarSlots.Value && !InventoryGui.IsVisible();
            float dim = MinimalOledHudPlugin.ColorDimMultiplier.Value;
            Sprite flat = HudStateSnapshot.GetFlatSprite();

            for (int i = 0; i < bar.m_elements.Count; i++)
            {
                var el = bar.m_elements[i];
                if (el == null || el.m_go == null) continue;

                // Empty slot hiding (keep active when inventory is open so player can drag items into hotbar)
                bool wantActive = !hideEmpty || el.m_used;
                if (el.m_go.activeSelf != wantActive)
                    el.m_go.SetActive(wantActive);

                if (!wantActive)
                    continue;

                // Hide static 1-8 hotkey binding number
                Transform bindingTf = el.m_go.transform.Find("binding");
                if (bindingTf != null)
                {
                    bool showNum = !hideNumbers;
                    if (bindingTf.gameObject.activeSelf != showNum)
                        bindingTf.gameObject.SetActive(showNum);
                }

                if (!minimalist)
                    continue;

                // Hide vanilla bkg (its Button ColorTint multiplies targetGraphic CanvasRenderer by ~0.55 alpha!)
                // and place an untinted opaque #000000 backing quad at sibling 0 for true 0-nit OLED black.
                Image bgImg = el.m_go.transform.Find("bkg")?.GetComponent<Image>() ?? el.m_go.GetComponent<Image>();
                if (bgImg != null)
                {
                    HudStateSnapshot.CaptureImage(bgImg);
                    bgImg.enabled = false;
                }
                EnsureSlotBlackBg(el.m_go);

                // Dim item icon slightly for OLED longevity
                if (el.m_icon != null)
                {
                    HudStateSnapshot.CaptureImage(el.m_icon);
                    el.m_icon.color = new Color(dim, dim, dim, 0.95f);
                }

                // Dim durability bar (HotkeyBar.UpdateIcons calls ResetColor() to peak #FFFFFF every frame!)
                if (el.m_durability != null && el.m_durability.m_barImage != null)
                {
                    HudStateSnapshot.CaptureImage(el.m_durability.m_barImage);
                    Color dc = el.m_durability.m_barImage.color;
                    el.m_durability.m_barImage.color = new Color(dc.r * dim, dc.g * dim, dc.b * dim, dc.a);
                }

                // Guaranteed closed 4-sided 3px neutral silver rim (64x64 Simple sprite, zero clipping)
                if (el.m_equiped != null)
                {
                    Image eqImg = el.m_equiped.GetComponent<Image>();
                    if (eqImg != null)
                    {
                        HudStateSnapshot.CaptureImage(eqImg);
                        eqImg.sprite = HudStateSnapshot.GetThinBorderSprite();
                        eqImg.material = null;
                        eqImg.type = Image.Type.Simple;
                        eqImg.color = new Color(0.90f * dim, 0.90f * dim, 0.90f * dim, 0.92f);
                    }
                }

                if (el.m_amount != null)
                {
                    HudStateSnapshot.CaptureText(el.m_amount);
                    el.m_amount.color = new Color(0.90f * dim, 0.90f * dim, 0.90f * dim, 0.90f);
                }

                // Strip bright decorative borders inside slot while keeping icon/durability/equipped
                var imgs = el.m_go.GetComponentsInChildren<Image>(true);
                for (int j = 0; j < imgs.Length; j++)
                {
                    Image im = imgs[j];
                    if (im == null || im == bgImg || im == el.m_icon) continue;
                    if (el.m_equiped != null && im.gameObject == el.m_equiped) continue;
                    if (el.m_selection != null && im.gameObject == el.m_selection) continue;
                    if (el.m_queued != null && im.gameObject == el.m_queued) continue;
                    if (el.m_durability != null && im.transform.IsChildOf(el.m_durability.transform)) continue;
                    string n = im.gameObject.name.ToLowerInvariant();
                    if (n.Contains("border") || n.Contains("frame"))
                    {
                        HudStateSnapshot.CaptureImage(im);
                        im.enabled = false;
                    }
                }
            }
        }

        private static void RestoreHotbarVisibility()
        {
            for (int b = 0; b < HotkeyBars.Count; b++)
            {
                HotkeyBar bar = HotkeyBars[b];
                if (bar == null || bar.m_elements == null)
                    continue;
                for (int i = 0; i < bar.m_elements.Count; i++)
                {
                    var el = bar.m_elements[i];
                    if (el == null || el.m_go == null) continue;
                    el.m_go.SetActive(true);
                    Transform bindingTf = el.m_go.transform.Find("binding");
                    if (bindingTf != null)
                        bindingTf.gameObject.SetActive(true);
                }
            }
        }

        private static void UpdateFoodSlotVisibility(Hud hud, Player player)
        {
            if (hud == null || hud.m_foodIcons == null)
                return;

            bool hideEmpty = MinimalOledHudPlugin.HideEmptyFoodSlots.Value && !InventoryGui.IsVisible();
            bool compactFood = MinimalOledHudPlugin.CompactFoodEnabled.Value;
            float dim = MinimalOledHudPlugin.ColorDimMultiplier.Value;
            var foods = player != null ? player.GetFoods() : null;
            int count = foods != null ? foods.Count : 0;

            for (int i = 0; i < FoodSlotObjects.Count; i++)
            {
                GameObject slot = FoodSlotObjects[i];
                if (slot != null)
                {
                    bool hasFood = i < count;
                    bool wantActive = !hideEmpty || hasFood;
                    if (slot.activeSelf != wantActive)
                        slot.SetActive(wantActive);
                    if (compactFood && wantActive)
                    {
                        Image bg = slot.GetComponent<Image>();
                        if (bg != null)
                            bg.color = new Color(0f, 0f, 0f, 1.0f);
                    }
                }

                if (compactFood && i < hud.m_foodIcons.Length && hud.m_foodIcons[i] != null)
                {
                    // Preserve vanilla blink alpha when food is about to expire, while dimming RGB for OLED
                    Color c = hud.m_foodIcons[i].color;
                    hud.m_foodIcons[i].color = new Color(dim, dim, dim, c.a * 0.90f);
                }
                if (compactFood && hud.m_foodTime != null && i < hud.m_foodTime.Length && hud.m_foodTime[i] != null)
                {
                    hud.m_foodTime[i].color = new Color(0.95f * dim, 0.95f * dim, 0.95f * dim, 1.0f);
                }
            }
        }

        private static void RestoreFoodSlotVisibility()
        {
            for (int i = 0; i < FoodSlotObjects.Count; i++)
            {
                if (FoodSlotObjects[i] != null)
                    FoodSlotObjects[i].SetActive(true);
            }
        }

        private static void FadeGroup(GameObject go, float targetAlpha, float dt)
        {
            if (go == null) return;
            CanvasGroup cg = HudStateSnapshot.GetOrCreateCanvasGroup(go);
            if (cg == null) return;

            int id = go.GetInstanceID();
            float cur = CurrentAlphas.TryGetValue(id, out float prev) ? prev : cg.alpha;
            float speed = MinimalOledHudPlugin.FadeSpeed.Value;
            float next = Mathf.MoveTowards(cur, targetAlpha, speed * dt);
            CurrentAlphas[id] = next;
            cg.alpha = next;
        }

        private static void UpdateAutoFade(Hud hud, Player player, float now, float dt)
        {
            float peak = MinimalOledHudPlugin.GlobalHudOpacity.Value;
            float idle = MinimalOledHudPlugin.AutoFadeEnabled.Value
                ? Mathf.Min(peak, MinimalOledHudPlugin.IdleOpacity.Value)
                : peak;
            bool peek = IsPeeking(hud);
            bool inCombat = now < _combatUntil;

            // Health bar (fade m_healthBarRoot + healthicon independently from food)
            float healthTarget = (!MinimalOledHudPlugin.AutoFadeEnabled.Value || !MinimalOledHudPlugin.AutoFadeHealth.Value || peek || inCombat || now < _healthWakeUntil)
                ? peak : idle;
            if (hud.m_healthBarRoot != null)
                FadeGroup(hud.m_healthBarRoot.gameObject, healthTarget, dt);
            if (_healthIconObj != null)
                FadeGroup(_healthIconObj, healthTarget, dt);

            // Stamina bar
            float stamTarget = (!MinimalOledHudPlugin.AutoFadeEnabled.Value || !MinimalOledHudPlugin.AutoFadeStamina.Value || peek || inCombat || now < _staminaWakeUntil)
                ? peak : idle;
            if (hud.m_staminaBar2Root != null)
                FadeGroup(hud.m_staminaBar2Root.gameObject, stamTarget, dt);

            // Eitr bar
            float eitrTarget = (!MinimalOledHudPlugin.AutoFadeEnabled.Value || !MinimalOledHudPlugin.AutoFadeEitr.Value || peek || (inCombat && player.GetMaxEitr() > 0.5f) || now < _eitrWakeUntil)
                ? peak : idle;
            if (hud.m_eitrBarRoot != null)
                FadeGroup(hud.m_eitrBarRoot.gameObject, eitrTarget, dt);

            // Adrenaline bar
            float adrenTarget = (!MinimalOledHudPlugin.AutoFadeEnabled.Value || peek || now < _adrenalineWakeUntil)
                ? peak : idle;
            if (hud.m_adrenalineBarRoot != null)
                FadeGroup(hud.m_adrenalineBarRoot.gameObject, adrenTarget, dt);

            // Food slots (modern Valheim: food0/food1/food2 directly under m_healthPanel)
            float foodTarget = (!MinimalOledHudPlugin.AutoFadeEnabled.Value || !MinimalOledHudPlugin.AutoFadeFood.Value || peek || now < _foodWakeUntil)
                ? peak : idle;
            if (hud.m_foodBarRoot != null)
                FadeGroup(hud.m_foodBarRoot.gameObject, foodTarget, dt);
            if (_foodForkIconObj != null)
                FadeGroup(_foodForkIconObj, foodTarget, dt);
            for (int i = 0; i < FoodSlotObjects.Count; i++)
            {
                if (FoodSlotObjects[i] != null)
                    FadeGroup(FoodSlotObjects[i], foodTarget, dt);
            }

            // All HotkeyBars (vanilla 1-8 bar + EquipmentAndQuickSlots Z/V/B bar)
            float hotbarTarget = (!MinimalOledHudPlugin.AutoFadeEnabled.Value || !MinimalOledHudPlugin.AutoFadeHotbar.Value || peek || now < _hotbarWakeUntil)
                ? peak : idle;
            for (int i = 0; i < HotkeyBars.Count; i++)
            {
                if (HotkeyBars[i] != null)
                    FadeGroup(HotkeyBars[i].gameObject, hotbarTarget, dt);
            }

            // Small Minimap
            if (Minimap.instance != null && Minimap.instance.m_smallRoot != null)
            {
                float mapIdle = MinimalOledHudPlugin.AutoFadeEnabled.Value && MinimalOledHudPlugin.AutoFadeMinimap.Value
                    ? Mathf.Min(peak, MinimalOledHudPlugin.MinimapIdleOpacity.Value)
                    : peak;
                float mapTarget = (peek || now < _minimapWakeUntil) ? peak : mapIdle;
                FadeGroup(Minimap.instance.m_smallRoot, mapTarget, dt);
            }

            // Status effects
            float statusTarget = (!MinimalOledHudPlugin.AutoFadeEnabled.Value || !MinimalOledHudPlugin.AutoFadeStatusEffects.Value || peek || now < _statusWakeUntil)
                ? peak : idle;
            if (hud.m_statusEffectListRoot != null)
                FadeGroup(hud.m_statusEffectListRoot.gameObject, statusTarget, dt);

            // Forsaken Power
            if (hud.m_gpRoot != null)
            {
                player.GetGuardianPowerHUD(out StatusEffect gpSe, out float gpCd);
                bool gpCoolingOrActive = gpCd > 0.1f;
                if (!gpCoolingOrActive && gpSe != null)
                {
                    var seMan = player.GetSEMan();
                    if (seMan != null && seMan.HaveStatusEffect(gpSe.NameHash()))
                        gpCoolingOrActive = true;
                }
                bool showGp = !MinimalOledHudPlugin.HideForsakenPowerWhenIdle.Value || peek || gpCoolingOrActive;
                FadeGroup(hud.m_gpRoot.gameObject, showGp ? peak : 0f, dt);
            }

            // Crosshair dot
            if (hud.m_crosshair != null)
            {
                bool showCrosshair = !MinimalOledHudPlugin.AutoFadeEnabled.Value
                    || !MinimalOledHudPlugin.AutoFadeCrosshair.Value
                    || peek
                    || inCombat
                    || player.IsDrawingBow()
                    || player.InPlaceMode()
                    || player.GetHoverObject() != null;
                FadeGroup(hud.m_crosshair.gameObject, showCrosshair ? peak : 0f, dt);
            }
        }

        private static void UpdatePixelShift(Hud hud, float now)
        {
            if (!MinimalOledHudPlugin.PixelShiftEnabled.Value)
            {
                HudStateSnapshot.ClearPixelShifts();
                return;
            }

            float radius = MinimalOledHudPlugin.PixelShiftRadius.Value;
            float period = Mathf.Max(30f, MinimalOledHudPlugin.PixelShiftPeriodSeconds.Value);
            float phaseX = (now / period) * Mathf.PI * 2f;
            float phaseY = (now / (period * 1.37f)) * Mathf.PI * 2f;
            // Round to half-pixel increments to prevent subpixel font shimmer
            Vector2 shift = new Vector2(
                Mathf.Round(Mathf.Sin(phaseX) * radius * 2f) * 0.5f,
                Mathf.Round(Mathf.Cos(phaseY) * radius * 2f) * 0.5f);

            HudStateSnapshot.ApplyPixelShift(hud.m_healthPanel, shift);
            HudStateSnapshot.ApplyPixelShift(hud.m_staminaBar2Root, shift);
            HudStateSnapshot.ApplyPixelShift(hud.m_eitrBarRoot, shift);
            HudStateSnapshot.ApplyPixelShift(hud.m_adrenalineBarRoot, shift);
            HudStateSnapshot.ApplyPixelShift(hud.m_gpRoot, shift);
            HudStateSnapshot.ApplyPixelShift(hud.m_statusEffectListRoot, -shift);

            for (int i = 0; i < HotkeyBars.Count; i++)
            {
                if (HotkeyBars[i] != null)
                    HudStateSnapshot.ApplyPixelShift(HotkeyBars[i].transform as RectTransform, shift);
            }
            if (Minimap.instance != null && Minimap.instance.m_smallRoot != null)
                HudStateSnapshot.ApplyPixelShift(Minimap.instance.m_smallRoot.transform as RectTransform, -shift);
        }

        private static void StyleStatusEffectIcons(Hud hud)
        {
            if (!MinimalOledHudPlugin.MinimalistStyleEnabled.Value || hud == null || hud.m_statusEffects == null)
                return;

            float dim = MinimalOledHudPlugin.ColorDimMultiplier.Value;
            for (int i = 0; i < hud.m_statusEffects.Count; i++)
            {
                RectTransform rt = hud.m_statusEffects[i];
                if (rt == null) continue;
                Image icon = rt.Find("Icon")?.GetComponent<Image>();
                if (icon != null)
                {
                    HudStateSnapshot.CaptureImage(icon);
                    icon.color = new Color(dim, dim, dim, 0.90f);
                }
                TMP_Text nameTxt = rt.Find("Name")?.GetComponent<TMP_Text>();
                if (nameTxt != null)
                {
                    HudStateSnapshot.CaptureText(nameTxt);
                    nameTxt.color = new Color(0.86f * dim, 0.86f * dim, 0.86f * dim, 0.85f);
                }
                TMP_Text timeTxt = rt.Find("TimeText")?.GetComponent<TMP_Text>();
                if (timeTxt != null)
                {
                    HudStateSnapshot.CaptureText(timeTxt);
                    timeTxt.color = new Color(0.92f * dim, 0.82f * dim, 0.62f * dim, 0.88f);
                }
            }
        }

        [HarmonyPatch(typeof(Hud), "Awake")]
        private static class HudAwakePatch
        {
            private static void Postfix(Hud __instance)
            {
                ResetTrackersForNewHud(__instance);
            }
        }

        [HarmonyPatch(typeof(Hud), "OnDestroy")]
        private static class HudOnDestroyPatch
        {
            private static void Prefix()
            {
                RestoreAll();
                _lastHud = null;
                HotkeyBars.Clear();
                FoodSlotObjects.Clear();
                _healthIconObj = null;
                _foodForkIconObj = null;
            }
        }

        [HarmonyPatch(typeof(Hud), "LateUpdate")]
        private static class HudLateUpdatePatch
        {
            private static void Postfix(Hud __instance)
            {
                if (__instance == null)
                    return;

                if (!ShouldRun())
                {
                    if (_wasActive)
                        RestoreAll();
                    return;
                }

                Player player = Player.m_localPlayer;
                if (player == null)
                    return;

                if (_lastHud != __instance || HotkeyBars.Count == 0)
                    ResetTrackersForNewHud(__instance);

                _wasActive = true;

                if (_styleDirty)
                    ApplyStyles(__instance);

                float now = Time.unscaledTime;
                float dt = Mathf.Min(0.1f, Time.unscaledDeltaTime);

                UpdateActivityTrackers(__instance, player, now);
                UpdateFoodSlotVisibility(__instance, player);
                StyleStatusEffectIcons(__instance);
                // Keep minimap border/biome/wind arrow cleanly suppressed even after Minimap updates
                if (MinimalOledHudPlugin.CompactMinimapEnabled.Value && Minimap.instance != null)
                {
                    if (Minimap.instance.m_biomeNameSmall != null && Minimap.instance.m_biomeNameSmall.enabled)
                        Minimap.instance.m_biomeNameSmall.enabled = false;
                    if (Minimap.instance.m_windMarker != null)
                    {
                        Image wm = Minimap.instance.m_windMarker.GetComponent<Image>();
                        if (wm != null && wm.enabled) wm.enabled = false;
                    }
                }
                UpdateAutoFade(__instance, player, now, dt);
                UpdatePixelShift(__instance, now);
            }
        }

        [HarmonyPatch(typeof(HotkeyBar), "UpdateIcons")]
        private static class HotkeyBarUpdateIconsPatch
        {
            private static void Postfix(HotkeyBar __instance)
            {
                if (!ShouldRun() || __instance == null)
                    return;

                RegisterHotkeyBar(__instance);
                StyleSingleHotkeyBar(__instance);
            }
        }

        [HarmonyPatch(typeof(KeyHints), nameof(KeyHints.UpdateHints))]
        private static class KeyHintsHidePatch
        {
            private static void Postfix(KeyHints __instance)
            {
                if (!ShouldRun() || !MinimalOledHudPlugin.HideKeyHints.Value || __instance == null)
                    return;

                if (__instance.m_combatHints != null && __instance.m_combatHints.activeSelf)
                    __instance.m_combatHints.SetActive(false);
                if (__instance.m_buildHints != null && __instance.m_buildHints.activeSelf)
                    __instance.m_buildHints.SetActive(false);
                if (__instance.m_buildUIHints != null && __instance.m_buildUIHints.activeSelf)
                    __instance.m_buildUIHints.SetActive(false);
                if (__instance.m_inventoryHints != null && __instance.m_inventoryHints.activeSelf)
                    __instance.m_inventoryHints.SetActive(false);
                if (__instance.m_inventoryWithContainerHints != null && __instance.m_inventoryWithContainerHints.activeSelf)
                    __instance.m_inventoryWithContainerHints.SetActive(false);
                if (__instance.m_fishingHints != null && __instance.m_fishingHints.activeSelf)
                    __instance.m_fishingHints.SetActive(false);
            }
        }
    }
}
