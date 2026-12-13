using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Manages a single linked pair of portals (Portal A and Portal B) in a level.
/// Enforces that only one portal pair can exist per level, pulls candies into the entry center
/// over 0.1s, immediately restores physics at the exit while scaling back up over 0.1s,
/// and serializes both portal transforms per level via ILevelObstacleConfigurable.
/// </summary>
public class PortalPair : MonoBehaviour, ILevelObstacleConfigurable
{
    /// <summary>
    /// The single active PortalPair allowed in the current level at runtime.
    /// </summary>
    public static PortalPair ActiveInstance { get; private set; }

    [Header("-- Portal Pair References --")]
    [Tooltip("Portal A (entry portal; also exit portal when bidirectional).")]
    public PortalNode portalA;

    [Tooltip("Portal B (exit portal; also entry portal when bidirectional).")]
    public PortalNode portalB;

    [Header("-- Teleport Settings --")]
    [Tooltip("When true, candies can teleport A -> B and B -> A. When false, only A -> B is active.")]
    public bool isBidirectional = true;

    [Tooltip("Object tags allowed to teleport through the portals.")]
    public string[] candyTags = { "RedCandy", "BlueCandy" };

    [Tooltip("Duration (seconds) to pull and shrink the candy into the entry portal center.")]
    [Min(0.01f)]
    public float suckDuration = 0.2f;

    [Tooltip("Duration (seconds) to scale the candy back to full size while already falling at the exit.")]
    [Min(0.01f)]
    public float emergeScaleDuration = 0.2f;

    [Tooltip("Minimum seconds after exiting before the same candy can teleport again.")]
    [Min(0.05f)]
    public float teleportCooldown = 0.25f;

    [Tooltip("Optional small forward offset (world units) along the candy's velocity direction when exiting.")]
    [Min(0f)]
    public float exitOffsetAlongVelocity = 0f;

    [Header("-- Shared Animation (Assets/Image/Portal 0~4) --")]
    [Tooltip("Shared looping sprite frames (portal-0 ~ portal-4) applied to both portals.")]
    public Sprite[] portalFrames;

    [Tooltip("Seconds per animation frame (e.g., 0.1 = 10 FPS).")]
    [Min(0.01f)]
    public float frameInterval = 0.1f;

    [Header("-- Optional Audio --")]
    [Tooltip("Optional SFX name in AudioManager to play on teleport (leave empty for none).")]
    public string teleportSfxName = "";

    private readonly Dictionary<Rigidbody2D, float> cooldownUntilByBody = new Dictionary<Rigidbody2D, float>();
    private readonly HashSet<Rigidbody2D> activeTransportBodies = new HashSet<Rigidbody2D>();

    [Serializable]
    private class PortalPairSaveData
    {
        public Vector3 portalALocalPosition;
        public Vector3 portalALocalEulerAngles;
        public Vector3 portalALocalScale = Vector3.one;

        public Vector3 portalBLocalPosition;
        public Vector3 portalBLocalEulerAngles;
        public Vector3 portalBLocalScale = Vector3.one;
    }

    private void Awake()
    {
        if (ActiveInstance != null && ActiveInstance != this && ActiveInstance.gameObject.activeInHierarchy)
        {
            Debug.LogWarning(
                $"[PortalPair] Each level can only have one pair of portals! " +
                $"Disabling duplicate '{gameObject.name}' because '{ActiveInstance.gameObject.name}' is already active.");
            gameObject.SetActive(false);
            Destroy(gameObject);
            return;
        }

        ActiveInstance = this;
        BindPortals();
    }

    private void OnDestroy()
    {
        if (ActiveInstance == this)
        {
            ActiveInstance = null;
        }
    }

    private void OnValidate()
    {
        BindPortals();
    }

    /// <summary>
    /// Ensures both PortalA and PortalB are linked to this PortalPair and share animation settings.
    /// </summary>
    public void BindPortals()
    {
        if (portalA == null || portalB == null)
        {
            PortalNode[] childNodes = GetComponentsInChildren<PortalNode>(true);
            if (portalA == null && childNodes.Length > 0) portalA = childNodes[0];
            if (portalB == null && childNodes.Length > 1) portalB = childNodes[1];
        }

        ConfigureNode(portalA);
        ConfigureNode(portalB);
    }

    private void ConfigureNode(PortalNode node)
    {
        if (node == null) return;

        node.ownerPair = this;
        node.frameInterval = Mathf.Max(0.01f, frameInterval);

        if (portalFrames != null && portalFrames.Length > 0)
        {
            node.frames = portalFrames;
        }
    }

