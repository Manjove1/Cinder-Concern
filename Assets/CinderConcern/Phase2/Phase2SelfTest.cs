using System.Collections.Generic;
using System.IO;
using CinderConcern.Phase0;
using CinderConcern.Phase1;
using UnityEngine;

namespace CinderConcern.Phase2
{
    public static class Phase2SelfTest
    {
        public static void Report()
        {
#if UNITY_EDITOR
            List<string> failures = Run();
            for (int i = 0; i < failures.Count; i++)
                Debug.LogError("Phase 2 self-test: " + failures[i]);
            if (failures.Count == 0)
                Debug.Log("Phase 2 self-test passed.");
#endif
        }

        public static List<string> Run()
        {
            string previous = RunSave.PathOverride;
            var failures = new List<string>();
            try
            {
                CheckMap(failures);
                CheckAlert(failures);
                CheckBaseline(failures);
                CheckModifiers(failures);
                CheckStorm(failures);
                CheckSave(failures);
                CheckHeat(failures);
                CheckSpawnSlots(failures);
                CheckArenas(failures);
            }
            finally
            {
                RunSave.PathOverride = previous;
            }

            return failures;
        }

        static void CheckMap(List<string> failures)
        {
            SectorMap first = SectorMapGenerator.Build(1, Phase2Tuning.SeedFor(1));
            try
            {
                if (first.Nodes == null || first.Nodes.Length != 6)
                    failures.Add("sector 1 should have 6 nodes.");
                if (first.Entry == null || first.Entry.NodeType != NodeType.Combat)
                    failures.Add("sector 1 should enter on a combat node.");
                if (first.Entry == null || first.Entry.Exits == null || first.Entry.Exits.Length != SectorMapGenerator.BranchCount)
                    failures.Add("sector 1 entry should offer " + SectorMapGenerator.BranchCount + " branches.");
                if (first.Entry != null && first.Entry.ArenaId != ArenaGenerator.GeneratedId)
                    failures.Add("ordinary combat nodes should reference a generated arena.");
                if (first.Entry != null && first.Entry.Entry.LocalPosition.z > -1f)
                    failures.Add("the entry connector should respawn the mech at the south edge.");

                NodeData[] branch = first.Next(first.Entry);
                if (branch.Length != 2)
                    failures.Add("the entry choice should resolve to two nodes.");
                else
                {
                    if (branch[0].NodeType == branch[1].NodeType)
                        failures.Add("the two branches should be different node types.");
                    if (branch[0].NodeType != NodeType.Event || branch[1].NodeType != NodeType.FactionOutpost)
                        failures.Add("sector 1 branches should be an event and a faction outpost.");

                    NodeData[] afterEvent = first.Next(branch[0]);
                    NodeData[] afterOutpost = first.Next(branch[1]);
                    if (afterEvent.Length != 1 || afterEvent[0].NodeType != NodeType.Hazard)
                        failures.Add("the event path should reach a hazard.");
                    else if (afterEvent[0].HazardModifier != SectorModifierId.MagneticStorm)
                        failures.Add("sector 1 hazard should be Magnetic Storm.");

                    if (afterEvent.Length == 1 && afterOutpost.Length == 1)
                    {
                        NodeData[] fromHazard = first.Next(afterEvent[0]);
                        if (fromHazard.Length != 1 || fromHazard[0] != afterOutpost[0] || fromHazard[0].NodeType != NodeType.Combat)
                            failures.Add("both branches should merge into the same combat node.");
                        else
                        {
                            NodeData[] gate = first.Next(fromHazard[0]);
                            if (gate.Length != 1 || gate[0].NodeType != NodeType.SectorEnd || first.Next(gate[0]).Length != 0)
                                failures.Add("the merge should lead to a sector-end node with no further exit.");
                        }
                    }
                }

                if (!ReachesAll(first))
                    failures.Add("every sector 1 node should be reachable from the entry.");
                if (HasCycle(first))
                    failures.Add("the sector graph should not cycle.");
                if (ChoicePoints(first) != 1)
                    failures.Add("a sector should have one choice point.");
            }
            finally
            {
                first.DestroyAssets(true);
            }

            SectorMap later = SectorMapGenerator.Build(2, Phase2Tuning.SeedFor(2));
            try
            {
                NodeData[] branch = later.Next(later.Entry);
                if (later.Entry == null || later.Entry.Exits == null || later.Entry.Exits.Length != SectorMapGenerator.BranchCount)
                    failures.Add("later sectors should keep the fixed branch count.");
                if (branch.Length == 2 && branch[0].NodeType == branch[1].NodeType)
                    failures.Add("a shuffled sector should still offer two different branches.");
                if (!ReachesAll(later) || HasCycle(later) || ChoicePoints(later) != 1)
                    failures.Add("a shuffled sector should stay a single reachable choice.");
                NodeData end = later.Find("s2-end");
                if (end == null || end.NodeType != NodeType.SectorEnd)
                    failures.Add("sector 2 should still end on a sector-end node.");
            }
            finally
            {
                later.DestroyAssets(true);
            }
        }

