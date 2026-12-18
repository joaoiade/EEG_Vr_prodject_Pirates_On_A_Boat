using System.Text;
using UnityEngine;
using UnityEngine.UI;

public class GazeRayDebug : MonoBehaviour
{
    [SerializeField] Transform gazeOrigin;
    [SerializeField] float maxDistance = 10f;
    [Tooltip("Seconds between reports.")]
    [SerializeField] float interval = 1f;

    float nextReport;

    void Update()
    {
        if (gazeOrigin == null || Time.time < nextReport) return;
        nextReport = Time.time + interval;

        var hits = Physics.RaycastAll(gazeOrigin.position, gazeOrigin.forward, maxDistance, ~0, QueryTriggerInteraction.Collide);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        var sb = new StringBuilder("[GazeDebug] ");
        if (hits.Length == 0)
        {
            sb.Append("The ray hits NOTHING on any layer.");
            Debug.Log(sb.ToString(), this);
            return;
        }

        sb.Append($"The ray hits {hits.Length} collider(s), nearest first:");
        for (int i = 0; i < hits.Length; i++)
        {
            var col = hits[i].collider;
            var button = col.GetComponentInParent<Button>();
            sb.Append($"\n  {i + 1}. '{col.name}'  layer '{LayerMask.LayerToName(col.gameObject.layer)}'  {hits[i].distance:0.00} m");
            if (button != null)
                sb.Append($"  -> Button '{button.name}', interactable {button.IsInteractable()}, active {button.isActiveAndEnabled}");
        }
        Debug.Log(sb.ToString(), this);
    }
}
