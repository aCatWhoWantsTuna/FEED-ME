using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Selects how the Ending cutscene animation is driven on the Canvas whiteboard.
/// </summary>
public enum EndingAnimationMode
{
    SimpleCanvasSlides = 0,
    UnityAnimator = 1
}

/// <summary>
/// Defines a single animated Canvas slide/layer step for SimpleCanvasSlides mode.
/// </summary>
[Serializable]
public class EndingStoryboardStep
{
    [Tooltip("Display label for organizing steps in the Inspector.")]
    public string stepName = "Slide";

    [Tooltip("Canvas UI GameObject to animate (a CanvasGroup will be auto-added if missing).")]
    public GameObject targetObject;

    [Tooltip("Delay (seconds) before this step starts after the previous step finishes.")]
    [Min(0f)]
    public float startDelay = 0.2f;

    [Tooltip("Duration (seconds) to fade/slide/pop in.")]
    [Min(0f)]
    public float fadeInDuration = 0.7f;

    [Tooltip("Duration (seconds) this slide stays fully visible.")]
    [Min(0f)]
    public float holdDuration = 1.8f;

    [Tooltip("Duration (seconds) to fade out. Set to 0 to keep this slide visible on screen (e.g., final 'THE END' screen).")]
    [Min(0f)]
    public float fadeOutDuration = 0.6f;

    [Tooltip("Optional starting anchoredPosition offset relative to the slide's placed position (slides smoothly to its placed position).")]
    public Vector2 slideFromOffset = new Vector2(0f, -60f);

    [Tooltip("If true, applies a gentle scale pop-in effect while appearing.")]
    public bool popScale = false;

    [Tooltip("Optional SFX name from AudioDatabase played when this step begins appearing.")]
    public string optionalSfxName = "";
}

/// <summary>
/// Controls the Ending cutscene whiteboard scene:
/// 1. Smoothly fades out the previous game BGM and fades in the Ending music.
/// 2. Plays either SimpleCanvasSlides (zero Animator setup needed) or a Unity Animator clip on AnimationStage.
/// 3. Reveals the Back to Menu button once the cutscene finishes, and restores game BGM on return.
/// </summary>
public class EndingCutsceneController : MonoBehaviour
{
    [Header("-- Audio Transition (Game BGM Fade Out -> Ending BGM Fade In) --")]
    [Tooltip("Optional Ending music clip override. Falls back to AudioDatabase.endingBgmClip if left empty.")]
    public AudioClip endingBgmClip;

    [Range(0f, 1f)]
    [Tooltip("Target volume for the Ending music. Set negative to use AudioDatabase.endingBgmVolume.")]
    public float endingBgmVolumeOverride = -1f;

    [Tooltip("If true, the Ending music loops after finishing.")]
    public bool loopEndingBgm = false;

    [Tooltip("Seconds to fade out the previous gameplay BGM.")]
    [Min(0.05f)]
    public float gameBgmFadeOutDuration = 1.2f;

    [Tooltip("Optional brief pause (seconds) between old BGM ending and Ending music fading in.")]
    [Min(0f)]
    public float bgmCrossfadeGap = 0.15f;

    [Tooltip("Seconds to fade in the Ending music.")]
    [Min(0.05f)]
    public float endingBgmFadeInDuration = 1.5f;

    [Header("-- Animation Mode --")]
    [Tooltip("SimpleCanvasSlides animates the storyboardSteps list directly; UnityAnimator plays an Animator clip on stageAnimator.")]
    public EndingAnimationMode animationMode = EndingAnimationMode.SimpleCanvasSlides;

    [Header("-- Mode A: Simple Canvas Storyboard Slides --")]
    public List<EndingStoryboardStep> storyboardSteps = new List<EndingStoryboardStep>();

    [Header("-- Mode B: Unity Animator Cutscene --")]
    [Tooltip("Animator attached to AnimationStage when using UnityAnimator mode.")]
    public Animator stageAnimator;

