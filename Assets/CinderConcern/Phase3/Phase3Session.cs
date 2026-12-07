using System;
using System.Collections.Generic;
using CinderConcern.Phase0;
using CinderConcern.Phase1;
using CinderConcern.Phase2;
using CinderConcern.Save;
using UnityEngine;

namespace CinderConcern.Phase3
{
    /// <summary>
    /// One run of salvage, passives, and rare hardpoints. Requisition is not stored here.
    /// </summary>
    public sealed class Phase3Session
    {
        readonly SaveData wallet;
        readonly Loadout loadout = new Loadout();
        readonly System.Random rng;
        readonly List<float> rareCooldown = new List<float>();

        PassiveId[] choice = new PassiveId[0];
        int sector = 1;
        float momentumTime;
        bool secondWindUsed;
        string lastNote = string.Empty;

        public Phase3Session(SaveData wallet, System.Random rng = null)
        {
            this.wallet = wallet ?? new SaveData();
            this.rng = rng ?? new System.Random();
        }

        public Loadout Loadout => loadout;

        public int Salvage => wallet.salvage;

        public int Ammo { get; private set; }

        public int Requisition { get; private set; }

        public string LastNote => lastNote;

        public bool HasChoice => choice != null && choice.Length > 0;

        public int ChoiceCount => choice != null ? choice.Length : 0;

        public PassiveId ChoiceAt(int index)
        {
            if (choice == null || index < 0 || index >= choice.Length)
                return PassiveId.None;
            return choice[index];
        }

        public int AmmoMax
        {
            get
            {
                PassiveBonus bonus = Bonus();
                int max = EconomyTuning.BaseAmmo + bonus.AmmoCapacity;
                return max < 0 ? 0 : max;
            }
        }

        public float HazardScale => loadout.Has(PassiveId.HazardWard) ? EconomyTuning.HazardWardScale : 1f;

        public void ResetRun()
        {
            wallet.salvage = 0;
            loadout.Clear();
            choice = new PassiveId[0];
            rareCooldown.Clear();
            momentumTime = 0f;
            secondWindUsed = false;
            lastNote = string.Empty;
            Ammo = EconomyTuning.BaseAmmo;
            RefreshRequisition();
        }

        public void RefreshRequisition()
        {
            Requisition = RunEconomy.ReadRequisition();
        }

        public void BeginChoice(int sectorNumber, int hardpoints)
        {
            sector = sectorNumber < 1 ? 1 : sectorNumber;
            if (HasChoice)
                return;

            int count = RarityCurve.ChoiceCount(sector);
            choice = PassiveCatalog.Draw(sector, count, hardpoints, loadout.RareCount > 0, rng);
        }

        public AcceptResult AcceptChoice(int index, int hardpoints)
        {
            PassiveId id = ChoiceAt(index);
            if (id == PassiveId.None)
            {
                return new AcceptResult { Kind = AcceptKind.Stacked, Granted = PassiveId.None, Slot = -1 };
            }

            int ammoBefore = AmmoMax;
            AcceptResult result = loadout.Offer(id, hardpoints, sector, rng);
            if (result.SalvageGained > 0)
                wallet.salvage += result.SalvageGained;
            if (result.Kind != AcceptKind.NeedsReplace)
                choice = new PassiveId[0];
            if (result.Granted == PassiveId.AmmoCapacity && result.Kind != AcceptKind.FlagConverted)
                Ammo += Mathf.Max(0, AmmoMax - ammoBefore);
            Ammo = Mathf.Min(Ammo, AmmoMax);
            SyncRareClocks();
            lastNote = NoteFor(result);
            return result;
        }

        public bool ReplacePending(int slot)
        {
            bool replaced = loadout.Replace(slot);
            if (!replaced)
                return false;

            choice = new PassiveId[0];
            SyncRareClocks();
            lastNote = "Swapped in " + PassiveCatalog.Get(loadout.RareAt(slot)).Name + ".";
            return true;
        }

        public int DeclinePending()
        {
            int pay = loadout.Decline();
            wallet.salvage += pay;
            choice = new PassiveId[0];
            lastNote = pay > 0 ? "Declined the rare for " + pay + " salvage." : string.Empty;
            return pay;
        }

        public void GrantKill(EnemyArchetype archetype, float dropRate)
        {
            DropSource source = DropSource.Generic;
            if (archetype == EnemyArchetype.Rusher)
                source = DropSource.Rusher;
            else if (archetype == EnemyArchetype.RangedAttacker)
                source = DropSource.RangedAttacker;
            else if (archetype == EnemyArchetype.AttentionGrabber)
                source = DropSource.AttentionGrabber;
            GrantDrop(DropCatalog.Roll(source, rng), dropRate);
        }

        public void NotifyKill()
        {
            if (loadout.StacksOf(PassiveId.MomentumKill) > 0)
                momentumTime = EconomyTuning.KillRetentionSeconds;
        }

