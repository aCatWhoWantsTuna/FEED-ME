using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Persistent cross-scene audio controller for BGM and SFX playback.
/// Applies a global MasterVolume multiplier (0~1, saved via PlayerPrefs) on top of AudioDatabase volumes.
/// </summary>
public class AudioManager : MonoBehaviour
{
    private const string MasterVolumePrefKey = "FeedMe_MasterVolume";

    private static AudioManager _instance;
    private static bool isQuitting = false;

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
    public Sound[] sounds;

    [Header("-- Audio Sources --")]
    public AudioSource bgmSource;
    public AudioSource sfxSource;

    private Coroutine fadeCoroutine;
    private AudioClip pendingFadeTargetClip;

    private float defaultBgmVolume = 0.432f;
    private float currentBaseBgmVolume = 0.432f;
    private float baseSfxVolume = 1f;
    private float masterVolume = 1f;

    /// <summary>
    /// Global volume multiplier in [0, 1] controlled by the Menu volume slider.
    /// </summary>
    public float MasterVolume => masterVolume;

    /// <summary>
    /// Global volume in integer percent [0, 100].
    /// </summary>
    public int MasterVolumePercent => Mathf.RoundToInt(masterVolume * 100f);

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
            Destroy(gameObject);
            return;
        }

        _instance = this;
        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);

        masterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MasterVolumePrefKey, 1f));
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
            currentBaseBgmVolume = defaultBgmVolume;
            baseSfxVolume = db.defaultSfxVolume;

            if (bgmSource != null)
            {
                bgmSource.loop = db.loopBgm;
                if (bgmSource.clip == null && db.defaultBgmClip != null)
                {
                    bgmSource.clip = db.defaultBgmClip;
                    bgmSource.volume = currentBaseBgmVolume * masterVolume;
                    bgmSource.playOnAwake = db.playBgmOnStart;
                    if (db.playBgmOnStart && !bgmSource.isPlaying)
                    {
                        bgmSource.Play();
                    }
                }
                else if (bgmSource.clip != null)
                {
                    defaultBgmVolume = bgmSource.volume;
                    currentBaseBgmVolume = defaultBgmVolume;
                    bgmSource.volume = currentBaseBgmVolume * masterVolume;
                }
            }

            if (sfxSource != null)
            {
                sfxSource.playOnAwake = false;
                sfxSource.loop = false;
                sfxSource.volume = baseSfxVolume * masterVolume;
            }
        }
        else
        {
            if (bgmSource != null)
            {
                defaultBgmVolume = bgmSource.volume;
                currentBaseBgmVolume = defaultBgmVolume;
                bgmSource.volume = currentBaseBgmVolume * masterVolume;
            }
            if (sfxSource != null)
            {
                baseSfxVolume = sfxSource.volume;
                sfxSource.volume = baseSfxVolume * masterVolume;
            }
        }
    }

    /// <summary>
    /// Sets the global master volume using a 0~100 slider value and persists it.
    /// </summary>
    public void SetMasterVolumeFromPercent(float percent0To100)
    {
        SetMasterVolume(Mathf.Clamp01(percent0To100 / 100f));
    }

    /// <summary>
    /// Sets the global master volume multiplier [0, 1], updates active AudioSources immediately, and saves it.
    /// </summary>
    public void SetMasterVolume(float normalized0To1)
    {
        masterVolume = Mathf.Clamp01(normalized0To1);
        PlayerPrefs.SetFloat(MasterVolumePrefKey, masterVolume);
        PlayerPrefs.Save();

        EnsureAudioSources();

        // Update BGM immediately if not currently mid-fade (fade routine reads masterVolume dynamically)
        if (bgmSource != null && fadeCoroutine == null)
        {
            bgmSource.volume = currentBaseBgmVolume * masterVolume;
        }

        if (sfxSource != null)
        {
            sfxSource.volume = baseSfxVolume * masterVolume;
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == LevelController.MainMenuSceneName && bgmSource != null)
        {
            AudioDatabase db = ActiveDatabase;
            if (db != null && db.playBgmOnStart && db.defaultBgmClip != null)
            {
                bool isAlreadyTransitioningToDefault = fadeCoroutine != null && pendingFadeTargetClip == db.defaultBgmClip;
                bool isPlayingDefault = bgmSource.isPlaying && bgmSource.clip == db.defaultBgmClip;
                if (!isPlayingDefault && !isAlreadyTransitioningToDefault)
                {
                    FadeInDefaultBGM(0.6f, 1.0f);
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

        currentBaseBgmVolume = defaultBgmVolume;
        bgmSource.volume = currentBaseBgmVolume * masterVolume;
        if (bgmSource.clip != bgmClip || !bgmSource.isPlaying)
        {
            bgmSource.clip = bgmClip;
            bgmSource.Play();
        }
    }

    public void FadeOutThenFadeInBGM(
        AudioClip newClip,
        float fadeOutDuration,
        float fadeInDuration,
        float targetVolume = -1f,
        bool loop = false,
        float silenceGap = 0f)
    {
        EnsureAudioSources();
        if (bgmSource == null) return;

        if (fadeCoroutine != null)
        {
            StopCoroutine(fadeCoroutine);
        }

        float resolvedBaseTargetVol = targetVolume >= 0f ? Mathf.Clamp01(targetVolume) : defaultBgmVolume;
        currentBaseBgmVolume = resolvedBaseTargetVol;
        pendingFadeTargetClip = newClip;
        fadeCoroutine = StartCoroutine(FadeOutThenFadeInRoutine(
            newClip,
            fadeOutDuration,
            fadeInDuration,
            resolvedBaseTargetVol,
            loop,
            silenceGap));
    }

    public void FadeInDefaultBGM(float fadeOutCurrentDuration = 0.6f, float fadeInDuration = 1.0f)
    {
        AudioDatabase db = ActiveDatabase;
        if (db == null || db.defaultBgmClip == null) return;

        FadeOutThenFadeInBGM(
            db.defaultBgmClip,
            fadeOutCurrentDuration,
            fadeInDuration,
            db.defaultBgmVolume,
            db.loopBgm,
            0f);
    }

    private IEnumerator FadeOutThenFadeInRoutine(
        AudioClip newClip,
        float fadeOutDuration,
        float fadeInDuration,
        float baseTargetVolume,
        bool loop,
        float silenceGap)
    {
        if (bgmSource.isPlaying && bgmSource.volume > 0.001f)
        {
            float startVol = bgmSource.volume;
            float safeOut = Mathf.Max(0.01f, fadeOutDuration);
            float t = 0f;
            while (t < safeOut)
            {
                t += Time.unscaledDeltaTime;
                bgmSource.volume = Mathf.Lerp(startVol, 0f, t / safeOut);
                yield return null;
            }
        }

        bgmSource.Stop();
        bgmSource.volume = 0f;

        if (silenceGap > 0f)
        {
            yield return new WaitForSecondsRealtime(silenceGap);
        }

        if (newClip != null)
        {
            bgmSource.clip = newClip;
            bgmSource.loop = loop;
            bgmSource.volume = 0f;
            bgmSource.Play();

            float safeIn = Mathf.Max(0.01f, fadeInDuration);
            float t = 0f;
            while (t < safeIn)
            {
                t += Time.unscaledDeltaTime;
                bgmSource.volume = Mathf.Lerp(0f, baseTargetVolume * masterVolume, t / safeIn);
                yield return null;
            }

            bgmSource.volume = baseTargetVolume * masterVolume;
        }
        else
        {
            currentBaseBgmVolume = defaultBgmVolume;
            bgmSource.volume = currentBaseBgmVolume * masterVolume;
        }

        pendingFadeTargetClip = null;
        fadeCoroutine = null;
    }

    public void PlaySFX(string sound_name)
    {
        PlaySFX(sound_name, 1f);
    }

    public void PlaySFX(string sound_name, float volumeScale)
    {
        if (string.IsNullOrEmpty(sound_name)) return;
        EnsureAudioSources();

        sfxSource.volume = baseSfxVolume * masterVolume;
        AudioClip clip = ResolveClip(sound_name);
        if (clip != null)
        {
            sfxSource.PlayOneShot(clip, Mathf.Clamp01(volumeScale));
            return;
        }

        Debug.LogWarning($"[AudioManager] Sound '{sound_name}' was not found in AudioDatabase or local sound library.");
    }

    public void PlaySFX(AudioClip clip, float volumeScale = 1f)
    {
        if (clip == null) return;
        EnsureAudioSources();
        sfxSource.volume = baseSfxVolume * masterVolume;
        sfxSource.PlayOneShot(clip, Mathf.Clamp01(volumeScale));
    }

    private AudioClip ResolveClip(string soundName)
    {
        AudioDatabase db = ActiveDatabase;
        if (db != null)
        {
            AudioClip dbClip = db.GetClip(soundName);
            if (dbClip != null)
            {
                return dbClip;
            }
        }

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
            bgmSource.volume = currentBaseBgmVolume * masterVolume;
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
        bgmSource.volume = currentBaseBgmVolume * masterVolume;
        pendingFadeTargetClip = null;
        fadeCoroutine = null;
    }
}