        static void CheckAlert(List<string> failures)
        {
            SpawnBill baseline = SectorRules.Bill(0, 1f, 1f);
            ExpectBill(failures, "baseline", baseline, 8, 1, 1);

            SpawnBill step1 = SectorRules.Bill(1, 1f, 1f);
            ExpectBill(failures, "alert 1", step1, 9, 1, 1);

            SpawnBill step2 = SectorRules.Bill(2, 1f, 1f);
            ExpectBill(failures, "alert 2", step2, 11, 1, 1);

            if (SectorRules.AlertSteps(2, false) != 1 || SectorRules.AlertSteps(2, true) != 0)
                failures.Add("relay recovered should hold alert at 2 clears and let it step at 3.");
            if (SectorRules.AlertSteps(3, true) != 1)
                failures.Add("relay recovered should step after 3 clears.");

            SpawnBill air = SectorRules.Bill(0, Phase2Tuning.AirSuperiorityRangedWeight, 1f);
            if (air.Ranged >= baseline.Ranged)
                failures.Add("local air superiority should lower the ranged count. Got " + air.Ranged + ".");

            SpawnBill contested = SectorRules.Bill(0, 1f, Phase2Tuning.ContestedCountScale);
            if (contested.Total <= baseline.Total)
                failures.Add("contested airspace should raise the enemy count.");

            for (int step = 0; step <= 8; step++)
            {
                SpawnBill bill = SectorRules.Bill(step, 1f, 1f);
                if (bill.Total != HalfUp(Phase2Tuning.BaseCount * (1f + Phase2Tuning.AlertCountStep * step)))
                    failures.Add("alert " + step + " total drifted from the count step.");
                if (bill.Rushers < bill.Ranged || bill.Rushers < bill.Grabbers || Mathf.Abs(bill.Ranged - bill.Grabbers) > 1)
                    failures.Add("alert " + step + " broke the 8:1:1 mix (" + bill.Rushers + "/" + bill.Ranged + "/" + bill.Grabbers + ").");
            }
        }

        static void CheckBaseline(List<string> failures)
        {
            ExpectNear(failures, "sector 1", SectorRules.StatMultiplier(1), 1f, 0.0001f);
            ExpectNear(failures, "sector 2", SectorRules.StatMultiplier(2), 1.13f, 0.001f);
            ExpectNear(failures, "sector 3", SectorRules.StatMultiplier(3), 1.28f, 0.01f);
            ExpectNear(failures, "sector 4", SectorRules.StatMultiplier(4), 1.44f, 0.01f);
            ExpectNear(failures, "sector 5", SectorRules.StatMultiplier(5), 1.63f, 0.01f);

            float previous = 1f;
            for (int sector = 2; sector <= 5; sector++)
            {
                float next = SectorRules.StatMultiplier(sector);
                ExpectNear(failures, "compound S" + sector, next, previous * Phase2Tuning.SectorCompound, 0.001f);
                previous = next;
            }
        }

        static void CheckModifiers(List<string> failures)
        {
            IReadOnlyList<SectorModifierData> catalog = SectorModifierCatalog.All;
            if (catalog.Count != 10)
                failures.Add("the launch list should contain 10 modifiers.");

            int positive = 0;
            int negative = 0;
            var seen = new HashSet<SectorModifierId>();
            for (int i = 0; i < catalog.Count; i++)
            {
                SectorModifierData data = catalog[i];
                if (data == null || string.IsNullOrEmpty(data.DisplayName) || string.IsNullOrEmpty(data.EffectLine))
                {
                    failures.Add("a modifier is missing its label.");
                    continue;
                }

                seen.Add(data.ModifierId);
                if (data.Polarity == ModifierPolarity.Positive)
                    positive++;
                else
                    negative++;

                var one = new List<SectorModifierId> { data.ModifierId };
                if (Same(SectorEffects.Resolve(one), SectorEffect.Identity))
                    failures.Add(data.DisplayName + " has no effect.");
            }

            if (positive != 5 || negative != 5)
                failures.Add("the launch list should be 5 positive and 5 negative.");

            SectorModifierId[] ids = (SectorModifierId[])System.Enum.GetValues(typeof(SectorModifierId));
            for (int i = 0; i < ids.Length; i++)
            {
                if (ids[i] != SectorModifierId.None && !seen.Contains(ids[i]))
                    failures.Add(ids[i] + " is missing from the catalog.");
            }

            var stacked = new List<SectorModifierId>
            {
                SectorModifierId.SalvageWindfall,
                SectorModifierId.SalvageBlackout,
            };
            ExpectNear(failures, "salvage stack", SectorEffects.Resolve(stacked).SalvageDrop, 0.75f, 0.001f);
            int before = stacked.Count;
            if (SectorRules.TryAdd(stacked, SectorModifierId.SalvageWindfall) || stacked.Count != before)
                failures.Add("a duplicate modifier should be rejected.");

            int sector = 2;
            int cleared = 4;
            SectorRules.JumpSector(stacked, ref sector, ref cleared);
            if (stacked.Count != 0 || sector != 3 || cleared != 0)
                failures.Add("a sector jump should clear modifiers and the alert count.");
            if (!Same(SectorEffects.Resolve(stacked), SectorEffect.Identity))
                failures.Add("a cleared stack should resolve to identity.");
        }

