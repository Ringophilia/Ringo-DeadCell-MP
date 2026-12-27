using dc.pr;
using HaxeProxy.Runtime;
using RingoMP.Net;
using Serilog;

namespace RingoMP.Dev
{
    /// Exercises the options window on a hidden desktop. Only the private room is
    /// real. Crowded lists and duplicate player names are local display fixtures.
    internal sealed class LobbyTest(Lobby menu, SteamLobby steam, ILogger log, string pictures) : IScenario
    {
        IEnumerator<double>? steps;
        double wait;
        bool done;

        LobbyWindow Window => menu.Window ?? throw new InvalidOperationException("Lobby closed unexpectedly");

        public void Update(double dt)
        {
            wait -= dt;
            if (done || wait > 0)
            {
                return;
            }
            try
            {
                steps ??= Run().GetEnumerator();
                if (steps.MoveNext())
                {
                    wait = steps.Current;
                    return;
                }
                done = true;
                log.Information("RINGO menu result: failures=0");
            }
            catch (Exception e)
            {
                done = true;
                steam.Leave();
                log.Error(e, "RINGO menu result: failures=1");
            }
        }

        void Check(bool passed, string what)
        {
            if (!passed)
            {
                throw new InvalidOperationException(what);
            }
            log.Information("RINGO menu CHECK ok: {what}", what);
        }

        void Choose(LobbyAction action)
        {
            var at = Window.Page.Entries.FindIndex(e => e.Key.Action == action);
            Check(at >= 0, $"found {action}");
            Window.select(at, Ref<bool>.Null);
            Check(Window.Focused?.Action == action, $"selected {action}");
            Window.onValidate();
        }

        void Click(LobbyAction action)
        {
            var index = Window.Page.Entries.FindIndex(e => e.Key.Action == action);
            var widget = (dc.ui.OptionWidget)Window.widgets.getDyn(index);
            var area = Enumerable.Range(0, widget.children.length)
                .Select(i => widget.children.getDyn(i)).OfType<dc.h2d.Interactive>().Single();
            void Pointer(dc.hxd.EventKind kind)
            {
                var e = new dc.hxd.Event(kind, Ref<double>.Null, Ref<double>.Null)
                {
                    relX = area.width / 2, relY = area.height / 2, button = 0,
                };
                area.handleEvent(e);
            }
            Pointer(new dc.hxd.EventKind.EOver());
            Pointer(new dc.hxd.EventKind.EMove());
            Check(Window.Focused?.Action == action, $"pointer selected {action}");
            Pointer(new dc.hxd.EventKind.EPush());
            Pointer(new dc.hxd.EventKind.ERelease());
        }

        void Picture(string name) => Snapshot.Request(Path.Combine(pictures, $"menu-{name}.png"), log);

