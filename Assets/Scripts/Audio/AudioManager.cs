using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Persistent cross-scene audio controller for BGM and SFX playback.
/// Reads clips from the shared Resources/AudioDatabase asset and auto-bootstraps
/// even when Play Mode starts directly in LevelEditor (without passing through Menu).
/// </summary>
public class AudioManager : MonoBehaviour
{
    private static AudioManager _instance;
    private static bool isQuitting = false;

    /// <summary>
    /// Global singleton accessor. Automatically creates an AudioManager backed by AudioDatabase
    /// if none exists yet during Play Mode.
    /// </summary>
    public static AudioManager instance
    {
        get
        {
            if (_instance == null && !isQuitting && Application.isPlaying)
            {
                EnsureInstanceExists();
            }
            return _instance;
        }
    }

    [Header("-- Shared Audio Database --")]
    [Tooltip("Shared sound library asset (auto-loaded from Resources/AudioDatabase if left empty).")]
    public AudioDatabase audioDatabase;

    [Header("-- Legacy Scene Sound Library (Fallback) --")]
    [Tooltip("Optional scene-local fallback sounds. Prefer editing Assets/Resources/AudioDatabase.asset so all scenes share the same library.")]
    public Sound[] sounds;

    [Header("-- Audio Sources --")]
    public AudioSource bgmSource;
    public AudioSource sfxSource;

    private Coroutine fadeCoroutine;
    private float defaultBgmVolume = 0.432f;

    public AudioDatabase ActiveDatabase
    {
        get
        {
            if (audioDatabase == null)
            {
                audioDatabase = AudioDatabase.Instance;
            }
            return audioDatabase;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        _instance = null;
        isQuitting = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoBootstrapAfterSceneLoad()
    {
        if (!isQuitting)
        {
            EnsureInstanceExists();
        }
    }

    /// <summary>
    /// Ensures a single persistent AudioManager instance exists in the active game session.
    /// </summary>
    public static AudioManager EnsureInstanceExists()
    {
        if (_instance != null)
        {
            return _instance;
        }

        AudioManager existing = FindAnyObjectByType<AudioManager>();
        if (existing != null)
        {
            existing.InitializeSingleton();
            return _instance;
        }

        GameObject go = new GameObject("AudioManager");
        AudioManager manager = go.AddComponent<AudioManager>();
        manager.InitializeSingleton();
        return _instance;
    }

    void Awake()
    {
        InitializeSingleton();
    }

    void OnEnable()
    {
        if (_instance == this)
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
        }
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    void OnApplicationQuit()
    {
        isQuitting = true;
    }

    void OnDestroy()
    {
        if (_instance == this)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            _instance = null;
        }
    }

    private void InitializeSingleton()
    {
        if (_instance == this)
        {
            return;
        }

        if (_instance != null && _instance != this)
        {
            // Keep the already-running persistent instance; destroy duplicate scene object
            Destroy(gameObject);
            return;
        }

        _instance = this;
        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);

        EnsureAudioSources();
        ApplyDatabaseDefaults();
    }

    private void EnsureAudioSources()
    {
        AudioSource[] existingSources = GetComponents<AudioSource>();

        if (bgmSource == null)
        {
            bgmSource = existingSources.Length > 0 ? existingSources[0] : gameObject.AddComponent<AudioSource>();
        }

        if (sfxSource == null)
        {
            if (existingSources.Length > 1 && existingSources[1] != bgmSource)
            {
                sfxSource = existingSources[1];
            }
            else
            {
                sfxSource = gameObject.AddComponent<AudioSource>();
            }
        }
    }

