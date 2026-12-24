using System;
using UnityEngine;

public class BaseCore : MonoBehaviour, IStructureHpSource
{
    [Header("Health")]
    [SerializeField] private float maxHp = 200f;

    [Header("Combat")]
    [SerializeField] private Collider attackCollider;

    private float currentHp;
    private bool hasLoggedDestroyed;
    private bool hasNotifiedDestroyed;

    public float MaxHp => maxHp;
    public float CurrentHp => currentHp;
    public bool IsDestroyed => currentHp <= 0f;
    public Collider AttackCollider => attackCollider;
    public Transform HpAnchorTransform => transform;

    /// <summary>Fires once when CurrentHp reaches 0. Single-shot, not re-raised until SetCurrentHp() above 0.</summary>
    public event Action OnBaseDestroyed;

    /// <summary>Fires whenever CurrentHp is set or damaged.</summary>
    public event Action OnHpChanged;

    private void Awake()
    {
        maxHp = Mathf.Max(1f, maxHp);
        currentHp = maxHp;
        hasLoggedDestroyed = false;
        hasNotifiedDestroyed = false;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        maxHp = Mathf.Max(1f, maxHp);
    }
#endif

    public void TakeDamage(float amount, Vector3? attackerPosition = null)
    {
        if (amount <= 0f || IsDestroyed)
        {
            return;
        }

        StructureDamageEvents.Report(this, attackerPosition);
        currentHp = Mathf.Clamp(currentHp - amount, 0f, maxHp);
        OnHpChanged?.Invoke();

        if (currentHp > 0f)
        {
            return;
        }

        if (!hasLoggedDestroyed)
        {
            hasLoggedDestroyed = true;
            Debug.Log("BaseCore destroyed - Game Over", this);
        }

        if (!hasNotifiedDestroyed)
        {
            hasNotifiedDestroyed = true;
            OnBaseDestroyed?.Invoke();
        }
    }

    /// <summary>Sets CurrentHp directly (clamped to [0, MaxHp]). Above 0, re-arms the destroyed notification
    /// so a later TakeDamage() can trigger OnBaseDestroyed again (day retry / checkpoint restore).</summary>
    public void SetCurrentHp(float hp)
    {
        currentHp = Mathf.Clamp(hp, 0f, maxHp);
        if (currentHp > 0f)
        {
            hasLoggedDestroyed = false;
            hasNotifiedDestroyed = false;
        }
        OnHpChanged?.Invoke();
    }
}
