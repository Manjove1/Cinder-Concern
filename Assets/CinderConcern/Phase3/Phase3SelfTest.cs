using System.Collections.Generic;
using System.IO;
using CinderConcern.Phase0;
using CinderConcern.Phase1;
using CinderConcern.Phase2;
using CinderConcern.Save;
using UnityEngine;

namespace CinderConcern.Phase3
{
    public static class Phase3SelfTest
    {
        public static void Report()
        {
#if UNITY_EDITOR
            try
            {
                List<string> failures = Run();
                for (int i = 0; i < failures.Count; i++)
                    Debug.LogError("Phase 3 self-test: " + failures[i]);
                if (failures.Count == 0)
                    Debug.Log("Phase 3 self-test passed.");
            }
            catch (System.Exception error)
            {
                Debug.LogError("Phase 3 self-test: " + error);
            }
#endif
        }

        public static List<string> Run()
        {
            string save = SaveManager.PathOverride;
            string run = RunSave.PathOverride;
            var failures = new List<string>();
            try
            {
                SaveManager.PathOverride = Path.Combine(Path.GetTempPath(), "cinder-phase3-slot.json");
                RunSave.PathOverride = Path.Combine(Path.GetTempPath(), "cinder-phase3-run.json");
                SaveManager.Delete();
                RunSave.Delete();
                CheckCurrencies(failures);
                CheckRarity(failures);
                CheckDuplicates(failures);
                CheckOverdrive(failures);
                CheckDeath(failures);
                CheckDrops(failures);
                CheckHazard(failures);
                CheckGate(failures);
                CheckSave(failures);
                CheckChassis(failures);
            }
            finally
            {
                SaveManager.Delete();
                RunSave.Delete();
                SaveManager.PathOverride = save;
                RunSave.PathOverride = run;
            }

            return failures;
        }

        static void CheckCurrencies(List<string> failures)
        {
            SaveManager.Delete();
            var wallet = new SaveData { salvage = 4, requisition = 9 };
            var session = new Phase3Session(wallet, new System.Random(3));
            session.GrantKill(EnemyArchetype.Rusher, 1f);
            if (wallet.requisition != 9)
                failures.Add("a salvage drop changed the run requisition field.");
            if (wallet.salvage <= 4)
                failures.Add("a rusher drop should add salvage.");
            if (RunEconomy.ReadRequisition() != 0)
                failures.Add("a salvage drop should not write requisition.");

            int salvage = wallet.salvage;
            SaveManager.Save(new SaveData { saveVersion = 1, salvage = 40, requisition = 2 });
            int pay = session.PayDeath(1, 0);
            if (pay < 1)
                failures.Add("death payout should never be zero.");
            if (wallet.salvage != salvage)
                failures.Add("death payout should not convert salvage.");
            if (wallet.requisition != 9)
                failures.Add("death payout should not add into the run wallet.");
            if (RunEconomy.ReadRequisition() != 2 + pay)
                failures.Add("death payout should persist requisition on the slot.");

            SaveData slot = SaveManager.Load();
            if (slot == null || slot.salvage != 40)
                failures.Add("requisition writes should leave slot salvage untouched.");
        }

