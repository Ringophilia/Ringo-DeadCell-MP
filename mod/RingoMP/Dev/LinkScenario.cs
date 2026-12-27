using dc.cine;
using RingoMP.Net;
using Serilog;

namespace RingoMP.Dev
{
    /// What the link goes through. The host starts the run for both. The link is cut
    /// and comes back; it is cut again while the host moves on alone, and the client
    /// catches up; then it is cut for good and each player goes on alone.
    public sealed class LinkScenario(CoopSession session, NetSession net, ILogger log, string name) : ScriptScenario(session, net, log, name)
    {
        const double SyncSeconds = 3;
        const double LinkBackSeconds = 25;
        const double GiveUpSeconds = 6;
        const double CutSettleSeconds = 1;

        SteamTransport Link => (SteamTransport)Net.Transport;

        // Only the host's game starts by itself: its start must carry the client along.
        protected override bool CanStart => !IsClient && base.CanStart;

        protected override IEnumerable<Func<bool>> Run()
        {
            Arrived();
            Check("the host started the client's run", CurrentGame != null);
            foreach (var step in StillInStep("at the start"))
            {
                yield return step;
            }

            if (!IsClient)
            {
                Link.Cut(forGood: false);
            }
            yield return Expect("this game saw the link go down", () => Net.LinkDown || !Net.Transport.Connected, LinkBackSeconds);
            Check("a down link has no stale ping", Link.PingMs(IsClient ? SteamTransport.HostLink : 1) == null);
            Check("a disconnected hero releases all input", Remote.Away && Remote.Input.HeldMask == 0);
            yield return Seconds(0.25);
            Check("a disconnected hero stays hidden after rendering",
                !Remote.visible && !Remote.spr.visible && Remote.gameplayLabel?.visible != true);
            Picture("reconnecting");
            yield return Expect("the link came back", () => Net.Transport.Connected && !Net.LinkDown, LinkBackSeconds);
            yield return Expect("the levels still match", () => Net.LevelsMatch, LinkBackSeconds);
            Check("the reconnected hero is visible", !Remote.Away && Remote.gameplayLabel?.visible == true);
            Picture("reconnected");
            foreach (var step in StillInStep("after the first cut"))
            {
                yield return step;
            }

            if (!IsClient)
            {
                var next = Doors()[0].destLevel;
                Link.Cut(forGood: false);
                LevelTransition.Class.@goto.Invoke(next);
            }
            yield return NewLevel();
            Arrived();
            foreach (var step in StillInStep("after catching up"))
            {
                yield return step;
            }

            Net.GiveUpSeconds = GiveUpSeconds;
            yield return Seconds(CutSettleSeconds);
            var wasClient = IsClient;
            if (wasClient)
            {
                Net.Life.GoDown();
                Check("down before the last disconnect", Net.Life.Local == DownState.Rescuable);
                Link.Cut(forGood: true);
            }
            yield return Expect("gone on alone", () => Net.PeerLeft && Session.Remote == null, LinkBackSeconds);
            Check("this game owns its mobs now", Net.Role == NetRole.Host);
            Check("no mob is left a puppet", Net.Registry!.Mobs.All(m => m.destroyed || !m.aiLocked()));
            if (wasClient)
            {
                var menu = false;
                Check("no rescue lock after the last partner leaves",
                    Net.Life.Local == DownState.Standing && !Main.controlsLocked(ref menu) && Main.life > 1);
            }
            yield return Seconds(SyncSeconds);
            Check("the hero is alive and well", Main.life > 0 && !Main.destroyed);
        }

        IEnumerable<Func<bool>> StillInStep(string when)
        {
            // Sample at the beginning: the host can cut its socket before the
            // client's three-second observation window ends.
            var ping = Link.PingMs(IsClient ? SteamTransport.HostLink : 1);
            Log.Information("RINGO {role} ping {when}: {ms} ms", RoleName, when, ping);
            Check($"connection has a measured ping {when}", ping >= 0);
            var heroPackets = Net.HeroPackets;
            var mobPackets = Net.MobPackets;
            yield return Seconds(SyncSeconds);
            Log.Information("RINGO {role} {w}: heroPackets+{h} mobPackets+{m} mobErr={e:0.00}",
                RoleName, when, Net.HeroPackets - heroPackets, Net.MobPackets - mobPackets, Net.LastMobError);
            Check($"hero state flows {when}", Net.HeroPackets > heroPackets);
            Check($"mob state flows {when}", !IsClient || Net.MobPackets > mobPackets);
        }
    }
}
