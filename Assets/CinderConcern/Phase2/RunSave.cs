using System;
using System.IO;
using UnityEngine;

namespace CinderConcern.Phase2
{
    [Serializable]
    public sealed class RunSaveData
    {
        public int Version = RunSave.Version;
        public int Sector = 1;
        public int Seed;
        public int NodesCleared;
        public int AwaitingJump;
        public string[] OfferedNodeIds = new string[0];
        public int[] ModifierIds = new int[0];
        public float PlayerHp;
        public float Heat;
        public int Overheated;
        public string ChassisId;
        public int RoomSalt;
        public int Salvage;
        public int Ammo;
        public int SecondWind;
        public int EconomyView;
        public int PendingRare;
        public float OverdriveTime;
        public float OverdriveCooldown;
        public int[] StackIds;
        public int[] StackCounts;
        public int[] RareIds;
        public int[] RareStacks;
        public int[] ChoiceIds;
    }

    /// <summary>
    /// One slot. Written when a choice is on screen, never during a fight.
    /// </summary>
    public static class RunSave
    {
        public const int Version = 1;
        public const string FileName = "CinderConcernRun.json";

        public static string PathOverride;

        public static string Path =>
            string.IsNullOrEmpty(PathOverride)
                ? System.IO.Path.Combine(Application.persistentDataPath, FileName)
                : PathOverride;

        public static void Write(RunSaveData data)
        {
            if (data == null)
                return;

            string path = Path;
            string folder = System.IO.Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder) && !Directory.Exists(folder))
                Directory.CreateDirectory(folder);

            string temp = path + ".tmp";
            File.WriteAllText(temp, JsonUtility.ToJson(data));
            if (File.Exists(path))
                File.Delete(path);
            File.Move(temp, path);
        }

        public static RunSaveData Read()
        {
            string path = Path;
            if (!File.Exists(path))
                return null;

            try
            {
                RunSaveData data = JsonUtility.FromJson<RunSaveData>(File.ReadAllText(path));
                if (data == null || data.Version != Version)
                    return null;
                return data;
            }
            catch (Exception error)
            {
                Debug.LogWarning("Phase 2: save could not be read. " + error.Message);
                return null;
            }
        }

        public static void Delete()
        {
            string path = Path;
            if (File.Exists(path))
                File.Delete(path);
            if (File.Exists(path + ".tmp"))
                File.Delete(path + ".tmp");
        }
    }
}