    /// <summary>
    /// Starts the 4-stage portal transport sequence for a candy entering entryPortal.
    /// </summary>
    public void TryTeleport(PortalNode entryPortal, Rigidbody2D rb, Collider2D other)
    {
        if (entryPortal == null || rb == null || portalA == null || portalB == null)
        {
            return;
        }

        // Ignore if this candy is already in transport
        if (activeTransportBodies.Contains(rb))
        {
            return;
        }

        PortalNode exitPortal = null;
        if (entryPortal == portalA)
        {
            exitPortal = portalB;
        }
        else if (entryPortal == portalB && isBidirectional)
        {
            exitPortal = portalA;
        }

        if (exitPortal == null)
        {
            return;
        }

        if (!IsAllowedCandy(other != null ? other.gameObject : null, rb.gameObject))
        {
            return;
        }

        if (cooldownUntilByBody.TryGetValue(rb, out float readyTime) && Time.time < readyTime)
        {
            return;
        }

        StartCoroutine(TransportRoutine(entryPortal, exitPortal, rb));
    }

    private IEnumerator TransportRoutine(PortalNode entryPortal, PortalNode exitPortal, Rigidbody2D rb)
    {
        activeTransportBodies.Add(rb);

        // 1. Touch Portal: Record original physics state & transform scale, enter transport status
        Vector2 preservedVelocity = rb.linearVelocity;
        float preservedAngularVelocity = rb.angularVelocity;
        RigidbodyType2D originalBodyType = rb.bodyType;
        Vector3 originalScale = rb.transform.localScale;
        Vector3 startPos = rb.transform.position;

        // Temporarily take over Rigidbody2D (no gravity/forces, no rotation)
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.linearVelocity = Vector2.zero;
        rb.angularVelocity = 0f;

        entryPortal.PlayTeleportPulse();
        if (!string.IsNullOrEmpty(teleportSfxName) && AudioManager.instance != null)
        {
            AudioManager.instance.PlaySFX(teleportSfxName);
        }

        try
        {
            // 2. Suck into entry portal center: move position & shrink scale 1 -> 0 over suckDuration (no rotation)
            float pullTime = Mathf.Max(0.01f, suckDuration);
            float elapsed = 0f;

            while (elapsed < pullTime)
            {
                yield return null;

                if (rb == null) yield break;
                if (!rb.gameObject.activeInHierarchy)
                {
                    rb.transform.localScale = originalScale;
                    rb.bodyType = originalBodyType;
                    yield break;
                }

                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / pullTime);

                Vector3 centerPos = entryPortal != null ? entryPortal.transform.position : startPos;
                centerPos.z = startPos.z;

                Vector3 nextPos = Vector3.Lerp(startPos, centerPos, t);
                rb.position = new Vector2(nextPos.x, nextPos.y);
                rb.transform.position = nextPos;
                rb.transform.localScale = Vector3.Lerp(originalScale, Vector3.zero, t);
            }

            if (rb == null || exitPortal == null) yield break;

            rb.transform.localScale = Vector3.zero;

            // 3. Emerge at exit portal & IMMEDIATELY restore physics so it starts falling right away
            exitPortal.IgnoreUntilExit(rb);
            cooldownUntilByBody[rb] = Time.time + Mathf.Max(0.05f, teleportCooldown);

            Vector3 exitWorldPos = exitPortal.transform.position;
            if (exitOffsetAlongVelocity > 0f && preservedVelocity.sqrMagnitude > 0.0001f)
            {
                Vector2 dir = preservedVelocity.normalized;
                exitWorldPos += new Vector3(dir.x, dir.y, 0f) * exitOffsetAlongVelocity;
            }
            exitWorldPos.z = startPos.z;

            rb.position = new Vector2(exitWorldPos.x, exitWorldPos.y);
            rb.transform.position = exitWorldPos;

            // Restore recorded physics state immediately
            rb.bodyType = originalBodyType;
            rb.linearVelocity = preservedVelocity;
            rb.angularVelocity = preservedAngularVelocity;

            exitPortal.PlayTeleportPulse();

            // 4. Scale 0 -> 1 over emergeScaleDuration simultaneously while normal physics movement is already running
            float growTime = Mathf.Max(0.01f, emergeScaleDuration);
            elapsed = 0f;

            while (elapsed < growTime)
            {
                yield return null;

                if (rb == null) yield break;
                if (!rb.gameObject.activeInHierarchy)
                {
                    rb.transform.localScale = originalScale;
                    yield break;
                }

                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / growTime);
                rb.transform.localScale = Vector3.Lerp(Vector3.zero, originalScale, t);
            }

