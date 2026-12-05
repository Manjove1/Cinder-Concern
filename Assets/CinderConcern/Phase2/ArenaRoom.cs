using System;
using UnityEngine;

namespace CinderConcern.Phase2
{
    public enum RoomGrammar
    {
        CorridorAndPocket = 0,
        OpenYard = 1,
        TwoLevelGantry = 2,
        EnclosedBay = 3,
    }

    public enum VolumeKind
    {
        Floor,
        Wall,
        Pillar,
        Crate,
        Gantry,
        Spawn,
        KillPlane,
    }

    public enum SpawnRole
    {
        Entry,
        Grabber,
        Ranged,
        Rusher,
        Extra,
        Connector,
    }

    [Serializable]
    public struct ArenaVolume
    {
        public VolumeKind Kind;
        public SpawnRole Role;
        public Vector3 Position;
        public Vector3 Size;
    }

    /// <summary>
    /// Combat geometry for one room. Dressing is applied later and does not live here.
    /// </summary>
    public sealed class ArenaRoom
    {
        public RoomGrammar Grammar;
        public int Seed;
        public int Alert;
        public int CoverBreaks;
        public bool HasLedge;
        public bool RequiresJump;
        public bool Repaired;
        public string RepairReason;
        public Vector3 Entry;
        public ArenaVolume[] Volumes = new ArenaVolume[0];
    }
}
