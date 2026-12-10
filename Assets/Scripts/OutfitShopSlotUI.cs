using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public enum OutfitSlotState
{
    Unowned,
    OwnedNotEquipped,
    Equipped
}

/// <summary>
/// Controls a single outfit item slot in the right-side Dress-Up shop grid.
/// Displays the outfit's normal preview sprite and its 3-state action button:
///   a) Unowned: price frame + candy icon + price number
///   b) Owned (not wearing): cloth get sprite (checkmark)
///   c) Wearing: cloth using sprite (brown t-shirt)
/// </summary>
public class OutfitShopSlotUI : MonoBehaviour
{
    [Header("-- Visual References --")]
    public Image previewImage;
    public Button previewClickButton;
    public Button actionButton;
    public Image actionButtonImage;

    [Header("-- Unowned Price Content --")]
    public GameObject priceContentGroup;
    public Image priceCandyIcon;
    public TextMeshProUGUI priceText;

    private OutfitData boundOutfit;
    private Action<OutfitData> clickCallback;

    public void Bind(
        OutfitData outfit,
        OutfitSlotState state,
        Sprite priceFrameSprite,
        Sprite clothGetSprite,
        Sprite clothUsingSprite,
        Sprite candyIconSprite,
        Action<OutfitData> onClicked,
        bool previewIsBlue = false)
    {
        boundOutfit = outfit;
        clickCallback = onClicked;

        if (previewImage != null)
        {
            previewImage.sprite = outfit != null ? outfit.GetShopPreviewSprite(previewIsBlue) : null;
            previewImage.preserveAspect = true;
            previewImage.enabled = previewImage.sprite != null;
        }

        if (actionButtonImage != null)
        {
            switch (state)
            {
                case OutfitSlotState.Unowned:
                    actionButtonImage.sprite = priceFrameSprite;
                    break;
                case OutfitSlotState.OwnedNotEquipped:
                    actionButtonImage.sprite = clothGetSprite;
                    break;
                case OutfitSlotState.Equipped:
                    actionButtonImage.sprite = clothUsingSprite;
                    break;
            }
            actionButtonImage.preserveAspect = true;
            actionButtonImage.color = Color.white;
        }

        bool showPrice = state == OutfitSlotState.Unowned && outfit != null;
        if (priceContentGroup != null)
        {
            priceContentGroup.SetActive(showPrice);
        }

        if (showPrice)
        {
            if (priceCandyIcon != null)
            {
                bool hasCandySprite = candyIconSprite != null;
                priceCandyIcon.sprite = candyIconSprite;
                priceCandyIcon.preserveAspect = true;
                priceCandyIcon.gameObject.SetActive(hasCandySprite);
            }

            if (priceText != null)
            {
                priceText.text = outfit.price.ToString();
            }
        }

        BindButton(actionButton);
        BindButton(previewClickButton);
    }

    private void BindButton(Button btn)
    {
        if (btn == null) return;
        btn.onClick.RemoveAllListeners();
        btn.onClick.AddListener(HandleClick);
    }

    private void HandleClick()
    {
        if (boundOutfit != null)
        {
            clickCallback?.Invoke(boundOutfit);
        }
    }
}
