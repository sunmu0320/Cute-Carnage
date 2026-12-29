using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// One shared pool of fully 3D AudioSources for all one-shot sounds, so hundreds of zombies can't pile up
/// hundreds of overlapping copies. Each clip has a minimum gap between plays, and at most MaxVoices sounds
/// play at once. The SfxCategory sets how far the sound carries (Resources/SfxSettings); when every voice
/// is busy, a new sound replaces a playing one of a less important category, otherwise it is dropped.
/// Created on first use in the active scene; master volume is AudioListener.volume (SettingsPanelUI).
/// The listener sits at the player (CameraFollow), so distances are measured from the player.
/// SfxCategory.UI is the exception: 2D (position ignored), 'UI' group, plays while paused.
/// Output goes to the GameMixer group named after the category, or 'Indoor' (reverb) for sounds made inside an
/// IndoorAudioZone; a sound on the other side of a building's walls from the listener is low-passed and quieter.
/// </summary>
public class SfxPlayer : MonoBehaviour
{
    private const int MaxVoices = 24;

    private static SfxPlayer instance;

    private readonly AudioSource[] voices = new AudioSource[MaxVoices];
    private readonly int[] voiceImportance = new int[MaxVoices];
    private readonly AudioLowPassFilter[] muffles = new AudioLowPassFilter[MaxVoices];
    private readonly AudioMixerGroup[] categoryGroups = new AudioMixerGroup[System.Enum.GetValues(typeof(SfxCategory)).Length];
    private AudioMixerGroup indoorGroup;
    private AudioListener listener;
    private readonly Dictionary<AudioClip, float> nextAllowed = new Dictionary<AudioClip, float>();
    private SfxSettings settings;
    private int cursor;

    /// <summary>Plays clip at position unless the same clip played less than minGap seconds ago or every
    /// voice is busy with equal or more important sounds. Null clip = silent (sound not added yet).
    /// distanceScale shrinks or widens the category's hearing range for this one sound.</summary>
    public static void Play(SfxCategory category, AudioClip clip, Vector3 position, float volume = 1f, float minGap = 0.08f, float pitchJitter = 0.1f, float distanceScale = 1f)
    {
        if (clip == null || (Time.timeScale <= 0f && category != SfxCategory.UI))
        {
            return;
        }

        if (instance == null)
        {
            instance = new GameObject("SfxPlayer").AddComponent<SfxPlayer>();
        }

        instance.PlayInternal(category, clip, position, volume, minGap, pitchJitter, distanceScale);
    }

    /// <summary>Same as Play, with a random variant from clips (empty/null = silent).</summary>
    public static void Play(SfxCategory category, AudioClip[] clips, Vector3 position, float volume = 1f, float minGap = 0.08f, float pitchJitter = 0.1f, float distanceScale = 1f)
    {
        if (clips != null && clips.Length > 0)
        {
            Play(category, clips[Random.Range(0, clips.Length)], position, volume, minGap, pitchJitter, distanceScale);
        }
    }

    private void Awake()
    {
        settings = Resources.Load<SfxSettings>("SfxSettings");
        if (settings == null)
        {
            settings = ScriptableObject.CreateInstance<SfxSettings>();
        }

        if (settings.mixer != null)
        {
            for (int c = 0; c < categoryGroups.Length; c++)
            {
                categoryGroups[c] = FindGroup(((SfxCategory)c).ToString());
            }

            indoorGroup = FindGroup("Indoor");
        }

        for (int i = 0; i < MaxVoices; i++)
        {
            var go = new GameObject("Voice" + i);
            go.transform.SetParent(transform, false);
            AudioSource s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 1f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.dopplerLevel = 0f;
            voices[i] = s;
            muffles[i] = go.AddComponent<AudioLowPassFilter>();
            muffles[i].enabled = false;
        }
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }
    }

    private void PlayInternal(SfxCategory category, AudioClip clip, Vector3 position, float volume, float minGap, float pitchJitter, float distanceScale)
    {
        if (nextAllowed.TryGetValue(clip, out float t) && Time.unscaledTime < t)
        {
            return;
        }

        SfxSettings.Profile profile = settings.Get(category);
        int index = FindVoice(profile.importance);
        if (index < 0)
        {
            return;
        }

        nextAllowed[clip] = Time.unscaledTime + minGap; // real time, so UI sounds still space out while paused
        AudioSource s = voices[index];
        s.Stop();
        voiceImportance[index] = profile.importance;
        s.transform.position = position;
        s.minDistance = profile.minDistance * distanceScale;
        s.maxDistance = Mathf.Max(s.minDistance + 0.01f, profile.maxDistance * distanceScale);
        s.clip = clip;
        s.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
        bool ui = category == SfxCategory.UI;
        s.spatialBlend = ui ? 0f : 1f;
        s.ignoreListenerPause = ui;
        if (ui)
        {
            // 2D HUD sound: no distance, walls or indoor reverb.
            s.outputAudioMixerGroup = categoryGroups[(int)category];
            muffles[index].enabled = false;
            s.volume = volume;
            s.Play();
            return;
        }

        IndoorAudioZone sourceZone = IndoorAudioZone.At(position);
        bool muffled = sourceZone != ListenerZone();
        s.outputAudioMixerGroup = sourceZone != null && indoorGroup != null ? indoorGroup : categoryGroups[(int)category];
        float cutoff = muffled ? settings.muffleCutoffHz : float.MaxValue;
        if (profile.lowpassHz > 0f)
        {
            cutoff = Mathf.Min(cutoff, profile.lowpassHz);
        }

        muffles[index].enabled = cutoff < float.MaxValue;
        muffles[index].cutoffFrequency = Mathf.Min(cutoff, 22000f);
        s.volume = muffled ? volume * settings.muffleVolume : volume;
        s.Play();
    }

    private IndoorAudioZone ListenerZone()
    {
        if (listener == null)
        {
            listener = FindFirstObjectByType<AudioListener>();
        }

        return listener != null ? IndoorAudioZone.At(listener.transform.position) : null;
    }

    private AudioMixerGroup FindGroup(string name)
    {
        foreach (AudioMixerGroup group in settings.mixer.FindMatchingGroups(name))
        {
            if (group.name == name)
            {
                return group;
            }
        }

        return null;
    }

    /// <summary>A free voice, else the least important playing one if it is less important than the new
    /// sound, else -1 (drop the new sound).</summary>
    private int FindVoice(int importance)
    {
        int weakest = -1;
        for (int n = 0; n < MaxVoices; n++)
        {
            int i = cursor;
            cursor = (cursor + 1) % MaxVoices;
            if (!voices[i].isPlaying)
            {
                return i;
            }

            if (weakest < 0 || voiceImportance[i] < voiceImportance[weakest])
            {
                weakest = i;
            }
        }

        return voiceImportance[weakest] < importance ? weakest : -1;
    }
}
