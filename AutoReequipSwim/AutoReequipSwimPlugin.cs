using System;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace AutoReequipSwim
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class AutoReequipSwimPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.wwwubster.autoreequipswim";
        public const string PluginName = "Auto Re-equip After Swim";
        public const string PluginVersion = "1.0.0";

        internal static ConfigEntry<float> ReequipDelay;
        internal static ConfigEntry<bool> TriggerEquipEffects;

        private static readonly FieldInfo RightItemField = AccessTools.Field(typeof(Humanoid), "m_rightItem");
        private static readonly FieldInfo LeftItemField = AccessTools.Field(typeof(Humanoid), "m_leftItem");

        private bool _wasSwimming;
        private ItemDrop.ItemData _lastDryRight;
        private ItemDrop.ItemData _lastDryLeft;
        private ItemDrop.ItemData _pendingRight;
        private ItemDrop.ItemData _pendingLeft;
        private float _reequipTimer = -1f;

        private void Awake()
        {
            ReequipDelay = Config.Bind(
                "General",
                "ReequipDelay",
                0.25f,
                "Delay (seconds) after exiting water before re-equipping your previous hand items (prevents flickering at shallow shorelines)."
            );

            TriggerEquipEffects = Config.Bind(
                "General",
                "TriggerEquipEffects",
                true,
                "Play the normal equip animation/sound when re-equipping items after swimming."
            );

            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded.");
        }

        private void Update()
        {
            Player player = Player.m_localPlayer;
            if (player == null || player.IsDead())
            {
                ResetState();
                return;
            }

            bool isSwimming = player.IsSwimming();

            if (!isSwimming)
            {
                if (_wasSwimming)
                {
                    // Just exited water: schedule re-equip if we had items drawn when entering.
                    if (_pendingRight != null || _pendingLeft != null)
                        _reequipTimer = Math.Max(0f, ReequipDelay.Value);
                }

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
                    // Track what's currently drawn on dry land (null if player manually sheathed).
                    _lastDryRight = RightItemField?.GetValue(player) as ItemDrop.ItemData;
                    _lastDryLeft = LeftItemField?.GetValue(player) as ItemDrop.ItemData;
                }
            }
            else
            {
                if (!_wasSwimming)
                {
                    // Just entered deep water: snapshot what was drawn on dry land.
                    _pendingRight = _lastDryRight;
                    _pendingLeft = _lastDryLeft;
                    _reequipTimer = -1f;
                }
            }

            _wasSwimming = isSwimming;
        }

        private void TryReequip(Player player)
        {
            ItemDrop.ItemData rightToEquip = _pendingRight;
            ItemDrop.ItemData leftToEquip = _pendingLeft;
            _pendingRight = null;
            _pendingLeft = null;

            if (player.IsSwimming() || player.IsSleeping() || player.IsTeleporting())
                return;

            Inventory inv = player.GetInventory();
            if (inv == null)
                return;

            // Don't override if the player already equipped something else manually.
            var currentRight = RightItemField?.GetValue(player) as ItemDrop.ItemData;
            var currentLeft = LeftItemField?.GetValue(player) as ItemDrop.ItemData;
            if (currentRight != null || currentLeft != null)
                return;

            bool fx = TriggerEquipEffects.Value;

            if (rightToEquip != null && inv.ContainsItem(rightToEquip))
                player.EquipItem(rightToEquip, fx);

            if (leftToEquip != null && inv.ContainsItem(leftToEquip) && !player.IsItemEquiped(leftToEquip))
                player.EquipItem(leftToEquip, fx);
        }

        private void ResetState()
        {
            _wasSwimming = false;
            _lastDryRight = null;
            _lastDryLeft = null;
            _pendingRight = null;
            _pendingLeft = null;
            _reequipTimer = -1f;
        }
    }
}