    private void ApplyDatabaseDefaults()
    {
        AudioDatabase db = ActiveDatabase;
        if (db != null)
        {
            defaultBgmVolume = db.defaultBgmVolume;

            if (bgmSource != null)
            {
                bgmSource.loop = db.loopBgm;
                if (bgmSource.clip == null && db.defaultBgmClip != null)
                {
                    bgmSource.clip = db.defaultBgmClip;
                    bgmSource.volume = db.defaultBgmVolume;
                    bgmSource.playOnAwake = db.playBgmOnStart;
                    if (db.playBgmOnStart && !bgmSource.isPlaying)
                    {
                        bgmSource.Play();
                    }
                }
                else if (bgmSource.clip != null)
                {
                    defaultBgmVolume = bgmSource.volume;
                }
            }

            if (sfxSource != null)
            {
                sfxSource.playOnAwake = false;
                sfxSource.loop = false;
                sfxSource.volume = db.defaultSfxVolume;
            }
        }
        else if (bgmSource != null)
        {
            defaultBgmVolume = bgmSource.volume;
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // If BGM was previously faded out (e.g., on the final level), resume it when returning to the Main Menu
        if (scene.name == LevelController.MainMenuSceneName && bgmSource != null && !bgmSource.isPlaying)
        {
            AudioDatabase db = ActiveDatabase;
            if (db != null && db.playBgmOnStart)
            {
                if (fadeCoroutine != null)
                {
                    StopCoroutine(fadeCoroutine);
                    fadeCoroutine = null;
                }

                bgmSource.volume = defaultBgmVolume;
                if (bgmSource.clip == null && db.defaultBgmClip != null)
                {
                    bgmSource.clip = db.defaultBgmClip;
                }
                if (bgmSource.clip != null)
                {
                    bgmSource.Play();
                }
            }
        }
    }

    public void PlayBGM(AudioClip bgmClip)
    {
        if (bgmClip == null) return;
        EnsureAudioSources();

        if (fadeCoroutine != null)
        {
            StopCoroutine(fadeCoroutine);
            fadeCoroutine = null;
        }

        bgmSource.volume = defaultBgmVolume;
        if (bgmSource.clip != bgmClip || !bgmSource.isPlaying)
        {
            bgmSource.clip = bgmClip;
            bgmSource.Play();
        }
    }

    /// <summary>
    /// Plays a named sound effect from AudioDatabase (with fallback to scene-local sounds array).
    /// Kept as a single-parameter overload so UnityEvent bindings in Inspectors remain compatible.
    /// </summary>
    public void PlaySFX(string sound_name)
    {
        PlaySFX(sound_name, 1f);
    }

    /// <summary>
    /// Plays a named sound effect with an explicit volume multiplier.
    /// </summary>
    public void PlaySFX(string sound_name, float volumeScale)
    {
        if (string.IsNullOrEmpty(sound_name)) return;
        EnsureAudioSources();

        AudioClip clip = ResolveClip(sound_name);
        if (clip != null)
        {
            sfxSource.PlayOneShot(clip, Mathf.Clamp01(volumeScale));
            return;
        }

        Debug.LogWarning($"[AudioManager] Sound '{sound_name}' was not found in AudioDatabase or local sound library.");
    }

    /// <summary>
    /// Plays an AudioClip directly through the SFX AudioSource.
    /// </summary>
    public void PlaySFX(AudioClip clip, float volumeScale = 1f)
    {
        if (clip == null) return;
        EnsureAudioSources();
        sfxSource.PlayOneShot(clip, Mathf.Clamp01(volumeScale));
    }

    private AudioClip ResolveClip(string soundName)
    {
        // 1. Primary lookup: shared Resources/AudioDatabase
        AudioDatabase db = ActiveDatabase;
        if (db != null)
        {
            AudioClip dbClip = db.GetClip(soundName);
            if (dbClip != null)
            {
                return dbClip;
            }
        }

        // 2. Fallback lookup: legacy scene-local sounds array
        if (sounds != null)
        {
            for (int i = 0; i < sounds.Length; i++)
            {
                if (sounds[i].name == soundName && sounds[i].clip != null)
                {
                    return sounds[i].clip;
                }
            }
            for (int i = 0; i < sounds.Length; i++)
            {
                if (string.Equals(sounds[i].name, soundName, System.StringComparison.OrdinalIgnoreCase) &&
                    sounds[i].clip != null)
                {
                    return sounds[i].clip;
                }
            }
        }

        return null;
    }

    public void StopBGM()
    {
        if (fadeCoroutine != null)
        {
            StopCoroutine(fadeCoroutine);
            fadeCoroutine = null;
        }

        if (bgmSource != null)
        {
            bgmSource.Stop();
            bgmSource.volume = defaultBgmVolume;
        }
    }

    public void FadeOutBGM(float duration)
    {
        if (bgmSource == null || !bgmSource.isPlaying) return;

        if (fadeCoroutine != null)
        {
            StopCoroutine(fadeCoroutine);
        }
        fadeCoroutine = StartCoroutine(FadeOutRoutine(duration));
    }

    private IEnumerator FadeOutRoutine(float duration)
    {
        float startVolume = bgmSource.volume;
        float safeDuration = Mathf.Max(0.01f, duration);
        float time = 0f;

        while (time < safeDuration)
        {
            time += Time.unscaledDeltaTime;
            bgmSource.volume = Mathf.Lerp(startVolume, 0f, time / safeDuration);
            yield return null;
        }

        bgmSource.Stop();
        bgmSource.volume = defaultBgmVolume;
        fadeCoroutine = null;
    }
}
