using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// A read of a ROM byte that a sparse <see cref="ClassicPrgRom"/> (built by <see cref="ClassicPrgRom.FromRanges"/>
    /// from a content pack) does not hold. Deliberately not a <see cref="NotSupportedException"/>: that one marks code
    /// paths Core has not ported, and callers that tolerate those must not swallow missing pack data.
    /// </summary>
    public sealed class ClassicDataMissingException : Exception
    {
        public ClassicDataMissingException(string kind, int offset)
            : base($"Classic {kind.ToUpperInvariant()} byte 0x{offset:X5} is not in the content pack (sparse ROM).")
        {
            Kind = kind;
            Offset = offset;
        }

        /// <summary>"prg" or "chr".</summary>
        public string Kind { get; }

        /// <summary>Offset inside PRG (iNES file offset minus 16) or CHR ROM.</summary>
        public int Offset { get; }
    }
}
