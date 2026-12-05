#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace CinderConcern.Save
{
    /// <summary>
    /// Editor assembly only. This file lives under Save/Editor, so a player build does not compile or run it.
    /// </summary>
    public static class SaveSelfTest
    {
        public static void Report()
        {
            List<string> failures = Run();
            for (int i = 0; i < failures.Count; i++)
                Debug.LogError("Save self-test: " + failures[i]);
            if (failures.Count == 0)
                Debug.Log("Save self-test passed.");
        }

        public static List<string> Run()
        {
            var failures = new List<string>();
            string previous = SaveManager.PathOverride;
            string path = Path.Combine(Path.GetTempPath(), "cinder-save-selftest.json");
            SaveManager.PathOverride = path;
            try
            {
                SaveManager.Delete();
                CheckFresh(failures, path);
                CheckRoundTrip(failures);
                CheckFutureRefused(failures, path);
                CheckMigrateZero(failures, path);
                CheckBackup(failures);
            }
            finally
            {
                SaveManager.Delete();
                SaveManager.PathOverride = previous;
            }

            return failures;
        }

        static void CheckFresh(List<string> failures, string path)
        {
            if (SaveManager.Exists())
                failures.Add("a deleted slot should not exist.");

            SaveData fresh = SaveManager.Load();
            if (File.Exists(path))
                failures.Add("a missing file should load without writing.");
            ExpectFresh(failures, fresh);
        }

        static void CheckRoundTrip(List<string> failures)
        {
            var written = new SaveData
            {
                saveVersion = SaveManager.CurrentVersion,
                currentSector = 3,
                currentNodeId = "s3-merge",
                alertLevel = 2,
                activeModifierIds = new[] { "MagneticStorm", "RelayRecovered" },
                salvage = 40,
                requisition = 12,
                compactReputation = 5,
                dominionReputation = 8,
                unlockFlags = new[] { "hub", "token" },
                chassisId = "Anvil",
                weaponIds = new[] { "ballistic", "missile" },
            };

            SaveManager.Save(written);
            SaveData loaded = SaveManager.Load();
            ExpectSame(failures, "round-trip", written, loaded);

            string json = File.ReadAllText(SaveManager.Path);
            ExpectPresent(failures, json, "saveVersion");
            ExpectPresent(failures, json, "currentSector");
            ExpectPresent(failures, json, "currentNodeId");
            ExpectPresent(failures, json, "alertLevel");
            ExpectPresent(failures, json, "activeModifierIds");
            ExpectPresent(failures, json, "salvage");
            ExpectPresent(failures, json, "requisition");
            ExpectPresent(failures, json, "compactReputation");
            ExpectPresent(failures, json, "dominionReputation");
            ExpectPresent(failures, json, "unlockFlags");
            ExpectPresent(failures, json, "chassisId");
            ExpectPresent(failures, json, "weaponIds");
        }

        static void CheckFutureRefused(List<string> failures, string path)
        {
            const string future = "{\"saveVersion\":2,\"futureMarker\":\"keep\",\"chassisId\":\"Later\",\"salvage\":9}";
            File.WriteAllText(path, future);
            SaveData loaded = SaveManager.Load();
            if (loaded != null)
                failures.Add("a newer save version should be refused.");
            string after = File.ReadAllText(path);
            if (after != future)
                failures.Add("refusing a newer save should not overwrite the file.");
        }

        static void CheckMigrateZero(List<string> failures, string path)
        {
            File.WriteAllText(path, "{\"saveVersion\":0,\"salvage\":7,\"chassisId\":\"Anvil\"}");
            SaveData loaded = SaveManager.Load();
            if (loaded == null)
            {
                failures.Add("version 0 should migrate.");
                return;
            }

            if (loaded.saveVersion != SaveManager.CurrentVersion)
                failures.Add("version 0 should become version " + SaveManager.CurrentVersion + ".");
            if (loaded.salvage != 7 || loaded.chassisId != "Anvil")
                failures.Add("migration should keep fields that were already stored.");
            if (loaded.currentSector != 0 || loaded.alertLevel != 0 || loaded.requisition != 0
                || loaded.compactReputation != 0 || loaded.dominionReputation != 0)
                failures.Add("migration should zero omitted numbers.");
            ExpectEmpty(failures, "migrated node", loaded.currentNodeId);
            ExpectEmpty(failures, "migrated modifiers", loaded.activeModifierIds);
            ExpectEmpty(failures, "migrated flags", loaded.unlockFlags);
            ExpectEmpty(failures, "migrated weapons", loaded.weaponIds);

            SaveData disk = JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
            if (disk == null || disk.saveVersion != SaveManager.CurrentVersion || disk.salvage != 7)
                failures.Add("migration should re-save as the current version.");
        }

        static void CheckBackup(List<string> failures)
        {
            SaveManager.Delete();
            SaveManager.Save(new SaveData { saveVersion = 1, chassisId = "Driftwork", salvage = 1 });
            SaveManager.Save(new SaveData { saveVersion = 1, chassisId = "Anvil", salvage = 2 });
            string bak = SaveManager.Path + ".bak";
            if (!File.Exists(bak))
            {
                failures.Add("replacing the slot should keep one backup.");
                return;
            }

            SaveData previous = JsonUtility.FromJson<SaveData>(File.ReadAllText(bak));
            if (previous == null || previous.chassisId != "Driftwork" || previous.salvage != 1)
                failures.Add("the backup should be the previous good file.");

            SaveManager.Save(new SaveData { saveVersion = 1, chassisId = "Sparrow", salvage = 3 });
            previous = JsonUtility.FromJson<SaveData>(File.ReadAllText(bak));
            if (previous == null || previous.chassisId != "Anvil" || previous.salvage != 2)
                failures.Add("only one backup should be kept.");
        }

        static void ExpectFresh(List<string> failures, SaveData data)
        {
            if (data == null)
            {
                failures.Add("a missing file should load a fresh save.");
                return;
            }

            if (data.saveVersion != SaveManager.CurrentVersion)
                failures.Add("a fresh save should be version " + SaveManager.CurrentVersion + ".");
            if (data.currentSector != 0 || data.alertLevel != 0 || data.salvage != 0 || data.requisition != 0
                || data.compactReputation != 0 || data.dominionReputation != 0)
                failures.Add("a fresh save should zero the numbers.");
            ExpectEmpty(failures, "fresh node", data.currentNodeId);
            ExpectEmpty(failures, "fresh chassis", data.chassisId);
            ExpectEmpty(failures, "fresh modifiers", data.activeModifierIds);
            ExpectEmpty(failures, "fresh flags", data.unlockFlags);
            ExpectEmpty(failures, "fresh weapons", data.weaponIds);
        }

        static void ExpectSame(List<string> failures, string label, SaveData expected, SaveData actual)
        {
            if (actual == null)
            {
                failures.Add(label + " should load.");
                return;
            }

            if (actual.saveVersion != expected.saveVersion)
                failures.Add(label + " saveVersion.");
            if (actual.currentSector != expected.currentSector)
                failures.Add(label + " currentSector.");
            if (actual.currentNodeId != expected.currentNodeId)
                failures.Add(label + " currentNodeId.");
            if (actual.alertLevel != expected.alertLevel)
                failures.Add(label + " alertLevel.");
            if (actual.salvage != expected.salvage)
                failures.Add(label + " salvage.");
            if (actual.requisition != expected.requisition)
                failures.Add(label + " requisition.");
            if (actual.compactReputation != expected.compactReputation)
                failures.Add(label + " compactReputation.");
            if (actual.dominionReputation != expected.dominionReputation)
                failures.Add(label + " dominionReputation.");
            if (actual.chassisId != expected.chassisId)
                failures.Add(label + " chassisId.");
            ExpectSameArray(failures, label + " activeModifierIds", expected.activeModifierIds, actual.activeModifierIds);
            ExpectSameArray(failures, label + " unlockFlags", expected.unlockFlags, actual.unlockFlags);
            ExpectSameArray(failures, label + " weaponIds", expected.weaponIds, actual.weaponIds);
        }

        static void ExpectSameArray(List<string> failures, string label, string[] expected, string[] actual)
        {
            if (expected == null || actual == null || expected.Length != actual.Length)
            {
                failures.Add(label + " length.");
                return;
            }

            for (int i = 0; i < expected.Length; i++)
            {
                if (expected[i] != actual[i])
                    failures.Add(label + " value " + i + ".");
            }
        }

        static void ExpectEmpty(List<string> failures, string label, string value)
        {
            if (!string.IsNullOrEmpty(value))
                failures.Add(label + " should be empty.");
        }

        static void ExpectEmpty(List<string> failures, string label, string[] value)
        {
            if (value == null || value.Length != 0)
                failures.Add(label + " should be an empty list.");
        }

        static void ExpectPresent(List<string> failures, string json, string field)
        {
            if (json == null || json.IndexOf("\"" + field + "\"", System.StringComparison.Ordinal) < 0)
                failures.Add("the file should keep the field " + field + ".");
        }
    }
}
#endif
