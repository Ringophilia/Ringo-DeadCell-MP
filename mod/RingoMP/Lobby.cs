using dc;
using dc.h2d;
using dc.hl.types;
using dc.pr;
using dc.ui;
using dc.ui.pause;
using HaxeProxy.Runtime;
using ModCore.Utilities;
using RingoMP.Net;
using Serilog;

namespace RingoMP
{
    /// Where players meet. The title menu's Multiplayer entry opens it, and so does
    /// the one added to the pause menu during a run. Outside a room it lists the
    /// rooms there are; inside one it shows who is there, with the owner's choices.
    public sealed class Lobby
    {
        // Callbacks invalidate immediately. Sample game state at a modest rate when idle.
        const double StateInterval = 0.15;

        readonly SteamLobby lobby;
        readonly NetSession net;
        readonly ILogger log;
        readonly bool logPages = Environment.GetEnvironmentVariable("RINGO_PANEL_LOG") == "1";
        readonly System.Runtime.CompilerServices.ConditionalWeakTable<DefaultPause, object> pauseEntries = new();
        readonly LobbyNavigation navigation = new();
        LobbyWindow? window;
        HlAction? playSolo;
        bool? hasSavedRun;
        bool checkedSave;
        bool openedAtTitle;
        LobbyState shown;
        double sinceRefresh;
        double untilCheck;
        bool dirty;
        bool wasInRoom;
        int menuEntries = -1;

        public Lobby(SteamLobby lobby, NetSession net, ILogger log)
        {
            this.lobby = lobby;
            this.net = net;
            this.log = log;
            Hook_TitleScreen.mainMenu += OnMainMenu;
            // The main menu's first entry plays alone, and the lobby comes right after it.
            Hook_TitleScreen.addMenu += (orig, self, label, callback, help, enabled, position) =>
            {
                if (menuEntries != 0)
                {
                    return orig(self, label, callback, help, enabled, position);
                }
                menuEntries = 1;
                var entry = orig(self, Translations.Get(Phrase.MenuSinglePlayer).AsHaxeString(),
                    new HlAction(() => RequestSolo(self, callback)), help, enabled, position);
                orig(self, Translations.Get(Phrase.MenuMultiplayer).AsHaxeString(), new HlAction(() => OpenAtTitle(self)),
                    Translations.Get(Phrase.MenuMultiplayerHelp).AsHaxeString(), enabled, position);
                log.Information("RINGO title menu has its multiplayer entry");
                return entry;
            };
            Hook_DefaultPause.update += (orig, self) =>
            {
                if (!pauseEntries.TryGetValue(self, out _))
                {
                    pauseEntries.Add(self, AddPauseEntry(self));
                    LastPause = self;
                }
                orig(self);
            };
        }

        public bool IsOpen => window is { destroyed: false };
        internal LobbyWindow? Window => window;

        /// For tests: the pause menu seen last, its entry, and the choices a player makes.
        public DefaultPause? LastPause { get; private set; }

        public bool HasPauseEntry(DefaultPause pause) =>
            pauseEntries.TryGetValue(pause, out var entry) && pause.options.indexOf(entry, null) >= 0;

        public void ChoosePauseEntry(DefaultPause pause) => OpenFromPause(pause);

        public void Close() => Back();

        static bool AtTitle => dc.Main.Class.ME?.curProcess is TitleScreen;

        void OnMainMenu(Hook_TitleScreen.orig_mainMenu orig, TitleScreen self)
        {
            menuEntries = 0;
            try
            {
                orig(self);
            }
            finally
            {
                menuEntries = -1;
            }
        }

        /// Tests open it, as nobody can press a key in a game on a hidden desktop.
        public void Open()
        {
            if (dc.Main.Class.ME?.curProcess is TitleScreen title)
            {
                OpenAtTitle(title);
            }
        }

