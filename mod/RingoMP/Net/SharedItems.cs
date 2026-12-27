using dc.en;
using dc.en.inter;
using dc.pr;
using dc.tool;
using HaxeProxy.Runtime;
using ModCore.Utilities;
using Serilog;

namespace RingoMP.Net
{
    /// Both games built the same level, so each player already has their own copy of
    /// everything in it. That is the rule for scrolls, cells, gold and what mobs drop.
    /// Equipment lying in the level is the exception: there is one of each, whoever
    /// takes it takes it for both, and what they put down lands in both worlds.
    public sealed class SharedItems
    {
        const int SameDropRangeCells = 3;

        readonly ILogger log;
        readonly Action<PacketType, Action<BinaryWriter>> send;
        // A generated pickup is identified by its item and position. A swap also
        // has a unique number: two identical swords can land in the same cell.
        readonly record struct DropKey(string Id, int X, int Y, long Token)
        {
            public bool Matches(DropKey other) => Token != 0 ? Token == other.Token :
                other.Token == 0 && Id == other.Id && System.Math.Abs((long)X - other.X) <= SameDropRangeCells &&
                System.Math.Abs((long)Y - other.Y) <= SameDropRangeCells;
        }

        sealed class RoomItems
        {
            public readonly Dictionary<ItemDrop, DropKey> Ground = new(ReferenceEqualityComparer.Instance);
            public readonly Dictionary<long, (DropKey Key, LoadoutData.Item Gear)> Placed = [];
            public readonly HashSet<DropKey> Taken = [];
            public bool Tracked;
        }

        readonly Dictionary<Level, RoomItems> rooms = new(ReferenceEqualityComparer.Instance);
        readonly List<ItemDrop> removed = [];
        RoomItems room = new();
        string? swapped;
        bool receiving;

        public int SharedCount => room.Ground.Count;
        public IReadOnlyCollection<ItemDrop> Shared => room.Ground.Keys;
        public int TakenByPeer { get; private set; }
        public int PlacedByPeer { get; private set; }
        public ItemDrop? LastPlacedByPeer { get; private set; }

        public SharedItems(ILogger log, Action<PacketType, Action<BinaryWriter>> send)
        {
            this.log = log;
            this.send = send;
            Hook_ItemDrop.init += OnDropCreated;
            Hook_Hero.dropAndUpdateItem += OnPutDown;
            Hook_Loot.canBePickedUpBy += (orig, self, by) => by is not RemoteHero && orig(self, by);
        }

        public static string? SharedId(InventItem item) => item.kind switch
        {
            InventItemKind.Weapon weapon => weapon.Param0.ToString(),
            InventItemKind.Active active => active.Param0.ToString(),
            InventItemKind.Talisman talisman => talisman.Param0.ToString(),
            _ => null,
        };

        /// A side room stays around while the team visits another one.
        public void Enter(Level level, bool newBiome = false, bool rebuild = false)
        {
            if (newBiome)
            {
                rooms.Clear();
            }
            if (rebuild || !rooms.TryGetValue(level, out var saved))
            {
                saved = rooms[level] = new RoomItems();
            }
            room = saved;
            swapped = null;
            LastPlacedByPeer = null;
        }

        /// Run once when a level is ready. The armory is each player's own choice.
        public void TrackLevel(Level level)
        {
            if (room.Tracked)
            {
                return;
            }
            room.Tracked = true;
            var entities = level.entities;
            for (var i = 0; i < entities.length; i++)
            {
                if (entities.getDyn(i) is not ItemDrop { destroyed: false, inArmory: false } drop ||
                    room.Ground.ContainsKey(drop) || SharedId(drop.item) is not { } id)
                {
                    continue;
                }
                var key = new DropKey(id, drop.cx, drop.cy, 0);
                if (room.Taken.Any(key.Matches))
                {
                    drop.destroy();
                }
                else
                {
                    room.Ground.Add(drop, key);
                }
            }
            log.Information("RINGO {n} shared items in this level", SharedCount);
        }

