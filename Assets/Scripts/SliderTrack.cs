using UnityEngine;

[ExecuteAlways]
public class SliderTrack : MonoBehaviour
{
    [Header("-- point & trackline --")]
    public Transform pointA;
    public Transform pointB;
    public SpriteRenderer trackLine;

    [Header("-- carriage & arrow handle --")]
    public Transform carriage;
    public Transform arrowHandle;

    [Tooltip("initial position of arrowhandle(0 = PointA, 1 = PointB)")]
    [Range(0f, 1f)]
    public float startProgress = 0.5f;

    public float arrowAngleOffset = 0f;

    void Update()
    {
        UpdateTrackVisuals();
    }

    public void UpdateTrackVisuals()
    {
        if (pointA == null || pointB == null) return;

        Vector3 posA = pointA.position;
        Vector3 posB = pointB.position;
        Vector3 diff = posB - posA;
        float distance = diff.magnitude;

        if (distance < 0.001f) return;

        // angle of  PointA -> PointB, right: 0 deg
        float angle = Mathf.Atan2(diff.y, diff.x) * Mathf.Rad2Deg;

        //  renew trackline
        if (trackLine != null)
        {
            trackLine.transform.position = (posA + posB) * 0.5f;
            trackLine.transform.rotation = Quaternion.Euler(0f, 0f, angle);
            trackLine.size = new Vector2(distance, trackLine.size.y);
        }
        if (!Application.isPlaying && carriage != null)
        {
            carriage.position = Vector3.Lerp(posA, posB, startProgress);
        }

        if (arrowHandle != null)
        {
            arrowHandle.rotation = Quaternion.Euler(0f, 0f, angle + arrowAngleOffset);
        }
    }
}