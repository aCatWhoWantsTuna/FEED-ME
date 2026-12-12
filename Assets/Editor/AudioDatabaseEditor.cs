using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Custom Inspector for AudioDatabase providing one-click Edit Mode clip previewing
/// and syncing from a scene AudioManager.
/// </summary>
[CustomEditor(typeof(AudioDatabase))]
public class AudioDatabaseInspector : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        AudioDatabase db = (AudioDatabase)target;
        if (db == null) return;

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("Quick Audition (Edit Mode Preview)", EditorStyles.boldLabel);

        EditorGUILayout.BeginHorizontal();
        EditorGUI.BeginDisabledGroup(db.defaultBgmClip == null);
        if (GUILayout.Button("Play Default BGM", GUILayout.Height(24)))
        {
            AudioPreviewUtility.PlayClip(db.defaultBgmClip);
        }
        EditorGUI.EndDisabledGroup();

        if (GUILayout.Button("Stop Preview", GUILayout.Height(24)))
        {
            AudioPreviewUtility.StopAllClips();
        }
        EditorGUILayout.EndHorizontal();

        if (db.sounds != null && db.sounds.Count > 0)
        {
            EditorGUILayout.Space(4);
            int cols = 2;
            for (int i = 0; i < db.sounds.Count; i += cols)
            {
                EditorGUILayout.BeginHorizontal();
                for (int c = 0; c < cols; c++)
                {
                    int idx = i + c;
                    if (idx >= db.sounds.Count) break;

                    Sound s = db.sounds[idx];
                    string label = string.IsNullOrEmpty(s.name) ? $"[Unnamed #{idx}]" : s.name;
                    EditorGUI.BeginDisabledGroup(s.clip == null);
                    if (GUILayout.Button($"Play: {label}", GUILayout.Height(22)))
                    {
                        AudioPreviewUtility.PlayClip(s.clip);
                    }
                    EditorGUI.EndDisabledGroup();
                }
                EditorGUILayout.EndHorizontal();
            }
        }

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("Migration Tools", EditorStyles.boldLabel);
        if (GUILayout.Button("Import / Sync Sounds from Active Scene's AudioManager", GUILayout.Height(26)))
        {
            AudioDatabaseMenuTools.MigrateActiveSceneAudioManagerToDatabase(db);
        }
    }
}

/// <summary>
/// Custom Inspector for AudioManager linking directly to the shared AudioDatabase asset
/// and offering one-click migration of legacy scene-local sounds.
/// </summary>
[CustomEditor(typeof(AudioManager))]
public class AudioManagerInspector : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        AudioManager manager = (AudioManager)target;
        if (manager == null) return;

        AudioDatabase db = manager.ActiveDatabase;

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("Shared Audio Library (Cross-Scene)", EditorStyles.boldLabel);

        if (db != null)
        {
            EditorGUILayout.HelpBox(
                "AudioManager now reads from Assets/Resources/AudioDatabase.asset and auto-bootstraps in any scene (including LevelEditor). " +
                "Edit AudioDatabase.asset so all scenes share the same sound library.",
                MessageType.Info);

            GUI.backgroundColor = new Color(0.6f, 0.95f, 0.6f);
            if (GUILayout.Button("Open AudioDatabase Asset", GUILayout.Height(28)))
            {
                Selection.activeObject = db;
                EditorGUIUtility.PingObject(db);
            }
            GUI.backgroundColor = Color.white;

            int unmigratedCount = CountUnmigratedSounds(manager, db);
            if (unmigratedCount > 0)
            {
                EditorGUILayout.Space(4);
                EditorGUILayout.HelpBox(
                    $"This scene AudioManager has {unmigratedCount} sound(s) not yet synced into AudioDatabase.asset. " +
                    "Click below to copy them into AudioDatabase so LevelEditor can use them immediately.",
                    MessageType.Warning);

                GUI.backgroundColor = new Color(1f, 0.88f, 0.55f);
                if (GUILayout.Button("Migrate Scene Sounds to AudioDatabase", GUILayout.Height(26)))
                {
                    AudioDatabaseMenuTools.MigrateAudioManagerToDatabase(manager, db);
                }
                GUI.backgroundColor = Color.white;
            }
        }
        else
        {
            EditorGUILayout.HelpBox(
                "No AudioDatabase found at Assets/Resources/AudioDatabase.asset. Click below to create it and import sounds from this AudioManager.",
                MessageType.Warning);

            GUI.backgroundColor = new Color(0.6f, 0.95f, 0.6f);
            if (GUILayout.Button("Create AudioDatabase & Migrate Sounds", GUILayout.Height(28)))
            {
                AudioDatabase created = AudioDatabaseMenuTools.GetOrCreateAudioDatabase();
                AudioDatabaseMenuTools.MigrateAudioManagerToDatabase(manager, created);
                Selection.activeObject = created;
                EditorGUIUtility.PingObject(created);
            }
            GUI.backgroundColor = Color.white;
        }
    }

    private static int CountUnmigratedSounds(AudioManager manager, AudioDatabase db)
    {
        if (manager == null || db == null || manager.sounds == null) return 0;
        int missing = 0;
        for (int i = 0; i < manager.sounds.Length; i++)
        {
            Sound s = manager.sounds[i];
            if (string.IsNullOrWhiteSpace(s.name)) continue;

            AudioClip existing = db.GetClip(s.name.Trim());
            if (!db.HasSound(s.name.Trim()) || (s.clip != null && existing != s.clip))
            {
                missing++;
            }
        }
        return missing;
    }
}