        static void CheckRarity(List<string> failures)
        {
            int[] common = { 50, 42, 35, 27, 20 };
            int[] uncommon = { 40, 41, 42, 44, 45 };
            int[] rare = { 10, 17, 23, 29, 35 };
            for (int sector = 1; sector <= 5; sector++)
            {
                RarityCurve.Weights weights = RarityCurve.ForSector(sector);
                if (weights.Common != common[sector - 1] || weights.Uncommon != uncommon[sector - 1] || weights.Rare != rare[sector - 1])
                    failures.Add("sector " + sector + " rarity weights do not match the curve.");
                if (weights.Common + weights.Uncommon + weights.Rare != 100)
                    failures.Add("sector " + sector + " rarity weights should sum to 100.");
                if (RarityCurve.FromRoll(sector, 0) != Rarity.Common)
                    failures.Add("sector " + sector + " roll 0 should be common.");
                if (RarityCurve.FromRoll(sector, weights.Common - 1) != Rarity.Common)
                    failures.Add("sector " + sector + " last common roll missed.");
                if (RarityCurve.FromRoll(sector, weights.Common) != Rarity.Uncommon)
                    failures.Add("sector " + sector + " first uncommon roll missed.");
                if (RarityCurve.FromRoll(sector, weights.Common + weights.Uncommon - 1) != Rarity.Uncommon)
                    failures.Add("sector " + sector + " last uncommon roll missed.");
                if (RarityCurve.FromRoll(sector, weights.Common + weights.Uncommon) != Rarity.Rare)
                    failures.Add("sector " + sector + " first rare roll missed.");
                if (RarityCurve.FromRoll(sector, 99) != Rarity.Rare)
                    failures.Add("sector " + sector + " roll 99 should be rare.");
            }

            if (RarityCurve.ForSector(0).Common != RarityCurve.ForSector(1).Common)
                failures.Add("sector 0 should use the sector 1 curve.");
            if (RarityCurve.ForSector(9).Rare != RarityCurve.ForSector(5).Rare)
                failures.Add("sector 9 should use the sector 5 curve.");
            if (RarityCurve.ChoiceCount(1) != 2 || RarityCurve.ChoiceCount(2) != 3 || RarityCurve.ChoiceCount(5) != 3)
                failures.Add("choice nodes should offer 2 options in sector 1 and 3 after that.");

            var rng = new System.Random(4);
            PassiveId[] thin = PassiveCatalog.Draw(1, 2, 0, false, rng);
            if (thin.Length != 2)
                failures.Add("a sector 1 draw should return 2 options.");
            for (int i = 0; i < thin.Length; i++)
            {
                if (PassiveCatalog.Get(thin[i]).Rarity == Rarity.Rare)
                    failures.Add("a chassis with no hardpoints and no rares should not be offered a rare.");
            }
        }