        static void CheckStorm(List<string> failures)
        {
            var tuning = new ChassisTuning
            {
                LegTurnRate = 90f,
                CorrectiveStrength = 0.85f,
                LateralThrust = 15f,
                AirControlStrength = 0.35f,
                TorsoTurnRate = 140f,
                FuelDuration = 3f,
                VerticalThrust = 24f,
            };

            ChassisTuning untouched = MechController.ApplyFeel(tuning, default);
            ExpectNear(failures, "default feel leg", untouched.LegTurnRate, tuning.LegTurnRate, 0.001f);
            ExpectNear(failures, "default feel thrust", untouched.LateralThrust, tuning.LateralThrust, 0.001f);

            SectorEffect storm = SectorEffects.Resolve(new[] { SectorModifierId.MagneticStorm });
            if (storm.LegTurn >= 1f || storm.Corrective >= 1f || storm.LateralThrust >= 1f || storm.AirControl >= 1f)
                failures.Add("magnetic storm should reduce leg turn, corrective strength, lateral thrust, and air control.");
            if (storm.FireRate != 1f || storm.HeatGeneration != 1f || storm.OverdriveDuration != 1f)
                failures.Add("magnetic storm should leave fire rate, heat, and overdrive alone.");

            ChassisTuning felt = MechController.ApplyFeel(tuning, new ChassisFeelScale
            {
                LegTurnRate = storm.LegTurn,
                CorrectiveStrength = storm.Corrective,
                LateralThrust = storm.LateralThrust,
                AirControlStrength = storm.AirControl,
            });
            ExpectNear(failures, "storm leg", felt.LegTurnRate, 90f * Phase2Tuning.StormLegTurn, 0.001f);
            ExpectNear(failures, "storm corrective", felt.CorrectiveStrength, 0.85f * Phase2Tuning.StormCorrective, 0.001f);
            ExpectNear(failures, "storm lateral", felt.LateralThrust, 15f * Phase2Tuning.StormLateral, 0.001f);
            ExpectNear(failures, "storm air", felt.AirControlStrength, 0.35f * Phase2Tuning.StormAirControl, 0.001f);
            ExpectNear(failures, "storm torso", felt.TorsoTurnRate, tuning.TorsoTurnRate, 0.001f);
            ExpectNear(failures, "storm fuel", felt.FuelDuration, tuning.FuelDuration, 0.001f);
            ExpectNear(failures, "storm vertical", felt.VerticalThrust, tuning.VerticalThrust, 0.001f);

            SectorEffect surplus = SectorEffects.Resolve(new[] { SectorModifierId.OverdriveSurplus });
            ExpectNear(failures, "surplus duration", surplus.OverdriveDuration, Phase2Tuning.OverdriveDurationScale, 0.001f);
            ExpectNear(failures, "surplus cooldown", surplus.OverdriveCooldown, Phase2Tuning.OverdriveCooldownScale, 0.001f);
            ExpectNear(failures, "surplus leg", surplus.LegTurn, 1f, 0.001f);
        }

