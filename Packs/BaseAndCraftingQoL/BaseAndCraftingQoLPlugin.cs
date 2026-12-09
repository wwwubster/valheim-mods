using System;
using System.Collections.Generic;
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
        public const string PluginVersion = "1.0.8";

        // 1. Base Optimizer
        internal static ConfigEntry<bool> BaseOptimizerEnabled;
        internal static ConfigEntry<int> MaxShadowLights;
        internal static ConfigEntry<float> ShadowLightDistance;
        internal static ConfigEntry<float> LightFlickerDistance;
        internal static ConfigEntry<float> WearUpdateInterval;
        internal static ConfigEntry<int> MaxWearUpdatesPerFrame;
        internal static ConfigEntry<int> MaxSmokeCount;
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

        // 6. Hot Tub Buff
        internal static ConfigEntry<bool> HotTubBuffEnabled;
        internal static ConfigEntry<bool> RequireHotTubLit;
        internal static ConfigEntry<float> HotTubSoakRadius;

        // 7. Fast Teleport
        internal static ConfigEntry<bool> FastTeleportEnabled;
        internal static ConfigEntry<float> MinFadeDelay;
        internal static ConfigEntry<float> MinDistantWait;

        private Harmony _harmony;
        private float _lightScanTimer;

        private void Awake()
        {
            BaseOptimizerEnabled = Config.Bind("1_BaseOptimizer", "Enabled", true, "Enable base frametime optimizations.");
            MaxShadowLights = Config.Bind("1_BaseOptimizer", "MaxShadowLights", 4, "Max nearby base lights allowed to cast shadows.");
            ShadowLightDistance = Config.Bind("1_BaseOptimizer", "ShadowLightDistance", 20f, "Max distance (m) for base light shadows.");
            LightFlickerDistance = Config.Bind("1_BaseOptimizer", "LightFlickerDistance", 35f, "Max distance (m) for LightFlicker updates.");
            WearUpdateInterval = Config.Bind("1_BaseOptimizer", "WearUpdateInterval", 5.0f, "Seconds between WearNTear updates on settled pieces.");
            MaxWearUpdatesPerFrame = Config.Bind("1_BaseOptimizer", "MaxWearUpdatesPerFrame", 30, "Max settled WearNTear updates per frame (0 = unlimited).");
            MaxSmokeCount = Config.Bind("1_BaseOptimizer", "MaxSmokeCount", 30, "Soft cap on active smoke spheres.");
            MaxObjectsCreatedPerFrame = Config.Bind("1_BaseOptimizer", "MaxObjectsCreatedPerFrame", 10, "Max ZNetScene objects instantiated per frame while playing (0 = vanilla).");

            DismantleVehiclesEnabled = Config.Bind("2_DismantleVehicles", "Enabled", true, "Enable dismantling boats and carts without a workbench.");
            IgnoreCraftingStationForVehicles = Config.Bind("2_DismantleVehicles", "IgnoreCraftingStationForVehicles", true, "Dismantle boats and carts anywhere.");
            AllowDismantleWhileOnBoard = Config.Bind("2_DismantleVehicles", "AllowDismantleWhileOnBoard", true, "Allow dismantling a boat while standing on it (blocked if another player is onboard).");
            CollectPartsToInventory = Config.Bind("2_DismantleVehicles", "CollectPartsToInventory", true, "Put dismantled vehicle parts directly into your inventory.");

            SmelterOverfillEnabled = Config.Bind("3_SmelterOverfill", "Enabled", true, "Allow forcing more than 20 items into smelters/kilns/blast furnaces.");
            AllowOverfillOre = Config.Bind("3_SmelterOverfill", "AllowOverfillOre", true, "Allow overfilling ore/processable items.");
            AllowOverfillFuel = Config.Bind("3_SmelterOverfill", "AllowOverfillFuel", true, "Allow overfilling fuel.");

            FermenterTimerEnabled = Config.Bind("4_FermenterTimer", "Enabled", true, "Show remaining fermentation time on Fermenter hover text.");
            FermenterShowAsPercentage = Config.Bind("4_FermenterTimer", "ShowAsPercentage", false, "Show percentage instead of time remaining.");

            SafeIdolUpgradeEnabled = Config.Bind("5_SafeIdolUpgrade", "Enabled", true, "At the Forge of Potential, failed idol upgrades only consume the idol.");

            HotTubBuffEnabled = Config.Bind("6_HotTubBuff", "Enabled", true, "Enable Hot Tub granting your highest achieved Comfort.");
            RequireHotTubLit = Config.Bind("6_HotTubBuff", "RequireHotTubLit", true, "Require the hot tub to be lit.");
            HotTubSoakRadius = Config.Bind("6_HotTubBuff", "SoakRadius", 2.5f, "Horizontal soak detection radius (m) from the hot tub center.");

            FastTeleportEnabled = Config.Bind("7_FastTeleport", "Enabled", true, "Remove artificial 2s/8s portal teleport delays.");
            MinFadeDelay = Config.Bind("7_FastTeleport", "MinFadeDelay", 0.15f, "Initial delay (seconds) before moving to destination.");
            MinDistantWait = Config.Bind("7_FastTeleport", "MinDistantWait", 0.25f, "Minimum wait (seconds) on distant teleports.");

            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll(typeof(OptimizerPatches));
            _harmony.PatchAll(typeof(DismantlePatches));
            _harmony.PatchAll(typeof(SmelterPatches));
            _harmony.PatchAll(typeof(FermenterPatches));
            _harmony.PatchAll(typeof(IdolUpgradePatches));
            _harmony.PatchAll(typeof(HotTubPatches));
            _harmony.PatchAll(typeof(TeleportPatches));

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
        private static readonly FieldInfo SmokeFadeTimeField = AccessTools.Field(typeof(Smoke), "m_fadetime");
        private static readonly FieldInfo SmokeTimeField = AccessTools.Field(typeof(Smoke), "m_time");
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

        [HarmonyPatch(typeof(Smoke), "Awake")]
        [HarmonyPostfix]
        private static void SmokeAwakePostfix(Smoke __instance)
        {
            if (!BaseAndCraftingQoLPlugin.BaseOptimizerEnabled.Value || __instance == null) return;
            int cap = BaseAndCraftingQoLPlugin.MaxSmokeCount.Value;
            if (cap > 0 && Smoke.GetTotalSmoke() > cap)
            {
                SmokeTimeField?.SetValue(__instance, 1.5f);
                SmokeFadeTimeField?.SetValue(__instance, 0.75f);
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
            player.Message(MessageHud.MessageType.Center, $"Upgrade failed! {idolName} was consumed, {itemName} is safe.");
            UpdateCraftingPanelMethod?.Invoke(__instance, new object[] { false });
            return false;
        }
    }
    #endregion

    #region 6. Hot Tub Buff
    internal static class HotTubTracker
    {
        private const string MaxComfortKey = "HotTub_MaxAchievedComfort";
        private static readonly List<Fireplace> ActiveHotTubs = new();
        private static Chair _satChair;

        public static bool IsHotTubObject(Component comp)
        {
            if (comp == null) return false;
            if (!string.IsNullOrEmpty(comp.name) && comp.name.IndexOf("bathtub", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (comp.transform.root != null && comp.transform.root.name.IndexOf("bathtub", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            Piece piece = comp.GetComponentInParent<Piece>();
            return piece != null && !string.IsNullOrEmpty(piece.m_name) && piece.m_name.IndexOf("bathtub", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static void RegisterFireplace(Fireplace fp)
        {
            if (fp != null && IsHotTubObject(fp) && !ActiveHotTubs.Contains(fp)) ActiveHotTubs.Add(fp);
        }

        public static void SetSatChair(Chair chair) => _satChair = chair;

        public static int UpdateAndGetMaxComfort(Player player, int currentComfort)
        {
            if (player == null || player.m_customData == null)
                return currentComfort;

            int storedMax = currentComfort;
            if (player.m_customData.TryGetValue(MaxComfortKey, out string raw) && int.TryParse(raw, out int parsed))
                storedMax = parsed;

            if (currentComfort > storedMax)
            {
                storedMax = currentComfort;
                player.m_customData[MaxComfortKey] = storedMax.ToString();
            }
            else if (!player.m_customData.ContainsKey(MaxComfortKey))
            {
                player.m_customData[MaxComfortKey] = storedMax.ToString();
            }

            return storedMax;
        }

        public static bool IsPlayerInHotTub(Player player)
        {
            if (player == null) return false;
            bool requireLit = BaseAndCraftingQoLPlugin.RequireHotTubLit.Value;

            if (player.IsAttached() && _satChair != null && IsHotTubObject(_satChair))
            {
                if (!requireLit) return true;
                Fireplace fp = _satChair.GetComponentInParent<Fireplace>();
                if (fp != null && fp.IsBurning()) return true;
            }

            ActiveHotTubs.RemoveAll(f => f == null);
            float radius = Math.Max(0.5f, BaseAndCraftingQoLPlugin.HotTubSoakRadius.Value);
            Vector3 playerPos = player.transform.position;

            foreach (Fireplace fp in ActiveHotTubs)
            {
                if (requireLit)
                {
                    ZNetView nv = fp.GetComponentInParent<ZNetView>();
                    bool hasFuel = nv != null && nv.IsValid() && nv.GetZDO().GetFloat(ZDOVars.s_fuel, 0f) > 0f;
                    if (!fp.IsBurning() && !hasFuel)
                        continue;
                }
                Piece piece = fp.GetComponentInParent<Piece>();
                Vector3 tubCenter = piece != null ? piece.transform.position : fp.transform.position;
                if (Utils.DistanceXZ(playerPos, tubCenter) <= radius && Mathf.Abs(playerPos.y - tubCenter.y) <= 2.2f)
                    return true;
            }
            return false;
        }
    }

    internal static class HotTubPatches
    {
        [HarmonyPatch(typeof(Fireplace), "Awake")]
        [HarmonyPostfix]
        private static void FireplaceAwakePostfix(Fireplace __instance) => HotTubTracker.RegisterFireplace(__instance);

        [HarmonyPatch(typeof(Chair), nameof(Chair.Interact))]
        [HarmonyPostfix]
        private static void ChairInteractPostfix(Chair __instance, Humanoid human, bool __result)
        {
            if (__result && human == Player.m_localPlayer) HotTubTracker.SetSatChair(__instance);
        }

        [HarmonyPatch(typeof(SE_Rested), nameof(SE_Rested.CalculateComfortLevel), new[] { typeof(Player) })]
        [HarmonyPostfix]
        private static void CalculateComfortLevelPlayerPostfix(Player player, ref int __result)
        {
            ApplyHotTubComfort(player, ref __result);
        }

        [HarmonyPatch(typeof(SE_Rested), nameof(SE_Rested.CalculateComfortLevel), new[] { typeof(bool), typeof(Vector3) })]
        [HarmonyPostfix]
        private static void CalculateComfortLevelPosPostfix(ref int __result)
        {
            ApplyHotTubComfort(Player.m_localPlayer, ref __result);
        }

        private static void ApplyHotTubComfort(Player player, ref int __result)
        {
            if (!BaseAndCraftingQoLPlugin.HotTubBuffEnabled.Value || player == null || player != Player.m_localPlayer)
                return;

            int maxComfort = HotTubTracker.UpdateAndGetMaxComfort(player, __result);
            if (HotTubTracker.IsPlayerInHotTub(player) && maxComfort > __result)
                __result = maxComfort;
        }
    }
    #endregion

    #region 7. Fast Teleport
    internal static class TeleportPatches
    {
        private static readonly MethodInfo GetFadeDelayMethod = AccessTools.Method(typeof(TeleportPatches), nameof(GetFadeDelay));
        private static readonly MethodInfo GetDistantWaitMethod = AccessTools.Method(typeof(TeleportPatches), nameof(GetDistantWait));

        public static float GetFadeDelay() => BaseAndCraftingQoLPlugin.FastTeleportEnabled.Value ? BaseAndCraftingQoLPlugin.MinFadeDelay.Value : 2f;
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
    }
    #endregion
}
