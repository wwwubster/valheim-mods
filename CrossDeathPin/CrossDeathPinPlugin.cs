using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace CrossDeathPin
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class CrossDeathPinPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.wwwubster.crossdeathpin";
        public const string PluginName = "Cross Death Pin";
        public const string PluginVersion = "1.1.0";

        internal static ConfigEntry<float> MaxSearchRadius;
        internal static ConfigEntry<bool> GreyOutPastDeaths;

        private Harmony _harmony;

        private void Awake()
        {
            MaxSearchRadius = Config.Bind(
                "General",
                "MaxSearchRadius",
                50f,
                "Maximum horizontal distance (in meters) between a cleared headstone and your death marker pin to cross it out."
            );

            GreyOutPastDeaths = Config.Bind(
                "Visuals",
                "GreyOutPastDeaths",
                true,
                "Keep only your latest unrecovered death marker bright white; tint all past (and crossed-out) death markers grey."
            );

            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll(typeof(TombStonePatches));
            _harmony.PatchAll(typeof(MinimapDeathColorPatches));

            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded.");
        }

        private void OnDestroy()
        {
            _harmony?.UnpatchSelf();
        }
    }

    internal static class TombStonePatches
    {
        private static readonly FieldInfo MinimapPinsField = AccessTools.Field(typeof(Minimap), "m_pins");
        private static readonly FieldInfo MinimapUpdateRequiredField = AccessTools.Field(typeof(Minimap), "m_pinUpdateRequired");

        private static void CrossClosestDeathPin(Vector3 tombStonePos)
        {
            Minimap minimap = Minimap.instance;
            if (minimap == null || MinimapPinsField == null)
                return;

            if (MinimapPinsField.GetValue(minimap) is not List<Minimap.PinData> pins || pins.Count == 0)
                return;

            float maxDist = CrossDeathPinPlugin.MaxSearchRadius.Value;
            float bestDist = maxDist;
            Minimap.PinData bestPin = null;

            foreach (Minimap.PinData pin in pins)
            {
                if (pin == null || pin.m_type != Minimap.PinType.Death || pin.m_checked)
                    continue;

                float dist = Utils.DistanceXZ(tombStonePos, pin.m_pos);
                if (dist <= bestDist)
                {
                    bestDist = dist;
                    bestPin = pin;
                }
            }

            if (bestPin != null)
            {
                bestPin.m_checked = true;
                MinimapUpdateRequiredField?.SetValue(minimap, true);
            }
        }

        [HarmonyPatch(typeof(TombStone), nameof(TombStone.Interact))]
        [HarmonyPostfix]
        private static void InteractPostfix(TombStone __instance, Humanoid character)
        {
            if (__instance == null || character != Player.m_localPlayer)
                return;

            Container container = __instance.GetComponent<Container>();
            Inventory inv = container != null ? container.GetInventory() : null;
            if (inv != null && inv.NrOfItems() <= 0)
            {
                CrossClosestDeathPin(__instance.transform.position);
            }
        }

        [HarmonyPatch(typeof(TombStone), "OnTakeAllSuccess")]
        [HarmonyPostfix]
        private static void OnTakeAllSuccessPostfix(TombStone __instance)
        {
            if (__instance == null)
                return;

            CrossClosestDeathPin(__instance.transform.position);
        }

        [HarmonyPatch(typeof(TombStone), "UpdateDespawn")]
        [HarmonyPrefix]
        private static void UpdateDespawnPrefix(TombStone __instance)
        {
            if (__instance == null)
                return;

            ZNetView nview = __instance.GetComponent<ZNetView>();
            if (nview == null || !nview.IsValid() || !nview.IsOwner())
                return;

            Container container = __instance.GetComponent<Container>();
            if (container == null || container.IsInUse())
                return;

            Inventory inv = container.GetInventory();
            if (inv != null && inv.NrOfItems() <= 0)
            {
                CrossClosestDeathPin(__instance.transform.position);
            }
        }
    }

    internal static class MinimapDeathColorPatches
    {
        private static readonly FieldInfo MinimapPinsField = AccessTools.Field(typeof(Minimap), "m_pins");
        private static readonly FieldInfo DeathPinField = AccessTools.Field(typeof(Minimap), "m_deathPin");
        private static readonly Color PastDeathColor = new Color(0.55f, 0.55f, 0.55f, 0.65f);

        [HarmonyPatch(typeof(Minimap), "UpdatePins")]
        [HarmonyPostfix]
        private static void UpdatePinsPostfix(Minimap __instance)
        {
            if (__instance == null || !CrossDeathPinPlugin.GreyOutPastDeaths.Value || MinimapPinsField == null)
                return;

            if (MinimapPinsField.GetValue(__instance) is not List<Minimap.PinData> pins || pins.Count == 0)
                return;

            Minimap.PinData latestDeath = DeathPinField?.GetValue(__instance) as Minimap.PinData;
            if (latestDeath == null)
            {
                for (int i = pins.Count - 1; i >= 0; i--)
                {
                    if (pins[i] != null && pins[i].m_type == Minimap.PinType.Death)
                    {
                        latestDeath = pins[i];
                        break;
                    }
                }
            }

            foreach (Minimap.PinData pin in pins)
            {
                if (pin == null || pin.m_type != Minimap.PinType.Death)
                    continue;

                bool isPastOrCleared = pin != latestDeath || pin.m_checked;
                Color targetColor = isPastOrCleared ? PastDeathColor : Color.white;

                if (pin.m_iconElement != null && pin.m_iconElement.color != targetColor)
                    pin.m_iconElement.color = targetColor;

                if (pin.m_NamePinData != null && pin.m_NamePinData.PinNameText != null &&
                    pin.m_NamePinData.PinNameText.color != targetColor)
                {
                    pin.m_NamePinData.PinNameText.color = targetColor;
                }
            }
        }
    }
}
