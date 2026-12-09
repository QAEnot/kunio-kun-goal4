namespace Kunio.Game.Net.Messages
{
    /// <summary>The first byte of every message (NETPLAY.md §3).</summary>
    public enum MessageType : byte
    {
        Hello = 0x01,
        Challenge = 0x02,
        Auth = 0x03,
        Welcome = 0x04,
        Reject = 0x05,
        LobbyState = 0x10,
        LobbyRequest = 0x11,
        PeerInfo = 0x12,
        MenuEdit = 0x13,
        Start = 0x14,
        Players = 0x15,
        Input = 0x20,
        Confirmed = 0x21,
        Ping = 0x22,
        CommandRequest = 0x23,
        ResyncRequest = 0x30,
        State = 0x31,
        Leave = 0x40,
        Reconnect = 0x41,
    }

    /// <summary>Why a connection ends (NETPLAY.md §10): <see cref="Reject"/> carries 1-9, <see cref="Leave"/> also 0.</summary>
    public enum CloseReason : byte
    {
        /// <summary>The player quit (Leave only).</summary>
        Quit = 0,
        VersionMismatch = 1,
        BadKey = 2,
        NotAllowed = 3,
        Full = 4,
        StartMismatch = 5,
        Desync = 6,
        Kicked = 7,
        ServerShutdown = 8,
        PackMismatch = 9,
    }

    /// <summary>LobbyRequest actions (NETPLAY.md §3, §5).</summary>
    public enum LobbyAction : byte
    {
        TakeHumanNumber = 1,
        LeaveHumanNumber = 2,
        Ready = 3,
        NotReady = 4,
        MakeCaptain = 5,
        Kick = 6,
        /// <summary>The host starts the match in the Tactics phase (E5.e; §5 "when the host asks").</summary>
        StartMatch = 7,
    }

    /// <summary>Lobby phases (NETPLAY.md §5).</summary>
    public enum LobbyPhase : byte
    {
        Room = 0,
        TeamSelect = 1,
        Tactics = 2,
        Match = 3,
        Result = 4,
    }

    /// <summary>What a MenuEdit changes (NETPLAY.md §5).</summary>
    public enum MenuEditKind : byte
    {
        Settings = 1,
        TeamPick = 2,
        /// <summary>E20.e: a captain's kit for their side (NETPLAY.md §5).</summary>
        Kit = 3,
        Autoban = 4,
        Lineup = 5,
        NextGame = 6,
    }

    /// <summary>Match commands (NETPLAY.md §8).</summary>
    public enum CommandId : byte
    {
        ReleasePause = 1,
        EndBreak = 2,
        SetController = 3,
        SwapPositions = 4,

        /// <summary>E5.q: a human's vote in a held break while its team has absent humans (B 1 wait, 0 go on). A request only: the
        /// server keeps the votes; never in Confirmed.</summary>
        BreakVote = 5,
    }
}
