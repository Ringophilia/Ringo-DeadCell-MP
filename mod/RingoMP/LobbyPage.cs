using RingoMP.Net;

namespace RingoMP
{
    internal enum LobbyAction
    {
        Create, Join, Refresh, Filter, Browse, Previous, Next, Visibility, Invite, Manage, Lock, Kick,
        NewRun, Continue, Daily, Guide, Leave, Cancel, Confirm, Back
    }

    /// Keys identify the actual Steam room or player, even when two names are identical.
    internal readonly record struct Choice(LobbyAction Action, ulong Target = 0);
    internal sealed record LobbyEntry(Choice Key, string Label, string? Help = null, bool Danger = false);

    internal readonly record struct LobbyState(
        IReadOnlyList<RoomInfo> Rooms, IReadOnlyList<RoomMember> Members,
        ulong RoomId = 0, bool Owner = false, bool AtTitle = true, bool IsPublic = false,
        bool Locked = false, bool Refreshing = false, bool RefreshFailed = false,
        Phrase? Pending = null, Phrase? Message = null, bool Connected = false,
        bool LinkDown = false, bool Ready = false, int Players = 1, string? Level = null, bool? HasSavedRun = null)
    {
        public bool InRoom => RoomId != 0;
        public bool Full => Members.Count >= PacketRules.MaxPlayers;
        public bool Alone => Members.Count <= 1 && !Connected && !LinkDown;
        public bool CanStart => Owner && AtTitle && Pending == null &&
            (Alone || Connected && !LinkDown && Ready && Players >= Members.Count);

        public Phrase Status
        {
            get
            {
                if (LinkDown)
                {
                    return Phrase.StateReconnecting;
                }
                if (Alone && Owner)
                {
                    return Locked ? Phrase.UnlockHint : Phrase.StateWaitingForPlayer;
                }
                if (!Connected || (Owner && Players < Members.Count))
                {
                    return Owner ? Phrase.ConnectingPlayers : Phrase.StateConnecting;
                }
                if (!AtTitle)
                {
                    return Phrase.StateConnected;
                }
                return !Ready ? Phrase.StillSyncing : Owner ? Phrase.TeamReady : Phrase.HintWaitingForHost;
            }
        }
    }

    /// The window gets one snapshot per change. Only actions become widgets.
    internal sealed record LobbyPage(LobbyState State, string Heading, List<LobbyEntry> Entries,
        bool FriendsOnly, bool Confirming, bool Guide, string? Error)
    {
        public int Find(Choice? preferred)
        {
            var index = Entries.FindIndex(e => e.Key == preferred);
            // If the selected room closes during refresh, a confirm press
            // already in flight must not join a different room.
            if (index < 0 && preferred?.Action is LobbyAction.Join or LobbyAction.Kick)
            {
                index = Entries.FindIndex(e => e.Key.Action == LobbyAction.Back);
            }
            return index >= 0 ? index : System.Math.Max(0, Entries.FindIndex(e => !e.Danger));
        }
    }

    internal sealed class LobbyNavigation
    {
        public const int RefreshSeconds = 10;
        const int RowsPerPage = 5;
        int? browsePage;
        bool managing;
        bool guide;
        bool warnBeforeStart;
        bool friendsOnly;
        ulong roomId;
        Choice? confirm;
        public Choice? Restore { get; private set; }

        public void Reset()
        {
            managing = guide = false;
            browsePage = null;
            confirm = Restore = null;
        }

        public bool Back()
        {
            if (guide)
            {
                guide = false;
                Restore = new Choice(LobbyAction.Guide);
                return true;
            }
            if (confirm != null)
            {
                Restore = confirm;
                confirm = null;
                return true;
            }
            if (browsePage != null)
            {
                browsePage = null;
                Restore = new Choice(LobbyAction.Browse);
                return true;
            }
            if (managing)
            {
                managing = false;
                Restore = new Choice(LobbyAction.Manage);
                return true;
            }
            return false;
        }

