using UnityEngine;

/// <summary>What kind of sound this is; decides how far it carries and what gets cut first when voices run out.</summary>
public enum SfxCategory
{
    ZombieVoice, // groans, screams, death cries: many at once, fade out quickly with distance
    Combat,      // arrows, slingshot, hits, claw strikes
    Alert,       // wave-start scream: never cut for game sounds, but sounds far away (lowpass + Alert group reverb)
    Player,      // footsteps, chopping, hammering: right at the listener
    UI,          // HUD/menu feedback: 2D (no distance, walls or indoor reverb), plays while paused, never cut
    Ambience,    // bird calls, wing flaps: first to be dropped when voices run out (wind loops: AmbiencePlayer)
}

/// <summary>
/// 3D distance and priority per SfxCategory, tuned in the Inspector. SfxPlayer loads it from
/// Resources/SfxSettings; without the asset the defaults below apply.
/// </summary>
[CreateAssetMenu(fileName = "SfxSettings", menuName = "Cute Carnage/Sfx Settings")]
public class SfxSettings : ScriptableObject
{
    [System.Serializable]
    public struct Profile
    {
        [Tooltip("Full volume up to this distance (m) from the player.")]
        public float minDistance;
        [Tooltip("Silent beyond this distance (m). Volume falls linearly from Min to Max.")]
        public float maxDistance;
        [Tooltip("Higher wins: when all voices are busy, a new sound replaces a playing one of lower importance.")]
        public int importance;
        [Tooltip("Cuts highs above this (Hz) to sound far away; 0 = off.")]
        public float lowpassHz;
    }

    [Tooltip("GameMixer: each category plays through the SFX child group of the same name; sounds made inside an IndoorAudioZone play through 'Indoor' (reverb) instead.")]
    public UnityEngine.Audio.AudioMixer mixer;

    [Header("Walls between sound and listener (one inside a building, the other not, or different buildings)")]
    [Tooltip("Low-pass cutoff (Hz) for muffled sounds. Lower = more muffled.")]
    public float muffleCutoffHz = 1200f;
    [Range(0f, 1f), Tooltip("Volume multiplier for muffled sounds.")]
    public float muffleVolume = 0.6f;

    [Header("Categories")]
    public Profile zombieVoice = new Profile { minDistance = 2f, maxDistance = 20f, importance = 0 };
    public Profile combat = new Profile { minDistance = 4f, maxDistance = 35f, importance = 1 };
    [UnityEngine.Serialization.FormerlySerializedAs("loud")]
    public Profile alert = new Profile { minDistance = 10f, maxDistance = 80f, importance = 3, lowpassHz = 2500f };
    public Profile player = new Profile { minDistance = 3f, maxDistance = 20f, importance = 2 };
    [Tooltip("2D: distances and lowpass are ignored; only importance is used.")]
    public Profile ui = new Profile { importance = 4 };
    public Profile ambience = new Profile { minDistance = 5f, maxDistance = 30f, importance = -1 };

    public Profile Get(SfxCategory category)
    {
        switch (category)
        {
            case SfxCategory.ZombieVoice: return zombieVoice;
            case SfxCategory.Combat: return combat;
            case SfxCategory.Alert: return alert;
            case SfxCategory.UI: return ui;
            case SfxCategory.Ambience: return ambience;
            default: return player;
        }
    }
}
