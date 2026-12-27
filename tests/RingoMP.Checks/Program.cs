using RingoMP;
using RingoMP.Net;
using System.Text.RegularExpressions;

internal static class Program
{
    static int checks;

    static void Check(bool passed, string what)
    {
        if (!passed)
        {
            throw new InvalidOperationException(what);
        }
        checks++;
    }

    static void Main()
    {
        foreach (Action suite in new Action[] { DirectoryUpdates, Menu, Pagination, Confirmations, TranslationsAndNames, Doors, Rescue, Packets, Gear })
        {
            var before = checks;
            suite();
            Console.WriteLine($"PASS {suite.Method.Name}  ({checks - before})");
        }
        Console.WriteLine($"Passed {checks} checks");
    }

    static void DirectoryUpdates()
    {
        var list = new RoomDirectory();
        var room = new RoomInfo(1, "B", 2, 4, true, "Prison");
        var friend = new RoomInfo(2, "C", 1, 4, false, "");
        list.Begin();
        list.Add(room);
        Check(list.ExpectFriend(2) && !list.ExpectFriend(2), "A friend lobby is queried once");
        list.Listed(false);
        Check(list.Refreshing && list.Rooms.Count == 0, "Wait for delayed friends");
        Check(list.ReceivedFriend(2), "Friend reply accepted");
        list.Add(friend);
        list.Update(0);
        Check(list.Rooms.Count == 2 && list.Rooms[0].Friend, "Friend first, no duplicate rooms");
        var snapshot = list.Rooms;
        list.Begin();
        Check(ReferenceEquals(list.Rooms, snapshot), "Preserve list during refresh");
        list.ExpectFriend(2);
        list.Add(friend);
        list.Add(room);
        list.Listed(false);
        list.Update(2.1);
        Check(!list.Refreshing && ReferenceEquals(snapshot, list.Rooms), "No redraw for identical public data");
        Check(!list.ReceivedFriend(2), "Ignore replies after the listing closed");
        list.Begin();
        list.Listed(true);
        Check(list.Failed && list.Rooms.Count == 2, "Preserve rooms on Steam failure");
        list.Begin();
        list.Update(15);
        Check(list.Failed && !list.Refreshing && list.Rooms.Count == 2, "Timeout ends refresh without clearing");
        list.Begin();
        list.Listed(false);
        Check(!list.Failed && list.Rooms.Count == 0, "Successful empty list replaces old rooms");
    }

    static readonly RoomInfo[] Rooms =
    [
        new(11, "River", 1, 4, false, ""),
        new(12, "River", 1, 4, false, "", Friend: true),
        new(13, "Full", 4, 4, false, ""),
        new(14, "Locked", 3, 4, false, "", Locked: true),
    ];
    static readonly RoomMember[] Party = [new(1, "A", true, true), new(2, "B", false, false), new(3, "B", false, false)];

