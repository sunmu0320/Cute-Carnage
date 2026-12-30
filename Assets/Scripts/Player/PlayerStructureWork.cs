using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class PlayerStructureWork : MonoBehaviour
{
    [Header("Building (Fence/Tower install, upgrade, repair)")]
    [SerializeField, Min(0.1f), Tooltip("Seconds to install/upgrade a fence. Progress steps are spread evenly over this time.")]
    float fenceBuildSeconds = 2f;
    [SerializeField, Min(1), Tooltip("Hammer hits to install/upgrade a fence. Hammer upgrades can lower this later.")]
    int fenceBuildHits = 3;
    [SerializeField, Min(0.1f), Tooltip("Seconds to install/upgrade a tower.")]
    float towerBuildSeconds = 3f;
    [SerializeField, Min(1), Tooltip("Hammer hits to install/upgrade a tower.")]
    int towerBuildHits = 4;
    [SerializeField, Min(0.1f), Tooltip("Seconds to build a new tower pad.")]
    float padBuildSeconds = 3f;
    [SerializeField, Min(1), Tooltip("Hammer hits to build a new tower pad.")]
    int padBuildHits = 4;
    [SerializeField, Min(0.1f), Tooltip("Seconds to repair a fence or tower (day panel and night repair). HP fills gradually over this time.")]
    float repairSeconds = 3f;
    [SerializeField, Min(1), Tooltip("Unused by effects: repairs show steady smoke, and tap sounds follow the animation.")]
    int repairHits = 4;
    [SerializeField, Tooltip("Height (m) above the slot where the progress bar floats.")]
    float buildBarHeight = 2.2f;
    [SerializeField, Tooltip("Held in the hand while building and repairing.")] GatherToolData hammer;
    [SerializeField, Tooltip("One is picked per tap, on the contact frames of the Build_Hammer clip.")] AudioClip[] hammerSounds;
    [SerializeField, Range(0f, 1f)] float hammerVolume = 0.7f;
    [SerializeField] AudioClip[] buildCompleteSounds;
    [SerializeField, Range(0f, 1f)] float buildCompleteVolume = 0.9f;

    // The Build_Hammer clip loops bursts of taps (right, left, middle), each this long at speed 1. Longer jobs get
    // more bursts, not slower taps: the speed only stretches enough to end the job on a whole burst.
    const float ClipBurstSeconds = 0.8f;
    const float BurstSeconds = 0.7f;    // wanted length in game

    PlayerGatherEquipment equipment;
    bool hammering;
    Vector3 hammerPoint;
    Component repairPreviewSlot;
    bool repairPreviewCanAfford;

    void Awake() => equipment = GetComponent<PlayerGatherEquipment>();

    /// <summary>One hammer tap: the Build_Hammer clip's events call this on every contact frame.</summary>
    internal void OnHammerTap()
    {
        if (hammering)
            SfxPlayer.Play(SfxCategory.Player, hammerSounds, hammerPoint, hammerVolume);
    }

    // Repair preview on the night-repair target's HP bar; only touches the bars when the target/affordability changes.
    internal void ShowRepairPreview(Component slot, bool canAfford)
    {
        if (slot == repairPreviewSlot && canAfford == repairPreviewCanAfford)
            return;
        SetSlotRepairPreview(repairPreviewSlot, 0f, false);
        SetSlotRepairPreview(slot, SlotRepairAmount(slot), canAfford);
        repairPreviewSlot = slot;
        repairPreviewCanAfford = canAfford;
    }

    static float SlotRepairAmount(Component slot) =>
        slot is FenceSlot f ? f.RepairAmount : slot is TowerSlot t ? t.RepairAmount : 0f;

    static void SetSlotRepairPreview(Component slot, float extraHp, bool canAfford)
    {
        if (slot is FenceSlot f) f.SetRepairPreview(extraHp, canAfford);
        else if (slot is TowerSlot t) t.SetRepairPreview(extraHp, canAfford);
    }

    /// <summary>
    /// Hammers on a fence/tower slot (install, upgrade or repair): movement locked facing the slot, a progress bar,
    /// evenly spaced hammer hits with sparks/smoke, then <paramref name="finish"/> runs the real action (which spends
    /// the resources) on the last hit. Repairs instead pay up front and fill HP over the repair time (steady smoke,
    /// one burst at the end). Cancelled if the phase changes or the player is disabled (builds spend nothing;
    /// a cancelled repair keeps the HP healed so far).
    /// Returns false if already busy.
    /// </summary>
    internal bool TryStart(PlayerWorkSession work, Component slot, bool isRepair, System.Func<bool> finish)
    {
        if (work.IsBusy || slot == null || !(slot is FenceSlot || slot is TowerSlot) ||
            finish == null || !isActiveAndEnabled)
            return false;

        ShowRepairPreview(null, false);
        work.BeginStructure(HammerStructure(work.Progress, slot, isRepair, finish),
            slot.transform.position - transform.position, HammerClipSpeed(WorkSeconds(slot, isRepair)));
        return true;
    }

    /// <summary>Hammers a new tower pad or fence together where nothing stands yet. Stops without building if the phase changes.</summary>
    internal bool TryStartSite(PlayerWorkSession work, BuildFX.Volume cover, System.Func<Transform> finish)
    {
        if (work.IsBusy || finish == null || !isActiveAndEnabled)
            return false;
        ShowRepairPreview(null, false);
        work.BeginStructure(HammerSite(work.Progress, cover, finish), cover.bottom - transform.position,
            HammerClipSpeed(cover.isTower ? padBuildSeconds : fenceBuildSeconds));
        return true;
    }

    IEnumerator HammerSite(GatherProgressPresenter progress, BuildFX.Volume cover, System.Func<Transform> finish)
    {
        try
        {
            if (equipment) equipment.Equip(hammer);
            progress.ShowBuild(cover.bottom + Vector3.up * buildBarHeight);
            hammerPoint = cover.Center;
            hammering = true;
            GameManager gm = GameManager.Instance;
            GameManager.GamePhase startPhase = gm != null ? gm.CurrentPhase : default;
            int hits = 0, hitsNeeded = cover.isTower ? padBuildHits : fenceBuildHits;
            float seconds = cover.isTower ? padBuildSeconds : fenceBuildSeconds;
            for (float timer = 0f; timer < seconds; timer += Time.deltaTime)
            {
                if (!isActiveAndEnabled || (gm != null && gm.CurrentPhase != startPhase))
                    yield break;
                BuildFX.Tick(cover, Time.deltaTime);
                progress.SetProgress(timer / seconds);
                if (timer >= (hits + 1) * seconds / hitsNeeded)
                {
                    hits++;
                    BuildFX.PlayHit(cover, null);
                }
                yield return null;
            }

            Transform built = finish();
            if (built == null)
                yield break;
            BuildFX.PlayFinish(cover, built);
            SfxPlayer.Play(SfxCategory.Player, buildCompleteSounds, cover.Center, buildCompleteVolume);
        }
        finally
        {
            hammering = false;
            if (equipment) equipment.Unequip();
        }
    }

    float WorkSeconds(Component slot, bool isRepair) =>
        isRepair ? repairSeconds : slot is TowerSlot ? towerBuildSeconds : fenceBuildSeconds;

    int WorkHits(Component slot, bool isRepair) =>
        isRepair ? repairHits : slot is TowerSlot ? towerBuildHits : fenceBuildHits;

    static float HammerClipSpeed(float seconds) =>
        Mathf.Max(1, Mathf.RoundToInt(seconds / BurstSeconds)) * ClipBurstSeconds / seconds;

    IEnumerator HammerStructure(GatherProgressPresenter progress, Component slot,
        bool isRepair, System.Func<bool> finish)
    {
        try
        {
            if (equipment) equipment.Equip(hammer);
            progress.ShowBuild(slot.transform.position + Vector3.up * buildBarHeight);
            bool tower = slot is TowerSlot;
            float seconds = WorkSeconds(slot, isRepair);
            int hitsNeeded = WorkHits(slot, isRepair);
            float interval = seconds / hitsNeeded;
            GameManager gm = GameManager.Instance;
            GameManager.GamePhase startPhase = gm != null ? gm.CurrentPhase : default;
            Component existing = tower ? ((TowerSlot)slot).CurrentTower : ((FenceSlot)slot).CurrentFence;
            BuildFX.Volume cover = SmokeVolume(slot, tower, isRepair, existing);
            hammerPoint = cover.Center;
            hammering = true;

            // Repair: pay and heal up front through the normal repair call, then roll HP back and hand the healed
            // amount out over the repair time, so the HP bar fills while hammering.
            float healLeft = 0f;
            if (isRepair)
            {
                float before = StructureHp(existing);
                if (!finish())
                {
                    yield break;
                }
                healLeft = StructureHp(existing) - before;
                SetStructureHp(existing, before);
            }
            // Fixed speed (one full repair per repairSeconds); a nearly-full structure just finishes sooner.
            float healTotal = healLeft;
            float healPerSecond = Mathf.Max(SlotRepairAmount(slot), healTotal) / seconds;

            int hits = 0;
            float timer = 0f;
            while (isRepair ? healLeft > 0f && existing != null : hits < hitsNeeded)
            {
                if (slot == null || !isActiveAndEnabled || (gm != null && gm.CurrentPhase != startPhase))
                {
                    yield break;
                }

                BuildFX.Tick(cover, Time.deltaTime); // decorative: keeps the cloud boiling only while hammering
                if (healLeft > 0f && existing != null)
                {
                    float step = Mathf.Min(healLeft, healPerSecond * Time.deltaTime);
                    healLeft -= step;
                    SetStructureHp(existing, StructureHp(existing) + step);
                    SetSlotRepairPreview(slot, healLeft, true); // goal line stays put while HP grows into it
                }
                timer += Time.deltaTime;
                if (timer >= interval)
                {
                    timer -= interval;
                    hits++;
                    if (!isRepair)
                        progress.SetProgress((float)hits / hitsNeeded);
                    if (hits < hitsNeeded) // the last hit's effects come with the finish burst below
                    {
                        if (!isRepair) // repair smoke stays steady; only the finish bursts
                            BuildFX.PlayHit(cover, existing != null ? existing.transform : null);
                    }
                }

                if (isRepair)
                    progress.SetProgress(healTotal > 0f ? 1f - healLeft / healTotal : 1f);
                yield return null;
            }

            if (isRepair && existing != null)
                SetStructureHp(existing, StructureHp(existing) + healLeft); // frame-time rounding leftovers

            if (isRepair || finish())
            {
                Component built = isRepair ? null
                    : tower ? ((TowerSlot)slot).CurrentTower
                    : ((FenceSlot)slot).CurrentFence;
                BuildFX.PlayFinish(cover, built != null ? built.transform : null);
                SfxPlayer.Play(SfxCategory.Player, buildCompleteSounds, cover.Center, buildCompleteVolume);
            }
        }
        finally
        {
            hammering = false;
            if (equipment) equipment.Unequip();
            if (isRepair && slot != null)
                SetSlotRepairPreview(slot, 0f, false);
        }
    }

    static float StructureHp(Component s) =>
        s is FenceSegment f ? f.CurrentHp : s is ArrowTower t ? t.CurrentHp : 0f;

    static void SetStructureHp(Component s, float hp)
    {
        if (s is FenceSegment f) f.SetCurrentHp(hp);
        else if (s is ArrowTower t) t.SetCurrentHp(hp);
    }

    // Smoke volume fitted to what stands (or will stand) on the slot: the prefab being built/upgraded to and the
    // current structure, at the slot's spawn point and facing - so it follows each slot's size, direction and height.
    BuildFX.Volume SmokeVolume(Component slot, bool tower, bool isRepair, Component existing)
    {
        GameObject next = null;
        Transform origin;
        if (tower)
        {
            TowerSlot t = (TowerSlot)slot;
            origin = t.SpawnOrigin;
            if (!isRepair)
                next = existing == null ? t.StartingTowerPrefab : t.NextTierData != null ? t.NextTierData.TowerPrefab : null;
        }
        else
        {
            FenceSlot f = (FenceSlot)slot;
            origin = f.SpawnPoint;
            if (!isRepair && f.NextTierData != null)
                next = f.NextTierData.FencePrefab;
        }
        BuildFX.Volume v = BuildFX.Measure(origin, next, existing != null ? existing.gameObject : null);
        v.isTower = tower;
        return v;
    }
}