    [Tooltip("Optional Animator state name to play on start (leave empty to play the Animator's default entry state).")]
    public string animatorStateName = "";

    [Tooltip("If > 0, waits this many seconds before revealing BackToMenuButton (0 = wait for the current Animator clip to finish or an Animation Event calling OnCutsceneAnimationFinished).")]
    [Min(0f)]
    public float animatorManualDuration = 0f;

    [Header("-- Post-Cutscene Back To Menu Button --")]
    [Tooltip("Button revealed after the cutscene finishes to return to the Menu scene.")]
    public Button backToMenuButton;

    [Tooltip("Duration (seconds) for the Back to Menu button pop-in animation.")]
    [Min(0.05f)]
    public float buttonAppearDuration = 0.4f;

    [Header("-- Optional Skip Setting --")]
    [Tooltip("If true, pressing Space or Escape skips directly to the end of the cutscene.")]
    public bool allowSkipWithKeyboard = true;

    [Header("-- Return To Menu Audio Fade --")]
    [Min(0.05f)]
    public float returnFadeOutDuration = 0.6f;

    [Min(0.05f)]
    public float returnFadeInDefaultBgmDuration = 1.0f;

    private readonly Dictionary<RectTransform, Vector2> cachedSlidePositions = new Dictionary<RectTransform, Vector2>();
    private readonly Dictionary<RectTransform, Vector3> cachedSlideScales = new Dictionary<RectTransform, Vector3>();
    private Coroutine sequenceCoroutine;
    private bool isFinished = false;
    private bool isReturningToMenu = false;

    void Start()
    {
        Time.timeScale = 1f;
        Cursor.visible = true;

        // Ensure the ending is marked unlocked so the Replay Ending button is available in Menu
        PlayerProgressManager.MarkEndingUnlocked();

        BindBackToMenuButton();
        HideBackToMenuButtonImmediate();
        StartEndingAudioTransition();

        sequenceCoroutine = StartCoroutine(PlayEndingSequence());
    }

    void Update()
    {
        if (!allowSkipWithKeyboard || isFinished || Keyboard.current == null)
        {
            return;
        }

        if (Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            SkipToEnd();
        }
    }

    private void BindBackToMenuButton()
    {
        if (backToMenuButton == null) return;
        backToMenuButton.onClick.RemoveAllListeners();
        backToMenuButton.onClick.AddListener(OnBackToMenuClicked);
    }

    private void HideBackToMenuButtonImmediate()
    {
        if (backToMenuButton == null) return;
        backToMenuButton.interactable = false;
        backToMenuButton.gameObject.SetActive(false);
    }

    private void StartEndingAudioTransition()
    {
        if (AudioManager.instance == null) return;

        AudioDatabase db = AudioManager.instance.ActiveDatabase;
        AudioClip targetClip = endingBgmClip != null
            ? endingBgmClip
            : (db != null ? db.endingBgmClip : null);

        float targetVolume = endingBgmVolumeOverride >= 0f
            ? endingBgmVolumeOverride
            : (db != null ? db.endingBgmVolume : 0.5f);

        bool shouldLoop = endingBgmClip != null
            ? loopEndingBgm
            : (db != null ? db.loopEndingBgm : loopEndingBgm);

        AudioManager.instance.FadeOutThenFadeInBGM(
            targetClip,
            gameBgmFadeOutDuration,
            endingBgmFadeInDuration,
            targetVolume,
            shouldLoop,
            bgmCrossfadeGap);
    }

    private IEnumerator PlayEndingSequence()
    {
        if (animationMode == EndingAnimationMode.UnityAnimator && stageAnimator != null)
        {
            yield return StartCoroutine(PlayAnimatorModeRoutine());
        }
        else
        {
            yield return StartCoroutine(PlaySimpleSlidesModeRoutine());
        }

        OnCutsceneAnimationFinished();
    }