    static void Menu()
    {
        var nav = new LobbyNavigation();
        var list = new LobbyState(Rooms, []);
        var page = nav.Build(list);
        Check(page.Entries.Count(e => e.Key.Action == LobbyAction.Join) == 2, "Only open rooms can be joined");
        var choice = new Choice(LobbyAction.Join, 12);
        page = nav.Build(list with { Rooms = Rooms.Reverse().ToArray() });
        Check(page.Entries[page.Find(choice)].Key == choice, "Focus uses the id even for identical names");
        var missing = nav.Build(list with { Rooms = [Rooms[0]] });
        Check(missing.Entries[missing.Find(choice)].Key.Action == LobbyAction.Back, "A vanished room cannot redirect confirm");
        nav.Navigate(new(LobbyAction.Filter));
        var filtered = nav.Build(list);
        Check(filtered.FriendsOnly && filtered.Entries.Single(e => e.Key.Action == LobbyAction.Join).Key == choice, "Filter to friends");
        Check(nav.Build(list with { Rooms = [] }).Entries.Any(e => e.Key.Action == LobbyAction.Filter), "Filter can always be cleared");
        Check(nav.Build(list with { Pending = Phrase.JoiningRoom }).Entries.All(e => e.Key.Action == LobbyAction.Back),
            "No duplicate joins while waiting");
        var solo = new LobbyState([], [Party[0]], 1, Owner: true);
        Check(solo.CanStart, "An owner can begin alone");
        var connecting = solo with { Members = Party, Players = 2, Connected = true, Ready = true };
        Check(!connecting.CanStart && connecting.Status == Phrase.ConnectingPlayers, "Wait for all members to connect");
        var syncing = connecting with { Ready = false, Players = 3 };
        Check(!syncing.CanStart && syncing.Status == Phrase.StillSyncing, "Wait for progress");
        var ready = syncing with { Ready = true };
        Check(ready.CanStart && ready.Status == Phrase.TeamReady, "Start and ready hint agree");
        Check(!(ready with { AtTitle = false }).CanStart, "No new runs from pause");
        Check(!(ready with { LinkDown = true }).CanStart, "A partial disconnect stops launch");
        var guest = ready with { Owner = false, Locked = true };
        var locked = nav.Build(guest);
        Check(!guest.CanStart && locked.Entries.All(e => e.Key.Action is LobbyAction.Leave or LobbyAction.Guide or LobbyAction.Back),
            "No host controls or invites for a locked guest");
        Check(!locked.Entries[locked.Find(null)].Danger, "A destructive action is never the fallback");
        nav.Navigate(new(LobbyAction.Guide));
        Check(nav.Build(guest).Guide && nav.Back() && nav.Restore == new Choice(LobbyAction.Guide), "Guide preserves room focus");
        var fresh = nav.Build(solo with { HasSavedRun = false });
        Check(!fresh.Entries.Any(e => e.Key.Action == LobbyAction.Continue), "Cannot load a missing run");
        nav.Build(solo with { HasSavedRun = true });
        Check(nav.Navigate(new(LobbyAction.NewRun)) == null && nav.Build(solo).Confirming, "Replacing a run requires confirmation");
    }

    static void Pagination()
    {
        var nav = new LobbyNavigation();
        var rooms = Enumerable.Range(1, 50).Select(i => new RoomInfo((ulong)i, $"Room {i}", 1, 4, false, "")).ToList();
        var state = new LobbyState(rooms, []);
        var browse = new Choice(LobbyAction.Browse);
        Check(nav.Build(state).Entries.Any(e => e.Key == browse), "Long list has a browse action");
        nav.Navigate(browse);
        var seen = new HashSet<ulong>();
        for (var p = 0; p < 10; p++)
        {
            var page = nav.Build(state);
            Check(page.Entries.Count <= 8, "All choices fit on one page");
            foreach (var row in page.Entries.Where(e => e.Key.Action == LobbyAction.Join))
            {
                Check(seen.Add(row.Key.Target), "Room listed once");
            }
            if (page.Entries.Any(e => e.Key.Action == LobbyAction.Next))
            {
                nav.Navigate(new(LobbyAction.Next));
            }
        }
        Check(seen.Count == 50, "All Steam results accessible");
        var original = new Choice(LobbyAction.Join, 48);
        var moved = nav.Build(state with { Rooms = rooms.AsEnumerable().Reverse().ToArray() }, original);
        Check(moved.Entries[moved.Find(original)].Key == original, "Selection follows a room between pages");
        Check(nav.Back() && nav.Restore == browse, "Back from browsing returns to the browser action");
        Check(nav.Build(state, nav.Restore).Entries.Any(e => e.Key == browse), "Back does not re-enter the list");
        nav.Navigate(browse);
        Check(nav.Build(state with { Rooms = [] }).Entries[0].Key.Action == LobbyAction.Create,
            "An empty update exits the last page safely");
    }

