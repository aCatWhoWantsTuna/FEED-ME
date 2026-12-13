using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// World-space hand-drawn dialogue speech bubble for TrailerAnimDirector.
/// Supports both:
/// 1) Manual scene-placed bubbles (preserveSceneLayout = true): freely edit position, scale,
///    sprite, TextMeshPro font size, and text box layout directly in Unity Editor.
/// 2) Auto-generated runtime bubbles (preserveSceneLayout = false): positioned automatically
///    relative to a target Monster.
/// </summary>
public class TrailerDialogueBubble : MonoBehaviour
{
    [Header("-- References --")]
    public SpriteRenderer bubbleRenderer;
    public TextMeshPro dialogueText;

    [Header("-- Manual Scene Authoring --")]
    [Tooltip("If true, preserves this object's scene Transform (position & scale), Sprite, and TextMeshPro font size/layout when played by TrailerAnimDirector.")]
    public bool preserveSceneLayout = true;

    [Tooltip("If true, automatically hides this scene-placed bubble at the start of Play Mode until a Dialogue cue reveals it.")]
    public bool hideOnPlayStart = true;

    [Header("-- Default Visual Assets (Used for Presets / Runtime Creation) --")]
    public Sprite leftTailSprite;
    public Sprite rightTailSprite;
    public TMP_FontAsset fontAsset;
    public Color textColor = Color.black;
    public Vector2 baseScale = new Vector2(0.26f, 0.26f);
    public int baseSortingOrder = 60;

    [Header("-- Animation Timings --")]
    public float popInDuration = 0.20f;
    public float settleDuration = 0.10f;
    public float overshootMultiplier = 1.14f;
    public float popOutDuration = 0.14f;

    private Coroutine activeRoutine;
    private Vector3 authoredScale = Vector3.one;
    private bool hasCachedAuthoredScale = false;
    private Vector3 currentTargetScale;

    public bool IsVisible => gameObject.activeSelf;

    private void Awake()
    {
        CacheAuthoredScale();
        ResolveReferences();

        if (Application.isPlaying && preserveSceneLayout && hideOnPlayStart)
        {
            HideImmediate();
        }
    }

    /// <summary>
    /// Captures the Edit-Mode scale before any pop-in/out animation modifies localScale.
    /// </summary>
    public void CacheAuthoredScale()
    {
        if (hasCachedAuthoredScale) return;

        Vector3 s = transform.localScale;
        if (s.sqrMagnitude > 0.00001f)
        {
            authoredScale = s;
            hasCachedAuthoredScale = true;
        }
        else
        {
            authoredScale = new Vector3(baseScale.x, baseScale.y, 1f);
            hasCachedAuthoredScale = true;
        }
    }

    public void ResolveReferences()
    {
        if (bubbleRenderer == null)
        {
            bubbleRenderer = GetComponent<SpriteRenderer>();
        }
        if (dialogueText == null)
        {
            dialogueText = GetComponentInChildren<TextMeshPro>(true);
        }
    }

    /// <summary>
    /// Creates and initializes a new auto-managed TrailerDialogueBubble GameObject at runtime.
    /// </summary>
    public static TrailerDialogueBubble CreateRuntimeBubble(
        string objectName,
        Transform parent,
        Sprite leftTail,
        Sprite rightTail,
        TMP_FontAsset font,
        Material spriteMaterial)
    {
        GameObject root = new GameObject(objectName);
        if (parent != null)
        {
            root.transform.SetParent(parent, false);
        }

        TrailerDialogueBubble bubble = root.AddComponent<TrailerDialogueBubble>();
        bubble.preserveSceneLayout = false;
        bubble.hideOnPlayStart = true;
        bubble.leftTailSprite = leftTail;
        bubble.rightTailSprite = rightTail;
        bubble.fontAsset = font;
        bubble.EnsureVisualHierarchy(spriteMaterial, enableAutoSize: true);
        bubble.HideImmediate();
        return bubble;
    }

