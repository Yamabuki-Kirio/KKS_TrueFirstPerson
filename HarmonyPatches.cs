using System;
using HarmonyLib;
using UnityEngine;

namespace KKS_TrueFirstPerson
{
    internal static class HarmonyPatches
    {
        private static bool _loggedNeckError;
        private static bool _loggedEyeError;
        private static bool _loggedPoseError;

        public struct LookSwapState
        {
            public bool Swapped;
            public Transform OrigTarget;
            public int OrigPtnNo;
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(NeckLookControllerVer2), "LateUpdate")]
        private static bool NeckLookLateUpdatePrefix(NeckLookControllerVer2 __instance, out LookSwapState __state)
        {
            __state = default(LookSwapState);
            try
            {
                var plugin = TrueFirstPersonPlugin.Instance;
                if (plugin == null || !plugin.IsPovActive || plugin.ActiveChara == null)
                    return true;

                // Case A: Active POV character
                if (__instance == plugin.ActiveChara.neckLookCtrl)
                {
                    bool skipOriginal;
                    plugin.CaptureAndOptionallyApplyPovNeck(__instance, out skipOriginal);
                    return !skipOriginal;
                }

                // Case B: Partner character when EyesAndNeck mode is active
                if (plugin.PluginCfg.PartnerEyeContact.Value == PartnerLookMode.EyesAndNeck)
                {
                    Transform partnerHead = GetPartnerNeckHead(__instance);
                    Vector3 povEyePos = plugin.HeadEyeCtrl.PovEyeAnchor.position;
                    if (PartnerEyeContactController.ShouldLookAtPov(partnerHead, povEyePos, plugin.PluginCfg))
                    {
                        __state.Swapped = true;
                        __state.OrigTarget = __instance.target;
                        __state.OrigPtnNo = __instance.ptnNo;

                        __instance.target = plugin.HeadEyeCtrl.PovEyeAnchor;
                        __instance.ptnNo = (int)NECK_LOOK_TYPE_VER2.TARGET;
                    }
                }
            }
            catch (Exception ex)
            {
                if (!_loggedNeckError)
                {
                    _loggedNeckError = true;
                    TrueFirstPersonPlugin.Log?.LogError($"NeckLookLateUpdatePrefix error: {ex}");
                }
            }
            return true;
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(NeckLookControllerVer2), "LateUpdate")]
        private static void NeckLookLateUpdatePostfix(NeckLookControllerVer2 __instance, LookSwapState __state)
        {
            if (!__state.Swapped || __instance == null) return;
            try
            {
                __instance.target = __state.OrigTarget;
                __instance.ptnNo = __state.OrigPtnNo;
            }
            catch (Exception ex)
            {
                if (!_loggedNeckError)
                {
                    _loggedNeckError = true;
                    TrueFirstPersonPlugin.Log?.LogError($"NeckLookLateUpdatePostfix error: {ex}");
                }
            }
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(EyeLookController), "LateUpdate")]
        private static void EyeLookLateUpdatePrefix(EyeLookController __instance, out LookSwapState __state)
        {
            __state = default(LookSwapState);
            try
            {
                var plugin = TrueFirstPersonPlugin.Instance;
                if (plugin == null || !plugin.IsPovActive || plugin.ActiveChara == null)
                    return;

                if (plugin.PluginCfg.PartnerEyeContact.Value == PartnerLookMode.Off)
                    return;

                if (__instance == plugin.ActiveChara.eyeLookCtrl)
                    return;

                Transform partnerHead = (__instance.eyeLookScript != null && __instance.eyeLookScript.rootNode != null)
                    ? __instance.eyeLookScript.rootNode
                    : __instance.transform;

                Vector3 povEyePos = plugin.HeadEyeCtrl.PovEyeAnchor.position;
                if (PartnerEyeContactController.ShouldLookAtPov(partnerHead, povEyePos, plugin.PluginCfg))
                {
                    __state.Swapped = true;
                    __state.OrigTarget = __instance.target;
                    __state.OrigPtnNo = __instance.ptnNo;

                    __instance.target = plugin.HeadEyeCtrl.PovEyeAnchor;
                    __instance.ptnNo = (int)EYE_LOOK_TYPE.TARGET;
                }
            }
            catch (Exception ex)
            {
                if (!_loggedEyeError)
                {
                    _loggedEyeError = true;
                    TrueFirstPersonPlugin.Log?.LogError($"EyeLookLateUpdatePrefix error: {ex}");
                }
            }
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(EyeLookController), "LateUpdate")]
        private static void EyeLookLateUpdatePostfix(EyeLookController __instance, LookSwapState __state)
        {
            if (!__state.Swapped || __instance == null) return;
            try
            {
                __instance.target = __state.OrigTarget;
                __instance.ptnNo = __state.OrigPtnNo;
            }
            catch (Exception ex)
            {
                if (!_loggedEyeError)
                {
                    _loggedEyeError = true;
                    TrueFirstPersonPlugin.Log?.LogError($"EyeLookLateUpdatePostfix error: {ex}");
                }
            }
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(HSceneProc), "ChangeAnimator")]
        [HarmonyPatch(typeof(HFlag), "selectAnimationListInfo", MethodType.Setter)]
        private static void OnPoseChangePostfix()
        {
            try
            {
                var plugin = TrueFirstPersonPlugin.Instance;
                if (plugin != null && plugin.IsPovActive)
                {
                    plugin.OnPoseChanged();
                }
            }
            catch (Exception ex)
            {
                if (!_loggedPoseError)
                {
                    _loggedPoseError = true;
                    TrueFirstPersonPlugin.Log?.LogError($"OnPoseChangePostfix error: {ex}");
                }
            }
        }

        private static Transform GetPartnerNeckHead(NeckLookControllerVer2 ctrl)
        {
            if (ctrl == null) return null;
            if (ctrl.neckLookScript != null && ctrl.neckLookScript.aBones != null)
            {
                var bones = ctrl.neckLookScript.aBones;
                for (int i = bones.Length - 1; i >= 0; i--)
                {
                    if (bones[i] != null && bones[i].neckBone != null)
                        return bones[i].neckBone;
                }
            }
            return ctrl.transform;
        }
    }
}