        IEnumerable<double> Run()
        {
            while (dc.Main.Class.ME?.curProcess is not TitleScreen)
            {
                yield return 0.5;
            }
            menu.Open();
            yield return 2;
            Check(Window.Focused?.Action == LobbyAction.Create && !steam.IsPublic, "friends only by default");
            Picture("list");
            yield return 0.4;
            Choose(LobbyAction.Refresh);
            yield return 1;
            Check(Window.Focused?.Action == LobbyAction.Refresh, "refresh keeps focus");
            Click(LobbyAction.Guide);
            yield return 0.5;
            Check(Window.Page.Guide && Window.Focused?.Action == LobbyAction.Back, "guide has a single return action");
            Picture("guide");
            yield return 0.4;
            menu.Close();
            yield return 0.5;
            Check(Window.Focused?.Action == LobbyAction.Guide, "back from guide");
            Choose(LobbyAction.Create);
            for (var i = 0; i < 40 && !steam.InRoom && steam.Message == null; i++)
            {
                yield return 0.25;
            }
            yield return 0.8;
            Check(steam.IsOwner && !steam.IsPublic, "private room created");
            Check(Window.Focused?.Action == LobbyAction.Invite, "invitation is the first choice");
            log.Information("RINGO saved run available: {save}", Window.Page.State.HasSavedRun);
            Picture("host");
            yield return 0.4;
            if (Window.Page.State.HasSavedRun != false)
            {
                Choose(LobbyAction.NewRun);
                yield return 0.5;
                Check(Window.Page.Confirming && Window.Focused?.Action == LobbyAction.Cancel,
                    "a saved run cannot be replaced in one click");
                Picture("restart");
                yield return 0.4;
                menu.Close();
                yield return 0.5;
                Check(Window.Focused?.Action == LobbyAction.NewRun, "cancelled replacing a run");
            }
            menu.Close();
            yield return 0.6;
            var solo = false;
            menu.RequestSolo((TitleScreen)dc.Main.Class.ME.curProcess, new HlAction(() => solo = true));
            yield return 0.5;
            Check(Window.Page.Confirming && Window.Focused?.Action == LobbyAction.Cancel,
                "single player asks before leaving the room");
            Picture("solo");
            yield return 0.4;
            Choose(LobbyAction.Cancel);
            yield return 0.6;
            Check(!solo && !menu.IsOpen && steam.InRoom, "cancel keeps the room at the title");
            menu.Open();
            yield return 0.5;
            Click(LobbyAction.Manage);
            yield return 0.5;
            Choose(LobbyAction.Lock);
            yield return 0.5;
            Check(steam.Locked && Window.Focused?.Action == LobbyAction.Lock, "locked without losing selection");
            Picture("locked");
            yield return 0.4;
            menu.Close();
            yield return 0.5;
            Check(Window.Focused?.Action == LobbyAction.Manage, "back to manage");
            Choose(LobbyAction.Leave);
            yield return 0.5;
            Check(steam.InRoom && Window.Focused?.Action == LobbyAction.Cancel, "close defaults to cancel");
            Picture("confirm");
            yield return 0.4;
            Click(LobbyAction.Cancel);
            yield return 0.5;
            Check(steam.InRoom && Window.Focused?.Action == LobbyAction.Leave, "cancel restores selection");
            Choose(LobbyAction.Leave);
            yield return 0.5;
            Choose(LobbyAction.Confirm);
            yield return 0.2;
            Check(!steam.InRoom && !steam.Locked, "left private room");

            // Recreate before the previous connection's retirement timer expires.
            Choose(LobbyAction.Create);
            for (var i = 0; i < 40 && !steam.InRoom && steam.Message == null; i++)
            {
                yield return 0.25;
            }
            yield return 0.5;
            Check(steam.IsOwner && !steam.IsPublic, "room can reopen immediately");
            menu.Close();
            yield return 0.5;
            menu.RequestSolo((TitleScreen)dc.Main.Class.ME.curProcess, new HlAction(() => solo = true));
            yield return 0.5;
            Choose(LobbyAction.Confirm);
            yield return 0.5;
            Check(solo && !menu.IsOpen && !steam.InRoom, "confirmed switch hands control to single player");
            menu.Open();
            yield return 1;

            var nav = new LobbyNavigation();
            var rooms = new RoomInfo[]
            {
                new(1, "Juniper", 2, 4, false, "", Friend: true),
                new(2, "Juniper", 3, 4, true, "PrisonStart"),
                new(3, "Max", 4, 4, false, ""),
                new(4, "Kite", 2, 4, false, "", Locked: true),
            };
            var list = new LobbyState(rooms, []);
            log.Information("RINGO lobby level display: {name}", Translations.LevelName(rooms[1].Level));
            Window.Refresh(nav.Build(list), new(LobbyAction.Join, 2));
            yield return 0.5;
            Picture("browse");
            yield return 0.5;
            Window.Refresh(nav.Build(list with { Rooms = [rooms[1], rooms[0]] }));
            yield return 0.5;
            Check(Window.Focused == new Choice(LobbyAction.Join, 2), "same name, different rooms, reordered");
            var many = Enumerable.Range(1, 35)
                .Select(i => new RoomInfo((ulong)i, $"Guest {i}", 1, 4, false, "")).ToArray();
            nav.Navigate(new(LobbyAction.Browse));
            var paged = nav.Build(list with { Rooms = many }, new(LobbyAction.Join, 27));
            Window.Refresh(paged, new(LobbyAction.Join, 27));
            yield return 0.7;
            Check(Window.Focused == new Choice(LobbyAction.Join, 27), "long list keeps the selected room visible");
            Picture("page");
            yield return 0.4;
            nav.Back();
            var previousLanguage = Translations.Language;
            Translations.Language = () => "en";
            nav.Navigate(new(LobbyAction.Guide));
            Window.Refresh(nav.Build(list));
            yield return 0.6;
            Picture("english");
            yield return 0.4;
            Translations.Language = previousLanguage;
            nav.Back();
            var team = new LobbyState([],
                [new(1, "Paprika", true, true), new(2, "Blue", false, false, 38),
                 new(3, "Blue", false, false, 85), new(4, "LongName0123456789", false, false, 132)],
                RoomId: 1, Owner: true, Connected: true, Ready: true, Players: 4);
            Window.Refresh(nav.Build(team));
            yield return 0.5;
            Picture("team");
            yield return 0.5;
            nav.Navigate(new(LobbyAction.Manage));
            Window.Refresh(nav.Build(team), new(LobbyAction.Kick, 3));
            yield return 0.5;
            Picture("members");
            yield return 0.5;
            menu.Close();
            yield return 0.5;
            Check(!menu.IsOpen, "back at the title");
        }
    }
}