        public Choice? Navigate(Choice choice)
        {
            Restore = null;
            switch (choice.Action)
            {
                case LobbyAction.Browse:
                    browsePage = 0;
                    return null;
                case LobbyAction.Next:
                    browsePage++;
                    return null;
                case LobbyAction.Previous:
                    browsePage--;
                    return null;
                case LobbyAction.Manage:
                    managing = true;
                    return null;
                case LobbyAction.Guide:
                    guide = true;
                    return null;
                case LobbyAction.NewRun when warnBeforeStart:
                case LobbyAction.Kick:
                case LobbyAction.Leave:
                    confirm = choice;
                    Restore = new Choice(LobbyAction.Cancel);
                    return null;
                case LobbyAction.Cancel:
                    Back();
                    return null;
                case LobbyAction.Confirm:
                    if (choice.Target != confirm?.Target)
                    {
                        return null;
                    }
                    var selected = confirm;
                    confirm = null;
                    return selected;
                case LobbyAction.Filter:
                    friendsOnly = !friendsOnly;
                    return null;
                default:
                    return choice;
            }
        }

        // A long native scroller can carry the active row behind the pinned header.
        // Five rooms plus navigation always fit at the game's normal UI scale.
        string Browse(LobbyState state, List<LobbyEntry> entries, Choice? focused)
        {
            var open = state.Rooms.Where(r => r.Open && (!friendsOnly || r.Friend)).ToList();
            var anchor = focused is { Action: LobbyAction.Join } key ? open.FindIndex(r => r.Id == key.Target) : -1;
            if (open.Count <= 2)
            {
                browsePage = null;
            }
            else if (anchor >= 0)
            {
                browsePage = anchor / RowsPerPage;
            }

            void AddRoom(RoomInfo room)
            {
                var label = Translations.Get(Phrase.ActionJoinRoom, Translations.Drawable(room.Name, 16));
                var status = room.InRun ? Translations.Get(Phrase.ListPlaying, Translations.LevelName(room.Level))
                    : Translations.Get(Phrase.ListWaiting);
                entries.Add(new(new(LobbyAction.Join, room.Id), $"{label}   {room.Members}/{room.Capacity}", status));
            }

            if (browsePage is { } index)
            {
                var pages = (open.Count + RowsPerPage - 1) / RowsPerPage;
                index = System.Math.Clamp(index, 0, pages - 1);
                browsePage = index;
                foreach (var room in open.Skip(index * RowsPerPage).Take(RowsPerPage))
                {
                    AddRoom(room);
                }
                if (index + 1 < pages)
                {
                    entries.Add(new(new(LobbyAction.Next), Translations.Get(Phrase.NextPage)));
                }
                if (index > 0)
                {
                    entries.Add(new(new(LobbyAction.Previous), Translations.Get(Phrase.PreviousPage)));
                }
                return $"{Translations.Get(Phrase.ListAvailable)}   {index + 1}/{pages}";
            }

            if (open.Count > 2)
            {
                entries.Add(new(new(LobbyAction.Browse), $"{Translations.Get(Phrase.BrowseRooms)}   ({open.Count})"));
            }
            else
            {
                open.ForEach(AddRoom);
            }
            return Translations.Get(Phrase.PanelRooms);
        }

