using System.Collections.Generic;
using UnityEngine;
using UnityStandardAssets.ImageEffects;

namespace KKS_TrueFirstPerson
{
    public sealed class AutoDofController
    {
        private struct DofBackup
        {
            public bool Valid;
            public bool Enabled;
            public Transform FocalTransform;
            public float FocalLength;
            public float FocalSize;
            public float Aperture;
            public float MaxBlurSize;
            public bool NearBlur;
        }

        private DepthOfField _dof;
        private DofBackup _backup;
        private float _currentFocusDist = 1.5f;

        public void OnEnterPov(Camera cam, PluginConfig cfg)
        {
            OnExitPov();

            if (cam == null) return;
            _dof = cam.GetComponent<DepthOfField>();
            if (_dof == null) return;

            _backup = new DofBackup
            {
                Valid = true,
                Enabled = _dof.enabled,
                FocalTransform = _dof.focalTransform,
                FocalLength = _dof.focalLength,
                FocalSize = _dof.focalSize,
                Aperture = _dof.aperture,
                MaxBlurSize = _dof.maxBlurSize,
                NearBlur = _dof.nearBlur
            };

            _currentFocusDist = Mathf.Clamp(_backup.FocalLength, cfg.DofMinDistance.Value, cfg.DofMaxDistance.Value);

            if (cfg.EnableAutoDof.Value)
            {
                _dof.enabled = true;
                _dof.focalTransform = null;
            }
            else
            {
                _dof.enabled = false;
            }
        }

        public void UpdateAutoDof(
            Camera cam,
            ChaControl activePovChara,
            IList<ChaControl> allSceneCharas,
            PluginConfig cfg,
            float dt)
        {
            if (_dof == null || !_backup.Valid || cam == null) return;

            if (!cfg.EnableAutoDof.Value)
            {
                if (_dof.enabled) _dof.enabled = false;
                return;
            }

            if (!_dof.enabled) _dof.enabled = true;

            dt = Mathf.Clamp(dt, 0.0001f, 0.1f);
            float minDist = cfg.DofMinDistance.Value;
            float maxDist = cfg.DofMaxDistance.Value;
            Vector3 camPos = cam.transform.position;
            Vector3 camFwd = cam.transform.forward;
            Transform selfRoot = (activePovChara != null && activePovChara.objRoot != null)
                ? activePovChara.objRoot.transform
                : null;

            float bestDist = float.MaxValue;

            // 1. Physics SphereCast ignoring active POV character's own colliders
            var hits = Physics.SphereCastAll(camPos, 0.025f, camFwd, maxDist, ~0, QueryTriggerInteraction.Collide);
            if (hits != null)
            {
                for (int i = 0; i < hits.Length; i++)
                {
                    var hit = hits[i];
                    if (hit.collider == null) continue;
                    if (hit.distance < minDist || hit.distance >= bestDist) continue;
                    if (selfRoot != null && hit.collider.transform.IsChildOf(selfRoot)) continue;
                    bestDist = hit.distance;
                }
            }

            // 2. Character bone focus assist (covers H-scene / Studio rigs without colliders)
            if (allSceneCharas != null)
            {
                float bestEyeDist = float.MaxValue;
                float bestBodyDist = float.MaxValue;

                for (int i = 0; i < allSceneCharas.Count; i++)
                {
                    var c = allSceneCharas[i];
                    if (c == null || c == activePovChara || !c.visibleAll) continue;

                    // Prefer eye/head within 8 degrees
                    Vector3 eyePos;
                    Transform headBone;
                    if (HeadAndEyeController.TryGetRawEyeMidpoint(c, out eyePos, out headBone))
                    {
                        float d = CheckCandidate(camPos, camFwd, eyePos, 8f, minDist, maxDist);
                        if (d < bestEyeDist) bestEyeDist = d;
                    }

                    // Bust / torso / waist within 12 degrees
                    var bustObj = c.GetReferenceInfo(ChaReference.RefObjKey.BUSTUP_TARGET)
                                  ?? c.GetReferenceInfo(ChaReference.RefObjKey.a_n_bust);
                    if (bustObj != null)
                    {
                        float d = CheckCandidate(camPos, camFwd, bustObj.transform.position, 12f, minDist, maxDist);
                        if (d < bestBodyDist) bestBodyDist = d;
                    }

                    var waistObj = c.GetReferenceInfo(ChaReference.RefObjKey.a_n_waist);
                    if (waistObj != null)
                    {
                        float d = CheckCandidate(camPos, camFwd, waistObj.transform.position, 12f, minDist, maxDist);
                        if (d < bestBodyDist) bestBodyDist = d;
                    }
                }

                float boneDist = bestEyeDist < float.MaxValue ? bestEyeDist : bestBodyDist;
                if (boneDist < bestDist)
                {
                    bestDist = boneDist;
                }
            }

            float targetDist = bestDist < float.MaxValue
                ? Mathf.Clamp(bestDist, minDist, maxDist)
                : Mathf.Clamp(1.5f, minDist, maxDist);

            float alpha = 1f - Mathf.Exp(-cfg.DofFocusSpeed.Value * dt);
            _currentFocusDist = Mathf.Lerp(_currentFocusDist, targetDist, alpha);

            _dof.focalTransform = null;
            _dof.focalLength = _currentFocusDist;
            _dof.aperture = cfg.DofAperture.Value;
            _dof.focalSize = cfg.DofFocalSize.Value;
            _dof.maxBlurSize = cfg.DofMaxBlurSize.Value;
        }

        private static float CheckCandidate(
            Vector3 camPos,
            Vector3 camFwd,
            Vector3 targetPos,
            float maxAngle,
            float minDist,
            float maxDist)
        {
            Vector3 diff = targetPos - camPos;
            float dist = diff.magnitude;
            if (dist < minDist || dist > maxDist) return float.MaxValue;

            float angle = Vector3.Angle(camFwd, diff / dist);
            return angle <= maxAngle ? dist : float.MaxValue;
        }

        public void OnExitPov()
        {
            if (_dof != null && _backup.Valid)
            {
                _dof.enabled = _backup.Enabled;
                _dof.focalTransform = _backup.FocalTransform;
                _dof.focalLength = _backup.FocalLength;
                _dof.focalSize = _backup.FocalSize;
                _dof.aperture = _backup.Aperture;
                _dof.maxBlurSize = _backup.MaxBlurSize;
                _dof.nearBlur = _backup.NearBlur;
            }

            _dof = null;
            _backup.Valid = false;
        }
    }
}
