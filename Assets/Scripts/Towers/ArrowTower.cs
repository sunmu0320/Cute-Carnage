using UnityEngine;

public class ArrowTower : MonoBehaviour, IStructureHpSource
{
    [Header("Tower Data")]
    [SerializeField, Tooltip("Authoritative design-time data for this tower. Sole source of MaxHp/damage/attackInterval/attackRange.")]
    private TowerData towerData;

    [Header("Health")]
    [SerializeField] private float currentHp = 80f;

    [Header("Attack")]
    [SerializeField, Tooltip("Implementation detail, not a balance value: projectile hit-test capsule radius.")]
    private float hitRadius = 0.25f;
    [SerializeField, Tooltip("Implementation detail, not a balance value: vertical aim point offset for targeting.")]
    private float targetAimHeightOffset = 0.75f;

    [Header("References")]
    [SerializeField] private Transform hpAnchor;
    [SerializeField] private Transform aimYawPivot;
    [SerializeField] private Transform firePoint;
    [SerializeField] private GameObject projectileVisualPrefab;
    [SerializeField] private LayerMask targetLayerMask;

    [Header("Shot Recoil")]
    [SerializeField, Min(0f), Tooltip("Metres the turning head slides back on each shot.")]
    private float recoilDistance = 0.15f;
    [SerializeField, Min(0.02f), Tooltip("Seconds until the head is back in place. Keep below the attack interval.")]
    private float recoilSeconds = 0.25f;

    [Header("Destroyed State Visuals")]
    [SerializeField] private GameObject activeVisualRoot;
    [SerializeField] private GameObject destroyedVisualRoot;
    [SerializeField] private Collider[] towerColliders;

    private readonly Collider[] hitBuffer = new Collider[64];
    private float attackTimer;
    private Transform currentTarget;
    private Collider[] cachedColliders;
    private bool isDestroyed;
    private Vector3 headRestPosition;
    private Coroutine recoil;

    public float CurrentHp => currentHp;
    public float MaxHp => towerData != null ? Mathf.Max(1f, towerData.MaxHp) : 1f;
    public bool IsDestroyed => isDestroyed;
    public Transform HpAnchorTransform => hpAnchor != null ? hpAnchor : transform;
    public TowerData Data => towerData;
    public event System.Action Fired;
    public float SecondsUntilShot => currentTarget != null ? AttackInterval - attackTimer : float.PositiveInfinity;

    private float AttackRange => towerData != null ? Mathf.Max(0.01f, towerData.AttackRange) : 0.01f;
    private float AttackInterval => towerData != null ? Mathf.Max(0.05f, towerData.AttackInterval) : 0.05f;
    private float Damage => towerData != null ? Mathf.Max(0f, towerData.Damage) : 0f;

    private void Awake()
    {
        if (aimYawPivot != null)
        {
            headRestPosition = aimYawPivot.localPosition;
        }

        ClampHealthSettings(resetCurrentToMaxIfNeeded: true);
        isDestroyed = currentHp <= 0f;
        ResolveTowerColliders();
        ApplyDestroyedState();
    }

    private void OnValidate()
    {
        ClampHealthSettings(resetCurrentToMaxIfNeeded: false);
        isDestroyed = currentHp <= 0f;
        ResolveTowerColliders();
        ApplyDestroyedState();

        if (towerData == null)
        {
            Debug.LogWarning($"[ArrowTower] '{name}' has no TowerData assigned. Stats will fall back to minimal defaults.", this);
        }
    }

    private void OnDisable()
    {
        // Disabling stops the coroutine mid-recoil; don't leave the head pushed back.
        if (recoil != null)
        {
            aimYawPivot.localPosition = headRestPosition;
            recoil = null;
        }
    }

    private void Update()
    {
        if (isDestroyed || currentHp <= 0f)
        {
            if (!isDestroyed)
            {
                SetDestroyed();
            }
            return;
        }

        // ArrowTower controls target selection, yaw-only visual aiming, and firing cadence.
        if (!IsTargetValid(currentTarget))
        {
            currentTarget = null;
        }

        if (currentTarget == null)
        {
            currentTarget = FindTarget();
        }

        if (currentTarget == null)
        {
            return;
        }

        RotateYawTowardTarget();
        TryFireAtTarget();
    }