        public LobbyPage Build(LobbyState state, Choice? focused = null)
        {
            if (roomId != state.RoomId)
            {
                Reset();
                roomId = state.RoomId;
            }
            managing &= state.Owner;
            warnBeforeStart = state.HasSavedRun != false;
            var entries = new List<LobbyEntry>();
            string heading;
            void Add(LobbyAction action, Phrase label, Phrase? help = null) =>
                entries.Add(new(new(action), Translations.Get(label), help is { } h ? Translations.Get(h) : null));

            if (state.Pending is { } pending)
            {
                heading = Translations.Get(pending);
            }
            else if (guide)
            {
                Add(LobbyAction.Back, Phrase.ActionBack, Phrase.ActionDailyRunHelp);
                return new(state, Translations.Get(Phrase.Guide), entries, friendsOnly, false, true, null);
            }
            else if (!state.InRoom)
            {
                var rooms = new List<LobbyEntry>();
                heading = Browse(state, rooms, focused);
                if (browsePage == null)
                {
                    Add(LobbyAction.Create, Phrase.ActionCreateRoom, Phrase.ActionCreateRoomHelp);
                    Add(LobbyAction.Visibility, state.IsPublic ? Phrase.NewRoomsPublic : Phrase.NewRoomsFriends, Phrase.NewRoomsHelp);
                    Add(LobbyAction.Refresh, Phrase.ActionRefresh);
                    if (state.Rooms.Count > 0 || friendsOnly)
                    {
                        Add(LobbyAction.Filter, friendsOnly ? Phrase.FilterAll : Phrase.FilterFriends);
                    }
                }
                entries.AddRange(rooms);
                if (browsePage == null)
                {
                    Add(LobbyAction.Guide, Phrase.Guide);
                }
            }
            else if (managing)
            {
                heading = Translations.Get(Phrase.RoomSettings);
                Add(LobbyAction.Lock, state.Locked ? Phrase.ActionUnlock : Phrase.ActionLock, Phrase.LockHelp);
                Add(LobbyAction.Visibility, state.IsPublic ? Phrase.ActionMakeFriends : Phrase.ActionMakePublic, Phrase.VisibilityHelp);
                for (var i = 0; i < state.Members.Count; i++)
                {
                    var member = state.Members[i];
                    if (!member.Owner && !member.Local)
                    {
                        entries.Add(new(new(LobbyAction.Kick, member.Id),
                            Translations.Get(Phrase.ActionKickPlayer, $"[{i + 1}] {Translations.Drawable(member.Name, 18)}"),
                            Danger: true));
                    }
                }
            }
            else
            {
                heading = Translations.Get(Phrase.PanelRoom);
                if (!state.Locked && !state.Full)
                {
                    Add(LobbyAction.Invite, Phrase.ActionInvite, Phrase.ActionInviteHelp);
                }
                if (state.CanStart)
                {
                    if (state.HasSavedRun != false)
                    {
                        Add(LobbyAction.Continue, Phrase.ActionContinueRun);
                    }
                    Add(LobbyAction.NewRun, Phrase.ActionStartRun, state.Alone ? Phrase.HostSoloHint : Phrase.TeamReady);
                    Add(LobbyAction.Daily, Phrase.ActionDailyRun, Phrase.ActionDailyRunHelp);
                }
                if (state.Owner)
                {
                    Add(LobbyAction.Manage, Phrase.RoomSettings);
                }
                Add(LobbyAction.Guide, Phrase.Guide);
                var leave = state.Owner && state.Members.Count <= 1 ? Phrase.ActionCloseRoom : Phrase.ActionLeaveRoom;
                entries.Add(new(new(LobbyAction.Leave), Translations.Get(leave), Danger: true));
            }

            if (confirm is { } key)
            {
                // The player may already have left, or Steam may have changed the owner.
                var target = entries.Find(e => e.Key == key);
                if (target == null)
                {
                    confirm = null;
                }
                else
                {
                    heading = Translations.Get(key.Action == LobbyAction.NewRun ? Phrase.NewRunWarning : Phrase.ConfirmPrompt);
                    entries.Clear();
                    Add(LobbyAction.Cancel, Phrase.ActionCancel);
                    entries.Add(target with { Key = new(LobbyAction.Confirm, key.Target), Danger = true });
                }
            }
            if (confirm == null)
            {
                Add(LobbyAction.Back, Phrase.ActionBack, state.InRoom && !managing ? Phrase.BackHint : null);
            }
            var message = state.Message ?? (state.RefreshFailed && !state.InRoom ? Phrase.RefreshFailed : (Phrase?)null);
            return new(state, heading, entries, friendsOnly, confirm != null, false,
                message is { } error ? Translations.Get(error) : null);
        }
    }
}
