using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class DrawManager : MonoBehaviour
{
    public GameObject linePrefab;

    [Header("-- Pen Settings --")]
    [Min(0)]
    [Tooltip("Total number of pen strokes available in this level (single source of truth).")]
    public int maxPens = 2;

    [Tooltip("UI parent container (with HorizontalLayoutGroup) where pen icons are generated dynamically.")]
    public Transform penContainer;

    [Tooltip("Sprite displayed for an unused pen.")]
    public Sprite unusedPenSprite;

    [Tooltip("Sprite displayed after a pen stroke is consumed.")]
    public Sprite usedPenSprite;

    [Tooltip("Preferred width and height of each dynamically created pen icon.")]
    public Vector2 penIconSize = new Vector2(130f, 240f);

    [Header("-- Custom Pen Positions (Inside PenContainer) --")]
    [Tooltip("If true, uses exact custom anchoredPositions for 1-pen and 2-pen layouts (disables HorizontalLayoutGroup for 1 or 2 pens).")]
    public bool useCustomPenPositions = true;

    [Tooltip("Anchored position of PenSlot_1 inside PenContainer when maxPens == 1.")]
    public Vector2 onePenPosition = Vector2.zero;

    [Tooltip("Anchored positions of PenSlot_1 and PenSlot_2 inside PenContainer when maxPens == 2.")]
    public Vector2[] twoPenPositions = new Vector2[]
    {
        new Vector2(-51f, 0f),
        new Vector2(51f, 0f)
    };

    [Header("-- Custom Pen Cursor --")]
    public GameObject customPenCursor;
    public Vector2 cursorOffset = new Vector2(0, 0);

    [Header("-- Drawable Play Area (Normalized Viewport 0~1) --")]
    [Tooltip("Restricts drawing and the custom pen cursor to the framed play area.")]
    public bool restrictToPlayArea = true;

    [Tooltip("Normalized viewport rect (x, y, width, height) matching the interior of frame.png.")]
    public Rect playAreaViewportRect = new Rect(0.152f, 0.024f, 0.817f, 0.956f);

    private readonly List<Image> spawnedPenIcons = new List<Image>();
    private int pensLeft;
    private GameObject currentLine;
    private LineRenderer lineRenderer;
    private EdgeCollider2D edgeCollider;
    private List<Vector2> mousePositions;
    private bool hasStartedDrawingThisStroke = false;
    private bool isInitialized = false;

    /// <summary>
    /// Total pen strokes configured for this level.
    /// </summary>
    public int MaxPens => Mathf.Max(0, maxPens);

    /// <summary>
    /// Remaining pen strokes in the current attempt.
    /// </summary>
    public int PensLeft => pensLeft;

    void Start()
    {
        if (!isInitialized)
        {
            SetMaxPens(MaxPens);
        }

        if (customPenCursor != null)
        {
            customPenCursor.SetActive(false);
        }
        Cursor.visible = true;
    }

    void OnDisable()
    {
        if (customPenCursor != null)
        {
            customPenCursor.SetActive(false);
        }
        Cursor.visible = true;
    }

    /// <summary>
    /// Sets the level's pen count and rebuilds the dynamic pen UI icons inside penContainer.
    /// </summary>
    public void SetMaxPens(int maxPensCount)
    {
        maxPens = Mathf.Max(0, maxPensCount);
        pensLeft = maxPens;
        isInitialized = true;

        RebuildPenUI();
    }

    /// <summary>
    /// Synchronizes the child pen icon Images under penContainer to match maxPens.
    /// Safe to call in both Edit Mode and Play Mode.
    /// </summary>
    public void RebuildPenUI()
    {
        spawnedPenIcons.Clear();
        if (penContainer == null) return;

        int targetCount = MaxPens;

        // Collect existing child pen slots
        List<Image> existingSlots = new List<Image>();
        for (int i = 0; i < penContainer.childCount; i++)
        {
            Transform child = penContainer.GetChild(i);
            if (child == null) continue;
            Image img = child.GetComponent<Image>();
            if (img != null)
            {
                existingSlots.Add(img);
            }
        }

        // Destroy excess slots beyond targetCount
        for (int i = existingSlots.Count - 1; i >= targetCount; i--)
        {
            GameObject toRemove = existingSlots[i].gameObject;
            existingSlots.RemoveAt(i);
            if (Application.isPlaying)
            {
                Destroy(toRemove);
            }
            else
            {
                DestroyImmediate(toRemove);
            }
        }

        // Create missing slots up to targetCount
        while (existingSlots.Count < targetCount)
        {
            GameObject slotObj = new GameObject(
                $"PenSlot_{existingSlots.Count + 1}",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(LayoutElement));
            slotObj.layer = penContainer.gameObject.layer;
            slotObj.transform.SetParent(penContainer, false);
            existingSlots.Add(slotObj.GetComponent<Image>());
        }

        bool applyManualPositions = useCustomPenPositions &&
            (targetCount == 1 || (targetCount == 2 && twoPenPositions != null && twoPenPositions.Length >= 2));

        // Disable HorizontalLayoutGroup when using exact custom positions; otherwise keep fixed child sizes
        HorizontalLayoutGroup hlg = penContainer.GetComponent<HorizontalLayoutGroup>();
        if (hlg != null)
        {
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;
            hlg.enabled = !applyManualPositions;
        }

        // Configure visual state, fixed size, and optional exact anchoredPosition for every active slot
        for (int i = 0; i < existingSlots.Count; i++)
        {
            Image img = existingSlots[i];
            img.gameObject.name = $"PenSlot_{i + 1}";
            img.gameObject.SetActive(true);
            img.sprite = unusedPenSprite;
            img.color = Color.white;
            img.preserveAspect = true;
            img.raycastTarget = false;

            RectTransform rt = img.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.localScale = Vector3.one;
            rt.sizeDelta = penIconSize;

            if (applyManualPositions)
            {
                rt.anchoredPosition = (targetCount == 1) ? onePenPosition : twoPenPositions[i];
            }

            spawnedPenIcons.Add(img);
        }

        if (!applyManualPositions)
        {
            RectTransform containerRt = penContainer as RectTransform;
            if (containerRt != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(containerRt);
            }
        }
    }

    /// <summary>
    /// Captures the current anchoredPositions of PenSlot children in the scene into onePenPosition or twoPenPositions.
    /// </summary>
    public bool CaptureCurrentPenPositionsFromScene()
    {
        if (penContainer == null) return false;

        List<RectTransform> slots = new List<RectTransform>();
        for (int i = 0; i < penContainer.childCount; i++)
        {
            Transform child = penContainer.GetChild(i);
            if (child != null && child.gameObject.activeSelf && child.GetComponent<Image>() != null)
            {
                RectTransform rt = child as RectTransform;
                if (rt != null) slots.Add(rt);
            }
        }

        if (slots.Count == 1)
        {
            useCustomPenPositions = true;
            onePenPosition = slots[0].anchoredPosition;
            return true;
        }

        if (slots.Count == 2)
        {
            useCustomPenPositions = true;
            if (twoPenPositions == null || twoPenPositions.Length < 2)
            {
                twoPenPositions = new Vector2[2];
            }
            twoPenPositions[0] = slots[0].anchoredPosition;
            twoPenPositions[1] = slots[1].anchoredPosition;
            return true;
        }

        return false;
    }

    void Update()
    {
        Pointer pointer = Pointer.current;
        if (pointer == null) return;

        Camera cam = Camera.main;
        if (cam == null) return;

        // If game is frozen (e.g., VictoryPanel or PauseMenu), restore system cursor and skip drawing
        if (Time.timeScale <= 0f)
        {
            if (CursorSwitcher.instance != null) CursorSwitcher.instance.SetSlideCursor(false);
            if (customPenCursor != null) customPenCursor.SetActive(false);
            Cursor.visible = true;
            return;
        }

        Vector2 pointerScreenPos2D = pointer.position.ReadValue();
        Vector3 pointerScreenPos = new Vector3(pointerScreenPos2D.x, pointerScreenPos2D.y, Mathf.Abs(cam.transform.position.z));
        Vector2 pointerWorldPos = cam.ScreenToWorldPoint(pointerScreenPos);
        Vector2 viewportPos = cam.ScreenToViewportPoint(pointerScreenPos);

        bool isInsidePlayArea = !restrictToPlayArea || playAreaViewportRect.Contains(viewportPos);
        bool isPointerOverUI = IsPointerOverUI(pointer);
        Vector2 clampedWorldPos = restrictToPlayArea ? ClampWorldPointToPlayArea(pointerWorldPos, cam) : pointerWorldPos;

        // Update custom pen / slide cursor position and visibility (hide floating pen sprite on touch input)
        if (customPenCursor != null)
        {
            bool isTouchInput = pointer is Touchscreen;
            bool isSlideCursorActive = !isTouchInput && CursorSwitcher.instance != null && CursorSwitcher.instance.IsShowingSlide;
            bool canShowPenCursor = !isTouchInput &&
                (hasStartedDrawingThisStroke || (pensLeft > 0 && isInsidePlayArea && !isPointerOverUI));

            if (isSlideCursorActive)
            {
                customPenCursor.SetActive(true);
                Cursor.visible = false;
            }
            else if (canShowPenCursor)
            {
                Vector2 cursorWorldPos = hasStartedDrawingThisStroke ? clampedWorldPos : pointerWorldPos;
                customPenCursor.transform.position = cursorWorldPos + cursorOffset;
                customPenCursor.SetActive(true);
                Cursor.visible = false;
            }
            else
            {
                customPenCursor.SetActive(false);
                Cursor.visible = true;
            }
        }

        // Stop if no pens are left and not currently finishing a stroke
        if (pensLeft <= 0 && !hasStartedDrawingThisStroke) return;

        // Pointer pressed (mouse down or finger touch down): start drawing a new line inside the framed play area
        if (pointer.press.wasPressedThisFrame)
        {
            if (isPointerOverUI || !isInsidePlayArea) return;

            Collider2D[] hits = Physics2D.OverlapPointAll(pointerWorldPos);
            foreach (var hit in hits)
            {
                if (hit.GetComponentInParent<SliderCarriage>() != null)
                {
                    return;
                }
            }

            hasStartedDrawingThisStroke = true;
            CreateLine(clampedWorldPos);
        }

        // Pointer held and moving: append clamped points to the active line
        if (pointer.press.isPressed && hasStartedDrawingThisStroke)
        {
            if (mousePositions != null && Vector2.Distance(clampedWorldPos, mousePositions[mousePositions.Count - 1]) > 0.01f)
            {
                UpdateLine(clampedWorldPos);
            }
        }

        // Pointer released (mouse up or finger lifted): finish stroke and consume one pen
        if (pointer.press.wasReleasedThisFrame && hasStartedDrawingThisStroke)
        {
            hasStartedDrawingThisStroke = false;

            int penIndex = MaxPens - pensLeft;
            if (penIndex >= 0 && penIndex < spawnedPenIcons.Count && spawnedPenIcons[penIndex] != null && usedPenSprite != null)
            {
                spawnedPenIcons[penIndex].sprite = usedPenSprite;
            }

            pensLeft--;
            Debug.Log("Pen stroke completed! Pens remaining: " + pensLeft);
        }
    }

    private bool IsPointerOverUI(Pointer pointer)
    {
        if (EventSystem.current == null) return false;
        if (EventSystem.current.IsPointerOverGameObject()) return true;

        if (pointer is Touchscreen touchscreen)
        {
            int touchId = touchscreen.primaryTouch.touchId.ReadValue();
            if (EventSystem.current.IsPointerOverGameObject(touchId)) return true;
        }

        return false;
    }

    /// <summary>
    /// Computes the world-space rectangle corresponding to playAreaViewportRect for the given camera.
    /// </summary>
    public Rect GetPlayAreaWorldRect(Camera cam = null)
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return new Rect(-7.6f, -4.95f, 15.2f, 9.9f);

        float zDist = Mathf.Abs(cam.transform.position.z);
        Vector3 bottomLeft = cam.ViewportToWorldPoint(new Vector3(playAreaViewportRect.xMin, playAreaViewportRect.yMin, zDist));
        Vector3 topRight = cam.ViewportToWorldPoint(new Vector3(playAreaViewportRect.xMax, playAreaViewportRect.yMax, zDist));
        return Rect.MinMaxRect(bottomLeft.x, bottomLeft.y, topRight.x, topRight.y);
    }

    /// <summary>
    /// Clamps a world-space point to remain inside the framed play area.
    /// </summary>
    public Vector2 ClampWorldPointToPlayArea(Vector2 worldPos, Camera cam = null)
    {
        Rect worldRect = GetPlayAreaWorldRect(cam);
        return new Vector2(
            Mathf.Clamp(worldPos.x, worldRect.xMin, worldRect.xMax),
            Mathf.Clamp(worldPos.y, worldRect.yMin, worldRect.yMax));
    }

    private void OnDrawGizmosSelected()
    {
        if (!restrictToPlayArea) return;
        Camera cam = Camera.main;
        if (cam == null) return;

        Rect worldRect = GetPlayAreaWorldRect(cam);
        Gizmos.color = new Color(0.2f, 0.85f, 0.45f, 0.9f);
        Gizmos.DrawWireCube(worldRect.center, new Vector3(worldRect.width, worldRect.height, 0f));
    }

    void CreateLine(Vector2 startPos)
    {
        currentLine = Instantiate(linePrefab, Vector3.zero, Quaternion.identity);
        lineRenderer = currentLine.GetComponent<LineRenderer>();
        edgeCollider = currentLine.GetComponent<EdgeCollider2D>();
        mousePositions = new List<Vector2>();

        mousePositions.Add(startPos);
        mousePositions.Add(startPos);

        lineRenderer.SetPosition(0, mousePositions[0]);
        lineRenderer.SetPosition(1, mousePositions[1]);
        edgeCollider.points = mousePositions.ToArray();
    }

    void UpdateLine(Vector2 newPos)
    {
        mousePositions.Add(newPos);
        lineRenderer.positionCount++;
        lineRenderer.SetPosition(lineRenderer.positionCount - 1, newPos);

        edgeCollider.points = mousePositions.ToArray();
    }
}