using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Editor utility that scans Assets/Image/DressUp/Clothes and populates
/// Assets/Resources/OutfitDatabase.asset with all discovered outfits and their sprites.
/// </summary>
public static class OutfitDatabaseBuilder
{
    private const string ClothesRootFolder = "Assets/Image/DressUp/Clothes";
    private const string DatabaseAssetPath = "Assets/Resources/OutfitDatabase.asset";

    private static readonly Dictionary<string, int> DefaultPrices = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
    {
        { "normal", 0 },
        { "glasses", 10 },
        { "cat", 15 },
        { "grass_skirt", 15 },
        { "old", 20 },
        { "dino", 25 },
        { "pirate", 25 },
        { "rock", 30 },
        { "halloween", 30 },
        { "bishoujo", 35 },
        { "angel", 40 }
    };

    [MenuItem("Tools/Dress Up/Enable Alpha Hit Test on Normal Sprites (Read-Write)")]
    public static void EnableReadWriteOnNormalOutfitSprites()
    {
        if (!AssetDatabase.IsValidFolder(ClothesRootFolder))
        {
            Debug.LogError($"[OutfitDatabaseBuilder] Folder not found: {ClothesRootFolder}");
            return;
        }

        string[] textureGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { ClothesRootFolder });
        int updatedCount = 0;

        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (string guid in textureGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string fileName = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                if (!fileName.Contains("normal")) continue;

                TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;

                if (!importer.isReadable)
                {
                    importer.isReadable = true;
                    importer.SaveAndReimport();
                    updatedCount++;
                }
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }

