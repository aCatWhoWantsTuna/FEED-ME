using System;
using UnityEngine;

[ExecuteAlways]
public class SliderTrack : MonoBehaviour, ILevelObstacleConfigurable
{
    [Header("-- point & trackline --")]
    public Transform pointA;
    public Transform pointB;
    public SpriteRenderer trackLine;

    [Header("-- carriage & arrow handle --")]
    public Transform carriage;
    public Transform arrowHandle;

    [Tooltip("Initial position of carriage along track (0 = PointA, 1 = PointB).")]
    [Range(0f, 1f)]
    public float startProgress = 0.5f;

    public float arrowAngleOffset = 0f;

    [Serializable]
    private class SliderTrackSaveData
    {
        public Vector3 pointALocalPosition;
        public Vector3 pointBLocalPosition;
        public bool hasPayloadTransform;
        public string payloadChildName;
        public Vector3 payloadLocalPosition;
        public Vector3 payloadLocalEulerAngles;
        public Vector3 payloadLocalScale = Vector3.one;
    }

    void Start()
    {
        ApplyCarriageStartPosition();
        UpdateTrackVisuals();
    }

    void Update()
    {
        UpdateTrackVisuals();
    }

    public void ApplyCarriageStartPosition()
    {
        if (pointA == null || pointB == null || carriage == null) return;
        carriage.position = Vector3.Lerp(pointA.position, pointB.position, startProgress);
    }

    public void UpdateTrackVisuals()
    {
        if (pointA == null || pointB == null) return;

        Vector3 posA = pointA.position;
        Vector3 posB = pointB.position;
        Vector3 diff = posB - posA;
        float distance = diff.magnitude;

        if (distance < 0.001f) return;

        // Angle of PointA -> PointB (right = 0 deg)
        float angle = Mathf.Atan2(diff.y, diff.x) * Mathf.Rad2Deg;

        // Refresh track line transform and tiled width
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

    private Transform FindPayloadChild()
    {
        if (carriage == null) return null;

        for (int i = 0; i < carriage.childCount; i++)
        {
            Transform child = carriage.GetChild(i);
            if (child != null && child != arrowHandle)
            {
                return child;
            }
        }
        return null;
    }

    public string ExportObstacleData()
    {
        SliderTrackSaveData data = new SliderTrackSaveData();
        if (pointA != null) data.pointALocalPosition = pointA.localPosition;
        if (pointB != null) data.pointBLocalPosition = pointB.localPosition;

        Transform payload = FindPayloadChild();
        if (payload != null)
        {
            data.hasPayloadTransform = true;
            data.payloadChildName = payload.name;
            data.payloadLocalPosition = payload.localPosition;
            data.payloadLocalEulerAngles = payload.localEulerAngles;
            data.payloadLocalScale = payload.localScale;
        }

        return JsonUtility.ToJson(data);
    }

    public void ImportObstacleData(string jsonData)
    {
        if (string.IsNullOrEmpty(jsonData)) return;

        SliderTrackSaveData data = JsonUtility.FromJson<SliderTrackSaveData>(jsonData);
        if (data == null) return;

        if (pointA != null) pointA.localPosition = data.pointALocalPosition;
        if (pointB != null) pointB.localPosition = data.pointBLocalPosition;

        if (data.hasPayloadTransform && carriage != null)
        {
            Transform payload = !string.IsNullOrEmpty(data.payloadChildName)
                ? carriage.Find(data.payloadChildName)
                : null;
            if (payload == null) payload = FindPayloadChild();

            if (payload != null)
            {
                payload.localPosition = data.payloadLocalPosition;
                payload.localEulerAngles = data.payloadLocalEulerAngles;
                payload.localScale = data.payloadLocalScale;
            }
        }

        ApplyCarriageStartPosition();
        UpdateTrackVisuals();
    }
}