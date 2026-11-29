using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Manages the Dress-Up shop UI in the Menu scene:
/// - Left preview showing both Pink & Blue monsters in the currently equipped outfit (normal state)
/// - Top-right currency counter
/// - Right scrollable 3-column grid of all outfits from OutfitDatabase
/// - Center purchase confirmation popup for unowned outfits
/// </summary>
public class DressUpShopUI : MonoBehaviour
{
    [Header("-- Data & State Sprites --")]
    [Tooltip("Optional explicit OutfitDatabase reference. Falls back to OutfitDatabase.Instance (Resources/OutfitDatabase).")]
    public OutfitDatabase outfitDatabase;
    public Sprite priceFrameSprite;
    public Sprite clothGetSprite;
    public Sprite clothUsingSprite;
    [Tooltip("Optional candy currency icon. Falls back to OutfitDatabase.candyCurrencyIcon if left empty.")]
    public Sprite candyIconSprite;

    [Header("-- Currency Display --")]
    public Image currencyIconImage;
    public TextMeshProUGUI currencyAmountText;

    [Header("-- Left Monster Preview (Normal State) --")]
    public Image leftPinkMonsterPreview;
    public Image leftBlueMonsterPreview;

    [Header("-- Right Shop Grid --")]
    public Transform shopGridContent;
    public OutfitShopSlotUI slotTemplate;
    public ScrollRect shopScrollRect;

    [Header("-- Purchase Confirmation Popup --")]
    public GameObject buyingWindowOverlay;
    public Image popupPinkMonsterPreview;
    public Image popupBlueMonsterPreview;
    public TextMeshProUGUI popupPriceValueText;
    public Button popupCloseButton;
    public Button popupBuyButton;
    public Button popupBackdropButton;

    private readonly List<OutfitShopSlotUI> spawnedSlots = new List<OutfitShopSlotUI>();
    private OutfitData pendingPurchaseOutfit;
    private bool popupListenersBound = false;

    private OutfitDatabase ActiveDatabase
    {
        get
        {
            if (outfitDatabase == null)
            {
                outfitDatabase = OutfitDatabase.Instance;
            }
            return outfitDatabase;
        }
    }

    private Sprite ActiveCandyIcon
    {
        get
        {
            if (candyIconSprite != null) return candyIconSprite;
            OutfitDatabase db = ActiveDatabase;
            return db != null ? db.candyCurrencyIcon : null;
        }
    }

    private void Awake()
    {
        BindPopupListeners();
        if (slotTemplate != null)
        {
            slotTemplate.gameObject.SetActive(false);
        }
        if (buyingWindowOverlay != null)
        {
            buyingWindowOverlay.SetActive(false);
        }
    }

    private void OnEnable()
    {
        BindPopupListeners();
        CloseBuyingWindow();
        RefreshUI();
    }

    private void BindPopupListeners()
    {
        if (popupListenersBound) return;
        popupListenersBound = true;

        if (popupCloseButton != null)
        {
            popupCloseButton.onClick.RemoveAllListeners();
            popupCloseButton.onClick.AddListener(CloseBuyingWindow);
        }

        if (popupBackdropButton != null)
        {
            popupBackdropButton.onClick.RemoveAllListeners();
            popupBackdropButton.onClick.AddListener(CloseBuyingWindow);
        }

        if (popupBuyButton != null)
        {
            popupBuyButton.onClick.RemoveAllListeners();
            popupBuyButton.onClick.AddListener(OnConfirmBuyClicked);
        }
    }

    /// <summary>
    /// Refreshes currency text, left monster previews, and all right-side outfit slots.
    /// </summary>
    public void RefreshUI()
    {
        OutfitDatabase db = ActiveDatabase;

        RefreshCurrencyUI();

        if (db == null || db.outfits == null || db.outfits.Count == 0)
        {
            Debug.LogWarning("[DressUpShopUI] OutfitDatabase is missing or empty. Run 'Tools/Dress Up/Step 1 - Generate or Update OutfitDatabase'.");
            return;
        }

        string equippedId = ResolveValidEquippedOutfitId(db);
        OutfitData equippedOutfit = db.GetOutfitById(equippedId) ?? db.GetDefaultOutfit();

        UpdateMonsterPreviewPair(equippedOutfit, leftPinkMonsterPreview, leftBlueMonsterPreview);
        RebuildOrRefreshSlots(db, equippedId);
    }

    private string ResolveValidEquippedOutfitId(OutfitDatabase db)
    {
        string savedId = PlayerProgressManager.GetEquippedOutfitId();
        OutfitData found = db.GetOutfitById(savedId);
        if (found != null && (found.isDefault || PlayerProgressManager.IsOutfitOwned(found.id)))
        {
            return found.id;
        }

        OutfitData fallback = db.GetDefaultOutfit();
        string fallbackId = fallback != null ? fallback.id : OutfitDatabase.DefaultOutfitId;
        PlayerProgressManager.SetEquippedOutfitId(fallbackId);
        return fallbackId;
    }

    private void RefreshCurrencyUI()
    {
        if (currencyAmountText != null)
        {
            currencyAmountText.text = PlayerProgressManager.GetTotalCurrency().ToString();
        }

        if (currencyIconImage != null)
        {
            Sprite icon = ActiveCandyIcon;
            if (icon != null)
            {
                currencyIconImage.sprite = icon;
                currencyIconImage.preserveAspect = true;
                currencyIconImage.enabled = true;
            }
            else
            {
                currencyIconImage.enabled = currencyIconImage.sprite != null;
            }
        }
    }

