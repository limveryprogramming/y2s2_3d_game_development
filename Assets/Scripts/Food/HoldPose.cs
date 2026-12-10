using UnityEngine;

[DisallowMultipleComponent]
public class HoldPose : MonoBehaviour
{
    public Vector3 localPosition = Vector3.zero;
    public Vector3 localEulerAngles = Vector3.zero;

    public Quaternion LocalRotation => Quaternion.Euler(localEulerAngles);

    public static void GetTargetPose(GameObject item, out Vector3 localPos, out Quaternion localRot)
    {
        if (item != null && item.TryGetComponent(out HoldPose pose))
        {
            localPos = pose.localPosition;
            localRot = pose.LocalRotation;
            return;
        }

        localPos = Vector3.zero;
        localRot = Quaternion.identity;
    }
}
