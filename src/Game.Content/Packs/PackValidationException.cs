using System;

namespace Kunio.Game.Content.Packs
{
    /// <summary>Error codes of docs/CONTENT_PACKS.md §8.</summary>
    public enum PackError
    {
        ManifestMissing,
        ManifestInvalid,
        UnsupportedFormat,
        UnknownField,
        InvalidPath,
        DuplicateId,
        BaseMissing,
        SeveralBases,
        MissingRequirement,
        FileMissing,
        SizeMismatch,
        HashMismatch,
        RangeInvalid,
        RomMismatch,
        PatchOutsideBase,
        InvalidValue,
        GraphicsTouchesGameplayChr,
        LimitExceeded,
        KindNotSupported,
        UnknownTeam,
        DuplicateTeam,
        UnknownSuper,
    }

    /// <summary>A pack that cannot be loaded: code, pack id, file path and detail (docs/CONTENT_PACKS.md §8).</summary>
    public sealed class PackValidationException : Exception
    {
        public PackValidationException(PackError code, string? packId, string? path, string detail)
            : base($"{code}: {(packId is null ? "" : $"pack '{packId}' ")}{(path is null ? "" : $"file '{path}' ")}{detail}".Trim())
        {
            Code = code;
            PackId = packId;
            Path = path;
            Detail = detail;
        }

        public PackError Code { get; }
        public string? PackId { get; }
        public string? Path { get; }
        public string Detail { get; }
    }

    /// <summary>A non-fatal finding while resolving packs (docs/CONTENT_PACKS.md §5: <c>OverrideConflict</c>).</summary>
    public sealed record PackWarning(string Code, string Message);
}
