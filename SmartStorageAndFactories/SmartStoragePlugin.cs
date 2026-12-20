using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace SmartStorageAndFactories
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class SmartStoragePlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.wwwubster.smartstorageandfactories";
        public const string PluginName = "Smart Storage And Factories";
        public const string PluginVersion = "1.0.26";

        // 1. Crafting & Storage Access
        internal static ConfigEntry<bool> CraftFromChestsEnabled;
        internal static ConfigEntry<float> CraftingChestRadius;
        internal static ConfigEntry<float> QuickStackRadius;
        internal static ConfigEntry<bool> ShowRequirementChestCount;

        // 2. Hotkeys & Inventory UI
        internal static ConfigEntry<KeyboardShortcut> QuickStackShortcut;
        internal static ConfigEntry<KeyboardShortcut> RestockShortcut;
        internal static ConfigEntry<KeyboardShortcut> LockClickShortcut;
        internal static ConfigEntry<KeyboardShortcut> RestockMarkClickShortcut;
        internal static ConfigEntry<KeyCode> LinkInputKey;
        internal static ConfigEntry<KeyCode> LinkOutputKey;
        internal static ConfigEntry<KeyCode> ToggleAutoOutputKey;
        internal static ConfigEntry<KeyCode> UnlinkKey;
        internal static ConfigEntry<bool> ShowToolbarButtonLabels;

        // 3. Factory Automation
        internal static ConfigEntry<bool> GlobalAutoInputEnabled;
        internal static ConfigEntry<bool> GlobalAutoOutputEnabled;
        internal static ConfigEntry<bool> AllowUnlinkedAutoFallback;
        internal static ConfigEntry<bool> PauseWhenOutputFull;
        internal static ConfigEntry<bool> RequireOutputChestForCooking;
        internal static ConfigEntry<float> FactoryChestRadius;
        internal static ConfigEntry<bool> SmelterAutoEnabled;
        internal static ConfigEntry<bool> KilnAutoEnabled;
        internal static ConfigEntry<int> KilnCoalCap;
        internal static ConfigEntry<bool> KilnRegularWoodOnly;
        internal static ConfigEntry<bool> CookingStationAutoEnabled;
        internal static ConfigEntry<bool> FermenterAutoEnabled;
        internal static ConfigEntry<bool> BeehiveAutoEnabled;
        internal static ConfigEntry<bool> SapCollectorAutoEnabled;
        internal static ConfigEntry<bool> WispSpawnerAutoEnabled;
        internal static ConfigEntry<bool> FireplaceAutoEnabled;
        internal static ConfigEntry<bool> AnimalFeederEnabled;
        internal static ConfigEntry<float> AnimalFeederRadius;

        private Harmony _harmony;

        private void Awake()
        {
            CraftFromChestsEnabled = Config.Bind("1_CraftingAndStorage", "CraftFromChestsEnabled", true,
                "Allow crafting, upgrading, building, and repairing using items from nearby chests.");
            CraftingChestRadius = Config.Bind("1_CraftingAndStorage", "CraftingChestRadius", 40f,
                "Radius in meters to search for chests when crafting or building.");
            QuickStackRadius = Config.Bind("1_CraftingAndStorage", "QuickStackRadius", 40f,
                "Radius in meters for Quick Stack and Restock.");
            ShowRequirementChestCount = Config.Bind("1_CraftingAndStorage", "ShowRequirementChestCount", true,
                "Show combined player + chest item count in crafting/build requirement text.");

            QuickStackShortcut = Config.Bind("2_Hotkeys", "QuickStackShortcut", new KeyboardShortcut(KeyCode.E, KeyCode.LeftShift),
                "Shortcut to quick-stack inventory items into nearby chests (default: Shift+E).");
            RestockShortcut = Config.Bind("2_Hotkeys", "RestockShortcut", new KeyboardShortcut(KeyCode.E, KeyCode.LeftControl),
                "Shortcut to restock marked items from nearby chests (default: Ctrl+E).");
            LockClickShortcut = Config.Bind("2_Hotkeys", "LockClickShortcut", new KeyboardShortcut(KeyCode.LeftAlt),
                "Key(s) held while left-clicking an item to toggle Lock (default: LeftAlt).");
            RestockMarkClickShortcut = Config.Bind("2_Hotkeys", "RestockMarkClickShortcut", new KeyboardShortcut(KeyCode.LeftAlt, KeyCode.LeftControl),
                "Key(s) held while left-clicking an item to toggle Restock-Lock (default: LeftCtrl+LeftAlt).");
            LinkInputKey = Config.Bind("2_Hotkeys", "LinkInputKey", KeyCode.I,
                "Press while looking at a factory to link/unlink Input chests.");
            LinkOutputKey = Config.Bind("2_Hotkeys", "LinkOutputKey", KeyCode.O,
                "Press while looking at a factory to link/unlink Output chests.");
            ToggleAutoOutputKey = Config.Bind("2_Hotkeys", "ToggleAutoOutputKey", KeyCode.U,
                "Press while looking at a factory to toggle Auto-Output ON/OFF for that factory.");
            UnlinkKey = Config.Bind("2_Hotkeys", "UnlinkKey", KeyCode.K,
                "Press while looking at a factory or chest to unlink it, or anywhere else to enter Unlink mode.");
            ShowToolbarButtonLabels = Config.Bind("2_Hotkeys", "ShowToolbarButtonLabels", true,
                "Show short text labels under the inventory toolbar icon buttons (Stock, Restock, Lock, Target, Link).");

            GlobalAutoInputEnabled = Config.Bind("3_Factories", "GlobalAutoInputEnabled", true,
                "Master toggle for automatic pulling into factories from linked/nearby chests.");
            GlobalAutoOutputEnabled = Config.Bind("3_Factories", "GlobalAutoOutputEnabled", true,
                "Master toggle for automatic pushing from factories into linked/nearby chests.");
            AllowUnlinkedAutoFallback = Config.Bind("3_Factories", "AllowUnlinkedAutoFallback", false,
                "Disabled by default so unlinked factories and animals NEVER automatically pull or push items from nearby chests. Set true only if you explicitly want automatic nearby-chest fallback without linking.");
            PauseWhenOutputFull = Config.Bind("3_Factories", "PauseWhenOutputFull", true,
                "When a factory has linked Output chest(s) and Auto-Output is ON, pause pulling from Input if the Output chest has no room for the product.");
            RequireOutputChestForCooking = Config.Bind("3_Factories", "RequireOutputChestForCooking", true,
                "For burning stations (Cooking Stations & Stone Ovens), pause pulling raw food from Input if no Output chest is linked so food cannot burn into Coal.");
            FactoryChestRadius = Config.Bind("3_Factories", "FactoryChestRadius", 12f,
                "Fallback radius in meters when a factory has no explicit linked chests.");

            SmelterAutoEnabled = Config.Bind("3_Factories", "SmelterAutoEnabled", true,
                "Auto-feed & auto-output Smelters, Blast Furnaces, Windmills, Spinning Wheels, and Eitr Refineries.");
            KilnAutoEnabled = Config.Bind("3_Factories", "KilnAutoEnabled", true,
                "Auto-feed & auto-output Charcoal Kilns.");
            KilnCoalCap = Config.Bind("3_Factories", "KilnCoalCap", 200,
                "Pause Charcoal Kiln auto-feed when linked/nearby chests already hold this much Coal (0 = unlimited).");
            KilnRegularWoodOnly = Config.Bind("3_Factories", "KilnRegularWoodOnly", true,
                "Only feed regular Wood (not Fine/Core/Yggdrasil wood) into Charcoal Kilns.");
            CookingStationAutoEnabled = Config.Bind("3_Factories", "CookingStationAutoEnabled", true,
                "Auto-feed & auto-collect Cooking Stations and Stone Ovens.");
            FermenterAutoEnabled = Config.Bind("3_Factories", "FermenterAutoEnabled", true,
                "Auto-feed & auto-collect Fermenters.");
            BeehiveAutoEnabled = Config.Bind("3_Factories", "BeehiveAutoEnabled", true,
                "Auto-collect Honey from Beehives into Output chests.");
            SapCollectorAutoEnabled = Config.Bind("3_Factories", "SapCollectorAutoEnabled", true,
                "Auto-collect Sap from Sap Extractors into Output chests.");
            WispSpawnerAutoEnabled = Config.Bind("3_Factories", "WispSpawnerAutoEnabled", true,
                "Auto-collect spawned Wisps from linked Wisp Fountains into Output chests.");
            FireplaceAutoEnabled = Config.Bind("3_Factories", "FireplaceAutoEnabled", true,
                "Auto-refuel Campfires, Hearths, Bonfires, and Torches from linked/nearby chests.");
            AnimalFeederEnabled = Config.Bind("3_Factories", "AnimalFeederEnabled", true,
                "Allow tamed animals to eat unlocked food from nearby chests.");
            AnimalFeederRadius = Config.Bind("3_Factories", "AnimalFeederRadius", 10f,
                "Radius in meters for tamed animals to eat from nearby chests.");

            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll();
        }

        private void Update()
        {
            Player player = Player.m_localPlayer;
            if (player == null || player.IsDead())
                return;

            FactoryLinkingManager.Update(player);

            if (!player.TakeInput())
                return;

            if (IsShortcutTriggered(QuickStackShortcut.Value))
                QuickStackService.Execute(player);
            else if (IsShortcutTriggered(RestockShortcut.Value))
                RestockService.Execute(player);
        }

        // Unlike BepInEx's strict KeyboardShortcut.IsDown(), allows movement keys (WASD/Space)
        // to be held so sprinting (Shift+W) + E reliably triggers Quick Stack and running + Ctrl+E triggers Restock.
        private static bool IsShortcutTriggered(KeyboardShortcut sc)
        {
            if (sc.MainKey == KeyCode.None || !Input.GetKeyDown(sc.MainKey))
                return false;

            bool needShift = false, needCtrl = false, needAlt = false;
            foreach (KeyCode mod in sc.Modifiers)
            {
                if (mod == KeyCode.LeftShift || mod == KeyCode.RightShift) needShift = true;
                else if (mod == KeyCode.LeftControl || mod == KeyCode.RightControl) needCtrl = true;
                else if (mod == KeyCode.LeftAlt || mod == KeyCode.RightAlt) needAlt = true;
                else if (!Input.GetKey(mod)) return false;
            }

            bool hasShift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            bool hasCtrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            bool hasAlt = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);

            return hasShift == needShift && hasCtrl == needCtrl && hasAlt == needAlt;
        }

        private void OnDestroy()
        {
            FactoryLinkingManager.CleanupVisuals();
            _harmony?.UnpatchSelf();
        }
    }
}