        static void CheckSave(List<string> failures)
        {
            string path = Path.Combine(Path.GetTempPath(), "cinder-phase2-selftest.json");
            RunSave.PathOverride = path;
            try
            {
                RunSave.Delete();
                if (RunSave.Read() != null)
                    failures.Add("a missing save should read as empty.");

                var written = new RunSaveData
                {
                    Version = RunSave.Version,
                    Sector = 2,
                    Seed = 42,
                    NodesCleared = 3,
                    AwaitingJump = 0,
                    OfferedNodeIds = new[] { "s2-left", "s2-right" },
                    ModifierIds = new[] { (int)SectorModifierId.MagneticStorm },
                    PlayerHp = 64f,
                    Heat = 22f,
                    Overheated = 0,
                    ChassisId = "Driftwork",
                    RoomSalt = 99,
                };
                RunSave.Write(written);
                RunSave.Write(written);
                RunSaveData loaded = RunSave.Read();
                if (loaded == null)
                    failures.Add("the single slot should read back.");
                else
                {
                    if (loaded.Sector != 2 || loaded.NodesCleared != 3 || loaded.AwaitingJump != 0)
                        failures.Add("the save should keep the sector and the pending choice.");
                    if (loaded.OfferedNodeIds == null || loaded.OfferedNodeIds.Length != 2 || loaded.OfferedNodeIds[0] != "s2-left")
                        failures.Add("the save should resume on the offered nodes.");
                    if (loaded.ModifierIds == null || loaded.ModifierIds.Length != 1 || loaded.ModifierIds[0] != (int)SectorModifierId.MagneticStorm)
                        failures.Add("the save should keep active modifiers.");
                    ExpectNear(failures, "saved hp", loaded.PlayerHp, 64f, 0.01f);
                    if (loaded.RoomSalt != 99)
                        failures.Add("the save should keep the room salt.");
                }

                if (File.Exists(path + ".tmp"))
                    failures.Add("the save temp file should not remain.");

                RunSave.Delete();
                if (File.Exists(path) || RunSave.Read() != null)
                    failures.Add("deleting the slot should remove the resume.");
            }
            finally
            {
                RunSave.Delete();
            }
        }

