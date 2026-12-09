using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;

namespace FastTeleport
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class FastTeleportPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.wwwubster.fastteleport";
        public const string PluginName = "Fast Teleport";
        public const string PluginVersion = "1.0.0";

        internal static ConfigEntry<float> MinFadeDelay;
        internal static ConfigEntry<float> MinDistantWait;

        private Harmony _harmony;

        private void Awake()
        {
            MinFadeDelay = Config.Bind(
                "General",
                "MinFadeDelay",
                0.15f,
                "Initial delay (seconds) before moving to destination (vanilla is 2.0s)."
            );

            MinDistantWait = Config.Bind(
                "General",
                "MinDistantWait",
                0.25f,
                "Minimum wait (seconds) on distant teleports before checking if the destination area is loaded (vanilla forces 8.0s)."
            );

            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll(typeof(TeleportPatches));

            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded.");
        }

        private void OnDestroy()
        {
            _harmony?.UnpatchSelf();
        }
    }

    internal static class TeleportPatches
    {
        private static readonly MethodInfo GetFadeDelayMethod =
            AccessTools.Method(typeof(TeleportPatches), nameof(GetFadeDelay));

        private static readonly MethodInfo GetDistantWaitMethod =
            AccessTools.Method(typeof(TeleportPatches), nameof(GetDistantWait));

        public static float GetFadeDelay() => FastTeleportPlugin.MinFadeDelay.Value;
        public static float GetDistantWait() => FastTeleportPlugin.MinDistantWait.Value;

        [HarmonyPatch(typeof(Player), "UpdateTeleport")]
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> UpdateTeleportTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            var codes = new List<CodeInstruction>(instructions);
            for (int i = 0; i < codes.Count; i++)
            {
                if (codes[i].opcode == OpCodes.Ldc_R4 && codes[i].operand is float val)
                {
                    if (val == 2f)
                    {
                        codes[i] = new CodeInstruction(OpCodes.Call, GetFadeDelayMethod);
                    }
                    else if (val == 8f)
                    {
                        codes[i] = new CodeInstruction(OpCodes.Call, GetDistantWaitMethod);
                    }
                }
            }
            return codes;
        }
    }
}