        // The history stores plain data, never a closure over an old game object.
        // Report only drops that still exist, including those left by a former host.
        public void Replay()
        {
            foreach (var key in room.Taken)
            {
                SendTaken(key);
            }
            foreach (var (key, gear) in room.Placed.Values)
            {
                SendPlaced(key, gear);
            }
        }

        void SendTaken(DropKey key) => send(PacketType.ItemTaken, w =>
        {
            w.Write(key.Id);
            w.Write(key.X);
            w.Write(key.Y);
            w.Write(key.Token);
        });

        void SendPlaced(DropKey key, LoadoutData.Item gear) => send(PacketType.ItemPlaced, w =>
        {
            w.Write(key.X);
            w.Write(key.Y);
            w.Write(key.Token);
            gear.Write(w);
        });

        /// A pickup is marked destroyed before disposal. Its original identity
        /// survives the drop moving or landing on a nearby platform.
        public void Update()
        {
            swapped = null;
            removed.Clear();
            foreach (var (drop, key) in room.Ground)
            {
                if (!drop.destroyed)
                {
                    continue;
                }
                removed.Add(drop);
                room.Placed.Remove(key.Token);
                if (room.Taken.Add(key))
                {
                    log.Information("RINGO took {id} at {x},{y}", key.Id, key.X, key.Y);
                    SendTaken(key);
                }
            }
            foreach (var drop in removed)
            {
                room.Ground.Remove(drop);
            }
        }

        InventItem OnPutDown(Hook_Hero.orig_dropAndUpdateItem orig, Hero self, InventItem item)
        {
            if (self is not RemoteHero)
            {
                swapped = SharedId(item);
            }
            return orig(self, item);
        }

        void OnDropCreated(Hook_ItemDrop.orig_init orig, ItemDrop self)
        {
            orig(self);
            if (receiving || swapped == null || swapped != SharedId(self.item))
            {
                return;
            }
            var key = new DropKey(swapped, self.cx, self.cy, Random.Shared.NextInt64(1, long.MaxValue));
            swapped = null;
            var gear = Loadout.Capture(self.item);
            room.Ground[self] = key;
            room.Placed[key.Token] = (key, gear);
            SendPlaced(key, gear);
        }

        public void OnTaken(BinaryReader reader)
        {
            var key = new DropKey(reader.ReadString(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt64());
            if (!room.Taken.Add(key))
            {
                return;
            }
            room.Placed.Remove(key.Token);
            var drop = room.Ground.FirstOrDefault(entry => key.Matches(entry.Value)).Key;
            log.Information("RINGO partner took {id} at {x},{y}, copy here={f}", key.Id, key.X, key.Y, drop != null);
            if (drop != null)
            {
                room.Ground.Remove(drop);
                if (!drop.destroyed)
                {
                    drop.destroy();
                }
                TakenByPeer++;
            }
        }

        public void OnPlaced(BinaryReader reader)
        {
            var x = reader.ReadInt32();
            var y = reader.ReadInt32();
            var token = reader.ReadInt64();
            var gear = LoadoutData.Item.Read(reader);
            var key = new DropKey(gear.Id, x, y, token);
            if (token <= 0 || room.Placed.ContainsKey(token) || room.Taken.Contains(key))
            {
                return;
            }
            var item = Loadout.Restore(gear);
            if (SharedId(item) == null)
            {
                return;
            }
            var drop = new ItemDrop(Game.Class.ME.curLevel, x, y, item, false, Ref<bool>.Null);
            receiving = true;
            try
            {
                drop.init();
            }
            finally
            {
                receiving = false;
            }
            room.Ground[drop] = key;
            room.Placed[token] = (key, gear);
            LastPlacedByPeer = drop;
            PlacedByPeer++;
        }
    }
}
