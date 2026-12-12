using UnityEngine;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// Global Audio Manager handles Music and SFX playback
/// Persists across scenes
/// </summary>
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Header("Audio Sources")]
    [SerializeField] private AudioSource musicSource;
    [SerializeField] private AudioSource sfxSource;
    private AudioSource pitchedSfxSource;

    [Header("Settings")]
    [SerializeField] private float musicFadeDuration = 1.0f;

    private Coroutine activeFadeCoroutine;
    private float targetMusicPitch = 1f;

    private void Awake()
    {
        // Singleton pattern
        if (Instance == null)
        {
            Instance = this;
            transform.SetParent(null);
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
            return;
        }

        // Setup sources if missing
        if (musicSource == null)
        {
            musicSource = gameObject.AddComponent<AudioSource>();
            musicSource.loop = true;
            musicSource.playOnAwake = false;
        }

        if (sfxSource == null)
        {
            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.loop = false;
            sfxSource.playOnAwake = false;
        }

        // Apply saved volume preferences on startup
        musicSource.volume = PlayerPrefs.GetFloat("MusicVolume", 0.8f);
        sfxSource.volume = PlayerPrefs.GetFloat("SFXVolume", 1f);

        pitchedSfxSource = gameObject.AddComponent<AudioSource>();
        pitchedSfxSource.loop = false;
        pitchedSfxSource.playOnAwake = false;
        pitchedSfxSource.volume = sfxSource.volume;
    }

    private void Update()
    {
        if (musicSource != null && Mathf.Abs(musicSource.pitch - targetMusicPitch) > 0.001f)
        {
            float t = 1f - Mathf.Exp(-3.5f * Time.unscaledDeltaTime);
            musicSource.pitch = Mathf.Lerp(musicSource.pitch, targetMusicPitch, t);
        }
    }

    public void SetMusicIntensity(bool surging)
    {
        targetMusicPitch = surging ? 1.07f : 1.0f;
    }

    #region Music Control

    /// <summary>
    /// Play background music with crossfade
    /// </summary>
    public void PlayMusic(AudioClip musicClip, bool fade = true, bool loop = true, float customFadeDuration = -1f)
    {
        if (musicClip == null) return;

        // Don't restart if already playing
        if (musicSource.clip == musicClip && musicSource.isPlaying) return;

        musicSource.loop = loop;

        if (fade)
        {
            if (activeFadeCoroutine != null)
                StopCoroutine(activeFadeCoroutine);
            float duration = customFadeDuration > 0f ? customFadeDuration : musicFadeDuration;
            activeFadeCoroutine = StartCoroutine(FadeMusic(musicClip, duration));
        }
        else
        {
            if (activeFadeCoroutine != null)
            {
                StopCoroutine(activeFadeCoroutine);
                activeFadeCoroutine = null;
            }
            musicSource.volume = SettingsManager.Instance != null
                ? SettingsManager.Instance.GetMusicVolume()
                : PlayerPrefs.GetFloat("MusicVolume", 0.8f);
            musicSource.clip = musicClip;
            musicSource.Play();
        }
    }

    /// <summary>
    /// Stop music
    /// </summary>
    public void StopMusic(bool fade = true)
    {
        if (fade)
        {
            if (activeFadeCoroutine != null)
                StopCoroutine(activeFadeCoroutine);
            activeFadeCoroutine = StartCoroutine(FadeOutMusic());
        }
        else
        {
            if (activeFadeCoroutine != null)
            {
                StopCoroutine(activeFadeCoroutine);
                activeFadeCoroutine = null;
            }
            musicSource.Stop();
        }
    }

    private IEnumerator FadeMusic(AudioClip newClip, float fadeDuration)
    {
        float startVolume = musicSource.volume;
        float halfFade = Mathf.Max(fadeDuration * 0.5f, 0.01f);
        float elapsed = 0f;

        // Fade out
        while (elapsed < halfFade)
        {
            elapsed += Time.unscaledDeltaTime;
            musicSource.volume = Mathf.Lerp(startVolume, 0f, elapsed / halfFade);
            yield return null;
        }

        musicSource.Stop();
        musicSource.clip = newClip;
        musicSource.Play();

        // Fade in
        elapsed = 0f;
        float targetVolume = SettingsManager.Instance != null
            ? SettingsManager.Instance.GetMusicVolume()
            : PlayerPrefs.GetFloat("MusicVolume", 0.8f);

        while (elapsed < halfFade)
        {
            elapsed += Time.unscaledDeltaTime;
            musicSource.volume = Mathf.Lerp(0f, targetVolume, elapsed / halfFade);
            yield return null;
        }

        musicSource.volume = targetVolume;
        activeFadeCoroutine = null;
    }

    private IEnumerator FadeOutMusic()
    {
        float startVolume = musicSource.volume;
        float fadeDur = Mathf.Max(musicFadeDuration, 0.01f);
        float elapsed = 0f;

        while (elapsed < fadeDur)
        {
            elapsed += Time.unscaledDeltaTime;
            musicSource.volume = Mathf.Lerp(startVolume, 0f, elapsed / fadeDur);
            yield return null;
        }

        musicSource.Stop();
        musicSource.volume = startVolume; // Reset for next play
        activeFadeCoroutine = null;
    }

    #endregion

    #region SFX Control

    /// <summary>
    /// Play a one-shot sound effect
    /// </summary>
    public void PlaySFX(AudioClip clip, float volumeScale = 1.0f)
    {
        PlaySFX(clip, volumeScale, 0f);
    }

    /// <summary>
    /// Play a one-shot sound effect with pitch randomization
    /// </summary>
    public void PlaySFX(AudioClip clip, float volumeScale, float pitchVariance)
    {
        if (clip != null && sfxSource != null)
        {
            sfxSource.pitch = pitchVariance > 0f
                ? 1f + Random.Range(-pitchVariance, pitchVariance)
                : 1f;

            sfxSource.PlayOneShot(clip, volumeScale);
            sfxSource.pitch = 1f;
        }
    }

    /// <summary>
    /// Play a one-shot SFX on a dedicated pitched source (preserves pitch across multiple overlapping chimes).
    /// </summary>
    public void PlaySFXPitched(AudioClip clip, float pitch, float volumeScale = 1.0f)
    {
        if (clip == null) return;
        AudioSource target = pitchedSfxSource != null ? pitchedSfxSource : sfxSource;
        if (target == null) return;
        target.pitch = Mathf.Clamp(pitch, 0.5f, 2f);
        target.PlayOneShot(clip, volumeScale);
    }

    /// <summary>
    /// Stop all SFX
    /// </summary>
    public void StopAllSFX()
    {
        if (sfxSource != null)
            sfxSource.Stop();
        if (pitchedSfxSource != null)
            pitchedSfxSource.Stop();
    }

    #endregion

    #region Volume Control

    public void SetMusicVolume(float volume)
    {
        if (musicSource != null)
        {
            musicSource.volume = volume;
        }
    }

    public void SetSFXVolume(float volume)
    {
        if (sfxSource != null)
            sfxSource.volume = volume;
        if (pitchedSfxSource != null)
            pitchedSfxSource.volume = volume;
    }

    #endregion
}
