using UnityEngine;

[RequireComponent(typeof(Camera))]
[ExecuteAlways]
public class AspectRatioEnforcer : MonoBehaviour
{
    [Header("-- Target Aspect Ratio (16:9) --")]
    public float targetWidth = 16f;
    public float targetHeight = 9f;

    [Tooltip("Color of the letterbox/pillarbox bars outside the 16:9 frame.")]
    public Color barColor = Color.black;

    private Camera cam;
    private Camera backgroundClearCam;
    private int lastScreenWidth = -1;
    private int lastScreenHeight = -1;

    private void OnEnable()
    {
        cam = GetComponent<Camera>();
        EnsureBackgroundClearCamera();
        ApplyAspectRatio();
    }

    private void Update()
    {
        if (Screen.width != lastScreenWidth || Screen.height != lastScreenHeight)
        {
            ApplyAspectRatio();
        }
    }

    private void EnsureBackgroundClearCamera()
    {
        if (!Application.isPlaying) return;

        Transform existing = transform.Find("LetterboxClearCamera");
        if (existing != null)
        {
            backgroundClearCam = existing.GetComponent<Camera>();
        }
        else
        {
            GameObject bgObj = new GameObject("LetterboxClearCamera");
            bgObj.transform.SetParent(transform, false);
            backgroundClearCam = bgObj.AddComponent<Camera>();
        }

        backgroundClearCam.depth = cam.depth - 10f;
        backgroundClearCam.cullingMask = 0;
        backgroundClearCam.clearFlags = CameraClearFlags.SolidColor;
        backgroundClearCam.backgroundColor = barColor;
        backgroundClearCam.rect = new Rect(0f, 0f, 1f, 1f);
    }

    public void ApplyAspectRatio()
    {
        if (cam == null) cam = GetComponent<Camera>();
        if (Screen.width <= 0 || Screen.height <= 0 || targetHeight <= 0f) return;

        lastScreenWidth = Screen.width;
        lastScreenHeight = Screen.height;

        float targetAspect = targetWidth / targetHeight;
        float windowAspect = (float)Screen.width / Screen.height;
        float scaleHeight = windowAspect / targetAspect;

        if (scaleHeight < 1f)
        {
            // Screen is taller than 16:9 (e.g., 4:3 iPad) -> add top & bottom bars
            Rect rect = new Rect(0f, (1f - scaleHeight) * 0.5f, 1f, scaleHeight);
            cam.rect = rect;
        }
        else
        {
            // Screen is wider than 16:9 (e.g., 20:9 phone) -> add left & right bars
            float scaleWidth = 1f / scaleHeight;
            Rect rect = new Rect((1f - scaleWidth) * 0.5f, 0f, scaleWidth, 1f);
            cam.rect = rect;
        }

        if (backgroundClearCam != null)
        {
            backgroundClearCam.backgroundColor = barColor;
        }
    }
}