using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// NOT Gate obstacle: inverts the color of any candy passing through its energy beam
/// (RedCandy <-> BlueCandy), plays the beam animation sequence
/// (normal -> trigger1 -> trigger2 -> trigger1 -> normal), and supports arbitrary
/// instances per level with designer-adjustable gate width.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(BoxCollider2D))]
public class NotGate : MonoBehaviour
{
    private const string RedCandyTag = "RedCandy";
    private const string BlueCandyTag = "BlueCandy";

    [Header("-- Gate Dimensions (Adjustable Per Level) --")]
    [Tooltip("Inner width (world units) of the energy beam opening between the left and right emitters.")]
    [Min(0.5f)]
    public float gateWidth = 2.5f;

    [Tooltip("Uniform scale applied to the left/right emitter posts and beam vertical thickness.")]
    [Min(0.05f)]
    public float visualScale = 0.35f;

    [Tooltip("Outward offset (world units) from the beam edge to each emitter post center.")]
    public float postEdgeOffset = 0.24f;

    [Tooltip("Slight horizontal overlap (world units) so the beam tucks cleanly behind the emitter tips.")]
    public float beamOverlap = 0.2f;

    [Tooltip("Thickness (local Y height) of the trigger zone across the beam.")]
    [Min(0.1f)]
    public float triggerThickness = 0.4f;

    [Header("-- Hierarchy References --")]
    public Transform leftPost;
    public Transform rightPost;
    public Transform lightBeam;
    public SpriteRenderer lightRenderer;
    public BoxCollider2D triggerCollider;

    [Header("-- Beam Animation Sprites (Assets/Image/NOTgate) --")]
    public Sprite lightNormalSprite;
    public Sprite lightTrigger1Sprite;
    public Sprite lightTrigger2Sprite;

    [Tooltip("Seconds per step in the trigger sequence: normal -> trigger1 -> trigger2 -> trigger1 -> normal.")]
    [Min(0.01f)]
    public float animationFrameDuration = 0.06f;

    [Header("-- Candy Color Inversion --")]
    [Tooltip("Sprite applied when a candy becomes Pink (RedCandy). Falls back to LevelDatabase if left empty.")]
    public Sprite pinkCandySprite;

    [Tooltip("Sprite applied when a candy becomes Blue (BlueCandy). Falls back to LevelDatabase if left empty.")]
    public Sprite blueCandySprite;

    [Tooltip("If enabled, also syncs Rigidbody2D mass/damping and Collider2D PhysicsMaterial2D to match the target candy prefab while preserving velocity.")]
    public bool syncPhysicsWithTargetColor = true;

    [Tooltip("Short cooldown (seconds) per candy to prevent rapid double-inversion from collider jitter.")]
    [Min(0.05f)]
    public float retriggerCooldown = 0.2f;

    [Header("-- Optional Audio --")]
    [Tooltip("Optional SFX clip name in AudioManager played when a candy is inverted (leave empty for none).")]
    public string triggerSfxName = "";

    private readonly HashSet<Rigidbody2D> bodiesInside = new HashSet<Rigidbody2D>();
    private readonly Dictionary<Rigidbody2D, float> cooldownUntilByBody = new Dictionary<Rigidbody2D, float>();

    private Coroutine animCoroutine;
    private float lastAppliedWidth = -1f;
    private float lastAppliedVisualScale = -1f;
    private float lastAppliedTriggerThickness = -1f;

    private void Reset()
    {
        ResolveReferences();
        ApplyGateLayout();
    }

    private void Awake()
    {
        ResolveReferences();
        ApplyGateLayout();

        if (lightRenderer != null && lightNormalSprite != null)
        {
            lightRenderer.sprite = lightNormalSprite;
        }
    }

    private void Start()
    {
        // Re-apply layout after LevelEditorManager applies per-level parameter overrides
        ApplyGateLayout();
    }

    private void OnValidate()
    {
        gateWidth = Mathf.Max(0.5f, gateWidth);
        visualScale = Mathf.Max(0.05f, visualScale);
        triggerThickness = Mathf.Max(0.1f, triggerThickness);

        ResolveReferences();
        ApplyGateLayout();
    }

    private void Update()
    {
        // Keep layout synced in Edit Mode (e.g., after LevelData param overrides or Inspector edits)
        if (!Mathf.Approximately(gateWidth, lastAppliedWidth) ||
            !Mathf.Approximately(visualScale, lastAppliedVisualScale) ||
            !Mathf.Approximately(triggerThickness, lastAppliedTriggerThickness))
        {
            ApplyGateLayout();
        }
    }

