using UnityEngine;

namespace CinderConcern.Phase3
{
    public enum DropSource
    {
        Generic,
        Rusher,
        RangedAttacker,
        AttentionGrabber,
        Combat,
        Event,
        Hazard,
        FactionOutpost,
        SectorEnd,
        Elite,
        Siege,
    }

    /// <summary>
    /// One drop. Salvage is the in-run currency. Ammo feeds rare hardpoints only.
    /// </summary>
    [CreateAssetMenu(fileName = "SalvageItem", menuName = "Cinder Concern/Salvage Item")]
    public sealed class SalvageItemData : ScriptableObject
    {
        public string ItemId;
        public string DisplayName;
        public DropSource Source;
        public int Salvage = 1;
        public int Ammo;
    }

    public struct SalvageDrop
    {
        public string ItemId;
        public string DisplayName;
        public DropSource Source;
        public int Salvage;
        public int Ammo;
        public int Weight;
    }
}
