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

    void Awake()
    {
        instance = this;
        sr = GetComponent<SpriteRenderer>();
        mainCam = Camera.main;
        savedPenSprite = sr.sprite;
    }

    public void SetSlideCursor(bool showSlide)
    {
        if (sr == null || slideMouseSprite == null) return;

        if (showSlide && !isShowingSlide)
        {
            savedPenSprite = sr.sprite;
            sr.sprite = slideMouseSprite;
            isShowingSlide = true;
        }
        else if (!showSlide && isShowingSlide)
        {
            sr.sprite = savedPenSprite;
            isShowingSlide = false;
        }
    }

    // no shift between cursor & mouse
    void LateUpdate()
    {
        if (!isShowingSlide || Mouse.current == null) return;
        if (mainCam == null) mainCam = Camera.main;

        Vector2 screenPos = Mouse.current.position.ReadValue();
        float zDist = Mathf.Abs(mainCam.transform.position.z - transform.position.z);
        Vector3 worldPos = mainCam.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, zDist));
        worldPos.z = transform.position.z;

        transform.position = worldPos;
    }
}