    public void TakeDamage(float damageAmount, Vector3? attackerPosition = null)
    {
        if (damageAmount <= 0f || isDestroyed)
        {
            return;
        }

        StructureDamageEvents.Report(this, attackerPosition);
        currentHp = Mathf.Clamp(currentHp - damageAmount, 0f, MaxHp);

        if (activeVisualRoot != null && cachedColliders != null && cachedColliders.Length > 0)
        {
            StructureHitFX.Play(activeVisualRoot.transform, cachedColliders[0], attackerPosition, currentHp <= 0f);
        }

        if (currentHp <= 0f)
        {
            SetDestroyed();
        }
    }

    public bool Repair(float repairAmount)
    {
        if (repairAmount <= 0f || currentHp >= MaxHp)
        {
            return false;
        }

        float previousHp = currentHp;
        currentHp = Mathf.Clamp(currentHp + repairAmount, 0f, MaxHp);

        if (currentHp > 0f && isDestroyed)
        {
            isDestroyed = false;
            ApplyDestroyedState();
        }

        float actualRepairAmount = currentHp - previousHp;
        if (actualRepairAmount <= 0f)
        {
            return false;
        }

        Debug.Log(
            $"[ArrowTower] Repaired by {actualRepairAmount:0.##}. HP: {currentHp:0.##}/{MaxHp:0.##}",
            this);
        return true;
    }

    /// <summary>Sets CurrentHp directly (clamped to [0, MaxHp]), for day-checkpoint restore.</summary>
    public void SetCurrentHp(float hp)
    {
        float clamped = Mathf.Clamp(hp, 0f, MaxHp);
        if (clamped <= 0f)
        {
            SetDestroyed();
            return;
        }

        currentHp = clamped;
        if (isDestroyed)
        {
            isDestroyed = false;
            ApplyDestroyedState();
        }
    }

    private void SetDestroyed()
    {
        if (isDestroyed)
        {
            return;
        }

        isDestroyed = true;
        currentHp = 0f;
        ClearAttackState();
        ApplyDestroyedState();
        Debug.Log($"[ArrowTower] Destroyed: {name}", this);
    }

    private void ClearAttackState()
    {
        currentTarget = null;
        attackTimer = 0f;
    }

    private void ResolveTowerColliders()
    {
        if (towerColliders != null && towerColliders.Length > 0)
        {
            cachedColliders = towerColliders;
            return;
        }

        cachedColliders = GetComponentsInChildren<Collider>(true);
    }

    private void ApplyDestroyedState()
    {
        if (activeVisualRoot != null)
        {
            activeVisualRoot.SetActive(!isDestroyed);
        }

        if (destroyedVisualRoot != null)
        {
            destroyedVisualRoot.SetActive(isDestroyed);
        }

        if (cachedColliders == null || cachedColliders.Length == 0)
        {
            ResolveTowerColliders();
        }

        for (int i = 0; i < cachedColliders.Length; i++)
        {
            if (cachedColliders[i] != null)
            {
                cachedColliders[i].enabled = !isDestroyed;
            }
        }
    }

    private void ClampHealthSettings(bool resetCurrentToMaxIfNeeded)
    {
        if (resetCurrentToMaxIfNeeded)
        {
            currentHp = MaxHp;
        }
        else
        {
            currentHp = Mathf.Clamp(currentHp, 0f, MaxHp);
        }
    }

    private Transform FindTarget()
    {
        if (isDestroyed || currentHp <= 0f)
        {
            return null;
        }

        Collider[] hits = Physics.OverlapSphere(
            transform.position,
            AttackRange,
            targetLayerMask,
            QueryTriggerInteraction.Collide);

        float nearestDistanceSqr = float.MaxValue;
        Transform nearest = null;

        for (int i = 0; i < hits.Length; i++)
        {
            Collider hit = hits[i];
            if (hit == null)
            {
                continue;
            }

            Zombie zombie = hit.GetComponentInParent<Zombie>();
            if (zombie == null || zombie.IsDead || !zombie.gameObject.activeInHierarchy)
            {
                continue;
            }

            Vector3 zombiePos = zombie.transform.position;
            if (!IsWithinRange(zombiePos))
            {
                continue;
            }

            float distanceSqr = HorizontalDistanceSqr(transform.position, zombiePos);
            if (distanceSqr < nearestDistanceSqr)
            {
                nearestDistanceSqr = distanceSqr;
                nearest = zombie.transform;
            }
        }

        if (nearest != null)
        {
            return nearest;
        }

        return null;
    }

