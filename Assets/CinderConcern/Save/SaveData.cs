using System;

namespace CinderConcern.Save
{
    /// <summary>
    /// One slot. Chassis is an id string. Linear chassis numbers stay on the asset, in centimetres.
    /// </summary>
    [Serializable]
    public class SaveData
    {
        public int saveVersion;
        public int currentSector;
        public string currentNodeId;
        public int alertLevel;
        public string[] activeModifierIds;
        public int salvage;
        public int requisition;
        public int compactReputation;
        public int dominionReputation;
        public string[] unlockFlags;
        public string chassisId;
        public string[] weaponIds;
    }
}
