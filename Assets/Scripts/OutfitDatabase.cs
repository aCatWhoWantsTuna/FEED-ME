using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class MonsterOutfitSprites
{
    public Sprite normalSprite;
    public Sprite eat1Sprite;
    public Sprite eat2Sprite;
    public Sprite restSprite;
}

[Serializable]
public class OutfitData
{
    [Tooltip("Unique identifier for this outfit (e.g., 'normal', 'angel', 'pirate').")]
    public string id;

    [Tooltip("Display name shown in Inspector or optional UI.")]
    public string displayName;

    [Tooltip("Price in candy currency. Ignored when isDefault is true.")]
    public int price = 10;

    [Tooltip("If true, this outfit is owned by default and used as the fallback outfit.")]
    public bool isDefault = false;

    [Header("-- Pink (RedCandy) Monster Sprites --")]
    public MonsterOutfitSprites pinkSprites = new MonsterOutfitSprites();

    [Header("-- Blue (BlueCandy) Monster Sprites --")]
    public MonsterOutfitSprites blueSprites = new MonsterOutfitSprites();

    public MonsterOutfitSprites GetSpritesForColor(bool isBlue)
    {
        return isBlue ? blueSprites : pinkSprites;
    }

    public Sprite GetShopPreviewSprite()
    {
        return GetShopPreviewSprite(false);
    }

    public Sprite GetShopPreviewSprite(bool isBlue)
    {
        MonsterOutfitSprites primary = isBlue ? blueSprites : pinkSprites;
        MonsterOutfitSprites fallback = isBlue ? pinkSprites : blueSprites;

        if (primary != null && primary.normalSprite != null)
        {
            return primary.normalSprite;
        }
        return fallback != null ? fallback.normalSprite : null;
    }
}

/// <summary>
/// Central ScriptableObject registry holding all Dress-Up outfits and their monster sprites.
/// Stored at Assets/Resources/OutfitDatabase.asset for runtime access across scenes.
/// </summary>
[CreateAssetMenu(fileName = "OutfitDatabase", menuName = "FeedMe/Outfit Database", order = 1)]
public class OutfitDatabase : ScriptableObject
{
    public const string DefaultOutfitId = "normal";

    private static OutfitDatabase _instance;

    public static OutfitDatabase Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = Resources.Load<OutfitDatabase>("OutfitDatabase");
            }
            return _instance;
        }
    }

    [Header("-- Ordered Outfit List --")]
    public List<OutfitData> outfits = new List<OutfitData>();

    [Header("-- Optional Shared Shop Icons --")]
    [Tooltip("Candy currency icon used on price buttons and currency display (assign when artwork is ready).")]
    public Sprite candyCurrencyIcon;

    public OutfitData GetOutfitById(string id)
    {
        if (outfits == null || string.IsNullOrEmpty(id))
        {
            return null;
        }

        for (int i = 0; i < outfits.Count; i++)
        {
            if (outfits[i] != null && string.Equals(outfits[i].id, id, StringComparison.OrdinalIgnoreCase))
            {
                return outfits[i];
            }
        }
        return null;
    }

    public OutfitData GetDefaultOutfit()
    {
        if (outfits == null || outfits.Count == 0)
        {
            return null;
        }

        for (int i = 0; i < outfits.Count; i++)
        {
            if (outfits[i] != null && outfits[i].isDefault)
            {
                return outfits[i];
            }
        }

        OutfitData normal = GetOutfitById(DefaultOutfitId);
        return normal != null ? normal : outfits[0];
    }
}
