using System;

namespace CeremonialBeast.CeremonialBeastCode.Character;

internal readonly record struct BeastPose(float HeadRotation, float ShoulderRotation, float ChestY, float ChestScaleY)
{
    internal static BeastPose Neutral => new(0f, 0f, 0f, 1f);

    internal static bool IsLowHealth(decimal hp, decimal maxHp) => hp > 0m && maxHp > 0m && hp * 4m < maxHp;

    internal static bool CanBreathe(bool alive, bool ringing, string? clip, decimal hp, decimal maxHp) =>
        alive && !ringing && clip == "idle_loop" && IsLowHealth(hp, maxHp);

    internal static BeastPose Breathing(float seconds, float weight = 1f)
    {
        float breath = (1f + MathF.Sin(seconds * MathF.Tau * 1.6f)) * 0.5f;
        return new((10f - breath * 2.5f) * weight, (-2f + breath) * weight,
            breath * 4f * weight, 1f + breath * 0.025f * weight);
    }

    internal static BeastPose AntlerToss(float seconds, float hitDelay)
    {
        float impact = Math.Max(hitDelay, 0.05f);
        float windup = impact * 0.7f;
        float head;
        float lift;
        if (seconds < windup)
        {
            float t = Smooth(seconds / windup);
            head = 30f * t;
            lift = -6f * t;
        }
        else if (seconds < impact)
        {
            float t = Smooth((seconds - windup) / (impact - windup));
            head = 30f - 57f * t;
            lift = -6f + 23f * t;
        }
        else
        {
            float t = 1f - Smooth((seconds - impact) / 0.5f);
            head = -27f * t;
            lift = 17f * t;
        }
        return new(head, -head * 0.16f, lift, 1f);
    }

    private static float Smooth(float value)
    {
        float t = Math.Clamp(value, 0f, 1f);
        return t * t * (3f - 2f * t);
    }
}
