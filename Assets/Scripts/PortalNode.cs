using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Represents one end (Portal A or Portal B) of a PortalPair obstacle.
/// Plays the looping 5-frame portal animation (portal-0 ~ portal-4) and triggers
/// velocity-preserving teleportation through its parent PortalPair.
/// </summary>
[RequireComponent(typeof(SpriteRenderer), typeof(CircleCollider2D))]
public class PortalNode : MonoBehaviour
{
    [HideInInspector]
    public PortalPair ownerPair;

    [Header("-- Portal Animation (portal-0 ~ portal-4) --")]
    [Tooltip("Looping animation frames for this portal.")]
    public Sprite[] frames;

    [Tooltip("Seconds per animation frame (e.g., 0.1 = 10 FPS).")]
    [Min(0.01f)]
    public float frameInterval = 0.1f;

    [Header("-- Teleport Visual Pulse --")]
    [Tooltip("Temporary scale multiplier applied when a candy enters or exits this portal.")]
    public float pulseScaleMultiplier = 1.18f;

    [Tooltip("Duration (seconds) of the teleport scale pulse.")]
    public float pulseDuration = 0.15f;

    private SpriteRenderer spriteRenderer;
    private CircleCollider2D triggerCollider;

    private int currentFrameIndex = 0;
    private float frameTimer = 0f;

    private Vector3 baseScale = Vector3.one;
    private float pulseTimer = 0f;
    private bool isPulsing = false;

    // Tracks rigidbodies that just arrived at this portal so they cannot re-trigger
    // teleportation until they physically leave this portal's trigger collider.
    private readonly HashSet<Rigidbody2D> ignoredUntilExit = new HashSet<Rigidbody2D>();

    private void Reset()
    {
        CircleCollider2D col = GetComponent<CircleCollider2D>();
        if (col != null)
        {
            col.isTrigger = true;
            col.radius = 1.1f;
        }
    }

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        triggerCollider = GetComponent<CircleCollider2D>();
        baseScale = transform.localScale;

        if (triggerCollider != null)
        {
            triggerCollider.isTrigger = true;
        }

        if (ownerPair == null)
        {
            ownerPair = GetComponentInParent<PortalPair>();
        }

        if (spriteRenderer != null && frames != null && frames.Length > 0 && frames[0] != null)
        {
            spriteRenderer.sprite = frames[0];
        }
    }

    private void Update()
    {
        // Loop portal-0 ~ portal-4 animation
        if (spriteRenderer != null && frames != null && frames.Length > 0)
        {
            float safeInterval = Mathf.Max(0.01f, frameInterval);
            frameTimer += Time.deltaTime;
            if (frameTimer >= safeInterval)
            {
                frameTimer -= safeInterval;
                currentFrameIndex = (currentFrameIndex + 1) % frames.Length;
                if (frames[currentFrameIndex] != null)
                {
                    spriteRenderer.sprite = frames[currentFrameIndex];
                }
            }
        }

        // Smooth teleport pulse recovery
        if (isPulsing)
        {
            pulseTimer += Time.deltaTime;
            float duration = Mathf.Max(0.01f, pulseDuration);
            float t = Mathf.Clamp01(pulseTimer / duration);
            float scaleFactor = Mathf.Lerp(pulseScaleMultiplier, 1f, t);
            transform.localScale = baseScale * scaleFactor;

            if (t >= 1f)
            {
                transform.localScale = baseScale;
                isPulsing = false;
            }
        }
    }

    /// <summary>
    /// Updates the cached base scale after transform restoration (e.g., when LevelData loads).
    /// </summary>
    public void SyncBaseScale()
    {
        baseScale = transform.localScale;
        isPulsing = false;
    }

    /// <summary>
    /// Marks a candy body as having just exited this portal so it won't immediately teleport back.
    /// </summary>
    public void IgnoreUntilExit(Rigidbody2D rb)
    {
        if (rb != null)
        {
            ignoredUntilExit.Add(rb);
        }
    }

    /// <summary>
    /// Plays a brief scale pop effect when a candy enters or exits this portal.
    /// </summary>
    public void PlayTeleportPulse()
    {
        if (pulseDuration <= 0f || Mathf.Approximately(pulseScaleMultiplier, 1f))
        {
            return;
        }

        if (!isPulsing)
        {
            baseScale = transform.localScale;
        }

        pulseTimer = 0f;
        isPulsing = true;
        transform.localScale = baseScale * pulseScaleMultiplier;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other == null) return;

        Rigidbody2D rb = other.attachedRigidbody;
        if (rb == null) return;

        if (ignoredUntilExit.Contains(rb))
        {
            return;
        }

        if (ownerPair == null)
        {
            ownerPair = GetComponentInParent<PortalPair>();
        }

        if (ownerPair != null)
        {
            ownerPair.TryTeleport(this, rb, other);
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other == null) return;

        Rigidbody2D rb = other.attachedRigidbody;
        if (rb != null)
        {
            ignoredUntilExit.Remove(rb);
        }
    }
}
