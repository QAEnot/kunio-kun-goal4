using System;

namespace Kunio.Client.Video;

/// <summary>Budget for a burst of already rendered network pictures. Never advance the audio clock here.</summary>
internal static class NetFrameQueue
{
    internal const int Limit = 6;

    // Keep the pictures due now and at most two waiting after the callback.
    // A normal single tick therefore has exactly the old 6 -> 3 catch-up budget.
    internal static int Drops(int queued, int due) =>
        due <= 0 || queued <= Limit ? 0 : Math.Max(0, queued - due - 2);

    // The last picture of each step is its endpoint. Prefer recent unseen
    // endpoints over intermediates.
    internal static void Select(ReadOnlySpan<long> steps, long shown, int slots, Span<bool> keep)
    {
        keep.Clear();
        int endpoints = 0;
        for (int i = steps.Length - 1; i >= 0 && slots > 0; i--)
        {
            if (i + 1 < steps.Length && (steps[i] == shown || steps[i] == steps[i + 1])) continue;
            keep[i] = true;
            endpoints++;
            slots--;
        }
        // All but the final two slots are consumed in one render callback.
        // Pack intermediates into that batch so the two later callbacks can
        // still show different steps. A partial head is safe here because
        // ConsumeFrame never defers a step that was already presented.
        if (endpoints >= 3)
        {
            for (int i = 0; i < steps.Length && slots > 0; i++)
            {
                if (keep[i]) continue;
                keep[i] = true;
                slots--;
            }
        }
        for (int i = steps.Length - 1; i >= 0 && slots > 0; i--)
        {
            if (keep[i]) continue;
            keep[i] = true;
            slots--;
        }
    }
}