    private void ResolveReferences()
    {
        if (triggerCollider == null)
        {
            triggerCollider = GetComponent<BoxCollider2D>();
        }
        if (triggerCollider != null)
        {
            triggerCollider.isTrigger = true;
        }

        if (leftPost == null) leftPost = transform.Find("LeftPost");
        if (rightPost == null) rightPost = transform.Find("RightPost");
        if (lightBeam == null) lightBeam = transform.Find("LightBeam");

        if (lightRenderer == null && lightBeam != null)
        {
            lightRenderer = lightBeam.GetComponent<SpriteRenderer>();
        }
    }

    /// <summary>
    /// Repositions LeftPost and RightPost, scales LightBeam horizontally to span gateWidth,
    /// and resizes the trigger BoxCollider2D accordingly.
    /// </summary>
    public void ApplyGateLayout()
    {
        ResolveReferences();

        float safeWidth = Mathf.Max(0.5f, gateWidth);
        float safeScale = Mathf.Max(0.05f, visualScale);
        float safeThickness = Mathf.Max(0.1f, triggerThickness);

        float halfWidth = safeWidth * 0.5f;

        if (leftPost != null)
        {
            leftPost.localPosition = new Vector3(-(halfWidth + postEdgeOffset), 0f, 0f);
            leftPost.localRotation = Quaternion.identity;
            leftPost.localScale = new Vector3(safeScale, safeScale, 1f);
        }

        if (rightPost != null)
        {
            rightPost.localPosition = new Vector3(halfWidth + postEdgeOffset, 0f, 0f);
            rightPost.localRotation = Quaternion.identity;
            rightPost.localScale = new Vector3(safeScale, safeScale, 1f);
        }

        if (lightBeam != null)
        {
            lightBeam.localPosition = Vector3.zero;
            lightBeam.localRotation = Quaternion.identity;

            Sprite refSprite = lightNormalSprite != null
                ? lightNormalSprite
                : (lightRenderer != null ? lightRenderer.sprite : null);

            float spriteUnitWidth = (refSprite != null && refSprite.bounds.size.x > 0.001f)
                ? refSprite.bounds.size.x
                : 11.32f;

            float targetBeamWidth = safeWidth + beamOverlap;
            lightBeam.localScale = new Vector3(targetBeamWidth / spriteUnitWidth, safeScale, 1f);
        }

        if (triggerCollider != null)
        {
            triggerCollider.isTrigger = true;
            triggerCollider.offset = Vector2.zero;
            triggerCollider.size = new Vector2(safeWidth, safeThickness);
        }

        lastAppliedWidth = safeWidth;
        lastAppliedVisualScale = safeScale;
        lastAppliedTriggerThickness = safeThickness;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!Application.isPlaying || other == null) return;

        Rigidbody2D rb = other.attachedRigidbody;
        if (rb == null) return;

        if (bodiesInside.Contains(rb))
        {
            return;
        }

        if (cooldownUntilByBody.TryGetValue(rb, out float readyTime) && Time.time < readyTime)
        {
            return;
        }

        GameObject candyObj = rb.gameObject;
        if (!TryInvertCandyColor(candyObj, rb))
        {
            return;
        }

        bodiesInside.Add(rb);
        cooldownUntilByBody[rb] = Time.time + Mathf.Max(0.05f, retriggerCooldown);

        PlayTriggerAnimation();

        if (!string.IsNullOrEmpty(triggerSfxName) && AudioManager.instance != null)
        {
            AudioManager.instance.PlaySFX(triggerSfxName);
        }

        PruneCooldownDictionaryIfNeeded();
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (!Application.isPlaying || other == null) return;

