using System;
using System.Collections;
using UnityEngine;

// One player, one active job. PlayerInteractor advances it only while input is enabled.
internal sealed class PlayerWorkSession : IDisposable
{
    static readonly int WorkAction = Animator.StringToHash("WorkAction");
    static readonly int GatherSpeed = Animator.StringToHash("GatherSpeed");
    const int StructureAction = 4;
    readonly PlayerMovement movement;
    readonly Animator animator;
    IEnumerator job;
    public bool IsBusy => job != null;
    public bool IsGathering { get; private set; }
    public GatherProgressPresenter Progress { get; }

    public PlayerWorkSession(PlayerMovement movement, Animator animator, GatherProgressPresenter progress)
    {
        this.movement = movement;
        this.animator = animator;
        Progress = progress;
    }

    public void BeginGather(IEnumerator steps, Vector3 facing, GatherActionType action, float speed)
        => Begin(steps, facing, (int)action, speed);

    public void BeginStructure(IEnumerator steps, Vector3 facing, float speed)
        => Begin(steps, facing, StructureAction, speed);

    void Begin(IEnumerator steps, Vector3 facing, int action, float speed)
    {
        if (IsBusy)
            throw new InvalidOperationException("Player is already working.");

        Progress.Hide();
        IsGathering = action != StructureAction;
        job = steps;
        if (movement != null)
            movement.SetMovementLocked(true, facing);
        if (animator != null)
        {
            animator.SetFloat(GatherSpeed, speed);
            animator.SetInteger(WorkAction, action);
        }
        Tick();
    }

    // Jobs yield null once per frame. Dispose also runs their finally blocks on cancellation.
    public void Tick()
    {
        if (job == null || Time.timeScale == 0f)
            return;

        bool running = false;
        try
        {
            running = job.MoveNext();
        }
        finally
        {
            if (!running)
                Cancel(true);
        }
    }

    public void Cancel(bool unlockMovement)
    {
        if (job == null)
            return;
        var previous = job;
        job = null;
        IsGathering = false;
        (previous as IDisposable)?.Dispose();
        Progress.Hide();
        if (animator != null)
        {
            animator.SetInteger(WorkAction, 0);
            animator.SetFloat(GatherSpeed, 1f);
        }
        if (unlockMovement && movement != null)
            movement.SetMovementLocked(false);
    }

    public void Dispose()
    {
        Cancel(false);
        Progress.Dispose();
    }
}
