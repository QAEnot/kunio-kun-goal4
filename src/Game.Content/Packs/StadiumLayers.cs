using System;
using System.Collections.Generic;
using System.Linq;

namespace Kunio.Game.Content.Packs;

/// <summary>Groups are local to one background. Indices always refer to the full design array.</summary>
public static class StadiumLayers
{
    public const int MaxName = 40;
    public static bool ValidName(string? value) => value == null ||
        (value.Length is > 0 and <= MaxName && value == value.Trim() && !value.Any(char.IsControl));

    public static int[] Members(StadiumObject[] items, int index)
    {
        var item = items[index];
        return item.Group == null ? [index] : Enumerable.Range(0, items.Length)
            .Where(i => items[i].Stands == item.Stands && items[i].Group == item.Group).ToArray();
    }

    public static (int X, int Y) ClampMove(StadiumObject[] items, int[] members, int dx, int dy)
    {
        foreach (int i in members)
        {
            var o = items[i];
            if (o.Locked) return (0, 0);
            dx = Math.Clamp(dx, -o.X, (o.Stands ? StadiumFile.StandWidth : StadiumFile.PitchWidth) - o.X - o.Width);
            dy = Math.Clamp(dy, -o.Y, (o.Stands ? StadiumFile.StandHeight : StadiumFile.PitchHeight) - o.Y - o.Height);
        }
        return (dx, dy);
    }

    // Move past the adjacent group, preserving order within each group and the other map's slots.
    public static int[]? Order(StadiumObject[] items, int index, int delta)
    {
        if (delta != 1 && delta != -1) return null;
        var moving = Members(items, index);
        int edge = delta > 0 ? moving[^1] : moving[0];
        int next = edge + delta;
        while ((uint)next < items.Length && items[next].Stands != items[index].Stands) next += delta;
        if ((uint)next >= items.Length) return null;
        var adjacent = Members(items, next);
        var slots = moving.Concat(adjacent).OrderBy(i => i).ToArray();
        if (slots.Any(i => items[i].Locked)) return null;
        var order = Enumerable.Range(0, items.Length).ToArray();
        int n = 0;
        foreach (var i in delta > 0 ? adjacent.Concat(moving) : moving.Concat(adjacent))
            order[slots[n++]] = i;
        return order;
    }

    // Collapse selected layers into a single block at the frontmost selected position.
    public static int[]? GroupOrder(StadiumObject[] items, int[] selection)
    {
        if (selection.Length < 2) return null;
        var slots = Enumerable.Range(0, items.Length).Where(i => items[i].Stands == items[selection[0]].Stands).ToArray();
        var chosen = new HashSet<int>(selection);
        if (chosen.Count != selection.Length || selection.Any(i => !slots.Contains(i) || items[i].Locked || items[i].Group != null))
            return null;
        int last = selection.Max();
        var order = Enumerable.Range(0, items.Length).ToArray();
        int n = 0;
        foreach (int i in slots.Where(i => i <= last && !chosen.Contains(i)).Concat(selection.OrderBy(i => i)))
        {
            if (items[i].Locked && slots[n] != i) return null;
            order[slots[n++]] = i;
        }
        return order;
    }
}
