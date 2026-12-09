using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace SkillCheckpoints
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class SkillCheckpointsPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.wwwubster.skillcheckpoints";
        public const string PluginName = "Skill Recovery & Peak";
        public const string PluginVersion = "1.1.0";

        internal static ConfigEntry<float> RecoveryXPMultiplier;

        private Harmony _harmony;

        private void Awake()
        {
            RecoveryXPMultiplier = Config.Bind(
                "General",
                "RecoveryXPMultiplier",
                3.0f,
                "XP gain multiplier for any skill currently below its greatest ever level (e.g. 3.0 = 3x faster until recovered)."
            );

            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll(typeof(SkillsPatches));

            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded.");
        }

        private void OnDestroy()
        {
            _harmony?.UnpatchSelf();
        }
    }

    internal static class PeakSkillStore
    {
        private const string KeyPrefix = "SkillRecovery_Peak_";

        public static float GetPeak(Player player, Skills.SkillType skillType, float currentLevel)
        {
            if (player == null || player.m_customData == null)
                return currentLevel;

            string key = KeyPrefix + (int)skillType;
            if (player.m_customData.TryGetValue(key, out string raw) &&
                float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float stored))
            {
                if (currentLevel > stored)
                {
                    SetPeak(player, skillType, currentLevel);
                    return currentLevel;
                }
                return stored;
            }

            SetPeak(player, skillType, currentLevel);
            return currentLevel;
        }

        public static void UpdatePeakIfHigher(Player player, Skills.SkillType skillType, float level)
        {
            if (player == null || player.m_customData == null)
                return;

            string key = KeyPrefix + (int)skillType;
            if (player.m_customData.TryGetValue(key, out string raw) &&
                float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float stored) &&
                stored >= level)
            {
                return;
            }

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

        private static Player GetOwnerPlayer(Skills skills)
        {
            return SkillsPlayerField?.GetValue(skills) as Player;
        }

        [HarmonyPatch(typeof(Skills), nameof(Skills.LowerAllSkills))]
        [HarmonyPrefix]
        private static void LowerAllSkillsPrefix(Skills __instance)
        {
            Player player = GetOwnerPlayer(__instance);
            if (player == null || player != Player.m_localPlayer || SkillDataField == null)
                return;

            if (SkillDataField.GetValue(__instance) is not Dictionary<Skills.SkillType, Skills.Skill> skillData)
                return;

            // Snapshot current levels as peaks before death drain reduces them.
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
            Player player = GetOwnerPlayer(__instance);
            if (player == null || player != Player.m_localPlayer)
                return;

            float currentLevel = __instance.GetSkillLevel(skillType);
            float peak = PeakSkillStore.GetPeak(player, skillType, currentLevel);

            if (currentLevel < peak)
            {
                float mult = Math.Max(1f, SkillCheckpointsPlugin.RecoveryXPMultiplier.Value);
                factor *= mult;
            }
        }

        [HarmonyPatch(typeof(Skills), nameof(Skills.RaiseSkill))]
        [HarmonyPostfix]
        private static void RaiseSkillPostfix(Skills __instance, Skills.SkillType skillType)
        {
            Player player = GetOwnerPlayer(__instance);
            if (player == null || player != Player.m_localPlayer)
                return;

            PeakSkillStore.UpdatePeakIfHigher(player, skillType, __instance.GetSkillLevel(skillType));
        }

        [HarmonyPatch(typeof(SkillsDialog), nameof(SkillsDialog.Setup))]
        [HarmonyPostfix]
        private static void SkillsDialogSetupPostfix(SkillsDialog __instance, Player player)
        {
            if (__instance == null || player == null || DialogElementsField == null)
                return;

            if (DialogElementsField.GetValue(__instance) is not List<GameObject> elements)
                return;

            Skills skills = player.GetSkills();
            if (skills == null)
                return;

            List<Skills.Skill> skillList = skills.GetSkillList();
            int count = Math.Min(elements.Count, skillList.Count);
            float mult = Math.Max(1f, SkillCheckpointsPlugin.RecoveryXPMultiplier.Value);

            for (int i = 0; i < count; i++)
            {
                GameObject elem = elements[i];
                Skills.Skill skill = skillList[i];
                if (elem == null || skill == null || skill.m_info == null)
                    continue;

                float current = skill.m_level;
                float peak = PeakSkillStore.GetPeak(player, skill.m_info.m_skill, current);

                int currentInt = Mathf.FloorToInt(current);
                int peakInt = Mathf.FloorToInt(peak);

                if (peakInt > currentInt)
                {
                    Transform levelTf = Utils.FindChild(elem.transform, "leveltext");
                    TMP_Text levelText = levelTf != null ? levelTf.GetComponent<TMP_Text>() : null;
                    if (levelText != null)
                    {
                        levelText.text = $"{currentInt} <color=#7fd4ff>(Peak {peakInt})</color>";
                    }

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
}
