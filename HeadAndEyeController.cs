using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace KKS_TrueFirstPerson
{
    public sealed class HeadAndEyeController
    {
        private ChaControl _activeChara;
        private HeadHideMode _appliedMode = HeadHideMode.None;
        private bool _hasSavedVisibleHead;
        private bool _savedVisibleHeadAlways = true;
        private readonly Dictionary<Renderer, ShadowCastingMode> _savedShadowModes = new Dictionary<Renderer, ShadowCastingMode>();
        private GameObject _povEyeAnchor;

        public Transform PovEyeAnchor
        {
            get
            {
                EnsureEyeAnchor();
                return _povEyeAnchor.transform;
            }
        }

        private void EnsureEyeAnchor()
        {
            if (_povEyeAnchor == null)
            {
                _povEyeAnchor = new GameObject("KKS_TFP_EyeAnchor");
                Object.DontDestroyOnLoad(_povEyeAnchor);
            }
        }

        public void UpdateEyeAnchor(Vector3 position, Quaternion rotation)
        {
            EnsureEyeAnchor();
            _povEyeAnchor.transform.SetPositionAndRotation(position, rotation);
        }

        public void DestroyAnchor()
        {
            if (_povEyeAnchor != null)
            {
                Object.Destroy(_povEyeAnchor);
                _povEyeAnchor = null;
            }
        }

        public static Transform GetHeadBone(ChaControl chara)
        {
            if (chara == null) return null;

            var neckCtrl = chara.neckLookCtrl;
            if (neckCtrl != null && neckCtrl.neckLookScript != null)
            {
                var bones = neckCtrl.neckLookScript.aBones;
                if (bones != null && bones.Length > 0)
                {
                    for (int i = bones.Length - 1; i >= 0; i--)
                    {
                        if (bones[i] != null && bones[i].neckBone != null)
                            return bones[i].neckBone;
                    }
                }
            }

            if (chara.objHeadBone != null)
                return chara.objHeadBone.transform;

            return null;
        }

        public static bool TryGetRawEyeMidpoint(ChaControl chara, out Vector3 worldPos, out Transform headBone)
        {
            worldPos = Vector3.zero;
            headBone = GetHeadBone(chara);
            if (chara == null || headBone == null) return false;

            // Primary: eyeLookCtrl.eyeLookScript.eyeObjs[0, 1]
            var eyeCtrl = chara.eyeLookCtrl;
            if (eyeCtrl != null && eyeCtrl.eyeLookScript != null && eyeCtrl.eyeLookScript.eyeObjs != null)
            {
                var eyes = eyeCtrl.eyeLookScript.eyeObjs;
                if (eyes.Length >= 2 &&
                    eyes[0] != null && eyes[0].eyeTransform != null &&
                    eyes[1] != null && eyes[1].eyeTransform != null)
                {
                    worldPos = 0.5f * (eyes[0].eyeTransform.position + eyes[1].eyeTransform.position);
                    return true;
                }
            }

            // Fallback 1: Reference eye objects ObjEyeL / ObjEyeR
            var objEyeL = chara.GetReferenceInfo(ChaReference.RefObjKey.ObjEyeL);
            var objEyeR = chara.GetReferenceInfo(ChaReference.RefObjKey.ObjEyeR);
            if (objEyeL != null && objEyeR != null)
            {
                Vector3 posL = GetObjectCenter(objEyeL);
                Vector3 posR = GetObjectCenter(objEyeR);
                worldPos = 0.5f * (posL + posR);
                return true;
            }

            // Fallback 2: Offset relative to head bone
            worldPos = headBone.position + headBone.TransformVector(new Vector3(0f, 0.08f, 0.06f));
            return true;
        }

        private static Vector3 GetObjectCenter(GameObject obj)
        {
            var r = obj.GetComponent<Renderer>();
            if (r != null) return r.bounds.center;
            return obj.transform.position;
        }

        public static Vector3 ApplyEyeOffsets(Vector3 rawEyePos, Quaternion basisRot, PluginConfig cfg)
        {
            Vector3 right = basisRot * Vector3.right;
            Vector3 up = basisRot * Vector3.up;
            Vector3 forward = basisRot * Vector3.forward;
            return rawEyePos
                   + right * cfg.EyeOffsetRight.Value
                   + up * cfg.EyeOffsetUp.Value
                   + forward * cfg.EyeOffsetForward.Value;
        }

        public void ApplyHeadHiding(ChaControl chara, HeadHideMode mode)
        {
            if (chara == null)
            {
                Restore();
                return;
            }

            if (_activeChara != chara || _appliedMode != mode)
            {
                Restore();
            }

            _activeChara = chara;
            _appliedMode = mode;

            if (mode == HeadHideMode.None)
                return;

            if (mode == HeadHideMode.DisableHead)
            {
                if (chara.fileStatus != null)
                {
                    if (!_hasSavedVisibleHead)
                    {
                        _savedVisibleHeadAlways = chara.fileStatus.visibleHeadAlways;
                        _hasSavedVisibleHead = true;
                    }
                    chara.fileStatus.visibleHeadAlways = false;
                }
                return;
            }

            // HeadHideMode.ShadowsOnly: preserve shadows & full body below neck
            ApplyShadowsOnly(chara);
        }

        public void RefreshHeadHiding(HeadHideMode mode)
        {
            if (_activeChara == null) return;

            if (_appliedMode != mode)
            {
                ApplyHeadHiding(_activeChara, mode);
                return;
            }

            if (mode == HeadHideMode.ShadowsOnly)
            {
                ApplyShadowsOnly(_activeChara);
            }
            else if (mode == HeadHideMode.DisableHead && _activeChara.fileStatus != null)
            {
                _activeChara.fileStatus.visibleHeadAlways = false;
            }
        }

        private void ApplyShadowsOnly(ChaControl chara)
        {
            if (chara.objHead != null)
            {
                HideRenderersShadowsOnly(chara.objHead);
            }

            if (chara.objHair != null)
            {
                for (int i = 0; i < chara.objHair.Length; i++)
                {
                    var hair = chara.objHair[i];
                    if (hair != null)
                        HideRenderersShadowsOnly(hair);
                }
            }

            Transform headBoneRoot = chara.objHeadBone != null ? chara.objHeadBone.transform : GetHeadBone(chara);
            Transform neckHeadBone = GetHeadBone(chara);

            if (chara.objAccessory != null && (headBoneRoot != null || neckHeadBone != null))
            {
                for (int i = 0; i < chara.objAccessory.Length; i++)
                {
                    var acc = chara.objAccessory[i];
                    if (acc == null) continue;

                    Transform t = acc.transform;
                    bool isHeadAccessory = (headBoneRoot != null && t.IsChildOf(headBoneRoot))
                                           || (neckHeadBone != null && t.IsChildOf(neckHeadBone));
                    if (isHeadAccessory)
                    {
                        HideRenderersShadowsOnly(acc);
                    }
                }
            }
        }

        private void HideRenderersShadowsOnly(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;

                if (!_savedShadowModes.ContainsKey(r))
                {
                    _savedShadowModes[r] = r.shadowCastingMode;
                }

                if (r.shadowCastingMode != ShadowCastingMode.ShadowsOnly)
                {
                    r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                }
            }
        }

        public void Restore()
        {
            if (_savedShadowModes.Count > 0)
            {
                foreach (var kvp in _savedShadowModes)
                {
                    if (kvp.Key != null)
                    {
                        kvp.Key.shadowCastingMode = kvp.Value;
                    }
                }
                _savedShadowModes.Clear();
            }

            if (_hasSavedVisibleHead && _activeChara != null && _activeChara.fileStatus != null)
            {
                _activeChara.fileStatus.visibleHeadAlways = _savedVisibleHeadAlways;
            }

            _hasSavedVisibleHead = false;
            _appliedMode = HeadHideMode.None;
            _activeChara = null;
        }
    }
}
