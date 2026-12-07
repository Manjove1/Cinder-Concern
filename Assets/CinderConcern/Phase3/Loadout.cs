using System;
using System.Collections.Generic;
using CinderConcern.Phase2;

namespace CinderConcern.Phase3
{
    public enum AcceptKind
    {
        Stacked,
        FlagConverted,
        RareStacked,
        RareEquipped,
        NeedsReplace,
        Resampled,
    }

    public struct AcceptResult
    {
        public AcceptKind Kind;
        public PassiveId Granted;
        public int SalvageGained;
        public int Slot;
    }

    /// <summary>
    /// Run passives. Commons add. Magnitudes diminish to a cap. Flags convert duplicates to salvage.
    /// Rares take a hardpoint from the chassis.
    /// </summary>
    public sealed class Loadout
    {
        readonly Dictionary<PassiveId, int> stacks = new Dictionary<PassiveId, int>();
        readonly List<PassiveId> rares = new List<PassiveId>();
        readonly List<int> rareStacks = new List<int>();
        PassiveId pending = PassiveId.None;

        public int RareCount => rares.Count;

        public PassiveId PendingRare => pending;

        public int StacksOf(PassiveId id)
        {
            int count;
            return stacks.TryGetValue(id, out count) ? count : 0;
        }

        public bool Has(PassiveId id)
        {
            return StacksOf(id) > 0 || FindRare(id) >= 0;
        }

        public PassiveId RareAt(int slot)
        {
            if (slot < 0 || slot >= rares.Count)
                return PassiveId.None;
            return rares[slot];
        }

        public int RareStacksAt(int slot)
        {
            if (slot < 0 || slot >= rareStacks.Count)
                return 0;
            return rareStacks[slot];
        }

        public AcceptResult Offer(PassiveId id, int hardpoints, int sector, System.Random rng)
        {
            PassiveDef def = PassiveCatalog.Get(id);
            if (def.Id == PassiveId.None || def.Shape == PassiveShape.Rare)
                return OfferRare(id, hardpoints, sector, rng);

            if (def.Shape == PassiveShape.Flag && StacksOf(id) > 0)
            {
                return new AcceptResult
                {
                    Kind = AcceptKind.FlagConverted,
                    Granted = id,
                    SalvageGained = EconomyTuning.FlagDuplicateSalvage,
                    Slot = -1,
                };
            }

            stacks[id] = StacksOf(id) + 1;
            return new AcceptResult
            {
                Kind = AcceptKind.Stacked,
                Granted = id,
                SalvageGained = 0,
                Slot = -1,
            };
        }

        public bool Replace(int slot)
        {
            if (pending == PassiveId.None || slot < 0 || slot >= rares.Count)
                return false;

            rares[slot] = pending;
            rareStacks[slot] = 1;
            pending = PassiveId.None;
            return true;
        }

        public int Decline()
        {
            if (pending == PassiveId.None)
                return 0;

            pending = PassiveId.None;
            return EconomyTuning.RareDeclineSalvage;
        }

        public int EnforceCap(int hardpoints)
        {
            if (hardpoints < 0)
                hardpoints = 0;

            int paid = 0;
            while (rares.Count > hardpoints)
            {
                rares.RemoveAt(rares.Count - 1);
                rareStacks.RemoveAt(rareStacks.Count - 1);
                paid += EconomyTuning.RareDeclineSalvage;
            }

            return paid;
        }

        public void Clear()
        {
            stacks.Clear();
            rares.Clear();
            rareStacks.Clear();
            pending = PassiveId.None;
        }

        public void Write(RunSaveData data)
        {
            var ids = new List<int>();
            var counts = new List<int>();
            foreach (KeyValuePair<PassiveId, int> pair in stacks)
            {
                if (pair.Value <= 0 || pair.Key == PassiveId.None)
                    continue;
                ids.Add((int)pair.Key);
                counts.Add(pair.Value);
            }

            data.StackIds = ids.ToArray();
            data.StackCounts = counts.ToArray();
            var rareIds = new int[rares.Count];
            var rareCounts = new int[rares.Count];
            for (int i = 0; i < rares.Count; i++)
            {
                rareIds[i] = (int)rares[i];
                rareCounts[i] = rareStacks[i];
            }

            data.RareIds = rareIds;
            data.RareStacks = rareCounts;
            data.PendingRare = (int)pending;
        }

        public void Read(RunSaveData data)
        {
            Clear();
            if (data == null)
                return;

            int stackCount = data.StackIds != null ? data.StackIds.Length : 0;
            int countCount = data.StackCounts != null ? data.StackCounts.Length : 0;
            int limit = stackCount < countCount ? stackCount : countCount;
            for (int i = 0; i < limit; i++)
            {
                PassiveId id = (PassiveId)data.StackIds[i];
                if (PassiveCatalog.Get(id).Id == PassiveId.None || data.StackCounts[i] <= 0)
                    continue;
                stacks[id] = data.StackCounts[i];
            }

            int rareCount = data.RareIds != null ? data.RareIds.Length : 0;
            int rareStackCount = data.RareStacks != null ? data.RareStacks.Length : 0;
            int rareLimit = rareCount < rareStackCount ? rareCount : rareStackCount;
            for (int i = 0; i < rareLimit; i++)
            {
                PassiveId id = (PassiveId)data.RareIds[i];
                PassiveDef def = PassiveCatalog.Get(id);
                if (def.Id == PassiveId.None || def.Shape != PassiveShape.Rare)
                    continue;
                int count = data.RareStacks[i] > 0 ? data.RareStacks[i] : 1;
                rares.Add(id);
                rareStacks.Add(count);
            }

            PassiveId held = (PassiveId)data.PendingRare;
            if (PassiveCatalog.Get(held).Shape == PassiveShape.Rare)
                pending = held;
        }

        AcceptResult OfferRare(PassiveId id, int hardpoints, int sector, System.Random rng)
        {
            PassiveDef def = PassiveCatalog.Get(id);
            if (def.Shape != PassiveShape.Rare)
            {
                return new AcceptResult
                {
                    Kind = AcceptKind.Stacked,
                    Granted = PassiveId.None,
                    Slot = -1,
                };
            }

            int existing = FindRare(id);
            if (existing >= 0)
            {
                rareStacks[existing] = rareStacks[existing] + 1;
                return new AcceptResult
                {
                    Kind = AcceptKind.RareStacked,
                    Granted = id,
                    Slot = existing,
                };
            }

            if (hardpoints <= 0 && rares.Count == 0)
            {
                PassiveId reroll = PassiveCatalog.RollOne(sector, rng, false);
                AcceptResult inner = Offer(reroll, hardpoints, sector, rng);
                inner.Kind = AcceptKind.Resampled;
                return inner;
            }

            if (rares.Count < hardpoints)
            {
                rares.Add(id);
                rareStacks.Add(1);
                return new AcceptResult
                {
                    Kind = AcceptKind.RareEquipped,
                    Granted = id,
                    Slot = rares.Count - 1,
                };
            }

            pending = id;
            return new AcceptResult
            {
                Kind = AcceptKind.NeedsReplace,
                Granted = id,
                Slot = -1,
            };
        }

        int FindRare(PassiveId id)
        {
            for (int i = 0; i < rares.Count; i++)
            {
                if (rares[i] == id)
                    return i;
            }

            return -1;
        }
    }
}
