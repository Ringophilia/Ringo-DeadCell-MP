using dc;
using dc.hxd.snd;
using dc.pr;
using dc.tool;
using ModCore.Events.Interfaces.Game;
using ModCore.Mods;
using ModCore.Utilities;
using RingoMP.Dev;
using RingoMP.Net;

namespace RingoMP
{
    public class RingoMod(ModInfo info) : ModBase(info), IOnFrameUpdate
    {
        const string ScenarioVariable = "RINGO_SCENARIO";
        const string RoleVariable = "RINGO_ROLE";
        const string PortVariable = "RINGO_PORT";
        const string SeedVariable = "RINGO_SEED";
        const string LossVariable = "RINGO_LOSS";
        const string LagVariable = "RINGO_LAG";
        const string StartLateVariable = "RINGO_LATE";
        const string RoomTestVariable = "RINGO_ROOMS";
        const string HostAddress = "127.0.0.1";
        const int DefaultPort = 27815;
        const int TestSeed = 424242;
        const double SnapshotAfterSeconds = 8;

        CoopSession? session;
        readonly CoopHud hud = new();
        NetSession? net;
        IScenario? scenario;
        SteamLobby? lobby;
        Lobby? lobbyMenu;
        IScenario? menuTest;
        double roomTestSeconds = -1;
        string? roomTest;
        bool startLate;
        bool testing;

        public override void Initialize()
        {
            Translations.Language = () => Lang.Class.LANG?.ToString() ?? "en";
            Translations.HasGlyph = letter => Assets.Class.font18?.hasChar(letter) != false;
            Translations.BiomeName = id =>
            {
                dynamic? data = dc.Data.Class.level?.byId?.get(id.AsHaxeString());
                // CDB names are source strings, including in non-French installs.
                string? name = data?.name?.ToString();
                return string.IsNullOrEmpty(name) ? null : Lang.Class.t?.get(name.AsHaxeString(), null)?.ToString() ?? name;
            };
            session = new CoopSession(Logger);
            var scripted = Environment.GetEnvironmentVariable(ScenarioVariable) is { Length: > 0 };
            roomTest = scripted ? null : Environment.GetEnvironmentVariable(RoomTestVariable);
            testing = scripted || roomTest is { Length: > 0 };
            if (testing)
            {
                // Cover the title, the pause menu and late starts as well as scripted runs.
                Hook__Save.save += (_, _, _) => { };
                Logger.Information("RINGO test {id}: save writes disabled",
                    Environment.GetEnvironmentVariable("RINGO_TEST_ID") ?? Environment.ProcessId.ToString());
            }
            if (!scripted)
            {
                net = new NetSession(session, new IdleTransport(), NetRole.Host, Logger, Random.Shared.Next()) { HostLeadsStart = true };
                lobby = new SteamLobby(Logger, net);
                lobbyMenu = new Lobby(lobby, net, Logger);
                if (roomTest is "pause" or "menu" && Environment.GetEnvironmentVariable("RINGO_SNAPSHOT") is { Length: > 0 } pictures)
                {
                    menuTest = roomTest == "pause" ? new PauseLobbyTest(lobbyMenu, Logger, pictures)
                        : new LobbyTest(lobbyMenu, lobby, Logger, pictures);
                    roomTest = null;
                }
                return;
            }
            // A room forms at the title screen or later, long after the mod has loaded.
            startLate = Environment.GetEnvironmentVariable(StartLateVariable) == "1";
            if (startLate)
            {
                net = new NetSession(session, new IdleTransport(), NetRole.Host, Logger, SeedFromTest()) { HostLeadsStart = true };
            }
            else
            {
                StartTest();
            }
        }

        static float Number(string variable) =>
            float.TryParse(Environment.GetEnvironmentVariable(variable), out var value) ? value : 0;

        static int SeedFromTest() =>
            int.TryParse(Environment.GetEnvironmentVariable(SeedVariable), out var seed) ? seed : TestSeed;

