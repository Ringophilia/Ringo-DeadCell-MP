namespace RingoMP.Net
{
    /// Decode the complete inventory before the game touches any existing gear.
    internal sealed record LoadoutData(int Cells, int Money, LoadoutData.Item[] Items)
    {
        /// The same item record is used for ground gear and crash recovery.
        internal sealed record Item(string Id, int Level, string[] Active, string[] Inactive)
        {
            public void Write(BinaryWriter writer)
            {
                writer.Write(Id);
                writer.Write(Level);
                WriteNames(writer, Active);
                WriteNames(writer, Inactive);
            }

            public static Item Read(BinaryReader reader)
            {
                var id = reader.ReadString();
                var level = reader.ReadInt32();
                if (id.Length is 0 or > 256)
                {
                    throw new InvalidDataException("Invalid item id");
                }
                return new Item(id, level, ReadNames(reader), ReadNames(reader));
            }

            static void WriteNames(BinaryWriter writer, string[] names)
            {
                writer.Write(names.Length);
                foreach (var name in names)
                {
                    writer.Write(name);
                }
            }
        }

        public static LoadoutData Read(BinaryReader reader)
        {
            var cells = reader.ReadInt32();
            var money = reader.ReadInt32();
            var items = new Item[reader.ReadCount(1024)];
            for (var i = 0; i < items.Length; i++)
            {
                items[i] = Item.Read(reader);
            }
            if (reader.BaseStream.Position != reader.BaseStream.Length)
            {
                throw new InvalidDataException("Unexpected inventory data");
            }
            return new LoadoutData(cells, money, items);
        }

        static string[] ReadNames(BinaryReader reader)
        {
            var names = new string[reader.ReadCount(128)];
            for (var i = 0; i < names.Length; i++)
            {
                names[i] = reader.ReadString();
            }
            return names;
        }
    }
}