        static void CheckDuplicates(List<string> failures)
        {
            var loadout = new Loadout();
            var rng = new System.Random(5);
            loadout.Offer(PassiveId.HeatCapacity, 3, 1, rng);
            loadout.Offer(PassiveId.HeatCapacity, 3, 1, rng);
            if (loadout.StacksOf(PassiveId.HeatCapacity) != 2)
                failures.Add("commons should stack.");
            PassiveBonus bonus = PassiveCatalog.Resolve(loadout.StacksOf, loadout.Has);
            if (!Mathf.Approximately(bonus.HeatCapacity, EconomyTuning.HeatPerStack * 2f))
                failures.Add("common heat capacity should stack additively.");

            float one = PassiveCatalog.Diminishing(EconomyTuning.CoolantFirst, 1, EconomyTuning.CoolantCap);
            float two = PassiveCatalog.Diminishing(EconomyTuning.CoolantFirst, 2, EconomyTuning.CoolantCap);
            float many = PassiveCatalog.Diminishing(EconomyTuning.CoolantFirst, 12, EconomyTuning.CoolantCap);
            if (!(two - one < one) || two <= one)
                failures.Add("uncommon magnitudes should diminish.");
            if (many > EconomyTuning.CoolantCap + 0.0001f)
                failures.Add("uncommon magnitudes should stop at the cap.");

            AcceptResult firstFlag = loadout.Offer(PassiveId.SecondWind, 3, 1, rng);
            AcceptResult secondFlag = loadout.Offer(PassiveId.SecondWind, 3, 1, rng);
            if (firstFlag.Kind != AcceptKind.Stacked || secondFlag.Kind != AcceptKind.FlagConverted)
                failures.Add("a duplicate uncommon flag should convert to salvage.");
            if (secondFlag.SalvageGained != EconomyTuning.FlagDuplicateSalvage || loadout.StacksOf(PassiveId.SecondWind) != 1)
                failures.Add("a duplicate flag should pay salvage and stay a single flag.");

            AcceptResult equip = loadout.Offer(PassiveId.TurretMount, 2, 1, rng);
            AcceptResult again = loadout.Offer(PassiveId.TurretMount, 2, 1, rng);
            if (equip.Kind != AcceptKind.RareEquipped || again.Kind != AcceptKind.RareStacked)
                failures.Add("a duplicate rare should stack on the equipped copy.");
            if (loadout.RareCount != 1 || loadout.RareStacksAt(0) != 2)
                failures.Add("a stacked rare should keep one hardpoint.");
            if (PassiveCatalog.RareDamageScale(2) <= 1f)
                failures.Add("a stacked rare should raise its damage.");

            loadout.Offer(PassiveId.SwarmPod, 2, 1, rng);
            AcceptResult blocked = loadout.Offer(PassiveId.SentryOptic, 2, 1, rng);
            if (blocked.Kind != AcceptKind.NeedsReplace || loadout.RareCount != 2 || loadout.PendingRare != PassiveId.SentryOptic)
                failures.Add("a new rare with full hardpoints should wait for a replace decision.");
            if (loadout.Decline() != EconomyTuning.RareDeclineSalvage || loadout.PendingRare != PassiveId.None)
                failures.Add("declining a rare should pay salvage and clear the pending rare.");

            loadout.Offer(PassiveId.SentryOptic, 2, 1, rng);
            if (!loadout.Replace(0) || loadout.RareAt(0) != PassiveId.SentryOptic || loadout.RareStacksAt(0) != 1)
                failures.Add("replacing a hardpoint should swap the rare and reset its stacks.");

            var empty = new Loadout();
            AcceptResult resampled = empty.Offer(PassiveId.ReactiveBlade, 0, 1, rng);
            if (resampled.Kind != AcceptKind.Resampled || PassiveCatalog.Get(resampled.Granted).Rarity == Rarity.Rare)
                failures.Add("no hardpoints and no rares should re-sample off the rare tier.");
            if (empty.RareCount != 0)
                failures.Add("a resample should not equip a rare.");

            int paid = loadout.EnforceCap(1);
            if (loadout.RareCount != 1 || paid != EconomyTuning.RareDeclineSalvage)
                failures.Add("the hardpoint cap should drop extras for salvage.");
        }

        static void CheckOverdrive(List<string> failures)
        {
            OverdriveEffect heavy = OverdriveIdentity.For(WeightClass.Heavy);
            OverdriveEffect medium = OverdriveIdentity.For(WeightClass.Medium);
            OverdriveEffect light = OverdriveIdentity.For(WeightClass.Light);

            if (heavy.Motion.LegTurn != 1f || heavy.Motion.TorsoTurn != 1f || heavy.Motion.MaxSpeed != 1f || heavy.Motion.AirControl != 1f)
                failures.Add("heavy overdrive should not keep the generic speed multipliers.");
            if (heavy.Incoming >= 1f || heavy.RetentionAdd <= 0f)
                failures.Add("heavy overdrive should add armor and momentum.");

            if (medium.Motion.MaxSpeed != 1f || medium.Motion.LegTurn != 1f)
                failures.Add("medium overdrive should leave movement at the chassis.");
            if (medium.FireInterval >= 1f || medium.DamageDealt <= 1f || medium.HeatSpend >= 1f || medium.LockAcquire >= 1f)
                failures.Add("medium overdrive should push fire rate, damage, heat, and lock-on.");

            if (light.Motion.MaxSpeed <= 1f || light.Motion.LegTurn <= 1f || light.Motion.AirControl <= 1f)
                failures.Add("light overdrive should raise speed, leg turn, and air control.");
            if (light.Corrective <= 1f || light.Lateral <= 1f)
                failures.Add("light overdrive should tighten the circle and raise jump-jet lateral.");
            if (light.Motion.LegTurn <= 1.6f)
                failures.Add("light overdrive should tighten harder than the phase 0 stand-in.");
            if (OverdriveIdentity.SecondaryPool)
                failures.Add("overdrive should not use a secondary pool.");
            if (heavy.Kick >= light.Kick)
                failures.Add("heavy and light overdrive kicks should read differently.");
        }