    /// <summary>
    /// Ensures SpriteRenderer and child TextMeshPro exist and are configured cleanly.
    /// Safe to call in both Edit Mode and Play Mode.
    /// </summary>
    public void EnsureVisualHierarchy(Material spriteMaterial = null, bool enableAutoSize = false)
    {
        if (bubbleRenderer == null)
        {
            bubbleRenderer = GetComponent<SpriteRenderer>();
            if (bubbleRenderer == null)
            {
                bubbleRenderer = gameObject.AddComponent<SpriteRenderer>();
            }
        }

        bubbleRenderer.sortingOrder = baseSortingOrder;
        if (spriteMaterial != null)
        {
            bubbleRenderer.sharedMaterial = spriteMaterial;
        }

        if (dialogueText == null)
        {
            dialogueText = GetComponentInChildren<TextMeshPro>(true);
        }

        if (dialogueText == null)
        {
            GameObject textObj = new GameObject("DialogueText");
            textObj.transform.SetParent(transform, false);

            dialogueText = textObj.AddComponent<TextMeshPro>();
            dialogueText.text = "Hello!";
            dialogueText.color = textColor;
            dialogueText.alignment = TextAlignmentOptions.Center;
            dialogueText.textWrappingMode = TextWrappingModes.Normal;
            dialogueText.overflowMode = TextOverflowModes.Overflow;
            dialogueText.enableAutoSizing = enableAutoSize;
            dialogueText.fontSizeMin = 6.5f;
            dialogueText.fontSizeMax = 13.5f;
            dialogueText.fontSize = 11.5f;
            dialogueText.fontStyle = FontStyles.Bold;
            dialogueText.lineSpacing = -8f;
            dialogueText.sortingOrder = baseSortingOrder + 1;

            if (fontAsset != null)
            {
                dialogueText.font = fontAsset;
            }

            MeshRenderer mr = textObj.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sortingOrder = baseSortingOrder + 1;
            }

            RectTransform rt = textObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.localScale = Vector3.one;
        }
    }

    /// <summary>
    /// Applies the left-tail or right-tail bubble sprite and centers the text box inside the bubble.
    /// </summary>
    public void ApplySidePreset(SpeechBubbleDirection side)
    {
        ResolveReferences();
        // RightOfMonster -> tail points LEFT (toward monster on the left)
        // LeftOfMonster  -> tail points RIGHT (toward monster on the right)
        bool useLeftTail = (side == SpeechBubbleDirection.RightOfMonster);
        ApplyBubbleSideLayout(useLeftTail);
    }

    /// <summary>
    /// Shows a manually-authored scene bubble in place, preserving its Edit-Mode position, scale,
    /// sprite, and TextMeshPro font size/layout.
    /// If messageOverride is empty, keeps the text already set on DialogueText in the scene.
    /// </summary>
    public IEnumerator ShowManualRoutine(
        string messageOverride = null,
        float charsPerSecond = 28f,
        string sfxName = "notification")
    {
        CacheAuthoredScale();
        ResolveReferences();
        StopRunningAnimation();

        currentTargetScale = authoredScale;

        if (dialogueText != null)
        {
            if (!string.IsNullOrEmpty(messageOverride))
            {
                dialogueText.text = messageOverride;
            }
            dialogueText.maxVisibleCharacters = (charsPerSecond > 0f) ? 0 : int.MaxValue;
            dialogueText.ForceMeshUpdate();
        }

        yield return PlayShowAnimationRoutine(charsPerSecond, sfxName);
    }

    /// <summary>
    /// Shows an auto-positioned bubble at worldPosition with a pop-in bounce and optional typewriter effect.
    /// </summary>
    public IEnumerator ShowRoutine(
        string message,
        SpeechBubbleDirection side,
        Vector3 worldPosition,
        float scaleMultiplier = 1f,
        float charsPerSecond = 28f,
        string sfxName = "notification")
    {
        ResolveReferences();
        StopRunningAnimation();

        bool useLeftTail = (side == SpeechBubbleDirection.RightOfMonster);
        ApplyBubbleSideLayout(useLeftTail);

        transform.position = worldPosition;
        float safeScale = Mathf.Max(0.1f, scaleMultiplier);
        currentTargetScale = new Vector3(baseScale.x * safeScale, baseScale.y * safeScale, 1f);

        if (dialogueText != null)
        {
            dialogueText.text = message ?? string.Empty;
            dialogueText.maxVisibleCharacters = (charsPerSecond > 0f) ? 0 : int.MaxValue;
            dialogueText.ForceMeshUpdate();
        }

        yield return PlayShowAnimationRoutine(charsPerSecond, sfxName);
    }

    private IEnumerator PlayShowAnimationRoutine(float charsPerSecond, string sfxName)
    {
        transform.localScale = Vector3.zero;
        gameObject.SetActive(true);

        if (!string.IsNullOrEmpty(sfxName) && AudioManager.instance != null)
        {
            AudioManager.instance.PlaySFX(sfxName);
        }

        // Pop-in grow phase
        Vector3 peakScale = currentTargetScale * overshootMultiplier;
        float elapsed = 0f;
        while (elapsed < popInDuration)
        {
            elapsed += Time.deltaTime;
            float t = popInDuration > 0f ? Mathf.Clamp01(elapsed / popInDuration) : 1f;
            float smooth = Mathf.SmoothStep(0f, 1f, t);
            transform.localScale = Vector3.LerpUnclamped(Vector3.zero, peakScale, smooth);
            yield return null;
        }

        // Settle phase
        elapsed = 0f;
        while (elapsed < settleDuration)
        {
            elapsed += Time.deltaTime;
            float t = settleDuration > 0f ? Mathf.Clamp01(elapsed / settleDuration) : 1f;
            float smooth = Mathf.SmoothStep(0f, 1f, t);
            transform.localScale = Vector3.LerpUnclamped(peakScale, currentTargetScale, smooth);
            yield return null;
        }
        transform.localScale = currentTargetScale;

        // Typewriter reveal
        if (dialogueText != null && charsPerSecond > 0f)
        {
            int totalChars = dialogueText.textInfo.characterCount;
            if (totalChars <= 0)
            {
                totalChars = dialogueText.text.Length;
            }

            float revealed = 0f;
            while (revealed < totalChars)
            {
                revealed += Time.deltaTime * charsPerSecond;
                dialogueText.maxVisibleCharacters = Mathf.Clamp(Mathf.FloorToInt(revealed), 0, totalChars);
                yield return null;
            }
            dialogueText.maxVisibleCharacters = int.MaxValue;
        }
    }

    /// <summary>
    /// Smoothly shrinks and hides the speech bubble.
    /// </summary>
    public IEnumerator HideRoutine()
    {
        StopRunningAnimation();
        if (!gameObject.activeSelf) yield break;

        Vector3 startScale = transform.localScale;
        float elapsed = 0f;
        while (elapsed < popOutDuration)
        {
            elapsed += Time.deltaTime;
            float t = popOutDuration > 0f ? Mathf.Clamp01(elapsed / popOutDuration) : 1f;
            float smooth = Mathf.SmoothStep(0f, 1f, t);
            transform.localScale = Vector3.Lerp(startScale, Vector3.zero, smooth);
            yield return null;
        }

        HideImmediate();
    }

    public void HideImmediate()
    {
        StopRunningAnimation();
        transform.localScale = Vector3.zero;
        gameObject.SetActive(false);
    }

    public void StartHideAsync()
    {
        if (!gameObject.activeSelf) return;
        StopRunningAnimation();
        activeRoutine = StartCoroutine(HideRoutine());
    }

    private void StopRunningAnimation()
    {
        if (activeRoutine != null)
        {
            StopCoroutine(activeRoutine);
            activeRoutine = null;
        }
    }

    private void ApplyBubbleSideLayout(bool useLeftTail)
    {
        if (bubbleRenderer != null)
        {
            Sprite chosen = useLeftTail ? leftTailSprite : rightTailSprite;
            if (chosen == null) chosen = leftTailSprite != null ? leftTailSprite : rightTailSprite;
            bubbleRenderer.sprite = chosen;
            bubbleRenderer.sortingOrder = baseSortingOrder;
        }

        if (dialogueText != null)
        {
            if (fontAsset != null && dialogueText.font != fontAsset)
            {
                dialogueText.font = fontAsset;
            }

            RectTransform rt = dialogueText.rectTransform;
            // Offset text box slightly away from the speech tail so text sits dead-center in the bubble interior
            if (useLeftTail)
            {
                rt.anchoredPosition = new Vector2(0.45f, 0.04f);
                rt.sizeDelta = new Vector2(7.2f, 3.9f);
            }
            else
            {
                rt.anchoredPosition = new Vector2(-0.42f, 0.08f);
                rt.sizeDelta = new Vector2(6.9f, 4.1f);
            }
        }
    }
}