/// <summary>
/// Editor menu helpers for opening and syncing Assets/Resources/AudioDatabase.asset.
/// </summary>
public static class AudioDatabaseMenuTools
{
    public const string DatabaseAssetPath = "Assets/Resources/AudioDatabase.asset";

    [MenuItem("Tools/Audio/Open AudioDatabase")]
    public static void OpenAudioDatabase()
    {
        AudioDatabase db = GetOrCreateAudioDatabase();
        if (db != null)
        {
            Selection.activeObject = db;
            EditorGUIUtility.PingObject(db);
        }
    }

    [MenuItem("Tools/Audio/Migrate Active Scene AudioManager -> AudioDatabase")]
    public static void MigrateActiveSceneMenu()
    {
        AudioDatabase db = GetOrCreateAudioDatabase();
        MigrateActiveSceneAudioManagerToDatabase(db);
    }

    public static AudioDatabase GetOrCreateAudioDatabase()
    {
        AudioDatabase db = AssetDatabase.LoadAssetAtPath<AudioDatabase>(DatabaseAssetPath);
        if (db != null) return db;

        if (!AssetDatabase.IsValidFolder("Assets/Resources"))
        {
            AssetDatabase.CreateFolder("Assets", "Resources");
        }

        db = ScriptableObject.CreateInstance<AudioDatabase>();
        AssetDatabase.CreateAsset(db, DatabaseAssetPath);
        AssetDatabase.SaveAssets();
        Debug.Log($"[AudioDatabaseMenuTools] Created AudioDatabase at {DatabaseAssetPath}");
        return db;
    }

    public static void MigrateActiveSceneAudioManagerToDatabase(AudioDatabase db)
    {
        AudioManager manager = UnityEngine.Object.FindAnyObjectByType<AudioManager>();
        if (manager == null)
        {
            EditorUtility.DisplayDialog(
                "No AudioManager in Active Scene",
                "Open a scene that contains an AudioManager (such as Menu), then run this migration again.",
                "OK");
            return;
        }

        MigrateAudioManagerToDatabase(manager, db);
    }

    public static void MigrateAudioManagerToDatabase(AudioManager manager, AudioDatabase db)
    {
        if (manager == null || db == null) return;

        Undo.RecordObject(db, "Migrate AudioManager Sounds to AudioDatabase");
        Undo.RecordObject(manager, "Link AudioDatabase");

        int syncedCount = 0;

        if (manager.bgmSource != null)
        {
            if (manager.bgmSource.clip != null)
            {
                db.defaultBgmClip = manager.bgmSource.clip;
            }
            db.defaultBgmVolume = manager.bgmSource.volume;
            db.loopBgm = manager.bgmSource.loop;
            db.playBgmOnStart = manager.bgmSource.playOnAwake;
        }

        if (manager.sfxSource != null)
        {
            db.defaultSfxVolume = manager.sfxSource.volume;
        }

        if (manager.sounds != null)
        {
            for (int i = 0; i < manager.sounds.Length; i++)
            {
                Sound s = manager.sounds[i];
                if (string.IsNullOrWhiteSpace(s.name)) continue;
                if (db.AddOrUpdateSound(s.name, s.clip))
                {
                    syncedCount++;
                }
            }
        }

        manager.audioDatabase = db;
        EditorUtility.SetDirty(db);
        EditorUtility.SetDirty(manager);
        AssetDatabase.SaveAssets();

        Debug.Log($"[AudioDatabaseMenuTools] Synced {syncedCount} sound(s) and BGM settings from '{manager.gameObject.name}' into {DatabaseAssetPath}.");
    }
}

/// <summary>
/// Safe reflection wrapper for UnityEditor.AudioUtil to audition AudioClips in Edit Mode.
/// </summary>
public static class AudioPreviewUtility
{
    private static Type GetAudioUtilType()
    {
        Assembly editorAssembly = typeof(AudioImporter).Assembly;
        return editorAssembly.GetType("UnityEditor.AudioUtil");
    }

    public static void PlayClip(AudioClip clip)
    {
        if (clip == null) return;

        try
        {
            StopAllClips();
            Type audioUtil = GetAudioUtilType();
            if (audioUtil == null) return;

            MethodInfo playMethod = audioUtil.GetMethod(
                "PlayPreviewClip",
                BindingFlags.Static | BindingFlags.Public,
                null,
                new[] { typeof(AudioClip), typeof(int), typeof(bool) },
                null);

            if (playMethod != null)
            {
                playMethod.Invoke(null, new object[] { clip, 0, false });
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[AudioPreviewUtility] Could not preview clip '{clip.name}': {ex.Message}");
        }
    }

    public static void StopAllClips()
    {
        try
        {
            Type audioUtil = GetAudioUtilType();
            if (audioUtil == null) return;

            MethodInfo stopMethod = audioUtil.GetMethod(
                "StopAllPreviewClips",
                BindingFlags.Static | BindingFlags.Public,
                null,
                Type.EmptyTypes,
                null);

            if (stopMethod != null)
            {
                stopMethod.Invoke(null, null);
            }
        }
        catch
        {
            // Ignore preview cleanup failures
        }
    }
}
