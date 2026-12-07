using System;
using System.Collections.Generic;
using UnityEngine;

namespace CinderConcern.Phase3
{
    /// <summary>
    /// Drop tables keyed by enemy archetype and by node type.
    /// </summary>
    public static class DropCatalog
    {
        static readonly Dictionary<DropSource, SalvageDrop[]> Tables = Build();

        public static SalvageDrop Roll(DropSource source, System.Random rng)
        {
            SalvageDrop[] rows = Rows(source);
            if (rows.Length == 0)
                return default;

            int total = 0;
            for (int i = 0; i < rows.Length; i++)
                total += rows[i].Weight > 0 ? rows[i].Weight : 1;
            if (total <= 0)
                return rows[0];

            int ticket = rng != null ? rng.Next(total) : 0;
            int cursor = 0;
            for (int i = 0; i < rows.Length; i++)
            {
                cursor += rows[i].Weight > 0 ? rows[i].Weight : 1;
                if (ticket < cursor)
                    return rows[i];
            }

            return rows[rows.Length - 1];
        }

        public static SalvageDrop[] Rows(DropSource source)
        {
            SalvageDrop[] rows;
            if (!Tables.TryGetValue(source, out rows) || rows == null || rows.Length == 0)
                return Tables[DropSource.Generic];
            return rows;
        }

        public static SalvageItemData CreateItem(DropSource source)
        {
            SalvageDrop drop = Roll(source, null);
            var item = ScriptableObject.CreateInstance<SalvageItemData>();
            item.hideFlags = HideFlags.HideAndDontSave;
            item.ItemId = drop.ItemId;
            item.DisplayName = drop.DisplayName;
            item.Source = drop.Source;
            item.Salvage = drop.Salvage;
            item.Ammo = drop.Ammo;
            return item;
        }

        static Dictionary<DropSource, SalvageDrop[]> Build()
        {
            var tables = new Dictionary<DropSource, SalvageDrop[]>();
            tables[DropSource.Generic] = Line(DropSource.Generic, "scrap", "Loose scrap", 3, 0);
            tables[DropSource.Rusher] = new[]
            {
                Row(DropSource.Rusher, "rusher-scrap", "Rusher scrap", 4, 0, 3),
                Row(DropSource.Rusher, "rusher-cell", "Rusher cell", 7, 1, 1),
            };
            tables[DropSource.RangedAttacker] = Line(DropSource.RangedAttacker, "ranged-coil", "Ranged coil", 6, 2);
            tables[DropSource.AttentionGrabber] = Line(DropSource.AttentionGrabber, "grabber-plate", "Grabber plate", 10, 4);
            tables[DropSource.Combat] = Line(DropSource.Combat, "combat-cache", "Combat cache", 8, 0);
            tables[DropSource.Event] = Line(DropSource.Event, "event-bin", "Event bin", 6, 0);
            tables[DropSource.Hazard] = Line(DropSource.Hazard, "hazard-slag", "Hazard slag", 5, 0);
            tables[DropSource.FactionOutpost] = Line(DropSource.FactionOutpost, "outpost-crate", "Outpost crate", 12, 2);
            tables[DropSource.SectorEnd] = Line(DropSource.SectorEnd, "gate-crate", "Gate crate", 15, 4);
            tables[DropSource.Elite] = Line(DropSource.Elite, "elite-rack", "Elite rack", 22, 4);
            tables[DropSource.Siege] = Line(DropSource.Siege, "siege-vault", "Siege vault", 36, 6);
            return tables;
        }

        static SalvageDrop[] Line(DropSource source, string id, string name, int salvage, int ammo)
        {
            return new[] { Row(source, id, name, salvage, ammo, 1) };
        }

        static SalvageDrop Row(DropSource source, string id, string name, int salvage, int ammo, int weight)
        {
            return new SalvageDrop
            {
                ItemId = id,
                DisplayName = name,
                Source = source,
                Salvage = salvage,
                Ammo = ammo,
                Weight = weight,
            };
        }
    }
}
