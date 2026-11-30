#if UNITY_EDITOR
using System.Collections.Generic;
using CinderConcern.Phase1;
using CinderConcern.Save;
using UnityEngine;

namespace CinderConcern.Phase2
{
    /// <summary>
    /// Editor assembly only. This file lives under Phase2/Editor, so a player build does not compile or run it.
    /// </summary>
    public static class EventSelfTest
    {
        public static void Report()
        {
            List<string> failures = Run();
            for (int i = 0; i < failures.Count; i++)
                Debug.LogError("Event self-test: " + failures[i]);
            if (failures.Count == 0)
                Debug.Log("Event self-test passed.");
        }

        public static List<string> Run()
        {
            var failures = new List<string>();
            CheckAssets(failures);
            CheckSalvage(failures);
            CheckHeal(failures);
            CheckModifier(failures);
            CheckRefused(failures);
            CheckStable(failures);
            return failures;
        }

        static void CheckAssets(List<string> failures)
        {
            EventData[] found = Resources.LoadAll<EventData>("Events");
            if (found == null || found.Length != 3)
            {
                failures.Add("expected 3 event assets, found " + (found == null ? 0 : found.Length));
                return;
            }

            var ids = new HashSet<string>();
            int salvage = 0;
            int modifier = 0;
            int heal = 0;
            for (int i = 0; i < found.Length; i++)
            {
                EventData data = EventResolver.Load(found[i]);
                if (data == null)
                {
                    failures.Add("an event asset failed to load");
                    continue;
                }

                if (string.IsNullOrEmpty(data.id) || !ids.Add(data.id))
                    failures.Add("event id is missing or duplicated: " + data.id);
                if (string.IsNullOrEmpty(data.prompt))
                    failures.Add(data.id + " has an empty prompt");
                if (string.IsNullOrEmpty(data.choiceA.label) || string.IsNullOrEmpty(data.choiceB.label))
                    failures.Add(data.id + " needs two non-empty labels");
                if (!EventResolver.IsAllowed(data.choiceA.effect) || !EventResolver.IsAllowed(data.choiceB.effect))
                    failures.Add(data.id + " has an effect that is not allowed");

                if (data.choiceA.effect.type == EffectType.AddSalvage)
                    salvage++;
                else if (data.choiceA.effect.type == EffectType.ApplySectorModifier)
                    modifier++;
                else if (data.choiceA.effect.type == EffectType.HealFlat)
                    heal++;
            }

            if (salvage != 1 || modifier != 1 || heal != 1)
                failures.Add("the three assets must feature salvage, a sector modifier, and a flat heal");
        }

        static void CheckSalvage(List<string> failures)
        {
            EventData data = FindFeatured(EffectType.AddSalvage);
            if (data == null)
            {
                failures.Add("salvage event asset is missing");
                return;
            }

            int amount = data.choiceA.effect.amount;
            SaveData save = PopulatedSave();
            SaveData before = Copy(save);
            MechHealth health = MakeHealth(100f, 50f);
            var modifiers = new List<SectorModifierId> { SectorModifierId.RelayRecovered };
            try
            {
                var resolver = new EventResolver(save, health, modifiers);
                if (!resolver.Present(data) || resolver.Choose(2) || resolver.NodeComplete)
                    failures.Add("salvage event accepted a third choice");
                if (!resolver.Choose(0) || !resolver.NodeComplete)
                    failures.Add("salvage choice did not complete the node");
                if (save.salvage != before.salvage + amount)
                    failures.Add("salvage changed by " + (save.salvage - before.salvage) + ", expected " + amount);
                if (!SameExceptSalvage(before, save) || health.Hp != 50f || modifiers.Count != 1)
                    failures.Add("salvage effect changed a field other than salvage");
            }
            finally
            {
                Object.DestroyImmediate(health.gameObject);
            }
        }

