using System;
using System.IO;
using UnityEngine;

namespace CinderConcern.Save
{
    /// <summary>
    /// Single slot at persistentDataPath/cinder_concern_save.json.
    /// Writes a temp file, then replaces the slot and keeps one .bak of the previous file.
    /// </summary>
    public static class SaveManager
    {
        public const int CurrentVersion = 1;
        public const string FileName = "cinder_concern_save.json";

        public static string PathOverride;

        public static string Path =>
            string.IsNullOrEmpty(PathOverride)
                ? System.IO.Path.Combine(Application.persistentDataPath, FileName)
                : PathOverride;

        public static bool Exists()
        {
            return File.Exists(Path);
        }

        public static void Save(SaveData data)
        {
            if (data == null)
                return;

            FillMissing(data);
            string path = Path;
            string folder = System.IO.Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder) && !Directory.Exists(folder))
                Directory.CreateDirectory(folder);

            string temp = path + ".tmp";
            File.WriteAllText(temp, JsonUtility.ToJson(data));
            if (File.Exists(path))
                File.Replace(temp, path, path + ".bak");
            else
                File.Move(temp, path);
        }

        public static SaveData Load()
        {
            if (!Exists())
                return Fresh();

            string path = Path;
            string json;
            try
            {
                json = File.ReadAllText(path);
            }
            catch (Exception error)
            {
                Debug.LogError("Cinder Concern save could not be read. The file was not changed. " + error.Message);
                return null;
            }

            SaveData data;
            try
            {
                data = JsonUtility.FromJson<SaveData>(json);
            }
            catch (Exception error)
            {
                Debug.LogError("Cinder Concern save could not be parsed. The file was not changed. " + error.Message);
                return null;
            }

            if (data == null)
            {
                Debug.LogError("Cinder Concern save was empty. The file was not changed.");
                return null;
            }

            if (data.saveVersion > CurrentVersion)
            {
                Debug.LogError(
                    "Cinder Concern save version " + data.saveVersion
                    + " is newer than " + CurrentVersion
                    + ". Load refused. The file was not changed.");
                return null;
            }

            if (data.saveVersion < CurrentVersion)
            {
                int from = data.saveVersion;
                MigrateToCurrent(data);
                Debug.Log("Cinder Concern save migrated from version " + from + " to " + data.saveVersion + ".");
                Save(data);
            }
            else
                FillMissing(data);

            return data;
        }

        public static void Delete()
        {
            Remove(Path);
            Remove(Path + ".tmp");
            Remove(Path + ".bak");
        }

        public static SaveData Fresh()
        {
            var data = new SaveData();
            data.saveVersion = CurrentVersion;
            FillMissing(data);
            return data;
        }

        static void MigrateToCurrent(SaveData data)
        {
            int guard = 0;
            while (data.saveVersion < CurrentVersion && guard < 32)
            {
                MigrateOneStep(data);
                guard++;
            }
        }

        /// <summary>
        /// One version step. Later versions add a case here. This stub only fills fields the file omitted.
        /// </summary>
        static void MigrateOneStep(SaveData data)
        {
            FillMissing(data);
            data.saveVersion++;
        }

        static void FillMissing(SaveData data)
        {
            if (data.currentNodeId == null)
                data.currentNodeId = string.Empty;
            if (data.chassisId == null)
                data.chassisId = string.Empty;
            if (data.activeModifierIds == null)
                data.activeModifierIds = new string[0];
            if (data.unlockFlags == null)
                data.unlockFlags = new string[0];
            if (data.weaponIds == null)
                data.weaponIds = new string[0];
        }

        static void Remove(string path)
        {
            if (File.Exists(path))
                File.Delete(path);
        }
    }
}
