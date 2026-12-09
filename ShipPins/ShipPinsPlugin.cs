using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace ShipPins
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class ShipPinsPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.wwwubster.shippins";
        public const string PluginName = "Ship Location Pins";
        public const string PluginVersion = "1.0.0";

        internal static ConfigEntry<Minimap.PinType> ShipPinIcon;
        internal static ConfigEntry<float> UpdateDistanceThreshold;

        private Harmony _harmony;
        private float _updateTimer;

        private void Awake()
        {
            ShipPinIcon = Config.Bind(
                "General",
                "ShipPinIcon",
                Minimap.PinType.Icon3,
                "Map pin icon type used for ships (Icon0=Fire, Icon1=House, Icon2=Hammer, Icon3=Dot, Icon4=Portal)."
            );

            UpdateDistanceThreshold = Config.Bind(
                "General",
                "UpdateDistanceThreshold",
                8f,
                "Minimum distance (meters) a ship must move before updating its map pin."
            );

            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll(typeof(ShipPatches));

            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded.");
        }

        private void Update()
        {
            _updateTimer += Time.unscaledDeltaTime;
            if (_updateTimer >= 1.5f)
            {
                _updateTimer = 0f;
                ShipPinManager.SyncAllActiveShips();
            }
        }

        private void OnDestroy()
        {
            _harmony?.UnpatchSelf();
        }
    }

    internal static class ShipPinManager
    {
        private static readonly FieldInfo MinimapPinsField = AccessTools.Field(typeof(Minimap), "m_pins");
        private static readonly FieldInfo MinimapUpdateRequiredField = AccessTools.Field(typeof(Minimap), "m_pinUpdateRequired");

        private static readonly Dictionary<Ship, Minimap.PinData> ActiveShipPins = new();

        public static void RegisterShip(Ship ship)
        {
            if (ship == null)
                return;

            if (!ActiveShipPins.ContainsKey(ship))
                ActiveShipPins[ship] = null;

            SyncShip(ship);
        }

        public static void UnregisterShip(Ship ship)
        {
            if (ship == null)
                return;

            // Update pin to final position before unloading from zone, but keep the saved pin on the map.
            if (Minimap.instance != null && Player.m_localPlayer != null)
                SyncShip(ship, force: true);

            ActiveShipPins.Remove(ship);
        }

        public static void OnShipDestroyed(Ship ship)
        {
            if (ship == null)
                return;

            Minimap minimap = Minimap.instance;
            if (minimap != null)
            {
                if (ActiveShipPins.TryGetValue(ship, out Minimap.PinData tracked) && tracked != null)
                {
                    minimap.RemovePin(tracked);
                }
                else
                {
                    RemoveMatchingPinNear(ship.transform.position, GetShipLabel(ship), 15f);
                }
                MinimapUpdateRequiredField?.SetValue(minimap, true);
            }

            ActiveShipPins.Remove(ship);
        }

        public static void SyncAllActiveShips()
        {
            if (Minimap.instance == null || Player.m_localPlayer == null)
                return;

            var keys = new List<Ship>(ActiveShipPins.Keys);
            foreach (Ship ship in keys)
            {
                if (ship == null)
                {
                    ActiveShipPins.Remove(ship);
                    continue;
                }
                SyncShip(ship);
            }
        }

        private static void SyncShip(Ship ship, bool force = false)
        {
            Minimap minimap = Minimap.instance;
            if (minimap == null || Player.m_localPlayer == null || ship == null)
                return;

            Vector3 pos = ship.transform.position;
            string label = GetShipLabel(ship);
            Minimap.PinType pinType = ShipPinsPlugin.ShipPinIcon.Value;
            float threshold = Math.Max(1f, ShipPinsPlugin.UpdateDistanceThreshold.Value);

            ActiveShipPins.TryGetValue(ship, out Minimap.PinData existing);
            if (existing == null)
            {
                existing = FindExistingShipPin(minimap, pos, label, pinType, 25f);
                if (existing != null)
                    ActiveShipPins[ship] = existing;
            }

            if (existing != null)
            {
                if (!force && Utils.DistanceXZ(existing.m_pos, pos) < threshold && existing.m_type == pinType)
                    return;

                minimap.RemovePin(existing);
            }

            Minimap.PinData created = minimap.AddPin(pos, pinType, label, true, false);
            ActiveShipPins[ship] = created;
            MinimapUpdateRequiredField?.SetValue(minimap, true);
        }

        private static string GetShipLabel(Ship ship)
        {
            Piece piece = ship.GetComponent<Piece>();
            if (piece != null && !string.IsNullOrEmpty(piece.m_name))
            {
                return Localization.instance != null
                    ? Localization.instance.Localize(piece.m_name)
                    : piece.m_name;
            }
            return "Ship";
        }

        private static Minimap.PinData FindExistingShipPin(Minimap minimap, Vector3 pos, string label, Minimap.PinType pinType, float radius)
        {
            if (MinimapPinsField?.GetValue(minimap) is not List<Minimap.PinData> pins)
                return null;

            Minimap.PinData best = null;
            float bestDist = radius;

            foreach (Minimap.PinData pin in pins)
            {
                if (pin == null || pin.m_type != pinType)
                    continue;
                if (!string.Equals(pin.m_name, label, StringComparison.Ordinal))
                    continue;

                float dist = Utils.DistanceXZ(pos, pin.m_pos);
                if (dist <= bestDist)
                {
                    bestDist = dist;
                    best = pin;
                }
            }

            return best;
        }

        private static void RemoveMatchingPinNear(Vector3 pos, string label, float radius)
        {
            Minimap minimap = Minimap.instance;
            if (minimap == null || MinimapPinsField?.GetValue(minimap) is not List<Minimap.PinData> pins)
                return;

            Minimap.PinType pinType = ShipPinsPlugin.ShipPinIcon.Value;
            for (int i = pins.Count - 1; i >= 0; i--)
            {
                Minimap.PinData pin = pins[i];
                if (pin != null && pin.m_type == pinType &&
                    string.Equals(pin.m_name, label, StringComparison.Ordinal) &&
                    Utils.DistanceXZ(pos, pin.m_pos) <= radius)
                {
                    minimap.RemovePin(pin);
                }
            }
        }
    }

    internal static class ShipPatches
    {
        [HarmonyPatch(typeof(Ship), "Awake")]
        [HarmonyPostfix]
        private static void AwakePostfix(Ship __instance)
        {
            ShipPinManager.RegisterShip(__instance);
        }

        [HarmonyPatch(typeof(WearNTear), nameof(WearNTear.Remove))]
        [HarmonyPrefix]
        private static void WearRemovePrefix(WearNTear __instance)
        {
            if (__instance != null && __instance.TryGetComponent(out Ship ship))
                ShipPinManager.OnShipDestroyed(ship);
        }

        [HarmonyPatch(typeof(WearNTear), nameof(WearNTear.Destroy))]
        [HarmonyPrefix]
        private static void WearDestroyPrefix(WearNTear __instance)
        {
            if (__instance != null && __instance.TryGetComponent(out Ship ship))
                ShipPinManager.OnShipDestroyed(ship);
        }
    }
}
