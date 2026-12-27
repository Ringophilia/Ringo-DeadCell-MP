using RingoMP.Net;
using Serilog;

namespace RingoMP.Dev
{
    /// Model Steam choosing the first guest as the new owner. The original
    /// host leaves with two guests waiting at the exit. They reconnect over
    /// local Steam sockets without replacing their games, then finish the level.
    internal sealed class HandoffScenario(CoopSession session, NetSession net, ILogger log,
        string name, Func<bool, ITransport> reconnect) : ScriptScenario(session, net, log, name)
    {
        const double Timeout = 45;
        bool lowerProgress;

        protected override bool CanStart
        {
            get
            {
                Net.JoinRunDelay ??= () => 3 * Net.Slot;
                if (!IsClient && !lowerProgress)
                {
                    lowerProgress = true;
                    Net.Progress.Pretend([], 0, false);
                }
                return !IsClient && Net.Players == 3 && Net.ReadyToStart;
            }
        }

        protected override bool CanSpawnRemote => Session.Remotes.Count == 2;

        protected override void Play()
        {
            KeepMainAlive();
            base.Play();
        }

        protected override IEnumerable<Func<bool>> Run()
        {
            Arrived();
            yield return Expect("three players before handoff", () => Net.LevelsMatch && Net.Players == 3, Timeout);
            if (!IsClient)
            {
                yield return Expect("both guests reached a door", () => Net.Gathering.PeerWaits >= 2, Timeout);
                Net.Leave();
                Check("original owner left the session", Session.Remotes.Count == 0);
                yield break;
            }

            var game = CurrentGame;
            var hero = Main;
            var seed = Net.Seed;
            var takeOver = Net.Slot == 1;
            var door = Doors()[0];
            Net.GiveUpSeconds = 5;
            foreach (var step in StandAt(door.cx, door.cy).Concat(PressInteract()))
            {
                yield return step;
            }
            yield return Expect("old host left", () => Net.PeerLeft && Net.Role == NetRole.Host, Timeout);
            Check("old door reservation cleared", !Net.Gathering.LocalWaiting);
            Net.FinishRetiring();
            Net.Attach(reconnect(takeOver), takeOver ? NetRole.Host : NetRole.Client);
            yield return Expect("remaining pair linked in the same level", () => Net.Connected &&
                Net.Players == 2 && Net.LevelsMatch && Session.Remote is { Away: false }, Timeout);
            Check("one new owner and one client", takeOver ? Net.Slot == 0 : Net.Slot == 1);
            Check("leaving host did not change the run's boss cells", Net.Progress.BossCells == 0);
            Check("same game, hero, level and seed", ReferenceEquals(game, CurrentGame) &&
                ReferenceEquals(hero, Main) && ReferenceEquals(CurrentLevel, game.curLevel) && seed == Net.Seed);
            var mobs = Net.Registry!.Mobs.Where(m => !m.destroyed && m.life > 0).ToList();
            Check("only the new owner simulates the mobs", mobs.Count > 0 &&
                (takeOver ? mobs.Any(m => !m.aiLocked()) : mobs.All(m => m.aiLocked())));
            var before = Net.HeroPackets;
            yield return Expect("hero updates resumed", () => Net.HeroPackets > before + 5);
            foreach (var step in StandAt(door.cx, door.cy).Concat(PressInteract()))
            {
                yield return step;
            }
            yield return NewLevel();
            Check("both players made it through", Net.Players == 2 && Net.LevelsMatch);
        }
    }
}