        /// Test games on one machine link over plain IP, through Steam's sockets all the same.
        ITransport CreateTransport(bool isHost, int port)
        {
            var loss = Number(LossVariable);
            var lag = (int)Number(LagVariable);
            return isHost
                ? SteamTransport.HostIp(Logger, (ushort)port, loss, lag, NetSession.MaxPlayers)
                : SteamTransport.JoinIp(Logger, HostAddress, (ushort)port, loss, lag);
        }

        void StartTest()
        {
            var port = int.TryParse(Environment.GetEnvironmentVariable(PortVariable), out var p) ? p : DefaultPort;
            if (Environment.GetEnvironmentVariable(RoleVariable) is { Length: > 0 } role)
            {
                var isHost = role == "host";
                var transport = CreateTransport(isHost, port);
                if (startLate)
                {
                    net!.Attach(transport, isHost ? NetRole.Host : NetRole.Client);
                }
                else
                {
                    net = new NetSession(session!, transport, isHost ? NetRole.Host : NetRole.Client, Logger, SeedFromTest());
                }
                if (ulong.TryParse(Environment.GetEnvironmentVariable("RINGO_TEST_PLAYER"), out var simulated))
                {
                    net.TestPlayerId = simulated;
                }
            }
            if (Environment.GetEnvironmentVariable(ScenarioVariable) is { Length: > 0 } name)
            {
                scenario = name switch
                {
                    "items" => new ItemScenario(session!, Logger, name),
                    "boss" => new BossScenario(session!, Logger, name),
                    "net" => new NetScenario(session!, net!, Logger, name),
                    "gather" => new GatherScenario(session!, net!, Logger, name),
                    "team" => new TeamScenario(session!, net!, Logger, name),
                    "progress" => new ProgressScenario(session!, net!, Logger, name),
                    "link" => new LinkScenario(session!, net!, Logger, name),
                    "join" => new JoinScenario(session!, net!, Logger, name),
                    "rooms" => new RoomScenario(session!, net!, Logger, name),
                    "modes" => new ModesScenario(session!, net!, Logger, name),
                    "crowd" => new CrowdScenario(session!, net!, Logger, name),
                    "handoff" => new HandoffScenario(session!, net!, Logger, name, host => CreateTransport(host, port + 1)),
                    _ => new M2Scenario(session!, Logger, name),
                };
                Logger.Information("RINGO scenario {name}", name);
            }
        }

        /// For tests: nobody can press a key in a game on a hidden desktop.
        void RunRoomTest()
        {
            if (roomTest is { Length: > 0 } && Main.Class.ME?.curProcess is TitleScreen)
            {
                if (roomTest == "languages")
                {
                    LanguageProbe.Report(Logger);
                }
                lobbyMenu!.Open();
                if (roomTest == "host")
                {
                    // Public, so that the other test game can find it in the list.
                    lobby!.TogglePublic();
                    lobby.Create();
                }
                roomTest = null;
                roomTestSeconds = 0;
            }
        }

        /// For tests: a picture of the lobby once it has settled, as nobody can see a hidden desktop.
        void SnapRoomTest(double dt)
        {
            if (roomTestSeconds < 0 || Environment.GetEnvironmentVariable("RINGO_SNAPSHOT") is not { Length: > 0 } path)
            {
                return;
            }
            roomTestSeconds += dt;
            if (roomTestSeconds >= SnapshotAfterSeconds)
            {
                roomTestSeconds = -1;
                Snapshot.Request(path, Logger);
            }
        }

        void IOnFrameUpdate.OnFrameUpdate(double dt)
        {
            if (startLate && scenario == null && Main.Class.ME?.curProcess is TitleScreen)
            {
                StartTest();
            }
            lobby?.Update(dt);
            RunRoomTest();
            SnapRoomTest(dt);
            menuTest?.Update(dt);
            lobbyMenu?.Update(dt);
            net?.Update(dt);
            if (net != null)
            {
                hud.Update(net, dt);
            }
            session!.Update();
            if (testing)
            {
                // A test runs out of sight, and must stay out of hearing too.
                Manager.Class.get().masterVolume = 0;
                scenario?.Update(dt);
            }
        }
    }
}
