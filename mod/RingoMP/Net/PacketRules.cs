using System.Buffers.Binary;

namespace RingoMP.Net
{
    /// Each client may report its own hero and actions. The host alone assigns
    /// slots, sends world state, returns gear and decides when a party has wiped.
    internal static class PacketRules
    {
        public const int MaxPlayers = 4;
        const int LevelHeader = 3;
        const int HeroBytes = 38;
        const int MobBytes = 31;

        public static bool Relayed(PacketType type) => type is
            PacketType.HeroState or PacketType.LevelReady or PacketType.ExitWait or PacketType.Rescue or
            PacketType.ItemTaken or PacketType.ItemPlaced or PacketType.Look or PacketType.Progress or PacketType.LoadoutSaved;

        public static bool FromClient(PacketType type) =>
            Relayed(type) || type is PacketType.Join or PacketType.ExitAccept or PacketType.Bye;

        public static bool FromHost(PacketType type) =>
            type is not (PacketType.Join or PacketType.ExitAccept or PacketType.Relay);

        public static bool IsClientSlot(int slot) => slot is > 0 and < MaxPlayers;

        /// Reject incomplete fixed-size records before reading or forwarding any
        /// of their fields. Variable lists are checked at the point of decoding.
        public static bool ValidFrame(ReadOnlySpan<byte> packet)
        {
            if (packet.IsEmpty || packet.Length > Packet.MaxBytes)
            {
                return false;
            }
            var length = packet.Length;
            return (PacketType)packet[0] switch
            {
                PacketType.Bye or PacketType.Kicked => length == 1,
                PacketType.Welcome or PacketType.PeerGone => length == 2 && IsClientSlot(packet[1]),
                PacketType.Hello => length == 10 && packet[6] <= 3,
                PacketType.Join => length == 10,
                PacketType.HeroState => length == LevelHeader + HeroBytes && packet[11] <= (byte)DownState.WaitingForNextLevel
                    && ValidPosition(packet[12..]),
                PacketType.MobStates => ValidMobs(packet),
                PacketType.MobDied => length == LevelHeader + 3,
                PacketType.HitHero => length == LevelHeader + 4 && BinaryPrimitives.ReadInt32LittleEndian(packet[3..]) > 0,
                PacketType.ExitWait => length == LevelHeader + 9,
                PacketType.ExitGo => length == LevelHeader + 12,
                PacketType.ExitAccept or PacketType.ExitFinish => length == LevelHeader + 5,
                PacketType.Rescue => length == LevelHeader + 1 && packet[3] < MaxPlayers,
                PacketType.TeamWipe => length == LevelHeader,
                PacketType.Progress => length >= 9,
                PacketType.Look => length >= 4,
                PacketType.LevelReady => length >= LevelHeader + 13,
                PacketType.LoadoutBack => length >= 13,
                PacketType.LoadoutSaved => length >= LevelHeader + 20,
                PacketType.MobAnim => length >= LevelHeader + 3,
                PacketType.ItemTaken => length >= LevelHeader + 17,
                PacketType.ItemPlaced => length >= LevelHeader + 30,
                PacketType.LevelContents => length >= LevelHeader + 4,
                _ => false,
            };
        }

        static bool ValidMobs(ReadOnlySpan<byte> packet)
        {
            if (packet.Length < 5 || packet.Length != 5 + MobBytes * BinaryPrimitives.ReadUInt16LittleEndian(packet[3..]))
            {
                return false;
            }
            for (var i = 5; i < packet.Length; i += MobBytes)
            {
                if (!ValidPosition(packet[(i + 2)..]))
                {
                    return false;
                }
            }
            return true;
        }

        // Hero and mob records share the same suffix beginning with cell X/Y.
        static bool ValidPosition(ReadOnlySpan<byte> data) =>
            BinaryPrimitives.ReadInt32LittleEndian(data) is >= -1000000 and <= 1000000 &&
            BinaryPrimitives.ReadInt32LittleEndian(data[4..]) is >= -1000000 and <= 1000000 &&
            float.IsFinite(BinaryPrimitives.ReadSingleLittleEndian(data[13..])) &&
            float.IsFinite(BinaryPrimitives.ReadSingleLittleEndian(data[17..])) &&
            float.IsFinite(BinaryPrimitives.ReadSingleLittleEndian(data[21..])) &&
            float.IsFinite(BinaryPrimitives.ReadSingleLittleEndian(data[25..]));

        public static int ReadCount(this BinaryReader reader, int limit)
        {
            var count = reader.ReadInt32();
            if (count < 0 || count > limit || count > reader.BaseStream.Length - reader.BaseStream.Position)
            {
                throw new InvalidDataException("Invalid collection length");
            }
            return count;
        }
    }
}