            if (rb != null)
            {
                rb.transform.localScale = originalScale;
            }
        }
        finally
        {
            if (rb != null)
            {
                activeTransportBodies.Remove(rb);
            }
            PruneDestroyedBodiesIfNeeded();
        }
    }

    private bool IsAllowedCandy(GameObject colliderObj, GameObject bodyObj)
    {
        if (candyTags == null || candyTags.Length == 0)
        {
            return (colliderObj != null && colliderObj.tag.Contains("Candy")) ||
                   (bodyObj != null && bodyObj.tag.Contains("Candy"));
        }

        for (int i = 0; i < candyTags.Length; i++)
        {
            string tagName = candyTags[i];
            if (string.IsNullOrEmpty(tagName)) continue;

            if ((colliderObj != null && colliderObj.tag == tagName) ||
                (bodyObj != null && bodyObj.tag == tagName))
            {
                return true;
            }
        }

        return false;
    }

    private void PruneDestroyedBodiesIfNeeded()
    {
        if (cooldownUntilByBody.Count < 32) return;

        List<Rigidbody2D> expiredKeys = null;
        foreach (KeyValuePair<Rigidbody2D, float> kvp in cooldownUntilByBody)
        {
            if (kvp.Key == null || Time.time >= kvp.Value)
            {
                if (expiredKeys == null) expiredKeys = new List<Rigidbody2D>();
                expiredKeys.Add(kvp.Key);
            }
        }

        if (expiredKeys != null)
        {
            for (int i = 0; i < expiredKeys.Count; i++)
            {
                cooldownUntilByBody.Remove(expiredKeys[i]);
            }
        }
    }

    // =====================================================================
    // ILevelObstacleConfigurable: Persist PortalA & PortalB transforms per level
    // =====================================================================

    public string ExportObstacleData()
    {
        BindPortals();

        PortalPairSaveData data = new PortalPairSaveData();
        if (portalA != null)
        {
            data.portalALocalPosition = portalA.transform.localPosition;
            data.portalALocalEulerAngles = portalA.transform.localEulerAngles;
            data.portalALocalScale = portalA.transform.localScale;
        }

        if (portalB != null)
        {
            data.portalBLocalPosition = portalB.transform.localPosition;
            data.portalBLocalEulerAngles = portalB.transform.localEulerAngles;
            data.portalBLocalScale = portalB.transform.localScale;
        }

        return JsonUtility.ToJson(data);
    }

    public void ImportObstacleData(string jsonData)
    {
        if (string.IsNullOrEmpty(jsonData)) return;

        BindPortals();

        PortalPairSaveData data = JsonUtility.FromJson<PortalPairSaveData>(jsonData);
        if (data == null) return;

        if (portalA != null)
        {
            portalA.transform.localPosition = data.portalALocalPosition;
            portalA.transform.localEulerAngles = data.portalALocalEulerAngles;
            portalA.transform.localScale = data.portalALocalScale;
            portalA.SyncBaseScale();
        }

        if (portalB != null)
        {
            portalB.transform.localPosition = data.portalBLocalPosition;
            portalB.transform.localEulerAngles = data.portalBLocalEulerAngles;
            portalB.transform.localScale = data.portalBLocalScale;
            portalB.SyncBaseScale();
        }
    }

    private void OnDrawGizmos()
    {
        if (portalA == null || portalB == null) return;

        Vector3 posA = portalA.transform.position;
        Vector3 posB = portalB.transform.position;

        // Draw link line between Portal A and Portal B
        Gizmos.color = new Color(0.55f, 0.35f, 1f, 0.85f);
        Gizmos.DrawLine(posA, posB);

        // Draw direction arrow(s)
        Vector3 dir = posB - posA;
        float dist = dir.magnitude;
        if (dist > 0.05f)
        {
            Vector3 nDir = dir / dist;
            Vector3 mid = (posA + posB) * 0.5f;
            DrawGizmoArrowHead(mid, nDir, 0.25f);
            if (isBidirectional)
            {
                DrawGizmoArrowHead(mid, -nDir, 0.25f);
            }
        }

        // Subtle portal A (cyan) and portal B (magenta) markers
        Gizmos.color = new Color(0.2f, 0.85f, 1f, 0.8f);
        Gizmos.DrawWireSphere(posA, 0.35f);

        Gizmos.color = new Color(1f, 0.35f, 0.85f, 0.8f);
        Gizmos.DrawWireSphere(posB, 0.35f);
    }

    private static void DrawGizmoArrowHead(Vector3 tip, Vector3 forward, float size)
    {
        Vector3 perp = new Vector3(-forward.y, forward.x, 0f);
        Vector3 back = tip - forward * size;
        Gizmos.DrawLine(tip, back + perp * (size * 0.6f));
        Gizmos.DrawLine(tip, back - perp * (size * 0.6f));
    }
}