        static void CheckHeal(List<string> failures)
        {
            EventData data = FindFeatured(EffectType.HealFlat);
            if (data == null)
            {
                failures.Add("heal event asset is missing");
                return;
            }

            int amount = data.choiceA.effect.amount;
            float openStart = amount < 100 ? 100f - amount : 1f;
            SaveData save = PopulatedSave();
            SaveData before = Copy(save);
            MechHealth open = MakeHealth(100f, openStart);
            MechHealth capped = MakeHealth(100f, 100f - 1f);
            var modifiers = new List<SectorModifierId> { SectorModifierId.RelayRecovered };
            try
            {
                var openResolver = new EventResolver(save, open, modifiers);
                if (!openResolver.Present(data) || !openResolver.Choose(0) || !openResolver.NodeComplete)
                    failures.Add("heal choice did not complete the node");
                if (!Mathf.Approximately(open.Hp, openStart + amount))
                    failures.Add("heal landed at " + open.Hp + ", expected " + (openStart + amount));

                int salvage = save.salvage;
                var cappedResolver = new EventResolver(save, capped, modifiers);
                if (!cappedResolver.Present(data) || !cappedResolver.Choose(0))
                    failures.Add("clamped heal did not apply");
                if (!Mathf.Approximately(capped.Hp, capped.MaxHp))
                    failures.Add("heal did not clamp to max");
                if (!SameExceptSalvage(before, save) || save.salvage != salvage || modifiers.Count != 1)
                    failures.Add("heal effect changed a field other than HP");
            }
            finally
            {
                Object.DestroyImmediate(open.gameObject);
                Object.DestroyImmediate(capped.gameObject);
            }
        }

        static void CheckModifier(List<string> failures)
        {
            EventData data = FindFeatured(EffectType.ApplySectorModifier);
            if (data == null)
            {
                failures.Add("modifier event asset is missing");
                return;
            }

            SectorModifierId id;
            if (!EventResolver.TryResolveModifier(data.choiceA.effect.modifierId, out id))
            {
                failures.Add("modifier event does not name an existing sector modifier");
                return;
            }

            SaveData save = PopulatedSave();
            SaveData before = Copy(save);
            MechHealth health = MakeHealth(100f, 50f);
            var modifiers = new List<SectorModifierId> { SectorModifierId.RelayRecovered };
            try
            {
                var resolver = new EventResolver(save, health, modifiers);
                if (!resolver.Present(data) || !resolver.Choose(0) || !resolver.NodeComplete)
                    failures.Add("modifier choice did not complete the node");
                if (modifiers.Count != 2 || !modifiers.Contains(id) || !modifiers.Contains(SectorModifierId.RelayRecovered))
                    failures.Add("modifier effect did not add only the named modifier");
                if (!SameSave(before, save) || health.Hp != 50f)
                    failures.Add("modifier effect changed a field other than the sector modifier list");

                int sector = 4;
                int cleared = 2;
                SectorRules.JumpSector(modifiers, ref sector, ref cleared);
                if (modifiers.Count != 0)
                    failures.Add("the modifier was not cleared on the sector jump");
            }
            finally
            {
                Object.DestroyImmediate(health.gameObject);
            }
        }

        static void CheckRefused(List<string> failures)
        {
            Refuse(failures, "unknown-effect", new EventEffect { type = (EffectType)99, amount = 5 });
            Refuse(failures, "empty-amount", new EventEffect { type = EffectType.AddSalvage, amount = 0 });
            Refuse(failures, "empty-modifier", new EventEffect
            {
                type = EffectType.ApplySectorModifier,
                modifierId = string.Empty,
            });
        }

        static void Refuse(List<string> failures, string id, EventEffect effect)
        {
            var logged = new List<string>();
            Application.LogCallback handler = (condition, stack, type) =>
            {
                if (type == LogType.Error || type == LogType.Exception)
                    logged.Add(condition);
            };
            var data = ScriptableObject.CreateInstance<EventData>();
            data.hideFlags = HideFlags.HideAndDontSave;
            data.id = id;
            data.prompt = "Refused.";
            data.choiceA = new EventChoice { label = "Bad", effect = effect };
            data.choiceB = new EventChoice
            {
                label = "Also",
                effect = new EventEffect { type = EffectType.HealFlat, amount = 1 },
            };

            Application.logMessageReceived += handler;
            try
            {
                if (EventResolver.Load(data) != null)
                    failures.Add(id + " was accepted");
                bool mentioned = false;
                for (int i = 0; i < logged.Count; i++)
                {
                    if (logged[i] != null && logged[i].Contains(id))
                        mentioned = true;
                }

                if (!mentioned)
                    failures.Add(id + " was not logged");

                var resolver = new EventResolver(PopulatedSave(), null, new List<SectorModifierId>());
                if (resolver.Present(data) || resolver.NodeComplete || resolver.Choose(0))
                    failures.Add(id + " was presented");
            }
            finally
            {
                Application.logMessageReceived -= handler;
                Object.DestroyImmediate(data);
            }
        }