        static void CheckHeat(List<string> failures)
        {
            var host = new GameObject("~phase2-heat-test");
            try
            {
                HeatSystem heat = host.AddComponent<HeatSystem>();
                heat.GenerationScale = Phase2Tuning.HeatGeneration;
                if (!heat.TrySpend(CombatTuning.BallisticHeat))
                    failures.Add("a scaled spend should still succeed below the lock.");
                heat.Advance(1f);
                ExpectNear(failures, "heat interference", heat.Heat, CombatTuning.BallisticHeat * Phase2Tuning.HeatGeneration, 0.01f);

                heat.GenerationScale = 1f;
                heat.Load(80f, false);
                heat.Advance(0f);
                ExpectNear(failures, "loaded heat", heat.Heat, 80f, 0.01f);
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        static void CheckSpawnSlots(List<string> failures)
        {
            var playerHost = new GameObject("~phase2-slot-player");
            GameObject full = null;
            GameObject small = null;
            try
            {
                MechHealth player = playerHost.AddComponent<MechHealth>();
                player.Initialize(100f);

                int down = 0;
                var sixteen = new SpawnBill { Rushers = 13, Ranged = 2, Grabbers = 1 };
                full = Phase2Encounter.SpawnCombat(player, sixteen, 1f, 1f, 1f, _ => down++);
                EnemyMechController[] packed = full.GetComponentsInChildren<EnemyMechController>();
                if (packed.Length != 16)
                    failures.Add("a 16-enemy bill should spawn 16 enemies.");

                const float wallInner = 29.5f;
                for (int i = 0; i < packed.Length; i++)
                {
                    Vector3 at = packed[i].transform.position;
                    if (Mathf.Abs(at.x) > 29f || Mathf.Abs(at.z) > 29f)
                        failures.Add("spawn " + i + " is outside ±29 at " + at + ".");

                    CharacterController body = packed[i].GetComponent<CharacterController>();
                    float radius = body != null ? body.radius : 0.75f;
                    if (Mathf.Abs(at.x) + radius >= wallInner || at.z + radius >= wallInner)
                        failures.Add("spawn " + i + " collider reaches a wall at " + at + " radius " + radius + ".");
                }

                if (packed.Length == 16)
                {
                    Vector3 last = packed[15].transform.position;
                    ExpectNear(failures, "last enemy x", last.x, -16f, 0.01f);
                    ExpectNear(failures, "last enemy z", last.z, 28.5f, 0.01f);
                    if (last.z >= wallInner)
                        failures.Add("the last enemy is still behind the north wall.");

                    for (int i = 0; i < packed.Length; i++)
                        packed[i].Health.ApplyDamage(packed[i].Health.MaxHp);
                    if (down != 16)
                        failures.Add("clearing a 16-enemy bill should drop alive to 0, got " + (16 - down) + " left.");
                }

                var fourteen = new SpawnBill { Rushers = 12, Ranged = 1, Grabbers = 1 };
                small = Phase2Encounter.SpawnCombat(player, fourteen, 1f, 1f, 1f, null);
                EnemyMechController[] formed = small.GetComponentsInChildren<EnemyMechController>();
                if (formed.Length != 14)
                    failures.Add("a 14-enemy bill should spawn 14 enemies.");
                int count = Mathf.Min(14, formed.Length);
                for (int i = 0; i < count; i++)
                {
                    int col = i % 5;
                    int row = i / 5;
                    float x = Mathf.Lerp(-16f, 16f, col / 4f);
                    float z = 10f + row * 7f;
                    Vector3 at = formed[i].transform.position;
                    ExpectNear(failures, "bill<=14 slot " + i + " x", at.x, x, 0.01f);
                    ExpectNear(failures, "bill<=14 slot " + i + " z", at.z, z, 0.01f);
                    ExpectNear(failures, "bill<=14 slot " + i + " y", at.y, 0.1f, 0.01f);
                }
            }
            finally
            {
                if (full != null)
                    Object.DestroyImmediate(full);
                if (small != null)
                    Object.DestroyImmediate(small);
                Object.DestroyImmediate(playerHost);
            }
        }

        static void CheckArenas(List<string> failures)
        {
            SectorMap map = SectorMapGenerator.Build(1, Phase2Tuning.SeedFor(1));
            try
            {
                if (map.Nodes[0].ArenaId != ArenaGenerator.GeneratedId || map.Nodes[4].ArenaId != ArenaGenerator.GeneratedId)
                    failures.Add("both ordinary combat nodes should use a generated arena.");
                if (map.Nodes[1].ArenaId != ArenaGenerator.AuthoredId || map.Nodes[1].NodeType != NodeType.Event)
                    failures.Add("the event node should keep the authored arena.");
                if (map.Nodes[2].ArenaId != ArenaGenerator.AuthoredId || map.Nodes[2].NodeType != NodeType.Hazard)
                    failures.Add("the hazard node should keep the authored arena.");
                if (map.Nodes[3].ArenaId != ArenaGenerator.AuthoredId || map.Nodes[3].NodeType != NodeType.FactionOutpost)
                    failures.Add("the outpost node should keep the authored arena.");
                if (map.Nodes[5].ArenaId != ArenaGenerator.AuthoredId || map.Nodes[5].NodeType != NodeType.SectorEnd)
                    failures.Add("the sector gate should keep the authored arena.");
            }
            finally
            {
                map.DestroyAssets(true);
            }

            var entry = new Vector3(0f, 0.1f, -10f);
            var anchors = new[] { new Vector3(0f, 0f, 12f) };
            ArenaThemeData compact = ArenaThemeCatalog.CompactIndustrial;
            ArenaThemeData dominion = ArenaThemeCatalog.DominionAgile;
            if (compact.DisplayName != "Compact industrial" || dominion.DisplayName != "Dominion agile")
                failures.Add("the two themes should be Compact industrial and Dominion agile.");

            if (ArenaGenerator.Build(NodeType.Event, ArenaGenerator.AuthoredId, compact, null, 2, 3, entry, anchors) != null)
                failures.Add("event nodes should keep an authored arena.");
            if (ArenaGenerator.Build(NodeType.FactionOutpost, ArenaGenerator.AuthoredId, compact, null, 2, 3, entry, anchors) != null)
                failures.Add("outpost nodes should keep an authored arena.");
            if (ArenaGenerator.Build(NodeType.Hazard, ArenaGenerator.AuthoredId, compact, null, 2, 3, entry, anchors) != null)
                failures.Add("hazard nodes should keep an authored arena.");
            if (ArenaGenerator.Build(NodeType.SectorEnd, ArenaGenerator.AuthoredId, compact, null, 2, 3, entry, anchors) != null)
                failures.Add("sector-end nodes should keep an authored arena.");
            if (ArenaGenerator.Build(NodeType.Combat, ArenaGenerator.CommanderId, compact, null, 2, 3, entry, anchors) != null)
                failures.Add("commander rooms stay hand-built.");
            if (ArenaGenerator.Build(NodeType.Combat, ArenaGenerator.RivalId, dominion, null, 2, 3, entry, anchors) != null)
                failures.Add("rival rooms stay hand-built.");

            var storm = new List<SectorModifierId> { SectorModifierId.MagneticStorm };
            ArenaRoom calm = ArenaGenerator.Build(NodeType.Combat, ArenaGenerator.GeneratedId, compact, null, 1, 11, entry, anchors);
            ArenaRoom stormed = ArenaGenerator.Build(NodeType.Combat, ArenaGenerator.GeneratedId, dominion, storm, 1, 11, entry, anchors);
            if (calm == null || stormed == null)
                failures.Add("a combat node should emit a room.");
            else if (!SameRoom(calm, stormed))
                failures.Add("a theme swap or magnetic storm should not move the floor plan.");

            ArenaRoom again = ArenaGenerator.Build(NodeType.Combat, ArenaGenerator.GeneratedId, compact, storm, 1, 11, entry, anchors);
            if (calm != null && again != null && !SameRoom(calm, again))
                failures.Add("the same seed should reproduce the same room.");

            int saltA = ArenaGenerator.SeedFor(1, "s1-entry");
            int saltB = ArenaGenerator.SeedFor(2, "s1-entry");
            int sameNode = ArenaGenerator.SeedFor(1, "s1-entry");
            int otherNode = ArenaGenerator.SeedFor(1, "s1-merge");
            if (saltA == saltB || saltA != sameNode || saltA == otherNode)
                failures.Add("the room seed should follow the run and the node.");

            ArenaRoom runA = ArenaGenerator.Build(NodeType.Combat, ArenaGenerator.GeneratedId, compact, null, 0, saltA, entry, anchors);
            ArenaRoom runB = ArenaGenerator.Build(NodeType.Combat, ArenaGenerator.GeneratedId, compact, null, 0, saltB, entry, anchors);
            if (runA != null && runB != null && SameRoom(runA, runB))
                failures.Add("a new run should produce a different ordinary combat room.");

            ArenaRoom low = ArenaGenerator.Build(NodeType.Combat, ArenaGenerator.GeneratedId, compact, null, 0, 7, entry, anchors);
            ArenaRoom high = ArenaGenerator.Build(NodeType.Combat, ArenaGenerator.GeneratedId, compact, storm, 4, 7, entry, anchors);
            if (low == null || high == null)
                failures.Add("alert should still emit a room.");
            else
            {
                if (!SameFloor(low, high))
                    failures.Add("higher alert should not grow the floor.");
                if (high.CoverBreaks <= low.CoverBreaks)
                    failures.Add("higher alert should add cover breaks.");
                if (SpawnCount(high, false) <= SpawnCount(low, false))
                    failures.Add("higher alert should add spawn volume.");
                if (CountKind(high, VolumeKind.Crate) < ArenaGenerator.MinCover)
                    failures.Add("cover should stay at or above the minimum.");
            }

            var seen = new bool[4];
            int ledges = 0;
            for (int seed = 1; seed <= 40; seed++)
            {
                ArenaRoom room = ArenaGenerator.Build(NodeType.Combat, ArenaGenerator.GeneratedId, compact, storm, seed % 5, seed, entry, anchors);
                if (room == null)
                {
                    failures.Add("seed " + seed + " did not emit a room.");
                    continue;
                }

                seen[(int)room.Grammar] = true;
                if (room.HasLedge)
                    ledges++;
                if (room.RequiresJump)
                    failures.Add("seed " + seed + " requires jump jets.");
                if (room.Repaired)
                    failures.Add("seed " + seed + " " + room.Grammar + " failed: " + room.RepairReason);
                else if (!ArenaGenerator.Validate(room, out string reason))
                    failures.Add("seed " + seed + " " + reason);
                if (!HasKind(room, VolumeKind.KillPlane) || !HasRole(room, SpawnRole.Entry))
                    failures.Add("seed " + seed + " is missing a kill plane or the entry spawn.");
            }

            for (int i = 0; i < seen.Length; i++)
            {
                if (!seen[i])
                    failures.Add("grammar " + (RoomGrammar)i + " was never generated.");
            }

            if (ledges == 0)
                failures.Add("a gantry room should include one ledge.");

            if (calm != null)
                CheckBuiltRoom(failures, calm, compact, dominion, entry);
        }

        static void CheckBuiltRoom(List<string> failures, ArenaRoom room, ArenaThemeData compact, ArenaThemeData dominion, Vector3 entry)
        {
            GameObject arena = ArenaBuilder.Build(room, compact);
            GameObject hazard = Greybox.Cube("HazardProp", Vector3.zero, new Vector3(0.4f, 0.4f, 0.4f), Color.red);
            var dressed = ScriptableObject.CreateInstance<ArenaThemeData>();
            dressed.HazardPrefab = hazard;
            dressed.Floor = dominion.Floor;
            dressed.Wall = dominion.Wall;
            dressed.Pillar = dominion.Pillar;
            dressed.Crate = dominion.Crate;
            dressed.Gantry = dominion.Gantry;
            var playerHost = new GameObject("~phase2-arena-player");
            GameObject encounter = null;
            try
            {
                Transform combat = arena.transform.Find("Combat");
                Transform dressing = arena.transform.Find("Dressing");
                if (combat == null || dressing == null)
                {
                    failures.Add("a room should keep combat and dressing meshes separate.");
                    return;
                }

                int combatColliders = combat.GetComponentsInChildren<Collider>().Length;
                string before = Snapshot(combat);
                ArenaBuilder.ApplyTheme(arena, room, dominion);
                if (Snapshot(combat) != before)
                    failures.Add("a theme swap should not move colliders.");

                Renderer wall = FindRenderer(dressing, "Wall");
                if (wall == null || !NearColor(wall, dominion.Wall.Color))
                    failures.Add("Dominion dressing should read on the walls.");
                ArenaBuilder.ApplyTheme(arena, room, dressed);
                if (Snapshot(combat) != before || combat.GetComponentsInChildren<Collider>().Length != combatColliders)
                    failures.Add("hazard dressing should not add or move colliders.");
                if (dressing.Find("HazardDressing") == null)
                    failures.Add("the theme hazard prefab should sit on the dressing mesh.");
                if (dressing.GetComponentsInChildren<Collider>().Length != 0)
                    failures.Add("dressing should not keep colliders.");

                MechHealth player = playerHost.AddComponent<MechHealth>();
                player.Initialize(100f);
                int down = 0;
                var bill = new SpawnBill { Rushers = 13, Ranged = 2, Grabbers = 1 };
                encounter = Phase2Encounter.SpawnCombat(player, bill, 1f, 1f, 1f, _ => down++, room);
                if (encounter.GetComponentsInChildren<Transform>().Length > 0 && encounter.transform.Find("Cover") != null)
                    failures.Add("a generated room should not add a second set of cover.");
                EnemyMechController[] enemies = encounter.GetComponentsInChildren<EnemyMechController>();
                if (enemies.Length != 16)
                    failures.Add("the combat bootstrap should spawn the bill in the generated room.");
                for (int i = 0; i < enemies.Length; i++)
                {
                    Vector3 at = enemies[i].transform.position;
                    if (Mathf.Abs(at.x - entry.x) < 0.2f && Mathf.Abs(at.z - entry.z) < 0.2f)
                        failures.Add("an enemy spawned on the entry connector.");
                    if (ArenaGenerator.OverlapsSolid(room, at, 0.75f))
                        failures.Add("an enemy spawned inside geometry at " + at + ".");
                }

                for (int i = 0; i < enemies.Length; i++)
                    enemies[i].Health.ApplyDamage(enemies[i].Health.MaxHp);
                if (down != enemies.Length)
                    failures.Add("clearing the generated room should drop alive to 0.");
            }
            finally
            {
                if (encounter != null)
                    Object.DestroyImmediate(encounter);
                Object.DestroyImmediate(playerHost);
                Object.DestroyImmediate(arena);
                Object.DestroyImmediate(hazard);
                Object.DestroyImmediate(dressed);
            }
        }

        static string Snapshot(Transform combat)
        {
            var text = new System.Text.StringBuilder();
            for (int i = 0; i < combat.childCount; i++)
            {
                Transform child = combat.GetChild(i);
                Vector3 p = child.localPosition;
                Vector3 s = child.localScale;
                text.Append(child.name).Append('|');
                text.Append(p.x.ToString("0.###")).Append(',');
                text.Append(p.y.ToString("0.###")).Append(',');
                text.Append(p.z.ToString("0.###")).Append('|');
                text.Append(s.x.ToString("0.###")).Append(',');
                text.Append(s.y.ToString("0.###")).Append(',');
                text.Append(s.z.ToString("0.###")).Append(';');
            }

            return text.ToString();
        }

        static Renderer FindRenderer(Transform root, string name)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>();
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i].name == name)
                    return renderers[i];
            }

