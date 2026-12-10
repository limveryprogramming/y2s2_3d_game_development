using UnityEngine;

/// <summary>
/// Defines the natural grip offset and rotation inside HoldPoint when the player picks up this item,
/// regardless of how the item was rotated in the world before pickup.
/// </summary>
[DisallowMultipleComponent]
public class HoldPose : MonoBehaviour
{
    public Vector3 localPosition = Vector3.zero;
    public Vector3 localEulerAngles = Vector3.zero;

    public Quaternion LocalRotation => Quaternion.Euler(localEulerAngles);

    /// <summary>
    /// Reads HoldPose from item if present, otherwise returns zero offset and identity rotation.
    /// </summary>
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
