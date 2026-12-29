using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace MinimalOledHud
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class MinimalOledHudPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.wwwubster.minimaloledhud";
        public const string PluginName = "Minimal OLED HUD";
        public const string PluginVersion = "1.0.0";

        // 1. General
        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<KeyCode> PeekKey;
        internal static ConfigEntry<float> GlobalHudOpacity;
        internal static ConfigEntry<float> ColorDimMultiplier;
        internal static ConfigEntry<bool> SkipInVR;

        // 2. Context-Aware Auto-Fade (Ultra-Minimal)
        internal static ConfigEntry<bool> AutoFadeEnabled;
        internal static ConfigEntry<float> FadeSpeed;
        internal static ConfigEntry<float> IdleHideDelay;
        internal static ConfigEntry<float> IdleOpacity;
        internal static ConfigEntry<bool> AutoFadeHealth;
        internal static ConfigEntry<bool> AutoFadeStamina;
        internal static ConfigEntry<bool> AutoFadeEitr;
        internal static ConfigEntry<bool> AutoFadeFood;
        internal static ConfigEntry<bool> AutoFadeHotbar;
        internal static ConfigEntry<bool> AutoFadeMinimap;
        internal static ConfigEntry<float> MinimapIdleOpacity;
        internal static ConfigEntry<bool> MinimapWakeOnMove;
        internal static ConfigEntry<bool> AutoFadeStatusEffects;
        internal static ConfigEntry<bool> AutoFadeCrosshair;

        // 3. Minimalist Visuals & Slim Redesign
        internal static ConfigEntry<bool> MinimalistStyleEnabled;
        internal static ConfigEntry<bool> SlimBarsEnabled;
        internal static ConfigEntry<bool> HideBarNumbers;
        internal static ConfigEntry<float> BarThicknessScale;
        internal static ConfigEntry<bool> CompactMinimapEnabled;
        internal static ConfigEntry<float> MinimapScale;
        internal static ConfigEntry<bool> CompactFoodEnabled;

        // 4. Hide Static Clutter
        internal static ConfigEntry<bool> HideKeyHints;
        internal static ConfigEntry<bool> HideEmptyHotbarSlots;
        internal static ConfigEntry<bool> HideHotbarNumbers;
        internal static ConfigEntry<bool> HideEmptyFoodSlots;
        internal static ConfigEntry<bool> HideForsakenPowerWhenIdle;

        // 5. OLED Pixel-Shift Protection
        internal static ConfigEntry<bool> PixelShiftEnabled;
        internal static ConfigEntry<float> PixelShiftRadius;
        internal static ConfigEntry<float> PixelShiftPeriodSeconds;

        private Harmony _harmony;

        private void Awake()
        {
            Enabled = Config.Bind("1_General", "Enabled", false,
                "Enable Minimal OLED HUD (disabled by default; toggle live anytime via ConfigurationManager F1).");
            PeekKey = Config.Bind("1_General", "PeekKey", KeyCode.LeftAlt,
                "Hold to temporarily reveal all hidden HUD elements (Inventory/Map also reveals the HUD). Set None to disable.");
            GlobalHudOpacity = Config.Bind("1_General", "GlobalHudOpacity", 1.0f,
                new ConfigDescription("Maximum opacity of active HUD elements (1.0 keeps pure #000000 tiles truly black in Linear space; use ColorDimMultiplier to dim bright colors for OLED).",
                    new AcceptableValueRange<float>(0.20f, 1.00f)));
            ColorDimMultiplier = Config.Bind("1_General", "ColorDimMultiplier", 0.74f,
                new ConfigDescription("Luminance multiplier applied to bars, minimap, and icons to reduce static bright pixels.",
                    new AcceptableValueRange<float>(0.35f, 1.00f)));
            SkipInVR = Config.Bind("1_General", "SkipInVR", true,
                "Automatically leave the HUD untouched when playing in VR (VHVR).");

            AutoFadeEnabled = Config.Bind("2_AutoFade", "AutoFadeEnabled", true,
                "Automatically fade out HUD elements when idle/full and reveal them smoothly when needed.");
            FadeSpeed = Config.Bind("2_AutoFade", "FadeSpeed", 4.5f,
                new ConfigDescription("Fade transition speed.",
                    new AcceptableValueRange<float>(1.0f, 15.0f)));
            IdleHideDelay = Config.Bind("2_AutoFade", "IdleHideDelay", 3.5f,
                new ConfigDescription("Seconds to keep an element visible after activity ends before fading out.",
                    new AcceptableValueRange<float>(0.5f, 20.0f)));
            IdleOpacity = Config.Bind("2_AutoFade", "IdleOpacity", 0.0f,
                new ConfigDescription("Opacity of faded idle HUD elements (0.0 = completely hidden / true OLED black).",
                    new AcceptableValueRange<float>(0.0f, 0.50f)));
            AutoFadeHealth = Config.Bind("2_AutoFade", "AutoFadeHealth", true,
                "Hide health bar when full and out of combat; reveals on damage, healing, or nearby hostiles.");
            AutoFadeStamina = Config.Bind("2_AutoFade", "AutoFadeStamina", true,
                "Hide stamina bar when full and idle; reveals on sprint, dodge, swim, attack, or drain.");
            AutoFadeEitr = Config.Bind("2_AutoFade", "AutoFadeEitr", true,
                "Hide eitr bar when full and idle; reveals when casting or recharging.");
            AutoFadeFood = Config.Bind("2_AutoFade", "AutoFadeFood", true,
                "Hide food icons when well-fed and idle; reveals when eating, expiring (<25%), or peeking.");
            AutoFadeHotbar = Config.Bind("2_AutoFade", "AutoFadeHotbar", true,
                "Hide hotbar when idle; reveals briefly on item switch, combat, build mode, or inventory open.");
            AutoFadeMinimap = Config.Bind("2_AutoFade", "AutoFadeMinimap", true,
                "Fade small minimap when idle; reveals on sailing, zooming, events, inventory, or peek.");
            MinimapIdleOpacity = Config.Bind("2_AutoFade", "MinimapIdleOpacity", 0.0f,
                new ConfigDescription("Idle opacity for the small minimap (0.0 = hidden until needed).",
                    new AcceptableValueRange<float>(0.0f, 0.65f)));
            MinimapWakeOnMove = Config.Bind("2_AutoFade", "MinimapWakeOnMove", false,
                "If true, reveal the small minimap while running/moving instead of staying hidden until peek/sailing/zoom.");
            AutoFadeStatusEffects = Config.Bind("2_AutoFade", "AutoFadeStatusEffects", true,
                "Hide long passive buffs (like Rested) when idle; always reveals hazards/debuffs and expiring effects.");
            AutoFadeCrosshair = Config.Bind("2_AutoFade", "AutoFadeCrosshair", true,
                "Hide idle center crosshair dot when not aiming a bow, hovering an interactable, building, or in combat.");

            MinimalistStyleEnabled = Config.Bind("3_MinimalVisuals", "MinimalistStyleEnabled", true,
                "Strip heavy ornate frames, wooden borders, and drop shadows in favor of flat pure-black translucent styling.");
            SlimBarsEnabled = Config.Bind("3_MinimalVisuals", "SlimBarsEnabled", true,
                "Redesign health, stamina, eitr, and adrenaline bars to a sleek slim profile.");
            HideBarNumbers = Config.Bind("3_MinimalVisuals", "HideBarNumbers", true,
                "Hide cramped numeric readouts inside slim health/stamina/eitr bars for a clean OLED bar-only look.");
            BarThicknessScale = Config.Bind("3_MinimalVisuals", "BarThicknessScale", 0.58f,
                new ConfigDescription("Height scale for slim bars.",
                    new AcceptableValueRange<float>(0.35f, 1.00f)));
            CompactMinimapEnabled = Config.Bind("3_MinimalVisuals", "CompactMinimapEnabled", true,
                "Strip ornate minimap border ring, dim map brightness for OLED, and scale down the small minimap.");
            MinimapScale = Config.Bind("3_MinimalVisuals", "MinimapScale", 0.78f,
                new ConfigDescription("Scale of the compact small minimap.",
                    new AcceptableValueRange<float>(0.50f, 1.00f)));
            CompactFoodEnabled = Config.Bind("3_MinimalVisuals", "CompactFoodEnabled", true,
                "Strip ornate food bar frames and use clean compact translucent slots.");

            HideKeyHints = Config.Bind("4_HideClutter", "HideKeyHints", true,
                "Hide vanilla bottom-right key hint overlays.");
            HideEmptyHotbarSlots = Config.Bind("4_HideClutter", "HideEmptyHotbarSlots", true,
                "Hide empty hotbar slots when inventory is closed.");
            HideHotbarNumbers = Config.Bind("4_HideClutter", "HideHotbarNumbers", true,
                "Hide static 1-8 hotkey numbers on hotbar slots.");
            HideEmptyFoodSlots = Config.Bind("4_HideClutter", "HideEmptyFoodSlots", true,
                "Hide empty food slots when inventory is closed.");
            HideForsakenPowerWhenIdle = Config.Bind("4_HideClutter", "HideForsakenPowerWhenIdle", true,
                "Hide the Forsaken Power icon while ready and unused; reveals when active, on cooldown, or peeking.");

            PixelShiftEnabled = Config.Bind("5_OledPixelShift", "PixelShiftEnabled", true,
                "Continuously drift HUD elements by a few pixels along a slow smooth path to prevent OLED burn-in.");
            PixelShiftRadius = Config.Bind("5_OledPixelShift", "PixelShiftRadius", 5.0f,
                new ConfigDescription("Maximum pixel-shift offset in canvas pixels.",
                    new AcceptableValueRange<float>(1.0f, 16.0f)));
            PixelShiftPeriodSeconds = Config.Bind("5_OledPixelShift", "PixelShiftPeriodSeconds", 180.0f,
                new ConfigDescription("Seconds for one full pixel-shift orbit cycle.",
                    new AcceptableValueRange<float>(30.0f, 600.0f)));

            Config.SettingChanged += (_, __) => OledHudController.MarkStyleDirty();

            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll();
        }

        private void OnDestroy()
        {
            OledHudController.RestoreAll();
            _harmony?.UnpatchSelf();
        }
    }
}
