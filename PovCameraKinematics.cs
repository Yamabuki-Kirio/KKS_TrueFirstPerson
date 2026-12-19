using UnityEngine;

namespace KKS_TrueFirstPerson
{
    public sealed class PovCameraKinematics
    {
        private bool _initialized;
        private Vector3 _smoothedPos;
        private Quaternion _lowPassRot = Quaternion.identity;
        private Quaternion _smoothedRot = Quaternion.identity;

        public float UserYaw { get; set; }
        public float UserPitch { get; set; }
        public float CurrentFov { get; set; }

        public bool HasCapturedAnimHeadRot { get; set; }
        public Quaternion CapturedAnimHeadRot { get; set; } = Quaternion.identity;

        public void Reset(float defaultFov, bool resetUserLook = true)
        {
            _initialized = false;
            HasCapturedAnimHeadRot = false;
            CurrentFov = defaultFov;
            if (resetUserLook)
            {
                UserYaw = 0f;
                UserPitch = 0f;
            }
        }

        public void ResetSmoothingOnly()
        {
            _initialized = false;
        }

        public void ClampUserLook(PluginConfig cfg)
        {
            float maxYaw = cfg.MaxYawAngle.Value;
            float maxUp = cfg.MaxPitchUp.Value;
            float maxDown = cfg.MaxPitchDown.Value;
            UserYaw = Mathf.Clamp(UserYaw, -maxYaw, maxYaw);
            // Unity Euler X: negative X looks UP, positive X looks DOWN
            UserPitch = Mathf.Clamp(UserPitch, -maxUp, maxDown);
        }

        public static Quaternion LevelHorizon(Quaternion rawRot)
        {
            Vector3 fwd = rawRot * Vector3.forward;
            if (fwd.sqrMagnitude < 0.0001f)
                return Quaternion.identity;
            fwd.Normalize();

            float absDot = Mathf.Abs(Vector3.Dot(fwd, Vector3.up));
            Vector3 refUp = Vector3.up;

            // Smoothly blend refUp toward the head's own up vector when looking nearly straight up/down
            // (e.g., lying flat on back in H-scene) to prevent 180-degree gimbal flips.
            if (absDot > 0.90f)
            {
                Vector3 rawUp = rawRot * Vector3.up;
                float t = Mathf.InverseLerp(0.90f, 0.99f, absDot);
                refUp = Vector3.Slerp(Vector3.up, rawUp, t);
                if (refUp.sqrMagnitude < 0.0001f)
                    refUp = rawUp;
                else
                    refUp.Normalize();
            }

            return Quaternion.LookRotation(fwd, refUp);
        }

        public void UpdateKinematics(
            Vector3 rawEyePos,
            Quaternion rawAnimHeadRot,
            float dt,
            PluginConfig cfg,
            out Vector3 outPos,
            out Quaternion outRot)
        {
            dt = Mathf.Clamp(dt, 0.0001f, 0.1f);

            Quaternion leveledRot = LevelHorizon(rawAnimHeadRot);
            Quaternion rollFilteredRot = Quaternion.Slerp(leveledRot, rawAnimHeadRot, cfg.RollKeepRatio.Value);

            if (!_initialized || Vector3.Distance(_smoothedPos, rawEyePos) > 0.5f)
            {
                _smoothedPos = rawEyePos;
                _lowPassRot = leveledRot;
                _smoothedRot = rollFilteredRot;
                _initialized = true;
            }
            else
            {
                // Position smoothing
                float posSmooth = cfg.PositionSmoothing.Value;
                if (posSmooth <= 0.001f)
                {
                    _smoothedPos = rawEyePos;
                }
                else
                {
                    float posSpeed = Mathf.Lerp(45f, 5f, posSmooth);
                    float alphaPos = 1f - Mathf.Exp(-posSpeed * dt);
                    _smoothedPos = Vector3.Lerp(_smoothedPos, rawEyePos, alphaPos);
                }

                // Low-pass average gaze direction (removes rhythmic nodding/sway while tracking large body turns)
                float alphaLow = 1f - Mathf.Exp(-1.8f * dt);
                _lowPassRot = Quaternion.Slerp(_lowPassRot, leveledRot, alphaLow);

                // Blend steady average direction with animation head sway
                Quaternion targetHeadRot = Quaternion.Slerp(_lowPassRot, rollFilteredRot, cfg.AnimationSway.Value);

                // Rotation smoothing
                float rotSmooth = cfg.RotationSmoothing.Value;
                if (rotSmooth <= 0.001f)
                {
                    _smoothedRot = targetHeadRot;
                }
                else
                {
                    float rotSpeed = Mathf.Lerp(45f, 5f, rotSmooth);
                    float alphaRot = 1f - Mathf.Exp(-rotSpeed * dt);
                    _smoothedRot = Quaternion.Slerp(_smoothedRot, targetHeadRot, alphaRot);
                }
            }

            ClampUserLook(cfg);
            Quaternion userRot = Quaternion.Euler(UserPitch, UserYaw, 0f);
            outRot = _smoothedRot * userRot;

            // Eliminate compound yaw+pitch Dutch tilt when horizon leveling is active
            if (cfg.RollKeepRatio.Value < 0.05f)
            {
                outRot = LevelHorizon(outRot);
            }

            outPos = _smoothedPos;
        }
    }
}