        Rigidbody2D rb = other.attachedRigidbody;
        if (rb != null)
        {
            bodiesInside.Remove(rb);
        }
    }

    private bool TryInvertCandyColor(GameObject candyObj, Rigidbody2D rb)
    {
        if (candyObj == null) return false;

        bool isRed = candyObj.CompareTag(RedCandyTag);
        bool isBlue = candyObj.CompareTag(BlueCandyTag);
        if (!isRed && !isBlue)
        {
            return false;
        }

        bool becomeBlue = isRed;
        candyObj.tag = becomeBlue ? BlueCandyTag : RedCandyTag;

        // Swap candy sprite
        Sprite targetSprite = ResolveCandySprite(becomeBlue);
        SpriteRenderer candySr = candyObj.GetComponent<SpriteRenderer>();
        if (candySr != null && targetSprite != null)
        {
            candySr.sprite = targetSprite;
        }

        // Optionally sync physics properties from target candy prefab while keeping velocity intact
        if (syncPhysicsWithTargetColor && LevelDatabase.Instance != null)
        {
            GameObject targetPrefab = becomeBlue
                ? LevelDatabase.Instance.blueCandyPrefab
                : LevelDatabase.Instance.pinkCandyPrefab;

            if (targetPrefab != null)
            {
                Rigidbody2D prefabRb = targetPrefab.GetComponent<Rigidbody2D>();
                if (prefabRb != null && rb != null)
                {
                    Vector2 savedVel = rb.linearVelocity;
                    float savedAngVel = rb.angularVelocity;

                    rb.mass = prefabRb.mass;
                    rb.linearDamping = prefabRb.linearDamping;
                    rb.angularDamping = prefabRb.angularDamping;
                    rb.gravityScale = prefabRb.gravityScale;

                    rb.linearVelocity = savedVel;
                    rb.angularVelocity = savedAngVel;
                }

                Collider2D prefabCol = targetPrefab.GetComponent<Collider2D>();
                Collider2D candyCol = candyObj.GetComponent<Collider2D>();
                if (prefabCol != null && candyCol != null)
                {
                    candyCol.sharedMaterial = prefabCol.sharedMaterial;
                }
            }
        }

        return true;
    }

    private Sprite ResolveCandySprite(bool forBlueCandy)
    {
        if (forBlueCandy)
        {
            if (blueCandySprite != null) return blueCandySprite;
            if (LevelDatabase.Instance != null) return LevelDatabase.Instance.blueCandyIcon;
        }
        else
        {
            if (pinkCandySprite != null) return pinkCandySprite;
            if (LevelDatabase.Instance != null) return LevelDatabase.Instance.pinkCandyIcon;
        }
        return null;
    }

    private void PlayTriggerAnimation()
    {
        if (lightRenderer == null) return;

        if (animCoroutine != null)
        {
            StopCoroutine(animCoroutine);
        }
        animCoroutine = StartCoroutine(TriggerAnimationRoutine());
    }

    /// <summary>
    /// Plays the exact NOT gate beam sequence:
    /// normal -> trigger1 -> trigger2 -> trigger1 -> normal.
    /// </summary>
    private IEnumerator TriggerAnimationRoutine()
    {
        float step = Mathf.Max(0.01f, animationFrameDuration);

        SetLightSprite(lightNormalSprite);
        yield return new WaitForSeconds(step);

        SetLightSprite(lightTrigger1Sprite);
        yield return new WaitForSeconds(step);

        SetLightSprite(lightTrigger2Sprite);
        yield return new WaitForSeconds(step);

        SetLightSprite(lightTrigger1Sprite);
        yield return new WaitForSeconds(step);

        SetLightSprite(lightNormalSprite);
        animCoroutine = null;
    }

    private void SetLightSprite(Sprite sprite)
    {
        if (lightRenderer != null && sprite != null)
        {
            lightRenderer.sprite = sprite;
        }
    }

    private void PruneCooldownDictionaryIfNeeded()
    {
        if (cooldownUntilByBody.Count < 32) return;

        List<Rigidbody2D> expired = null;
        foreach (KeyValuePair<Rigidbody2D, float> kvp in cooldownUntilByBody)
        {
            if (kvp.Key == null || Time.time >= kvp.Value)
            {
                if (expired == null) expired = new List<Rigidbody2D>();
                expired.Add(kvp.Key);
            }
        }

        if (expired != null)
        {
            for (int i = 0; i < expired.Count; i++)
            {
                cooldownUntilByBody.Remove(expired[i]);
            }
        }
    }

    private void OnDrawGizmos()
    {
        Matrix4x4 prevMatrix = Gizmos.matrix;
        Gizmos.matrix = transform.localToWorldMatrix;

        Gizmos.color = new Color(1f, 0.45f, 0.75f, 0.75f);
        Gizmos.DrawWireCube(Vector3.zero, new Vector3(Mathf.Max(0.5f, gateWidth), Mathf.Max(0.1f, triggerThickness), 0f));

        Gizmos.matrix = prevMatrix;
    }
}
