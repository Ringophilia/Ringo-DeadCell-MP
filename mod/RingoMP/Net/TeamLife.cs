using dc;
using dc.en;
using dc.en.inter;
using dc.pr;
using dc.tool.atk;
using Serilog;

namespace RingoMP.Net
{
    /// A player out of life goes down instead of dying. Another player can stand them
    /// up for a while; after that they are back in the next level. Only a team with
    /// nobody left standing dies, and then everyone dies together.
    public sealed class TeamLife
    {
        const double RescueWindowSeconds = 30;
        const int RescueRangeCells = 3;
        const double StandUpLifeRatio = 0.5;
        const double LockSeconds = 100000;
        const float DownedAlpha = 0.5f;
        const float StandingAlpha = 1;
        const int DownedLife = 1;

        readonly CoopSession coop;
        readonly ILogger log;
        readonly Action<PacketType, Action<BinaryWriter>> send;
        readonly Func<ulong> localInput;
        readonly Func<int> ownSlot;
        readonly Dictionary<int, DownState> peers = [];
        double downTimer;
        readonly RescueHold rescue = new();
        bool waitForRelease;
        bool wiped;

        public DownState Local { get; private set; }
        public int? RescueTarget => rescue.Target;
        public double RescueProgress => rescue.Fraction;
        bool OwnsInteraction => Local != DownState.Standing || rescue.Target != null || waitForRelease;
        internal void CancelRescue()
        {
            rescue.Reset();
            waitForRelease = false;
        }
        public double RescueRemaining => System.Math.Clamp(1 - downTimer / RescueWindowSeconds, 0, 1);
        public int SecondsLeft => (int)System.Math.Ceiling(System.Math.Max(0, RescueWindowSeconds - downTimer));

        /// The first other player's state, for what only ever has one partner.
        public DownState Peer => coop.Remotes.Keys.Select(PeerState).FirstOrDefault();

        public DownState PeerState(int slot) => peers.GetValueOrDefault(slot);

        bool AnyPeerStanding => coop.Remotes.Keys.Any(slot => PeerState(slot) == DownState.Standing);

        /// The run is lost, and the game is on its way to the death screen.
        public bool Wiped => wiped;

        public TeamLife(CoopSession coop, ILogger log, Action<PacketType, Action<BinaryWriter>> send, Func<ulong> localInput, Func<int> ownSlot)
        {
            this.ownSlot = ownSlot;
            this.coop = coop;
            this.log = log;
            this.send = send;
            this.localInput = localInput;
            Hook_Hero.tryToPreventDeath += OnTryToPreventDeath;
            Hook_Hero.canBeHitBy += OnCanBeHitBy;
            Hook_Hero.updateInteraction += OnInteraction;
            Hook_ItemDrop.onFocus += (orig, self) =>
            {
                if (!OwnsInteraction)
                {
                    orig(self);
                }
            };
        }

        void OnInteraction(Hook_Hero.orig_updateInteraction orig, Hero self)
        {
            // A long interact must not also recycle a weapon or enter a door
            // underneath the teammate. Keep ownership until the button is up,
            // even if the rescue completed while it was held.
            // Replayed heroes must never open a local tooltip.
            if (self is RemoteHero)
            {
                return;
            }
            if (!OwnsInteraction)
            {
                orig(self);
                return;
            }
            if (self.focused is { } focused)
            {
                self.clearFocus();
                if (focused is ItemDrop drop && drop.largeTip != null)
                {
                    var instant = true;
                    drop.removeLargeTip(ref instant);
                }
            }
            self.needReleaseActivate = true;
        }

        bool OnTryToPreventDeath(Hook_Hero.orig_tryToPreventDeath orig, Hero self, AttackData a, double previous)
        {
            var saved = orig(self, a, previous);
            // Items that cheat death have had their say, and left the life above this line.
            if (self is not RemoteHero && self.life < 1 && coop.Remotes.Count > 0 && !wiped)
            {
                GoDown();
                return true;
            }
            return saved;
        }

        bool OnCanBeHitBy(Hook_Hero.orig_canBeHitBy orig, Hero self, Entity by) =>
            (self is RemoteHero || Local == DownState.Standing) && orig(self, by);

        /// The host landed a hit that belongs to this player's hero.
        public void TakeHit(Hero hero, int damage)
        {
            if (Local != DownState.Standing || wiped || damage <= 0)
            {
                return;
            }
            hero.life -= damage;
            if (hero.life < 1)
            {
                GoDown();
            }
            hero.updateLifeBar();
        }

        public void GoDown()
        {
            var hero = Game.Class.ME.hero;
            hero.life = DownedLife;
            if (Local != DownState.Standing)
            {
                return;
            }
            log.Information("RINGO this player went down");
            Local = DownState.Rescuable;
            downTimer = 0;
            CancelRescue();
            hero.cancelVelocities();
            hero.lockControlsS(LockSeconds);
            hero.set_targetable(false);
            hero.spr.alpha = DownedAlpha;
            hero.updateLifeBar();
            if (!AnyPeerStanding)
            {
                Wipe();
            }
        }

