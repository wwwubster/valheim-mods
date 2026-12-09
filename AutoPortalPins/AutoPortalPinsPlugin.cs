using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace AutoPortalPins
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class AutoPortalPinsPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.wwwubster.autoportalpins";
        public const string PluginName = "Auto Portal Pins";
        public const string PluginVersion = "1.0.0";

        internal static ConfigEntry<float> ClusterRadius;
        internal static ConfigEntry<int> MaxInlineLabels;
        internal static ConfigEntry<string> HubLabelFormat;
        internal static ConfigEntry<string> UntaggedPortalLabel;

        private Harmony _harmony;
        private float _syncTimer;

        private void Awake()
        {
            ClusterRadius = Config.Bind(
                "Clustering",
                "ClusterRadius",
                25f,
                "Portals within this horizontal distance (meters) are grouped into a single map pin to avoid base clutter."
            );

            MaxInlineLabels = Config.Bind(
                "Clustering",
                "MaxInlineLabels",
                2,
                "If a cluster has at most this many portals, list their tags inline (e.g. 'Swamp, Plains'). Above this, use HubLabelFormat."
            );

            HubLabelFormat = Config.Bind(
                "Labels",
                "HubLabelFormat",
                "Portal Hub ({0})",
                "Label format when a base cluster has more portals than MaxInlineLabels. {0} = portal count."
            );

            UntaggedPortalLabel = Config.Bind(
                "Labels",
                "UntaggedPortalLabel",
                "Portal",
                "Label used for a single portal with an empty tag."
            );

            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll(typeof(PortalPatches));

            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded.");
        }

        private void Update()
        {
            if (PortalPatches.NeedsSync)
            {
                _syncTimer += Time.unscaledDeltaTime;
                if (_syncTimer >= 0.35f)
                {
                    _syncTimer = 0f;
                    PortalPatches.NeedsSync = false;
                    PortalPinManager.SyncActivePortals();
                }
            }
        }

        private void OnDestroy()
        {
            _harmony?.UnpatchSelf();
        }
    }

    internal static class PortalPinManager
    {
        private static readonly FieldInfo MinimapPinsField = AccessTools.Field(typeof(Minimap), "m_pins");
        private static readonly FieldInfo MinimapUpdateRequiredField = AccessTools.Field(typeof(Minimap), "m_pinUpdateRequired");

        private static readonly List<TeleportWorld> ActivePortals = new();
        private static readonly HashSet<Minimap.PinData> ManagedPins = new();

        public static void RegisterPortal(TeleportWorld portal)
        {
            if (portal != null && !ActivePortals.Contains(portal))
                ActivePortals.Add(portal);
            PortalPatches.NeedsSync = true;
        }

        public static void UnregisterPortal(TeleportWorld portal)
        {
            ActivePortals.Remove(portal);
        }

        public static void OnPortalDestroyed(TeleportWorld portal)
        {
            if (portal == null)
                return;

            Vector3 destroyedPos = portal.transform.position;
            ActivePortals.Remove(portal);

            // Immediately remove any managed/portal pin near the destroyed portal, then re-sync remaining cluster.
            RemovePinsNear(destroyedPos, Mathf.Max(4f, AutoPortalPinsPlugin.ClusterRadius.Value));
            SyncActivePortals();
        }

        public static void SyncActivePortals()
        {
            Minimap minimap = Minimap.instance;
            if (minimap == null || Player.m_localPlayer == null || MinimapPinsField == null)
                return;

            ActivePortals.RemoveAll(p => p == null);
            if (ActivePortals.Count == 0)
                return;

            float clusterDist = Mathf.Max(1f, AutoPortalPinsPlugin.ClusterRadius.Value);
            var visited = new bool[ActivePortals.Count];
            var clusters = new List<List<TeleportWorld>>();

            for (int i = 0; i < ActivePortals.Count; i++)
            {
                if (visited[i])
                    continue;

                var cluster = new List<TeleportWorld> { ActivePortals[i] };
                visited[i] = true;

                // Expand cluster transitively so all nearby base portals merge cleanly.
                for (int c = 0; c < cluster.Count; c++)
                {
                    Vector3 anchor = cluster[c].transform.position;
                    for (int j = 0; j < ActivePortals.Count; j++)
                    {
                        if (visited[j])
                            continue;
                        if (Utils.DistanceXZ(anchor, ActivePortals[j].transform.position) <= clusterDist)
                        {
                            visited[j] = true;
                            cluster.Add(ActivePortals[j]);
                        }
                    }
                }

                clusters.Add(cluster);
            }

            foreach (List<TeleportWorld> cluster in clusters)
            {
                Vector3 centroid = Vector3.zero;
                var tags = new List<string>();
                foreach (TeleportWorld p in cluster)
                {
                    centroid += p.transform.position;
                    string tag = (p.GetText() ?? string.Empty).Trim();
                    tags.Add(string.IsNullOrEmpty(tag) ? AutoPortalPinsPlugin.UntaggedPortalLabel.Value : tag);
                }
                centroid /= cluster.Count;

                string label = BuildClusterLabel(tags);

                // Remove any existing portal pins within this cluster's footprint so tag changes or merges replace cleanly.
                Minimap.PinData existing = FindMatchingClusterPin(minimap, cluster, centroid, clusterDist);
                if (existing != null && existing.m_name == label && Utils.DistanceXZ(existing.m_pos, centroid) <= 3f)
                {
                    ManagedPins.Add(existing);
                    continue;
                }

                foreach (TeleportWorld p in cluster)
                    RemovePinsNear(p.transform.position, clusterDist);

                Minimap.PinData added = minimap.AddPin(centroid, Minimap.PinType.Icon4, label, true, false);
                if (added != null)
                    ManagedPins.Add(added);
            }

            MinimapUpdateRequiredField?.SetValue(minimap, true);
        }

        private static string BuildClusterLabel(List<string> tags)
        {
            if (tags.Count == 1)
                return tags[0];

            int maxInline = Math.Max(1, AutoPortalPinsPlugin.MaxInlineLabels.Value);
            if (tags.Count <= maxInline)
                return string.Join(", ", tags);

            return string.Format(AutoPortalPinsPlugin.HubLabelFormat.Value, tags.Count);
        }

        private static Minimap.PinData FindMatchingClusterPin(Minimap minimap, List<TeleportWorld> cluster, Vector3 centroid, float clusterDist)
        {
            if (MinimapPinsField.GetValue(minimap) is not List<Minimap.PinData> pins)
                return null;

            Minimap.PinData match = null;
            int countInCluster = 0;

            foreach (Minimap.PinData pin in pins)
            {
                if (pin == null || pin.m_type != Minimap.PinType.Icon4)
                    continue;

                if (IsPinInCluster(pin, cluster, centroid, clusterDist))
                {
                    countInCluster++;
                    match = pin;
                }
            }

            return countInCluster == 1 ? match : null;
        }

        private static void RemovePinsNear(Vector3 pos, float radius)
        {
            Minimap minimap = Minimap.instance;
            if (minimap == null || MinimapPinsField == null)
                return;

            if (MinimapPinsField.GetValue(minimap) is not List<Minimap.PinData> pins)
                return;

            for (int i = pins.Count - 1; i >= 0; i--)
            {
                Minimap.PinData pin = pins[i];
                if (pin == null || pin.m_type != Minimap.PinType.Icon4)
                    continue;

                bool isManaged = ManagedPins.Contains(pin);
                float dist = Utils.DistanceXZ(pos, pin.m_pos);

                // Remove managed pins within cluster radius, or previously saved portal pins very close to the portal.
                if ((isManaged && dist <= radius) || (!isManaged && dist <= 4f))
                {
                    ManagedPins.Remove(pin);
                    minimap.RemovePin(pin);
                }
            }
        }

        private static bool IsPinInCluster(Minimap.PinData pin, List<TeleportWorld> cluster, Vector3 centroid, float clusterDist)
        {
            if (Utils.DistanceXZ(pin.m_pos, centroid) <= clusterDist)
                return true;

            foreach (TeleportWorld p in cluster)
            {
                if (Utils.DistanceXZ(pin.m_pos, p.transform.position) <= 4f)
                    return true;
            }
            return false;
        }
    }

    internal static class PortalPatches
    {
        public static bool NeedsSync;

        [HarmonyPatch(typeof(TeleportWorld), "Awake")]
        [HarmonyPostfix]
        private static void AwakePostfix(TeleportWorld __instance)
        {
            PortalPinManager.RegisterPortal(__instance);
        }

        [HarmonyPatch(typeof(TeleportWorld), nameof(TeleportWorld.SetText))]
        [HarmonyPostfix]
        private static void SetTextPostfix()
        {
            NeedsSync = true;
        }

        [HarmonyPatch(typeof(TeleportWorld), "RPC_SetTag")]
        [HarmonyPostfix]
        private static void RPCSetTagPostfix()
        {
            NeedsSync = true;
        }

        [HarmonyPatch(typeof(WearNTear), nameof(WearNTear.Remove))]
        [HarmonyPrefix]
        private static void WearRemovePrefix(WearNTear __instance)
        {
            if (__instance != null && __instance.TryGetComponent(out TeleportWorld portal))
                PortalPinManager.OnPortalDestroyed(portal);
        }

        [HarmonyPatch(typeof(WearNTear), nameof(WearNTear.Destroy))]
        [HarmonyPrefix]
        private static void WearDestroyPrefix(WearNTear __instance)
        {
            if (__instance != null && __instance.TryGetComponent(out TeleportWorld portal))
                PortalPinManager.OnPortalDestroyed(portal);
        }
    }
}
