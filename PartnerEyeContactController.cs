using UnityEngine;

namespace KKS_TrueFirstPerson
{
    public static class PartnerEyeContactController
    {
        public static bool ShouldLookAtPov(Transform partnerHead, Vector3 povEyePos, PluginConfig cfg)
        {
            if (partnerHead == null || cfg == null) return false;

            Vector3 diff = povEyePos - partnerHead.position;
            float dist = diff.magnitude;
            if (dist <= 0.05f || dist > cfg.MaxEyeContactDistance.Value)
                return false;

            Vector3 toPov = diff / dist;
            float angle = Vector3.Angle(partnerHead.forward, toPov);
            return angle <= cfg.MaxEyeContactAngle.Value;
        }
    }
}
