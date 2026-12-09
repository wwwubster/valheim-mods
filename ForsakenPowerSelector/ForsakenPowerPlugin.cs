using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ForsakenPowerSelector
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class ForsakenPowerPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.wwwubster.forsakenpowerselector";
        public const string PluginName = "Forsaken Power Selector";
        public const string PluginVersion = "1.1.0";

        internal static ConfigEntry<bool> RequireSpawnStoneActivation;
        internal static ConfigEntry<bool> AllowSwitchWhileOnCooldown;
        internal static ConfigEntry<bool> AllowPopWhenEncumberedOrNoStamina;
        internal static ConfigEntry<float> ButtonOffsetX;
        internal static ConfigEntry<float> ButtonOffsetY;

        private Harmony _harmony;

        private void Awake()
        {
            RequireSpawnStoneActivation = Config.Bind(
                "General",
                "RequireSpawnStoneActivation",
                true,
                "If true, only Forsaken Powers you have personally clicked/activated at the spawn area Boss Stones are shown and selectable (100% client-side, saved on your character)."
            );

            AllowSwitchWhileOnCooldown = Config.Bind(
                "Gameplay",
                "AllowSwitchWhileOnCooldown",
                true,
                "If true, you can switch your active Forsaken Power while on cooldown (cooldown timer is preserved)."
            );

            AllowPopWhenEncumberedOrNoStamina = Config.Bind(
                "Gameplay",
                "AllowPopWhenEncumberedOrNoStamina",
                true,
                "If true, you can activate your Forsaken Power even when out of stamina or encumbered."
            );

            ButtonOffsetX = Config.Bind(
                "UI",
                "ButtonOffsetX",
                0f,
                "Horizontal offset (in pixels) of the Forsaken Power button relative to the top-right corner of the player inventory panel."
            );

            ButtonOffsetY = Config.Bind(
                "UI",
                "ButtonOffsetY",
                8f,
                "Vertical offset (in pixels) of the Forsaken Power button relative to the top-right corner of the player inventory panel."
            );

            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll(typeof(InventoryGuiPatches));
            _harmony.PatchAll(typeof(GuardianPowerPatches));

            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded.");
        }

        private void OnDestroy()
        {
            _harmony?.UnpatchSelf();
        }
    }

    internal static class ForsakenPowerCatalog
    {
        private static readonly string[] KnownPowers =
        {
            "GP_Eikthyr",
            "GP_TheElder",
            "GP_Bonemass",
            "GP_Moder",
            "GP_Yagluth",
            "GP_Queen",
            "GP_Ashlands",
            "GP_DeepNorth"
        };

        public readonly struct PowerEntry
        {
            public readonly StatusEffect Effect;
            public readonly bool Unlocked;

            public PowerEntry(StatusEffect effect, bool unlocked)
            {
                Effect = effect;
                Unlocked = unlocked;
            }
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
                if (se == null)
                    continue;

                seen.Add(powerName);
                bool unlocked = IsPowerUnlocked(player, powerName);
                results.Add(new PowerEntry(se, unlocked));
            }

            // Include any custom/modded GP_* status effects if present.
            foreach (StatusEffect se in ObjectDB.instance.m_StatusEffects)
            {
                if (se == null || string.IsNullOrEmpty(se.name))
                    continue;
                if (!se.name.StartsWith("GP_", StringComparison.Ordinal))
                    continue;
                if (!seen.Add(se.name))
                    continue;

                bool unlocked = IsPowerUnlocked(player, se.name);
                results.Add(new PowerEntry(se, unlocked));
            }

            return results;
        }

        private static bool IsPowerUnlocked(Player player, string powerName)
        {
            if (!ForsakenPowerPlugin.RequireSpawnStoneActivation.Value)
                return true;

            if (player == null)
                return false;

            if (player.HaveUniqueKey(powerName))
                return true;

            return string.Equals(player.GetGuardianPowerName(), powerName, StringComparison.Ordinal);
        }
    }

    internal class ForsakenPowerUI : MonoBehaviour
    {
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
            if (gui == null || gui.m_player == null || gui.m_tabCraft == null)
                return;

            _templateButton = gui.m_tabCraft;
            _tooltipPrefab = gui.GetComponentsInChildren<UITooltip>(true)
                .Select(t => t.m_tooltipPrefab)
                .FirstOrDefault(p => p != null);

            CreateToggleButton(gui.m_player);
            CreatePickerPanel(gui);
            RefreshToggleButton();
        }

        private void CreateToggleButton(RectTransform playerPanel)
        {
            GameObject btnGo = Instantiate(_templateButton.gameObject, playerPanel);
            btnGo.name = "ForsakenPowerToggleButton";

            var existingLayout = btnGo.GetComponent<LayoutElement>();
            if (existingLayout != null)
                Destroy(existingLayout);

            var rt = btnGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 0f);
            rt.sizeDelta = new Vector2(190f, 34f);
            rt.anchoredPosition = new Vector2(
                ForsakenPowerPlugin.ButtonOffsetX.Value,
                ForsakenPowerPlugin.ButtonOffsetY.Value
            );

            _toggleButton = btnGo.GetComponent<Button>();
            _toggleButton.onClick = new Button.ButtonClickedEvent();
            _toggleButton.onClick.AddListener(TogglePickerPanel);
            _toggleButton.interactable = true;

            _toggleIcon = CreateButtonIcon(btnGo.transform, 24f, 6f);

            _toggleLabel = btnGo.GetComponentInChildren<TMP_Text>(true);
            if (_toggleLabel != null)
            {
                ConfigureButtonLabel(_toggleLabel, 34f);
                _toggleLabel.text = "Forsaken Power";
            }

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
            rt.anchoredPosition = new Vector2(
                ForsakenPowerPlugin.ButtonOffsetX.Value,
                ForsakenPowerPlugin.ButtonOffsetY.Value - 2f
            );

            var bg = _pickerPanel.GetComponent<Image>();
            Sprite panelSprite = gui.m_infoPanel != null ? gui.m_infoPanel.GetComponent<Image>()?.sprite : null;
            if (panelSprite == null)
                panelSprite = _templateButton.GetComponent<Image>()?.sprite;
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
                var rt = _toggleButton.GetComponent<RectTransform>();
                rt.anchoredPosition = new Vector2(
                    ForsakenPowerPlugin.ButtonOffsetX.Value,
                    ForsakenPowerPlugin.ButtonOffsetY.Value
                );
            }

            if (_pickerPanel != null)
            {
                var rt = _pickerPanel.GetComponent<RectTransform>();
                rt.anchoredPosition = new Vector2(
                    ForsakenPowerPlugin.ButtonOffsetX.Value,
                    ForsakenPowerPlugin.ButtonOffsetY.Value - 2f
                );
                _pickerPanel.SetActive(false);
            }

            RefreshToggleButton();
        }

        public void OnInventoryHidden()
        {
            if (_pickerPanel != null)
                _pickerPanel.SetActive(false);
        }

        private void TogglePickerPanel()
        {
            if (_pickerPanel == null)
                return;

            bool nextState = !_pickerPanel.activeSelf;
            if (nextState)
            {
                RebuildPowerList();
                _pickerPanel.SetActive(true);
                _pickerPanel.transform.SetAsLastSibling();
            }
            else
            {
                _pickerPanel.SetActive(false);
            }
        }

        private void RefreshToggleButton()
        {
            Player player = Player.m_localPlayer;
            if (player == null || _toggleLabel == null)
                return;

            player.GetGuardianPowerHUD(out StatusEffect currentSe, out float cooldown);
            if (currentSe != null)
            {
                string localizedName = LocalizeText(currentSe.m_name);
                _toggleLabel.text = localizedName;
                if (_toggleIcon != null)
                {
                    _toggleIcon.sprite = currentSe.m_icon;
                    _toggleIcon.enabled = currentSe.m_icon != null;
                }

                if (_toggleTooltip != null)
                {
                    string tip = LocalizeText(currentSe.GetTooltipString());
                    if (cooldown > 0f)
                        tip += $"\n\nCooldown: {Mathf.CeilToInt(cooldown)}s";
                    tip += "\n\nClick to change Forsaken Power.";
                    _toggleTooltip.Set(localizedName, tip, null, Vector2.zero);
                }
            }
            else
            {
                _toggleLabel.text = "No Power";
                if (_toggleIcon != null)
                {
                    _toggleIcon.sprite = null;
                    _toggleIcon.enabled = false;
                }

                _toggleTooltip?.Set("Forsaken Power", "No Forsaken Power equipped.\n\nClick to select a Forsaken Power.", null, Vector2.zero);
            }
        }

        private void RebuildPowerList()
        {
            if (_listRoot == null || _templateButton == null)
                return;

            for (int i = _listRoot.childCount - 1; i >= 0; i--)
                Destroy(_listRoot.GetChild(i).gameObject);

            Player player = Player.m_localPlayer;
            if (player == null)
                return;

            string currentPower = player.GetGuardianPowerName() ?? string.Empty;
            List<ForsakenPowerCatalog.PowerEntry> entries = ForsakenPowerCatalog.GetAvailablePowers(player);

            int addedCount = 0;
            foreach (ForsakenPowerCatalog.PowerEntry entry in entries)
            {
                if (!entry.Unlocked)
                    continue;

                CreatePowerRow(entry, currentPower);
                addedCount++;
            }

            if (addedCount == 0)
            {
                CreateEmptyRow("No powers unlocked yet");
            }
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
            btn.interactable = entry.Unlocked;

            Image bg = rowGo.GetComponent<Image>();
            if (bg != null)
            {
                if (isActive)
                    bg.color = new Color(0.85f, 0.72f, 0.35f, 1f);
                else if (!entry.Unlocked)
                    bg.color = new Color(0.45f, 0.45f, 0.45f, 0.65f);
            }

            Image icon = CreateButtonIcon(rowGo.transform, 24f, 6f);
            icon.sprite = se.m_icon;
            icon.enabled = se.m_icon != null;
            icon.color = entry.Unlocked ? Color.white : new Color(0.55f, 0.55f, 0.55f, 0.7f);

            string localizedName = LocalizeText(se.m_name);
            TMP_Text label = rowGo.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                ConfigureButtonLabel(label, 34f);
                label.text = isActive ? $"{localizedName} (Active)" : localizedName;
                label.color = entry.Unlocked
                    ? (isActive ? new Color(1f, 0.92f, 0.6f, 1f) : Color.white)
                    : new Color(0.6f, 0.6f, 0.6f, 0.8f);
            }

            UITooltip tooltip = EnsureTooltip(rowGo, btn);
            if (tooltip != null)
            {
                string tip = LocalizeText(se.GetTooltipString());
                tooltip.Set(localizedName, tip, null, Vector2.zero);
            }

            if (entry.Unlocked)
            {
                string powerName = se.name;
                btn.onClick.AddListener(() => SelectPower(powerName));
            }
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
            if (label != null)
            {
                ConfigureButtonLabel(label, 8f);
                label.text = message;
            }
        }

        private void SelectPower(string powerName)
        {
            Player player = Player.m_localPlayer;
            if (player == null)
                return;

            if (!ForsakenPowerPlugin.AllowSwitchWhileOnCooldown.Value && player.m_guardianPowerCooldown > 0f)
            {
                player.Message(MessageHud.MessageType.Center, "Cannot change Forsaken Power while on cooldown");
                return;
            }

            player.SetGuardianPower(powerName);

            StatusEffect se = ObjectDB.instance != null
                ? ObjectDB.instance.GetStatusEffect(powerName.GetStableHashCode())
                : null;
            string displayName = se != null ? LocalizeText(se.m_name) : powerName;
            player.Message(MessageHud.MessageType.TopLeft, $"Forsaken Power: {displayName}");

            RefreshToggleButton();
            if (_pickerPanel != null)
                _pickerPanel.SetActive(false);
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

        private static readonly System.Reflection.FieldInfo TooltipSelectableField =
            AccessTools.Field(typeof(UITooltip), "m_selectable");

        private UITooltip EnsureTooltip(GameObject go, Selectable selectable)
        {
            var tooltip = go.GetComponent<UITooltip>();
            if (tooltip == null)
                tooltip = go.AddComponent<UITooltip>();

            if (tooltip.m_tooltipPrefab == null && _tooltipPrefab != null)
                tooltip.m_tooltipPrefab = _tooltipPrefab;

            if (TooltipSelectableField != null && TooltipSelectableField.GetValue(tooltip) == null)
                TooltipSelectableField.SetValue(tooltip, selectable);

            return tooltip;
        }

        private static string LocalizeText(string text)
        {
            if (string.IsNullOrEmpty(text))
                return string.Empty;
            return Localization.instance != null ? Localization.instance.Localize(text) : text;
        }
    }

    internal static class InventoryGuiPatches
    {
        [HarmonyPatch(typeof(InventoryGui), "Awake")]
        [HarmonyPostfix]
        private static void AwakePostfix(InventoryGui __instance)
        {
            if (__instance == null)
                return;

            var ui = __instance.GetComponent<ForsakenPowerUI>();
            if (ui == null)
            {
                ui = __instance.gameObject.AddComponent<ForsakenPowerUI>();
                ui.Initialize(__instance);
            }
        }

        [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.Show))]
        [HarmonyPostfix]
        private static void ShowPostfix(InventoryGui __instance)
        {
            __instance?.GetComponent<ForsakenPowerUI>()?.OnInventoryShown();
        }

        [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.Hide))]
        [HarmonyPostfix]
        private static void HidePostfix(InventoryGui __instance)
        {
            __instance?.GetComponent<ForsakenPowerUI>()?.OnInventoryHidden();
        }
    }

    internal static class GuardianPowerPatches
    {
        private static readonly MethodInfo CanMoveMethod = AccessTools.Method(typeof(Character), nameof(Character.CanMove));
        private static readonly MethodInfo CanMoveOrEncumberedMethod = AccessTools.Method(typeof(GuardianPowerPatches), nameof(CanMoveOrEncumbered));

        public static bool CanMoveOrEncumbered(Character character)
        {
            if (character.CanMove())
                return true;

            if (ForsakenPowerPlugin.AllowPopWhenEncumberedOrNoStamina.Value && character is Player player)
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
                if ((code.opcode == OpCodes.Callvirt || code.opcode == OpCodes.Call) &&
                    Equals(code.operand, CanMoveMethod))
                {
                    yield return new CodeInstruction(OpCodes.Call, CanMoveOrEncumberedMethod);
                }
                else
                {
                    yield return code;
                }
            }
        }
    }
}
