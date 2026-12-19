using System.Collections;
using UnityEngine;

public class PlaceInFrontOfView : MonoBehaviour
{
    [Tooltip("CenterEyeAnchor.")]
    [SerializeField] Transform head;
    [Tooltip("Metres in front of you.")]
    [SerializeField] float distance = 2f;
    [Tooltip("Metres above (+) or below (-) eye height.")]
    [SerializeField] float heightOffset = 0f;

    IEnumerator Start()
    {
        yield return null;
        yield return null;
        if (head == null)
        {
            Debug.LogError("[PlaceInFrontOfView] Head is empty. Drag CenterEyeAnchor into it.", this);
            yield break;
        }

        var forward = head.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
        forward.Normalize();

        transform.SetPositionAndRotation(head.position + forward * distance + Vector3.up * heightOffset,
                                         Quaternion.LookRotation(forward));
    }
}
