using UnityEngine;

// Plays the music and sound effects in the Presentation scene.
// ParcelPanicPresentationRuntime adds it and tells it when to play each sound.
// The sound files are in Assets/Resources/Audio (made by ArtSource/make_game_sounds.py).
// The sound settings (music volume, effects volume, sound on/off) are saved for next time.
public class ParcelPanicAudio : MonoBehaviour
{
    private const string MusicVolumeKey = "ParcelPanic.MusicVolume";
    private const string EffectsVolumeKey = "ParcelPanic.EffectsVolume";
    private const string MutedKey = "ParcelPanic.Muted";
    private const float MusicAtFullSlider = 0.5f;   // music volume when the MUSIC slider is at 100%
    private const float QuietMusic = 0.4f;          // music drops to 40% while paused and on the results screen

    private AudioSource music;
    private AudioSource effects;
    private AudioClip pickupClip;
    private AudioClip deliveryClip;
    private AudioClip hornClip;
    private AudioClip tickClip;
    private AudioClip tockClip;
    private AudioClip timesUpClip;
    private bool musicQuiet;
    private bool tickNext = true;
    private float nextPreviewAt;

    public float MusicVolume { get; private set; }     // 0 to 1: the MUSIC slider in Settings
    public float EffectsVolume { get; private set; }   // 0 to 1: the EFFECTS slider in Settings
    public bool Muted { get; private set; }            // M key, or the button in Settings

    private void Awake()
    {
        music = NewSource(true);
        effects = NewSource(false);
        music.clip = Load("music_loop");
        pickupClip = Load("pickup_pop");
        deliveryClip = Load("delivery_ding");
        hornClip = Load("car_horn");
        tickClip = Load("tick");
        tockClip = Load("tock");
        timesUpClip = Load("times_up");
        MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicVolumeKey, 0.7f));
        EffectsVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(EffectsVolumeKey, 1f));
        Muted = PlayerPrefs.GetInt(MutedKey, 0) == 1;
        ApplySettings();
        if (music.clip != null)
            music.Play();
    }

    private AudioSource NewSource(bool loop)
    {
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = loop;
        source.spatialBlend = 0f;   // 2D: same volume wherever the camera is
        return source;
    }

    private static AudioClip Load(string name)
    {
        AudioClip clip = Resources.Load<AudioClip>("Audio/" + name);
        if (clip == null)
            Debug.LogWarning("Parcel Panic sound missing: Assets/Resources/Audio/" + name + ".wav");
        return clip;
    }

    public void SetMusicVolume(float value)
    {
        MusicVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(MusicVolumeKey, MusicVolume);
        ApplySettings();
    }

    public void SetEffectsVolume(float value)
    {
        EffectsVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(EffectsVolumeKey, EffectsVolume);
        ApplySettings();
        // play a sample while the slider moves, so the player hears the new volume
        if (Time.unscaledTime >= nextPreviewAt)
        {
            nextPreviewAt = Time.unscaledTime + 0.25f;
            PlayPickup();
        }
    }

    public bool ToggleMute()
    {
        Muted = !Muted;
        PlayerPrefs.SetInt(MutedKey, Muted ? 1 : 0);
        PlayerPrefs.Save();
        ApplySettings();
        return Muted;
    }

    // save the settings on the computer (when the Settings screen closes)
    public void SaveSettings()
    {
        PlayerPrefs.Save();
    }

    public void SetMusicQuiet(bool quiet)
    {
        musicQuiet = quiet;
        ApplySettings();
    }

    private void ApplySettings()
    {
        music.volume = MusicVolume * MusicAtFullSlider * (musicQuiet ? QuietMusic : 1f);
        effects.volume = EffectsVolume;
        music.mute = Muted;
        effects.mute = Muted;
    }

    public void PlayPickup()
    {
        Play(pickupClip, 0.8f);
    }

    public void PlayDelivery()
    {
        Play(deliveryClip, 0.85f);
    }

    public void PlayHorn()
    {
        Play(hornClip, 0.5f);
    }

    public void PlayTimesUp()
    {
        Play(timesUpClip, 0.6f);
    }

    // last 10 seconds of the timer: tick, tock, tick... (louder in the last 5)
    public void PlayTick(bool urgent)
    {
        Play(tickNext ? tickClip : tockClip, urgent ? 0.9f : 0.55f);
        tickNext = !tickNext;
    }

    private void Play(AudioClip clip, float volume)
    {
        if (clip != null)
            effects.PlayOneShot(clip, volume);
    }
}