    private IEnumerator PlaySimpleSlidesModeRoutine()
    {
        // Cache initial placed positions/scales and hide all storyboard steps before playback
        for (int i = 0; i < storyboardSteps.Count; i++)
        {
            EndingStoryboardStep step = storyboardSteps[i];
            if (step == null || step.targetObject == null) continue;

            RectTransform rt = step.targetObject.GetComponent<RectTransform>();
            if (rt != null)
            {
                if (!cachedSlidePositions.ContainsKey(rt)) cachedSlidePositions[rt] = rt.anchoredPosition;
                if (!cachedSlideScales.ContainsKey(rt)) cachedSlideScales[rt] = rt.localScale;
            }

            CanvasGroup cg = EnsureCanvasGroup(step.targetObject);
            cg.alpha = 0f;
            step.targetObject.SetActive(false);
        }

        // Play each slide step in order
        for (int i = 0; i < storyboardSteps.Count; i++)
        {
            EndingStoryboardStep step = storyboardSteps[i];
            if (step == null || step.targetObject == null) continue;

            if (step.startDelay > 0f)
            {
                yield return new WaitForSecondsRealtime(step.startDelay);
            }

            step.targetObject.SetActive(true);
            CanvasGroup cg = EnsureCanvasGroup(step.targetObject);
            RectTransform rt = step.targetObject.GetComponent<RectTransform>();

            Vector2 finalPos = (rt != null && cachedSlidePositions.TryGetValue(rt, out Vector2 p)) ? p : Vector2.zero;
            Vector3 finalScale = (rt != null && cachedSlideScales.TryGetValue(rt, out Vector3 s)) ? s : Vector3.one;
            Vector2 startPos = finalPos + step.slideFromOffset;

            if (!string.IsNullOrEmpty(step.optionalSfxName) && AudioManager.instance != null)
            {
                AudioManager.instance.PlaySFX(step.optionalSfxName);
            }

            // Fade / Slide / Pop In
            if (step.fadeInDuration > 0f)
            {
                float elapsed = 0f;
                while (elapsed < step.fadeInDuration)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float t = Mathf.Clamp01(elapsed / step.fadeInDuration);
                    float easeOut = 1f - Mathf.Pow(1f - t, 3f);

                    cg.alpha = easeOut;
                    if (rt != null)
                    {
                        rt.anchoredPosition = Vector2.Lerp(startPos, finalPos, easeOut);
                        if (step.popScale)
                        {
                            float scaleMul = Mathf.Lerp(0.85f, 1f, easeOut);
                            rt.localScale = finalScale * scaleMul;
                        }
                    }
                    yield return null;
                }
            }

            cg.alpha = 1f;
            if (rt != null)
            {
                rt.anchoredPosition = finalPos;
                rt.localScale = finalScale;
            }

            // Hold
            if (step.holdDuration > 0f)
            {
                yield return new WaitForSecondsRealtime(step.holdDuration);
            }

            // Fade Out (skip if fadeOutDuration <= 0 so the final slide stays on screen)
            if (step.fadeOutDuration > 0f)
            {
                float elapsed = 0f;
                while (elapsed < step.fadeOutDuration)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float t = Mathf.Clamp01(elapsed / step.fadeOutDuration);
                    cg.alpha = 1f - t;
                    yield return null;
                }
                cg.alpha = 0f;
                step.targetObject.SetActive(false);
            }
        }
    }

    private IEnumerator PlayAnimatorModeRoutine()
    {
        stageAnimator.enabled = true;
        if (!string.IsNullOrEmpty(animatorStateName))
        {
            stageAnimator.Play(animatorStateName, 0, 0f);
        }

        if (animatorManualDuration > 0f)
        {
            yield return new WaitForSecondsRealtime(animatorManualDuration);
            yield break;
        }

        // Wait one frame so Animator state info updates cleanly
        yield return null;

        while (!isFinished)
        {
            AnimatorStateInfo info = stageAnimator.GetCurrentAnimatorStateInfo(0);
            if (!stageAnimator.IsInTransition(0) && !info.loop && info.normalizedTime >= 1f)
            {
                break;
            }
            yield return null;
        }
    }

    /// <summary>
    /// Can be called directly by a Unity Animation Event on AnimationStage to reveal BackToMenuButton at an exact frame.
    /// </summary>
    public void OnCutsceneAnimationFinished()
    {
        if (isFinished) return;
        isFinished = true;
        StartCoroutine(RevealBackToMenuButtonRoutine());
    }

    /// <summary>
    /// Skips remaining storyboard slides and shows the final persistent slide + Back to Menu button immediately.
    /// </summary>
    public void SkipToEnd()
    {
        if (isFinished) return;

        if (sequenceCoroutine != null)
        {
            StopCoroutine(sequenceCoroutine);
            sequenceCoroutine = null;
        }

        if (animationMode == EndingAnimationMode.SimpleCanvasSlides)
        {
            for (int i = 0; i < storyboardSteps.Count; i++)
            {
                EndingStoryboardStep step = storyboardSteps[i];
                if (step == null || step.targetObject == null) continue;

                bool keepVisible = (step.fadeOutDuration <= 0f) || (i == storyboardSteps.Count - 1);
                step.targetObject.SetActive(keepVisible);

                CanvasGroup cg = EnsureCanvasGroup(step.targetObject);
                cg.alpha = keepVisible ? 1f : 0f;

                RectTransform rt = step.targetObject.GetComponent<RectTransform>();
                if (rt != null)
                {
                    if (cachedSlidePositions.TryGetValue(rt, out Vector2 pos)) rt.anchoredPosition = pos;
                    if (cachedSlideScales.TryGetValue(rt, out Vector3 scale)) rt.localScale = scale;
                }
            }
        }
        else if (stageAnimator != null && !string.IsNullOrEmpty(animatorStateName))
        {
            stageAnimator.Play(animatorStateName, 0, 1f);
            stageAnimator.Update(0f);
        }

        OnCutsceneAnimationFinished();
    }

    private IEnumerator RevealBackToMenuButtonRoutine()
    {
        if (backToMenuButton == null) yield break;

        GameObject btnObj = backToMenuButton.gameObject;
        btnObj.SetActive(true);
        btnObj.transform.SetAsLastSibling();

        CanvasGroup cg = EnsureCanvasGroup(btnObj);
        cg.alpha = 0f;

        Vector3 targetScale = btnObj.transform.localScale;
        if (targetScale.sqrMagnitude < 0.001f)
        {
            targetScale = Vector3.one;
        }
        btnObj.transform.localScale = targetScale * 0.7f;

        float elapsed = 0f;
        float safeDuration = Mathf.Max(0.05f, buttonAppearDuration);
        while (elapsed < safeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / safeDuration);
            float easeOut = 1f - Mathf.Pow(1f - t, 3f);

            cg.alpha = easeOut;
            btnObj.transform.localScale = Vector3.Lerp(targetScale * 0.7f, targetScale, easeOut);
            yield return null;
        }

        cg.alpha = 1f;
        btnObj.transform.localScale = targetScale;
        backToMenuButton.interactable = true;
    }

    /// <summary>
    /// Button callback: Smoothly fades back to default game BGM and returns to the Main Menu scene.
    /// </summary>
    public void OnBackToMenuClicked()
    {
        if (isReturningToMenu) return;
        isReturningToMenu = true;

        if (backToMenuButton != null)
        {
            backToMenuButton.interactable = false;
        }

        if (AudioManager.instance != null)
        {
            AudioManager.instance.FadeInDefaultBGM(returnFadeOutDuration, returnFadeInDefaultBgmDuration);
        }

        LevelController.ReturnToMainMenu();
    }

    private static CanvasGroup EnsureCanvasGroup(GameObject obj)
    {
        CanvasGroup cg = obj.GetComponent<CanvasGroup>();
        if (cg == null)
        {
            cg = obj.AddComponent<CanvasGroup>();
        }
        return cg;
    }
}
