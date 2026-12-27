using dc.en;
using dc.hl.types;
using dc.pr;
using dc.tool;
using ModCore.Utilities;

namespace RingoMP.Net
{
    /// What a hero carries, kept by the host so a player whose game crashed comes
    /// back with it. Scrolls are inventory items too, so this covers the stats,
    /// and each item keeps its affixes, the ones in effect and the ones waiting.
    public static class Loadout
    {
        static string Id(InventItem item) => ((dynamic)item.kind).Param0.ToString();

        public static void Write(BinaryWriter w, Hero hero)
        {
            var items = hero.inventory.items;
            w.Write(hero.cells);
            w.Write(Game.Class.ME.data.money);
            w.Write(items.length);
            for (var i = 0; i < items.length; i++)
            {
                Capture((InventItem)items.getDyn(i)).Write(w);
            }
        }

        internal static LoadoutData.Item Capture(InventItem item) =>
            new(Id(item), item.getRawItemLevel(), Names(item.affixes), Names(item.inactiveAffixes));

        static string[] Names(ArrayObj? source)
        {
            var names = new string[source?.length ?? 0];
            for (var i = 0; i < names.Length; i++)
            {
                names[i] = source!.getDyn(i)?.ToString() ?? "";
            }
            return names;
        }

        internal static InventItem Restore(LoadoutData.Item data)
        {
            var item = InventItem.Class.fromItem.Invoke(data.Id.AsHaxeString(), data.Level);
            item.clearAffixes();
            foreach (var affix in data.Active)
            {
                var force = true;
                item.addAffix(affix.AsHaxeString(), ref force);
            }
            foreach (var affix in data.Inactive)
            {
                item.addInactiveAffix(affix.AsHaxeString());
            }
            return item;
        }

        internal static void Apply(LoadoutData loadout, Hero hero)
        {
            var restored = loadout.Items.Select(Restore).ToArray();
            hero.cells = loadout.Cells;
            Game.Class.ME.data.money = loadout.Money;
            hero.inventory.removeAllEquipments();
            foreach (var item in restored)
            {
                hero.inventory.add(item);
                if (SharedItems.SharedId(item) != null)
                {
                    hero.inventory.equip(item);
                }
            }
            bool updateHud = true, duringInit = false, duringTransform = false;
            hero.onEquipedItemsChange(ref updateHud, ref duringInit, ref duringTransform);
            hero.computeTiers();
            hero.hudInitItems();
        }
    }
}
