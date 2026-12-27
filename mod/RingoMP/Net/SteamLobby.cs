using Serilog;
using Steamworks;

namespace RingoMP.Net
{
    /// Rooms are Steam lobbies. They only introduce the players: everything after
    /// that runs over a direct link to the room's owner.
    public sealed class SteamLobby
    {
        const int Capacity = NetSession.MaxPlayers;
        const int MaxListedRooms = 50;
        const double MemberRefreshSeconds = 2;
        const double PublishIntervalSeconds = 0.5;
        const double OwnerChangeGraceSeconds = 5;
        const string LockedKey = "locked";
        const string PublicKey = "public";
        const string MarkKey = "ringomp";
        // Protocol 2 requires a final door decision before any client leaves.
        const string MarkValue = "2";
        const string NameKey = "name";
        const string RunKey = "run";
        const string LevelKey = "level";
        const string ConnectKey = "connect";
        const string ConnectArgument = "+connect_lobby";

        readonly ILogger log;
        readonly NetSession net;
        readonly Callback<GameLobbyJoinRequested_t> joinRequested;
        readonly Callback<LobbyDataUpdate_t> dataUpdated;
        readonly Callback<LobbyChatUpdate_t> membersChanged;
        readonly CallResult<LobbyCreated_t> created;
        readonly CallResult<LobbyEnter_t> entered;
        readonly CallResult<LobbyMatchList_t> listed;
        readonly RoomDirectory directory = new();
        CSteamID owner = CSteamID.Nil;
        CSteamID local = CSteamID.Nil;
        double memberAge;
        int linksInRoster;
        double untilPublish;
        double noHostSeconds;
        readonly HashSet<ulong> kicked = [];
        CSteamID lobby = CSteamID.Nil;
        CSteamID joinAtStart = CSteamID.Nil;
        CSteamID dialled = CSteamID.Nil;
        ELobbyType visibility = ELobbyType.k_ELobbyTypeFriendsOnly;
        bool locked;
        bool manualRefresh;
        bool defaultPublic;
        bool hosting;
        string toldRun = "";
        string toldLevel = "";

        public IReadOnlyList<RoomInfo> Rooms => directory.Rooms;
        public IReadOnlyList<RoomMember> Members { get; private set; } = [];
        public ulong RoomId => lobby.m_SteamID;
        public bool InRoom => lobby != CSteamID.Nil;
        public bool IsOwner => InRoom && owner == local;
        public bool Locked => locked;
        public bool IsPublic => InRoom ? visibility == ELobbyType.k_ELobbyTypePublic : defaultPublic;
        public bool Refreshing => directory.Refreshing && (manualRefresh || !directory.HasSnapshot);
        public bool RefreshFailed => directory.Failed;
        public Phrase? Pending { get; private set; }
        public Phrase? Message { get; private set; }
        public bool ShowRequested { get; set; }

        public SteamLobby(ILogger log, NetSession net)
        {
            this.log = log;
            this.net = net;
            joinRequested = Callback<GameLobbyJoinRequested_t>.Create(r => AcceptInvite(r.m_steamIDLobby));
            dataUpdated = Callback<LobbyDataUpdate_t>.Create(OnDataUpdated);
            membersChanged = Callback<LobbyChatUpdate_t>.Create(OnMembersChanged);
            created = CallResult<LobbyCreated_t>.Create(OnCreated);
            entered = CallResult<LobbyEnter_t>.Create(OnEntered);
            listed = CallResult<LobbyMatchList_t>.Create(OnListed);
            net.Refused = phrase =>
            {
                Message = phrase;
                ShowRequested = true;
            };
            net.KickedOut = OnKicked;
            ReadLaunchArguments();
        }

        // DCCM's own host only sees itself in .NET's view of the command line.
        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        static extern IntPtr GetCommandLineW();

        /// Steam starts the game with this when a friend accepts an invite or uses
        /// "Join Game" while the game is closed.
        void ReadLaunchArguments()
        {
            var arguments = System.Runtime.InteropServices.Marshal.PtrToStringUni(GetCommandLineW())!
                .Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var at = Array.IndexOf(arguments, ConnectArgument);
            if (at >= 0 && at + 1 < arguments.Length && ulong.TryParse(arguments[at + 1], out var id))
            {
                log.Information("RINGO started to join lobby {id}", id);
                joinAtStart = new CSteamID(id);
            }
        }

