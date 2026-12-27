namespace RingoMP.Net
{
    public sealed record RoomInfo(ulong Id, string Name, int Members, int Capacity, bool InRun, string Level,
        bool Locked = false, bool Friend = false)
    {
        public bool Open => !Locked && Capacity > Members;
    }

    public sealed record RoomMember(ulong Id, string Name, bool Owner, bool Local, int? PingMs = null);

    /// A Steam listing and the separate friends' replies form one snapshot.
    /// Keep the previous one usable until its replacement is ready.
    internal sealed class RoomDirectory
    {
        const double TimeoutSeconds = 12;
        const double FriendGraceSeconds = 2;
        readonly Dictionary<ulong, RoomInfo> pending = [];
        readonly HashSet<ulong> friends = [];
        readonly HashSet<ulong> waiting = [];
        bool listed;
        double elapsed;

        public IReadOnlyList<RoomInfo> Rooms { get; private set; } = [];
        public bool Refreshing { get; private set; }
        public bool HasSnapshot { get; private set; }
        public bool Failed { get; private set; }

        public void Begin()
        {
            pending.Clear();
            waiting.Clear();
            friends.Clear();
            listed = Failed = false;
            elapsed = 0;
            Refreshing = true;
        }

        public bool ExpectFriend(ulong id)
        {
            if (!Refreshing || !friends.Add(id))
            {
                return false;
            }
            waiting.Add(id);
            return true;
        }

        public bool ReceivedFriend(ulong id) => Refreshing && waiting.Remove(id);

        public void Add(RoomInfo room)
        {
            if (Refreshing)
            {
                pending[room.Id] = room with { Friend = friends.Contains(room.Id) };
            }
        }

        public void Listed(bool failed)
        {
            if (!Refreshing)
            {
                return;
            }
            Failed = failed;
            listed = true;
            Update(0);
        }

        public void Update(double dt)
        {
            if (!Refreshing)
            {
                return;
            }
            elapsed += dt;
            if (!listed && elapsed < TimeoutSeconds ||
                listed && waiting.Count > 0 && elapsed < FriendGraceSeconds)
            {
                return;
            }
            Failed |= !listed;
            Refreshing = false;
            HasSnapshot = true;
            if (Failed)
            {
                // A missing public response is not proof that all the rooms closed.
                foreach (var old in Rooms)
                {
                    pending.TryAdd(old.Id, old);
                }
            }
            var next = pending.Values.OrderByDescending(room => room.Open)
                .ThenByDescending(room => room.Friend)
                .ThenBy(room => room.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(room => room.Id).ToArray();
            if (!Rooms.SequenceEqual(next))
            {
                Rooms = next;
            }
        }

        public void Clear()
        {
            Rooms = [];
            HasSnapshot = Failed = Refreshing = false;
            pending.Clear();
            waiting.Clear();
            friends.Clear();
        }
    }
}