        static void CheckDeath(List<string> failures)
        {
            if (RunEconomy.DeathPayout(int.MinValue, int.MinValue) < 1)
                failures.Add("death payout should never be zero.");
            for (int sector = 1; sector <= 5; sector++)
            {
                for (int nodes = 0; nodes <= 6; nodes++)
                {
                    if (RunEconomy.DeathPayout(sector, nodes) < 1)
                        failures.Add("death payout dropped to zero.");
                }
            }

            int earlier = RunEconomy.DeathPayout(1, 1);
            int later = RunEconomy.DeathPayout(2, 4);
            if (later <= earlier)
                failures.Add("death payout should rise with sectors and nodes.");
        }

        static void CheckDrops(List<string> failures)
        {
            DropSource[] sources = (DropSource[])System.Enum.GetValues(typeof(DropSource));
            for (int i = 0; i < sources.Length; i++)
            {
                SalvageDrop[] rows = DropCatalog.Rows(sources[i]);
                if (rows == null || rows.Length == 0 || rows[0].Salvage <= 0)
                    failures.Add(sources[i] + " needs a salvage drop.");
                if (rows[0].Source != sources[i])
                    failures.Add(sources[i] + " drop is keyed to the wrong source.");
            }

            if (DropCatalog.Rows(DropSource.Rusher).Length < 2)
                failures.Add("the rusher table should have more than one row.");
            if (DropCatalog.Rows(DropSource.Elite)[0].Salvage <= DropCatalog.Rows(DropSource.Combat)[0].Salvage)
                failures.Add("elite salvage should sit above a combat node.");
            if (DropCatalog.Rows(DropSource.Siege)[0].Salvage <= DropCatalog.Rows(DropSource.Elite)[0].Salvage)
                failures.Add("siege salvage should sit above an elite node.");

            var rng = new System.Random(8);
            for (int i = 0; i < 40; i++)
            {
                SalvageDrop drop = DropCatalog.Roll(DropSource.Rusher, rng);
                if (drop.Source != DropSource.Rusher)
                    failures.Add("a rusher roll left its table.");
            }

            SalvageItemData item = DropCatalog.CreateItem(DropSource.AttentionGrabber);
            if (item == null || item.Salvage <= 0 || item.Source != DropSource.AttentionGrabber)
                failures.Add("SalvageItemData should carry the grabber drop.");
            Object.DestroyImmediate(item);

            SaveManager.Delete();
            var wallet = new SaveData();
            var session = new Phase3Session(wallet, new System.Random(9));
            NodeData elite = ScriptableObject.CreateInstance<NodeData>();
            elite.hideFlags = HideFlags.HideAndDontSave;
            elite.NodeType = NodeType.Combat;
            elite.Marker = NodeMarker.Elite;
            session.GrantClear(elite, 1f);
            if (wallet.salvage < DropCatalog.Rows(DropSource.Combat)[0].Salvage + DropCatalog.Rows(DropSource.Elite)[0].Salvage)
                failures.Add("an elite clear should pay the combat drop plus the elite drop.");
            if (wallet.requisition != 0)
                failures.Add("elite requisition should not enter the salvage wallet.");
            if (RunEconomy.ReadRequisition() != EconomyTuning.EliteRequisition)
                failures.Add("an elite clear should persist requisition.");
            Object.DestroyImmediate(elite);
        }

