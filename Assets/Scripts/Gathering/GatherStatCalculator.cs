using System;
using UnityEngine;

// Snapshot at the start of a gather. Per-run bonuses never modify shared assets.
public readonly struct GatherStats
{
    public int Power { get; }
    public float PlaybackSpeed { get; }

    internal GatherStats(int power, float playbackSpeed)
    {
        Power = power;
        PlaybackSpeed = playbackSpeed;
    }
}

public static class GatherStatCalculator
{
    // A speed bonus of 0.25 is +25%. Apply this multiplier only to the gathering state.
    public static GatherStats Calculate(GatherActionData action, int powerBonus = 0, float speedBonus = 0f)
    {
        if (!action) throw new ArgumentNullException(nameof(action));
        var tool = action.RequiredTool;
        if (!tool) throw new InvalidOperationException($"Missing gathering tool on {action.name}.");

        int power = Mathf.Max(1, tool.GatherPower + powerBonus);
        float speed = action.BasePlaybackSpeed * tool.GatherSpeed * (1f + speedBonus);
        return new GatherStats(power, Mathf.Max(.01f, speed));
    }
}