        internal void RequestSolo(TitleScreen title, HlAction play)
        {
            if (!lobby.InRoom && lobby.Pending == null)
            {
                play.Invoke();
                return;
            }
            OpenAtTitle(title, lobby.Pending == null ? play : null);
        }

        void OpenAtTitle(TitleScreen title, HlAction? afterLeave = null)
        {
            if (IsOpen)
            {
                return;
            }
            openedAtTitle = true;
            playSolo = afterLeave;
            hasSavedRun = title.user?.hasMainGame();
            checkedSave = hasSavedRun.HasValue;
            Show(null);
            // As the game does for its options: the title steps back while the window is up.
            title.blur(Ref<double>.Null, Ref<double>.Null);
            title.clearMenu();
        }

        void OpenFromPause(DefaultPause pause)
        {
            if (IsOpen || pause.locked)
            {
                return;
            }
            openedAtTitle = false;
            playSolo = null;
            hasSavedRun = null;
            pause.root.visible = false;
            Show(pause);
        }

        void Show(Pause? pause)
        {
            navigation.Reset();
            lobby.Refresh(manual: false);
            shown = ReadState();
            wasInRoom = shown.InRoom;
            var page = BuildPage(shown);
            window = LobbyWindow.Open(pause, page, Choose, NavigateBack);
            sinceRefresh = untilCheck = 0;
            dirty = false;
            log.Information("RINGO lobby window open, {n} actions", page.Entries.Count);
            LogPage(page);
        }

        /// The pause menu keeps its choices in a list it walks with the pad and the
        /// keys; this entry goes in that list, just before quitting.
        object AddPauseEntry(DefaultPause pause)
        {
            var options = pause.options;
            var at = System.Math.Max(0, options.length - 1);
            var text = Assets.Class.makeText.Invoke(Translations.Get(Phrase.MenuMultiplayer).AsHaxeString(), null, true, pause.botMenu);
            if (pause.btnQuit is { } quit)
            {
                // Laid out like its neighbour, so that it lines up with the others.
                text.textAlign = quit.textAlign;
                pause.botMenu.addChildAt(text, pause.botMenu.getChildIndex(quit));
            }
            var area = new Interactive(text.textWidth, text.textHeight, text, null);
            dynamic entry = new HaxeDynObj();
            entry.cb = new HlAction(() => OpenFromPause(pause));
            entry.inter = area;
            entry.t = text;
            options.insert(at, entry);
            area.onOver = new HlAction<dc.hxd.Event>(_ => pause.curOptionId = options.indexOf(entry, null));
            area.onClick = new HlAction<dc.hxd.Event>(_ => OpenFromPause(pause));
            // The menu shares its width out between its entries, now one more.
            pause.onResize();
            return entry;
        }

        LobbyState ReadState()
        {
            if (openedAtTitle && lobby.IsOwner && !checkedSave && playSolo == null)
            {
                // The title normally loads its user only after Play. Inspect the
                // selected slot once, and never change the title's user or save.
                checkedSave = true;
                try
                {
                    hasSavedRun = dc.tool.Save.Class.tryLoad.Invoke()?.hasMainGame() ?? false;
                }
                catch (Exception e)
                {
                    log.Warning("RINGO could not inspect the selected save: {reason}", e.Message);
                }
            }
            return new(lobby.Rooms, lobby.Members, lobby.RoomId, lobby.IsOwner, openedAtTitle,
                lobby.IsPublic, lobby.Locked, lobby.Refreshing, lobby.RefreshFailed, lobby.Pending, lobby.Message,
                net.Connected, net.LinkDown, net.ReadyToStart, net.Players, net.LevelId, hasSavedRun);
        }

        LobbyPage BuildPage(LobbyState state, Choice? focused = null)
        {
            if (playSolo == null)
            {
                return navigation.Build(state, focused);
            }
            return new LobbyPage(state, Translations.Get(Phrase.LeaveForSolo),
            [
                new(new(LobbyAction.Cancel), Translations.Get(Phrase.ActionCancel)),
                new(new(LobbyAction.Confirm), Translations.Get(Phrase.ActionLeaveRoom), Danger: true),
            ], false, true, false, null);
        }