        public void GrantClear(NodeData node, float dropRate)
        {
            if (node == null)
                return;

            GrantDrop(DropCatalog.Roll(SourceFor(node.NodeType), rng), dropRate);
            if (node.Marker == NodeMarker.Elite)
            {
                GrantDrop(DropCatalog.Roll(DropSource.Elite, rng), dropRate);
                RunEconomy.TryAddRequisition(EconomyTuning.EliteRequisition);
            }
            else if (node.Marker == NodeMarker.Siege)
            {
                GrantDrop(DropCatalog.Roll(DropSource.Siege, rng), dropRate);
                RunEconomy.TryAddRequisition(EconomyTuning.SiegeRequisition);
            }

            RefreshRequisition();
        }

        public int PayDeath(int sectorNumber, int nodesCleared)
        {
            int pay = RunEconomy.DeathPayout(sectorNumber, nodesCleared);
            RunEconomy.TryAddRequisition(pay);
            RefreshRequisition();
            return pay;
        }

        public void Tick(
            float dt,
            bool fighting,
            MechController mech,
            MechHealth health,
            HeatSystem heat,
            WeaponBase[] weapons,
            TargetingComponent targeting)
        {
            bool surge = mech != null && mech.OverdriveActive;
            WeightClass weight = mech != null && mech.Chassis != null ? mech.Chassis.WeightClass : WeightClass.Medium;
            OverdriveEffect effect = surge ? OverdriveIdentity.For(weight) : OverdriveEffect.Identity;
            PassiveBonus bonus = Bonus();

            if (mech != null)
            {
                float keep = bonus.KillRetention > 0f && momentumTime > 0f ? bonus.KillRetention : 0f;
                mech.SetRetentionBonus(keep);
                if (mech.Chassis != null)
                {
                    int trimmed = loadout.EnforceCap(mech.Chassis.HardpointCount);
                    if (trimmed > 0)
                        wallet.salvage += trimmed;
                }
            }

            if (health != null)
            {
                float incoming = effect.Incoming * bonus.Incoming;
                if (incoming < EconomyTuning.MinIncoming)
                    incoming = EconomyTuning.MinIncoming;
                health.IncomingScale = incoming;
                if (health.Alive && bonus.Regen > 0f && dt > 0f)
                    health.Restore(bonus.Regen * dt);
                if (!secondWindUsed && loadout.Has(PassiveId.SecondWind) && health.Alive
                    && health.Fraction <= EconomyTuning.SecondWindFraction)
                {
                    health.Restore(EconomyTuning.SecondWindHeal);
                    secondWindUsed = true;
                }
            }

            if (heat != null)
            {
                heat.CapacityBonus = bonus.HeatCapacity;
                heat.CoolScale = bonus.Cool;
                float spend = effect.HeatSpend;
                if (spend < EconomyTuning.MinHeatSpend)
                    spend = EconomyTuning.MinHeatSpend;
                heat.SpendScale = spend;
            }

            float interval = effect.FireInterval * bonus.FireInterval;
            if (interval < EconomyTuning.MinInterval)
                interval = EconomyTuning.MinInterval;
            float damage = effect.DamageDealt * bonus.Damage;
            if (weapons != null)
            {
                for (int i = 0; i < weapons.Length; i++)
                {
                    if (weapons[i] == null)
                        continue;
                    weapons[i].IntervalScale = interval;
                    weapons[i].DamageScale = damage;
                }
            }

            if (targeting != null)
            {
                float acquire = effect.LockAcquire * bonus.Lock;
                if (acquire < EconomyTuning.MinAcquire)
                    acquire = EconomyTuning.MinAcquire;
                targeting.AcquireScale = acquire;
            }

            if (momentumTime > 0f && dt > 0f)
                momentumTime = Mathf.Max(0f, momentumTime - dt);

            if (fighting)
                TickRares(dt, mech, health, heat, damage, interval);
        }

        public void CopyTo(RunSaveData data, MechController mech)
        {
            if (data == null)
                return;

            data.Salvage = wallet.salvage;
            data.Ammo = Ammo;
            data.SecondWind = secondWindUsed ? 1 : 0;
            data.ChoiceIds = Ids(choice);
            loadout.Write(data);
            if (mech != null)
            {
                float timeLeft;
                float cooldown;
                mech.ExportOverdrive(out timeLeft, out cooldown);
                data.OverdriveTime = timeLeft;
                data.OverdriveCooldown = cooldown;
            }
        }

        public void Read(RunSaveData data)
        {
            if (data == null)
                return;

            wallet.salvage = data.Salvage > 0 ? data.Salvage : 0;
            loadout.Read(data);
            secondWindUsed = data.SecondWind == 1;
            choice = FromIds(data.ChoiceIds);
            Ammo = data.Ammo;
            if (Ammo < 0)
                Ammo = 0;
            if (Ammo > AmmoMax)
                Ammo = AmmoMax;
            SyncRareClocks();
            RefreshRequisition();
        }

