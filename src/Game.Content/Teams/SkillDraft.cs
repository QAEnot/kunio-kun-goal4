using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kunio.Game.Core.Flow;

namespace Kunio.Game.Content.TeamFiles;

/// <summary>Editable team-local skills. Frames are indexed pixels, never executable code or file paths.</summary>
public sealed class SkillDraft
{
    internal static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public string Name { get; set; } = "";
    public int Characters { get; set; }
    public int Buttons { get; set; } = 192;
    public int Direction { get; set; } = 1;
    public bool WithBall { get; set; } = true;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool InAir { get; set; }
    public bool RunOut { get; set; } = true;
    public List<PhaseDraft> Phases { get; set; } = new();

    public static SkillDraft Of(CustomSkill s) => new()
    {
        Name = s.Name, Characters = s.Characters, Buttons = s.Buttons, Direction = s.Direction,
        WithBall = s.WithBall, RunOut = s.RunOut, InAir = s.InAir,
        Phases = s.Phases.Select(p => new PhaseDraft
        {
            Steps = p.Steps, Direction = p.Direction, Speed = p.Speed, Pose = p.Pose, Jump = p.Jump,
            Pixels = p.Pixels.IsEmpty ? null : p.Pixels.ToArray()
        }).ToList()
    };

    public CustomSkill Compile()
    {
        if (Phases == null || Phases.Count > CustomSkill.MaxPhases || Phases.Exists(p => p == null))
            throw new ArgumentException("Invalid skill phases.");
        return new CustomSkill(Name, Characters, Buttons, Direction, WithBall, RunOut,
            Phases.Select(p => new SkillPhase(p.Steps, p.Direction, p.Speed, p.Pose, p.Pixels, p.Jump)), InAir);
    }

    // Include each pose or indexed frame in the presentation hash in team and phase order.
    internal static byte[] Artwork(IReadOnlyList<CustomSkill> skills)
    {
        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer);
        foreach (var skill in skills)
        {
            writer.Write((byte)skill.Phases.Count);
            foreach (var p in skill.Phases)
            {
                writer.Write((short)p.Pose);
                writer.Write(!p.Pixels.IsEmpty);
                writer.Write(p.Pixels);
            }
        }
        return buffer.ToArray();
    }

    internal static CustomSkill[] Parse(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() > CustomSkill.MaxSkills)
            throw new ArgumentException("Expected up to 16 skills.");
        var skills = value.EnumerateArray().Select(e =>
            (e.Deserialize<SkillDraft>(Json) ?? throw new ArgumentException("Missing skill.")).Compile()).ToArray();
        CustomSkill.ValidateSet(skills);
        return skills;
    }
}

public sealed class PhaseDraft
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public SkillJump Jump { get; set; }
    public int Steps { get; set; } = 4;
    public int Direction { get; set; } = 1;
    public int Speed { get; set; } = 4;
    public int Pose { get; set; } = -1;
    public byte[]? Pixels { get; set; }
}