        static void CheckHazard(List<string> failures)
        {
            if (Phase2Tuning.HazardTellSeconds <= 0f)
                failures.Add("the hazard tell should last longer than nothing.");
            if (HazardTell.DamageAllowed(Phase2Tuning.HazardTellSeconds, 0f))
                failures.Add("hazard damage should wait for the tell.");
            if (!HazardTell.DamageAllowed(Phase2Tuning.HazardTellSeconds, Phase2Tuning.HazardTellSeconds))
                failures.Add("hazard damage should follow a finished tell.");
            if (HazardTell.DamageAllowed(0f, 0f))
                failures.Add("a zero tell should not deal damage.");

            GameObject volume = Phase2Encounter.SpawnHazardVolume();
            try
            {
                Collider[] colliders = volume.GetComponentsInChildren<Collider>(true);
                if (colliders != null && colliders.Length > 0)
                    failures.Add("the hazard plate should not damage on contact before the tell.");
            }
            finally
            {
                if (volume != null)
                    Object.DestroyImmediate(volume);
            }
        }

        static void CheckGate(List<string> failures)
        {
            if (!WeaponBase.Gate(true, true) || WeaponBase.Gate(true, false) || WeaponBase.Gate(false, true))
                failures.Add("player weapons should gate on heat and being alive.");
            if (!RareVolley.CanAutoFire(true, 1, 0f))
                failures.Add("a rare with heat and ammo should be allowed to fire.");
            if (RareVolley.CanAutoFire(false, 4, 0f) || RareVolley.CanAutoFire(true, 0, 0f))
                failures.Add("a rare should share heat and the rare magazine.");
        }

        static void CheckSave(List<string> failures)
        {
            var wallet = new SaveData();
            var session = new Phase3Session(wallet, new System.Random(11));
            session.Loadout.Offer(PassiveId.Regen, 3, 2, new System.Random(1));
            session.Loadout.Offer(PassiveId.FireControlLink, 3, 2, new System.Random(1));
            wallet.salvage = 18;
            var written = new RunSaveData
            {
                Version = RunSave.Version,
                Sector = 2,
                ChassisId = "Anvil",
            };
            session.CopyTo(written, null);
            written.OverdriveTime = 1.5f;
            written.OverdriveCooldown = 4f;
            written.Ammo = 11;
            written.EconomyView = 1;
            written.ChoiceIds = new[] { (int)PassiveId.CoolantVent, (int)PassiveId.HairTrigger };
            RunSave.Write(written);
            RunSaveData loaded = RunSave.Read();
            if (loaded == null || loaded.Salvage != 18 || loaded.Ammo != 11)
                failures.Add("the run save should keep salvage and ammo.");
            if (loaded.ChoiceIds == null || loaded.ChoiceIds.Length != 2 || loaded.RareIds == null || loaded.RareIds.Length != 1)
                failures.Add("the run save should keep the choice and the equipped rare.");
            if (loaded.OverdriveTime < 1.4f || loaded.OverdriveCooldown < 3.9f)
                failures.Add("the run save should keep overdrive time.");

            var restored = new SaveData();
            var again = new Phase3Session(restored, new System.Random(2));
            again.Read(loaded);
            if (again.Salvage != 18 || again.Loadout.RareAt(0) != PassiveId.FireControlLink)
                failures.Add("reading the run save should restore salvage and rares.");
            if (again.Loadout.StacksOf(PassiveId.Regen) != 1)
                failures.Add("reading the run save should restore common stacks.");
        }

        static void CheckChassis(List<string> failures)
        {
            ChassisData anvil = Resources.Load<ChassisData>("Chassis/Anvil");
            ChassisData driftwork = Resources.Load<ChassisData>("Chassis/Driftwork");
            ChassisData sparrow = Resources.Load<ChassisData>("Chassis/Sparrow");
            if (anvil == null || driftwork == null || sparrow == null)
            {
                failures.Add("self-test requires the Anvil, Driftwork, and Sparrow assets.");
                return;
            }

            if (anvil.HardpointCount <= driftwork.HardpointCount || driftwork.HardpointCount <= sparrow.HardpointCount)
                failures.Add("heavy should carry more rare hardpoints than medium, and medium more than light.");
            if (anvil.WeightClass != WeightClass.Heavy || driftwork.WeightClass != WeightClass.Medium || sparrow.WeightClass != WeightClass.Light)
                failures.Add("the roster weight classes should still match the overdrive identities.");
        }
    }
}
