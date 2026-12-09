using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace AttackCancel
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class AttackCancelPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.wwwubster.attackcancel";
        public const string PluginName = "Attack Animation Cancel";
        public const string PluginVersion = "1.0.0";

        internal static ConfigEntry<bool> CancelOnBlock;
        internal static ConfigEntry<bool> CancelOnDodge;
        internal static ConfigEntry<bool> CancelOnJump;
        internal static ConfigEntry<KeyCode> CancelHotkey;

        private Harmony _harmony;

        private void Awake()
        {
            CancelOnBlock = Config.Bind(
                "Controls",
                "CancelOnBlock",
                true,
                "Pressing Block (right-click) during an attack cancels the attack animation immediately."
            );

            CancelOnDodge = Config.Bind(
                "Controls",
                "CancelOnDodge",
                true,
                "Pressing Dodge (Block + Jump) during an attack cancels the attack animation immediately."
            );

            CancelOnJump = Config.Bind(
                "Controls",
                "CancelOnJump",
                false,
                "Pressing Jump during an attack cancels the attack animation immediately."
            );

            CancelHotkey = Config.Bind(
                "Controls",
                "CancelHotkey",
                KeyCode.None,
                "Optional dedicated key to cancel an attack animation without blocking or dodging."
            );

            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll(typeof(AttackCancelPatches));

            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded.");
        }

        private void OnDestroy()
        {
            _harmony?.UnpatchSelf();
        }
    }

    internal static class AttackCancelPatches
    {
        private static readonly MethodInfo TakeInputMethod = AccessTools.Method(typeof(Player), "TakeInput");
        private static readonly FieldInfo CurrentAttackField = AccessTools.Field(typeof(Humanoid), "m_currentAttack");
        private static readonly FieldInfo ZAnimField = AccessTools.Field(typeof(Character), "m_zanim");
        private static readonly FieldInfo CachedAttackField = AccessTools.Field(typeof(Player), "m_cachedAttack");
        private static readonly FieldInfo CachedFrameField = AccessTools.Field(typeof(Player), "m_cachedFrame");

        private static float _cancelGraceUntil;

        private static bool ShouldCancelAttack()
        {
            if (AttackCancelPlugin.CancelHotkey.Value != KeyCode.None &&
                Input.GetKeyDown(AttackCancelPlugin.CancelHotkey.Value))
                return true;

            if (AttackCancelPlugin.CancelOnDodge.Value &&
                ZInput.GetButton("Block") && ZInput.GetButtonDown("Jump"))
                return true;

            if (AttackCancelPlugin.CancelOnBlock.Value &&
                ZInput.GetButtonDown("Block"))
                return true;

            if (AttackCancelPlugin.CancelOnJump.Value &&
                ZInput.GetButtonDown("Jump"))
                return true;

            return false;
        }

        private static void CancelCurrentAttack(Player player)
        {
            if (CurrentAttackField?.GetValue(player) is Attack attack)
            {
                attack.Stop();
                CurrentAttackField.SetValue(player, null);
            }

            if (ZAnimField?.GetValue(player) is ZSyncAnimation zanim)
            {
                zanim.SetTrigger("attack_abort");
            }

            CachedAttackField?.SetValue(player, false);
            CachedFrameField?.SetValue(player, -1);
            _cancelGraceUntil = Time.time + 0.1f;
        }

        [HarmonyPatch(typeof(Player), "Update")]
        [HarmonyPrefix]
        private static void PlayerUpdatePrefix(Player __instance)
        {
            if (__instance == null || __instance != Player.m_localPlayer)
                return;

            if (TakeInputMethod != null && !(bool)TakeInputMethod.Invoke(__instance, null))
                return;

            if (__instance.InAttack() && ShouldCancelAttack())
            {
                CancelCurrentAttack(__instance);
            }
        }

        [HarmonyPatch(typeof(Player), nameof(Player.InAttack))]
        [HarmonyPostfix]
        private static void InAttackPostfix(Player __instance, ref bool __result)
        {
            if (__result && __instance == Player.m_localPlayer && Time.time < _cancelGraceUntil)
            {
                __result = false;
            }
        }
    }
}