        public void Update(double dt)
        {
            SteamAPI.RunCallbacks();
            if (joinAtStart != CSteamID.Nil && dc.Main.Class.ME?.curProcess is dc.pr.TitleScreen)
            {
                var target = joinAtStart;
                joinAtStart = CSteamID.Nil;
                AcceptInvite(target);
            }
            directory.Update(dt);
            if (!InRoom)
            {
                return;
            }
            var current = SteamMatchmaking.GetLobbyOwner(lobby);
            if (!current.IsValid())
            {
                WaitForHost(dt);
                return;
            }
            if (Message == Phrase.StillSyncing && net.ReadyToStart)
            {
                Message = null;
            }
            memberAge += dt;
            if (owner != current || linksInRoster != net.Transport.Links.Count || memberAge >= MemberRefreshSeconds)
            {
                owner = current;
                UpdateMembers();
            }
            if (IsOwner)
            {
                noHostSeconds = 0;
                TakeOver();
                untilPublish -= dt;
                if (hosting && untilPublish <= 0)
                {
                    PublishState();
                    untilPublish = PublishIntervalSeconds;
                }
            }
            else if (Pending == null && owner != dialled)
            {
                // The owner left and Steam handed the room to someone else, who hosts it now.
                log.Information("RINGO the room has a new owner");
                net.HostLeft();
                Dial(owner);
            }
            else if (net.Connected || net.LinkDown || Pending != null)
            {
                // Established links have their own reconnect window in NetSession.
                noHostSeconds = 0;
            }
            else
            {
                WaitForHost(dt);
            }
        }

        void WaitForHost(double dt)
        {
            noHostSeconds += dt;
            if (noHostSeconds < (net.PeerLeft ? OwnerChangeGraceSeconds : net.GiveUpSeconds))
            {
                return;
            }
            log.Warning("RINGO host unavailable, returning to the room list");
            Leave();
            Message = Phrase.HostUnavailable;
            Notice.Say(Phrase.HostUnavailable);
        }

        void AcceptInvite(CSteamID room)
        {
            ShowRequested = true;
            Join(room);
        }

        void Dial(CSteamID owner)
        {
            noHostSeconds = 0;
            dialled = owner;
            hosting = false;
            net.Attach(SteamTransport.JoinP2P(log, owner), NetRole.Client);
        }

        /// Steam hands a room to one of those left in it when its owner's game is gone.
        /// The session went on alone by then, and now waits here for the others.
        void TakeOver()
        {
            if (hosting)
            {
                return;
            }
            // Only a host that left its room hands it on, so there is no waiting for it.
            if (net.Role == NetRole.Client)
            {
                net.HostLeft();
            }
            log.Information("RINGO this player now owns room {id}", lobby.m_SteamID);
            ReadSettings();
            Open();
            if (hosting)
            {
                Notice.Say(Phrase.NowHosting);
            }
        }

        /// What a room's owner keeps up: its name, the way in, and the link to listen on.
        void Open()
        {
            net.FinishRetiring();
            var transport = SteamTransport.HostP2P(log, MayConnect, Capacity);
            if (!transport.Listening)
            {
                transport.Dispose();
                Close();
                Message = Phrase.CreateRoomFailed;
                return;
            }
            hosting = true;
            untilPublish = 0;
            PublishSettings();
            SteamMatchmaking.SetLobbyData(lobby, MarkKey, MarkValue);
            SteamMatchmaking.SetLobbyData(lobby, NameKey, $"{SteamFriends.GetPersonaName()}");
            SteamFriends.SetRichPresence(ConnectKey, $"{ConnectArgument} {lobby.m_SteamID}");
            dialled = local;
            net.Attach(transport, NetRole.Host);
        }

        void PublishState()
        {
            var run = net.InRun ? "1" : "0";
            var level = net.LevelId ?? "";
            if (run != toldRun || level != toldLevel)
            {
                toldRun = run;
                toldLevel = level;
                SteamMatchmaking.SetLobbyData(lobby, RunKey, run);
                SteamMatchmaking.SetLobbyData(lobby, LevelKey, level);
            }
        }

        void PublishSettings()
        {
            SteamMatchmaking.SetLobbyData(lobby, LockedKey, locked ? "1" : "0");
            SteamMatchmaking.SetLobbyData(lobby, PublicKey, IsPublic ? "1" : "0");
        }

        void ReadSettings()
        {
            locked = SteamMatchmaking.GetLobbyData(lobby, LockedKey) == "1";
            visibility = Visibility(SteamMatchmaking.GetLobbyData(lobby, PublicKey) == "1");
        }

        static ELobbyType Visibility(bool everyone) =>
            everyone ? ELobbyType.k_ELobbyTypePublic : ELobbyType.k_ELobbyTypeFriendsOnly;