    static void Confirmations()
    {
        var nav = new LobbyNavigation();
        var team = new LobbyState([], Party, 10, Owner: true);
        nav.Build(team);
        var manage = new Choice(LobbyAction.Manage);
        var kick = new Choice(LobbyAction.Kick, 3);
        nav.Navigate(manage);
        var settings = nav.Build(team);
        Check(settings.Entries.Where(e => e.Key.Action == LobbyAction.Kick).Select(e => e.Label).Distinct().Count() == 2,
            "Duplicate player names include their roster numbers");
        Check(nav.Navigate(kick) == null, "First activation never removes a player");
        var prompt = nav.Build(team);
        Check(prompt.Confirming && prompt.Entries[0].Key.Action == LobbyAction.Cancel, "Cancel is first");
        Check(nav.Back() && nav.Restore == kick && !nav.Build(team).Confirming, "Back returns to the original player");
        nav.Navigate(kick);
        var left = team with { Members = [Party[0], Party[1]] };
        Check(!nav.Build(left).Confirming && nav.Navigate(new(LobbyAction.Confirm)) == null, "Expired target cannot be removed");
        var noTarget = nav.Build(left);
        Check(noTarget.Entries[noTarget.Find(kick)].Key.Action == LobbyAction.Back, "Missing kick target returns to safety");
        nav.Navigate(kick);
        Check(!nav.Build(team with { Owner = false }).Confirming, "A change of owner cancels removal");
        nav.Navigate(new(LobbyAction.Leave));
        Check(!nav.Build(team with { RoomId = 11 }).Confirming, "A different room discards pending confirmation");
        nav.Navigate(manage);
        nav.Build(team with { RoomId = 11 });
        nav.Navigate(kick);
        Check(nav.Navigate(new(LobbyAction.Confirm, 3)) == kick, "A confirmed kick carries the exact original id");
        Check(nav.Back() && nav.Restore == manage && !nav.Back(), "Back exits one page at a time");
    }

    static void TranslationsAndNames()
    {
        var phrases = Enum.GetValues<Phrase>();
        Check(phrases.Length == Translations.Phrases.Count(), "All phrases have entries");
        foreach (var phrase in phrases)
        {
            var source = Placeholders(Translations.In("en", phrase));
            foreach (var lang in Translations.Languages)
            {
                var value = Translations.In(lang, phrase);
                Check(!string.IsNullOrWhiteSpace(value) && source == Placeholders(value), $"{lang}: {phrase} placeholders");
                _ = string.Format(value, "a", "b");
            }
        }
        Translations.Language = () => "zh-CN";
        Check(Translations.Get(Phrase.MenuMultiplayer) == "多人游戏", "Simplified Chinese alias");
        Translations.HasGlyph = c => c <= 127;
        Check(Translations.Get(Phrase.MenuMultiplayer) == "Multiplayer", "Font fallback");
        Check(Translations.Drawable("  A\t 🚀\r\n B\u202E ") == "A ? B", "One line, no direction controls, one placeholder per symbol");
        Check(Translations.Drawable("<b>&") == "?b??", "No rich text fragments");
        Check(Translations.Drawable("0123456789", 7) == "0123...", "Bounded names");
        Check(Translations.Drawable("  ") == "?", "No invisible name");

        static string Placeholders(string text) => string.Join(",", Regex.Matches(text, @"\{\d+\}").Select(m => m.Value).Order());
    }

    static void Doors()
    {
        var vote = new DoorVote();
        var first = vote.Begin([1, 2, 3]);
        Check(vote.Reply(1, first, true) == DoorDecision.Waiting, "First reply cannot pull the team through");
        Check(vote.Reply(1, first, true) == DoorDecision.Waiting, "Duplicate vote ignored");
        Check(vote.Reply(2, first, true) == DoorDecision.Waiting, "Still waiting for the fourth player");
        Check(vote.Reply(3, first, false) == DoorDecision.Abort && !vote.Active, "Last player can cancel");
        var second = vote.Begin([1, 2]);
        Check(vote.Reply(1, first, true) == DoorDecision.Waiting, "Stale acceptance ignored");
        Check(vote.Reply(2, second, true) == DoorDecision.Waiting, "Waiting after stale acceptance");
        Check(vote.Reply(1, second, true) == DoorDecision.Commit && !vote.Active, "All current players accepted");
        var third = vote.Begin([2]);
        vote.Reset();
        Check(vote.Reply(2, third, true) == DoorDecision.Waiting, "A cleared vote cannot commit");
    }

    static void Rescue()
    {
        var hold = new RescueHold();
        Check(!hold.Advance(1, true, 1), "A short press is insufficient");
        Check(!hold.Advance(2, true, 0.6) && hold.Fraction < 0.5, "Different player starts fresh");
        Check(!hold.Advance(2, false, 1) && hold.Fraction == 0, "Release resets progress");
        Check(hold.Advance(2, true, RescueHold.Seconds) && hold.Fraction == 1, "Full hold");
        Check(!hold.Advance(2, true, 3), "One request per hold");
        Check(!hold.Advance(null, true, 2) && hold.Fraction == 0, "Leaving range resets");
    }