    private bool IsTargetValid(Transform target)
    {
        if (isDestroyed || currentHp <= 0f)
        {
            return false;
        }

        if (target == null || !target.gameObject.activeInHierarchy)
        {
            return false;
        }

        Zombie zombie = target.GetComponentInParent<Zombie>();
        if (zombie == null || zombie.IsDead)
        {
            return false;
        }

        return IsWithinRange(target.position);
    }

    private bool IsWithinRange(Vector3 worldPosition)
    {
        float range = AttackRange;
        return HorizontalDistanceSqr(transform.position, worldPosition) <= range * range;
    }

    private static float HorizontalDistanceSqr(Vector3 from, Vector3 to)
    {
        from.y = 0f;
        to.y = 0f;
        return (to - from).sqrMagnitude;
    }

    private void RotateYawTowardTarget()
    {
        if (aimYawPivot == null || currentTarget == null)
        {
            return;
        }

        Vector3 direction = currentTarget.position - aimYawPivot.position;
        direction.y = 0f;
        if (direction.sqrMagnitude <= 0.0001f)
        {
            return;
        }

        Quaternion lookRot = Quaternion.LookRotation(direction);
        // Local, so the head leans with the body while StructureHitFX rocks it.
        aimYawPivot.localRotation = Quaternion.Euler(0f, lookRot.eulerAngles.y - transform.eulerAngles.y, 0f);
    }

    private Vector3 GetTargetAimPoint()
    {
        if (currentTarget == null)
        {
            return transform.position + Vector3.up * targetAimHeightOffset;
        }

        Collider collider = currentTarget.GetComponentInChildren<Collider>();
        if (collider != null)
        {
            return collider.bounds.center;
        }

        return currentTarget.position + Vector3.up * targetAimHeightOffset;
    }

    private void TryFireAtTarget()
    {
        if (isDestroyed || currentHp <= 0f)
        {
            ClearAttackState();
            return;
        }

        attackTimer += Time.deltaTime;

        if (attackTimer < AttackInterval)
        {
            return;
        }

        attackTimer = 0f;

        if (firePoint == null || projectileVisualPrefab == null || currentTarget == null)
        {
            return;
        }

        Vector3 targetAimPoint = GetTargetAimPoint();
        Vector3 rawFireDirection = targetAimPoint - firePoint.position;
        if (rawFireDirection.sqrMagnitude <= 0.0001f)
        {
            return;
        }

        Vector3 fireDirection = rawFireDirection.normalized;
        Vector3 missEndPoint = firePoint.position + fireDirection * AttackRange;

        bool hasHit = TryResolveHitAtFireTime(
            firePoint.position,
            fireDirection,
            out Zombie hitZombie,
            out Vector3 hitPoint);

        Vector3 projectileEndPoint = missEndPoint;
        Zombie deferredTarget = null;
        float deferredDamage = 0f;
        if (hasHit && hitZombie != null && !hitZombie.IsDead)
        {
            projectileEndPoint = hitPoint;
            deferredTarget = hitZombie;
            deferredDamage = Damage;
        }

        GameObject projectileObject = Instantiate(
            projectileVisualPrefab,
            firePoint.position,
            Quaternion.identity);

        SimpleProjectile projectile = projectileObject.GetComponent<SimpleProjectile>();
        if (projectile == null)
        {
            Debug.LogWarning($"[ArrowTower] projectileVisualPrefab '{projectileVisualPrefab.name}' has no SimpleProjectile component.", this);
            Destroy(projectileObject);
            return;
        }

        Vector3 projectileTravel = projectileEndPoint - firePoint.position;
        float projectileDistance = projectileTravel.magnitude;
        Vector3 projectileDirection = fireDirection;
        if (projectileDistance <= 0.001f)
        {
            projectileDistance = 0.05f;
        }
        else
        {
            projectileDirection = projectileTravel / projectileDistance;
        }

        projectile.InitializeDeferred(
            projectileDirection,
            projectileDistance,
            projectileEndPoint,
            deferredTarget,
            deferredDamage,
            towerData != null ? towerData.KillPushDistance : 0f);

        Fired?.Invoke();
        if (aimYawPivot != null && recoilDistance > 0f)
        {
            if (recoil != null)
            {
                StopCoroutine(recoil);
            }

            recoil = StartCoroutine(Recoil());
        }

        if (towerData != null)
        {
            SfxPlayer.Play(SfxCategory.Combat, towerData.FireSound, firePoint.position, towerData.FireVolume);
        }
    }

