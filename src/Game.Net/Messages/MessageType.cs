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
        ModList = 0x16,
        ModRequest = 0x17,
        ModChunk = 0x18,
        ReportChunk = 0x19,
        RoomChat = 0x1A,
        LockerPreview = 0x1B,
        Input = 0x20,
        Confirmed = 0x21,
        Ping = 0x22,
        CommandRequest = 0x23,
        PlayerPings = 0x24,
        ResyncRequest = 0x30,
        State = 0x31,
        Leave = 0x40,
        Reconnect = 0x41,
        ServerNotice = 0x42,
        Invite = 0x43,

        // E30.b (protocol 8): the frozen floor's update and info messages (docs/UPDATES.md §2, §4, §5); never reused.
        UpdateOffer = 0x50,
        UpdateChoice = 0x51,
        PackageRequest = 0x52,
        PackageChunk = 0x53,
        RoomInfo = 0x54,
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

        /// <summary>E29.i (protocol 7): the name or the address is banned on this server.</summary>
        Banned = 10,

        /// <summary>E29.i: the room is locked; only a player with a kept slot may come back.</summary>
        Locked = 11,
    }

    /// <summary>LobbyRequest actions (NETPLAY.md §3, §5).</summary>
    public enum LobbyAction : byte
    {
        /// <summary>E24: a captain selects a player (A: player id in the list or the own team; 0 clears).</summary>
        Select = 1,
        /// <summary>E24: a captain places the selected player (A: own side, B: position 0-5).</summary>
        Place = 2,
        /// <summary>Ready (in the Room: a captain's draft ready).</summary>
        Ready = 3,
        NotReady = 4,
        /// <summary>E24: gives the captaincy (A: player id; in the Room a list player swaps with the captain).</summary>
        GiveCaptaincy = 5,
        /// <summary>The host kicks a player (A: player id).</summary>
        Kick = 6,
        /// <summary>The host starts the match in the Tactics phase (E5.e; §5 "when the host asks").</summary>
        StartMatch = 7,
        /// <summary>E24: a captain returns a player of the own team to the list (A: player id); one owed pick.</summary>
        Return = 8,
        /// <summary>E24: a captain asks to reset the draft.</summary>
        ResetAsk = 9,
        /// <summary>E24: the other captain answers the reset (A: 1 yes, 0 no).</summary>
        ResetAnswer = 10,
        /// <summary>E30.b (protocol 8): the player becomes a spectator (docs/UPDATES.md §5).</summary>
        ToSpectators = 11,
        /// <summary>E30.b: the spectator moves into the draft list (only when it could play).</summary>
        ToList = 12,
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
        /// <summary>E25.s: a captain's tune for the match (B config team, B tune 1-127), in Tactics or a held break.</summary>
        Music = 7,
        Career = 8,
        ReturnToTeams = 9,
        BotLevels = 10,
        SeatInvite = 11,
    }

    /// <summary>MenuEdit ReturnToTeams. A new request never answers a pending request.</summary>
    public enum ReturnAction : byte { Request = 0, Accept = 1, Decline = 2, Rematch = 3, EndSeries = 4 }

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

        /// <summary>E25.s: the server sets the match's tune <c>$055A</c> (B tune 1-127), the captains' choice (NETPLAY.md §8).</summary>
        Music = 6,
    }
}