        public void Create()
        {
            if (Pending != null || InRoom)
            {
                return;
            }
            Pending = Phrase.CreatingRoom;
            Message = null;
            visibility = Visibility(defaultPublic);
            log.Information("RINGO creating a room");
            created.Set(SteamMatchmaking.CreateLobby(visibility, Capacity));
            if (!created.IsActive())
            {
                Pending = null;
                Message = Phrase.CreateRoomFailed;
            }
        }

        void OnCreated(LobbyCreated_t result, bool failed)
        {
            Pending = null;
            if (failed || result.m_eResult != EResult.k_EResultOK)
            {
                log.Warning("RINGO no room: {r}", result.m_eResult);
                Message = Phrase.CreateRoomFailed;
                return;
            }
            Enter(new CSteamID(result.m_ulSteamIDLobby), SteamUser.GetSteamID());
            log.Information("RINGO room {id} is open", lobby.m_SteamID);
            Open();
        }

        void Enter(CSteamID id, CSteamID host)
        {
            listed.Cancel();
            directory.Clear();
            lobby = id;
            local = SteamUser.GetSteamID();
            owner = host;
            Message = null;
            UpdateMembers();
        }

        public void Refresh(bool manual = true)
        {
            if (InRoom || Pending != null)
            {
                return;
            }
            if (manual)
            {
                Message = null;
            }
            if (directory.Refreshing)
            {
                manualRefresh |= manual;
                return;
            }
            manualRefresh = manual;
            directory.Begin();
            FindFriendsRooms();
            SteamMatchmaking.AddRequestLobbyListStringFilter(MarkKey, MarkValue, ELobbyComparison.k_ELobbyComparisonEqual);
            SteamMatchmaking.AddRequestLobbyListResultCountFilter(MaxListedRooms);
            listed.Set(SteamMatchmaking.RequestLobbyList());
            if (!listed.IsActive())
            {
                directory.Listed(true);
            }
        }

        /// Friends-only rooms never show in the public list, but friends' status names them.
        void FindFriendsRooms()
        {
            var flags = EFriendFlags.k_EFriendFlagImmediate;
            var count = SteamFriends.GetFriendCount(flags);
            var app = SteamUtils.GetAppID();
            for (var i = 0; i < count; i++)
            {
                var friend = SteamFriends.GetFriendByIndex(i, flags);
                if (SteamFriends.GetFriendGamePlayed(friend, out var game) && game.m_steamIDLobby.IsValid()
                    && game.m_gameID.AppID() == app && directory.ExpectFriend(game.m_steamIDLobby.m_SteamID)
                    && !SteamMatchmaking.RequestLobbyData(game.m_steamIDLobby))
                {
                    directory.ReceivedFriend(game.m_steamIDLobby.m_SteamID);
                }
            }
        }

        void OnListed(LobbyMatchList_t result, bool failed)
        {
            for (var i = 0; !failed && i < result.m_nLobbiesMatching; i++)
            {
                AddRoom(SteamMatchmaking.GetLobbyByIndex(i));
            }
            directory.Listed(failed);
            log.Information("RINGO public listing returned {n} rooms, failed={failed}", result.m_nLobbiesMatching, failed);
        }

        void OnDataUpdated(LobbyDataUpdate_t update)
        {
            if (directory.ReceivedFriend(update.m_ulSteamIDLobby) && update.m_bSuccess != 0)
            {
                AddRoom(new CSteamID(update.m_ulSteamIDLobby));
            }
            if (InRoom && update.m_ulSteamIDLobby == lobby.m_SteamID && !IsOwner && update.m_bSuccess != 0)
            {
                ReadSettings();
            }
        }

        void AddRoom(CSteamID id)
        {
            if (SteamMatchmaking.GetLobbyData(id, MarkKey) != MarkValue)
            {
                return;
            }
            var members = SteamMatchmaking.GetNumLobbyMembers(id);
            var capacity = SteamMatchmaking.GetLobbyMemberLimit(id);
            directory.Add(new RoomInfo(id.m_SteamID, SteamMatchmaking.GetLobbyData(id, NameKey), members, capacity,
                SteamMatchmaking.GetLobbyData(id, RunKey) == "1", SteamMatchmaking.GetLobbyData(id, LevelKey),
                SteamMatchmaking.GetLobbyData(id, LockedKey) == "1"));
        }

        public void JoinListed(ulong id)
        {
            // A refresh can finish on the same frame as a click.
            if (!InRoom && Rooms.Any(r => r.Id == id && r.Open))
            {
                Join(new CSteamID(id));
            }
        }

        void Join(CSteamID room)
        {
            if (Pending != null || room == lobby)
            {
                return;
            }
            Pending = Phrase.JoiningRoom;
            Message = null;
            log.Information("RINGO joining room {id}", room.m_SteamID);
            entered.Set(SteamMatchmaking.JoinLobby(room));
            if (!entered.IsActive())
            {
                Pending = null;
                Message = Phrase.JoinRoomFailed;
            }
        }

