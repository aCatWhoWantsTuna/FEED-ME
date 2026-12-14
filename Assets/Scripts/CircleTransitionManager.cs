using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Handles a cross-scene expanding black circle transition that persists across scene loads,
/// holds briefly after entering the target scene, and fades its alpha to zero.
/// </summary>
public class CircleTransitionManager : MonoBehaviour
{
    private static CircleTransitionManager _instance;

    public static CircleTransitionManager Instance
    {
        get
        {
            if (_instance == null)
            {
                GameObject go = new GameObject("CircleTransitionManager");
                _instance = go.AddComponent<CircleTransitionManager>();
                DontDestroyOnLoad(go);
                _instance.BuildOverlayUI();
            }
            return _instance;
        }
    }

    private Canvas overlayCanvas;
    private RectTransform circleRect;
    private Image circleImage;
    private bool isTransitioning = false;

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
        DontDestroyOnLoad(gameObject);
        if (overlayCanvas == null)
        {
            BuildOverlayUI();
        }
    }

    /// <summary>
    /// Starts the black circle transition to the Ending scene:
    /// 1. Starts fading in Ending BGM immediately (optional).
    /// 2. Waits preDelay seconds (0.5s).
    /// 3. Expands a black circle with acceleration from screen center.
    /// 4. Loads the Ending scene, holds black for postHoldDelay (0.5s), then fades alpha to 0 over disappearDuration (0.3s).
    /// </summary>
    public static void TransitionToEnding(
        string endingSceneName = "Ending",
        float preDelay = 0.0f,
        float expandDuration = 0.55f,
        float postHoldDelay = 0.5f,
        float disappearDuration = 0.3f,
        bool startEndingBgmImmediately = true)
    {
        Instance.StartTransition(
            endingSceneName,
            preDelay,
            expandDuration,
            postHoldDelay,
            disappearDuration,
            startEndingBgmImmediately);
    }

    public void StartTransition(
        string targetSceneName,
        float preDelay,
        float expandDuration,
        float postHoldDelay,
        float disappearDuration,
        bool startEndingBgmImmediately)
    {
        if (isTransitioning) return;
        StartCoroutine(TransitionRoutine(
            targetSceneName,
            preDelay,
            expandDuration,
            postHoldDelay,
            disappearDuration,
            startEndingBgmImmediately));
    }

    private IEnumerator TransitionRoutine(
        string targetSceneName,
        float preDelay,
        float expandDuration,
        float postHoldDelay,
        float disappearDuration,
        bool startEndingBgmImmediately)
    {
        isTransitioning = true;

        // 1. Trigger Ending BGM immediately as the transition begins
        if (startEndingBgmImmediately && AudioManager.instance != null)
        {
            AudioDatabase db = AudioManager.instance.ActiveDatabase;
            if (db != null && db.endingBgmClip != null)
            {
                EndingCutsceneController.SkipNextBgmTransition = true;
                AudioManager.instance.FadeOutThenFadeInBGM(
                    db.endingBgmClip,
                    0.5f,
                    0.8f,
                    db.endingBgmVolume,
                    db.loopEndingBgm,
                    0.05f);
            }
        }

        // 2. Wait 0.5s before expanding (uses realtime so Time.timeScale = 0 does not block)
        if (preDelay > 0f)
        {
            yield return new WaitForSecondsRealtime(preDelay);
        }

        // 3. Expand black circle from center with acceleration (cubic ease-in)
        overlayCanvas.gameObject.SetActive(true);
        circleRect.anchoredPosition = Vector2.zero;
        circleRect.localScale = Vector3.zero;
        circleImage.color = Color.black;

        float safeExpand = Mathf.Max(0.05f, expandDuration);
        float elapsed = 0f;
        while (elapsed < safeExpand)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / safeExpand);
            float acceleratedT = t * t * t; // Slow start, rapid acceleration
            circleRect.localScale = Vector3.one * acceleratedT;
            yield return null;
        }
        circleRect.localScale = Vector3.one;

        // 4. Switch to Ending scene while screen is completely covered in black
        Time.timeScale = 1f;
        AsyncOperation loadOp = SceneManager.LoadSceneAsync(targetSceneName);
        if (loadOp != null)
        {
            while (!loadOp.isDone)
            {
                yield return null;
            }
        }
        else
        {
            SceneManager.LoadScene(targetSceneName);
            yield return null;
        }

        // Wait one extra frame so EndingCutsceneController.Start() initializes cleanly behind the black cover
        yield return null;

        // 5. Hold full black for 0.5s after entering the Ending scene
        if (postHoldDelay > 0f)
        {
            yield return new WaitForSecondsRealtime(postHoldDelay);
        }

        // 6. Fade alpha to 0 within 0.3s
        float safeDisappear = Mathf.Max(0.05f, disappearDuration);
        elapsed = 0f;
        while (elapsed < safeDisappear)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / safeDisappear);
            Color c = Color.black;
            c.a = 1f - t;
            circleImage.color = c;
            yield return null;
        }

        Color finalColor = Color.black;
        finalColor.a = 0f;
        circleImage.color = finalColor;
        circleRect.localScale = Vector3.zero;
        overlayCanvas.gameObject.SetActive(false);
        isTransitioning = false;
    }

    private void BuildOverlayUI()
    {
        GameObject canvasObj = new GameObject(
            "TransitionCanvas",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler));
        canvasObj.transform.SetParent(transform, false);

        overlayCanvas = canvasObj.GetComponent<Canvas>();
        overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        overlayCanvas.sortingOrder = 9999;

        CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        GameObject circleObj = new GameObject(
            "BlackCircle",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        circleObj.transform.SetParent(canvasObj.transform, false);

        circleRect = circleObj.GetComponent<RectTransform>();
        circleRect.anchorMin = new Vector2(0.5f, 0.5f);
        circleRect.anchorMax = new Vector2(0.5f, 0.5f);
        circleRect.pivot = new Vector2(0.5f, 0.5f);
        circleRect.anchoredPosition = Vector2.zero;
        // 2600x2600 guarantees full coverage across 1920x1080 diagonal (~2203)
        circleRect.sizeDelta = new Vector2(2600f, 2600f);
        circleRect.localScale = Vector3.zero;

        circleImage = circleObj.GetComponent<Image>();
        circleImage.sprite = CreateCircleSprite(256);
        circleImage.color = Color.black;
        circleImage.raycastTarget = true; // Block stray clicks during transition

        overlayCanvas.gameObject.SetActive(false);
    }

    private static Sprite CreateCircleSprite(int resolution)
    {
        Texture2D tex = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        float center = (resolution - 1) * 0.5f;
        float radius = resolution * 0.5f - 1f;
        Color[] pixels = new Color[resolution * resolution];

        for (int y = 0; y < resolution; y++)
        {
            for (int x = 0; x < resolution; x++)
            {
                float dist = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                float alpha = Mathf.Clamp01(radius - dist + 0.5f);
                pixels[y * resolution + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0f, 0f, resolution, resolution), new Vector2(0.5f, 0.5f));
    }
}