using System.Runtime.CompilerServices;

// White-box ROM differential tests call internal helpers of the ported routines.
[assembly: InternalsVisibleTo("Kunio.Game.Core.Tests")]
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Kunio.Game.Presentation")]
