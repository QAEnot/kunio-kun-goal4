using System.Runtime.CompilerServices;

// White-box ROM differential tests call internal helpers of the ported routines.
[assembly: InternalsVisibleTo("Kunio.Game.Core.Tests")]
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Kunio.Game.Presentation")]
// E8.a: the ROM read inventory collector (tests/Game.Core.Tests/RomReadCollector.cs) sets ClassicPrgRom.ReadObserver.
[assembly: InternalsVisibleTo("Kunio.Game.Presentation.Tests")]