    /// <summary>Head snaps back along its own aim, then eases home. Visual only: the projectile has already left.</summary>
    private System.Collections.IEnumerator Recoil()
    {
        for (float t = 0f; t < 1f; t += Time.deltaTime / recoilSeconds)
        {
            float amount = t < 0.2f ? t / 0.2f : 1f - Mathf.SmoothStep(0f, 1f, (t - 0.2f) / 0.8f);
            Vector3 back = aimYawPivot.forward * (-recoilDistance * amount);
            aimYawPivot.localPosition = headRestPosition + aimYawPivot.parent.InverseTransformVector(back);
            yield return null;
        }

        aimYawPivot.localPosition = headRestPosition;
        recoil = null;
    }

    private bool TryResolveHitAtFireTime(
        Vector3 shotOrigin,
        Vector3 shotDirection,
        out Zombie resolvedZombie,
        out Vector3 resolvedHitPoint)
    {
        resolvedZombie = null;
        resolvedHitPoint = shotOrigin + shotDirection * AttackRange;

        float clampedRange = AttackRange;
        float clampedRadius = Mathf.Max(0.01f, hitRadius);
        Vector3 shotEnd = shotOrigin + shotDirection * clampedRange;

        int count = Physics.OverlapCapsuleNonAlloc(
            shotOrigin,
            shotEnd,
            clampedRadius,
            hitBuffer,
            targetLayerMask,
            QueryTriggerInteraction.Collide);

        if (count <= 0)
        {
            return false;
        }

        float bestLineDistanceSqr = float.MaxValue;
        float bestForwardDistance = float.MaxValue;

        for (int i = 0; i < count; i++)
        {
            Collider hit = hitBuffer[i];
            if (hit == null)
            {
                continue;
            }

            Zombie zombie = hit.GetComponentInParent<Zombie>();
            if (zombie == null || zombie.IsDead || !zombie.gameObject.activeInHierarchy)
            {
                continue;
            }

            Vector3 candidateCenter = hit.bounds.center;
            Vector3 toCandidate = candidateCenter - shotOrigin;
            float forwardDistance = Vector3.Dot(toCandidate, shotDirection);
            if (forwardDistance < 0f || forwardDistance > clampedRange)
            {
                continue;
            }

            Vector3 closestPointOnLine = shotOrigin + shotDirection * forwardDistance;
            Vector3 closestPointOnZombie = hit.ClosestPoint(closestPointOnLine);
            float lineDistanceSqr = (closestPointOnZombie - closestPointOnLine).sqrMagnitude;
            if (lineDistanceSqr > clampedRadius * clampedRadius)
            {
                continue;
            }

            bool isBetter = lineDistanceSqr < bestLineDistanceSqr ||
                (Mathf.Approximately(lineDistanceSqr, bestLineDistanceSqr) && forwardDistance < bestForwardDistance);

            if (!isBetter)
            {
                continue;
            }

            bestLineDistanceSqr = lineDistanceSqr;
            bestForwardDistance = forwardDistance;
            resolvedZombie = zombie;
            resolvedHitPoint = closestPointOnZombie;
        }

        return resolvedZombie != null;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.9f);
        Gizmos.DrawWireSphere(transform.position, AttackRange);

        if (firePoint == null || currentTarget == null)
        {
            return;
        }

        Vector3 toTarget = GetTargetAimPoint() - firePoint.position;
        if (toTarget.sqrMagnitude <= 0.0001f)
        {
            return;
        }

        Vector3 direction = toTarget.normalized;
        float range = AttackRange;
        float radius = Mathf.Max(0.01f, hitRadius);
        Vector3 end = firePoint.position + direction * range;

        Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.8f);
        Gizmos.DrawWireSphere(firePoint.position, radius);
        Gizmos.DrawWireSphere(end, radius);
        Gizmos.DrawLine(firePoint.position + Vector3.right * radius, end + Vector3.right * radius);
        Gizmos.DrawLine(firePoint.position - Vector3.right * radius, end - Vector3.right * radius);
        Gizmos.DrawLine(firePoint.position + Vector3.forward * radius, end + Vector3.forward * radius);
        Gizmos.DrawLine(firePoint.position - Vector3.forward * radius, end - Vector3.forward * radius);
    }
}
