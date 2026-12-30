using UnityEngine;

[CreateAssetMenu(fileName = "WeaponData", menuName = "Cute Carnage/Weapon Data")]
public class WeaponData : ScriptableObject
{
    [Header("Identity")]
    [Tooltip("Unique id used to reference this weapon in systems later.")]
    public string weaponId;

    [Tooltip("Display name shown to players.")]
    public string weaponDisplayName;

    [Header("Visual")]
    [Tooltip("Prefab instantiated at the player's WeaponHoldPoint.")]
    public GameObject weaponPrefab;

    [Header("Prototype Combat Stats")]
    [Tooltip("Distance this weapon can reach.")]
    public float attackRange = 2f;

    [Tooltip("Time between attacks in seconds.")]
    public float attackInterval = 1f;

    [Tooltip("Base damage per hit.")]
    public float damage = 10f;

    [Min(0f), Tooltip("Metres a killed zombie slides along the shot while it falls (x ZombieData.knockbackMultiplier). 0 = falls on the spot. Stronger weapons: higher.")]
    public float killPushDistance = 0.25f;

    [Header("Sounds (empty = silent)")]
    [Tooltip("A random one plays on each shot.")]
    public AudioClip[] releaseSounds;
    [Range(0f, 1f)] public float releaseVolume = 0.8f;
}