        public void ApplyHeat(HeatSystem heat)
        {
            if (heat == null)
                return;

            PassiveBonus bonus = Bonus();
            heat.CapacityBonus = bonus.HeatCapacity;
            heat.CoolScale = bonus.Cool > 0f ? bonus.Cool : 1f;
        }

        public void ApplyOverdrive(MechController mech, RunSaveData data)
        {
            if (mech == null || data == null)
                return;
            mech.ImportOverdrive(data.OverdriveTime, data.OverdriveCooldown);
        }

        void GrantDrop(SalvageDrop drop, float dropRate)
        {
            int before = wallet.requisition;
            wallet.salvage += RunEconomy.ScaleSalvage(drop.Salvage, dropRate, loadout);
            wallet.requisition = before;
            if (drop.Ammo > 0)
                Ammo = Mathf.Min(AmmoMax, Ammo + drop.Ammo);
        }

        void TickRares(float dt, MechController mech, MechHealth health, HeatSystem heat, float damageScale, float pace)
        {
            if (mech == null || mech.Muzzle == null || heat == null)
                return;

            if (pace <= 0f)
                pace = 1f;
            SyncRareClocks();
            for (int i = 0; i < loadout.RareCount; i++)
            {
                PassiveDef def = PassiveCatalog.Get(loadout.RareAt(i));
                float left = rareCooldown[i];
                if (dt > 0f)
                    left -= dt;

                float interval = def.Interval * pace;
                if (interval < EconomyTuning.MinInterval)
                    interval = EconomyTuning.MinInterval;

                if (!RareVolley.CanAutoFire(heat.CanFire, Ammo, left))
                {
                    rareCooldown[i] = left > 0f ? left : 0f;
                    continue;
                }

                if (!heat.TrySpend(def.Heat))
                {
                    rareCooldown[i] = 0f;
                    continue;
                }

                Ammo -= 1;
                float damage = def.Damage * PassiveCatalog.RareDamageScale(loadout.RareStacksAt(i)) * damageScale;
                RareVolley.Fire(mech.Muzzle, health, damage, ColorFor(def.Id));
                rareCooldown[i] = interval;
            }
        }

        void SyncRareClocks()
        {
            while (rareCooldown.Count < loadout.RareCount)
                rareCooldown.Add(0f);
            while (rareCooldown.Count > loadout.RareCount)
                rareCooldown.RemoveAt(rareCooldown.Count - 1);
        }

        PassiveBonus Bonus()
        {
            return PassiveCatalog.Resolve(loadout.StacksOf, loadout.Has);
        }

        static DropSource SourceFor(NodeType type)
        {
            switch (type)
            {
                case NodeType.Event: return DropSource.Event;
                case NodeType.Hazard: return DropSource.Hazard;
                case NodeType.FactionOutpost: return DropSource.FactionOutpost;
                case NodeType.SectorEnd: return DropSource.SectorEnd;
                default: return DropSource.Combat;
            }
        }

        static string NoteFor(AcceptResult result)
        {
            PassiveDef def = PassiveCatalog.Get(result.Granted);
            string name = def.Id == PassiveId.None ? "nothing" : def.Name;
            switch (result.Kind)
            {
                case AcceptKind.FlagConverted:
                    return name + " is already on. +" + result.SalvageGained + " salvage.";
                case AcceptKind.RareStacked:
                    return name + " stacked.";
                case AcceptKind.RareEquipped:
                    return "Equipped " + name + ".";
                case AcceptKind.NeedsReplace:
                    return name + " needs a hardpoint.";
                case AcceptKind.Resampled:
                    return "No free hardpoint. Took " + name + ".";
                default:
                    return "Took " + name + ".";
            }
        }

        static int[] Ids(PassiveId[] ids)
        {
            if (ids == null || ids.Length == 0)
                return new int[0];
            var values = new int[ids.Length];
            for (int i = 0; i < ids.Length; i++)
                values[i] = (int)ids[i];
            return values;
        }

        static PassiveId[] FromIds(int[] ids)
        {
            if (ids == null || ids.Length == 0)
                return new PassiveId[0];
            var values = new PassiveId[ids.Length];
            for (int i = 0; i < ids.Length; i++)
            {
                PassiveId id = (PassiveId)ids[i];
                values[i] = PassiveCatalog.Get(id).Id == PassiveId.None ? PassiveId.None : id;
            }

            return values;
        }

        static Color ColorFor(PassiveId id)
        {
            switch (id)
            {
                case PassiveId.TurretMount: return new Color(0.95f, 0.45f, 0.2f);
                case PassiveId.FireControlLink: return new Color(0.95f, 0.85f, 0.3f);
                case PassiveId.SwarmPod: return new Color(0.45f, 0.9f, 0.55f);
                case PassiveId.SentryOptic: return new Color(0.4f, 0.75f, 1f);
                case PassiveId.ReactiveBlade: return new Color(0.85f, 0.35f, 0.4f);
                default: return new Color(0.75f, 0.7f, 0.95f);
            }
        }
    }
}