        void OnEntered(LobbyEnter_t result, bool failed)
        {
            Pending = null;
            if (failed || result.m_EChatRoomEnterResponse != (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess)
            {
                log.Warning("RINGO could not enter the room: {r}", result.m_EChatRoomEnterResponse);
                Message = Phrase.JoinRoomFailed;
                return;
            }
            var id = new CSteamID(result.m_ulSteamIDLobby);
            var host = SteamMatchmaking.GetLobbyOwner(id);
            var protocol = SteamMatchmaking.GetLobbyData(id, MarkKey);
            if (!host.IsValid() || protocol != MarkValue)
            {
                SteamMatchmaking.LeaveLobby(id);
                Message = !string.IsNullOrEmpty(protocol) && protocol != MarkValue
                    ? Phrase.IncompatibleRoom : Phrase.JoinRoomFailed;
                return;
            }
            // Accepting an invite must not cost the current room if joining fails.
            Leave();
            Enter(id, host);
            ReadSettings();
            if (IsOwner)
            {
                Open();
            }
            else
            {
                Dial(host);
            }
        }

        void OnMembersChanged(LobbyChatUpdate_t change)
        {
            if (InRoom && change.m_ulSteamIDLobby == lobby.m_SteamID)
            {
                UpdateMembers();
                log.Information("RINGO room members changed: {n}", Members.Count);
            }
        }

        void UpdateMembers()
        {
            memberAge = 0;
            linksInRoster = net.Transport.Links.Count;
            var count = SteamMatchmaking.GetNumLobbyMembers(lobby);
            var members = new List<RoomMember>(count);
            for (var i = 0; i < count; i++)
            {
                var id = SteamMatchmaking.GetLobbyMemberByIndex(lobby, i);
                var ping = id == local ? null : net.PingMs(id.m_SteamID, id == owner);
                var member = new RoomMember(id.m_SteamID, SteamFriends.GetFriendPersonaName(id), id == owner, id == local, ping);
                if (member.Owner)
                {
                    members.Insert(0, member);
                }
                else
                {
                    members.Add(member);
                }
            }
            if (!Members.SequenceEqual(members))
            {
                Members = members;
            }
        }

        public void Invite()
        {
            if (!InRoom || Locked || Members.Count >= Capacity)
            {
                return;
            }
            if (!SteamUtils.IsOverlayEnabled())
            {
                Message = Phrase.OverlayDisabled;
                return;
            }
            Message = null;
            SteamFriends.ActivateGameOverlayInviteDialog(lobby);
        }

        public void ToggleLocked()
        {
            if (!IsOwner)
            {
                return;
            }
            if (!SteamMatchmaking.SetLobbyJoinable(lobby, locked))
            {
                Message = Phrase.SettingsFailed;
                return;
            }
            locked = !locked;
            PublishSettings();
            Message = null;
        }

        public void TogglePublic()
        {
            if (Pending != null)
            {
                return;
            }
            if (!InRoom)
            {
                defaultPublic = !defaultPublic;
                return;
            }
            if (!IsOwner)
            {
                return;
            }
            var next = Visibility(!IsPublic);
            if (!SteamMatchmaking.SetLobbyType(lobby, next))
            {
                Message = Phrase.SettingsFailed;
                return;
            }
            visibility = next;
            PublishSettings();
            Message = null;
        }

        public void Kick(ulong player)
        {
            if (!IsOwner || !Members.Any(m => m.Id == player && !m.Local && !m.Owner))
            {
                return;
            }
            kicked.Add(player);
            log.Information("RINGO removing a player from the room");
            net.Kick(player);
        }

        public void Leave()
        {
            if (InRoom)
            {
                net.Leave();
                Close();
                Notice.Say(Phrase.YouLeft);
            }
        }

        void OnKicked()
        {
            Close();
            Message = Phrase.RemovedFromRoom;
            Notice.Say(Phrase.RemovedFromRoom);
        }

        void Close()
        {
            SteamMatchmaking.LeaveLobby(lobby);
            SteamFriends.SetRichPresence(ConnectKey, null);
            lobby = local = owner = dialled = CSteamID.Nil;
            noHostSeconds = 0;
            hosting = locked = false;
            Members = [];
            Message = null;
            kicked.Clear();
            toldRun = toldLevel = "";
        }

        bool MayConnect(CSteamID player)
        {
            if (!IsOwner || kicked.Contains(player.m_SteamID))
            {
                return false;
            }
            UpdateMembers();
            return Members.Any(m => m.Id == player.m_SteamID && !m.Local);
        }
    }
}