            return null;
        }

        static bool NearColor(Renderer renderer, Color expected)
        {
            if (renderer == null)
                return false;
            Color color = renderer.sharedMaterial != null ? renderer.sharedMaterial.color : renderer.material.color;
            return Mathf.Abs(color.r - expected.r) < 0.02f
                && Mathf.Abs(color.g - expected.g) < 0.02f
                && Mathf.Abs(color.b - expected.b) < 0.02f;
        }

        static bool SameRoom(ArenaRoom a, ArenaRoom b)
        {
            if (a.Grammar != b.Grammar || a.CoverBreaks != b.CoverBreaks || a.Volumes.Length != b.Volumes.Length)
                return false;
            for (int i = 0; i < a.Volumes.Length; i++)
            {
                ArenaVolume left = a.Volumes[i];
                ArenaVolume right = b.Volumes[i];
                if (left.Kind != right.Kind || left.Role != right.Role)
                    return false;
                if ((left.Position - right.Position).sqrMagnitude > 0.0001f)
                    return false;
                if ((left.Size - right.Size).sqrMagnitude > 0.0001f)
                    return false;
            }

            return true;
        }

        static bool SameFloor(ArenaRoom a, ArenaRoom b)
        {
            if (!TryVolume(a, VolumeKind.Floor, out ArenaVolume left) || !TryVolume(b, VolumeKind.Floor, out ArenaVolume right))
                return false;
            return (left.Position - right.Position).sqrMagnitude < 0.0001f
                && (left.Size - right.Size).sqrMagnitude < 0.0001f;
        }

        static bool TryVolume(ArenaRoom room, VolumeKind kind, out ArenaVolume volume)
        {
            for (int i = 0; i < room.Volumes.Length; i++)
            {
                if (room.Volumes[i].Kind == kind)
                {
                    volume = room.Volumes[i];
                    return true;
                }
            }

            volume = default;
            return false;
        }

        static int SpawnCount(ArenaRoom room, bool includeEntry)
        {
            int count = 0;
            for (int i = 0; i < room.Volumes.Length; i++)
            {
                ArenaVolume volume = room.Volumes[i];
                if (volume.Kind != VolumeKind.Spawn)
                    continue;
                if (!includeEntry && (volume.Role == SpawnRole.Entry || volume.Role == SpawnRole.Connector))
                    continue;
                count++;
            }

            return count;
        }

        static int CountKind(ArenaRoom room, VolumeKind kind)
        {
            int count = 0;
            for (int i = 0; i < room.Volumes.Length; i++)
            {
                if (room.Volumes[i].Kind == kind)
                    count++;
            }

            return count;
        }

        static bool HasKind(ArenaRoom room, VolumeKind kind)
        {
            return CountKind(room, kind) > 0;
        }

        static bool HasRole(ArenaRoom room, SpawnRole role)
        {
            for (int i = 0; i < room.Volumes.Length; i++)
            {
                if (room.Volumes[i].Kind == VolumeKind.Spawn && room.Volumes[i].Role == role)
                    return true;
            }

            return false;
        }

        static int ChoicePoints(SectorMap map)
        {
            int count = 0;
            for (int i = 0; i < map.Nodes.Length; i++)
            {
                if (map.Nodes[i] != null && map.Nodes[i].Exits != null && map.Nodes[i].Exits.Length >= 2)
                    count++;
            }

            return count;
        }

        static bool ReachesAll(SectorMap map)
        {
            var seen = new HashSet<NodeData>();
            var stack = new Stack<NodeData>();
            stack.Push(map.Entry);
            while (stack.Count > 0)
            {
                NodeData node = stack.Pop();
                if (node == null || !seen.Add(node))
                    continue;

                NodeData[] next = map.Next(node);
                for (int i = 0; i < next.Length; i++)
                    stack.Push(next[i]);
            }

            return map.Nodes != null && seen.Count == map.Nodes.Length;
        }

        static bool HasCycle(SectorMap map)
        {
            var color = new Dictionary<NodeData, int>();
            return map.Entry != null && Walk(map.Entry, map, color);
        }

        static bool Walk(NodeData node, SectorMap map, Dictionary<NodeData, int> color)
        {
            color[node] = 1;
            NodeData[] next = map.Next(node);
            for (int i = 0; i < next.Length; i++)
            {
                NodeData child = next[i];
                if (child == null)
                    continue;
                if (!color.TryGetValue(child, out int state))
                {
                    if (Walk(child, map, color))
                        return true;
                }
                else if (state == 1)
                    return true;
            }

            color[node] = 2;
            return false;
        }

        static bool Same(SectorEffect a, SectorEffect b)
        {
            return Mathf.Approximately(a.SalvageDrop, b.SalvageDrop)
                && a.RelayRecovered == b.RelayRecovered
                && Mathf.Approximately(a.RegenPerSecond, b.RegenPerSecond)
                && Mathf.Approximately(a.RangedWeight, b.RangedWeight)
                && Mathf.Approximately(a.OverdriveDuration, b.OverdriveDuration)
                && Mathf.Approximately(a.OverdriveCooldown, b.OverdriveCooldown)
                && Mathf.Approximately(a.CountScale, b.CountScale)
                && Mathf.Approximately(a.LegTurn, b.LegTurn)
                && Mathf.Approximately(a.Corrective, b.Corrective)
                && Mathf.Approximately(a.LateralThrust, b.LateralThrust)
                && Mathf.Approximately(a.AirControl, b.AirControl)
                && Mathf.Approximately(a.FireRate, b.FireRate)
                && Mathf.Approximately(a.AggressionDamage, b.AggressionDamage)
                && Mathf.Approximately(a.HeatGeneration, b.HeatGeneration);
        }

        static int HalfUp(float value)
        {
            return (int)Mathf.Floor(value + 0.5f);
        }

        static void ExpectBill(List<string> failures, string label, SpawnBill bill, int rushers, int ranged, int grabbers)
        {
            if (bill.Rushers != rushers || bill.Ranged != ranged || bill.Grabbers != grabbers)
                failures.Add(label + " expected " + rushers + "/" + ranged + "/" + grabbers + " and got " + bill.Rushers + "/" + bill.Ranged + "/" + bill.Grabbers + ".");
        }

        static void ExpectNear(List<string> failures, string label, float actual, float expected, float tolerance)
        {
            if (Mathf.Abs(actual - expected) > tolerance)
                failures.Add(label + " expected " + expected.ToString("0.###") + " and got " + actual.ToString("0.###") + ".");
        }
    }
}
