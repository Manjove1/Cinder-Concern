using CinderConcern.Save;
using UnityEngine;

namespace CinderConcern.Phase3
{
    /// <summary>
    /// Salvage is the run wallet. Requisition is the meta slot. They are never added together.
    /// </summary>
    public static class RunEconomy
    {
        public static int DeathPayout(int sector, int nodesCleared)
        {
            int safeSector = sector < 1 ? 1 : sector;
            int safeNodes = nodesCleared < 0 ? 0 : nodesCleared;
            int pay = safeSector * EconomyTuning.RequisitionPerSector + safeNodes * EconomyTuning.RequisitionPerNode;
            return pay < 1 ? 1 : pay;
        }

        public static int ScaleSalvage(int basis, float dropRate, Loadout loadout)
        {
            if (basis <= 0)
                return 0;

            float rate = dropRate > 0f ? dropRate : 1f;
            int rateStacks = loadout != null ? loadout.StacksOf(PassiveId.SalvageRate) : 0;
            rate += rateStacks * EconomyTuning.SalvagePerStack;
            if (loadout != null && loadout.Has(PassiveId.SalvageMagnet))
                rate *= EconomyTuning.MagnetRate;

            int instinct = loadout != null ? loadout.StacksOf(PassiveId.ScavengersInstinct) : 0;
            float flat = PassiveCatalog.Diminishing(EconomyTuning.ScavengeFirst, instinct, EconomyTuning.ScavengeCap);
            int scaled = Mathf.RoundToInt(basis * rate + flat);
            return scaled < 1 ? 1 : scaled;
        }

        /// <summary>
        /// Adds requisition on the slot file and leaves that file's salvage field alone.
        /// </summary>
        public static bool TryAddRequisition(int amount)
        {
            if (amount <= 0)
                return false;

            SaveData data = SaveManager.Load();
            if (data == null)
                return false;

            int salvage = data.salvage;
            data.requisition += amount;
            data.salvage = salvage;
            SaveManager.Save(data);
            return true;
        }

        public static int ReadRequisition()
        {
            SaveData data = SaveManager.Load();
            return data != null ? data.requisition : 0;
        }
    }
}
