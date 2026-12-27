namespace RingoMP.Net
{
    internal enum DoorDecision { Waiting, Commit, Abort }

    /// Only the host collects votes. A reply belongs to a single proposal,
    /// and one player's reply cannot stand in for the rest of the party.
    internal sealed class DoorVote
    {
        readonly HashSet<int> pending = [];
        uint serial;
        public bool Active { get; private set; }
        public uint Id => serial;

        public uint Begin(IEnumerable<int> participants)
        {
            pending.Clear();
            pending.UnionWith(participants);
            if (pending.Count == 0)
            {
                throw new InvalidOperationException("A shared door needs another player.");
            }
            Active = true;
            return ++serial;
        }

        public DoorDecision Reply(int slot, uint id, bool accepted)
        {
            if (!Active || id != serial || !pending.Remove(slot))
            {
                return DoorDecision.Waiting;
            }
            if (accepted && pending.Count > 0)
            {
                return DoorDecision.Waiting;
            }
            Reset();
            return accepted ? DoorDecision.Commit : DoorDecision.Abort;
        }

        public void Reset()
        {
            pending.Clear();
            Active = false;
        }
    }
}
