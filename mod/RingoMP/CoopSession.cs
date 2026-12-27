using dc;
using dc.en;
using dc.en.hero;
using dc.pr;
using dc.tool;
using ModCore.Utilities;
using Serilog;

namespace RingoMP
{
    /// Owns the remote hero: its creation, its stay in the level, its way to the next one.
    public sealed class CoopSession
    {
        const int KeepAliveEveryFrames = 10;
        const int KeepAliveRangeCells = 40;
        const double KeepAliveFrames = 120;

        readonly ILogger log;
        bool insideHook;
        int frame;

        // Tiny, stable, ordered roster. Indexed reads avoid allocating an iterator for every mob.
        readonly SortedList<int, RemoteHero> remotes = [];
        internal RemoteHero RemoteAt(int i) => remotes.Values[i];

        /// The other players' heroes, by player.
        public IReadOnlyDictionary<int, RemoteHero> Remotes => remotes;

        /// The first other player's hero, for what only ever has one partner.
        public RemoteHero? Remote => remotes.Count == 0 ? null : RemoteAt(0);

        /// Set by a networked game before a remote hero spawns: which player was hit, and how hard.
        public Action<int, int>? RemoteHit { get; set; }

        public CoopSession(ILogger logger)
        {
            log = logger;
            Hook_Hero.clean += OnHeroClean;
            Hook_Game.initHero += OnInitHero;
            LocalOnlyHooks.Install();
            log.Information("RINGO hero focus wrapped {n} mob methods", new HeroFocus(this).Install());
        }

        /// The main hero must be awake: before that the level is not active yet.
        public static bool CanSpawn(Game? game) =>
            game?.hero != null && game.curLevel != null && game.hero.awake && game.hero.cx >= 0;

        public RemoteHero Spawn(Game game, int slot = 1)
        {
            var main = game.hero;
            var remote = new RemoteHero(game, new VirtualController()) { Slot = slot };
            remote.wakeup(game.curLevel, main.cx, main.cy);
            remote.controller = remote.Input.Access;
            remote.isAlwaysUpdated = true;
            // In a standalone scenario there is no peer to receive the hit.
            // A non-null no-op here would make the simulated hero invulnerable.
            if (RemoteHit is { } report)
            {
                remote.ReportHit = damage => report(slot, damage);
            }
            remotes[slot] = remote;
            log.Information("RINGO remote hero {s} spawned at {x},{y}", slot, remote.cx, remote.cy);
            return remote;
        }

        /// The game that held the remote heroes is gone.
        public void Forget() => remotes.Clear();

        /// A player left: their hero goes.
        public void Remove(int slot)
        {
            if (remotes.Remove(slot, out var remote) && !remote.destroyed)
            {
                remote.destroy();
            }
        }

        public static void Give(Hero hero, string itemId)
        {
            var item = InventItem.Class.fromItem.Invoke(itemId.AsHaxeString(), null);
            hero.inventory.add(item);
            hero.inventory.equip(item);
            bool updateHud = false, duringInit = false, duringTransform = false;
            hero.onEquipedItemsChange(ref updateHud, ref duringInit, ref duringTransform);
        }

        public void Update()
        {
            if (remotes.Count == 0 || ++frame % KeepAliveEveryFrames != 0 || Game.Class.ME?.curLevel is not { } level)
            {
                return;
            }
            // All players in this level share the entity list. Read each entity
            // once across the managed/game boundary, even with three partners.
            Span<(int X, int Y)> positions = stackalloc (int, int)[remotes.Count];
            var count = 0;
            for (var i = 0; i < remotes.Count; i++)
            {
                var remote = RemoteAt(i);
                if (!remote.Away && ReferenceEquals(remote._level, level))
                {
                    positions[count++] = (remote.cx, remote.cy);
                }
            }
            var entities = level.entities;
            for (var i = entities.length - 1; count > 0 && i >= 0; i--)
            {
                if (entities.getDyn(i) is not Entity e)
                {
                    continue;
                }
                var x = e.cx;
                var y = e.cy;
                for (var p = 0; p < count; p++)
                {
                    if (System.Math.Abs(x - positions[p].X) < KeepAliveRangeCells &&
                        System.Math.Abs(y - positions[p].Y) < KeepAliveRangeCells)
                    {
                        e.onScreenRecent = KeepAliveFrames;
                        break;
                    }
                }
            }
        }

        void OnHeroClean(Hook_Hero.orig_clean orig, Hero self)
        {
            orig(self);
            if (insideHook || self is RemoteHero || !ReferenceEquals(self, Game.Class.ME?.hero))
            {
                return;
            }
            foreach (var remote in remotes.Values.Where(r => r._level != null).ToList())
            {
                insideHook = true;
                try
                {
                    remote.clean();
                }
                finally
                {
                    insideHook = false;
                }
                log.Information("RINGO remote hero {s} left its level", remote.Slot);
            }
        }

        /// The game can only place `game.hero`, so the remote hero stands in for one call.
        Hero OnInitHero(Hook_Game.orig_initHero orig, Game self, Level lvl, int cx, int cy, UsableBody from, bool fromDeadBody, Level oldLevel)
        {
            var result = orig(self, lvl, cx, cy, from, fromDeadBody, oldLevel);
            if (insideHook)
            {
                return result;
            }
            foreach (var remote in remotes.Values.Where(r => r._level == null).ToList())
            {
                insideHook = true;
                var main = self.hero;
                try
                {
                    self.hero = remote;
                    orig(self, lvl, cx, cy, null, true, oldLevel);
                }
                finally
                {
                    self.hero = main;
                    insideHook = false;
                }
                log.Information("RINGO remote hero {s} entered level at {x},{y}", remote.Slot, remote.cx, remote.cy);
            }
            return result;
        }
    }
}
