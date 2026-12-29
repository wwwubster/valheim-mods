using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameplayAndCombatQoL
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class GameplayAndCombatQoLPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.wwwubster.gameplayandcombatqol";
        public const string PluginName = "Gameplay And Combat QoL";
        public const string PluginVersion = "1.0.45";

        // 1. Forsaken Power Selector
        internal static ConfigEntry<bool> ForsakenEnabled;
        internal static ConfigEntry<bool> RequireSpawnStoneActivation;
        internal static ConfigEntry<bool> AllowSwitchWhileOnCooldown;
        internal static ConfigEntry<bool> AllowPopWhenEncumberedOrNoStamina;
        internal static ConfigEntry<bool> SleepAdvancesPowerCooldown;
        internal static ConfigEntry<float> ButtonOffsetX;
        internal static ConfigEntry<float> ButtonOffsetY;

        // 2. Attack Cancel
        internal static ConfigEntry<bool> AttackCancelEnabled;
        internal static ConfigEntry<bool> CancelOnBlock;
        internal static ConfigEntry<bool> CancelOnDodge;
        internal static ConfigEntry<bool> CancelOnJump;
        internal static ConfigEntry<KeyCode> CancelHotkey;

        // 3. Auto Re-equip Swim
        internal static ConfigEntry<bool> AutoReequipSwimEnabled;
        internal static ConfigEntry<float> ReequipDelay;
        internal static ConfigEntry<bool> TriggerEquipEffects;

        // 4. Status DoT Survival
        internal static ConfigEntry<bool> StatusDotSurvivalEnabled;
        internal static ConfigEntry<float> MinimumHP;
        internal static ConfigEntry<bool> ProtectPoison;
        internal static ConfigEntry<bool> ProtectBurning;
        internal static ConfigEntry<bool> ProtectFreezing;
        internal static ConfigEntry<bool> ProtectSmoke;

        // 5. Skill Recovery & Peak
        internal static ConfigEntry<bool> SkillRecoveryEnabled;
        internal static ConfigEntry<float> RecoveryXPMultiplier;

        // 6. Floating Items
        internal static ConfigEntry<bool> AllItemsFloatEnabled;

        // 7. Dodge Roll Fall Avoidance
        internal static ConfigEntry<bool> DodgeRollFallAvoidanceEnabled;
        internal static ConfigEntry<float> AirDodgeBufferSeconds;
        internal static ConfigEntry<float> AirDodgeStartHeight;
        internal static ConfigEntry<float> DodgeFallNoDamageMaxHeight;
        internal static ConfigEntry<float> DodgeFallHighMultiplier;
        internal static ConfigEntry<bool> SlopeDodgeStickEnabled;

        // 8. Staged Crossbow Reload
        internal static ConfigEntry<bool> StagedCrossbowReloadEnabled;
        internal static ConfigEntry<int> CrossbowReloadStages;
        internal static ConfigEntry<bool> KeepLoadedBoltOnHolster;

        // 9. Retrievable Arrows
        internal static ConfigEntry<bool> RetrievableArrowsEnabled;
        internal static ConfigEntry<float> ArrowRecoveryChance;

        // 10. Bow Out-of-Stamina Auto-Fire
        internal static ConfigEntry<bool> BowOutOfStaminaFireEnabled;

        // 11. Auto-Equip Shield (VR-safe replacement for ShieldMeBruh)
        internal static ConfigEntry<bool> AutoEquipShieldEnabled;
        internal static ConfigEntry<bool> AutoEquipShieldRememberLast;

        // 12. Stop, Drop, and Roll
        internal static ConfigEntry<bool> StopDropAndRollEnabled;
        internal static ConfigEntry<float> StopDropAndRollOldBurnSeconds;
        internal static ConfigEntry<float> StopDropAndRollFreshFraction;
        internal static ConfigEntry<float> StopDropAndRollHeavyDamageRef;
        internal static ConfigEntry<float> StopDropAndRollVariability;

        // 13. Boosted Cape Wind & Movement Physics
        internal static ConfigEntry<bool> WindBlownCapesEnabled;
        internal static ConfigEntry<float> CapeWindStrength;
        internal static ConfigEntry<float> CapeTurbulenceStrength;
        internal static ConfigEntry<float> CapeShelterWindFactor;
        internal static ConfigEntry<float> CapeMagicaWindMultiplier;
        internal static ConfigEntry<float> CapeMovementWindMultiplier;

        // 14. Realistic Projectile Physics
        internal static ConfigEntry<bool> ProjectilePhysicsEnabled;
        internal static ConfigEntry<float> ArrowSpeedMultiplier;
        internal static ConfigEntry<float> ArrowGravity;
        internal static ConfigEntry<float> ArrowQuadDrag;
        internal static ConfigEntry<float> BoltSpeedMultiplier;
        internal static ConfigEntry<float> BoltGravity;
        internal static ConfigEntry<float> BoltQuadDrag;
        internal static ConfigEntry<float> GrappleSpeedMultiplier;
        internal static ConfigEntry<float> GrappleGravity;
        internal static ConfigEntry<float> GrappleQuadDrag;
        internal static ConfigEntry<float> GrappleMaxAirTime;
        internal static ConfigEntry<float> GrappleSlackTime;
        internal static ConfigEntry<float> GrappleMaxRopeLength;

        private Harmony _harmony;

        private void Awake()
        {
            ForsakenEnabled = Config.Bind("1_ForsakenPower", "Enabled", true, "Enable Forsaken Power inventory selector and encumbered activation.");
            RequireSpawnStoneActivation = Config.Bind("1_ForsakenPower", "RequireSpawnStoneActivation", true, "Only show/unlock Forsaken Powers you have clicked at the spawn area Boss Stones.");
            AllowSwitchWhileOnCooldown = Config.Bind("1_ForsakenPower", "AllowSwitchWhileOnCooldown", true, "Allow switching Forsaken Power while on cooldown (timer preserved).");
            AllowPopWhenEncumberedOrNoStamina = Config.Bind("1_ForsakenPower", "AllowPopWhenEncumberedOrNoStamina", true, "Allow activating Forsaken Power even when encumbered or out of stamina.");
            SleepAdvancesPowerCooldown = Config.Bind("1_ForsakenPower", "SleepAdvancesPowerCooldown", true, "Decrease Forsaken Power cooldown by the skipped overnight duration when sleeping.");
            ButtonOffsetX = Config.Bind("1_ForsakenPower", "ButtonOffsetX", 0f, "Horizontal offset of the inventory Forsaken Power button.");
            ButtonOffsetY = Config.Bind("1_ForsakenPower", "ButtonOffsetY", 8f, "Vertical offset of the inventory Forsaken Power button.");

            AttackCancelEnabled = Config.Bind("2_AttackCancel", "Enabled", true, "Enable attack animation cancelling.");
            CancelOnBlock = Config.Bind("2_AttackCancel", "CancelOnBlock", true, "Block (right-click) cancels an active attack swing.");
            CancelOnDodge = Config.Bind("2_AttackCancel", "CancelOnDodge", true, "Dodge (Block + Jump) cancels an active attack swing.");
            CancelOnJump = Config.Bind("2_AttackCancel", "CancelOnJump", false, "Jump cancels an active attack swing.");
            CancelHotkey = Config.Bind("2_AttackCancel", "CancelHotkey", KeyCode.None, "Optional dedicated hotkey to cancel an attack.");

            AutoReequipSwimEnabled = Config.Bind("3_AutoReequipSwim", "Enabled", true, "Auto re-equip drawn hand items after swimming.");
            ReequipDelay = Config.Bind("3_AutoReequipSwim", "ReequipDelay", 0.25f, "Delay (seconds) after exiting water before re-equipping.");
            TriggerEquipEffects = Config.Bind("3_AutoReequipSwim", "TriggerEquipEffects", true, "Play equip animation/sound when re-equipping.");

            StatusDotSurvivalEnabled = Config.Bind("4_StatusDotSurvival", "Enabled", true, "Prevent status effect DoTs from killing you.");
            MinimumHP = Config.Bind("4_StatusDotSurvival", "MinimumHP", 1f, "Minimum HP status DoTs can reduce you to.");
            ProtectPoison = Config.Bind("4_StatusDotSurvival", "ProtectPoison", true, "Prevent Poison DoT from reducing HP below MinimumHP.");
            ProtectBurning = Config.Bind("4_StatusDotSurvival", "ProtectBurning", true, "Prevent Burning DoT from reducing HP below MinimumHP.");
            ProtectFreezing = Config.Bind("4_StatusDotSurvival", "ProtectFreezing", false, "Prevent Freezing DoT from reducing HP below MinimumHP (disabled by default so Freezing can still kill you).");
            ProtectSmoke = Config.Bind("4_StatusDotSurvival", "ProtectSmoke", true, "Prevent Smoke DoT from reducing HP below MinimumHP.");

            SkillRecoveryEnabled = Config.Bind("5_SkillRecovery", "Enabled", true, "Track peak skill levels and boost XP gain until recovered.");
            RecoveryXPMultiplier = Config.Bind("5_SkillRecovery", "RecoveryXPMultiplier", 3.0f, "XP multiplier when a skill is below its greatest ever level.");

            AllItemsFloatEnabled = Config.Bind("6_FloatingItems", "Enabled", true, "Make every dropped item float on water instead of sinking.");

            DodgeRollFallAvoidanceEnabled = Config.Bind("7_DodgeRollFallAvoidance", "Enabled", true, "Avoid or reduce fall damage by dodge rolling on landing, with a wider air-dodge input buffer.");
            AirDodgeBufferSeconds = Config.Bind("7_DodgeRollFallAvoidance", "AirDodgeBufferSeconds", 1.0f, "How long (seconds) an in-air dodge input stays buffered to roll on landing.");
            AirDodgeStartHeight = Config.Bind("7_DodgeRollFallAvoidance", "AirDodgeStartHeight", 0.75f, "Allow starting the dodge roll animation when falling within this many meters above the ground.");
            DodgeFallNoDamageMaxHeight = Config.Bind("7_DodgeRollFallAvoidance", "NoDamageMaxHeight", 14.0f, "Fall height (m) up to which a landing dodge roll eliminates 100% of fall damage.");
            DodgeFallHighMultiplier = Config.Bind("7_DodgeRollFallAvoidance", "HighFallDamageMultiplier", 0.5f, "Damage multiplier cap for falls higher than NoDamageMaxHeight when dodge rolling.");
            SlopeDodgeStickEnabled = Config.Bind("7_DodgeRollFallAvoidance", "SlopeDodgeStickEnabled", true, "Keep the player hugging the slope when dodge rolling down a hill or stairs instead of floating level.");

            StagedCrossbowReloadEnabled = Config.Bind("8_StagedCrossbowReload", "Enabled", true, "Save crossbow reload progress in ratchet stages so interrupting a reload (dodge, sprint, block, swap) resumes from the last reached stage.");
            CrossbowReloadStages = Config.Bind("8_StagedCrossbowReload", "Stages", 3, "Number of reload ratchet stages (2-6).");
            KeepLoadedBoltOnHolster = Config.Bind("8_StagedCrossbowReload", "KeepLoadedBoltOnHolster", true, "Keep a loaded crossbow's bolt loaded when holstering or swapping weapons instead of unloading it.");

            RetrievableArrowsEnabled = Config.Bind("9_RetrievableArrows", "Enabled", true, "Arrows and bolts have a chance to drop on the ground when landing, or drop from enemies on death scaled by how many hit them.");
            ArrowRecoveryChance = Config.Bind("9_RetrievableArrows", "RecoveryChance", 0.50f, "Base recovery chance per arrow/bolt (0.0 - 1.0). Enemy death drops RecoveryChance * numArrows.");

            BowOutOfStaminaFireEnabled = Config.Bind("10_BowOutOfStaminaFire", "Enabled", true, "When drawing a bow and running out of stamina, fire the arrow at the current draw amount instead of canceling the shot.");

            AutoEquipShieldEnabled = Config.Bind("11_AutoEquipShield", "Enabled", true, "Automatically equip your last-used (or best available) shield when equipping a one-handed weapon. VR-safe replacement for ShieldMeBruh.");
            AutoEquipShieldRememberLast = Config.Bind("11_AutoEquipShield", "RememberLastShield", true, "Remember whichever shield you last equipped manually (works in VR without middle-click).");

            StopDropAndRollEnabled = Config.Bind("12_StopDropAndRoll", "Enabled", true, "Smother player burning by dodge rolling, similar to water. Older burns extinguish in one roll; fresh or heavy burns take more.");
            StopDropAndRollOldBurnSeconds = Config.Bind("12_StopDropAndRoll", "OldBurnThresholdSeconds", 3.0f, "Seconds after last catching fire when a single dodge roll always smothers the remaining flames.");
            StopDropAndRollFreshFraction = Config.Bind("12_StopDropAndRoll", "FreshBurnSmotherFraction", 0.35f, "Base fraction of fire damage smothered by one roll immediately after catching fire (scales linearly to 1.0 at OldBurnThresholdSeconds).");
            StopDropAndRollHeavyDamageRef = Config.Bind("12_StopDropAndRoll", "HeavyBurnDamageReference", 20.0f, "Remaining fire damage considered a heavy burn (reduces fresh-roll smother effectiveness slightly).");
            StopDropAndRollVariability = Config.Bind("12_StopDropAndRoll", "Variability", 0.10f, "Random +/- variation applied to partial smother rolls.");

            WindBlownCapesEnabled = Config.Bind("13_WindBlownCapes", "Enabled", true, "Boost Valheim's built-in cape wind and movement cloth physics so capes billow clearly in everyday breezes (dampened under shelter).");
            CapeWindStrength = Config.Bind("13_WindBlownCapes", "WindStrength", 18.0f, "Additional wind acceleration boost applied to Unity Cloth capes at full storm intensity.");
            CapeTurbulenceStrength = Config.Bind("13_WindBlownCapes", "TurbulenceStrength", 4.0f, "Additional billow/flutter turbulence boost applied to Unity Cloth capes at full wind intensity.");
            CapeShelterWindFactor = Config.Bind("13_WindBlownCapes", "ShelterWindFactor", 0.15f, "Multiplier for boosted ambient cape wind while sheltered (0 = calm indoors, 1 = ignore shelter).");
            CapeMagicaWindMultiplier = Config.Bind("13_WindBlownCapes", "MagicaWindMultiplier", 1.15f, "Boost multiplier for MagicaClothV2 cape wind response.");
            CapeMovementWindMultiplier = Config.Bind("13_WindBlownCapes", "MovementWindMultiplier", 1.15f, "Boost multiplier for how strongly player movement (running, sprinting, jumping, falling) trails the cape.");

            ProjectilePhysicsEnabled = Config.Bind("14_ProjectilePhysics", "Enabled", true, "Faster initial launch speed with realistic gravity and quadratic air-friction deceleration for arrows, bolts, and grappling hooks.");
            ArrowSpeedMultiplier = Config.Bind("14_ProjectilePhysics", "ArrowSpeedMultiplier", 1.45f, "Initial velocity multiplier for bow arrows.");
            ArrowGravity = Config.Bind("14_ProjectilePhysics", "ArrowGravity", 12.5f, "Minimum gravity acceleration for arrows.");
            ArrowQuadDrag = Config.Bind("14_ProjectilePhysics", "ArrowQuadDrag", 0.008f, "Quadratic air-friction drag factor for arrows (higher slows fast shots more noticeably).");
            BoltSpeedMultiplier = Config.Bind("14_ProjectilePhysics", "BoltSpeedMultiplier", 1.55f, "Initial velocity multiplier for crossbow bolts.");
            BoltGravity = Config.Bind("14_ProjectilePhysics", "BoltGravity", 13.5f, "Minimum gravity acceleration for bolts.");
            BoltQuadDrag = Config.Bind("14_ProjectilePhysics", "BoltQuadDrag", 0.006f, "Quadratic air-friction drag factor for bolts.");
            GrappleSpeedMultiplier = Config.Bind("14_ProjectilePhysics", "GrappleSpeedMultiplier", 1.50f, "Initial velocity multiplier for the grappling hook.");
            GrappleGravity = Config.Bind("14_ProjectilePhysics", "GrappleGravity", 14.5f, "Minimum gravity acceleration for the grappling hook.");
            GrappleQuadDrag = Config.Bind("14_ProjectilePhysics", "GrappleQuadDrag", 0.011f, "Quadratic air-friction drag factor for the grappling hook.");
            GrappleMaxAirTime = Config.Bind("14_ProjectilePhysics", "GrappleMaxAirTime", 2.6f, "Max seconds a grappling hook can fly in the air before going slack and failing.");
            GrappleSlackTime = Config.Bind("14_ProjectilePhysics", "GrappleSlackTime", 1.4f, "Seconds in flight after which the grappling hook line visibly begins to droop/slack.");
            GrappleMaxRopeLength = Config.Bind("14_ProjectilePhysics", "GrappleMaxRopeLength", 38.0f, "Maximum flight distance (meters) before the grappling hook goes slack and fails.");

            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll(typeof(ForsakenInventoryPatches));
            _harmony.PatchAll(typeof(GuardianPowerPatches));
            _harmony.PatchAll(typeof(AttackCancelPatches));
            _harmony.PatchAll(typeof(StatusDotPatches));
            _harmony.PatchAll(typeof(SkillsPatches));
            _harmony.PatchAll(typeof(FloatingItemsPatches));
            _harmony.PatchAll(typeof(DodgeRollFallPatches));
            _harmony.PatchAll(typeof(StagedCrossbowReloadPatches));
            _harmony.PatchAll(typeof(RetrievableArrowsPatches));
            _harmony.PatchAll(typeof(BowOutOfStaminaFirePatches));
            _harmony.PatchAll(typeof(AutoEquipShieldPatches));
            _harmony.PatchAll(typeof(StopDropAndRollPatches));
            _harmony.PatchAll(typeof(WindBlownCapesPatches));
            WindBlownCapesPatches.PatchMagicaBuildIfAvailable(_harmony);
            _harmony.PatchAll(typeof(RealisticProjectilePhysicsPatches));

            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded.");
        }

        private void Update()
        {
            if (AutoReequipSwimEnabled.Value)
                SwimReequipTracker.Update();
            if (StopDropAndRollEnabled.Value)
                StopDropAndRollPatches.UpdateLocalPlayer(Player.m_localPlayer);
            WindBlownCapesPatches.UpdateAllTracked();
        }

        private void OnDestroy()
        {
            _harmony?.UnpatchSelf();
        }
    }

    #region 1. Forsaken Power Selector
    internal static class ForsakenPowerCatalog
    {
        private static readonly string[] KnownPowers =
        {
            "GP_Eikthyr", "GP_TheElder", "GP_Bonemass", "GP_Moder",
            "GP_Yagluth", "GP_Queen", "GP_Ashlands", "GP_DeepNorth"
        };

        public readonly struct PowerEntry
        {
            public readonly StatusEffect Effect;
            public readonly bool Unlocked;
            public PowerEntry(StatusEffect effect, bool unlocked) { Effect = effect; Unlocked = unlocked; }
        }

        public static List<PowerEntry> GetAvailablePowers(Player player)
        {
            var results = new List<PowerEntry>();
            if (ObjectDB.instance == null || ObjectDB.instance.m_StatusEffects == null)
                return results;

            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string powerName in KnownPowers)
            {
                StatusEffect se = ObjectDB.instance.GetStatusEffect(powerName.GetStableHashCode());
                if (se == null) continue;
                seen.Add(powerName);
                results.Add(new PowerEntry(se, IsPowerUnlocked(player, powerName)));
            }

            foreach (StatusEffect se in ObjectDB.instance.m_StatusEffects)
            {
                if (se == null || string.IsNullOrEmpty(se.name) || !se.name.StartsWith("GP_", StringComparison.Ordinal))
                    continue;
                if (!seen.Add(se.name)) continue;
                results.Add(new PowerEntry(se, IsPowerUnlocked(player, se.name)));
            }

            return results;
        }

        private static bool IsPowerUnlocked(Player player, string powerName)
        {
            if (!GameplayAndCombatQoLPlugin.RequireSpawnStoneActivation.Value)
                return true;
            if (player == null)
                return false;
            return player.HaveUniqueKey(powerName) || string.Equals(player.GetGuardianPowerName(), powerName, StringComparison.Ordinal);
        }
    }

    internal class ForsakenPowerUI : MonoBehaviour
    {
        private static readonly FieldInfo TooltipSelectableField = AccessTools.Field(typeof(UITooltip), "m_selectable");
        private Button _toggleButton;
        private Image _toggleIcon;
        private TMP_Text _toggleLabel;
        private UITooltip _toggleTooltip;
        private GameObject _pickerPanel;
        private Transform _listRoot;
        private Button _templateButton;
        private GameObject _tooltipPrefab;

        public void Initialize(InventoryGui gui)
        {
            if (gui == null || gui.m_player == null || gui.m_tabCraft == null) return;
            _templateButton = gui.m_tabCraft;
            _tooltipPrefab = gui.GetComponentsInChildren<UITooltip>(true).Select(t => t.m_tooltipPrefab).FirstOrDefault(p => p != null);
            CreateToggleButton(gui.m_player);
            CreatePickerPanel(gui);
            RefreshToggleButton();
        }

        private void CreateToggleButton(RectTransform playerPanel)
        {
            GameObject btnGo = Instantiate(_templateButton.gameObject, playerPanel);
            btnGo.name = "ForsakenPowerToggleButton";
            var existingLayout = btnGo.GetComponent<LayoutElement>();
            if (existingLayout != null) Destroy(existingLayout);

            var rt = btnGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 0f);
            rt.sizeDelta = new Vector2(190f, 34f);
            rt.anchoredPosition = new Vector2(GameplayAndCombatQoLPlugin.ButtonOffsetX.Value, GameplayAndCombatQoLPlugin.ButtonOffsetY.Value);

            _toggleButton = btnGo.GetComponent<Button>();
            _toggleButton.onClick = new Button.ButtonClickedEvent();
            _toggleButton.onClick.AddListener(TogglePickerPanel);
            _toggleButton.interactable = true;

            _toggleIcon = CreateButtonIcon(btnGo.transform, 24f, 6f);
            _toggleLabel = btnGo.GetComponentInChildren<TMP_Text>(true);
            if (_toggleLabel != null) { ConfigureButtonLabel(_toggleLabel, 34f); _toggleLabel.text = "Forsaken Power"; }
            _toggleTooltip = EnsureTooltip(btnGo, _toggleButton);
        }

        private void CreatePickerPanel(InventoryGui gui)
        {
            _pickerPanel = new GameObject("ForsakenPowerPickerPanel", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            _pickerPanel.transform.SetParent(gui.m_player, false);

            var rt = _pickerPanel.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.sizeDelta = new Vector2(230f, 0f);
            rt.anchoredPosition = new Vector2(GameplayAndCombatQoLPlugin.ButtonOffsetX.Value, GameplayAndCombatQoLPlugin.ButtonOffsetY.Value - 2f);

            var bg = _pickerPanel.GetComponent<Image>();
            Sprite panelSprite = gui.m_infoPanel != null ? gui.m_infoPanel.GetComponent<Image>()?.sprite : null;
            if (panelSprite == null) panelSprite = _templateButton.GetComponent<Image>()?.sprite;
            bg.sprite = panelSprite;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.08f, 0.08f, 0.08f, 0.96f);

            var layout = _pickerPanel.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(8, 8, 8, 8);
            layout.spacing = 4f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var fitter = _pickerPanel.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _listRoot = _pickerPanel.transform;
            _pickerPanel.SetActive(false);
        }

        public void OnInventoryShown()
        {
            if (_toggleButton != null)
            {
                _toggleButton.gameObject.SetActive(GameplayAndCombatQoLPlugin.ForsakenEnabled.Value);
                _toggleButton.GetComponent<RectTransform>().anchoredPosition = new Vector2(GameplayAndCombatQoLPlugin.ButtonOffsetX.Value, GameplayAndCombatQoLPlugin.ButtonOffsetY.Value);
            }
            if (_pickerPanel != null)
            {
                _pickerPanel.GetComponent<RectTransform>().anchoredPosition = new Vector2(GameplayAndCombatQoLPlugin.ButtonOffsetX.Value, GameplayAndCombatQoLPlugin.ButtonOffsetY.Value - 2f);
                _pickerPanel.SetActive(false);
            }
            if (GameplayAndCombatQoLPlugin.ForsakenEnabled.Value)
                RefreshToggleButton();
        }

        public void OnInventoryHidden()
        {
            if (_pickerPanel != null) _pickerPanel.SetActive(false);
        }

        private void TogglePickerPanel()
        {
            if (_pickerPanel == null) return;
            bool nextState = !_pickerPanel.activeSelf;
            if (nextState)
            {
                RebuildPowerList();
                _pickerPanel.SetActive(true);
                _pickerPanel.transform.SetAsLastSibling();
            }
            else _pickerPanel.SetActive(false);
        }

        private void RefreshToggleButton()
        {
            Player player = Player.m_localPlayer;
            if (player == null || _toggleLabel == null) return;

            player.GetGuardianPowerHUD(out StatusEffect currentSe, out float cooldown);
            if (currentSe != null)
            {
                string localizedName = LocalizeText(currentSe.m_name);
                _toggleLabel.text = localizedName;
                if (_toggleIcon != null) { _toggleIcon.sprite = currentSe.m_icon; _toggleIcon.enabled = currentSe.m_icon != null; }
                if (_toggleTooltip != null)
                {
                    string tip = LocalizeText(currentSe.GetTooltipString());
                    if (cooldown > 0f) tip += $"\n\nCooldown: {Mathf.CeilToInt(cooldown)}s";
                    tip += "\n\nClick to change Forsaken Power.";
                    _toggleTooltip.Set(localizedName, tip, null, Vector2.zero);
                }
            }
            else
            {
                _toggleLabel.text = "No Power";
                if (_toggleIcon != null) { _toggleIcon.sprite = null; _toggleIcon.enabled = false; }
                _toggleTooltip?.Set("Forsaken Power", "No Forsaken Power equipped.\n\nClick to select a Forsaken Power.", null, Vector2.zero);
            }
        }

        private void RebuildPowerList()
        {
            if (_listRoot == null || _templateButton == null) return;
            for (int i = _listRoot.childCount - 1; i >= 0; i--) Destroy(_listRoot.GetChild(i).gameObject);

            Player player = Player.m_localPlayer;
            if (player == null) return;

            string currentPower = player.GetGuardianPowerName() ?? string.Empty;
            int addedCount = 0;
            foreach (ForsakenPowerCatalog.PowerEntry entry in ForsakenPowerCatalog.GetAvailablePowers(player))
            {
                if (!entry.Unlocked) continue;
                CreatePowerRow(entry, currentPower);
                addedCount++;
            }
            if (addedCount == 0) CreateEmptyRow("No powers unlocked yet");
        }

        private void CreatePowerRow(ForsakenPowerCatalog.PowerEntry entry, string currentPower)
        {
            StatusEffect se = entry.Effect;
            bool isActive = string.Equals(se.name, currentPower, StringComparison.Ordinal);

            GameObject rowGo = Instantiate(_templateButton.gameObject, _listRoot);
            rowGo.name = $"Power_{se.name}";
            var layout = rowGo.GetComponent<LayoutElement>() ?? rowGo.AddComponent<LayoutElement>();
            layout.preferredHeight = 34f;
            layout.minHeight = 34f;

            var btn = rowGo.GetComponent<Button>();
            btn.onClick = new Button.ButtonClickedEvent();
            btn.interactable = true;

            Image bg = rowGo.GetComponent<Image>();
            if (bg != null && isActive) bg.color = new Color(0.85f, 0.72f, 0.35f, 1f);

            Image icon = CreateButtonIcon(rowGo.transform, 24f, 6f);
            icon.sprite = se.m_icon;
            icon.enabled = se.m_icon != null;

            string localizedName = LocalizeText(se.m_name);
            TMP_Text label = rowGo.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                ConfigureButtonLabel(label, 34f);
                label.text = isActive ? $"{localizedName} (Active)" : localizedName;
                label.color = isActive ? new Color(1f, 0.92f, 0.6f, 1f) : Color.white;
            }

            UITooltip tooltip = EnsureTooltip(rowGo, btn);
            tooltip?.Set(localizedName, LocalizeText(se.GetTooltipString()), null, Vector2.zero);

            string powerName = se.name;
            btn.onClick.AddListener(() => SelectPower(powerName));
        }

        private void CreateEmptyRow(string message)
        {
            GameObject rowGo = Instantiate(_templateButton.gameObject, _listRoot);
            rowGo.name = "Power_Empty";
            var layout = rowGo.GetComponent<LayoutElement>() ?? rowGo.AddComponent<LayoutElement>();
            layout.preferredHeight = 34f;
            layout.minHeight = 34f;
            var btn = rowGo.GetComponent<Button>();
            btn.onClick = new Button.ButtonClickedEvent();
            btn.interactable = false;
            TMP_Text label = rowGo.GetComponentInChildren<TMP_Text>(true);
            if (label != null) { ConfigureButtonLabel(label, 8f); label.text = message; }
        }

        private void SelectPower(string powerName)
        {
            Player player = Player.m_localPlayer;
            if (player == null) return;

            if (!GameplayAndCombatQoLPlugin.AllowSwitchWhileOnCooldown.Value && player.m_guardianPowerCooldown > 0f)
            {
                player.Message(MessageHud.MessageType.Center, "Cannot change Forsaken Power while on cooldown");
                return;
            }

            player.SetGuardianPower(powerName);
            StatusEffect se = ObjectDB.instance != null ? ObjectDB.instance.GetStatusEffect(powerName.GetStableHashCode()) : null;
            string displayName = se != null ? LocalizeText(se.m_name) : powerName;
            player.Message(MessageHud.MessageType.TopLeft, $"Forsaken Power: {displayName}");
            RefreshToggleButton();
            if (_pickerPanel != null) _pickerPanel.SetActive(false);
        }

        private static Image CreateButtonIcon(Transform parent, float size, float leftPadding)
        {
            var iconGo = new GameObject("PowerIcon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(parent, false);
            var rt = iconGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0.5f);
            rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.sizeDelta = new Vector2(size, size);
            rt.anchoredPosition = new Vector2(leftPadding, 0f);
            var img = iconGo.GetComponent<Image>();
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        private static void ConfigureButtonLabel(TMP_Text label, float leftInset)
        {
            RectTransform rt = label.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(leftInset, 2f);
            rt.offsetMax = new Vector2(-6f, -2f);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.enableAutoSizing = true;
            label.fontSizeMin = 10f;
            label.fontSizeMax = 16f;
        }

        private UITooltip EnsureTooltip(GameObject go, Selectable selectable)
        {
            var tooltip = go.GetComponent<UITooltip>() ?? go.AddComponent<UITooltip>();
            if (tooltip.m_tooltipPrefab == null && _tooltipPrefab != null) tooltip.m_tooltipPrefab = _tooltipPrefab;
            if (TooltipSelectableField != null && TooltipSelectableField.GetValue(tooltip) == null) TooltipSelectableField.SetValue(tooltip, selectable);
            return tooltip;
        }

        private static string LocalizeText(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            return Localization.instance != null ? Localization.instance.Localize(text) : text;
        }
    }

    internal static class ForsakenInventoryPatches
    {
        [HarmonyPatch(typeof(InventoryGui), "Awake")]
        [HarmonyPostfix]
        private static void AwakePostfix(InventoryGui __instance)
        {
            if (__instance != null && GameplayAndCombatQoLPlugin.ForsakenEnabled.Value && __instance.GetComponent<ForsakenPowerUI>() == null)
            {
                __instance.gameObject.AddComponent<ForsakenPowerUI>().Initialize(__instance);
            }
        }

        [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.Show))]
        [HarmonyPostfix]
        private static void ShowPostfix(InventoryGui __instance) => __instance?.GetComponent<ForsakenPowerUI>()?.OnInventoryShown();

        [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.Hide))]
        [HarmonyPostfix]
        private static void HidePostfix(InventoryGui __instance) => __instance?.GetComponent<ForsakenPowerUI>()?.OnInventoryHidden();
    }

    internal static class GuardianPowerPatches
    {
        private static readonly MethodInfo CanMoveMethod = AccessTools.Method(typeof(Character), nameof(Character.CanMove));
        private static readonly MethodInfo CanMoveOrEncumberedMethod = AccessTools.Method(typeof(GuardianPowerPatches), nameof(CanMoveOrEncumbered));

        public static bool CanMoveOrEncumbered(Character character)
        {
            if (character.CanMove()) return true;
            if (GameplayAndCombatQoLPlugin.ForsakenEnabled.Value &&
                GameplayAndCombatQoLPlugin.AllowPopWhenEncumberedOrNoStamina.Value &&
                character is Player player)
            {
                return !player.IsDead() && !player.IsSleeping() && !player.IsTeleporting();
            }
            return false;
        }

        [HarmonyPatch(typeof(Player), nameof(Player.StartGuardianPower))]
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> StartGuardianPowerTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            foreach (CodeInstruction code in instructions)
            {
                if ((code.opcode == OpCodes.Callvirt || code.opcode == OpCodes.Call) && Equals(code.operand, CanMoveMethod))
                    yield return new CodeInstruction(OpCodes.Call, CanMoveOrEncumberedMethod);
                else
                    yield return code;
            }
        }

        private const string PowerCooldownRpcName = "SleepTimeSkip_PowerCooldown";
        private const string AppliedPowerCdShaderKey = "_StsAppliedPowerCd";
        private static double _sleepStartNetTime;
        private static bool _sleepActive;
        private static float _sleepWakeGraceUntil;

        [HarmonyPatch(typeof(Game), "Start")]
        [HarmonyPostfix]
        private static void RegisterPowerCooldownRpc()
        {
            if (ZRoutedRpc.instance == null) return;
            try
            {
                ZRoutedRpc.instance.Register<float>(PowerCooldownRpcName, OnServerPowerCooldownRpc);
            }
            catch
            {
                // Already registered by ServerSleepTimeSkip in the same session
            }
        }

        [HarmonyPatch(typeof(Game), "SleepStart")]
        [HarmonyPostfix]
        private static void OnSleepStartPostfix()
        {
            Shader.SetGlobalFloat(AppliedPowerCdShaderKey, 0f);
            _sleepActive = true;
            _sleepStartNetTime = ZNet.instance != null ? ZNet.instance.GetTimeSeconds() : 0.0;
        }

        [HarmonyPatch(typeof(Game), "SleepStop")]
        [HarmonyPrefix]
        private static void OnSleepStopPrefix()
        {
            if (_sleepActive)
                _sleepWakeGraceUntil = Time.realtimeSinceStartup + 2.0f;

            if (!_sleepActive) return;
            _sleepActive = false;
            if (!GameplayAndCombatQoLPlugin.SleepAdvancesPowerCooldown.Value || ZNet.instance == null) return;

            double elapsed = Math.Max(0.0, ZNet.instance.GetTimeSeconds() - _sleepStartNetTime);
            if (elapsed > 1.0)
                ApplyPowerCooldownTarget((float)elapsed);
        }

        [HarmonyPatch(typeof(Character), nameof(Character.Damage))]
        [HarmonyPrefix]
        private static bool BlockDamageWhileSleepingPrefix(Character __instance)
        {
            return !IsProtectedBySleep(__instance);
        }

        [HarmonyPatch(typeof(Character), "RPC_Damage")]
        [HarmonyPrefix]
        private static bool BlockRpcDamageWhileSleepingPrefix(Character __instance)
        {
            return !IsProtectedBySleep(__instance);
        }

        private static bool IsProtectedBySleep(Character ch)
        {
            if (ch is not Player p)
                return false;

            if (p.IsSleeping())
                return true;

            if (p == Player.m_localPlayer && Time.realtimeSinceStartup < _sleepWakeGraceUntil)
                return true;

            return false;
        }

        private static void OnServerPowerCooldownRpc(long sender, float targetAdvanceSeconds)
        {
            if (!GameplayAndCombatQoLPlugin.SleepAdvancesPowerCooldown.Value || targetAdvanceSeconds <= 0f)
                return;
            ApplyPowerCooldownTarget(targetAdvanceSeconds);
        }

        private static void ApplyPowerCooldownTarget(float targetAdvanceSeconds)
        {
            Player p = Player.m_localPlayer;
            if (p == null || targetAdvanceSeconds <= 0f)
                return;

            float alreadyApplied = Mathf.Max(0f, Shader.GetGlobalFloat(AppliedPowerCdShaderKey));
            float toApply = targetAdvanceSeconds - alreadyApplied;
            if (toApply <= 0.01f)
                return;

            Shader.SetGlobalFloat(AppliedPowerCdShaderKey, alreadyApplied + toApply);
            if (p.m_guardianPowerCooldown > 0f)
                p.m_guardianPowerCooldown = Mathf.Max(0f, p.m_guardianPowerCooldown - toApply);
        }
    }
    #endregion

    #region 2. Attack Animation Cancel
    internal static class AttackCancelPatches
    {
        private static readonly MethodInfo TakeInputMethod = AccessTools.Method(typeof(Player), "TakeInput");
        private static readonly FieldInfo CurrentAttackField = AccessTools.Field(typeof(Humanoid), "m_currentAttack");
        private static readonly FieldInfo ZAnimField = AccessTools.Field(typeof(Character), "m_zanim");
        private static readonly FieldInfo AnimatorField = AccessTools.Field(typeof(Character), "m_animator");
        private static readonly FieldInfo BlockingField = AccessTools.Field(typeof(Humanoid), "m_blocking");
        private static readonly FieldInfo CachedAttackField = AccessTools.Field(typeof(Player), "m_cachedAttack");
        private static readonly FieldInfo CachedFrameField = AccessTools.Field(typeof(Player), "m_cachedFrame");
        private static float _cancelGraceUntil;

        private static bool ShouldCancelAttack()
        {
            if (GameplayAndCombatQoLPlugin.CancelHotkey.Value != KeyCode.None && Input.GetKeyDown(GameplayAndCombatQoLPlugin.CancelHotkey.Value)) return true;
            if (GameplayAndCombatQoLPlugin.CancelOnDodge.Value && ZInput.GetButton("Block") && ZInput.GetButtonDown("Jump")) return true;
            if (GameplayAndCombatQoLPlugin.CancelOnBlock.Value && ZInput.GetButtonDown("Block")) return true;
            if (GameplayAndCombatQoLPlugin.CancelOnJump.Value && ZInput.GetButtonDown("Jump")) return true;
            return false;
        }

        [HarmonyPatch(typeof(Humanoid), nameof(Humanoid.StartAttack))]
        [HarmonyPrefix]
        private static void StartAttackPrefix(Humanoid __instance)
        {
            if (__instance == Player.m_localPlayer)
                _cancelGraceUntil = 0f;
        }

        [HarmonyPatch(typeof(Player), "Update")]
        [HarmonyPrefix]
        private static void PlayerUpdatePrefix(Player __instance)
        {
            if (!GameplayAndCombatQoLPlugin.AttackCancelEnabled.Value || __instance == null || __instance != Player.m_localPlayer)
                return;
            if (TakeInputMethod != null && !(bool)TakeInputMethod.Invoke(__instance, null))
                return;

            if (__instance.InAttack() && ShouldCancelAttack())
            {
                if (CurrentAttackField?.GetValue(__instance) is Attack attack)
                {
                    attack.Abort();
                    CurrentAttackField.SetValue(__instance, null);
                }
                if (ZAnimField?.GetValue(__instance) is ZSyncAnimation zanim)
                {
                    zanim.SetTrigger("attack_abort");
                    if (GameplayAndCombatQoLPlugin.CancelOnBlock.Value && ZInput.GetButtonDown("Block"))
                    {
                        BlockingField?.SetValue(__instance, true);
                        zanim.SetBool("blocking", true);
                    }
                }
                if (AnimatorField?.GetValue(__instance) is Animator anim)
                {
                    anim.Play("Movement", 0, 0f);
                    anim.Update(0f);
                }
                CachedAttackField?.SetValue(__instance, false);
                CachedFrameField?.SetValue(__instance, -1);
                _cancelGraceUntil = Time.time + 0.35f;
            }
        }

        [HarmonyPatch(typeof(Humanoid), nameof(Humanoid.InAttack))]
        [HarmonyPostfix]
        private static void InAttackPostfix(Humanoid __instance, ref bool __result)
        {
            if (GameplayAndCombatQoLPlugin.AttackCancelEnabled.Value && __result && __instance == Player.m_localPlayer && Time.time < _cancelGraceUntil)
                __result = false;
        }
    }
    #endregion

    #region 3. Auto Re-equip After Swim
    internal static class SwimReequipTracker
    {
        private static readonly FieldInfo RightItemField = AccessTools.Field(typeof(Humanoid), "m_rightItem");
        private static readonly FieldInfo LeftItemField = AccessTools.Field(typeof(Humanoid), "m_leftItem");
        private static readonly FieldInfo HiddenRightItemField = AccessTools.Field(typeof(Humanoid), "m_hiddenRightItem");
        private static readonly FieldInfo HiddenLeftItemField = AccessTools.Field(typeof(Humanoid), "m_hiddenLeftItem");
        private static readonly MethodInfo ShowHandItemsMethod = AccessTools.Method(typeof(Humanoid), "ShowHandItems", new[] { typeof(bool), typeof(bool) });

        private static bool _wasSwimming;
        private static ItemDrop.ItemData _lastDryRight;
        private static ItemDrop.ItemData _lastDryLeft;
        private static ItemDrop.ItemData _pendingRight;
        private static ItemDrop.ItemData _pendingLeft;
        private static float _reequipTimer = -1f;

        public static void Update()
        {
            Player player = Player.m_localPlayer;
            if (player == null || player.IsDead())
            {
                _wasSwimming = false;
                _lastDryRight = _lastDryLeft = _pendingRight = _pendingLeft = null;
                _reequipTimer = -1f;
                return;
            }

            bool isSwimming = player.IsSwimming();
            if (!isSwimming)
            {
                if (_wasSwimming && (_pendingRight != null || _pendingLeft != null))
                    _reequipTimer = Math.Max(0f, GameplayAndCombatQoLPlugin.ReequipDelay.Value);

                if (_reequipTimer >= 0f)
                {
                    _reequipTimer -= Time.deltaTime;
                    if (_reequipTimer <= 0f)
                    {
                        _reequipTimer = -1f;
                        TryReequip(player);
                    }
                }
                else
                {
                    _lastDryRight = RightItemField?.GetValue(player) as ItemDrop.ItemData;
                    _lastDryLeft = LeftItemField?.GetValue(player) as ItemDrop.ItemData;
                }
            }
            else if (!_wasSwimming)
            {
                _pendingRight = _lastDryRight;
                _pendingLeft = _lastDryLeft;
                _reequipTimer = -1f;
            }

            _wasSwimming = isSwimming;
        }

        private static void TryReequip(Player player)
        {
            ItemDrop.ItemData rightToEquip = _pendingRight;
            ItemDrop.ItemData leftToEquip = _pendingLeft;
            _pendingRight = _pendingLeft = null;

            if (player.IsSwimming() || player.IsSleeping() || player.IsTeleporting())
                return;

            Inventory inv = player.GetInventory();
            if (inv == null) return;

            if (RightItemField?.GetValue(player) != null || LeftItemField?.GetValue(player) != null)
                return;

            ItemDrop.ItemData r = (rightToEquip != null && inv.ContainsItem(rightToEquip)) ? rightToEquip : null;
            ItemDrop.ItemData l = (leftToEquip != null && inv.ContainsItem(leftToEquip) && leftToEquip != r) ? leftToEquip : null;
            if (r == null && l == null)
                return;

            // Use Valheim's native ShowHandItems (same equip_hip unsheath animation as pressing 'R')
            if (GameplayAndCombatQoLPlugin.TriggerEquipEffects.Value &&
                HiddenRightItemField != null &&
                HiddenLeftItemField != null &&
                ShowHandItemsMethod != null)
            {
                HiddenRightItemField.SetValue(player, r);
                HiddenLeftItemField.SetValue(player, l);
                ShowHandItemsMethod.Invoke(player, new object[] { false, true });
            }
            else
            {
                if (r != null) player.EquipItem(r, false);
                if (l != null && !player.IsItemEquiped(l)) player.EquipItem(l, false);
            }
        }
    }
    #endregion

    #region 4. Status DoT Survival
    internal static class StatusDotPatches
    {
        private static StatusEffect _currentStatusEffect;
        private static bool _savedAtMinHp;
        private static bool _snappedToMinHp;
        private static readonly HashSet<StatusEffect> _lethalDots = new HashSet<StatusEffect>();

        [HarmonyPatch(typeof(SE_Poison), nameof(SE_Poison.UpdateStatusEffect))]
        [HarmonyPatch(typeof(SE_Burning), nameof(SE_Burning.UpdateStatusEffect))]
        [HarmonyPatch(typeof(SE_Smoke), nameof(SE_Smoke.UpdateStatusEffect))]
        [HarmonyPatch(typeof(SE_Frost), nameof(SE_Frost.UpdateStatusEffect))]
        [HarmonyPrefix]
        private static void StatusUpdatePrefix(StatusEffect __instance) => _currentStatusEffect = __instance;

        [HarmonyPatch(typeof(SE_Poison), nameof(SE_Poison.UpdateStatusEffect))]
        [HarmonyPatch(typeof(SE_Burning), nameof(SE_Burning.UpdateStatusEffect))]
        [HarmonyPatch(typeof(SE_Smoke), nameof(SE_Smoke.UpdateStatusEffect))]
        [HarmonyPatch(typeof(SE_Frost), nameof(SE_Frost.UpdateStatusEffect))]
        [HarmonyPostfix]
        private static void StatusUpdatePostfix() => _currentStatusEffect = null;

        [HarmonyPatch(typeof(SE_Poison), nameof(SE_Poison.AddDamage))]
        [HarmonyPostfix]
        private static void PoisonAddDamagePostfix(SE_Poison __instance, float damage) => MarkLethalIfAtMinHp(__instance, damage);

        [HarmonyPatch(typeof(SE_Burning), nameof(SE_Burning.AddFireDamage))]
        [HarmonyPostfix]
        private static void BurningAddFirePostfix(SE_Burning __instance, float damage) => MarkLethalIfAtMinHp(__instance, damage);

        [HarmonyPatch(typeof(StatusEffect), nameof(StatusEffect.Stop))]
        [HarmonyPostfix]
        private static void StatusStopPostfix(StatusEffect __instance)
        {
            if (__instance != null) _lethalDots.Remove(__instance);
            if (_lethalDots.Count == 0 && Player.m_localPlayer != null)
            {
                float minHp = Math.Max(0.1f, GameplayAndCombatQoLPlugin.MinimumHP.Value);
                if (Player.m_localPlayer.GetHealth() > minHp + 1f)
                    _savedAtMinHp = false;
            }
        }

        private static void MarkLethalIfAtMinHp(StatusEffect se, float damage)
        {
            if (se == null || damage <= 0f || se.m_character == null || se.m_character != Player.m_localPlayer)
                return;
            float minHp = Math.Max(0.1f, GameplayAndCombatQoLPlugin.MinimumHP.Value);
            if (se.m_character.GetHealth() <= minHp + 0.05f || _savedAtMinHp)
                _lethalDots.Add(se);
        }

        private static bool IsProtectedStatusHit(HitData.HitType hitType) => hitType switch
        {
            HitData.HitType.Poisoned => GameplayAndCombatQoLPlugin.ProtectPoison.Value,
            HitData.HitType.Burning => GameplayAndCombatQoLPlugin.ProtectBurning.Value,
            HitData.HitType.Freezing => GameplayAndCombatQoLPlugin.ProtectFreezing.Value,
            HitData.HitType.Smoke => GameplayAndCombatQoLPlugin.ProtectSmoke.Value,
            _ => false
        };

        [HarmonyPatch(typeof(Character), nameof(Character.ApplyDamage))]
        [HarmonyPrefix]
        private static bool ApplyDamagePrefix(Character __instance, HitData hit)
        {
            if (!GameplayAndCombatQoLPlugin.StatusDotSurvivalEnabled.Value || __instance == null || __instance != Player.m_localPlayer || hit == null)
                return true;

            // Only clamp actual status-effect DoT ticks, never direct enemy/poison hits
            if (_currentStatusEffect == null || !hit.m_attacker.IsNone() || !IsProtectedStatusHit(hit.m_hitType))
                return true;

            // If a new DoT hit was applied while already at MinimumHP, let it kill the player
            if (_lethalDots.Contains(_currentStatusEffect))
                return true;

            float minHp = Math.Max(0.1f, GameplayAndCombatQoLPlugin.MinimumHP.Value);
            float currentHp = __instance.GetHealth();
            if (currentHp > minHp + 1f)
                _savedAtMinHp = false;

            if (currentHp <= minHp)
            {
                _savedAtMinHp = true;
                return false;
            }

            float totalDamage = hit.GetTotalDamage();
            float maxAllowed = currentHp - minHp;
            if (totalDamage > maxAllowed && totalDamage > 0f)
            {
                hit.m_damage.Modify(maxAllowed / totalDamage);
                _savedAtMinHp = true;
                _snappedToMinHp = true;
            }

            return true;
        }

        [HarmonyPatch(typeof(Character), nameof(Character.ApplyDamage))]
        [HarmonyPostfix]
        private static void ApplyDamagePostfix(Character __instance)
        {
            if (!_snappedToMinHp || __instance == null || __instance != Player.m_localPlayer)
                return;
            _snappedToMinHp = false;
            float minHp = Math.Max(0.1f, GameplayAndCombatQoLPlugin.MinimumHP.Value);
            if (__instance.GetHealth() > minHp && __instance.GetHealth() < minHp + 0.05f)
                __instance.SetHealth(minHp);
        }
    }
    #endregion

    #region 5. Skill Recovery & Peak
    internal static class PeakSkillStore
    {
        private const string KeyPrefix = "SkillRecovery_Peak_";

        public static float GetPeak(Player player, Skills.SkillType skillType, float currentLevel)
        {
            if (player == null || player.m_customData == null) return currentLevel;
            string key = KeyPrefix + (int)skillType;
            if (player.m_customData.TryGetValue(key, out string raw) &&
                float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float stored))
            {
                if (currentLevel > stored) { SetPeak(player, skillType, currentLevel); return currentLevel; }
                return stored;
            }
            SetPeak(player, skillType, currentLevel);
            return currentLevel;
        }

        public static void UpdatePeakIfHigher(Player player, Skills.SkillType skillType, float level)
        {
            if (player == null || player.m_customData == null) return;
            string key = KeyPrefix + (int)skillType;
            if (player.m_customData.TryGetValue(key, out string raw) &&
                float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float stored) &&
                stored >= level)
                return;
            SetPeak(player, skillType, level);
        }

        private static void SetPeak(Player player, Skills.SkillType skillType, float level)
        {
            player.m_customData[KeyPrefix + (int)skillType] = level.ToString("R", CultureInfo.InvariantCulture);
        }
    }

    internal static class SkillsPatches
    {
        private static readonly FieldInfo SkillDataField = AccessTools.Field(typeof(Skills), "m_skillData");
        private static readonly FieldInfo SkillsPlayerField = AccessTools.Field(typeof(Skills), "m_player");
        private static readonly FieldInfo DialogElementsField = AccessTools.Field(typeof(SkillsDialog), "m_elements");
        private static readonly FieldInfo TooltipTextField = AccessTools.Field(typeof(UITooltip), "m_text");

        private static Player GetOwnerPlayer(Skills skills) => SkillsPlayerField?.GetValue(skills) as Player;

        private static float GetBaseSkillLevel(Skills skills, Skills.SkillType skillType)
        {
            if (skills != null && SkillDataField?.GetValue(skills) is Dictionary<Skills.SkillType, Skills.Skill> skillData &&
                skillData.TryGetValue(skillType, out Skills.Skill skill) && skill != null)
            {
                return skill.m_level;
            }
            return 0f;
        }

        [HarmonyPatch(typeof(Skills), nameof(Skills.LowerAllSkills))]
        [HarmonyPrefix]
        private static void LowerAllSkillsPrefix(Skills __instance)
        {
            if (!GameplayAndCombatQoLPlugin.SkillRecoveryEnabled.Value) return;
            Player player = GetOwnerPlayer(__instance);
            if (player == null || player != Player.m_localPlayer || SkillDataField == null) return;
            if (SkillDataField.GetValue(__instance) is not Dictionary<Skills.SkillType, Skills.Skill> skillData) return;

            foreach (var kvp in skillData)
            {
                if (kvp.Value != null)
                    PeakSkillStore.UpdatePeakIfHigher(player, kvp.Key, kvp.Value.m_level);
            }
        }

        [HarmonyPatch(typeof(Skills), nameof(Skills.RaiseSkill))]
        [HarmonyPrefix]
        private static void RaiseSkillPrefix(Skills __instance, Skills.SkillType skillType, ref float factor)
        {
            if (!GameplayAndCombatQoLPlugin.SkillRecoveryEnabled.Value) return;
            Player player = GetOwnerPlayer(__instance);
            if (player == null || player != Player.m_localPlayer) return;

            float current = GetBaseSkillLevel(__instance, skillType);
            float peak = PeakSkillStore.GetPeak(player, skillType, current);
            if (current < peak)
                factor *= Math.Max(1f, GameplayAndCombatQoLPlugin.RecoveryXPMultiplier.Value);
        }

        [HarmonyPatch(typeof(Skills), nameof(Skills.RaiseSkill))]
        [HarmonyPostfix]
        private static void RaiseSkillPostfix(Skills __instance, Skills.SkillType skillType)
        {
            if (!GameplayAndCombatQoLPlugin.SkillRecoveryEnabled.Value) return;
            Player player = GetOwnerPlayer(__instance);
            if (player == null || player != Player.m_localPlayer) return;
            PeakSkillStore.UpdatePeakIfHigher(player, skillType, GetBaseSkillLevel(__instance, skillType));
        }

        [HarmonyPatch(typeof(SkillsDialog), nameof(SkillsDialog.Setup))]
        [HarmonyPostfix]
        private static void SkillsDialogSetupPostfix(SkillsDialog __instance, Player player)
        {
            if (!GameplayAndCombatQoLPlugin.SkillRecoveryEnabled.Value || __instance == null || player == null || DialogElementsField == null) return;
            if (DialogElementsField.GetValue(__instance) is not List<GameObject> elements) return;

            Skills skills = player.GetSkills();
            if (skills == null) return;
            List<Skills.Skill> skillList = skills.GetSkillList();
            int count = Math.Min(elements.Count, skillList.Count);
            float mult = Math.Max(1f, GameplayAndCombatQoLPlugin.RecoveryXPMultiplier.Value);

            for (int i = 0; i < count; i++)
            {
                GameObject elem = elements[i];
                Skills.Skill skill = skillList[i];
                if (elem == null || skill == null || skill.m_info == null) continue;

                float current = skill.m_level;
                float peak = PeakSkillStore.GetPeak(player, skill.m_info.m_skill, current);
                int currentInt = Mathf.FloorToInt(current);
                int peakInt = Mathf.FloorToInt(peak);

                if (peakInt > currentInt)
                {
                    Transform levelTf = Utils.FindChild(elem.transform, "leveltext");
                    TMP_Text levelText = levelTf != null ? levelTf.GetComponent<TMP_Text>() : null;
                    if (levelText != null)
                        levelText.text = $"{currentInt}\u00A0 <color=#7fd4ff>({peakInt})</color>";

                    UITooltip tooltip = elem.GetComponentInChildren<UITooltip>(true);
                    if (tooltip != null && TooltipTextField != null)
                    {
                        string baseTip = TooltipTextField.GetValue(tooltip) as string ?? string.Empty;
                        string extra = $"\nGreatest Level: {peakInt} ({mult:0.#}x XP until recovered)";
                        if (!baseTip.Contains("Greatest Level:"))
                            TooltipTextField.SetValue(tooltip, baseTip + extra);
                    }
                }
            }
        }
    }
    #endregion

    #region 6. Floating Items
    internal static class FloatingItemsPatches
    {
        [HarmonyPatch(typeof(ItemDrop), "Awake")]
        [HarmonyPrefix]
        private static void ItemDropAwakePrefix(ItemDrop __instance)
        {
            if (!GameplayAndCombatQoLPlugin.AllItemsFloatEnabled.Value || __instance == null)
                return;

            if (__instance.GetComponent<Floating>() != null)
                return;

            if (__instance.GetComponent<Rigidbody>() == null)
                return;

            Floating fl = __instance.gameObject.AddComponent<Floating>();
            fl.m_waterLevelOffset = 0.05f;
            fl.m_forceDistance = 1.0f;
            fl.m_force = 0.5f;
            fl.m_balanceForceFraction = 0.02f;
            fl.m_damping = 0.05f;
        }
    }
    #endregion

    #region 7. Dodge Roll Fall Avoidance
    internal static class DodgeRollFallPatches
    {
        private static readonly FieldInfo QueuedDodgeTimerField = AccessTools.Field(typeof(Player), "m_queuedDodgeTimer");
        private static readonly FieldInfo QueuedDodgeDirField = AccessTools.Field(typeof(Player), "m_queuedDodgeDir");
        private static readonly FieldInfo MaxAirAltitudeField = AccessTools.Field(typeof(Character), "m_maxAirAltitude");
        private static bool _forceGroundedForDodge;
        private static int _groundMask;

        private static int GetGroundMask()
        {
            if (_groundMask == 0)
                _groundMask = LayerMask.GetMask("Default", "static_solid", "Default_small", "piece", "terrain", "vehicle");
            return _groundMask;
        }

        private static bool ShouldAllowEarlyAirDodge(Player player)
        {
            if (!GameplayAndCombatQoLPlugin.DodgeRollFallAvoidanceEnabled.Value ||
                player == null ||
                player != Player.m_localPlayer ||
                player.IsOnGround() ||
                player.InDodge() ||
                player.IsSwimming() ||
                player.IsDead() ||
                player.IsSleeping() ||
                player.IsAttached() ||
                player.IsEncumbered())
            {
                return false;
            }

            float maxHeight = Mathf.Clamp(GameplayAndCombatQoLPlugin.AirDodgeStartHeight.Value, 0f, 3.0f);
            if (maxHeight <= 0.01f)
                return false;

            float queued = QueuedDodgeTimerField != null ? (float)QueuedDodgeTimerField.GetValue(player) : 0f;
            if (queued <= 0f)
                return false;

            // Only start the roll early when descending or near the apex (not at takeoff).
            if (player.GetVelocity().y > 1.0f)
                return false;

            const float rayOriginLift = 0.25f;
            Vector3 origin = player.transform.position + Vector3.up * rayOriginLift;
            return Physics.Raycast(origin, Vector3.down, maxHeight + rayOriginLift, GetGroundMask(), QueryTriggerInteraction.Ignore);
        }

        [HarmonyPatch(typeof(Player), "UpdateDodge")]
        [HarmonyPrefix]
        private static void UpdateDodgePrefix(Player __instance)
        {
            _forceGroundedForDodge = ShouldAllowEarlyAirDodge(__instance);
        }

        [HarmonyPatch(typeof(Player), "UpdateDodge")]
        [HarmonyFinalizer]
        private static Exception UpdateDodgeFinalizer(Exception __exception)
        {
            _forceGroundedForDodge = false;
            return __exception;
        }

        [HarmonyPatch(typeof(Player), "UpdateDodge")]
        [HarmonyPostfix]
        private static void UpdateDodgePostfix(Player __instance)
        {
            if (!GameplayAndCombatQoLPlugin.SlopeDodgeStickEnabled.Value ||
                __instance == null ||
                __instance != Player.m_localPlayer ||
                !__instance.InDodge() ||
                __instance.IsOnGround() ||
                __instance.IsSwimming() ||
                __instance.IsDead() ||
                __instance.IsSleeping() ||
                __instance.IsAttached())
            {
                return;
            }

            Rigidbody body = __instance.GetComponent<Rigidbody>();
            if (body == null)
                return;

            Vector3 vel = body.linearVelocity;
            if (vel.y > 0.5f)
                return;

            const float rayOriginLift = 0.45f;
            const float maxSlopeGap = 1.25f;
            Vector3 origin = __instance.transform.position + Vector3.up * rayOriginLift;
            if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit, maxSlopeGap + rayOriginLift, GetGroundMask(), QueryTriggerInteraction.Ignore))
                return;

            // Only follow walkable/rollable slopes, never vertical walls or cliff edges.
            if (hit.normal.y < 0.45f)
                return;

            float gap = __instance.transform.position.y - hit.point.y;
            if (gap <= 0.05f || gap > maxSlopeGap)
                return;

            // Compute desired downward speed both from slope projection and gap closure.
            Vector3 horizVel = new Vector3(vel.x, 0f, vel.z);
            float slopeDownY = 0f;
            if (horizVel.sqrMagnitude > 0.25f && Vector3.Dot(horizVel, hit.normal) > 0f)
            {
                slopeDownY = -Vector3.ProjectOnPlane(horizVel, hit.normal).y;
                if (slopeDownY < 0f) slopeDownY = 0f;
            }

            float targetDownSpeed = Mathf.Clamp(Mathf.Max(slopeDownY, gap * 10f), 2.5f, 10f);
            if (vel.y > -targetDownSpeed)
            {
                vel.y = -targetDownSpeed;
                body.linearVelocity = vel;
            }
        }

        [HarmonyPatch(typeof(Character), nameof(Character.IsOnGround))]
        [HarmonyPostfix]
        private static void IsOnGroundPostfix(Character __instance, ref bool __result)
        {
            if (_forceGroundedForDodge && !__result && __instance == Player.m_localPlayer)
                __result = true;
        }

        [HarmonyPatch(typeof(Player), "SetControls")]
        [HarmonyPostfix]
        private static void SetControlsPostfix(Player __instance, Vector3 movedir, bool dodge)
        {
            if (!GameplayAndCombatQoLPlugin.DodgeRollFallAvoidanceEnabled.Value ||
                !dodge ||
                __instance == null ||
                __instance != Player.m_localPlayer ||
                __instance.IsOnGround() ||
                __instance.IsSwimming() ||
                __instance.IsDead() ||
                __instance.IsSleeping() ||
                __instance.IsAttached() ||
                __instance.IsEncumbered())
            {
                return;
            }

            float buffer = Mathf.Clamp(GameplayAndCombatQoLPlugin.AirDodgeBufferSeconds.Value, 0.3f, 2.5f);
            BufferAirDodge(__instance, movedir, buffer);
        }

        [HarmonyPatch(typeof(Player), "Dodge")]
        [HarmonyPostfix]
        private static void DodgePostfix(Player __instance, Vector3 dodgeDir)
        {
            if (!GameplayAndCombatQoLPlugin.DodgeRollFallAvoidanceEnabled.Value ||
                __instance == null ||
                __instance != Player.m_localPlayer ||
                __instance.IsOnGround())
            {
                return;
            }

            float buffer = Mathf.Clamp(GameplayAndCombatQoLPlugin.AirDodgeBufferSeconds.Value, 0.3f, 2.5f);
            BufferAirDodge(__instance, dodgeDir, buffer);
        }

        private static void BufferAirDodge(Player player, Vector3 dir, float bufferSeconds)
        {
            if (QueuedDodgeTimerField != null)
            {
                float cur = (float)QueuedDodgeTimerField.GetValue(player);
                if (cur < bufferSeconds)
                    QueuedDodgeTimerField.SetValue(player, bufferSeconds);
            }
            if (QueuedDodgeDirField != null)
            {
                Vector3 d = dir.sqrMagnitude > 0.01f ? dir.normalized : player.transform.forward;
                QueuedDodgeDirField.SetValue(player, d);
            }
        }

        [HarmonyPatch(typeof(Character), nameof(Character.Damage))]
        [HarmonyPrefix]
        private static bool AvoidFallDamageWhenDodging(Character __instance, HitData hit)
        {
            if (!GameplayAndCombatQoLPlugin.DodgeRollFallAvoidanceEnabled.Value ||
                __instance == null ||
                __instance != Player.m_localPlayer ||
                hit == null ||
                hit.m_hitType != HitData.HitType.Fall)
            {
                return true;
            }

            Player p = (Player)__instance;
            if (!p.InDodge() && !p.IsDodgeInvincible())
                return true;

            float noDamageHeight = Mathf.Max(4f, GameplayAndCombatQoLPlugin.DodgeFallNoDamageMaxHeight.Value);
            float highMult = Mathf.Clamp01(GameplayAndCombatQoLPlugin.DodgeFallHighMultiplier.Value);
            float fallHeight = MaxAirAltitudeField != null
                ? Mathf.Max(0f, (float)MaxAirAltitudeField.GetValue(p) - p.transform.position.y)
                : 0f;

            if (fallHeight <= noDamageHeight)
                return false;

            float overHeight = fallHeight - noDamageHeight;
            float scaled = (overHeight / 16f) * 100f;
            hit.m_damage.m_damage = Mathf.Min(scaled, hit.m_damage.m_damage * highMult);
            return hit.m_damage.m_damage > 0.5f;
        }
    }
    #endregion

    #region 8. Staged Crossbow Reload
    internal static class StagedCrossbowReloadPatches
    {
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ItemDrop.ItemData, ReloadStageState> States = new();
        private static readonly FieldInfo ActionQueueField = AccessTools.Field(typeof(Player), "m_actionQueue");
        private static readonly FieldInfo LeftItemField = AccessTools.Field(typeof(Humanoid), "m_leftItem");
        private static readonly FieldInfo WeaponLoadedField = AccessTools.Field(typeof(Player), "m_weaponLoaded");
        private static readonly MethodInfo SetWeaponLoadedMethod = AccessTools.Method(typeof(Player), "SetWeaponLoaded", new[] { typeof(ItemDrop.ItemData) });
        private static bool _inUnequipItem;

        private sealed class ReloadStageState
        {
            public float LatchedFraction;
            public bool WasLoaded;
            public bool KeepLoadedOnHolster;
        }

        [HarmonyPatch(typeof(Humanoid), nameof(Humanoid.UnequipItem))]
        [HarmonyPrefix]
        private static void UnequipItemPrefix(Humanoid __instance, ItemDrop.ItemData item)
        {
            if (!GameplayAndCombatQoLPlugin.KeepLoadedBoltOnHolster.Value ||
                __instance == null ||
                __instance != Player.m_localPlayer ||
                item == null ||
                WeaponLoadedField == null)
            {
                return;
            }

            _inUnequipItem = true;
            if (WeaponLoadedField.GetValue(__instance) == item)
            {
                ReloadStageState state = States.GetOrCreateValue(item);
                state.KeepLoadedOnHolster = true;
                state.WasLoaded = true;
                state.LatchedFraction = 1f;
            }
        }

        [HarmonyPatch(typeof(Humanoid), nameof(Humanoid.UnequipItem))]
        [HarmonyPostfix]
        private static void UnequipItemPostfix()
        {
            _inUnequipItem = false;
        }

        [HarmonyPatch(typeof(Player), nameof(Player.ResetLoadedWeapon))]
        [HarmonyPrefix]
        private static void ResetLoadedWeaponPrefix(Player __instance)
        {
            if (_inUnequipItem || __instance == null || __instance != Player.m_localPlayer || WeaponLoadedField == null)
                return;

            if (WeaponLoadedField.GetValue(__instance) is ItemDrop.ItemData loaded && States.TryGetValue(loaded, out ReloadStageState state))
            {
                state.KeepLoadedOnHolster = false;
                state.WasLoaded = false;
                state.LatchedFraction = 0f;
            }
        }

        [HarmonyPatch(typeof(Humanoid), nameof(Humanoid.EquipItem))]
        [HarmonyPostfix]
        private static void EquipItemPostfix(Humanoid __instance, ItemDrop.ItemData item, bool __result)
        {
            if (!GameplayAndCombatQoLPlugin.KeepLoadedBoltOnHolster.Value ||
                !__result ||
                __instance == null ||
                __instance != Player.m_localPlayer ||
                item == null ||
                SetWeaponLoadedMethod == null)
            {
                return;
            }

            if (States.TryGetValue(item, out ReloadStageState state) && state.KeepLoadedOnHolster)
            {
                SetWeaponLoadedMethod.Invoke(__instance, new object[] { item });
                state.WasLoaded = true;
                state.LatchedFraction = 1f;
            }
        }

        [HarmonyPatch(typeof(Player), "Update")]
        [HarmonyPostfix]
        private static void PlayerUpdatePostfix(Player __instance)
        {
            if (!GameplayAndCombatQoLPlugin.StagedCrossbowReloadEnabled.Value ||
                __instance == null ||
                __instance != Player.m_localPlayer ||
                ActionQueueField == null)
            {
                return;
            }

            ItemDrop.ItemData leftItem = LeftItemField?.GetValue(__instance) as ItemDrop.ItemData;
            if (leftItem == null || leftItem.m_shared?.m_attack == null || !leftItem.m_shared.m_attack.m_requiresReload)
                return;

            ReloadStageState state = States.GetOrCreateValue(leftItem);
            if (__instance.IsWeaponLoaded())
            {
                state.WasLoaded = true;
                state.LatchedFraction = 1f;
                return;
            }

            if (state.WasLoaded)
            {
                state.WasLoaded = false;
                state.LatchedFraction = 0f;
            }

            if (ActionQueueField.GetValue(__instance) is not List<Player.MinorActionData> queue)
                return;

            int stages = Mathf.Clamp(GameplayAndCombatQoLPlugin.CrossbowReloadStages.Value, 2, 6);
            float step = 1f / stages;

            for (int i = 0; i < queue.Count; i++)
            {
                Player.MinorActionData act = queue[i];
                if (act == null || act.m_type != Player.MinorActionData.ActionType.Reload || act.m_duration <= 0.01f)
                    continue;

                float floorTime = state.LatchedFraction * act.m_duration;
                if (act.m_time < floorTime)
                    act.m_time = floorTime;

                float curFrac = Mathf.Clamp01(act.m_time / act.m_duration);
                float achieved = Mathf.Floor(curFrac / step + 0.001f) * step;
                if (achieved > state.LatchedFraction)
                    state.LatchedFraction = Mathf.Clamp01(achieved);
                break;
            }
        }
    }
    #endregion

    #region 9. Retrievable Arrows
    internal static class RetrievableArrowsPatches
    {
        private static readonly FieldInfo DidHitField = AccessTools.Field(typeof(Projectile), "m_didHit");
        private static readonly FieldInfo OwnerField = AccessTools.Field(typeof(Projectile), "m_owner");
        private static readonly FieldInfo AmmoField = AccessTools.Field(typeof(Projectile), "m_ammo");
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Character, Dictionary<GameObject, int>> EmbeddedArrows = new();

        private static GameObject ResolveAmmoPrefab(ItemDrop.ItemData ammo)
        {
            if (ammo == null || ammo.m_shared == null || ammo.m_shared.m_itemType != ItemDrop.ItemData.ItemType.Ammo)
                return null;

            if (ammo.m_dropPrefab != null)
                return ammo.m_dropPrefab;

            if (ObjectDB.instance != null && !string.IsNullOrEmpty(ammo.m_shared.m_name))
            {
                foreach (GameObject pf in ObjectDB.instance.m_items)
                {
                    ItemDrop id = pf != null ? pf.GetComponent<ItemDrop>() : null;
                    if (id != null && id.m_itemData?.m_shared?.m_name == ammo.m_shared.m_name)
                        return pf;
                }
            }
            return null;
        }

        private static void SpawnAmmoDrop(GameObject prefab, int count, Vector3 pos)
        {
            if (prefab == null || count <= 0)
                return;

            int remaining = count;
            while (remaining > 0)
            {
                GameObject go = UnityEngine.Object.Instantiate(prefab, pos, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
                ItemDrop id = go != null ? go.GetComponent<ItemDrop>() : null;
                if (id == null)
                    break;

                int maxStack = Math.Max(1, id.m_itemData.m_shared.m_maxStackSize);
                int stack = Math.Min(remaining, maxStack);
                id.m_itemData.m_stack = stack;
                remaining -= stack;
            }
        }

        [HarmonyPatch(typeof(Projectile), "OnHit")]
        [HarmonyPrefix]
        private static void ProjectileOnHitPrefix(Projectile __instance, out bool __state)
        {
            __state = __instance != null && DidHitField != null && (bool)DidHitField.GetValue(__instance);
        }

        [HarmonyPatch(typeof(Projectile), "OnHit")]
        [HarmonyPostfix]
        private static void ProjectileOnHitPostfix(Projectile __instance, Collider collider, Vector3 hitPoint, bool water, Vector3 normal, bool __state)
        {
            if (!GameplayAndCombatQoLPlugin.RetrievableArrowsEnabled.Value || __instance == null || __state)
                return;

            if (__instance.m_respawnItemOnHit || DidHitField == null || !(bool)DidHitField.GetValue(__instance))
                return;

            if (OwnerField?.GetValue(__instance) is not Character owner || owner != Player.m_localPlayer)
                return;

            if (AmmoField?.GetValue(__instance) is not ItemDrop.ItemData ammo)
                return;

            GameObject ammoPrefab = ResolveAmmoPrefab(ammo);
            if (ammoPrefab == null)
                return;

            Character hitChar = collider != null ? collider.GetComponentInParent<Character>() : null;
            if (hitChar != null && !hitChar.IsPlayer())
            {
                var map = EmbeddedArrows.GetOrCreateValue(hitChar);
                map[ammoPrefab] = map.TryGetValue(ammoPrefab, out int cur) ? cur + 1 : 1;
                return;
            }

            float chance = Mathf.Clamp01(GameplayAndCombatQoLPlugin.ArrowRecoveryChance.Value);
            if (UnityEngine.Random.value <= chance)
            {
                Vector3 dropPos = hitPoint + normal * 0.15f + Vector3.up * 0.08f;
                SpawnAmmoDrop(ammoPrefab, 1, dropPos);
            }
        }

        [HarmonyPatch(typeof(Character), "OnDeath")]
        [HarmonyPrefix]
        private static void CharacterOnDeathPrefix(Character __instance)
        {
            if (!GameplayAndCombatQoLPlugin.RetrievableArrowsEnabled.Value || __instance == null || __instance.IsPlayer())
                return;

            if (!EmbeddedArrows.TryGetValue(__instance, out Dictionary<GameObject, int> map) || map.Count == 0)
                return;

            float chance = Mathf.Clamp01(GameplayAndCombatQoLPlugin.ArrowRecoveryChance.Value);
            Vector3 dropPos = __instance.GetCenterPoint() + Vector3.up * 0.25f;

            foreach (var kv in map)
            {
                float expected = chance * kv.Value;
                int dropCount = Mathf.FloorToInt(expected);
                if (UnityEngine.Random.value < (expected - dropCount))
                    dropCount++;

                if (dropCount > 0)
                    SpawnAmmoDrop(kv.Key, dropCount, dropPos);
            }

            map.Clear();
        }
    }
    #endregion

    #region 10. Bow Out-of-Stamina Auto-Fire
    internal static class BowOutOfStaminaFirePatches
    {
        private static readonly FieldInfo AttackDrawTimeField = AccessTools.Field(typeof(Humanoid), "m_attackDrawTime");
        private static readonly FieldInfo AttackHoldField = AccessTools.Field(typeof(Character), "m_attackHold");
        private static readonly FieldInfo BlockingField = AccessTools.Field(typeof(Character), "m_blocking");

        [HarmonyPatch(typeof(Player), "UpdateAttackBowDraw")]
        [HarmonyPrefix]
        private static void UpdateAttackBowDrawPrefix(Player __instance, out float __state)
        {
            __state = 0f;
            if (!GameplayAndCombatQoLPlugin.BowOutOfStaminaFireEnabled.Value ||
                __instance == null ||
                __instance != Player.m_localPlayer ||
                AttackDrawTimeField == null)
            {
                return;
            }

            float drawTime = (float)AttackDrawTimeField.GetValue(__instance);
            if (drawTime > 0f)
                __state = drawTime;
        }

        [HarmonyPatch(typeof(Player), "UpdateAttackBowDraw")]
        [HarmonyPostfix]
        private static void UpdateAttackBowDrawPostfix(Player __instance, float __state)
        {
            if (!GameplayAndCombatQoLPlugin.BowOutOfStaminaFireEnabled.Value ||
                __state <= 0f ||
                __instance == null ||
                __instance != Player.m_localPlayer ||
                AttackDrawTimeField == null ||
                AttackHoldField == null)
            {
                return;
            }

            float curDrawTime = (float)AttackDrawTimeField.GetValue(__instance);
            bool attackHold = (bool)AttackHoldField.GetValue(__instance);
            bool blocking = BlockingField != null && (bool)BlockingField.GetValue(__instance);

            if (curDrawTime <= 0f &&
                attackHold &&
                !blocking &&
                !__instance.InAttack() &&
                !__instance.InMinorAction() &&
                !__instance.IsAttached())
            {
                AttackDrawTimeField.SetValue(__instance, __state);
                __instance.StartAttack(null, false);
                AttackDrawTimeField.SetValue(__instance, 0f);
            }
        }
    }
    #endregion

    #region 11. Auto-Equip Shield
    internal static class AutoEquipShieldPatches
    {
        private const string LastShieldKey = "GCQ_LastShield";
        private static readonly FieldInfo LeftItemField = AccessTools.Field(typeof(Humanoid), "m_leftItem");
        private static bool _isAutoEquipping;

        [HarmonyPatch(typeof(Humanoid), nameof(Humanoid.EquipItem))]
        [HarmonyPostfix]
        private static void EquipItemPostfix(Humanoid __instance, ItemDrop.ItemData item, bool __result)
        {
            if (!_isAutoEquipping && __result && item != null && __instance is Player player && player == Player.m_localPlayer)
            {
                if (!GameplayAndCombatQoLPlugin.AutoEquipShieldEnabled.Value)
                    return;

                var itemType = item.m_shared.m_itemType;
                if (itemType == ItemDrop.ItemData.ItemType.Shield)
                {
                    if (GameplayAndCombatQoLPlugin.AutoEquipShieldRememberLast.Value && player.m_customData != null)
                        player.m_customData[LastShieldKey] = item.m_shared.m_name;
                    return;
                }

                if (itemType != ItemDrop.ItemData.ItemType.OneHandedWeapon)
                    return;

                if (item.m_shared.m_buildPieces != null || item.m_shared.m_skillType == Skills.SkillType.None)
                    return;

                if (player.IsDead() || player.IsSwimming() || player.IsTeleporting())
                    return;

                if (LeftItemField?.GetValue(player) != null)
                    return;

                ItemDrop.ItemData shield = FindPreferredOrBestShield(player);
                if (shield == null)
                    return;

                try
                {
                    _isAutoEquipping = true;
                    player.EquipItem(shield, false);
                }
                finally
                {
                    _isAutoEquipping = false;
                }
            }
        }

        internal static ItemDrop.ItemData FindPreferredOrBestShield(Player player)
        {
            Inventory inv = player.GetInventory();
            if (inv == null)
                return null;

            string preferredName = null;
            if (GameplayAndCombatQoLPlugin.AutoEquipShieldRememberLast.Value
                && player.m_customData != null
                && player.m_customData.TryGetValue(LastShieldKey, out string saved)
                && !string.IsNullOrEmpty(saved))
            {
                preferredName = saved;
            }

            ItemDrop.ItemData preferred = null;
            ItemDrop.ItemData best = null;
            float bestBlock = -1f;

            var items = inv.GetAllItems();
            for (int i = 0; i < items.Count; i++)
            {
                ItemDrop.ItemData it = items[i];
                if (it == null || it.m_shared.m_itemType != ItemDrop.ItemData.ItemType.Shield)
                    continue;
                if (it.m_shared.m_useDurability && it.m_durability <= 0f)
                    continue;

                if (preferredName != null && it.m_shared.m_name == preferredName)
                {
                    if (preferred == null || it.m_quality > preferred.m_quality)
                        preferred = it;
                }

                float bp = it.GetBlockPower(it.m_quality);
                if (bp > bestBlock)
                {
                    bestBlock = bp;
                    best = it;
                }
            }

            return preferred ?? best;
        }
    }
    #endregion

    #region 12. Stop, Drop, and Roll
    internal static class StopDropAndRollPatches
    {
        private static readonly FieldInfo CharacterField = AccessTools.Field(typeof(StatusEffect), "m_character");
        private static readonly FieldInfo TimeField = AccessTools.Field(typeof(StatusEffect), "m_time");
        private static readonly FieldInfo StartEffectInstancesField = AccessTools.Field(typeof(StatusEffect), "m_startEffectInstances");
        private static readonly FieldInfo TimerField = AccessTools.Field(typeof(SE_Burning), "m_timer");
        private static readonly FieldInfo FireDamageLeftField = AccessTools.Field(typeof(SE_Burning), "m_fireDamageLeft");
        private static readonly FieldInfo FireDamagePerHitField = AccessTools.Field(typeof(SE_Burning), "m_fireDamagePerHit");
        private static readonly FieldInfo SpiritDamageLeftField = AccessTools.Field(typeof(SE_Burning), "m_spiritDamageLeft");
        private static readonly FieldInfo MinimumDamageTickField = AccessTools.Field(typeof(SE_Burning), "m_minimumDamageTick");

        private sealed class BurnVisualState
        {
            public float VisualScale = 1f;
            public readonly Dictionary<ParticleSystem, (float rate, float size, float life)> PsBaselines = new();
            public readonly Dictionary<Light, float> LightBaselines = new();
            public readonly Dictionary<Transform, Vector3> ScaleBaselines = new();
        }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SE_Burning, BurnVisualState> VisualStates = new();

        private static bool _wasInDodge;
        private static bool _activeRollSmother;
        private static float _rollStartTime = -1f;
        private static float _rollDuration = 0.58f;
        private static SE_Burning _rollTargetBurn;
        private static float _rollStartFireLeft;
        private static float _rollStartFirePerHit;
        private static float _rollTargetFireLeft;
        private static float _rollStartVisual;
        private static float _rollTargetVisual;
        private static float _rollStartSeTime;
        private static float _rollTargetSeTime;
        private static bool _rollWillExtinguish;
        private static float _lastIgniteTime = -1f;
        private static Player _trackedPlayer;

        [HarmonyPatch(typeof(SE_Burning), nameof(SE_Burning.AddFireDamage))]
        [HarmonyPostfix]
        private static void AddFireDamagePostfix(SE_Burning __instance, float damage)
        {
            if (!GameplayAndCombatQoLPlugin.StopDropAndRollEnabled.Value || __instance == null || damage <= 0f)
                return;

            Character owner = CharacterField?.GetValue(__instance) as Character;
            if (owner != null && owner == Player.m_localPlayer)
            {
                _lastIgniteTime = Time.time;
                if (_rollTargetBurn == __instance)
                    _activeRollSmother = false;
                ApplyBurnVisualIntensity(__instance, 1f);
            }
        }

        internal static void UpdateLocalPlayer(Player player)
        {
            if (player == null || player != _trackedPlayer)
            {
                _trackedPlayer = player;
                _wasInDodge = false;
                _activeRollSmother = false;
                _rollTargetBurn = null;
                _rollStartTime = -1f;
                _lastIgniteTime = -1f;
            }

            if (player == null || player.IsDead() || player.IsSwimming() || player.IsAttached())
            {
                _wasInDodge = false;
                _activeRollSmother = false;
                _rollTargetBurn = null;
                return;
            }

            bool inDodge = player.InDodge();
            if (inDodge && !_wasInDodge)
                BeginRollSmother(player);

            if (_activeRollSmother)
                StepRollSmother(player, inDodge);

            _wasInDodge = inDodge;
        }

        private static void BeginRollSmother(Player player)
        {
            _activeRollSmother = false;
            _rollTargetBurn = null;

            if (player == null || FireDamageLeftField == null || FireDamagePerHitField == null)
                return;

            SEMan seman = player.GetSEMan();
            if (seman == null)
                return;

            SE_Burning burning = seman.GetStatusEffect(SEMan.s_statusEffectBurning) as SE_Burning;
            if (burning == null)
            {
                _lastIgniteTime = -1f;
                return;
            }

            float fireLeft = (float)FireDamageLeftField.GetValue(burning);
            if (fireLeft <= 0f)
                return;

            float seTime = TimeField != null ? (float)TimeField.GetValue(burning) : 0f;
            float age = _lastIgniteTime >= 0f ? Mathf.Max(0f, Time.time - _lastIgniteTime) : Mathf.Max(0f, seTime);
            float oldBurnSeconds = Mathf.Max(0.5f, GameplayAndCombatQoLPlugin.StopDropAndRollOldBurnSeconds.Value);
            float minTick = MinimumDamageTickField != null ? (float)MinimumDamageTickField.GetValue(burning) : 1f;
            float extinguishFloor = Mathf.Max(1.0f, minTick);

            float smotherFraction;
            bool willExtinguish;
            if (age >= oldBurnSeconds)
            {
                smotherFraction = 1f;
                willExtinguish = true;
            }
            else
            {
                float ageT = Mathf.Clamp01(age / oldBurnSeconds);
                float freshFraction = Mathf.Clamp(GameplayAndCombatQoLPlugin.StopDropAndRollFreshFraction.Value, 0.1f, 1.0f);
                float baseFraction = Mathf.Lerp(freshFraction, 1.0f, ageT);

                float dmgRef = Mathf.Max(1f, GameplayAndCombatQoLPlugin.StopDropAndRollHeavyDamageRef.Value);
                float dmgRatio = Mathf.Clamp01(fireLeft / dmgRef);
                float dmgFactor = Mathf.Lerp(1.15f, 0.75f, dmgRatio);

                float variability = Mathf.Clamp(GameplayAndCombatQoLPlugin.StopDropAndRollVariability.Value, 0f, 0.35f);
                float jitter = variability > 0f ? UnityEngine.Random.Range(-variability, variability) : 0f;

                smotherFraction = Mathf.Clamp(baseFraction * dmgFactor + jitter, 0.20f, 1.0f);
                float projectedLeft = fireLeft * (1f - smotherFraction);
                willExtinguish = smotherFraction >= 0.99f || projectedLeft <= extinguishFloor;
            }

            BurnVisualState vis = VisualStates.GetOrCreateValue(burning);
            _rollTargetBurn = burning;
            _rollStartTime = Time.time;
            _rollDuration = 0.58f;
            _rollStartFireLeft = fireLeft;
            _rollStartFirePerHit = (float)FireDamagePerHitField.GetValue(burning);
            _rollTargetFireLeft = willExtinguish ? 0f : fireLeft * (1f - smotherFraction);
            _rollStartVisual = Mathf.Clamp01(vis.VisualScale);
            _rollTargetVisual = willExtinguish ? 0f : Mathf.Clamp(_rollStartVisual * (1f - smotherFraction * 0.85f), 0.22f, 1f);
            _rollStartSeTime = seTime;
            float ttl = burning.m_ttl > 0.1f ? burning.m_ttl : 5f;
            _rollTargetSeTime = willExtinguish
                ? Mathf.Max(seTime, ttl * 0.96f)
                : Mathf.Min(ttl * 0.92f, seTime + (ttl - seTime) * smotherFraction * 0.65f);
            _rollWillExtinguish = willExtinguish;
            _activeRollSmother = true;
        }

        private static void StepRollSmother(Player player, bool inDodge)
        {
            SEMan seman = player.GetSEMan();
            SE_Burning burning = _rollTargetBurn;
            if (seman == null || burning == null || seman.GetStatusEffect(SEMan.s_statusEffectBurning) != burning)
            {
                _activeRollSmother = false;
                _rollTargetBurn = null;
                return;
            }

            float elapsed = Mathf.Max(0f, Time.time - _rollStartTime);
            float t = Mathf.Clamp01(elapsed / _rollDuration);
            bool finished = t >= 1f || (!inDodge && elapsed >= 0.22f);
            float progress = finished ? 1f : (t * t * (3f - 2f * t));

            // Keep an extinguishing burn from ticking extra damage while actively rolling it out
            if (_rollWillExtinguish && !finished && TimerField != null)
            {
                float curTimer = (float)TimerField.GetValue(burning);
                if (curTimer < 0.25f)
                    TimerField.SetValue(burning, 0.25f);
            }

            float curVisual = Mathf.Lerp(_rollStartVisual, _rollTargetVisual, progress);
            ApplyBurnVisualIntensity(burning, curVisual);

            if (TimeField != null)
                TimeField.SetValue(burning, Mathf.Lerp(_rollStartSeTime, _rollTargetSeTime, progress));

            if (!finished)
            {
                float curLeft = Mathf.Lerp(_rollStartFireLeft, _rollTargetFireLeft, progress);
                float ratio = _rollStartFireLeft > 0.001f ? curLeft / _rollStartFireLeft : 0f;
                FireDamageLeftField.SetValue(burning, Mathf.Max(0f, curLeft));
                FireDamagePerHitField.SetValue(burning, Mathf.Max(0.1f, _rollStartFirePerHit * ratio));
                return;
            }

            // Finalize end of roll
            _activeRollSmother = false;
            _rollTargetBurn = null;

            if (_rollWillExtinguish)
            {
                ExtinguishFire(seman, burning);
            }
            else
            {
                float ratio = _rollStartFireLeft > 0.001f ? _rollTargetFireLeft / _rollStartFireLeft : 0f;
                FireDamageLeftField.SetValue(burning, Mathf.Max(0f, _rollTargetFireLeft));
                FireDamagePerHitField.SetValue(burning, Mathf.Max(0.1f, _rollStartFirePerHit * ratio));
            }
        }

        private static void ApplyBurnVisualIntensity(SE_Burning burning, float intensity01)
        {
            if (burning == null || StartEffectInstancesField == null)
                return;

            float k = Mathf.Clamp01(intensity01);
            BurnVisualState vis = VisualStates.GetOrCreateValue(burning);
            vis.VisualScale = k;

            GameObject[] instances = StartEffectInstancesField.GetValue(burning) as GameObject[];
            if (instances == null)
                return;

            for (int i = 0; i < instances.Length; i++)
            {
                GameObject go = instances[i];
                if (go == null)
                    continue;

                Transform tr = go.transform;
                if (!vis.ScaleBaselines.TryGetValue(tr, out Vector3 baseScale))
                {
                    baseScale = tr.localScale;
                    vis.ScaleBaselines[tr] = baseScale;
                }
                tr.localScale = baseScale * Mathf.Lerp(0.25f, 1.0f, k);

                ParticleSystem[] systems = go.GetComponentsInChildren<ParticleSystem>(true);
                for (int j = 0; j < systems.Length; j++)
                {
                    ParticleSystem ps = systems[j];
                    if (ps == null) continue;
                    var main = ps.main;
                    var emission = ps.emission;

                    if (!vis.PsBaselines.TryGetValue(ps, out var b))
                    {
                        b = (emission.rateOverTimeMultiplier, main.startSizeMultiplier, main.startLifetimeMultiplier);
                        vis.PsBaselines[ps] = b;
                    }

                    emission.rateOverTimeMultiplier = k > 0.02f ? b.rate * Mathf.Lerp(0.18f, 1.0f, k) : 0f;
                    main.startSizeMultiplier = b.size * Mathf.Lerp(0.30f, 1.0f, k);
                    main.startLifetimeMultiplier = b.life * Mathf.Lerp(0.42f, 1.0f, k);
                }

                Light[] lights = go.GetComponentsInChildren<Light>(true);
                for (int j = 0; j < lights.Length; j++)
                {
                    Light l = lights[j];
                    if (l == null) continue;
                    if (!vis.LightBaselines.TryGetValue(l, out float baseIntensity))
                    {
                        baseIntensity = l.intensity;
                        vis.LightBaselines[l] = baseIntensity;
                    }
                    l.intensity = baseIntensity * k;
                }
            }
        }

        private static void ExtinguishFire(SEMan seman, SE_Burning burning)
        {
            FireDamageLeftField.SetValue(burning, 0f);
            FireDamagePerHitField.SetValue(burning, 0f);
            _lastIgniteTime = -1f;

            float spiritLeft = SpiritDamageLeftField != null ? (float)SpiritDamageLeftField.GetValue(burning) : 0f;
            if (spiritLeft <= 0f)
                seman.RemoveStatusEffect(burning, false);
        }
    }
    #endregion

    #region 13. Wind-Blown Capes
    internal static class WindBlownCapesPatches
    {
        private class ClothBaseline
        {
            public Vector3 External;
            public Vector3 Random;
            public float Phase;
        }

        private class MagicaBaseline
        {
            public float BaseWindInfluence;
            public bool HasBase;
        }

        private static readonly FieldInfo ShoulderInstancesField = AccessTools.Field(typeof(VisEquipment), "m_shoulderItemInstances");
        private static readonly FieldInfo ShelterClothField = AccessTools.Field(typeof(PlayerClothWindShelter), "m_cloth");
        private static readonly FieldInfo ShelterPlayerField = AccessTools.Field(typeof(PlayerClothWindShelter), "m_player");
        private static readonly FieldInfo ShelterBaseWindField = AccessTools.Field(typeof(PlayerClothWindShelter), "m_baseWindInfluence");

        private static PropertyInfo _magicaSerializeDataProp;
        private static FieldInfo _magicaWindField;
        private static FieldInfo _magicaInfluenceField;
        private static FieldInfo _magicaFrequencyField;
        private static FieldInfo _magicaTurbulenceField;
        private static FieldInfo _magicaBlendField;
        private static FieldInfo _magicaSyncField;
        private static FieldInfo _magicaDepthWeightField;
        private static FieldInfo _magicaMovingWindField;
        private static FieldInfo _magicaGravityField;
        private static FieldInfo _magicaGravityDirField;
        private static FieldInfo _magicaGravityFalloffField;
        private static FieldInfo _magicaAngleRestField;
        private static FieldInfo _magicaAngleLimitField;
        private static FieldInfo _magicaMotionField;
        private static FieldInfo _magicaInertiaField;
        private static ConstructorInfo _float3Ctor;
        private static MethodInfo _magicaSetParamChangeMethod;
        private static MethodInfo _magicaAddForceMethod;
        private static object _magicaForceModeVelAdd;
        private static Type _magicaClothType;
        private static Type _magicaWindZoneType;
        private static FieldInfo _wzModeField;
        private static FieldInfo _wzMainField;
        private static FieldInfo _wzTurbField;
        private static FieldInfo _wzIsAdditionField;
        private static MethodInfo _wzSetDirMethod;
        private static object _wzModeGlobalDir;
        private static Component _customWindZone;
        private static bool _magicaReflected;

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Cloth, ClothBaseline> ClothBaselines = new();
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<PlayerClothWindShelter, MagicaBaseline> MagicaBaselines = new();
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Component, MagicaRuntimeState> MagicaStates = new();
        private static readonly List<VisEquipment> TrackedVis = new();
        private static readonly Dictionary<VisEquipment, Cloth[]> CachedCloths = new();
        private static readonly Dictionary<VisEquipment, Component[]> CachedMagicaCloths = new();
        private static readonly Dictionary<VisEquipment, GameObject> CachedShoulderRoot = new();
        private static bool _wasEnabled = true;

        private class MagicaRuntimeState
        {
            public bool HasBaseline;
            public bool UpperFlexApplied;
            public float BaseGravity = 5f;
            public float BaseGravityFalloff;
            public float BaseDepthWeight;
            public Vector3 BaseGravityDir = Vector3.down;
            public float LastInfluence = -1f;
            public float LastTurbulence = -1f;
            public float LastMovingWind = -1f;
            public float LastParamUpdateTime = -10f;
            public float Phase;
        }

        private static void EnsureMagicaReflection(object magicaCloth)
        {
            if (_magicaReflected)
                return;

            Type mcType = magicaCloth != null ? magicaCloth.GetType() : AccessTools.TypeByName("MagicaCloth2.MagicaCloth");
            if (mcType == null)
                return;

            _magicaReflected = true;
            _magicaClothType = mcType;
            _magicaSerializeDataProp = mcType.GetProperty("SerializeData", BindingFlags.Public | BindingFlags.Instance);
            Type sdType = _magicaSerializeDataProp?.PropertyType;
            _magicaWindField = sdType?.GetField("wind", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            _magicaGravityField = sdType?.GetField("gravity", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            _magicaGravityDirField = sdType?.GetField("gravityDirection", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            _magicaGravityFalloffField = sdType?.GetField("gravityFalloff", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            _magicaAngleRestField = sdType?.GetField("angleRestorationConstraint", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            _magicaAngleLimitField = sdType?.GetField("angleLimitConstraint", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            _magicaMotionField = sdType?.GetField("motionConstraint", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            _magicaInertiaField = sdType?.GetField("inertiaConstraint", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (_magicaGravityDirField != null)
                _float3Ctor = _magicaGravityDirField.FieldType.GetConstructor(new[] { typeof(float), typeof(float), typeof(float) });

            Type windType = _magicaWindField?.FieldType;
            _magicaInfluenceField = windType?.GetField("influence", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            _magicaFrequencyField = windType?.GetField("frequency", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            _magicaTurbulenceField = windType?.GetField("turbulence", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            _magicaBlendField = windType?.GetField("blend", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            _magicaSyncField = windType?.GetField("synchronization", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            _magicaDepthWeightField = windType?.GetField("depthWeight", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            _magicaMovingWindField = windType?.GetField("movingWind", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            _magicaSetParamChangeMethod = mcType.GetMethod("SetParameterChange", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);

            Type forceModeType = AccessTools.TypeByName("MagicaCloth2.ClothForceMode");
            if (forceModeType != null)
            {
                _magicaAddForceMethod = mcType.GetMethod("AddForce", BindingFlags.Public | BindingFlags.Instance, null,
                    new[] { typeof(Vector3), typeof(float), forceModeType }, null);
                try { _magicaForceModeVelAdd = Enum.Parse(forceModeType, "VelocityAdd"); } catch { }
            }

            _magicaWindZoneType = AccessTools.TypeByName("MagicaCloth2.MagicaWindZone");
            if (_magicaWindZoneType != null)
            {
                _wzModeField = _magicaWindZoneType.GetField("mode", BindingFlags.Public | BindingFlags.Instance);
                _wzMainField = _magicaWindZoneType.GetField("main", BindingFlags.Public | BindingFlags.Instance);
                _wzTurbField = _magicaWindZoneType.GetField("turbulence", BindingFlags.Public | BindingFlags.Instance);
                _wzIsAdditionField = _magicaWindZoneType.GetField("isAddition", BindingFlags.Public | BindingFlags.Instance);
                _wzSetDirMethod = _magicaWindZoneType.GetMethod("SetWindDirection", BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(Vector3), typeof(bool) }, null);
                Type modeType = _magicaWindZoneType.GetNestedType("Mode", BindingFlags.Public);
                if (modeType != null)
                    try { _wzModeGlobalDir = Enum.Parse(modeType, "GlobalDirection"); } catch { }
            }
        }

        private static MethodInfo _clothProcessInitMethod;
        private static PropertyInfo _clothProcessClothProp;
        private static MethodInfo _magicaGetSerializeData2Method;
        private static bool _magicaBuildPatched;

        internal static void PatchMagicaBuildIfAvailable(Harmony harmony)
        {
            if (_magicaBuildPatched || harmony == null)
                return;
            EnsureMagicaReflection(null);
            if (_magicaClothType == null)
                return;

            _magicaGetSerializeData2Method = _magicaClothType.GetMethod("GetSerializeData2", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
            Type procType = AccessTools.TypeByName("MagicaCloth2.ClothProcess");
            if (procType != null)
            {
                _clothProcessInitMethod = procType.GetMethod("Init", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null, Type.EmptyTypes, null);
                _clothProcessClothProp = procType.GetProperty("cloth", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (_clothProcessInitMethod != null && _clothProcessClothProp != null)
                {
                    MethodInfo prefix = AccessTools.Method(typeof(WindBlownCapesPatches), nameof(ClothProcessInitPrefix));
                    harmony.Patch(_clothProcessInitMethod, prefix: new HarmonyMethod(prefix));
                    _magicaBuildPatched = true;
                }
            }
        }

        private static void ClothProcessInitPrefix(object __instance)
        {
            if (!GameplayAndCombatQoLPlugin.WindBlownCapesEnabled.Value || __instance == null || _clothProcessClothProp == null)
                return;

            if (_clothProcessClothProp.GetValue(__instance, null) is not Component comp)
                return;

            // Only adjust player cape cloth (Init may run in Awake before VisEquipment reparents the cape,
            // so also check PlayerClothWindShelter or cape prefab naming)
            bool isCape = comp.GetComponent<PlayerClothWindShelter>() != null ||
                          comp.GetComponentInParent<PlayerClothWindShelter>() != null ||
                          comp.GetComponentInParent<VisEquipment>() != null ||
                          comp.name.IndexOf("cape", StringComparison.OrdinalIgnoreCase) >= 0 ||
                          (comp.transform.root != null && comp.transform.root.name.IndexOf("cape", StringComparison.OrdinalIgnoreCase) >= 0);
            if (!isCape)
                return;

            try
            {
                object sd2 = _magicaGetSerializeData2Method?.Invoke(comp, null);
                if (sd2 == null)
                    return;

                FieldInfo selField = sd2.GetType().GetField("selectionData", BindingFlags.Public | BindingFlags.Instance);
                object sel = selField?.GetValue(sd2);
                if (sel == null)
                    return;

                Array positions = sel.GetType().GetField("positions", BindingFlags.Public | BindingFlags.Instance)?.GetValue(sel) as Array;
                Array attributes = sel.GetType().GetField("attributes", BindingFlags.Public | BindingFlags.Instance)?.GetValue(sel) as Array;
                if (positions == null || attributes == null || positions.Length < 6 || positions.Length != attributes.Length)
                    return;

                Type attrType = attributes.GetType().GetElementType();
                FieldInfo valField = attrType?.GetField("Value", BindingFlags.Public | BindingFlags.Instance);
                Type posType = positions.GetType().GetElementType();
                FieldInfo posXField = posType?.GetField("x", BindingFlags.Public | BindingFlags.Instance);
                FieldInfo posYField = posType?.GetField("y", BindingFlags.Public | BindingFlags.Instance);
                FieldInfo posZField = posType?.GetField("z", BindingFlags.Public | BindingFlags.Instance);
                if (valField == null || posXField == null || posYField == null || posZField == null)
                    return;

                // Compute coordinate-system-independent downward drape axis from Fixed centroid to Move centroid
                Vector3 fixedSum = Vector3.zero;
                Vector3 moveSum = Vector3.zero;
                int fixedCount = 0;
                int moveCount = 0;
                Vector3[] pts = new Vector3[positions.Length];
                byte[] vals = new byte[positions.Length];

                for (int i = 0; i < positions.Length; i++)
                {
                    object pObj = positions.GetValue(i);
                    pts[i] = new Vector3(
                        (float)posXField.GetValue(pObj),
                        (float)posYField.GetValue(pObj),
                        (float)posZField.GetValue(pObj));
                    vals[i] = (byte)valField.GetValue(attributes.GetValue(i));

                    if ((vals[i] & 1) != 0) { fixedSum += pts[i]; fixedCount++; }
                    else if ((vals[i] & 2) != 0) { moveSum += pts[i]; moveCount++; }
                }

                if (fixedCount <= 3 || moveCount == 0)
                    return;

                Vector3 downAxis = (moveSum / moveCount) - (fixedSum / fixedCount);
                if (downAxis.sqrMagnitude < 1e-8f)
                    return;
                downAxis.Normalize();

                float minProj = float.MaxValue;
                float maxProj = float.MinValue;
                var fixedIndices = new List<(int idx, float proj)>(fixedCount);
                for (int i = 0; i < pts.Length; i++)
                {
                    if ((vals[i] & 3) == 0)
                        continue;
                    float proj = Vector3.Dot(pts[i], downAxis);
                    if (proj < minProj) minProj = proj;
                    if (proj > maxProj) maxProj = proj;
                    if ((vals[i] & 1) != 0)
                        fixedIndices.Add((i, proj));
                }

                float span = maxProj - minProj;
                if (span < 0.0005f)
                    return;

                // Sort Fixed vertices from highest (collar) to lowest (mid-back).
                // Keep only the top collar band (~12% of cape length, minimum 3 shoulder vertices) Fixed;
                // unlock lower Fixed mid-back rows so movement starts high near the shoulders!
                fixedIndices.Sort((a, b) => a.proj.CompareTo(b.proj));
                float collarCutoff = minProj + (span * 0.12f);
                int unlocked = 0;
                for (int k = 3; k < fixedIndices.Count; k++)
                {
                    if (fixedIndices[k].proj > collarCutoff)
                    {
                        int idx = fixedIndices[k].idx;
                        object attrObj = attributes.GetValue(idx);
                        byte newVal = (byte)((vals[idx] & ~1) | 2); // clear Flag_Fixed (1), set Flag_Move (2)
                        valField.SetValue(attrObj, newVal);
                        attributes.SetValue(attrObj, idx);
                        unlocked++;
                    }
                }

                if (unlocked > 0)
                {
                    FieldInfo pbField = sd2.GetType().GetField("preBuildData", BindingFlags.Public | BindingFlags.Instance);
                    object pb = pbField?.GetValue(sd2);
                    FieldInfo pbEnabled = pb?.GetType().GetField("enabled", BindingFlags.Public | BindingFlags.Instance);
                    if (pb != null && pbEnabled != null && (bool)pbEnabled.GetValue(pb))
                        pbEnabled.SetValue(pb, false);
                }
            }
            catch
            {
                // Never break cloth initialization if MagicaCloth internals differ
            }
        }

        private static void UpdateGlobalMagicaWindZone(Vector3 windDir, float windIntensity, float mult, bool enabled)
        {
            if (_magicaWindZoneType == null || _wzMainField == null || _wzSetDirMethod == null)
                return;

            if (!enabled)
            {
                if (_customWindZone != null)
                    _wzMainField.SetValue(_customWindZone, 0f);
                return;
            }

            if (_customWindZone == null)
            {
                var go = new GameObject("GCQ_MagicaWindZone");
                UnityEngine.Object.DontDestroyOnLoad(go);
                _customWindZone = go.AddComponent(_magicaWindZoneType);
                if (_customWindZone != null)
                {
                    if (_wzModeField != null && _wzModeGlobalDir != null)
                        _wzModeField.SetValue(_customWindZone, _wzModeGlobalDir);
                    if (_wzIsAdditionField != null)
                        _wzIsAdditionField.SetValue(_customWindZone, true);
                }
            }

            if (_customWindZone != null && windDir.sqrMagnitude > 0.0001f)
            {
                _wzSetDirMethod.Invoke(_customWindZone, new object[] { windDir.normalized, false });
                // Tapered additive breeze: fills in light/moderate wind where vanilla w^2 is weak, without over-boosting storms
                float tapered = windIntensity * (1f - 0.55f * windIntensity);
                _wzMainField.SetValue(_customWindZone, Mathf.Clamp(tapered * mult * 4.0f, 0f, 3.0f));
                if (_wzTurbField != null)
                    _wzTurbField.SetValue(_customWindZone, Mathf.Clamp(0.12f + windIntensity * 0.18f, 0f, 0.35f));
            }
        }

        [HarmonyPatch(typeof(VisEquipment), "SetShoulderEquipped")]
        [HarmonyPostfix]
        private static void SetShoulderEquippedPostfix(VisEquipment __instance)
        {
            if (__instance == null)
                return;
            RefreshShoulderCache(__instance);
        }

        internal static void RefreshShoulderCache(VisEquipment vis)
        {
            if (vis == null)
                return;

            EnsureMagicaReflection(null);
            List<GameObject> instances = ShoulderInstancesField?.GetValue(vis) as List<GameObject>;
            if (instances == null || instances.Count == 0 || instances[0] == null)
            {
                CachedCloths.Remove(vis);
                CachedMagicaCloths.Remove(vis);
                CachedShoulderRoot.Remove(vis);
                return;
            }
            CachedShoulderRoot[vis] = instances[0];

            List<Cloth> foundUnity = new();
            List<Component> foundMagica = new();
            for (int i = 0; i < instances.Count; i++)
            {
                GameObject go = instances[i];
                if (go == null) continue;
                Cloth[] cs = go.GetComponentsInChildren<Cloth>(true);
                for (int j = 0; j < cs.Length; j++)
                {
                    if (cs[j] != null)
                        foundUnity.Add(cs[j]);
                }
                if (_magicaClothType != null)
                {
                    Component[] mcs = go.GetComponentsInChildren(_magicaClothType, true);
                    for (int j = 0; j < mcs.Length; j++)
                    {
                        if (mcs[j] != null)
                            foundMagica.Add(mcs[j]);
                    }
                }
            }

            if (foundUnity.Count > 0)
                CachedCloths[vis] = foundUnity.ToArray();
            else
                CachedCloths.Remove(vis);

            if (foundMagica.Count > 0)
                CachedMagicaCloths[vis] = foundMagica.ToArray();
            else
                CachedMagicaCloths.Remove(vis);

            if ((foundUnity.Count > 0 || foundMagica.Count > 0) && !TrackedVis.Contains(vis))
                TrackedVis.Add(vis);
        }

        [HarmonyPatch(typeof(PlayerClothWindShelter), "Update")]
        [HarmonyPostfix]
        private static void PlayerClothWindShelterUpdatePostfix(PlayerClothWindShelter __instance)
        {
            if (__instance == null || ShelterClothField == null || ShelterBaseWindField == null)
                return;

            MagicaBaseline baseline = MagicaBaselines.GetOrCreateValue(__instance);
            if (!baseline.HasBase)
            {
                baseline.BaseWindInfluence = (float)ShelterBaseWindField.GetValue(__instance);
                baseline.HasBase = true;
            }

            if (!GameplayAndCombatQoLPlugin.WindBlownCapesEnabled.Value)
            {
                ShelterBaseWindField.SetValue(__instance, baseline.BaseWindInfluence);
                return;
            }

            // Keep vanilla's per-frame shelter updater aligned with our restrained boosted Magica wind influence
            float windIntensity = EnvMan.instance != null ? Mathf.Clamp01(EnvMan.instance.GetWindIntensity()) : 0f;
            float mult = Mathf.Clamp(GameplayAndCombatQoLPlugin.CapeMagicaWindMultiplier.Value, 0f, 5f);
            float boostedInfluence = Mathf.Clamp(Mathf.Lerp(0.20f, 0.28f, windIntensity) * mult, 0f, 0.36f);
            ShelterBaseWindField.SetValue(__instance, boostedInfluence);

            Player p = ShelterPlayerField?.GetValue(__instance) as Player;
            if (p != null && p.InShelter())
            {
                float shelterCfg = Mathf.Clamp01(GameplayAndCombatQoLPlugin.CapeShelterWindFactor.Value);
                object mc = ShelterClothField.GetValue(__instance);
                EnsureMagicaReflection(mc);
                object sd = mc != null ? _magicaSerializeDataProp?.GetValue(mc, null) : null;
                object windObj = sd != null ? _magicaWindField?.GetValue(sd) : null;
                if (windObj != null && _magicaInfluenceField != null)
                {
                    _magicaInfluenceField.SetValue(windObj, boostedInfluence * shelterCfg);
                    _magicaWindField.SetValue(sd, windObj);
                    _magicaSetParamChangeMethod?.Invoke(mc, null);
                }
            }
        }

        private static void DriveMagicaCape(Component mc, Vector3 windDir, float windIntensity, float shelterFactor, float moveMult, Vector3 playerVel, float now, bool enabled)
        {
            if (mc == null)
                return;
            EnsureMagicaReflection(mc);
            if (_magicaSerializeDataProp == null)
                return;

            object sd = _magicaSerializeDataProp.GetValue(mc, null);
            if (sd == null)
                return;

            MagicaRuntimeState st = MagicaStates.GetOrCreateValue(mc);
            if (!st.HasBaseline)
            {
                st.HasBaseline = true;
                st.Phase = (mc.GetInstanceID() & 0xFF) * 0.13f + 0.37f;
                if (_magicaGravityField != null)
                    st.BaseGravity = (float)_magicaGravityField.GetValue(sd);
                if (st.BaseGravity < 1f) st.BaseGravity = 5f;
                if (_magicaGravityFalloffField != null)
                    st.BaseGravityFalloff = (float)_magicaGravityFalloffField.GetValue(sd);
                if (_magicaWindField != null && _magicaDepthWeightField != null)
                {
                    object wObj = _magicaWindField.GetValue(sd);
                    if (wObj != null)
                        st.BaseDepthWeight = (float)_magicaDepthWeightField.GetValue(wObj);
                }
                st.BaseGravityDir = Vector3.down;
            }

            if (!enabled)
            {
                if (_magicaGravityField != null && _magicaGravityDirField != null && _float3Ctor != null)
                {
                    _magicaGravityField.SetValue(sd, st.BaseGravity);
                    _magicaGravityDirField.SetValue(sd, _float3Ctor.Invoke(new object[] { 0f, -1f, 0f }));
                    if (_magicaGravityFalloffField != null)
                        _magicaGravityFalloffField.SetValue(sd, st.BaseGravityFalloff);
                    _magicaSetParamChangeMethod?.Invoke(mc, null);
                }
                return;
            }

            // Relax upper-cape stiffness/falloff once so cape movement starts high near the shoulders
            // instead of hinging halfway down the back like a stiff vest.
            if (!st.UpperFlexApplied)
            {
                st.UpperFlexApplied = true;
                if (_magicaGravityFalloffField != null)
                    _magicaGravityFalloffField.SetValue(sd, 0f);

                RelaxUpperConstraintCurve(_magicaAngleRestField?.GetValue(sd), "stiffness", 0.35f, 0.30f, 0.12f);
                SetFloatField(_magicaAngleRestField?.GetValue(sd), "gravityFalloff", 0f);
                RelaxUpperMotionLimit(_magicaMotionField?.GetValue(sd));
                RelaxUpperAngleLimit(_magicaAngleLimitField?.GetValue(sd));
                ScaleFloatField(_magicaInertiaField?.GetValue(sd), "depthInertia", 0.4f);
            }

            // Throttle SetParameterChange to ~15Hz so billowing gusts animate smoothly with negligible CPU overhead
            if (now - st.LastParamUpdateTime < 0.065f)
                return;
            st.LastParamUpdateTime = now;

            float mult = Mathf.Clamp(GameplayAndCombatQoLPlugin.CapeMagicaWindMultiplier.Value, 0f, 5f);
            Vector3 horizVel = new Vector3(playerVel.x, 0f, playerVel.z);
            float moveSpeedNorm = Mathf.Clamp01(horizVel.magnitude / 8f);

            // 1. Weighty, restrained MagicaCloth2 aerodynamic wind (boosts light/moderate wind without horizontal flip)
            if (_magicaWindField != null && _magicaInfluenceField != null)
            {
                object windObj = _magicaWindField.GetValue(sd);
                if (windObj != null)
                {
                    float targetInfluence = Mathf.Clamp(Mathf.Lerp(0.20f, 0.28f, windIntensity) * mult * shelterFactor, 0f, 0.36f);
                    float targetFreq = Mathf.Clamp(0.32f + windIntensity * 0.18f + moveSpeedNorm * 0.12f, 0.28f, 0.60f);
                    float targetTurb = Mathf.Clamp(0.16f + windIntensity * 0.20f + moveSpeedNorm * 0.15f, 0.14f, 0.42f);
                    float targetMoving = Mathf.Clamp(moveMult * 0.32f, 0f, 1.8f);
                    _magicaInfluenceField.SetValue(windObj, targetInfluence);
                    _magicaFrequencyField?.SetValue(windObj, targetFreq);
                    _magicaTurbulenceField?.SetValue(windObj, targetTurb);
                    _magicaBlendField?.SetValue(windObj, 0.80f);
                    _magicaSyncField?.SetValue(windObj, 0.90f);
                    _magicaDepthWeightField?.SetValue(windObj, 0f);
                    _magicaMovingWindField?.SetValue(windObj, targetMoving);
                    _magicaWindField.SetValue(sd, windObj);
                }
            }

            // 2. Preserve weighty fabric gravity (1.25x BaseGravity, zero upward lift) with a subtle breeze lean
            //    so the full shoulder-to-hem cloak hangs and sweeps diagonally downward without bowtie twisting.
            if (_magicaGravityField != null && _magicaGravityDirField != null && _float3Ctor != null)
            {
                float gust = 1f + (Mathf.Sin(now * 1.6f + st.Phase) * 0.14f + Mathf.Sin(now * 3.5f + st.Phase) * 0.06f);
                Vector3 wDir = windDir.sqrMagnitude > 0.001f ? windDir.normalized : Vector3.forward;

                float weightyGravity = st.BaseGravity * 1.25f;
                float gentleWindRatio = Mathf.Clamp(windIntensity * shelterFactor * mult * 0.12f * gust, 0f, 0.20f);
                Vector3 windTilt = wDir * (weightyGravity * gentleWindRatio);

                // Player movement trailing tilt (not dampened under shelter)
                float vertDrag = Mathf.Clamp(-playerVel.y * 0.08f, -1.2f, 1.8f);
                Vector3 moveTilt = Vector3.ClampMagnitude((-horizVel * moveMult * 0.10f) + Vector3.up * vertDrag, weightyGravity * 0.18f);

                Vector3 effVec = (Vector3.down * weightyGravity) + windTilt + moveTilt;
                Vector3 effDir = effVec.sqrMagnitude > 0.001f ? effVec.normalized : Vector3.down;

                _magicaGravityField.SetValue(sd, weightyGravity);
                _magicaGravityDirField.SetValue(sd, _float3Ctor.Invoke(new object[] { effDir.x, effDir.y, effDir.z }));
            }

            _magicaSetParamChangeMethod?.Invoke(mc, null);
        }

        private static void SetFloatField(object obj, string fieldName, float val)
        {
            if (obj == null) return;
            FieldInfo fi = obj.GetType().GetField(fieldName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (fi != null && fi.FieldType == typeof(float))
                fi.SetValue(obj, val);
        }

        private static void ScaleFloatField(object obj, string fieldName, float scale)
        {
            if (obj == null) return;
            FieldInfo fi = obj.GetType().GetField(fieldName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (fi != null && fi.FieldType == typeof(float))
                fi.SetValue(obj, (float)fi.GetValue(obj) * scale);
        }

        private static void RelaxUpperConstraintCurve(object constraintObj, string curveFieldName, float valueScale, float startCurve, float endCurve)
        {
            if (constraintObj == null) return;
            FieldInfo cfi = constraintObj.GetType().GetField(curveFieldName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            object curveObj = cfi?.GetValue(constraintObj);
            if (curveObj == null) return;
            FieldInfo valField = curveObj.GetType().GetField("value", BindingFlags.Public | BindingFlags.Instance);
            MethodInfo setValMethod = curveObj.GetType().GetMethod("SetValue", new[] { typeof(float), typeof(float), typeof(float), typeof(bool) });
            if (valField != null && setValMethod != null)
            {
                float curVal = (float)valField.GetValue(curveObj);
                setValMethod.Invoke(curveObj, new object[] { curVal * valueScale, startCurve, endCurve, true });
            }
        }

        private static void RelaxUpperMotionLimit(object motionObj)
        {
            if (motionObj == null) return;
            FieldInfo useField = motionObj.GetType().GetField("useMaxDistance", BindingFlags.Public | BindingFlags.Instance);
            if (useField == null || !(bool)useField.GetValue(motionObj)) return;
            FieldInfo mdField = motionObj.GetType().GetField("maxDistance", BindingFlags.Public | BindingFlags.Instance);
            object curveObj = mdField?.GetValue(motionObj);
            if (curveObj == null) return;
            FieldInfo valField = curveObj.GetType().GetField("value", BindingFlags.Public | BindingFlags.Instance);
            MethodInfo setValMethod = curveObj.GetType().GetMethod("SetValue", new[] { typeof(float), typeof(float), typeof(float), typeof(bool) });
            if (valField != null && setValMethod != null)
            {
                float curVal = (float)valField.GetValue(curveObj);
                setValMethod.Invoke(curveObj, new object[] { Mathf.Max(curVal, 0.45f), 0.45f, 1.0f, true });
            }
        }

        private static void RelaxUpperAngleLimit(object limitObj)
        {
            if (limitObj == null) return;
            FieldInfo useField = limitObj.GetType().GetField("useAngleLimit", BindingFlags.Public | BindingFlags.Instance);
            if (useField == null || !(bool)useField.GetValue(limitObj)) return;
            FieldInfo laField = limitObj.GetType().GetField("limitAngle", BindingFlags.Public | BindingFlags.Instance);
            object curveObj = laField?.GetValue(limitObj);
            if (curveObj == null) return;
            FieldInfo valField = curveObj.GetType().GetField("value", BindingFlags.Public | BindingFlags.Instance);
            MethodInfo setValMethod = curveObj.GetType().GetMethod("SetValue", new[] { typeof(float), typeof(float), typeof(float), typeof(bool) });
            if (valField != null && setValMethod != null)
            {
                float curVal = (float)valField.GetValue(curveObj);
                setValMethod.Invoke(curveObj, new object[] { Mathf.Max(curVal, 65f), 0.45f, 1.0f, true });
            }
        }

        internal static void UpdateAllTracked()
        {
            bool enabled = GameplayAndCombatQoLPlugin.WindBlownCapesEnabled.Value;
            if (!enabled && !_wasEnabled)
                return;

            // Ensure local player is always tracked and refresh immediately if the equipped cape GameObject changed/rebuilt!
            Player local = Player.m_localPlayer;
            if (local != null)
            {
                VisEquipment localVis = local.GetComponent<VisEquipment>();
                if (localVis != null)
                {
                    List<GameObject> insts = ShoulderInstancesField?.GetValue(localVis) as List<GameObject>;
                    GameObject curRoot = (insts != null && insts.Count > 0) ? insts[0] : null;
                    CachedShoulderRoot.TryGetValue(localVis, out GameObject prevRoot);
                    if (curRoot != prevRoot || (curRoot != null && !CachedCloths.ContainsKey(localVis) && !CachedMagicaCloths.ContainsKey(localVis)))
                        RefreshShoulderCache(localVis);
                }
            }

            EnvMan env = EnvMan.instance;
            Vector3 windDir = env != null ? env.GetWindDir() : Vector3.zero;
            float windIntensity = env != null ? Mathf.Clamp01(env.GetWindIntensity()) : 0f;
            float strength = Mathf.Max(0f, GameplayAndCombatQoLPlugin.CapeWindStrength.Value);
            float turbStrength = Mathf.Max(0f, GameplayAndCombatQoLPlugin.CapeTurbulenceStrength.Value);
            float shelterCfg = Mathf.Clamp01(GameplayAndCombatQoLPlugin.CapeShelterWindFactor.Value);
            float moveMult = Mathf.Max(0f, GameplayAndCombatQoLPlugin.CapeMovementWindMultiplier.Value);
            float magicaMult = Mathf.Clamp(GameplayAndCombatQoLPlugin.CapeMagicaWindMultiplier.Value, 0f, 5f);
            float now = Time.time;

            if (CachedMagicaCloths.Count > 0)
                UpdateGlobalMagicaWindZone(windDir, windIntensity, magicaMult, enabled);

            for (int i = TrackedVis.Count - 1; i >= 0; i--)
            {
                VisEquipment vis = TrackedVis[i];
                if (vis == null)
                {
                    TrackedVis.RemoveAt(i);
                    continue;
                }

                Player p = vis.GetComponent<Player>();
                float shelterFactor = (p != null && p.InShelter()) ? shelterCfg : 1f;
                Vector3 playerVel = p != null ? p.GetVelocity() : Vector3.zero;

                // Drive MagicaClothV2 capes directly
                if (CachedMagicaCloths.TryGetValue(vis, out Component[] mcs) && mcs != null && mcs.Length > 0)
                {
                    for (int j = 0; j < mcs.Length; j++)
                        DriveMagicaCape(mcs[j], windDir, windIntensity, shelterFactor, moveMult, playerVel, now, enabled);
                }

                // Drive UnityEngine.Cloth capes
                if (!CachedCloths.TryGetValue(vis, out Cloth[] cloths) || cloths == null || cloths.Length == 0)
                    continue;
                Vector3 horizVel = new Vector3(playerVel.x, 0f, playerVel.z);
                float vertDrag = Mathf.Clamp(-playerVel.y * 0.65f, -6f, 10f);
                Vector3 moveDragAccel = Vector3.ClampMagnitude((-horizVel * moveMult) + Vector3.up * vertDrag, 28f);
                float moveSpeedNorm = Mathf.Clamp01(horizVel.magnitude / 10f);

                for (int j = 0; j < cloths.Length; j++)
                {
                    Cloth cloth = cloths[j];
                    if (cloth == null) continue;

                    if (!ClothBaselines.TryGetValue(cloth, out ClothBaseline b))
                    {
                        b = new ClothBaseline
                        {
                            External = cloth.externalAcceleration,
                            Random = cloth.randomAcceleration,
                            Phase = (cloth.GetInstanceID() & 0xFF) * 0.13f
                        };
                        ClothBaselines.Add(cloth, b);
                    }

                    if (!enabled)
                    {
                        cloth.externalAcceleration = b.External;
                        cloth.randomAcceleration = b.Random;
                        continue;
                    }

                    float gust = 1f + (Mathf.Sin(now * 1.9f + b.Phase) * 0.25f + Mathf.Sin(now * 4.3f + b.Phase) * 0.12f);
                    Vector3 ambientAccel = windDir * (windIntensity * shelterFactor * strength * gust);
                    float turb = (windIntensity * shelterFactor * turbStrength) + (moveSpeedNorm * turbStrength * 0.65f);
                    Vector3 randomAccel = new Vector3(turb, turb * 0.45f, turb);

                    cloth.externalAcceleration = b.External + ambientAccel + moveDragAccel;
                    cloth.randomAcceleration = b.Random + randomAccel;
                }
            }

            _wasEnabled = enabled;
        }
    }
    #endregion

    #region 14. Realistic Projectile Physics
    internal static class RealisticProjectilePhysicsPatches
    {
        private enum ProjectileKind
        {
            None,
            Arrow,
            Bolt,
            Grapple
        }

        private class ProjectileState
        {
            public ProjectileKind Kind;
            public float QuadDrag;
            public float StartTime;
            public float MaxRopeLength;
            public Character Owner;
            public bool Failed;
        }

        private static readonly FieldInfo VelField = AccessTools.Field(typeof(Projectile), "m_vel");
        private static readonly FieldInfo DidHitField = AccessTools.Field(typeof(Projectile), "m_didHit");
        private static readonly FieldInfo OwnerField = AccessTools.Field(typeof(Projectile), "m_owner");
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Projectile, ProjectileState> States = new();

        private static ProjectileKind Classify(Projectile p, ItemDrop.ItemData weapon, ItemDrop.ItemData ammo)
        {
            if (p == null)
                return ProjectileKind.None;

            // Grappling hook detection: spawns a GrapplingPoint or name contains "grappl"
            if (p.m_spawnOnHit != null && p.m_spawnOnHit.GetComponent<GrapplingPoint>() != null)
                return ProjectileKind.Grapple;

            string pName = p.gameObject != null ? p.gameObject.name : string.Empty;
            string wName = weapon?.m_shared?.m_name ?? string.Empty;
            if (pName.IndexOf("grappl", StringComparison.OrdinalIgnoreCase) >= 0 ||
                wName.IndexOf("grappl", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return ProjectileKind.Grapple;
            }

            string ammoType = ammo?.m_shared?.m_ammoType ?? string.Empty;
            string aName = ammo?.m_shared?.m_name ?? string.Empty;
            Skills.SkillType skill = weapon?.m_shared?.m_skillType ?? Skills.SkillType.None;

            if (skill == Skills.SkillType.Crossbows ||
                ammoType.IndexOf("bolt", StringComparison.OrdinalIgnoreCase) >= 0 ||
                aName.IndexOf("bolt", StringComparison.OrdinalIgnoreCase) >= 0 ||
                pName.IndexOf("bolt", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return ProjectileKind.Bolt;
            }

            if (skill == Skills.SkillType.Bows ||
                ammoType.IndexOf("arrow", StringComparison.OrdinalIgnoreCase) >= 0 ||
                aName.IndexOf("arrow", StringComparison.OrdinalIgnoreCase) >= 0 ||
                pName.IndexOf("arrow", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return ProjectileKind.Arrow;
            }

            return ProjectileKind.None;
        }

        [HarmonyPatch(typeof(Projectile), nameof(Projectile.Setup))]
        [HarmonyPostfix]
        private static void SetupPostfix(Projectile __instance, Character owner, ItemDrop.ItemData item, ItemDrop.ItemData ammo)
        {
            if (!GameplayAndCombatQoLPlugin.ProjectilePhysicsEnabled.Value || __instance == null || VelField == null)
                return;

            ProjectileKind kind = Classify(__instance, item, ammo);
            if (kind == ProjectileKind.None)
                return;

            Vector3 vel = (Vector3)VelField.GetValue(__instance);
            float quadDrag = 0f;
            float maxRope = Mathf.Max(8f, GameplayAndCombatQoLPlugin.GrappleMaxRopeLength.Value);

            switch (kind)
            {
                case ProjectileKind.Arrow:
                    vel *= Mathf.Clamp(GameplayAndCombatQoLPlugin.ArrowSpeedMultiplier.Value, 0.5f, 3.0f);
                    __instance.m_gravity = Mathf.Max(__instance.m_gravity, Mathf.Max(0f, GameplayAndCombatQoLPlugin.ArrowGravity.Value));
                    quadDrag = Mathf.Max(0f, GameplayAndCombatQoLPlugin.ArrowQuadDrag.Value);
                    break;

                case ProjectileKind.Bolt:
                    vel *= Mathf.Clamp(GameplayAndCombatQoLPlugin.BoltSpeedMultiplier.Value, 0.5f, 3.0f);
                    __instance.m_gravity = Mathf.Max(__instance.m_gravity, Mathf.Max(0f, GameplayAndCombatQoLPlugin.BoltGravity.Value));
                    quadDrag = Mathf.Max(0f, GameplayAndCombatQoLPlugin.BoltQuadDrag.Value);
                    break;

                case ProjectileKind.Grapple:
                    vel *= Mathf.Clamp(GameplayAndCombatQoLPlugin.GrappleSpeedMultiplier.Value, 0.5f, 3.0f);
                    __instance.m_gravity = Mathf.Max(__instance.m_gravity, Mathf.Max(0f, GameplayAndCombatQoLPlugin.GrappleGravity.Value));
                    __instance.m_ttl = Mathf.Max(__instance.m_ttl, Mathf.Max(0.5f, GameplayAndCombatQoLPlugin.GrappleMaxAirTime.Value) + 0.5f);
                    quadDrag = Mathf.Max(0f, GameplayAndCombatQoLPlugin.GrappleQuadDrag.Value);
                    if (__instance.m_spawnOnHit != null)
                    {
                        GrapplingPoint gp = __instance.m_spawnOnHit.GetComponent<GrapplingPoint>();
                        if (gp != null && gp.m_maxLength > maxRope)
                            maxRope = gp.m_maxLength;
                    }
                    break;
            }

            VelField.SetValue(__instance, vel);

            if (States.TryGetValue(__instance, out ProjectileState existing))
            {
                existing.Kind = kind;
                existing.QuadDrag = quadDrag;
                existing.StartTime = Time.fixedTime;
                existing.MaxRopeLength = maxRope;
                existing.Owner = owner;
                existing.Failed = false;
            }
            else
            {
                States.Add(__instance, new ProjectileState
                {
                    Kind = kind,
                    QuadDrag = quadDrag,
                    StartTime = Time.fixedTime,
                    MaxRopeLength = maxRope,
                    Owner = owner,
                    Failed = false
                });
            }
        }

        [HarmonyPatch(typeof(Projectile), "FixedUpdate")]
        [HarmonyPrefix]
        private static bool FixedUpdatePrefix(Projectile __instance)
        {
            if (!GameplayAndCombatQoLPlugin.ProjectilePhysicsEnabled.Value || __instance == null || VelField == null)
                return true;

            if (!States.TryGetValue(__instance, out ProjectileState state) || state.Kind == ProjectileKind.None || state.Failed)
                return !state?.Failed ?? true;

            if (DidHitField != null && (bool)DidHitField.GetValue(__instance))
                return true;

            float dt = Time.fixedDeltaTime;
            Vector3 vel = (Vector3)VelField.GetValue(__instance);
            float speedSq = vel.sqrMagnitude;

            // Quadratic air friction: F_d ~ v^2 so fast initial shots decelerate crisply.
            if (state.QuadDrag > 0f && speedSq > 0.01f)
            {
                float speed = Mathf.Sqrt(speedSq);
                float dragDecel = speedSq * state.QuadDrag;
                float newSpeed = Mathf.Max(0.5f, speed - dragDecel * dt);
                vel *= newSpeed / speed;
            }

            if (state.Kind == ProjectileKind.Grapple)
            {
                float elapsed = Time.fixedTime - state.StartTime;
                Character owner = state.Owner ?? (OwnerField?.GetValue(__instance) as Character);
                float dist = owner != null ? Vector3.Distance(owner.transform.position, __instance.transform.position) : 0f;
                float slackTime = Mathf.Max(0.25f, GameplayAndCombatQoLPlugin.GrappleSlackTime.Value);
                float maxAirTime = Mathf.Max(slackTime + 0.1f, GameplayAndCombatQoLPlugin.GrappleMaxAirTime.Value);

                // Line starts to droop/slack after slackTime or near max rope reach.
                if (elapsed >= slackTime || dist >= state.MaxRopeLength * 0.85f)
                {
                    float slackT = Mathf.Clamp01(Mathf.Max(
                        (elapsed - slackTime) / Mathf.Max(0.1f, maxAirTime - slackTime),
                        (dist - state.MaxRopeLength * 0.85f) / Mathf.Max(1f, state.MaxRopeLength * 0.15f)));
                    vel.y -= Mathf.Lerp(4f, 18f, slackT) * dt;
                    vel.x *= Mathf.Max(0f, 1f - slackT * 1.4f * dt);
                    vel.z *= Mathf.Max(0f, 1f - slackT * 1.4f * dt);
                }

                // Too long in air or past max rope length -> slack out and fail cleanly.
                if (elapsed >= maxAirTime || dist >= state.MaxRopeLength)
                {
                    state.Failed = true;
                    if (ZNetScene.instance != null)
                        ZNetScene.instance.Destroy(__instance.gameObject);
                    else
                        UnityEngine.Object.Destroy(__instance.gameObject);
                    return false;
                }
            }

            VelField.SetValue(__instance, vel);
            return true;
        }
    }
    #endregion
}
