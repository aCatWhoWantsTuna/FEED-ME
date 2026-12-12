using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class PopInEffect : MonoBehaviour
{
    [Header("-- Pop-In Parameters --")]
    public float startDelay = 0.3f;
    public float growDuration = 0.22f;
    public float settleDuration = 0.12f;
    public float overshootMultiplier = 1.15f;

    private SpriteRenderer[] renderers;
    private Graphic[] uiGraphics;
    private Vector3 cachedTargetScale;
    private bool hasCachedScale = false;
    private Coroutine popRoutine;

    void Awake()
    {
        renderers = GetComponentsInChildren<SpriteRenderer>(true);
        uiGraphics = GetComponentsInChildren<Graphic>(true);
        SetRenderersVisible(false);
    }

    void OnEnable()
    {
        Replay();
    }

    void OnDisable()
    {
        if (popRoutine != null)
        {
            StopCoroutine(popRoutine);
            popRoutine = null;
        }
        if (hasCachedScale)
        {
            transform.localScale = cachedTargetScale;
        }
        SetRenderersVisible(false);
    }

    public void Replay()
    {
        if (popRoutine != null)
        {
            StopCoroutine(popRoutine);
        }
        SetRenderersVisible(false);
        popRoutine = StartCoroutine(PlayPopIn());
    }

    private IEnumerator PlayPopIn()
    {
        // Wait 1 frame on first spawn so the level loader finishes applying saved scale
        if (!hasCachedScale)
        {
            yield return null;
            cachedTargetScale = transform.localScale;
            hasCachedScale = true;
        }

        Vector3 peakScale = cachedTargetScale * overshootMultiplier;

        if (startDelay > 0f)
        {
            yield return new WaitForSecondsRealtime(startDelay);
            if (AudioManager.instance != null)
            {
                AudioManager.instance.PlaySFX("notification"); 
            }
        }

        transform.localScale = Vector3.zero;
        SetRenderersVisible(true);

        float elapsed = 0f;
        while (elapsed < growDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / growDuration);
            float smoothT = Mathf.SmoothStep(0f, 1f, t);
            transform.localScale = Vector3.LerpUnclamped(Vector3.zero, peakScale, smoothT);
            yield return null;
        }

        elapsed = 0f;
        while (elapsed < settleDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / settleDuration);
            float smoothT = Mathf.SmoothStep(0f, 1f, t);
            transform.localScale = Vector3.LerpUnclamped(peakScale, cachedTargetScale, smoothT);
            yield return null;
        }

        transform.localScale = cachedTargetScale;
        popRoutine = null;
    }
    private void SetRenderersVisible(bool visible)
    {
        if (renderers != null)
        {
            foreach (var sr in renderers)
            {
                if (sr != null) sr.enabled = visible;
            }
        }

        if (uiGraphics != null)
        {
            foreach (var graphic in uiGraphics)
            {
                if (graphic != null) graphic.enabled = visible;
            }
        }
    }
}