        static void CheckStable(List<string> failures)
        {
            EventData data = FindFeatured(EffectType.AddSalvage);
            if (data == null)
                return;

            SaveData firstSave = new SaveData();
            SaveData secondSave = new SaveData();
            var first = new EventResolver(firstSave, null, new List<SectorModifierId>());
            var second = new EventResolver(secondSave, null, new List<SectorModifierId>());
            if (!first.Present(data) || !second.Present(data))
            {
                failures.Add("the same event did not present twice");
                return;
            }

            if (first.Prompt != second.Prompt || first.LabelA != second.LabelA || first.LabelB != second.LabelB)
                failures.Add("the same event resolved to different text");
            if (!first.Choose(0) || !second.Choose(0) || firstSave.salvage != secondSave.salvage)
                failures.Add("the same choice did not apply the same way twice");
            if (first.Prompt != data.prompt || firstSave.salvage != data.choiceA.effect.amount)
                failures.Add("the resolver did not expose the asset prompt and salvage amount");
        }

        static EventData FindFeatured(EffectType type)
        {
            EventData[] found = Resources.LoadAll<EventData>("Events");
            if (found == null)
                return null;
            for (int i = 0; i < found.Length; i++)
            {
                EventData data = EventResolver.Load(found[i]);
                if (data != null && data.choiceA.effect.type == type)
                    return data;
            }

            return null;
        }

        static SaveData PopulatedSave()
        {
            return new SaveData
            {
                saveVersion = 1,
                currentSector = 3,
                currentNodeId = "s3-left",
                alertLevel = 2,
                activeModifierIds = new[] { "RelayRecovered" },
                salvage = 11,
                requisition = 4,
                compactReputation = 5,
                dominionReputation = 6,
                unlockFlags = new[] { "relay" },
                chassisId = "Anvil",
                weaponIds = new[] { "placeholder" },
            };
        }

        static SaveData Copy(SaveData source)
        {
            return new SaveData
            {
                saveVersion = source.saveVersion,
                currentSector = source.currentSector,
                currentNodeId = source.currentNodeId,
                alertLevel = source.alertLevel,
                activeModifierIds = source.activeModifierIds,
                salvage = source.salvage,
                requisition = source.requisition,
                compactReputation = source.compactReputation,
                dominionReputation = source.dominionReputation,
                unlockFlags = source.unlockFlags,
                chassisId = source.chassisId,
                weaponIds = source.weaponIds,
            };
        }

        static bool SameExceptSalvage(SaveData before, SaveData after)
        {
            int salvage = after.salvage;
            after.salvage = before.salvage;
            bool same = SameSave(before, after);
            after.salvage = salvage;
            return same;
        }

        static bool SameSave(SaveData before, SaveData after)
        {
            return before.saveVersion == after.saveVersion
                && before.currentSector == after.currentSector
                && before.currentNodeId == after.currentNodeId
                && before.alertLevel == after.alertLevel
                && SameStrings(before.activeModifierIds, after.activeModifierIds)
                && before.salvage == after.salvage
                && before.requisition == after.requisition
                && before.compactReputation == after.compactReputation
                && before.dominionReputation == after.dominionReputation
                && SameStrings(before.unlockFlags, after.unlockFlags)
                && before.chassisId == after.chassisId
                && SameStrings(before.weaponIds, after.weaponIds);
        }

        static bool SameStrings(string[] a, string[] b)
        {
            if (a == b)
                return true;
            if (a == null || b == null || a.Length != b.Length)
                return false;
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i])
                    return false;
            }

            return true;
        }

        static MechHealth MakeHealth(float max, float hp)
        {
            var host = new GameObject("event-selftest-health");
            host.hideFlags = HideFlags.HideAndDontSave;
            MechHealth health = host.AddComponent<MechHealth>();
            health.Initialize(max);
            health.SetHp(hp);
            return health;
        }
    }
}
#endif