    private void UpdateMonsterPreviewPair(OutfitData outfit, Image pinkTarget, Image blueTarget)
    {
        if (outfit == null) return;

        if (pinkTarget != null)
        {
            Sprite pinkSprite = outfit.pinkSprites != null ? outfit.pinkSprites.normalSprite : null;
            pinkTarget.sprite = pinkSprite;
            pinkTarget.preserveAspect = true;
            pinkTarget.enabled = pinkSprite != null;
        }

        if (blueTarget != null)
        {
            Sprite blueSprite = outfit.blueSprites != null ? outfit.blueSprites.normalSprite : null;
            blueTarget.sprite = blueSprite;
            blueTarget.preserveAspect = true;
            blueTarget.enabled = blueSprite != null;
        }
    }

    private void RebuildOrRefreshSlots(OutfitDatabase db, string equippedId)
    {
        if (shopGridContent == null || slotTemplate == null) return;

        slotTemplate.gameObject.SetActive(false);

        // Remove any destroyed references from our tracking list
        for (int i = spawnedSlots.Count - 1; i >= 0; i--)
        {
            if (spawnedSlots[i] == null)
            {
                spawnedSlots.RemoveAt(i);
            }
        }

        // Adopt any pre-existing OutfitShopSlotUI children already under shopGridContent
        // (prevents duplicate slots if slots were saved in the scene from Play Mode)
        for (int i = 0; i < shopGridContent.childCount; i++)
        {
            Transform child = shopGridContent.GetChild(i);
            if (child == null || child == slotTemplate.transform) continue;

            OutfitShopSlotUI existingSlot = child.GetComponent<OutfitShopSlotUI>();
            if (existingSlot != null && !spawnedSlots.Contains(existingSlot))
            {
                spawnedSlots.Add(existingSlot);
            }
        }

        int count = db.outfits.Count;
        while (spawnedSlots.Count < count)
        {
            OutfitShopSlotUI instance = Instantiate(slotTemplate, shopGridContent);
            instance.gameObject.SetActive(true);
            spawnedSlots.Add(instance);
        }

        Sprite candySprite = ActiveCandyIcon;

        for (int i = 0; i < spawnedSlots.Count; i++)
        {
            if (i >= count || db.outfits[i] == null)
            {
                spawnedSlots[i].gameObject.SetActive(false);
                continue;
            }

            OutfitData outfit = db.outfits[i];
            spawnedSlots[i].gameObject.SetActive(true);
            spawnedSlots[i].name = $"OutfitSlot_{outfit.id}";

            bool isOwned = outfit.isDefault || PlayerProgressManager.IsOutfitOwned(outfit.id);
            bool isEquipped = isOwned && string.Equals(outfit.id, equippedId, System.StringComparison.OrdinalIgnoreCase);

            OutfitSlotState state = isEquipped
                ? OutfitSlotState.Equipped
                : (isOwned ? OutfitSlotState.OwnedNotEquipped : OutfitSlotState.Unowned);

            spawnedSlots[i].Bind(
                outfit,
                state,
                priceFrameSprite,
                clothGetSprite,
                clothUsingSprite,
                candySprite,
                OnSlotClicked);
        }
    }

    private void OnSlotClicked(OutfitData outfit)
    {
        if (outfit == null) return;

        bool isOwned = outfit.isDefault || PlayerProgressManager.IsOutfitOwned(outfit.id);
        if (isOwned)
        {
            PlayerProgressManager.SetEquippedOutfitId(outfit.id);
            RefreshUI();
        }
        else
        {
            OpenBuyingWindow(outfit);
        }
    }

    public void OpenBuyingWindow(OutfitData outfit)
    {
        if (outfit == null || buyingWindowOverlay == null) return;

        pendingPurchaseOutfit = outfit;
        UpdateMonsterPreviewPair(outfit, popupPinkMonsterPreview, popupBlueMonsterPreview);

        if (popupPriceValueText != null)
        {
            popupPriceValueText.text = outfit.price.ToString();
        }

        if (popupBuyButton != null)
        {
            bool canAfford = PlayerProgressManager.GetTotalCurrency() >= outfit.price;
            popupBuyButton.interactable = canAfford;

            Image buyImg = popupBuyButton.GetComponent<Image>();
            if (buyImg != null)
            {
                buyImg.color = canAfford ? Color.white : new Color(0.75f, 0.75f, 0.75f, 0.6f);
            }
        }

        buyingWindowOverlay.SetActive(true);
        buyingWindowOverlay.transform.SetAsLastSibling();
    }

    public void CloseBuyingWindow()
    {
        pendingPurchaseOutfit = null;
        if (buyingWindowOverlay != null)
        {
            buyingWindowOverlay.SetActive(false);
        }
    }

    private void OnConfirmBuyClicked()
    {
        if (pendingPurchaseOutfit == null) return;

        if (PlayerProgressManager.TryPurchaseOutfit(pendingPurchaseOutfit.id, pendingPurchaseOutfit.price))
        {
            PlayerProgressManager.SetEquippedOutfitId(pendingPurchaseOutfit.id);
            CloseBuyingWindow();
            RefreshUI();
        }
        else
        {
            // Refresh button state in case currency changed
            OpenBuyingWindow(pendingPurchaseOutfit);
        }
    }
}
