using UnityEngine;
using UnityEngine.EventSystems;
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

    [Header("-- Hover Animation --")]
    [Min(0.05f)]
    public float fadeDuration = 0.15f;

    private bool isPointerInside = false;
    private bool isDraggingSlider = false;
    private float currentAlpha = 0f;

    private void Start()
    {
        AudioManager manager = AudioManager.EnsureInstanceExists();
        int initialPercent = manager != null ? manager.MasterVolumePercent : 100;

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

        UpdateVisuals(initialPercent);
        SetPopupAlphaImmediate(0f);
    }

    private void OnDisable()
    {
        isPointerInside = false;
        isDraggingSlider = false;
        SetPopupAlphaImmediate(0f);
    }

    private void Update()
    {
        float targetAlpha = (isPointerInside || isDraggingSlider) ? 1f : 0f;
        if (!Mathf.Approximately(currentAlpha, targetAlpha))
        {
            float step = Time.unscaledDeltaTime / Mathf.Max(0.01f, fadeDuration);
            currentAlpha = Mathf.MoveTowards(currentAlpha, targetAlpha, step);
            ApplyPopupAlpha(currentAlpha);
        }
    }

    public void OnPointerEnter(PointerEventData eventData) => isPointerInside = true;
    public void OnPointerExit(PointerEventData eventData) => isPointerInside = false;

    private void OnSliderValueChanged(float rawValue)
    {
        int intVal = Mathf.RoundToInt(rawValue);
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

    private class SliderDragListener : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public System.Action<bool> onDragStateChanged;
        public void OnPointerDown(PointerEventData eventData) => onDragStateChanged?.Invoke(true);
        public void OnPointerUp(PointerEventData eventData) => onDragStateChanged?.Invoke(false);
    }
}