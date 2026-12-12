using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Everything the spawner needs to build one level segment.
/// </summary>
public struct SegmentPlan
{
    public ObstacleSpawnerSimple.FlightPattern pattern;
    public int ringCount;
    /// <summary>0..1 difficulty actually used for this segment (after adaptation).</summary>
    public float difficulty;
    public bool isBreather;
    public float movingChance;
    public float moveSpeedMin;
    public float moveSpeedMax;
    public float ringScale;
    public float minStepDistance;
    public float hazardChance;
    public float splitGateChance;
    public float specialRingChance;
}

/// <summary>
/// Plans level pacing segment by segment: a smooth difficulty ramp, intensity waves with breather
/// segments, adaptation to recent player performance, and a no-repeat pattern bag.
/// Plain C# (no scene dependencies) so it can be unit-tested and reused by any spawner.
/// </summary>
[Serializable]
public class FlightPacingDirector
{
    [Header("Ramp")]
    [Tooltip("Segments until difficulty reaches ~63% of its maximum.")]
    [Min(1f)] public float rampSegments = 9f;
    [Tooltip("Segments at the start of a run that always stay gentle.")]
    [Min(0)] public int warmupSegments = 2;

    [Header("Intensity Waves")]
    [Tooltip("Every Nth segment is a breather: fewer, larger, static rings with more coins.")]
    [Min(2)] public int breatherEvery = 5;

    [Header("Adaptation")]
    [Tooltip("How far a struggling player's difficulty is eased (0..1).")]
    [Range(0f, 0.5f)] public float maxEase = 0.25f;
    [Tooltip("How far a player on a hot streak is pushed (0..1).")]
    [Range(0f, 0.5f)] public float maxPush = 0.15f;
    [Tooltip("How many recent ring results are considered.")]
    [Min(4)] public int performanceWindow = 10;

    [Header("Ranges (easy → hard)")]
    public Vector2Int ringCountRange = new Vector2Int(3, 6);
    public Vector2 ringScaleRange = new Vector2(0.86f, 0.66f);
    public Vector2 minStepRange = new Vector2(3.4f, 5.0f);
    public Vector2 movingChanceRange = new Vector2(0f, 0.65f);
    public Vector2 moveSpeedRange = new Vector2(1.2f, 3.4f);
    public Vector2 hazardChanceRange = new Vector2(0f, 0.65f);

    private readonly Queue<bool> recentResults = new Queue<bool>();
    private readonly List<ObstacleSpawnerSimple.FlightPattern> patternBag = new List<ObstacleSpawnerSimple.FlightPattern>();
    private ObstacleSpawnerSimple.FlightPattern lastPattern = (ObstacleSpawnerSimple.FlightPattern)(-1);
    private System.Random rng = new System.Random();

    public void SetSeed(int seed) => rng = new System.Random(seed);

    public void Reset()
    {
        recentResults.Clear();
        patternBag.Clear();
        lastPattern = (ObstacleSpawnerSimple.FlightPattern)(-1);
    }

    /// <summary>Feed every ring/hazard outcome so pacing can adapt.</summary>
    public void RecordResult(bool success)
    {
        recentResults.Enqueue(success);
        while (recentResults.Count > performanceWindow)
            recentResults.Dequeue();
    }

    /// <summary>
    /// -1 (struggling) .. +1 (flawless). 0 until enough results are known.
    /// </summary>
    public float PerformanceScore
    {
        get
        {
            if (recentResults.Count < 4)
                return 0f;
            int successes = 0;
            foreach (bool r in recentResults)
                if (r) successes++;
            float rate = (float)successes / recentResults.Count;
            // 85%+ success reads as cruising, below 60% as struggling.
            return Mathf.Clamp((rate - 0.72f) / 0.18f, -1f, 1f);
        }
    }

    public static float BaseDifficulty(int segIndex, int warmupSegments, float rampSegments)
    {
        int effective = Mathf.Max(0, segIndex - warmupSegments);
        return 1f - Mathf.Exp(-effective / Mathf.Max(1f, rampSegments));
    }

    public bool IsBreather(int segIndex) =>
        segIndex > warmupSegments && breatherEvery > 1 && (segIndex - warmupSegments) % breatherEvery == 0;