        void StandUp()
        {
            var hero = Game.Class.ME.hero;
            log.Information("RINGO this player stood up");
            Local = DownState.Standing;
            hero.life = System.Math.Max(DownedLife, (int)(hero.maxLife * StandUpLifeRatio));
            hero.unlockControls();
            hero.set_targetable(true);
            hero.spr.alpha = StandingAlpha;
            hero.updateLifeBar();
        }

        void Wipe()
        {
            // The host sees everyone's state. Clients remain down until it
            // confirms the wipe, even if one of their reports arrived late.
            if (wiped || ownSlot() != SteamTransport.HostLink)
            {
                return;
            }
            wiped = true;
            log.Information("RINGO nobody left standing, the run ends");
            send(PacketType.TeamWipe, _ => { });
            Die();
        }

        void Die()
        {
            wiped = true;
            var hero = Game.Class.ME.hero;
            Local = DownState.Standing;
            hero.unlockControls();
            hero.set_targetable(true);
            hero.spr.alpha = StandingAlpha;
            hero.life = 0;
            hero.kill();
        }

        public void OnWipe()
        {
            if (!wiped && Game.Class.ME?.hero is { destroyed: false })
            {
                Die();
            }
        }

        public void OnPeerState(int slot, DownState state)
        {
            var was = PeerState(slot);
            peers[slot] = state;
            var remote = coop.Remotes.GetValueOrDefault(slot);
            if (state == was)
            {
                // State can arrive a frame before the hero spawns.
                if (state != DownState.Standing && remote is { Downed: false })
                {
                    remote.GoDown();
                }
                return;
            }
            if (rescue.Target == slot)
            {
                rescue.Reset();
            }
            if (state == DownState.Standing)
            {
                remote?.Revive(remote.life);
            }
            else if (was == DownState.Standing)
            {
                remote?.GoDown();
                Notice.Say(Phrase.PartnerDown);
                if (Local != DownState.Standing && !AnyPeerStanding)
                {
                    Wipe();
                }
            }
        }

        /// A player left. If they were the last one standing, nobody is.
        public void ForgetPeer(int slot)
        {
            peers.Remove(slot);
            if (rescue.Target == slot)
            {
                rescue.Reset();
            }
            if (Local != DownState.Standing && coop.Remotes.Count > 0 && !AnyPeerStanding)
            {
                Wipe();
            }
        }

        /// Everyone hears of a rescue; only the one rescued stands up.
        public void OnRescued(int target)
        {
            if (target == ownSlot() && Local == DownState.Rescuable)
            {
                StandUp();
                Notice.Say(Phrase.PartnerRescuedYou);
            }
        }

        /// A new level brings a player who was not rescued back.
        public void OnNewLevel()
        {
            CancelRescue();
            if (Local != DownState.Standing)
            {
                StandUp();
            }
        }

        public void Update(double dt)
        {
            if (Local == DownState.Rescuable)
            {
                downTimer += dt;
                if (downTimer >= RescueWindowSeconds)
                {
                    Local = DownState.WaitingForNextLevel;
                }
            }
            UpdateRescue(dt);
        }

        void UpdateRescue(double dt)
        {
            if (Local != DownState.Standing || wiped)
            {
                rescue.Reset();
                return;
            }
            var hero = Game.Class.ME.hero;
            int? target = null;
            var nearest = int.MaxValue;
            foreach (var remote in coop.Remotes.Values)
            {
                if (remote.Away || remote._level == null || PeerState(remote.Slot) != DownState.Rescuable)
                {
                    continue;
                }
                var dx = System.Math.Abs(hero.cx - remote.cx);
                var dy = System.Math.Abs(hero.cy - remote.cy);
                if (dx > RescueRangeCells || dy > RescueRangeCells)
                {
                    continue;
                }
                if (rescue.Fraction > 0 && rescue.Target == remote.Slot)
                {
                    target = remote.Slot;
                    break;
                }
                if (dx + dy < nearest)
                {
                    nearest = dx + dy;
                    target = remote.Slot;
                }
            }
            // Avoid scanning every binding every frame when nobody needs help.
            var holding = (target != null || waitForRelease) && (localInput() >> HeroAction.Interact & 1) != 0;
            waitForRelease = holding;
            if (rescue.Advance(target, holding, dt) && target is { } slot)
            {
                log.Information("RINGO rescued player {s}", slot);
                send(PacketType.Rescue, w => w.Write((byte)slot));
            }
        }

        /// If the last partner leaves, the sole survivor must get control back.
        public void Reset(bool continuing = false)
        {
            if (continuing && Local != DownState.Standing && !wiped && Game.Class.ME?.hero is { destroyed: false })
            {
                StandUp();
            }
            Local = DownState.Standing;
            peers.Clear();
            wiped = false;
            downTimer = 0;
            CancelRescue();
        }
    }
}
