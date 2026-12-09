using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;

namespace SmelterOverfill
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class SmelterOverfillPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.wwwubster.smelteroverfill";
        public const string PluginName = "Smelter Overfill";
        public const string PluginVersion = "1.0.0";

        internal static ConfigEntry<bool> AllowOverfillOre;
        internal static ConfigEntry<bool> AllowOverfillFuel;

        private Harmony _harmony;

        private void Awake()
        {
            AllowOverfillOre = Config.Bind(
                "General",
                "AllowOverfillOre",
                true,
                "Allow forcing more ore/processable items into smelters, kilns, blast furnaces, etc. past the 20 item limit (without changing the limit itself)."
            );

            AllowOverfillFuel = Config.Bind(
                "General",
                "AllowOverfillFuel",
                true,
                "Allow forcing more fuel (coal/wood) into smelters past the fuel limit (without changing the limit itself)."
            );

            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll(typeof(SmelterPatches));

            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded.");
        }

        private void OnDestroy()
        {
            _harmony?.UnpatchSelf();
        }
    }

    internal static class SmelterPatches
    {
        private static readonly MethodInfo CanAddOreCheckMethod =
            AccessTools.Method(typeof(SmelterPatches), nameof(CanAddOreIgnoringOrRespectingLimit));

        private static readonly MethodInfo CanAddFuelCheckMethod =
            AccessTools.Method(typeof(SmelterPatches), nameof(CanAddFuelIgnoringOrRespectingLimit));

        public static bool CanAddOreIgnoringOrRespectingLimit(int queueSize, int maxOre)
        {
            if (SmelterOverfillPlugin.AllowOverfillOre.Value)
                return true;
            return queueSize < maxOre;
        }

        public static bool CanAddFuelIgnoringOrRespectingLimit(float fuel, float maxFuelMinusOne)
        {
            if (SmelterOverfillPlugin.AllowOverfillFuel.Value)
                return true;
            return fuel <= maxFuelMinusOne;
        }

        [HarmonyPatch(typeof(Smelter), "OnAddOre")]
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> OnAddOreTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            var codes = new List<CodeInstruction>(instructions);
            for (int i = 0; i < codes.Count; i++)
            {
                if (codes[i].opcode == OpCodes.Blt_S || codes[i].opcode == OpCodes.Blt)
                {
                    object target = codes[i].operand;
                    codes[i] = new CodeInstruction(OpCodes.Call, CanAddOreCheckMethod);
                    codes.Insert(i + 1, new CodeInstruction(OpCodes.Brtrue, target));
                    break;
                }
            }
            return codes;
        }

        [HarmonyPatch(typeof(Smelter), "OnAddFuel")]
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> OnAddFuelTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            var codes = new List<CodeInstruction>(instructions);
            for (int i = 0; i < codes.Count; i++)
            {
                if (codes[i].opcode == OpCodes.Ble_Un_S || codes[i].opcode == OpCodes.Ble_Un ||
                    codes[i].opcode == OpCodes.Ble_S || codes[i].opcode == OpCodes.Ble)
                {
                    object target = codes[i].operand;
                    codes[i] = new CodeInstruction(OpCodes.Call, CanAddFuelCheckMethod);
                    codes.Insert(i + 1, new CodeInstruction(OpCodes.Brtrue, target));
                    break;
                }
            }
            return codes;
        }
    }
}