    static void Packets()
    {
        foreach (var type in Enum.GetValues<PacketType>().Where(PacketRules.Relayed))
        {
            Check(PacketRules.FromClient(type) && PacketRules.FromHost(type), $"Allowed relay {type}");
        }
        foreach (var type in new[] { PacketType.Kicked, PacketType.TeamWipe, PacketType.Welcome, PacketType.LoadoutBack,
            PacketType.HitHero, PacketType.PeerGone, PacketType.ExitFinish, PacketType.Relay })
        {
            Check(!PacketRules.FromClient(type), $"Host-only {type}");
        }
        var hero = new HeroStateData { Held = 42, Cx = 23, Life = 121, Dy = -1.25f, Down = DownState.Rescuable };
        var frame = Level(PacketType.HeroState, hero.Write);
        Check(PacketRules.ValidFrame(frame), "Hero shape");
        using var reader = new BinaryReader(new MemoryStream(frame[3..]));
        var back = HeroStateData.Read(reader);
        Check(hero.Equals(back), "Hero round trip");
        hero.Dx = float.NaN;
        Check(!PacketRules.ValidFrame(Level(PacketType.HeroState, hero.Write)), "Finite movement only");
        var mob = new MobStateData { Index = 17, Life = 400, Xr = 0.75f };
        var mobs = Level(PacketType.MobStates, w => { w.Write((ushort)2); mob.Write(w); mob.Write(w); });
        Check(PacketRules.ValidFrame(mobs), "Mob batch shape");
        foreach (var full in new[] { frame, mobs, Level(PacketType.ExitGo, w => { w.Write(1); w.Write(2); w.Write(3u); }),
            Level(PacketType.ExitFinish, w => { w.Write(2u); w.Write(true); }) })
        {
            Check(PacketRules.ValidFrame(full), "Complete frame");
            for (var i = 0; i < full.Length; i++)
            {
                Check(!PacketRules.ValidFrame(full.AsSpan(0, i)), "Truncated record rejected");
            }
        }
        Check(!PacketRules.ValidFrame([(byte)PacketType.Welcome, 4]), "No invalid slot");
        Check(!PacketRules.ValidFrame([255]), "Unexpected packet type ignored");

        static byte[] Level(PacketType kind, Action<BinaryWriter> body) =>
            Packet.Build(kind, w => { w.Write((byte)1); w.Write((byte)0); body(w); });
    }

    static void Gear()
    {
        var data = Packet.Build(PacketType.LoadoutBack, w =>
        {
            w.Write(3); w.Write(157); w.Write(1);
            w.Write("Bow"); w.Write(12); w.Write(1); w.Write("A"); w.Write(1); w.Write("B");
        });
        using var reader = new BinaryReader(new MemoryStream(data[1..]));
        var item = LoadoutData.Read(reader);
        Check(item.Cells == 3 && item.Money == 157 && item.Items[0].Active[0] == "A" && item.Items[0].Inactive[0] == "B",
            "Inventory keeps both kinds of affix");
        var drop = Packet.Build(PacketType.ItemPlaced, w =>
        {
            w.Write((byte)1); w.Write((byte)0);
            w.Write(7); w.Write(15); w.Write(1234L);
            item.Items[0].Write(w);
        });
        Check(PacketRules.ValidFrame(drop), "Ground item frame");
        using var fromGround = new BinaryReader(new MemoryStream(drop[19..]));
        var weapon = LoadoutData.Item.Read(fromGround);
        Check(weapon.Level == 12 && weapon.Id == "Bow" && weapon.Active.Single() == "A" && weapon.Inactive.Single() == "B",
            "Ground gear uses the same item format");
        foreach (var invalid in new[] { data[1..^1], data[1..].Append((byte)0).ToArray(), new byte[8].Concat(BitConverter.GetBytes(-1)).ToArray() })
        {
            using var bad = new BinaryReader(new MemoryStream(invalid));
            try
            {
                LoadoutData.Read(bad);
                throw new InvalidOperationException("Invalid inventory was accepted");
            }
            catch (Exception e) when (e is EndOfStreamException or InvalidDataException)
            {
                checks++;
            }
        }
    }
}
