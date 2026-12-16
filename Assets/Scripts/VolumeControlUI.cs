using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

public class VolumeControlUI : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Header("-- UI References --")]
    public CanvasGroup sliderPopupGroup;
    public Slider volumeSlider;
    public TextMeshProUGUI valueText;

    [Header("-- Speaker Icon --")]
    public Image speakerIconImage;
    public Sprite speakerOnSprite;
    public Sprite speakerMuteSprite;

    [Header("-- Hover & Tap Animation --")]
    [Min(0.05f)]
    public float fadeDuration = 0.15f;

    private bool isPointerInside = false;
    private bool isDraggingSlider = false;
    private bool isToggledOpen = false;
    private float currentAlpha = 0f;
    private int lastNonZeroVolume = 100;
    private Canvas rootCanvas;

    private void Start()
    {
        rootCanvas = GetComponentInParent<Canvas>();

        AudioManager manager = AudioManager.EnsureInstanceExists();
        int initialPercent = manager != null ? manager.MasterVolumePercent : 100;
        if (initialPercent > 0)
        {
            lastNonZeroVolume = initialPercent;
        }

        if (volumeSlider != null)
        {
            volumeSlider.minValue = 0f;
            volumeSlider.maxValue = 100f;
            volumeSlider.wholeNumbers = true;
            volumeSlider.SetValueWithoutNotify(initialPercent);
            volumeSlider.onValueChanged.RemoveListener(OnSliderValueChanged);
            volumeSlider.onValueChanged.AddListener(OnSliderValueChanged);
            AttachDragTracker(volumeSlider.gameObject);
        }

        if (speakerIconImage != null)
        {
            speakerIconImage.raycastTarget = true;
            AttachSpeakerTapTracker(speakerIconImage.gameObject);
        }

        UpdateVisuals(initialPercent);
        SetPopupAlphaImmediate(0f);
    }

    private void OnDisable()
    {
        isPointerInside = false;
        isDraggingSlider = false;
        isToggledOpen = false;
        SetPopupAlphaImmediate(0f);
    }

    private void Update()
    {
        // On touch devices, tapping anywhere outside the speaker and slider collapses the popup
        if (isToggledOpen && !isDraggingSlider && Pointer.current != null && Pointer.current.press.wasPressedThisFrame)
        {
            Vector2 screenPos = Pointer.current.position.ReadValue();
            if (!IsScreenPointInsideWidget(screenPos))
            {
                isToggledOpen = false;
            }
        }

        float targetAlpha = (isPointerInside || isDraggingSlider || isToggledOpen) ? 1f : 0f;
        if (!Mathf.Approximately(currentAlpha, targetAlpha))
        {
            float step = Time.unscaledDeltaTime / Mathf.Max(0.01f, fadeDuration);
            currentAlpha = Mathf.MoveTowards(currentAlpha, targetAlpha, step);
            ApplyPopupAlpha(currentAlpha);
        }
    }

    // Mouse hover events (pointerId < 0 is mouse; pointerId >= 0 is touch finger)
    public void OnPointerEnter(PointerEventData eventData)
    {
        if (eventData.pointerId < 0)
        {
            isPointerInside = true;
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (eventData.pointerId < 0)
        {
            isPointerInside = false;
        }
    }

    private void OnSpeakerClicked(PointerEventData eventData)
    {
        bool isTouch = eventData.pointerId >= 0;

        // On mobile/tablet, first tap opens and pins the slider popup; tapping again toggles mute
        if (isTouch && !isToggledOpen)
        {
            isToggledOpen = true;
            return;
        }

        ToggleMute();
    }

    private void ToggleMute()
    {
        int currentVal = volumeSlider != null ? Mathf.RoundToInt(volumeSlider.value) : 100;
        int targetVal;

        if (currentVal > 0)
        {
            lastNonZeroVolume = currentVal;
            targetVal = 0;
        }
        else
        {
            targetVal = lastNonZeroVolume > 0 ? lastNonZeroVolume : 100;
        }

        if (volumeSlider != null)
        {
            volumeSlider.value = targetVal;
        }
        else
        {
            OnSliderValueChanged(targetVal);
        }
    }

    private bool IsScreenPointInsideWidget(Vector2 screenPos)
    {
        Camera cam = (rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            ? rootCanvas.worldCamera
            : null;

        if (speakerIconImage != null &&
            RectTransformUtility.RectangleContainsScreenPoint(speakerIconImage.rectTransform, screenPos, cam))
        {
            return true;
        }

        if (sliderPopupGroup != null &&
            RectTransformUtility.RectangleContainsScreenPoint(sliderPopupGroup.GetComponent<RectTransform>(), screenPos, cam))
        {
            return true;
        }

        return false;
    }

    private void OnSliderValueChanged(float rawValue)
    {
        int intVal = Mathf.RoundToInt(rawValue);
        if (intVal > 0)
        {
            lastNonZeroVolume = intVal;
        }

        if (AudioManager.instance != null)
        {
            AudioManager.instance.SetMasterVolumeFromPercent(intVal);
        }
        UpdateVisuals(intVal);
    }

    private void UpdateVisuals(int percent0To100)
    {
        if (valueText != null)
        {
            valueText.text = percent0To100.ToString();
        }

        if (speakerIconImage != null)
        {
            if (percent0To100 <= 0 && speakerMuteSprite != null)
            {
                speakerIconImage.sprite = speakerMuteSprite;
            }
            else if (speakerOnSprite != null)
            {
                speakerIconImage.sprite = speakerOnSprite;
            }
        }
    }

    private void SetPopupAlphaImmediate(float alpha)
    {
        currentAlpha = alpha;
        ApplyPopupAlpha(alpha);
    }

    private void ApplyPopupAlpha(float alpha)
    {
        if (sliderPopupGroup == null) return;
        sliderPopupGroup.alpha = alpha;
        bool interactive = alpha > 0.05f;
        sliderPopupGroup.interactable = interactive;
        sliderPopupGroup.blocksRaycasts = interactive;
    }

    private void AttachDragTracker(GameObject sliderObj)
    {
        SliderDragListener tracker = sliderObj.GetComponent<SliderDragListener>();
        if (tracker == null)
        {
            tracker = sliderObj.AddComponent<SliderDragListener>();
        }
        tracker.onDragStateChanged = dragging => isDraggingSlider = dragging;
    }

    private void AttachSpeakerTapTracker(GameObject speakerObj)
    {
        SpeakerTapListener tracker = speakerObj.GetComponent<SpeakerTapListener>();
        if (tracker == null)
        {
            tracker = speakerObj.AddComponent<SpeakerTapListener>();
        }
        tracker.onSpeakerClicked = OnSpeakerClicked;
    }

    private class SliderDragListener : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public System.Action<bool> onDragStateChanged;
        public void OnPointerDown(PointerEventData eventData) => onDragStateChanged?.Invoke(true);
        public void OnPointerUp(PointerEventData eventData) => onDragStateChanged?.Invoke(false);
    }

    private class SpeakerTapListener : MonoBehaviour, IPointerClickHandler
    {
        public System.Action<PointerEventData> onSpeakerClicked;
        public void OnPointerClick(PointerEventData eventData) => onSpeakerClicked?.Invoke(eventData);
    }
}