    public SegmentPlan PlanSegment(int segIndex)
    {
        float baseD = BaseDifficulty(segIndex, warmupSegments, rampSegments);
        float perf = PerformanceScore;
        float adapt = perf < 0f ? perf * maxEase : perf * maxPush;
        float d = segIndex <= warmupSegments ? 0f : Mathf.Clamp01(baseD + adapt);

        var plan = new SegmentPlan { difficulty = d };

        if (IsBreather(segIndex))
        {
            plan.isBreather = true;
            plan.pattern = ObstacleSpawnerSimple.FlightPattern.GentleArc;
            plan.ringCount = ringCountRange.x;
            plan.ringScale = ringScaleRange.x;
            plan.minStepDistance = minStepRange.x;
            plan.movingChance = 0f;
            plan.moveSpeedMin = moveSpeedRange.x;
            plan.moveSpeedMax = moveSpeedRange.x;
            plan.hazardChance = 0f;
            plan.splitGateChance = 0f;
            plan.specialRingChance = 0.6f; // reward lane: more gold/turbo rings
            return plan;
        }

        plan.pattern = segIndex <= warmupSegments ? ObstacleSpawnerSimple.FlightPattern.GentleArc : DrawPattern(d);
        plan.ringCount = Mathf.RoundToInt(Mathf.Lerp(ringCountRange.x, ringCountRange.y, d) + (float)(rng.NextDouble() - 0.5));
        plan.ringCount = Mathf.Clamp(plan.ringCount, ringCountRange.x, ringCountRange.y);
        plan.ringScale = Mathf.Lerp(ringScaleRange.x, ringScaleRange.y, d);
        plan.minStepDistance = Mathf.Lerp(minStepRange.x, minStepRange.y, d);
        plan.movingChance = segIndex <= warmupSegments ? 0f : Mathf.Lerp(movingChanceRange.x, movingChanceRange.y, d);
        float speed = Mathf.Lerp(moveSpeedRange.x, moveSpeedRange.y, d);
        plan.moveSpeedMin = Mathf.Max(moveSpeedRange.x, speed - 0.5f);
        plan.moveSpeedMax = speed + 0.4f;
        plan.hazardChance = segIndex <= warmupSegments ? 0f : Mathf.Lerp(hazardChanceRange.x, hazardChanceRange.y, d);
        plan.splitGateChance = d < 0.2f ? 0f : Mathf.Lerp(0.25f, 0.55f, d);
        plan.specialRingChance = Mathf.Lerp(0.15f, 0.35f, d);
        return plan;
    }

    /// <summary>
    /// Shuffle bag of patterns unlocked at this difficulty; never repeats the previous pattern.
    /// </summary>
    private ObstacleSpawnerSimple.FlightPattern DrawPattern(float d)
    {
        if (patternBag.Count == 0)
        {
            foreach (var p in PatternsForDifficulty(d))
                patternBag.Add(p);
            for (int i = patternBag.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (patternBag[i], patternBag[j]) = (patternBag[j], patternBag[i]);
            }
        }

        int pick = 0;
        if (patternBag.Count > 1 && patternBag[0] == lastPattern)
            pick = 1;

        var pattern = patternBag[pick];
        patternBag.RemoveAt(pick);
        lastPattern = pattern;
        return pattern;
    }

    public static IEnumerable<ObstacleSpawnerSimple.FlightPattern> PatternsForDifficulty(float d)
    {
        yield return ObstacleSpawnerSimple.FlightPattern.GentleArc;
        yield return ObstacleSpawnerSimple.FlightPattern.Slalom;
        yield return ObstacleSpawnerSimple.FlightPattern.ClimbAndDive;
        if (d >= 0.2f) yield return ObstacleSpawnerSimple.FlightPattern.SkyDiveDrop;
        if (d >= 0.35f) yield return ObstacleSpawnerSimple.FlightPattern.DoubleWave;
        if (d >= 0.5f) yield return ObstacleSpawnerSimple.FlightPattern.CorkscrewHelix;
        if (d >= 0.65f) yield return ObstacleSpawnerSimple.FlightPattern.CenterGauntlet;
    }
}