        public void Update(double dt)
        {
            if (lobby.ShowRequested)
            {
                lobby.ShowRequested = false;
                Open();
            }
            if (window == null)
            {
                return;
            }
            if (window.destroyed || (openedAtTitle && !AtTitle))
            {
                if (!window.destroyed)
                {
                    window.destroy();
                }
                window = null;
                playSolo = null;
                return;
            }

            sinceRefresh += dt;
            if (!lobby.InRoom && (wasInRoom || sinceRefresh >= LobbyNavigation.RefreshSeconds))
            {
                sinceRefresh = 0;
                lobby.Refresh(manual: false);
            }
            wasInRoom = lobby.InRoom;
            untilCheck -= dt;
            if (!dirty && untilCheck > 0)
            {
                return;
            }
            untilCheck = StateInterval;
            var state = ReadState();
            if (dirty || state != shown)
            {
                // Do not rebuild the native widget array from inside its own click handler.
                var restore = dirty ? navigation.Restore : null;
                if (state.RoomId != shown.RoomId)
                {
                    playSolo = null;
                }
                dirty = false;
                shown = state;
                var page = BuildPage(state, restore ?? window.Focused);
                window.Refresh(page, restore);
                LogPage(page);
            }
        }

        void LogPage(LobbyPage page)
        {
            if (logPages)
            {
                log.Information("RINGO lobby {h}, cursor on {c}: {p} {e}", page.Heading, window?.curWidgetId,
                    string.Join(" / ", page.Entries.Select(e => e.Label)), page.Error);
            }
        }

        bool NavigateBack()
        {
            playSolo = null;
            if (!navigation.Back())
            {
                return false;
            }
            dirty = true;
            return true;
        }

        void Back() => window?.onQuit();

        void Choose(Choice choice)
        {
            if (dirty || !IsOpen || shown.RoomId != lobby.RoomId || shown.Owner != lobby.IsOwner)
            {
                return;
            }
            dirty = true;
            if (playSolo is { } play)
            {
                var confirmed = choice.Action == LobbyAction.Confirm;
                if (confirmed)
                {
                    lobby.Leave();
                }
                Back();
                if (confirmed)
                {
                    play.Invoke();
                }
                return;
            }
            if (navigation.Navigate(choice) is not { } selected)
            {
                return;
            }
            switch (selected.Action)
            {
                case LobbyAction.Create:
                    lobby.Create();
                    break;
                case LobbyAction.Refresh:
                    sinceRefresh = 0;
                    lobby.Refresh();
                    break;
                case LobbyAction.Visibility:
                    lobby.TogglePublic();
                    break;
                case LobbyAction.Join:
                    lobby.JoinListed(selected.Target);
                    break;
                case LobbyAction.Invite:
                    lobby.Invite();
                    break;
                case LobbyAction.Lock:
                    lobby.ToggleLocked();
                    break;
                case LobbyAction.Kick:
                    lobby.Kick(selected.Target);
                    break;
                case LobbyAction.Leave:
                    lobby.Leave();
                    break;
                case LobbyAction.NewRun:
                    Launch(new LaunchMode.NewGame(false, false));
                    break;
                case LobbyAction.Continue:
                    Launch(new LaunchMode.LoadSave());
                    break;
                case LobbyAction.Daily:
                    Launch(new LaunchMode.NewScoringGame());
                    break;
                case LobbyAction.Back:
                    Back();
                    break;
            }
        }

        void Launch(LaunchMode mode)
        {
            // Recheck on the activation frame. A slow join must leave the menu in place.
            if (!AtTitle || !ReadState().CanStart)
            {
                return;
            }
            window?.onQuit();
            window = null;
            dc.Main.Class.ME.launchGame(mode, null, null);
        }
    }
}
