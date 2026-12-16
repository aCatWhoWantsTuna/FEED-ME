using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(SpriteRenderer))]
public class CursorSwitcher : MonoBehaviour
{
    public static CursorSwitcher instance;
    public Sprite slideMouseSprite;

    private SpriteRenderer sr;
    private Camera mainCam;
    private Sprite savedPenSprite;
    private bool isShowingSlide = false;
    private bool manualSlideOverride = false;
    private readonly HashSet<SliderCarriage> activeCarriages = new HashSet<SliderCarriage>();

    public bool IsShowingSlide => isShowingSlide;

    void Awake()
    {
        instance = this;
        sr = GetComponent<SpriteRenderer>();
        mainCam = Camera.main;
        savedPenSprite = sr.sprite;
    }

    public void SetSlideCursor(SliderCarriage carriage, bool showSlide)
    {
        if (carriage != null)
        {
            if (showSlide) activeCarriages.Add(carriage);
            else activeCarriages.Remove(carriage);
        }
        RefreshSlideState();
    }

    public void SetSlideCursor(bool showSlide)
    {
        manualSlideOverride = showSlide;
        if (!showSlide) activeCarriages.Clear();
        RefreshSlideState();
    }

    private void RefreshSlideState()
    {
        if (sr == null || slideMouseSprite == null) return;

        bool shouldShow = manualSlideOverride || activeCarriages.Count > 0;
        if (shouldShow && !isShowingSlide)
        {
            if (sr.sprite != null && sr.sprite != slideMouseSprite)
            {
                savedPenSprite = sr.sprite;
            }
            sr.sprite = slideMouseSprite;
            isShowingSlide = true;
            gameObject.SetActive(true);
            Cursor.visible = false;
        }
        else if (!shouldShow && isShowingSlide)
        {
            sr.sprite = savedPenSprite;
            isShowingSlide = false;
        }
    }

    void LateUpdate()
    {
        Pointer pointer = Pointer.current;
        if (!isShowingSlide || pointer == null) return;
        if (mainCam == null) mainCam = Camera.main;

        Vector2 screenPos = pointer.position.ReadValue();
        float zDist = Mathf.Abs(mainCam.transform.position.z - transform.position.z);
        Vector3 worldPos = mainCam.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, zDist));
        worldPos.z = transform.position.z;

        transform.position = worldPos;
    }
}