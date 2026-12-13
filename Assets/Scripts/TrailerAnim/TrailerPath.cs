using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Editable 2D spline path used by TrailerAnimDirector to automatically draw physics lines
/// with the animated pen cursor while visualizing the exact curve in Scene View.
/// </summary>
public class TrailerPath : MonoBehaviour
{
    [Header("-- Path Points (Local Space) --")]
    [Tooltip("Control points along the path in local space. Drag handles in Scene View to adjust.")]
    public List<Vector2> controlPoints = new List<Vector2>
    {
        new Vector2(5.75f, 0.35f),
        new Vector2(5.05f, -0.75f),
        new Vector2(4.10f, -1.42f),
        new Vector2(2.75f, -1.80f),
        new Vector2(1.35f, -1.98f)
    };

    [Header("-- Curve Sampling --")]
    [Tooltip("If true, interpolates a smooth Catmull-Rom curve through controlPoints; otherwise uses straight segments.")]
    public bool useSmoothCurve = true;

    [Range(2, 32)]
    [Tooltip("Number of sampled segments generated between each consecutive pair of control points.")]
    public int subdivisionsPerSegment = 14;

    [Header("-- Scene View Gizmos --")]
    public Color curveColor = new Color(0.18f, 0.18f, 0.18f, 0.95f);
    public Color controlPointColor = new Color(0.2f, 0.65f, 1f, 0.9f);
    public bool showDirectionArrows = true;

    /// <summary>
    /// Converts a local-space control point to world space.
    /// </summary>
    public Vector2 LocalToWorld(Vector2 localPoint)
    {
        Vector3 world = transform.TransformPoint(new Vector3(localPoint.x, localPoint.y, 0f));
        return new Vector2(world.x, world.y);
    }

    /// <summary>
    /// Converts a world-space point into this path's local space.
    /// </summary>
    public Vector2 WorldToLocal(Vector2 worldPoint)
    {
        Vector3 local = transform.InverseTransformPoint(new Vector3(worldPoint.x, worldPoint.y, 0f));
        return new Vector2(local.x, local.y);
    }

    /// <summary>
    /// Samples the path into an ordered list of world-space points suitable for LineRenderer and EdgeCollider2D.
    /// </summary>
    public List<Vector2> GetSampledWorldPoints()
    {
        if (controlPoints == null || controlPoints.Count == 0)
        {
            return new List<Vector2>();
        }

        List<Vector2> worldControls = new List<Vector2>(controlPoints.Count);
        for (int i = 0; i < controlPoints.Count; i++)
        {
            worldControls.Add(LocalToWorld(controlPoints[i]));
        }

        return SamplePoints(worldControls, useSmoothCurve, subdivisionsPerSegment);
    }

    /// <summary>
    /// Evaluates a smooth Catmull-Rom spline (or polyline) through the given world-space control points.
    /// </summary>
    public static List<Vector2> SamplePoints(IList<Vector2> points, bool smooth, int subdivisions)
    {
        List<Vector2> result = new List<Vector2>();
        if (points == null || points.Count == 0) return result;

        if (points.Count == 1)
        {
            result.Add(points[0]);
            return result;
        }

        if (!smooth || points.Count == 2)
        {
            int steps = Mathf.Max(2, subdivisions);
            for (int i = 0; i < points.Count - 1; i++)
            {
                Vector2 a = points[i];
                Vector2 b = points[i + 1];
                int startStep = (i == 0) ? 0 : 1;
                for (int s = startStep; s <= steps; s++)
                {
                    float t = (float)s / steps;
                    result.Add(Vector2.Lerp(a, b, t));
                }
            }
            return result;
        }

        int sub = Mathf.Max(2, subdivisions);
        int count = points.Count;

        for (int i = 0; i < count - 1; i++)
        {
            Vector2 p0 = (i == 0) ? (points[0] + (points[0] - points[1])) : points[i - 1];
            Vector2 p1 = points[i];
            Vector2 p2 = points[i + 1];
            Vector2 p3 = (i + 2 < count) ? points[i + 2] : (points[count - 1] + (points[count - 1] - points[count - 2]));

            int startStep = (i == 0) ? 0 : 1;
            for (int s = startStep; s <= sub; s++)
            {
                float t = (float)s / sub;
                result.Add(EvaluateCatmullRom(p0, p1, p2, p3, t));
            }
        }

        return result;
    }

    /// <summary>
    /// Computes cumulative arc-length distances along a sampled polyline.
    /// </summary>
    public static float[] ComputeCumulativeLengths(IList<Vector2> sampledPoints)
    {
        if (sampledPoints == null || sampledPoints.Count == 0)
        {
            return new float[0];
        }

        float[] lengths = new float[sampledPoints.Count];
        lengths[0] = 0f;
        for (int i = 1; i < sampledPoints.Count; i++)
        {
            lengths[i] = lengths[i - 1] + Vector2.Distance(sampledPoints[i - 1], sampledPoints[i]);
        }
        return lengths;
    }

    private static Vector2 EvaluateCatmullRom(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
    {
        float t2 = t * t;
        float t3 = t2 * t;
        return 0.5f * (
            (2f * p1) +
            (-p0 + p2) * t +
            (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
            (-p0 + 3f * p1 - 3f * p2 + p3) * t3
        );
    }

    private void OnDrawGizmos()
    {
        List<Vector2> sampled = GetSampledWorldPoints();
        if (sampled.Count < 2) return;

        Gizmos.color = curveColor;
        for (int i = 0; i < sampled.Count - 1; i++)
        {
            Gizmos.DrawLine(sampled[i], sampled[i + 1]);
        }

        // Start marker (green) and end marker (orange-red)
        Gizmos.color = new Color(0.2f, 0.85f, 0.35f, 0.95f);
        Gizmos.DrawSphere(sampled[0], 0.11f);

        Gizmos.color = new Color(0.95f, 0.35f, 0.2f, 0.95f);
        Gizmos.DrawSphere(sampled[sampled.Count - 1], 0.11f);

        // Draw direction chevrons along the curve
        if (showDirectionArrows && sampled.Count >= 4)
        {
            Gizmos.color = new Color(0.95f, 0.55f, 0.15f, 0.9f);
            int stride = Mathf.Max(3, sampled.Count / 5);
            for (int i = stride; i < sampled.Count - 1; i += stride)
            {
                Vector2 dir = (sampled[i] - sampled[i - 1]).normalized;
                if (dir.sqrMagnitude < 0.001f) continue;
                Vector2 perp = new Vector2(-dir.y, dir.x);
                Vector2 tip = sampled[i];
                Gizmos.DrawLine(tip, tip - dir * 0.22f + perp * 0.11f);
                Gizmos.DrawLine(tip, tip - dir * 0.22f - perp * 0.11f);
            }
        }

        // Draw control points
        Gizmos.color = controlPointColor;
        for (int i = 0; i < controlPoints.Count; i++)
        {
            Gizmos.DrawWireSphere(LocalToWorld(controlPoints[i]), 0.09f);
        }
    }
}
