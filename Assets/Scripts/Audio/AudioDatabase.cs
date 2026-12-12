using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Named sound effect entry linking a lookup key to an AudioClip.
/// </summary>
[Serializable]
public struct Sound
{
    public string name;
    public AudioClip clip;
}

/// <summary>
/// Central ScriptableObject registry holding BGM settings and the shared Sound Effect library.
/// Stored at Assets/Resources/AudioDatabase.asset so AudioManager works consistently across all scenes
/// (including when launching Play Mode directly inside LevelEditor).
/// </summary>
[CreateAssetMenu(fileName = "AudioDatabase", menuName = "FeedMe/Audio Database", order = 2)]
public class AudioDatabase : ScriptableObject
{
    private static AudioDatabase _instance;

    /// <summary>
    /// Loads the shared AudioDatabase from Resources/AudioDatabase.
    /// </summary>
    public static AudioDatabase Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = Resources.Load<AudioDatabase>("AudioDatabase");
            }
            return _instance;
        }
    }

    [Header("-- Default BGM Settings --")]
    [Tooltip("Background music clip played automatically when the game starts.")]
    public AudioClip defaultBgmClip;

    [Range(0f, 1f)]
    [Tooltip("Default volume for the BGM AudioSource.")]
    public float defaultBgmVolume = 0.432f;

    [Tooltip("If true, defaultBgmClip starts playing automatically when AudioManager initializes.")]
    public bool playBgmOnStart = true;

    [Tooltip("If true, the BGM AudioSource loops continuously.")]
    public bool loopBgm = true;

    [Header("-- Ending Cutscene BGM --")]
    [Tooltip("Music clip faded in during the Ending cutscene scene (can also be overridden on EndingCutsceneController).")]
    public AudioClip endingBgmClip;

    [Range(0f, 1f)]
    [Tooltip("Target volume for the Ending cutscene music.")]
    public float endingBgmVolume = 0.5f;

    [Tooltip("If true, the Ending cutscene music loops after finishing.")]
    public bool loopEndingBgm = false;

    [Header("-- Default SFX Settings --")]
    [Range(0f, 1f)]
    [Tooltip("Default volume for the SFX AudioSource.")]
    public float defaultSfxVolume = 1f;

    [Header("-- Sound Effect Library --")]
    [Tooltip("Shared list of named sound effects accessible via AudioManager.instance.PlaySFX(name).")]
    public List<Sound> sounds = new List<Sound>();

    /// <summary>
    /// Looks up an AudioClip by name (exact match first, then case-insensitive fallback).
    /// </summary>
    public AudioClip GetClip(string soundName)
    {
        if (sounds == null || string.IsNullOrEmpty(soundName))
        {
            return null;
        }

        // Exact match pass
        for (int i = 0; i < sounds.Count; i++)
        {
            if (sounds[i].name == soundName && sounds[i].clip != null)
            {
                return sounds[i].clip;
            }
        }

        // Case-insensitive fallback pass
        for (int i = 0; i < sounds.Count; i++)
        {
            if (string.Equals(sounds[i].name, soundName, StringComparison.OrdinalIgnoreCase) &&
                sounds[i].clip != null)
            {
                return sounds[i].clip;
            }
        }

        return null;
    }

    /// <summary>
    /// Returns true if a sound entry with the specified name exists in this database.
    /// </summary>
    public bool HasSound(string soundName)
    {
        if (sounds == null || string.IsNullOrEmpty(soundName)) return false;
        for (int i = 0; i < sounds.Count; i++)
        {
            if (string.Equals(sounds[i].name, soundName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Adds a new sound entry or updates an existing entry with the same name.
    /// Returns true if the database was modified.
    /// </summary>
    public bool AddOrUpdateSound(string soundName, AudioClip clip)
    {
        if (string.IsNullOrWhiteSpace(soundName)) return false;
        if (sounds == null) sounds = new List<Sound>();

        string trimmed = soundName.Trim();
        for (int i = 0; i < sounds.Count; i++)
        {
            if (string.Equals(sounds[i].name, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                if (sounds[i].clip == clip && sounds[i].name == trimmed)
                {
                    return false;
                }
                Sound updated = sounds[i];
                updated.name = trimmed;
                if (clip != null)
                {
                    updated.clip = clip;
                }
                sounds[i] = updated;
                return true;
            }
        }

        sounds.Add(new Sound { name = trimmed, clip = clip });
        return true;
    }
}
