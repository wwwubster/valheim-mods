using System;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;

namespace FermenterTimer
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class FermenterTimerPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.wwwubster.fermentertimer";
        public const string PluginName = "Fermenter Timer";
        public const string PluginVersion = "1.0.0";

        internal static ConfigEntry<bool> ShowAsPercentage;

        private Harmony _harmony;

        private void Awake()
        {
            ShowAsPercentage = Config.Bind(
                "General",
                "ShowAsPercentage",
                false,
                "If true, displays fermentation progress as a percentage instead of time remaining."
            );

            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll(typeof(FermenterPatches));

            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded.");
        }

        private void OnDestroy()
        {
            _harmony?.UnpatchSelf();
        }
    }

    internal static class FermenterPatches
    {
        private static readonly MethodInfo GetStatusMethod = AccessTools.Method(typeof(Fermenter), "GetStatus");
        private static readonly MethodInfo GetFermentationTimeMethod = AccessTools.Method(typeof(Fermenter), "GetFermentationTime");

        [HarmonyPatch(typeof(Fermenter), nameof(Fermenter.GetHoverText))]
        [HarmonyPostfix]
        private static void GetHoverTextPostfix(Fermenter __instance, ref string __result)
        {
            if (__instance == null || GetStatusMethod == null || GetFermentationTimeMethod == null)
                return;

            int status = (int)GetStatusMethod.Invoke(__instance, null);
            // Fermenter.Status.Fermenting == 1
            if (status != 1)
                return;

            double elapsed = (double)GetFermentationTimeMethod.Invoke(__instance, null);
            double duration = Math.Max(1.0, __instance.m_fermentationDuration);
            double remaining = Math.Max(0.0, duration - elapsed);

            if (FermenterTimerPlugin.ShowAsPercentage.Value)
            {
                int pct = (int)Math.Min(100.0, Math.Max(0.0, (elapsed / duration) * 100.0));
                __result += $"\n(<color=#FFFF80>{pct}%</color>)";
                return;
            }

            __result += $"\n({FormatTime(remaining)})";
        }

        private static string FormatTime(double seconds)
        {
            if (seconds <= 0.5)
            {
                string ready = Localization.instance != null ? Localization.instance.Localize("$hud_ready") : "Ready";
                return $"<color=#00FF00>{ready}</color>";
            }

            TimeSpan t = TimeSpan.FromSeconds(seconds);
            if (t.TotalHours >= 1.0)
            {
                int hours = (int)t.TotalHours;
                return $"<color=#FFFF80>{hours:D2}h {t.Minutes:D2}m {t.Seconds:D2}s</color>";
            }
            if (t.Minutes > 0)
            {
                return $"<color=#FFFF80>{t.Minutes:D2}m {t.Seconds:D2}s</color>";
            }
            return $"<color=#FFFF80>{t.Seconds:D2}s</color>";
        }
    }
}