        AssetDatabase.Refresh();
        Debug.Log($"[OutfitDatabaseBuilder] Enabled Read/Write on {updatedCount} normal outfit textures for shape-accurate UI clicking.");
    }

    [MenuItem("Tools/Dress Up/Fix All Outfit Sprite Pivots (BottomCenter)")]
    public static void FixAllOutfitSpritePivots()
    {
        if (!AssetDatabase.IsValidFolder(ClothesRootFolder))
        {
            Debug.LogError($"[OutfitDatabaseBuilder] Folder not found: {ClothesRootFolder}");
            return;
        }

        string[] textureGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { ClothesRootFolder });
        int updatedCount = 0;

        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (string guid in textureGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;

                TextureImporterSettings settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);

                bool changed = false;
                if (importer.textureType != TextureImporterType.Sprite)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    changed = true;
                }

                if (settings.spriteAlignment != (int)SpriteAlignment.BottomCenter)
                {
                    settings.spriteAlignment = (int)SpriteAlignment.BottomCenter;
                    settings.spritePivot = new Vector2(0.5f, 0f);
                    importer.SetTextureSettings(settings);
                    changed = true;
                }

                if (changed)
                {
                    importer.SaveAndReimport();
                    updatedCount++;
                }
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }

        AssetDatabase.Refresh();
        Debug.Log($"[OutfitDatabaseBuilder] Set Sprite Pivot to BottomCenter on {updatedCount} outfit textures (scanned {textureGuids.Length} total).");
    }

    [MenuItem("Tools/Dress Up/Step 1 - Generate or Update OutfitDatabase")]
    public static void GenerateOrUpdateOutfitDatabase()
    {
        if (!AssetDatabase.IsValidFolder(ClothesRootFolder))
        {
            Debug.LogError($"[OutfitDatabaseBuilder] Folder not found: {ClothesRootFolder}");
            return;
        }

        if (!AssetDatabase.IsValidFolder("Assets/Resources"))
        {
            AssetDatabase.CreateFolder("Assets", "Resources");
        }

        OutfitDatabase db = AssetDatabase.LoadAssetAtPath<OutfitDatabase>(DatabaseAssetPath);
        bool isNew = false;
        if (db == null)
        {
            db = ScriptableObject.CreateInstance<OutfitDatabase>();
            isNew = true;
        }

        // Preserve any custom prices or display names already tuned by the user
        Dictionary<string, OutfitData> existingById = new Dictionary<string, OutfitData>(StringComparer.OrdinalIgnoreCase);
        if (db.outfits != null)
        {
            foreach (OutfitData existing in db.outfits)
            {
                if (existing != null && !string.IsNullOrEmpty(existing.id))
                {
                    existingById[existing.id] = existing;
                }
            }
        }

        string[] subFolders = AssetDatabase.GetSubFolders(ClothesRootFolder);
        Array.Sort(subFolders, StringComparer.OrdinalIgnoreCase);

        // Place 'normal' first so the default outfit always appears at slot 0
        List<string> orderedFolders = new List<string>();
        foreach (string folder in subFolders)
        {
            string folderName = Path.GetFileName(folder);
            if (string.Equals(folderName, OutfitDatabase.DefaultOutfitId, StringComparison.OrdinalIgnoreCase))
            {
                orderedFolders.Insert(0, folder);
            }
            else
            {
                orderedFolders.Add(folder);
            }
        }

        List<OutfitData> rebuiltList = new List<OutfitData>();
        int warningCount = 0;

        foreach (string folder in orderedFolders)
        {
            string outfitId = Path.GetFileName(folder);
            bool isDefault = string.Equals(outfitId, OutfitDatabase.DefaultOutfitId, StringComparison.OrdinalIgnoreCase);

            OutfitData entry = existingById.TryGetValue(outfitId, out OutfitData prev) ? prev : new OutfitData();
            entry.id = outfitId;
            entry.isDefault = isDefault;

            if (string.IsNullOrEmpty(entry.displayName))
            {
                entry.displayName = FormatDisplayName(outfitId);
            }

            if (isDefault)
            {
                entry.price = 0;
            }
            else if (!existingById.ContainsKey(outfitId))
            {
                entry.price = DefaultPrices.TryGetValue(outfitId, out int defaultPrice) ? defaultPrice : 20;
            }

            entry.pinkSprites = LoadColorSprites(folder, isBlue: false, ref warningCount);
            entry.blueSprites = LoadColorSprites(folder, isBlue: true, ref warningCount);

            rebuiltList.Add(entry);
        }

        db.outfits = rebuiltList;

        if (isNew)
        {
            AssetDatabase.CreateAsset(db, DatabaseAssetPath);
        }
        else
        {
            EditorUtility.SetDirty(db);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Selection.activeObject = db;
        Debug.Log($"[OutfitDatabaseBuilder] {(isNew ? "Created" : "Updated")} {DatabaseAssetPath} with {rebuiltList.Count} outfits ({warningCount} missing-sprite warnings).");
    }

    private static MonsterOutfitSprites LoadColorSprites(string folderPath, bool isBlue, ref int warningCount)
    {
        MonsterOutfitSprites result = new MonsterOutfitSprites();
        string[] guids = AssetDatabase.FindAssets("t:Sprite", new[] { folderPath });

        foreach (string guid in guids)
        {
            string assetPath = AssetDatabase.GUIDToAssetPath(guid);
            string fileName = Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();

            bool matchesColor = isBlue
                ? fileName.EndsWith("blue") || fileName.Contains("-blue") || fileName.Contains("_blue")
                : fileName.EndsWith("red") || fileName.EndsWith("pink") || fileName.Contains("-red") || fileName.Contains("_pink") || fileName.Contains("-pink");

            if (!matchesColor) continue;

            Sprite sprite = LoadFirstSpriteAtPath(assetPath);
            if (sprite == null) continue;

            if (fileName.Contains("eat1"))
            {
                result.eat1Sprite = sprite;
            }
            else if (fileName.Contains("eat2"))
            {
                result.eat2Sprite = sprite;
            }
            else if (fileName.Contains("rest"))
            {
                result.restSprite = sprite;
            }
            else if (fileName.Contains("normal"))
            {
                result.normalSprite = sprite;
            }
        }

        string colorLabel = isBlue ? "blue" : "pink/red";
        if (result.normalSprite == null) { Debug.LogWarning($"[OutfitDatabaseBuilder] Missing normal ({colorLabel}) sprite in {folderPath}"); warningCount++; }
        if (result.eat1Sprite == null) { Debug.LogWarning($"[OutfitDatabaseBuilder] Missing eat1 ({colorLabel}) sprite in {folderPath}"); warningCount++; }
        if (result.eat2Sprite == null) { Debug.LogWarning($"[OutfitDatabaseBuilder] Missing eat2 ({colorLabel}) sprite in {folderPath}"); warningCount++; }
        if (result.restSprite == null) { Debug.LogWarning($"[OutfitDatabaseBuilder] Missing rest ({colorLabel}) sprite in {folderPath}"); warningCount++; }

        return result;
    }

    private static Sprite LoadFirstSpriteAtPath(string assetPath)
    {
        Sprite direct = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        if (direct != null) return direct;

        UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        foreach (UnityEngine.Object obj in subAssets)
        {
            if (obj is Sprite sprite) return sprite;
        }
        return null;
    }

    private static string FormatDisplayName(string rawId)
    {
        if (string.IsNullOrEmpty(rawId)) return string.Empty;
        string[] parts = rawId.Split(new[] { '_', '-' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i].Length > 0)
            {
                parts[i] = char.ToUpperInvariant(parts[i][0]) + parts[i].Substring(1);
            }
        }
        return string.Join(" ", parts);
    }
}
