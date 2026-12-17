using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace VRTwoHandedCombatFix
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    [BepInDependency("org.bepinex.plugins.valheimvrmod", BepInDependency.DependencyFlags.SoftDependency)]
    public class VRTwoHandedCombatFixPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.wwwubster.vrtwohandedcombatfix";
        public const string PluginName = "VR Two-Handed Combat Fix";
        public const string PluginVersion = "1.0.0";

        // 1. Two-Handed Grip & Alignment
        internal static ConfigEntry<bool> ForgivingTwoHandedGripEnabled;
        internal static ConfigEntry<float> TwoHandedEntryMaxAngleDeg;
        internal static ConfigEntry<float> TwoHandedEntryMaxReachMeters;

        // 2. Crossbow Aim Stabilization
        internal static ConfigEntry<bool> CrossbowStabilizationEnabled;
        internal static ConfigEntry<float> CrossbowAimSmoothing;

        // 3. Fists & Dual-Wield Punching
        internal static ConfigEntry<bool> FistsFixEnabled;
        internal static ConfigEntry<float> FistMinPunchSpeed;
        internal static ConfigEntry<float> FistMaxJabAngleDeg;
        internal static ConfigEntry<float> DualWieldSwingScale;

        // 4. Saints & Sinners Swing Physics (Less Heft)
        internal static ConfigEntry<bool> SwingInertiaEnabled;
        internal static ConfigEntry<float> HeftScale;
        internal static ConfigEntry<float> TwoHandedSwingThresholdScale;
        internal static ConfigEntry<float> ArcMomentumBufferSeconds;

        private Harmony _harmony;

        private void Awake()
        {
            ForgivingTwoHandedGripEnabled = Config.Bind("1_TwoHandedGrip", "Enabled", true, "Make grabbing two-handed weapons (including two-handed swords and crossbows) more forgiving on angle and hand distance.");
            TwoHandedEntryMaxAngleDeg = Config.Bind("1_TwoHandedGrip", "EntryMaxAngleDeg", 82f, "Maximum angle (degrees) from weapon axis to enter two-handed grip (vanilla is 60).");
            TwoHandedEntryMaxReachMeters = Config.Bind("1_TwoHandedGrip", "EntryMaxReachMeters", 0.55f, "Minimum shaft reach (m) within which grabbing enters two-handed grip.");

            CrossbowStabilizationEnabled = Config.Bind("2_Crossbow", "Enabled", true, "Stabilize two-handed crossbow aiming and prevent reversed foregrip swaps.");
            CrossbowAimSmoothing = Config.Bind("2_Crossbow", "AimSmoothing", 34f, "Rotational follow stiffness for two-handed crossbow aiming (higher = snappier).");

            FistsFixEnabled = Config.Bind("3_FistsAndDualWield", "Enabled", true, "Make bare-hand punches, hooks, uppercuts, and dual-wield swings register reliably.");
            FistMinPunchSpeed = Config.Bind("3_FistsAndDualWield", "MinPunchSpeed", 1.35f, "Minimum hand speed (m/s) for bare-hand punches to register (vanilla jab requires 3.0).");
            FistMaxJabAngleDeg = Config.Bind("3_FistsAndDualWield", "MaxPunchAngleDeg", 70f, "Maximum punch angle (degrees) for hooks/jabs on trigger stay (vanilla is 30).");
            DualWieldSwingScale = Config.Bind("3_FistsAndDualWield", "DualWieldSwingScale", 0.72f, "Swing speed multiplier for claws/dual axes/dual knives.");

            SwingInertiaEnabled = Config.Bind("4_SwingPhysics", "Enabled", true, "Walking Dead: Saints & Sinners style physical weapon follow and arc momentum, tuned with less heft.");
            HeftScale = Config.Bind("4_SwingPhysics", "HeftScale", 1.0f, "Physical inertia scale (0 = instant vanilla snap, 1.0 = S&S with less heft, 1.8 = heavy S&S).");
            TwoHandedSwingThresholdScale = Config.Bind("4_SwingPhysics", "TwoHandedSwingThresholdScale", 0.85f, "Swing speed requirement scale for two-handed weapons.");
            ArcMomentumBufferSeconds = Config.Bind("4_SwingPhysics", "ArcMomentumBufferSeconds", 0.10f, "Short arc-peak momentum window (seconds) so smooth swings don't drop right before impact.");

            _harmony = new Harmony(PluginGuid);
            if (!VhvrBridge.TryInitialize(_harmony, Logger))
            {
                Logger.LogInfo($"{PluginName} v{PluginVersion}: ValheimVRMod not detected; standing by.");
                return;
            }

            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded and hooked into ValheimVRMod.");
        }

        private void OnDestroy()
        {
            _harmony?.UnpatchSelf();
        }
    }

    internal static class VhvrBridge
    {
        // Reflected VHVR types & members
        private static Type _localWeaponWieldType;
        private static Type _weaponWieldType;
        private static Type _weaponCollisionType;
        private static Type _fistCollisionType;
        private static Type _equipScriptType;
        private static Type _vhvrConfigType;
        private static Type _vrPlayerType;
        private static Type _vrInputActionsType;
        private static Type _vrInputSourceType;
        private static Type _physicsEstimatorType;

        private static MethodInfo _cfgTwoHandedWield;
        private static MethodInfo _cfgTwoHandedWithShield;
        private static MethodInfo _cfgSwingSpeedReq;
        private static MethodInfo _equipMainHandType;
        private static MethodInfo _equipOffHandType;
        private static MethodInfo _equipTypeFromHash;

        private static FieldInfo _grabActionField;
        private static MethodInfo _grabGetStateMethod;
        private static object _leftSourceEnum;
        private static object _rightSourceEnum;

        private static PropertyInfo _vrLeftHandProp;
        private static PropertyInfo _vrRightHandProp;
        private static PropertyInfo _vrRightDominantProp;
        private static PropertyInfo _vrLeftPhysProp;
        private static PropertyInfo _vrRightPhysProp;
        private static MethodInfo _physGetVelMethod;
        private static MethodInfo _physGetAngVelMethod;

        private static PropertyInfo _wwTwoHandedStateProp;
        private static PropertyInfo _wwWeaponLengthProp;
        private static FieldInfo _wwItemHashField;
        private static FieldInfo _wwEquipTypeField;
        private static FieldInfo _wwIsLocalField;
        private static MethodInfo _wwGetLeftHandMethod;
        private static MethodInfo _wwGetRightHandMethod;
        private static MethodInfo _wwGetPointingDirMethod;
        private static MethodInfo _lwwNonDominantHasWeapon;
        private static MethodInfo _lwwTempDisableTwoHanded;
        private static FieldInfo _lwwWeaponForwardField;

        private static FieldInfo _wcWeaponWieldField;
        private static FieldInfo _wcItemField;

        private static FieldInfo _fcIsRightHandField;
        private static FieldInfo _fcHandGestureField;
        private static PropertyInfo _fcPhysicsEstProp;
        private static MethodInfo _hgIsHandFreeMethod;
        private static MethodInfo _fcHasDualWieldMethod;

        private static readonly ConditionalWeakTable<object, SmoothedPoseState> PoseStates = new();
        private static readonly ConditionalWeakTable<object, SwingArcState> SwingArcStates = new();

        private sealed class SmoothedPoseState
        {
            public bool Initialized;
            public Vector3 Pos;
            public Quaternion Rot;
            public float LastTime;
        }

        private sealed class SwingArcState
        {
            public float PeakSpeed;
            public float PeakExpiresAt;
        }

        public static bool TryInitialize(Harmony harmony, BepInEx.Logging.ManualLogSource logger)
        {
            _localWeaponWieldType = AccessTools.TypeByName("ValheimVRMod.Scripts.LocalWeaponWield");
            _weaponWieldType = AccessTools.TypeByName("ValheimVRMod.Scripts.WeaponWield");
            _weaponCollisionType = AccessTools.TypeByName("ValheimVRMod.Scripts.WeaponCollision");
            _fistCollisionType = AccessTools.TypeByName("ValheimVRMod.Scripts.FistCollision");
            _equipScriptType = AccessTools.TypeByName("ValheimVRMod.Utilities.EquipScript");
            _vhvrConfigType = AccessTools.TypeByName("ValheimVRMod.Utilities.VHVRConfig");
            _vrPlayerType = AccessTools.TypeByName("ValheimVRMod.VRCore.VRPlayer");
            _vrInputActionsType = AccessTools.TypeByName("ValheimVRMod.VRCore.Backends.VRInputActions");
            _vrInputSourceType = AccessTools.TypeByName("ValheimVRMod.VRCore.Backends.VRInputSource");
            _physicsEstimatorType = AccessTools.TypeByName("ValheimVRMod.Utilities.PhysicsEstimator");

            if (_localWeaponWieldType == null || _weaponWieldType == null || _weaponCollisionType == null)
                return false;

            _cfgTwoHandedWield = AccessTools.Method(_vhvrConfigType, "TwoHandedWield");
            _cfgTwoHandedWithShield = AccessTools.Method(_vhvrConfigType, "TwoHandedWithShield");
            _cfgSwingSpeedReq = AccessTools.Method(_vhvrConfigType, "SwingSpeedRequirement");
            _equipMainHandType = AccessTools.Method(_equipScriptType, "CurrentMainHandEquipType");
            _equipOffHandType = AccessTools.Method(_equipScriptType, "CurrentOffHandEquipType");
            _equipTypeFromHash = AccessTools.Method(_equipScriptType, "GetEquipTypeFromHash", new[] { typeof(int) });

            _grabActionField = AccessTools.Field(_vrInputActionsType, "valheim_Grab");
            if (_grabActionField != null && _vrInputSourceType != null)
            {
                _grabGetStateMethod = AccessTools.Method(_grabActionField.FieldType, "GetState", new[] { _vrInputSourceType });
                _leftSourceEnum = Enum.Parse(_vrInputSourceType, "LeftHand");
                _rightSourceEnum = Enum.Parse(_vrInputSourceType, "RightHand");
            }

            _vrLeftHandProp = AccessTools.Property(_vrPlayerType, "leftHand");
            _vrRightHandProp = AccessTools.Property(_vrPlayerType, "rightHand");
            _vrRightDominantProp = AccessTools.Property(_vrPlayerType, "isRightHandMainWeaponHand");
            _vrLeftPhysProp = AccessTools.Property(_vrPlayerType, "leftHandPhysicsEstimator");
            _vrRightPhysProp = AccessTools.Property(_vrPlayerType, "rightHandPhysicsEstimator");
            _physGetVelMethod = AccessTools.Method(_physicsEstimatorType, "GetVelocity");
            _physGetAngVelMethod = AccessTools.Method(_physicsEstimatorType, "GetAngularVelocity");

            _wwTwoHandedStateProp = AccessTools.Property(_weaponWieldType, "twoHandedState");
            _wwWeaponLengthProp = AccessTools.Property(_weaponWieldType, "weaponLength");
            _wwItemHashField = AccessTools.Field(_weaponWieldType, "itemHash");
            _wwEquipTypeField = AccessTools.Field(_weaponWieldType, "equipType");
            _wwIsLocalField = AccessTools.Field(_weaponWieldType, "isLocal");
            _wwGetLeftHandMethod = AccessTools.Method(_weaponWieldType, "GetLeftHandTransform");
            _wwGetRightHandMethod = AccessTools.Method(_weaponWieldType, "GetRightHandTransform");
            _wwGetPointingDirMethod = AccessTools.Method(_weaponWieldType, "GetWeaponPointingDirection");
            _lwwNonDominantHasWeapon = AccessTools.Method(_localWeaponWieldType, "nonDominantHandHasWeapon");
            _lwwTempDisableTwoHanded = AccessTools.Method(_localWeaponWieldType, "TemporaryDisableTwoHandedWield");
            _lwwWeaponForwardField = AccessTools.Field(_localWeaponWieldType, "weaponForward");

            _wcWeaponWieldField = AccessTools.Field(_weaponCollisionType, "weaponWield");
            _wcItemField = AccessTools.Field(_weaponCollisionType, "item");

            if (_fistCollisionType != null)
            {
                _fcIsRightHandField = AccessTools.Field(_fistCollisionType, "isRightHand");
                _fcHandGestureField = AccessTools.Field(_fistCollisionType, "handGesture");
                _fcPhysicsEstProp = AccessTools.Property(_fistCollisionType, "physicsEstimator");
                if (_fcHandGestureField != null)
                    _hgIsHandFreeMethod = AccessTools.Method(_fcHandGestureField.FieldType, "isHandFree");
                _fcHasDualWieldMethod = AccessTools.Method(_fistCollisionType, "hasDualWieldingWeaponEquipped");
            }

            int patched = 0;
            patched += TryPatch(harmony, AccessTools.Method(_localWeaponWieldType, "GetDesiredTwoHandedState", new[] { typeof(bool) }),
                postfix: nameof(GetDesiredTwoHandedStatePostfix), logger: logger);
            patched += TryPatch(harmony, AccessTools.Method(_weaponWieldType, "OnRenderObject"),
                postfix: nameof(WeaponWieldRenderPostfix), logger: logger);
            patched += TryPatch(harmony, AccessTools.Method(_weaponCollisionType, "hasMomentum",
                new[] { typeof(bool), typeof(bool).MakeByRefType(), typeof(bool).MakeByRefType(), typeof(float).MakeByRefType() }),
                postfix: nameof(WeaponHasMomentumPostfix), logger: logger);
            patched += TryPatch(harmony, AccessTools.Method(_weaponCollisionType, "GetMinSpeed", new[] { typeof(bool) }),
                postfix: nameof(WeaponGetMinSpeedPostfix), logger: logger);

            if (_fistCollisionType != null)
            {
                patched += TryPatch(harmony, AccessTools.Method(_fistCollisionType, "hasMomentum",
                    new[] { typeof(float).MakeByRefType(), typeof(bool).MakeByRefType() }),
                    postfix: nameof(FistHasMomentumPostfix), logger: logger);
            }

            logger.LogInfo($"[VRTwoHandedCombatFix] Applied {patched} runtime patches to ValheimVRMod.");
            return patched > 0;
        }

        private static int TryPatch(Harmony harmony, MethodInfo target, string prefix = null, string postfix = null, BepInEx.Logging.ManualLogSource logger = null)
        {
            if (target == null) return 0;
            try
            {
                harmony.Patch(
                    target,
                    prefix != null ? new HarmonyMethod(typeof(VhvrBridge), prefix) : null,
                    postfix != null ? new HarmonyMethod(typeof(VhvrBridge), postfix) : null);
                return 1;
            }
            catch (Exception ex)
            {
                logger?.LogWarning($"[VRTwoHandedCombatFix] Failed to patch {target.DeclaringType?.Name}.{target.Name}: {ex.Message}");
                return 0;
            }
        }

        private static bool IsGrabHeld(bool left)
        {
            object action = _grabActionField?.GetValue(null);
            if (action == null || _grabGetStateMethod == null) return false;
            return (bool)_grabGetStateMethod.Invoke(action, new[] { left ? _leftSourceEnum : _rightSourceEnum });
        }

        private static string GetEquipTypeName(object ww)
        {
            object val = _wwEquipTypeField?.GetValue(ww);
            return val != null ? val.ToString() : string.Empty;
        }

        private static bool IsTwoHandedGripCandidate(string equipTypeName)
        {
            return equipTypeName == "Sword" ||
                   equipTypeName == "BattleAxe" ||
                   equipTypeName == "Polearms" ||
                   equipTypeName == "Sledge" ||
                   equipTypeName == "Crossbow" ||
                   equipTypeName == "Spear" ||
                   equipTypeName == "SpearChitin" ||
                   equipTypeName == "Magic";
        }

        private static void GetDesiredTwoHandedStatePostfix(object __instance, bool wasTwoHanded, ref int __result)
        {
            if (!VRTwoHandedCombatFixPlugin.ForgivingTwoHandedGripEnabled.Value ||
                __instance == null ||
                wasTwoHanded ||
                __result != 0)
            {
                return;
            }

            if (_cfgTwoHandedWield != null && !(bool)_cfgTwoHandedWield.Invoke(null, null))
                return;

            string offHandName = _equipOffHandType?.Invoke(null, null)?.ToString() ?? string.Empty;
            if (_cfgTwoHandedWithShield != null && !(bool)_cfgTwoHandedWithShield.Invoke(null, null) && offHandName == "Shield")
                return;

            if (_lwwNonDominantHasWeapon != null && (bool)_lwwNonDominantHasWeapon.Invoke(__instance, null) && offHandName != "Crossbow")
                return;

            if (_lwwTempDisableTwoHanded != null && (bool)_lwwTempDisableTwoHanded.Invoke(__instance, null))
                return;

            int itemHash = _wwItemHashField != null ? (int)_wwItemHashField.GetValue(__instance) : 0;
            string hashEquipName = _equipTypeFromHash != null ? (_equipTypeFromHash.Invoke(null, new object[] { itemHash })?.ToString() ?? string.Empty) : string.Empty;
            if (hashEquipName == "Hammer" || hashEquipName == "Fishing")
                return;

            if (!IsGrabHeld(left: true) || !IsGrabHeld(left: false))
                return;

            Transform leftHand = _wwGetLeftHandMethod?.Invoke(__instance, null) as Transform;
            Transform rightHand = _wwGetRightHandMethod?.Invoke(__instance, null) as Transform;
            if (leftHand == null || rightHand == null)
                return;

            Vector3 leftCenter = leftHand.position - leftHand.forward * 0.08f;
            Vector3 rightCenter = rightHand.position - rightHand.forward * 0.08f;
            Vector3 rightToLeft = leftCenter - rightCenter;
            Vector3 weaponPointing = _wwGetPointingDirMethod != null ? (Vector3)_wwGetPointingDirMethod.Invoke(__instance, null) : Vector3.forward;
            float weaponLen = _wwWeaponLengthProp != null ? (float)_wwWeaponLengthProp.GetValue(__instance) : 1.0f;

            float maxReach = Mathf.Max(weaponLen * 0.75f, VRTwoHandedCombatFixPlugin.TwoHandedEntryMaxReachMeters.Value);
            if (Vector3.Project(rightToLeft, weaponPointing).magnitude > maxReach)
                return;

            string equipName = GetEquipTypeName(__instance);
            if (equipName == "Crossbow" || offHandName == "Crossbow")
            {
                bool rightMain = _vrRightDominantProp != null ? (bool)_vrRightDominantProp.GetValue(null) : true;
                __result = rightMain ? 1 : 2; // RightHandBehind=1, LeftHandBehind=2
                return;
            }

            float maxAngle = Mathf.Clamp(VRTwoHandedCombatFixPlugin.TwoHandedEntryMaxAngleDeg.Value, 60f, 89f);
            float angle = Vector3.Angle(rightToLeft, weaponPointing);
            if (angle <= maxAngle)
                __result = 1; // RightHandBehind
            else if (angle >= 180f - maxAngle)
                __result = 2; // LeftHandBehind
        }

        private static void WeaponWieldRenderPostfix(object __instance)
        {
            if (__instance is not MonoBehaviour mb || mb == null)
                return;

            bool isLocal = _wwIsLocalField != null && (bool)_wwIsLocalField.GetValue(__instance);
            if (!isLocal)
                return;

            string equipName = GetEquipTypeName(__instance);
            int twoHandedState = _wwTwoHandedStateProp != null ? Convert.ToInt32(_wwTwoHandedStateProp.GetValue(__instance)) : 0;

            bool isCrossbow = equipName == "Crossbow";
            if (isCrossbow && !VRTwoHandedCombatFixPlugin.CrossbowStabilizationEnabled.Value)
                return;
            if (!isCrossbow && !VRTwoHandedCombatFixPlugin.SwingInertiaEnabled.Value)
                return;

            float heft = Mathf.Clamp(VRTwoHandedCombatFixPlugin.HeftScale.Value, 0f, 2.5f);
            if (!isCrossbow && heft <= 0.01f)
                return;

            Transform tf = mb.transform;
            SmoothedPoseState state = PoseStates.GetOrCreateValue(__instance);
            float now = Time.unscaledTime;
            if (!state.Initialized || now - state.LastTime > 0.25f || Vector3.Distance(state.Pos, tf.position) > 1.0f)
            {
                state.Initialized = true;
                state.Pos = tf.position;
                state.Rot = tf.rotation;
                state.LastTime = now;
                return;
            }

            float dt = Mathf.Clamp(now - state.LastTime, 0.0005f, 0.05f);
            state.LastTime = now;

            if (isCrossbow)
            {
                if (twoHandedState == 0)
                {
                    state.Pos = tf.position;
                    state.Rot = tf.rotation;
                    return;
                }
                float cbStiff = Mathf.Clamp(VRTwoHandedCombatFixPlugin.CrossbowAimSmoothing.Value, 12f, 80f);
                float cbAlpha = 1f - Mathf.Exp(-cbStiff * dt);
                state.Pos = Vector3.Lerp(state.Pos, tf.position, Mathf.Clamp01(cbAlpha * 1.4f));
                state.Rot = Quaternion.Slerp(state.Rot, tf.rotation, cbAlpha);
                tf.SetPositionAndRotation(state.Pos, state.Rot);
                return;
            }

            // Saints & Sinners style physical follow with LESS heft:
            // Two-handed weapons get mild blade/haft inertia; 1H stays very crisp.
            bool heavyTwoHand = twoHandedState != 0 || IsTwoHandedGripCandidate(equipName);
            float posStiff = (heavyTwoHand ? 36f : 52f) / Mathf.Max(0.35f, heft);
            float rotStiff = (heavyTwoHand ? 25f : 42f) / Mathf.Max(0.35f, heft);

            state.Pos = Vector3.Lerp(state.Pos, tf.position, 1f - Mathf.Exp(-posStiff * dt));
            state.Rot = Quaternion.Slerp(state.Rot, tf.rotation, 1f - Mathf.Exp(-rotStiff * dt));
            tf.SetPositionAndRotation(state.Pos, state.Rot);
        }

        private static void WeaponHasMomentumPostfix(object __instance, ref bool __result, ref bool isStab, ref bool isBackSlash, ref float speed)
        {
            if (!VRTwoHandedCombatFixPlugin.SwingInertiaEnabled.Value || __instance == null)
                return;

            object ww = _wcWeaponWieldField?.GetValue(__instance);
            int twoHandedState = ww != null && _wwTwoHandedStateProp != null ? Convert.ToInt32(_wwTwoHandedStateProp.GetValue(ww)) : 0;

            // Add modest angular tip contribution for two-handed arcs so sweeping 2H swords/axes register naturally
            if (twoHandedState != 0 && _vrLeftPhysProp != null && _vrRightPhysProp != null && _physGetVelMethod != null && _physGetAngVelMethod != null)
            {
                object leftPhys = _vrLeftPhysProp.GetValue(null);
                object rightPhys = _vrRightPhysProp.GetValue(null);
                Vector3 fwd = _lwwWeaponForwardField != null ? ((Vector3)_lwwWeaponForwardField.GetValue(null)).normalized : Vector3.forward;
                if (leftPhys != null && rightPhys != null)
                {
                    Vector3 lv = (Vector3)_physGetVelMethod.Invoke(leftPhys, null);
                    Vector3 rv = (Vector3)_physGetVelMethod.Invoke(rightPhys, null);
                    Vector3 la = (Vector3)_physGetAngVelMethod.Invoke(leftPhys, null);
                    Vector3 ra = (Vector3)_physGetAngVelMethod.Invoke(rightPhys, null);
                    Vector3 tipOffset = fwd * 0.22f;
                    float arcSpeed = Mathf.Max(
                        (lv + Vector3.Cross(la, tipOffset)).magnitude,
                        (rv + Vector3.Cross(ra, tipOffset)).magnitude);
                    if (arcSpeed > speed)
                        speed = arcSpeed;
                }
            }

            // Rolling peak momentum buffer (~0.10s) so smooth S&S arcs don't drop right before contact
            SwingArcState arc = SwingArcStates.GetOrCreateValue(__instance);
            float now = Time.unscaledTime;
            float bufWindow = Mathf.Clamp(VRTwoHandedCombatFixPlugin.ArcMomentumBufferSeconds.Value, 0f, 0.25f);
            if (speed >= arc.PeakSpeed || now > arc.PeakExpiresAt)
            {
                arc.PeakSpeed = speed;
                arc.PeakExpiresAt = now + bufWindow;
            }
            else
            {
                speed = Mathf.Max(speed, arc.PeakSpeed * 0.92f);
            }

            if (!__result && !isStab && _cfgSwingSpeedReq != null)
            {
                float req = (float)_cfgSwingSpeedReq.Invoke(null, null);
                if (twoHandedState != 0)
                    req *= Mathf.Clamp(VRTwoHandedCombatFixPlugin.TwoHandedSwingThresholdScale.Value, 0.4f, 1.5f);
                if (speed > req)
                    __result = true;
            }
        }

        private static void WeaponGetMinSpeedPostfix(object __instance, ref float __result)
        {
            if (!VRTwoHandedCombatFixPlugin.SwingInertiaEnabled.Value || __instance == null)
                return;

            object ww = _wcWeaponWieldField?.GetValue(__instance);
            int twoHandedState = ww != null && _wwTwoHandedStateProp != null ? Convert.ToInt32(_wwTwoHandedStateProp.GetValue(ww)) : 0;
            if (twoHandedState != 0)
            {
                __result *= Mathf.Clamp(VRTwoHandedCombatFixPlugin.TwoHandedSwingThresholdScale.Value, 0.4f, 1.5f);
            }
            else if (_wcItemField?.GetValue(__instance) is ItemDrop.ItemData item &&
                     item.m_shared != null &&
                     item.m_shared.m_itemType == ItemDrop.ItemData.ItemType.TwoHandedWeapon)
            {
                __result *= 0.85f;
            }
        }

        private static void FistHasMomentumPostfix(object __instance, ref bool __result, ref float speed, ref bool isJab)
        {
            if (!VRTwoHandedCombatFixPlugin.FistsFixEnabled.Value || __instance == null)
                return;

            object handGesture = _fcHandGestureField?.GetValue(__instance);
            bool isFree = handGesture != null && _hgIsHandFreeMethod != null && (bool)_hgIsHandFreeMethod.Invoke(handGesture, null);
            object phys = _fcPhysicsEstProp?.GetValue(__instance);
            if (phys == null || _physGetVelMethod == null)
                return;

            if (isFree)
            {
                Vector3 handVel = (Vector3)_physGetVelMethod.Invoke(phys, null);
                speed = handVel.magnitude;
                float minSpeed = Mathf.Clamp(VRTwoHandedCombatFixPlugin.FistMinPunchSpeed.Value, 0.5f, 3.5f);
                if (speed >= minSpeed)
                {
                    bool isRight = _fcIsRightHandField != null && (bool)_fcIsRightHandField.GetValue(__instance);
                    Component handComp = (isRight ? _vrRightHandProp?.GetValue(null) : _vrLeftHandProp?.GetValue(null)) as Component;
                    if (handComp != null)
                    {
                        float maxAngle = Mathf.Clamp(VRTwoHandedCombatFixPlugin.FistMaxJabAngleDeg.Value, 25f, 120f);
                        float punchAngle = Vector3.Angle(handComp.transform.forward - handComp.transform.up, handVel);
                        if (punchAngle < maxAngle || speed >= minSpeed * 1.25f)
                            isJab = true;
                    }
                    else
                    {
                        isJab = true;
                    }
                    __result = true;
                }
                return;
            }

            if (!__result && _fcHasDualWieldMethod != null && (bool)_fcHasDualWieldMethod.Invoke(null, null) && _cfgSwingSpeedReq != null)
            {
                float req = (float)_cfgSwingSpeedReq.Invoke(null, null) * Mathf.Clamp(VRTwoHandedCombatFixPlugin.DualWieldSwingScale.Value, 0.35f, 1.5f);
                if (speed >= req)
                    __result = true;
            }
        }
    }
}
