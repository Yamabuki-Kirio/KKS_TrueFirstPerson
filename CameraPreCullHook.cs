using UnityEngine;

namespace KKS_TrueFirstPerson
{
    public sealed class CameraPreCullHook : MonoBehaviour
    {
        private void OnPreCull()
        {
            var inst = TrueFirstPersonPlugin.Instance;
            if (inst != null && inst.IsPovActive)
            {
                inst.ApplyCameraTransformNow();
            }
        }
    }
}
