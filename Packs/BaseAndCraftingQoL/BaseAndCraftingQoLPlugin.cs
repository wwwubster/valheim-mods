using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace BaseAndCraftingQoL
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class BaseAndCraftingQoLPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.wwwubster.baseandcraftingqol";
        public const string PluginName = "Base And Crafting QoL";
        public const string PluginVersion = "1.0.29";

        // 1. Base Optimizer
        internal static ConfigEntry<bool> BaseOptimizerEnabled;
        internal static ConfigEntry<int> MaxShadowLights;
        internal static ConfigEntry<float> ShadowLightDistance;
        internal static ConfigEntry<float> LightFlickerDistance;
        internal static ConfigEntry<float> WearUpdateInterval;
        internal static ConfigEntry<int> MaxWearUpdatesPerFrame;
        internal static ConfigEntry<int> MaxObjectsCreatedPerFrame;

        // 2. Dismantle Vehicles
        internal static ConfigEntry<bool> DismantleVehiclesEnabled;
        internal static ConfigEntry<bool> IgnoreCraftingStationForVehicles;
        internal static ConfigEntry<bool> AllowDismantleWhileOnBoard;
        internal static ConfigEntry<bool> CollectPartsToInventory;

        // 3. Smelter Overfill
        internal static ConfigEntry<bool> SmelterOverfillEnabled;
        internal static ConfigEntry<bool> AllowOverfillOre;
        internal static ConfigEntry<bool> AllowOverfillFuel;

        // 4. Fermenter Timer
        internal static ConfigEntry<bool> FermenterTimerEnabled;
        internal static ConfigEntry<bool> FermenterShowAsPercentage;

        // 5. Safe Idol Upgrade
        internal static ConfigEntry<bool> SafeIdolUpgradeEnabled;

        // 6. Fast Teleport
        internal static ConfigEntry<bool> FastTeleportEnabled;
        internal static ConfigEntry<float> MinFadeDelay;
        internal static ConfigEntry<float> MinDistantWait;

        // 7. Precision Pickaxe
        internal static ConfigEntry<bool> PrecisionMiningEnabled;
        internal static ConfigEntry<float> PrecisionMiningRadius;

        // 8. Friendly Animal Safe Builds
        internal static ConfigEntry<bool> FriendlyAnimalSafeBuildsEnabled;
        internal static ConfigEntry<bool> ProtectBuildingsAndConstructions;
        internal static ConfigEntry<bool> ProtectVehiclesFromFriendlyAnimals;
        internal static ConfigEntry<bool> ProtectPlantedCrops;
        internal static ConfigEntry<bool> IncludePlayerFactionAllies;
        internal static ConfigEntry<bool> AllowDamageWhileRidden;

        // 10. Repair All
        internal static ConfigEntry<bool> RepairAllEnabled;
        internal static ConfigEntry<bool> AutoRepairOnStationOpen;

        // 11. Double Dragon Bed
        internal static ConfigEntry<bool> DoubleDragonBedEnabled;
        internal static ConfigEntry<float> DoubleBedSideOffset;

        // 12. Universal Snap Points
        internal static ConfigEntry<bool> UniversalSnapEnabled;
        internal static ConfigEntry<bool> AddSnapToChests;
        internal static ConfigEntry<bool> IncludePlantsInSnap;
        internal static ConfigEntry<int> SkipIfSnapPointsAtLeast;

        // 13. Blueprints
        internal static ConfigEntry<bool> BlueprintsEnabled;
        internal static ConfigEntry<KeyCode> BlueprintToggleMenuKey;
        internal static ConfigEntry<float> BlueprintCaptureRadius;
        internal static ConfigEntry<float> BlueprintRotationStep;
        internal static ConfigEntry<bool> BlueprintInstantPlaceAll;
        internal static string BlueprintDir => Path.Combine(Paths.ConfigPath, "BaseAndCraftingQoL_Blueprints");

        // 14. Storage Hover Contents
        internal static ConfigEntry<bool> ShowContainerHoverContents;
        internal static ConfigEntry<int> MaxContainerHoverItems;
        internal static ConfigEntry<bool> ShowStorageHoverKeyHint;
        internal static ConfigEntry<KeyCode> ToggleStorageHoverKey;

        // 15. Dismantle Items
        internal static ConfigEntry<bool> DismantleItemsEnabled;
        internal static ConfigEntry<float> DismantleRefundRatio;
        internal static ConfigEntry<bool> DismantleAllowConsumables;

        private Harmony _harmony;
        private float _lightScanTimer;

        private void Awake()
        {
            BaseOptimizerEnabled = Config.Bind("1_BaseOptimizer", "Enabled", true, "Enable zero-visual-loss base frametime optimizations.");
            MaxShadowLights = Config.Bind("1_BaseOptimizer", "MaxShadowLights", 6, "Max nearby base lights allowed to cast shadows.");
            ShadowLightDistance = Config.Bind("1_BaseOptimizer", "ShadowLightDistance", 24f, "Max distance (m) for base light shadows.");
            LightFlickerDistance = Config.Bind("1_BaseOptimizer", "LightFlickerDistance", 35f, "Max distance (m) for LightFlicker updates.");
            WearUpdateInterval = Config.Bind("1_BaseOptimizer", "WearUpdateInterval", 5.0f, "Seconds between WearNTear updates on settled pieces.");
            MaxWearUpdatesPerFrame = Config.Bind("1_BaseOptimizer", "MaxWearUpdatesPerFrame", 30, "Max settled WearNTear updates per frame (0 = unlimited).");
            MaxObjectsCreatedPerFrame = Config.Bind("1_BaseOptimizer", "MaxObjectsCreatedPerFrame", 12, "Max ZNetScene objects instantiated per frame while playing (0 = vanilla).");

            DismantleVehiclesEnabled = Config.Bind("2_DismantleVehicles", "Enabled", true, "Enable dismantling boats and carts without a workbench.");
            IgnoreCraftingStationForVehicles = Config.Bind("2_DismantleVehicles", "IgnoreCraftingStationForVehicles", true, "Dismantle boats and carts anywhere.");
            AllowDismantleWhileOnBoard = Config.Bind("2_DismantleVehicles", "AllowDismantleWhileOnBoard", true, "Allow dismantling a boat while standing on it (blocked if another player is onboard).");
            CollectPartsToInventory = Config.Bind("2_DismantleVehicles", "CollectPartsToInventory", true, "Put dismantled vehicle parts directly into your inventory.");

            SmelterOverfillEnabled = Config.Bind("3_SmelterOverfill", "Enabled", true, "Allow forcing more than 20 items into smelters/kilns/blast furnaces.");
            AllowOverfillOre = Config.Bind("3_SmelterOverfill", "AllowOverfillOre", true, "Allow overfilling ore/processable items.");
            AllowOverfillFuel = Config.Bind("3_SmelterOverfill", "AllowOverfillFuel", true, "Allow overfilling fuel.");

            FermenterTimerEnabled = Config.Bind("4_FermenterTimer", "Enabled", true, "Show remaining fermentation time on Fermenter hover text.");
            FermenterShowAsPercentage = Config.Bind("4_FermenterTimer", "ShowAsPercentage", false, "Show percentage instead of time remaining.");

            SafeIdolUpgradeEnabled = Config.Bind("5_SafeIdolUpgrade", "Enabled", false, "At the Forge of Potential, failed idol upgrades only consume the idol. Disabled by default.");

            FastTeleportEnabled = Config.Bind("7_FastTeleport", "Enabled", true, "Remove artificial 2s/8s portal teleport delays.");
            MinFadeDelay = Config.Bind("7_FastTeleport", "MinFadeDelay", 0.15f, "Initial delay (seconds) before moving to destination.");
            MinDistantWait = Config.Bind("7_FastTeleport", "MinDistantWait", 0.25f, "Minimum wait (seconds) on distant teleports.");

            PrecisionMiningEnabled = Config.Bind("8_PrecisionMining", "Enabled", true, "When a pickaxe swing clips a wall/floor and misses ore, apply a tight aimed fallback hit to MineRock5 chunks in your crosshair.");
            PrecisionMiningRadius = Config.Bind("8_PrecisionMining", "AimRadius", 0.25f, "Spherecast aim radius (m) for hitting recessed MineRock5 ore chunks.");

            FriendlyAnimalSafeBuildsEnabled = Config.Bind("9_FriendlyAnimalSafeBuilds", "Enabled", true, "Prevent tamed and friendly animals from damaging player-created buildings and constructions.");
            ProtectBuildingsAndConstructions = Config.Bind("9_FriendlyAnimalSafeBuilds", "ProtectBuildingsAndConstructions", true, "Protect all player-built pieces (walls, fences, pens, gates, crafting stations, chests, decorations).");
            ProtectVehiclesFromFriendlyAnimals = Config.Bind("9_FriendlyAnimalSafeBuilds", "ProtectVehicles", true, "Protect carts and boats from friendly animal damage.");
            ProtectPlantedCrops = Config.Bind("9_FriendlyAnimalSafeBuilds", "ProtectPlantedCrops", true, "Protect player-planted crops and saplings from being broken by friendly animals.");
            IncludePlayerFactionAllies = Config.Bind("9_FriendlyAnimalSafeBuilds", "IncludePlayerFactionAllies", true, "Also prevent player-allied/summoned friendly creatures (Character.Faction.Players) from damaging player constructions.");
            AllowDamageWhileRidden = Config.Bind("9_FriendlyAnimalSafeBuilds", "AllowDamageWhileRidden", false, "If true, allows a tamed mount to damage player structures while actively ridden by a player.");

            RepairAllEnabled = Config.Bind("10_RepairAll", "Enabled", true, "Repair all repairable items in your inventory in one click at a crafting station.");
            AutoRepairOnStationOpen = Config.Bind("10_RepairAll", "AutoRepairOnStationOpen", false, "Automatically repair all repairable items as soon as you open a crafting station (no click needed). Default is false (one-click Repair button).");

            DoubleDragonBedEnabled = Config.Bind("11_DoubleDragonBed", "Enabled", true, "Allow two players to share and sleep side-by-side in a Dragon Bed (ZDO-synced, vanilla-safe).");
            DoubleBedSideOffset = Config.Bind("11_DoubleDragonBed", "SideOffset", 0.35f, "Lateral offset (m) from center for each player when two players share a Dragon Bed.");

            UniversalSnapEnabled = Config.Bind("12_UniversalSnap", "Enabled", true, "Add native Valheim snap points to build pieces that lack them (chests, furniture, stations, etc.).");
            AddSnapToChests = Config.Bind("12_UniversalSnap", "AddSnapToChests", true, "Add bottom and top corner snap points to chests so they align flush and stack cleanly.");
            IncludePlantsInSnap = Config.Bind("12_UniversalSnap", "IncludePlants", false, "Also add snap points to crops/saplings (off by default).");
            SkipIfSnapPointsAtLeast = Config.Bind("12_UniversalSnap", "SkipIfSnapPointsAtLeast", 4, "Do not add generated snap points to pieces that already have at least this many vanilla snap points.");

            BlueprintsEnabled = Config.Bind("13_Blueprints", "Enabled", true, "Enable saving, previewing, rotating, and placing ghost blueprints.");
            BlueprintToggleMenuKey = Config.Bind("13_Blueprints", "ToggleMenuKey", KeyCode.F8, "Hotkey to toggle the Blueprints window.");
            BlueprintCaptureRadius = Config.Bind("13_Blueprints", "DefaultCaptureRadius", 12f, "Default radius (m) when capturing nearby player-built pieces.");
            BlueprintRotationStep = Config.Bind("13_Blueprints", "RotationStepDegrees", 22.5f, "Angle step in degrees when rotating a blueprint preview.");
            BlueprintInstantPlaceAll = Config.Bind("13_Blueprints", "InstantPlaceAll", false, "If false (default), placing a blueprint spawns buildable ghosts you left-click to build/repair in one by one.");

            ShowContainerHoverContents = Config.Bind("14_StorageHoverContents", "Enabled", true, "Show a compact preview of the top items inside chests, boat holds, and carts on hover (ZDO-cached for multiplayer).");
            MaxContainerHoverItems = Config.Bind("14_StorageHoverContents", "MaxItems", 4, "Maximum number of top items shown in container hover previews.");
            ShowStorageHoverKeyHint = Config.Bind("14_StorageHoverContents", "ShowKeyHint", true, "Show a toggleable bottom-right Valheim KeyHints tooltip (with the big key icon) when hovering storage containers.");
            ToggleStorageHoverKey = Config.Bind("14_StorageHoverContents", "ToggleKey", KeyCode.H, "Hotkey to toggle storage hover contents preview ON/OFF while hovering a chest, boat hold, or cart.");

            DismantleItemsEnabled = Config.Bind("15_DismantleItems", "Enabled", false, "Add a 3rd 'Dismantle' tab to crafting menus to break down unequipped items at their crafting station and refund materials (disabled by default).");
            DismantleRefundRatio = Config.Bind("15_DismantleItems", "RefundRatio", 1.0f, "Fraction of crafting + upgrade materials refunded when dismantling (0.0 - 1.0, default 1.0 = 100%).");
            DismantleAllowConsumables = Config.Bind("15_DismantleItems", "AllowConsumables", false, "Allow dismantling consumable items (food/potions).");

            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll(typeof(OptimizerPatches));
            _harmony.PatchAll(typeof(DismantlePatches));
            _harmony.PatchAll(typeof(SmelterPatches));
            _harmony.PatchAll(typeof(FermenterPatches));
            _harmony.PatchAll(typeof(IdolUpgradePatches));
            _harmony.PatchAll(typeof(TeleportPatches));
            _harmony.PatchAll(typeof(PrecisionMiningPatches));
            _harmony.PatchAll(typeof(FriendlyStructurePatches));
            _harmony.PatchAll(typeof(RepairAllPatches));
            _harmony.PatchAll(typeof(DoubleDragonBedPatches));
            _harmony.PatchAll(typeof(UniversalSnapPatches));
            _harmony.PatchAll(typeof(BlueprintInputPatches));
            _harmony.PatchAll(typeof(StorageHoverPatches));
            _harmony.PatchAll(typeof(StorageKeyHintsPatches));
            _harmony.PatchAll(typeof(DismantleTabAwakePatch));
            _harmony.PatchAll(typeof(DismantleTabOnCraftTabPatch));
            _harmony.PatchAll(typeof(DismantleTabOnUpgradeTabPatch));
            _harmony.PatchAll(typeof(DismantleTabHidePatch));
            _harmony.PatchAll(typeof(DismantleUpdateRecipeListPatch));
            _harmony.PatchAll(typeof(DismantleUpdateRecipePatch));
            _harmony.PatchAll(typeof(DismantleOnCraftPressedPatch));
            BlueprintManager.Initialize();

            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded.");
        }

        private void Update()
        {
            if (BaseOptimizerEnabled.Value)
            {
                OptimizerPatches.ResetFrameBudget();
                _lightScanTimer += Time.unscaledDeltaTime;
                if (_lightScanTimer >= 0.5f)
                {
                    _lightScanTimer = 0f;
                    LightShadowManager.UpdateShadowBudget();
                }
            }
            BlueprintManager.Update();
            StorageHoverPatches.UpdateToggleHotkey();
        }

        private void OnGUI()
        {
            BlueprintManager.DrawGUI();
        }

        private void OnDestroy()
        {
            _harmony?.UnpatchSelf();
        }
    }

    #region 1. Base Optimizer
    internal static class LightShadowManager
    {
        private sealed class ShadowBackup { public LightShadows Original; }
        private static readonly ConditionalWeakTable<Light, ShadowBackup> Backups = new();
        private static readonly List<(Light Light, float DistSq)> Candidates = new(64);

        public static void UpdateShadowBudget()
        {
            Player player = Player.m_localPlayer;
            if (player == null) return;
            List<IMonoUpdater> flickers = LightFlicker.Instances;
            if (flickers == null || flickers.Count == 0) return;

            Vector3 playerPos = player.transform.position;
            float maxDistSq = BaseAndCraftingQoLPlugin.ShadowLightDistance.Value * BaseAndCraftingQoLPlugin.ShadowLightDistance.Value;
            int maxShadows = Math.Max(0, BaseAndCraftingQoLPlugin.MaxShadowLights.Value);
            Candidates.Clear();

            for (int i = 0; i < flickers.Count; i++)
            {
                if (flickers[i] is not LightFlicker lf || lf == null) continue;
                Light light = lf.GetComponent<Light>();
                if (light == null || light.type == LightType.Directional) continue;

                if (!Backups.TryGetValue(light, out ShadowBackup backup))
                {
                    backup = new ShadowBackup { Original = light.shadows };
                    Backups.Add(light, backup);
                }
                if (backup.Original == LightShadows.None) continue;

                float distSq = (lf.transform.position - playerPos).sqrMagnitude;
                if (distSq <= maxDistSq) Candidates.Add((light, distSq));
                else if (light.shadows != LightShadows.None) light.shadows = LightShadows.None;
            }

            if (Candidates.Count > 1) Candidates.Sort((a, b) => a.DistSq.CompareTo(b.DistSq));
            for (int i = 0; i < Candidates.Count; i++)
            {
                Light light = Candidates[i].Light;
                if (i < maxShadows)
                {
                    if (Backups.TryGetValue(light, out ShadowBackup backup) && light.shadows != backup.Original)
                        light.shadows = backup.Original;
                }
                else if (light.shadows != LightShadows.None)
                {
                    light.shadows = LightShadows.None;
                }
            }
        }
    }

    internal static class OptimizerPatches
    {
        private sealed class WearTimer { public float NextAllowedTime; }
        private static readonly ConditionalWeakTable<WearNTear, WearTimer> WearTimers = new();
        private static readonly FieldInfo WearCreateTimeField = AccessTools.Field(typeof(WearNTear), "m_createTime");
        private static readonly FieldInfo WearClearCachedField = AccessTools.Field(typeof(WearNTear), "m_clearCachedSupport");
        private static int _wearUpdatesThisFrame;
        private static int _lastFrame = -1;

        public static void ResetFrameBudget()
        {
            int frame = Time.frameCount;
            if (frame != _lastFrame) { _lastFrame = frame; _wearUpdatesThisFrame = 0; }
        }

        [HarmonyPatch(typeof(WearNTear), nameof(WearNTear.UpdateWear))]
        [HarmonyPrefix]
        private static bool UpdateWearPrefix(WearNTear __instance, float time)
        {
            if (!BaseAndCraftingQoLPlugin.BaseOptimizerEnabled.Value || __instance == null) return true;
            if (WearCreateTimeField != null)
            {
                float createTime = (float)WearCreateTimeField.GetValue(__instance);
                if (createTime < 0f || (time - createTime) <= 35f) return true;
            }
            if (WearClearCachedField != null && (bool)WearClearCachedField.GetValue(__instance)) return true;

            ResetFrameBudget();
            int maxPerFrame = BaseAndCraftingQoLPlugin.MaxWearUpdatesPerFrame.Value;
            if (maxPerFrame > 0 && _wearUpdatesThisFrame >= maxPerFrame) return false;

            if (!WearTimers.TryGetValue(__instance, out WearTimer timer))
            {
                float interval = Math.Max(0.5f, BaseAndCraftingQoLPlugin.WearUpdateInterval.Value);
                float stagger = (Math.Abs(__instance.GetInstanceID()) % 100) * 0.01f * interval;
                timer = new WearTimer { NextAllowedTime = time + stagger };
                WearTimers.Add(__instance, timer);
                return false;
            }
            if (time < timer.NextAllowedTime) return false;
            timer.NextAllowedTime = time + Math.Max(0.5f, BaseAndCraftingQoLPlugin.WearUpdateInterval.Value);
            _wearUpdatesThisFrame++;
            return true;
        }

        [HarmonyPatch(typeof(LightFlicker), nameof(LightFlicker.CustomUpdate))]
        [HarmonyPrefix]
        private static bool LightFlickerUpdatePrefix(LightFlicker __instance)
        {
            if (!BaseAndCraftingQoLPlugin.BaseOptimizerEnabled.Value) return true;
            Player player = Player.m_localPlayer;
            if (player == null || __instance == null) return true;
            float maxDist = BaseAndCraftingQoLPlugin.LightFlickerDistance.Value;
            return maxDist <= 0f || (__instance.transform.position - player.transform.position).sqrMagnitude <= (maxDist * maxDist);
        }

        [HarmonyPatch(typeof(Fireplace), "Awake")]
        [HarmonyPatch(typeof(Smelter), "Awake")]
        [HarmonyPostfix]
        private static void ParticleCullingPostfix(MonoBehaviour __instance)
        {
            if (!BaseAndCraftingQoLPlugin.BaseOptimizerEnabled.Value || __instance == null) return;
            foreach (ParticleSystem ps in __instance.GetComponentsInChildren<ParticleSystem>(true))
            {
                if (ps == null) continue;
                var main = ps.main;
                if (main.cullingMode == ParticleSystemCullingMode.AlwaysSimulate)
                    main.cullingMode = ParticleSystemCullingMode.Automatic;
            }
        }

        [HarmonyPatch(typeof(ZNetScene), "CreateObjectsSorted")]
        [HarmonyPrefix]
        private static void CreateObjectsSortedPrefix(ref int maxCreatedPerFrame) => ClampObjectCreation(ref maxCreatedPerFrame);

        [HarmonyPatch(typeof(ZNetScene), "CreateDistantObjects")]
        [HarmonyPrefix]
        private static void CreateDistantObjectsPrefix(ref int maxCreatedPerFrame) => ClampObjectCreation(ref maxCreatedPerFrame);

        private static void ClampObjectCreation(ref int maxCreatedPerFrame)
        {
            if (!BaseAndCraftingQoLPlugin.BaseOptimizerEnabled.Value || Player.m_localPlayer == null || Player.m_localPlayer.IsTeleporting())
                return;
            int cap = BaseAndCraftingQoLPlugin.MaxObjectsCreatedPerFrame.Value;
            if (cap > 0 && maxCreatedPerFrame > cap) maxCreatedPerFrame = cap;
        }
    }
    #endregion

    #region 2. Dismantle Vehicles
    internal static class DismantlePatches
    {
        private static readonly FieldInfo ShipPlayersField = AccessTools.Field(typeof(Ship), "m_players");
        private static bool _isHammerRemoving;

        private static bool IsVehiclePiece(Piece piece)
        {
            if (piece == null) return false;
            return piece.GetComponentInChildren<Ship>() != null || piece.GetComponentInParent<Ship>() != null
                || piece.GetComponentInChildren<Vagon>() != null || piece.GetComponentInParent<Vagon>() != null;
        }

        [HarmonyPatch(typeof(Piece), "Awake")]
        [HarmonyPostfix]
        private static void PieceAwakePostfix(Piece __instance)
        {
            if (BaseAndCraftingQoLPlugin.DismantleVehiclesEnabled.Value && IsVehiclePiece(__instance))
                __instance.m_canBeRemoved = true;
        }

        [HarmonyPatch(typeof(Piece), nameof(Piece.CanBeRemoved))]
        [HarmonyPostfix]
        private static void PieceCanBeRemovedPostfix(Piece __instance, ref bool __result)
        {
            if (!BaseAndCraftingQoLPlugin.DismantleVehiclesEnabled.Value || !IsVehiclePiece(__instance))
                return;
            Ship ship = __instance.GetComponentInChildren<Ship>() ?? __instance.GetComponentInParent<Ship>();
            if (ship != null)
            {
                bool shipResult = true;
                if (ShipCanBeRemovedPrefix(ship, ref shipResult) == false && !shipResult)
                {
                    __result = false;
                    return;
                }
            }
            __result = true;
        }

        [HarmonyPatch(typeof(Player), "RemovePiece")]
        [HarmonyPrefix]
        private static void RemovePiecePrefix() => _isHammerRemoving = true;

        [HarmonyPatch(typeof(Player), "RemovePiece")]
        [HarmonyPostfix]
        private static void RemovePiecePostfix() => _isHammerRemoving = false;

        [HarmonyPatch(typeof(Player), "CheckCanRemovePiece")]
        [HarmonyPrefix]
        private static bool CheckCanRemovePiecePrefix(Piece piece, ref bool __result)
        {
            if (!BaseAndCraftingQoLPlugin.DismantleVehiclesEnabled.Value || !BaseAndCraftingQoLPlugin.IgnoreCraftingStationForVehicles.Value)
                return true;
            if (IsVehiclePiece(piece)) { __result = true; return false; }
            return true;
        }

        [HarmonyPatch(typeof(Ship), nameof(Ship.CanBeRemoved))]
        [HarmonyPrefix]
        private static bool ShipCanBeRemovedPrefix(Ship __instance, ref bool __result)
        {
            if (!BaseAndCraftingQoLPlugin.DismantleVehiclesEnabled.Value || !BaseAndCraftingQoLPlugin.AllowDismantleWhileOnBoard.Value || __instance == null)
                return true;
            Player local = Player.m_localPlayer;
            if (local == null) return true;
            if (ShipPlayersField?.GetValue(__instance) is List<Player> players)
            {
                foreach (Player p in players)
                    if (p != null && p != local) { __result = false; return false; }
            }
            __result = true;
            return false;
        }

        [HarmonyPatch(typeof(Piece), nameof(Piece.DropResources))]
        [HarmonyPrefix]
        private static bool DropResourcesPrefix(Piece __instance, HitData hitData)
        {
            if (!BaseAndCraftingQoLPlugin.DismantleVehiclesEnabled.Value || !_isHammerRemoving || hitData != null)
                return true;
            if (!BaseAndCraftingQoLPlugin.CollectPartsToInventory.Value || !IsVehiclePiece(__instance))
                return true;

            Player player = Player.m_localPlayer;
            if (player == null || __instance.m_resources == null) return true;
            Inventory inv = player.GetInventory();
            if (inv == null) return true;

            Vector3 dropPos = player.transform.position + player.transform.forward * 0.5f + Vector3.up * 0.5f;
            foreach (Piece.Requirement req in __instance.m_resources)
            {
                if (req == null || req.m_resItem == null || req.m_amount <= 0) continue;
                int remaining = req.m_amount;
                GameObject prefab = req.m_resItem.gameObject;
                if (inv.CanAddItem(prefab, remaining) && inv.AddItem(prefab, remaining)) remaining = 0;
                else while (remaining > 0 && inv.CanAddItem(prefab, 1) && inv.AddItem(prefab, 1)) remaining--;

                if (remaining > 0)
                {
                    ItemDrop.ItemData template = req.m_resItem.m_itemData;
                    int maxStack = Math.Max(1, template.m_shared.m_maxStackSize);
                    while (remaining > 0)
                    {
                        int dropCount = Math.Min(remaining, maxStack);
                        ItemDrop.DropItem(template, dropCount, dropPos, Quaternion.identity);
                        remaining -= dropCount;
                    }
                }
            }
            WearNTear wnt = __instance.GetComponentInParent<WearNTear>() ?? __instance.GetComponentInChildren<WearNTear>();
            if ((wnt == null || wnt.m_destroyedEffect == null || !wnt.m_destroyedEffect.HasEffects())
                && __instance.m_placeEffect != null && __instance.m_placeEffect.HasEffects())
            {
                __instance.m_placeEffect.Create(__instance.transform.position, __instance.transform.rotation, null);
            }
            return false;
        }
    }
    #endregion

    #region 3. Smelter Overfill
    internal static class SmelterPatches
    {
        private static readonly MethodInfo CanAddOreMethod = AccessTools.Method(typeof(SmelterPatches), nameof(CanAddOre));
        private static readonly MethodInfo CanAddFuelMethod = AccessTools.Method(typeof(SmelterPatches), nameof(CanAddFuel));

        public static bool CanAddOre(int queueSize, int maxOre) =>
            (BaseAndCraftingQoLPlugin.SmelterOverfillEnabled.Value && BaseAndCraftingQoLPlugin.AllowOverfillOre.Value) || queueSize < maxOre;

        public static bool CanAddFuel(float fuel, float maxFuelMinusOne) =>
            (BaseAndCraftingQoLPlugin.SmelterOverfillEnabled.Value && BaseAndCraftingQoLPlugin.AllowOverfillFuel.Value) || fuel <= maxFuelMinusOne;

        [HarmonyPatch(typeof(Smelter), "OnAddOre")]
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> OnAddOreTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            var codes = new List<CodeInstruction>(instructions);
            for (int i = 0; i < codes.Count; i++)
            {
                if (codes[i].opcode == OpCodes.Blt_S || codes[i].opcode == OpCodes.Blt)
                {
                    object target = codes[i].operand;
                    codes[i] = new CodeInstruction(OpCodes.Call, CanAddOreMethod);
                    codes.Insert(i + 1, new CodeInstruction(OpCodes.Brtrue, target));
                    break;
                }
            }
            return codes;
        }

        [HarmonyPatch(typeof(Smelter), "OnAddFuel")]
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> OnAddFuelTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            var codes = new List<CodeInstruction>(instructions);
            for (int i = 0; i < codes.Count; i++)
            {
                if (codes[i].opcode == OpCodes.Ble_Un_S || codes[i].opcode == OpCodes.Ble_Un || codes[i].opcode == OpCodes.Ble_S || codes[i].opcode == OpCodes.Ble)
                {
                    object target = codes[i].operand;
                    codes[i] = new CodeInstruction(OpCodes.Call, CanAddFuelMethod);
                    codes.Insert(i + 1, new CodeInstruction(OpCodes.Brtrue, target));
                    break;
                }
            }
            return codes;
        }

        // Also allow overfilling fuel (wood) on Stone Ovens / CookingStations that use fuel.
        [HarmonyPatch(typeof(CookingStation), "OnAddFuelSwitch")]
        [HarmonyPrefix]
        private static void CookingFuelPrefix(CookingStation __instance, out int __state)
        {
            __state = -1;
            if (!BaseAndCraftingQoLPlugin.SmelterOverfillEnabled.Value ||
                !BaseAndCraftingQoLPlugin.AllowOverfillFuel.Value ||
                __instance == null ||
                __instance.m_maxFuel <= 0)
            {
                return;
            }
            __state = __instance.m_maxFuel;
            __instance.m_maxFuel = Math.Max(__state, 99999);
        }

        [HarmonyPatch(typeof(CookingStation), "OnAddFuelSwitch")]
        [HarmonyFinalizer]
        private static Exception CookingFuelFinalizer(CookingStation __instance, int __state, Exception __exception)
        {
            if (__instance != null && __state >= 0)
                __instance.m_maxFuel = __state;
            return __exception;
        }

        // Also allow overfilling fuel on all Fireplaces (campfires, hearths, bonfires, torches, braziers, hot tubs).
        [HarmonyPatch(typeof(Fireplace), nameof(Fireplace.Interact))]
        [HarmonyPrefix]
        private static void FireplaceFuelPrefix(Fireplace __instance, bool hold, out float __state)
        {
            __state = -1f;
            if (hold ||
                !BaseAndCraftingQoLPlugin.SmelterOverfillEnabled.Value ||
                !BaseAndCraftingQoLPlugin.AllowOverfillFuel.Value ||
                __instance == null ||
                __instance.m_maxFuel <= 0f)
            {
                return;
            }
            __state = __instance.m_maxFuel;
            __instance.m_maxFuel = Math.Max(__state, 99999f);
        }

        [HarmonyPatch(typeof(Fireplace), nameof(Fireplace.Interact))]
        [HarmonyFinalizer]
        private static Exception FireplaceFuelFinalizer(Fireplace __instance, float __state, Exception __exception)
        {
            if (__instance != null && __state >= 0f)
                __instance.m_maxFuel = __state;
            return __exception;
        }

        [HarmonyPatch(typeof(Fireplace), nameof(Fireplace.UseItem))]
        [HarmonyPrefix]
        private static void FireplaceUseItemPrefix(Fireplace __instance, out float __state)
        {
            __state = -1f;
            if (!BaseAndCraftingQoLPlugin.SmelterOverfillEnabled.Value ||
                !BaseAndCraftingQoLPlugin.AllowOverfillFuel.Value ||
                __instance == null ||
                __instance.m_maxFuel <= 0f)
            {
                return;
            }
            __state = __instance.m_maxFuel;
            __instance.m_maxFuel = Math.Max(__state, 99999f);
        }

        [HarmonyPatch(typeof(Fireplace), nameof(Fireplace.UseItem))]
        [HarmonyFinalizer]
        private static Exception FireplaceUseItemFinalizer(Fireplace __instance, float __state, Exception __exception)
        {
            if (__instance != null && __state >= 0f)
                __instance.m_maxFuel = __state;
            return __exception;
        }
    }
    #endregion

    #region 4. Fermenter Timer
    internal static class FermenterPatches
    {
        private static readonly MethodInfo GetStatusMethod = AccessTools.Method(typeof(Fermenter), "GetStatus");
        private static readonly MethodInfo GetFermentationTimeMethod = AccessTools.Method(typeof(Fermenter), "GetFermentationTime");

        [HarmonyPatch(typeof(Fermenter), nameof(Fermenter.GetHoverText))]
        [HarmonyPostfix]
        private static void GetHoverTextPostfix(Fermenter __instance, ref string __result)
        {
            if (!BaseAndCraftingQoLPlugin.FermenterTimerEnabled.Value || __instance == null || GetStatusMethod == null || GetFermentationTimeMethod == null)
                return;

            if ((int)GetStatusMethod.Invoke(__instance, null) != 1)
                return;

            double elapsed = (double)GetFermentationTimeMethod.Invoke(__instance, null);
            double duration = Math.Max(1.0, __instance.m_fermentationDuration);
            double remaining = Math.Max(0.0, duration - elapsed);

            if (BaseAndCraftingQoLPlugin.FermenterShowAsPercentage.Value)
            {
                int pct = (int)Math.Min(100.0, Math.Max(0.0, (elapsed / duration) * 100.0));
                __result += $"\n(<color=#FFFF80>{pct}%</color>)";
                return;
            }

            if (remaining <= 0.5)
            {
                string ready = Localization.instance != null ? Localization.instance.Localize("$hud_ready") : "Ready";
                __result += $"\n(<color=#00FF00>{ready}</color>)";
                return;
            }

            TimeSpan t = TimeSpan.FromSeconds(remaining);
            if (t.TotalHours >= 1.0)
                __result += $"\n(<color=#FFFF80>{(int)t.TotalHours:D2}h {t.Minutes:D2}m {t.Seconds:D2}s</color>)";
            else if (t.Minutes > 0)
                __result += $"\n(<color=#FFFF80>{t.Minutes:D2}m {t.Seconds:D2}s</color>)";
            else
                __result += $"\n(<color=#FFFF80>{t.Seconds:D2}s</color>)";
        }
    }
    #endregion

    #region 5. Safe Idol Upgrade
    internal static class IdolUpgradePatches
    {
        private static readonly FieldInfo CraftRecipeField = AccessTools.Field(typeof(InventoryGui), "m_craftRecipe");
        private static readonly FieldInfo CraftUpgradeItemField = AccessTools.Field(typeof(InventoryGui), "m_craftUpgradeItem");
        private static readonly FieldInfo UpgradeSeedsField = AccessTools.Field(typeof(Player), "m_itemUpgradeSeeds");
        private static readonly MethodInfo UpdateCraftingPanelMethod = AccessTools.Method(typeof(InventoryGui), "UpdateCraftingPanel", new[] { typeof(bool) });

        [HarmonyPatch(typeof(InventoryGui), "DoCrafting")]
        [HarmonyPrefix]
        private static bool DoCraftingPrefix(InventoryGui __instance, Player player)
        {
            if (!BaseAndCraftingQoLPlugin.SafeIdolUpgradeEnabled.Value || __instance == null || player == null)
                return true;

            CraftingStation station = player.GetCurrentCraftingStation();
            if (station == null || !station.m_upgrader) return true;

            var recipe = CraftRecipeField?.GetValue(__instance) as Recipe;
            var upgradeItem = CraftUpgradeItemField?.GetValue(__instance) as ItemDrop.ItemData;
            if (recipe == null || upgradeItem == null || recipe.m_item == null || recipe.m_resources == null) return true;

            int nextQuality = upgradeItem.m_quality + 1;
            if (!player.NoCostCheat() && !player.HaveRequirements(recipe, false, nextQuality)) return true;

            Piece.Requirement idolReq = null;
            foreach (Piece.Requirement req in recipe.m_resources)
                if (req != null && req.m_upgraderResource && req.m_resItem != null) { idolReq = req; break; }
            if (idolReq == null) return true;

            int seedKey = recipe.m_item.gameObject.name.GetStableHashCode() + nextQuality;
            var seeds = UpgradeSeedsField?.GetValue(player) as Dictionary<int, int>;
            int previousSeed = 0;
            bool hadPreviousSeed = seeds != null && seeds.TryGetValue(seedKey, out previousSeed);

            float roll = player.GetItemUpgradeChance(seedKey);
            float chance = idolReq.m_resItem.m_itemData.m_shared.m_upgradeChance;

            if (chance >= roll)
            {
                if (seeds != null)
                {
                    if (hadPreviousSeed) seeds[seedKey] = previousSeed;
                    else seeds.Remove(seedKey);
                }
                return true;
            }

            if (!player.NoCostCheat())
            {
                int amount = idolReq.GetAmount(nextQuality);
                if (amount > 0) player.GetInventory().RemoveItem(idolReq.m_resItem.m_itemData.m_shared.m_name, amount);
            }

            station.m_craftItemDoneFailEffects?.Create(player.transform.position, Quaternion.identity);
            string itemName = Localization.instance != null ? Localization.instance.Localize(upgradeItem.m_shared.m_name) : upgradeItem.m_shared.m_name;
            string idolName = Localization.instance != null ? Localization.instance.Localize(idolReq.m_resItem.m_itemData.m_shared.m_name) : idolReq.m_resItem.m_itemData.m_shared.m_name;
            player.Message(MessageHud.MessageType.Center, "Idol upgrade failed! Idol consumed.");
            UpdateCraftingPanelMethod?.Invoke(__instance, new object[] { false });
            return false;
        }
    }
    #endregion

    #region 6. Fast Teleport
    internal static class TeleportPatches
    {
        private static readonly MethodInfo GetFadeDelayMethod = AccessTools.Method(typeof(TeleportPatches), nameof(GetFadeDelay));
        private static readonly MethodInfo GetDistantWaitMethod = AccessTools.Method(typeof(TeleportPatches), nameof(GetDistantWait));
        private static bool _wasTeleporting;

        public static float GetFadeDelay()
        {
            if (!BaseAndCraftingQoLPlugin.FastTeleportEnabled.Value)
                return 2f;
            if (Hud.instance != null && Hud.instance.m_loadingScreen != null && Hud.instance.m_loadingScreen.alpha < 0.99f)
                return 2f;
            return BaseAndCraftingQoLPlugin.MinFadeDelay.Value;
        }
        public static float GetDistantWait() => BaseAndCraftingQoLPlugin.FastTeleportEnabled.Value ? BaseAndCraftingQoLPlugin.MinDistantWait.Value : 8f;

        [HarmonyPatch(typeof(Player), "UpdateTeleport")]
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> UpdateTeleportTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            var codes = new List<CodeInstruction>(instructions);
            for (int i = 0; i < codes.Count; i++)
            {
                if (codes[i].opcode == OpCodes.Ldc_R4 && codes[i].operand is float val)
                {
                    if (val == 2f) codes[i] = new CodeInstruction(OpCodes.Call, GetFadeDelayMethod);
                    else if (val == 8f) codes[i] = new CodeInstruction(OpCodes.Call, GetDistantWaitMethod);
                }
            }
            return codes;
        }

        [HarmonyPatch(typeof(Hud), "UpdateBlackScreen")]
        [HarmonyPostfix]
        private static void UpdateBlackScreenPostfix(Hud __instance, Player player, float dt)
        {
            if (!BaseAndCraftingQoLPlugin.FastTeleportEnabled.Value || __instance == null || player == null)
                return;

            if (player.IsTeleporting())
            {
                _wasTeleporting = true;
                if (__instance.m_loadingScreen != null && __instance.m_loadingScreen.alpha < 1f)
                    __instance.m_loadingScreen.alpha = Mathf.MoveTowards(__instance.m_loadingScreen.alpha, 1f, dt * 8f);
            }
            else if (_wasTeleporting)
            {
                if (__instance.m_teleportingProgress != null && __instance.m_teleportingProgress.activeSelf)
                    __instance.m_teleportingProgress.SetActive(false);

                if (__instance.m_loadingScreen != null && __instance.m_loadingScreen.alpha > 0f)
                {
                    __instance.m_loadingScreen.alpha = Mathf.MoveTowards(__instance.m_loadingScreen.alpha, 0f, dt * 6f);
                    if (__instance.m_loadingScreen.alpha <= 0.001f)
                    {
                        __instance.m_loadingScreen.alpha = 0f;
                        __instance.m_loadingScreen.gameObject.SetActive(false);
                        _wasTeleporting = false;
                    }
                }
                else
                {
                    _wasTeleporting = false;
                }
            }
        }
    }
    #endregion

    #region 7. Precision Pickaxe
    internal static class PrecisionMiningPatches
    {
        private static readonly FieldInfo CharacterField = AccessTools.Field(typeof(Attack), "m_character");
        private static readonly FieldInfo HitSetField = AccessTools.Field(typeof(Attack), "s_hitSet");

        [HarmonyPatch(typeof(Attack), "DoMeleeAttack")]
        [HarmonyPostfix]
        private static void DoMeleeAttackPostfix(Attack __instance)
        {
            if (!BaseAndCraftingQoLPlugin.PrecisionMiningEnabled.Value || __instance == null)
                return;

            Player player = CharacterField?.GetValue(__instance) as Player;
            if (player == null || player != Player.m_localPlayer)
                return;

            ItemDrop.ItemData weapon = __instance.GetWeapon();
            if (weapon == null || weapon.m_shared == null || weapon.m_shared.m_damages.m_pickaxe <= 0f)
                return;

            // If the vanilla swing already hit a MineRock5/MineRock, do nothing.
            if (HitSetField?.GetValue(null) is HashSet<GameObject> hitSet)
            {
                foreach (GameObject go in hitSet)
                {
                    if (go != null && (go.GetComponentInParent<MineRock5>() != null || go.GetComponentInParent<MineRock>() != null))
                        return;
                }
            }

            Vector3 origin = player.GetEyePoint();
            Vector3 dir = GameCamera.instance != null ? GameCamera.instance.transform.forward : player.GetLookDir();
            float range = Mathf.Max(1.8f, __instance.m_attackRange + 0.25f);
            float radius = Mathf.Clamp(BaseAndCraftingQoLPlugin.PrecisionMiningRadius.Value, 0.1f, 0.6f);

            RaycastHit[] hits = Physics.SphereCastAll(origin, radius, dir, range);
            if (hits == null || hits.Length == 0)
                return;

            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (RaycastHit rh in hits)
            {
                if (rh.collider == null) continue;
                MineRock5 rock5 = rh.collider.GetComponentInParent<MineRock5>();
                if (rock5 == null) continue;

                HitData hit = new HitData();
                hit.m_damage = weapon.GetDamage();
                hit.m_point = rh.point == Vector3.zero ? rh.collider.bounds.center : rh.point;
                hit.m_dir = dir;
                hit.m_hitCollider = rh.collider;
                hit.m_toolTier = (short)weapon.m_shared.m_toolTier;
                hit.SetAttacker(player);

                rock5.Damage(hit);
                __instance.m_hitEffect?.Create(hit.m_point, Quaternion.identity, rock5.transform);
                player.RaiseSkill(weapon.m_shared.m_skillType, 1f);
                return;
            }
        }
    }
    #endregion

    #region 8. Friendly Animal Safe Builds
    internal static class FriendlyStructurePatches
    {
        public static bool ShouldBlockDamage(Component target, HitData hit)
        {
            if (!BaseAndCraftingQoLPlugin.FriendlyAnimalSafeBuildsEnabled.Value || target == null || hit == null)
                return false;

            if (!IsProtectedConstruction(target))
                return false;

            return IsFriendlyAnimalHit(hit);
        }

        public static bool IsProtectedConstruction(Component target)
        {
            if (target == null)
                return false;

            if (BaseAndCraftingQoLPlugin.ProtectVehiclesFromFriendlyAnimals.Value)
            {
                if (target.GetComponentInParent<Ship>() != null || target.GetComponentInParent<Vagon>() != null)
                    return true;
            }

            Piece piece = target.GetComponent<Piece>() ?? target.GetComponentInParent<Piece>();
            Plant plant = target.GetComponent<Plant>() ?? target.GetComponentInParent<Plant>();

            if (plant != null)
                return BaseAndCraftingQoLPlugin.ProtectPlantedCrops.Value;

            if (piece != null && IsPlayerCreatedPiece(piece))
                return BaseAndCraftingQoLPlugin.ProtectBuildingsAndConstructions.Value;

            return false;
        }

        private static bool IsPlayerCreatedPiece(Piece piece)
        {
            if (piece == null)
                return false;

            if (piece.IsPlacedByPlayer())
                return true;

            ZNetView nview = piece.GetComponent<ZNetView>();
            ZDO zdo = nview != null && nview.IsValid() ? nview.GetZDO() : null;
            return zdo != null && zdo.GetLong(ZDOVars.s_creator, 0L) != 0L;
        }

        public static bool IsFriendlyAnimalHit(HitData hit)
        {
            if (hit == null || hit.m_attacker.IsNone())
                return false;

            Character attacker = hit.GetAttacker();
            if (attacker != null)
            {
                if (attacker.IsPlayer())
                    return false;

                bool isFriendly = attacker.IsTamed() ||
                                  (BaseAndCraftingQoLPlugin.IncludePlayerFactionAllies.Value &&
                                   attacker.GetFaction() == Character.Faction.Players);

                if (!isFriendly)
                    return false;

                if (BaseAndCraftingQoLPlugin.AllowDamageWhileRidden.Value)
                {
                    Sadle saddle = attacker.GetComponentInChildren<Sadle>();
                    if (saddle != null && saddle.HaveValidUser())
                        return false;
                }

                return true;
            }

            if (ZDOMan.instance != null)
            {
                ZDO attackerZdo = ZDOMan.instance.GetZDO(hit.m_attacker);
                if (attackerZdo != null && attackerZdo.GetBool(ZDOVars.s_tamed, false))
                    return true;
            }

            return false;
        }

        [HarmonyPatch(typeof(WearNTear), nameof(WearNTear.Damage))]
        [HarmonyPrefix]
        private static bool WearNTearDamagePrefix(WearNTear __instance, HitData hit)
        {
            return !ShouldBlockDamage(__instance, hit);
        }

        [HarmonyPatch(typeof(WearNTear), "RPC_Damage")]
        [HarmonyPrefix]
        private static bool WearNTearRpcDamagePrefix(WearNTear __instance, HitData hit)
        {
            return !ShouldBlockDamage(__instance, hit);
        }

        [HarmonyPatch(typeof(Destructible), nameof(Destructible.Damage))]
        [HarmonyPrefix]
        private static bool DestructibleDamagePrefix(Destructible __instance, HitData hit)
        {
            return !ShouldBlockDamage(__instance, hit);
        }

        [HarmonyPatch(typeof(Destructible), "RPC_Damage")]
        [HarmonyPrefix]
        private static bool DestructibleRpcDamagePrefix(Destructible __instance, HitData hit)
        {
            return !ShouldBlockDamage(__instance, hit);
        }
    }
    #endregion

    #region 10. Repair All
    internal static class RepairAllPatches
    {
        private static readonly MethodInfo CanRepairMethod = AccessTools.Method(typeof(InventoryGui), "CanRepair", new[] { typeof(ItemDrop.ItemData) });
        private static readonly MethodInfo UpdateCraftingPanelMethod = AccessTools.Method(typeof(InventoryGui), "UpdateCraftingPanel", new[] { typeof(bool) });

        private static bool CanRepair(InventoryGui gui, ItemDrop.ItemData item)
        {
            return CanRepairMethod != null && (bool)CanRepairMethod.Invoke(gui, new object[] { item });
        }

        private static int RepairAllItems(InventoryGui gui, Player player, CraftingStation station)
        {
            if (gui == null || player == null || CanRepairMethod == null)
                return 0;

            var worn = new List<ItemDrop.ItemData>();
            player.GetInventory().GetWornItems(worn);
            int repaired = 0;
            foreach (ItemDrop.ItemData item in worn)
            {
                if (!CanRepair(gui, item))
                    continue;

                player.RaiseSkill(Skills.SkillType.Crafting, 1f - item.m_durability / item.GetMaxDurability());
                item.m_durability = item.GetMaxDurability();
                if (station != null)
                    station.m_repairItemDoneEffects.Create(station.transform.position, Quaternion.identity);
                repaired++;
            }
            return repaired;
        }

        [HarmonyPatch(typeof(InventoryGui), "RepairOneItem")]
        [HarmonyPrefix]
        private static bool RepairOneItemPrefix(InventoryGui __instance)
        {
            if (!BaseAndCraftingQoLPlugin.RepairAllEnabled.Value || Player.m_localPlayer == null)
                return true;

            Player p = Player.m_localPlayer;
            CraftingStation station = p.GetCurrentCraftingStation();
            if ((station == null && !p.NoCostCheat()) || (station != null && !station.CheckUsable(p, false)))
                return true;

            RepairAllItems(__instance, p, station);
            return false;
        }

        [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.Show))]
        [HarmonyPostfix]
        private static void ShowPostfix(InventoryGui __instance)
        {
            if (!BaseAndCraftingQoLPlugin.RepairAllEnabled.Value ||
                !BaseAndCraftingQoLPlugin.AutoRepairOnStationOpen.Value ||
                Player.m_localPlayer == null)
            {
                return;
            }

            Player p = Player.m_localPlayer;
            CraftingStation station = p.GetCurrentCraftingStation();
            if (station == null || !station.CheckUsable(p, false))
                return;

            int repaired = RepairAllItems(__instance, p, station);
            if (repaired > 0)
            {
                UpdateCraftingPanelMethod?.Invoke(__instance, new object[] { false });
                p.Message(MessageHud.MessageType.TopLeft, $"Auto-repaired {repaired} item(s)");
            }
        }
    }
    #endregion

    #region 11. Double Dragon Bed
    internal static class DoubleDragonBedPatches
    {
        private const string Owner2IdKey = "BCQ_BedOwner2";
        private const string Owner2NameKey = "BCQ_BedOwner2Name";
        private const string Slot1Name = "BCQ_SpawnPoint1";
        private const string Slot2Name = "BCQ_SpawnPoint2";

        private static readonly MethodInfo CheckExposureMethod = AccessTools.Method(typeof(Bed), "CheckExposure", new[] { typeof(Player) });
        private static readonly MethodInfo CheckEnemiesMethod = AccessTools.Method(typeof(Bed), "CheckEnemies", new[] { typeof(Player) });
        private static readonly MethodInfo CheckFireMethod = AccessTools.Method(typeof(Bed), "CheckFire", new[] { typeof(Player) });
        private static readonly MethodInfo CheckWetMethod = AccessTools.Method(typeof(Bed), "CheckWet", new[] { typeof(Player) });
        private static readonly FieldInfo NViewField = AccessTools.Field(typeof(Bed), "m_nview");

        private static ZNetView GetNView(Bed bed)
        {
            if (bed == null) return null;
            return NViewField != null ? NViewField.GetValue(bed) as ZNetView : bed.GetComponent<ZNetView>();
        }

        private static bool IsDragonBed(Bed bed)
        {
            if (bed == null) return false;
            string name = bed.gameObject.name;
            return !string.IsNullOrEmpty(name) && name.IndexOf("bed02", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static long GetOwner1(ZNetView nview) => nview.GetZDO().GetLong(ZDOVars.s_owner, 0L);
        private static string GetOwner1Name(ZNetView nview) => nview.GetZDO().GetString(ZDOVars.s_ownerName, string.Empty);
        private static long GetOwner2(ZNetView nview) => nview.GetZDO().GetLong(Owner2IdKey, 0L);
        private static string GetOwner2Name(ZNetView nview) => nview.GetZDO().GetString(Owner2NameKey, string.Empty);

        private static Transform GetOrCreateSlot(Bed bed, string slotName, float localXOffset)
        {
            Transform basePt = bed.m_spawnPoint != null ? bed.m_spawnPoint : bed.transform;
            Transform existing = bed.transform.Find(slotName);
            if (existing == null)
            {
                var go = new GameObject(slotName);
                existing = go.transform;
                existing.SetParent(bed.transform, false);
            }
            // Offset along the bed's local X axis relative to the original spawn point.
            Vector3 localPos = bed.transform.InverseTransformPoint(basePt.position);
            localPos.x += localXOffset;
            existing.localPosition = localPos;
            existing.rotation = basePt.rotation;
            return existing;
        }

        private static bool CheckCanSleep(Bed bed, Player player)
        {
            if (CheckExposureMethod != null && !(bool)CheckExposureMethod.Invoke(bed, new object[] { player }))
                return false;
            if (CheckEnemiesMethod != null && !(bool)CheckEnemiesMethod.Invoke(bed, new object[] { player }))
                return false;
            if (CheckFireMethod != null && !(bool)CheckFireMethod.Invoke(bed, new object[] { player }))
                return false;
            if (CheckWetMethod != null && !(bool)CheckWetMethod.Invoke(bed, new object[] { player }))
                return false;
            return true;
        }

        [HarmonyPatch(typeof(Bed), nameof(Bed.Interact))]
        [HarmonyPrefix]
        private static bool InteractPrefix(Bed __instance, Humanoid human, bool repeat, ref bool __result)
        {
            if (!BaseAndCraftingQoLPlugin.DoubleDragonBedEnabled.Value || repeat || !IsDragonBed(__instance))
                return true;

            Player player = human as Player;
            if (player == null)
                return true;

            ZNetView nview = GetNView(__instance);
            if (nview == null || !nview.IsValid())
                return true;

            long myId = player.GetPlayerID();
            long owner1 = GetOwner1(nview);
            long owner2 = GetOwner2(nview);
            float offset = Mathf.Clamp(BaseAndCraftingQoLPlugin.DoubleBedSideOffset.Value, 0f, 0.8f);

            // Empty bed -> let vanilla claim slot 1.
            if (owner1 == 0L)
                return true;

            // Player is Owner 1 -> if a 2nd player shares this bed, sleep on the left side.
            if (owner1 == myId)
            {
                if (owner2 == 0L)
                    return true;

                if (!CheckCanSleep(__instance, player))
                {
                    __result = false;
                    return false;
                }

                Transform slot1 = GetOrCreateSlot(__instance, Slot1Name, -offset);
                player.AttachStart(slot1, __instance.gameObject, false, true, false, "attach_bed", Vector3.zero);
                __result = true;
                return false;
            }

            // Player is already Owner 2 -> sleep on the right side.
            if (owner2 == myId)
            {
                if (!CheckCanSleep(__instance, player))
                {
                    __result = false;
                    return false;
                }

                Transform slot2 = GetOrCreateSlot(__instance, Slot2Name, offset);
                player.AttachStart(slot2, __instance.gameObject, false, true, false, "attach_bed", Vector3.zero);
                __result = true;
                return false;
            }

            // Slot 2 is empty -> claim the 2nd spot!
            if (owner2 == 0L)
            {
                if (!nview.IsOwner())
                    nview.ClaimOwnership();

                nview.GetZDO().Set(Owner2IdKey, myId);
                nview.GetZDO().Set(Owner2NameKey, player.GetPlayerName());

                Transform slot2 = GetOrCreateSlot(__instance, Slot2Name, offset);
                Game.instance?.GetPlayerProfile()?.SetCustomSpawnPoint(slot2.position);
                player.Message(MessageHud.MessageType.Center, "Claimed bed (2/2)");
                __result = true;
                return false;
            }

            // Both spots are taken.
            player.Message(MessageHud.MessageType.Center, "Dragon bed is full (2/2)");
            __result = false;
            return false;
        }

        [HarmonyPatch(typeof(Bed), nameof(Bed.GetHoverText))]
        [HarmonyPostfix]
        private static void GetHoverTextPostfix(Bed __instance, ref string __result)
        {
            if (!BaseAndCraftingQoLPlugin.DoubleDragonBedEnabled.Value || !IsDragonBed(__instance))
                return;

            Player player = Player.m_localPlayer;
            ZNetView nview = GetNView(__instance);
            if (player == null || nview == null || !nview.IsValid())
                return;

            long myId = player.GetPlayerID();
            long owner1 = GetOwner1(nview);
            long owner2 = GetOwner2(nview);
            if (owner1 == 0L)
                return;

            string name1 = GetOwner1Name(nview);
            string name2 = GetOwner2Name(nview);
            string key = Localization.instance != null ? Localization.instance.Localize("[<color=yellow><b>$KEY_Use</b></color>]") : "[<color=yellow><b>E</b></color>]";

            if (owner2 == 0L)
            {
                __result += " <color=#90EE90>(1/2)</color>";
                if (myId != owner1)
                    __result += $"\n{key} Claim 2nd spot";
            }
            else
            {
                string title = $"{name1} & {name2} <color=#90EE90>(2/2)</color>";
                if (myId == owner1 || myId == owner2)
                    __result = $"{title}\n{key} Sleep";
                else
                    __result = $"{title}\nBed full";
            }
        }
    }
    #endregion
}
