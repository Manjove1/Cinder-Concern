using System;
using System.Collections.Generic;

namespace CinderConcern.Phase3
{
    public enum PassiveId
    {
        None = 0,
        HeatCapacity = 1,
        AmmoCapacity = 2,
        Regen = 3,
        SalvageRate = 4,
        CoolantVent = 5,
        QuickLock = 6,
        MomentumKill = 7,
        ScavengersInstinct = 8,
        HairTrigger = 9,
        SecondWind = 10,
        SalvageMagnet = 11,
        OverchargeCoils = 12,
        HazardWard = 13,
        AdaptivePlating = 14,
        TurretMount = 15,
        FireControlLink = 16,
        SwarmPod = 17,
        SentryOptic = 18,
        ReactiveBlade = 19,
        SuppressionDrone = 20,
    }

    public enum PassiveShape
    {
        Common,
        Magnitude,
        Flag,
        Rare,
    }

    public struct PassiveDef
    {
        public PassiveId Id;
        public string Name;
        public Rarity Rarity;
        public PassiveShape Shape;
        public string Blurb;
        public string Weapon;
        public float Heat;
        public float Interval;
        public float Damage;
    }

    public struct PassiveBonus
    {
        public float HeatCapacity;
        public int AmmoCapacity;
        public float Regen;
        public float Cool;
        public float Incoming;
        public float FireInterval;
        public float Damage;
        public float Lock;
        public float Retention;
        public float KillRetention;
    }

    public static class PassiveCatalog
    {
        static readonly PassiveDef[] All = Build();

        public static PassiveDef Get(PassiveId id)
        {
            for (int i = 0; i < All.Length; i++)
            {
                if (All[i].Id == id)
                    return All[i];
            }

            return default;
        }

        public static PassiveId[] OfRarity(Rarity rarity)
        {
            var list = new List<PassiveId>();
            for (int i = 0; i < All.Length; i++)
            {
                if (All[i].Rarity == rarity)
                    list.Add(All[i].Id);
            }

            return list.ToArray();
        }

        public static PassiveId RollOne(int sector, System.Random rng, bool allowRare)
        {
            Rarity rarity = allowRare
                ? RarityCurve.Roll(sector, rng)
                : RarityCurve.RollCommonOrUncommon(sector, rng);
            PassiveId[] pool = OfRarity(rarity);
            if (pool.Length == 0)
                return PassiveId.HeatCapacity;
            int index = rng != null ? rng.Next(pool.Length) : 0;
            return pool[index];
        }

        public static PassiveId[] Draw(int sector, int count, int hardpoints, bool anyRareEquipped, System.Random rng)
        {
            if (count < 2)
                count = 2;
            if (count > 3)
                count = 3;

            bool allowRare = hardpoints > 0 || anyRareEquipped;
            var list = new List<PassiveId>();
            int guard = 0;
            while (list.Count < count && guard < 48)
            {
                guard++;
                PassiveId id = RollOne(sector, rng, allowRare);
                if (list.Contains(id) && guard < 36)
                    continue;
                list.Add(id);
            }

            return list.ToArray();
        }

        public static float Diminishing(float first, int stacks, float cap)
        {
            if (stacks <= 0 || first <= 0f)
                return 0f;

            float total = 0f;
            float term = first;
            for (int i = 0; i < stacks; i++)
            {
                total += term;
                term *= EconomyTuning.Diminish;
            }

            return total > cap ? cap : total;
        }

        public static float RareDamageScale(int stacks)
        {
            if (stacks <= 1)
                return 1f;
            return 1f + Diminishing(EconomyTuning.RareStackBonus, stacks - 1, EconomyTuning.RareStackCap);
        }

        public static PassiveBonus Resolve(Func<PassiveId, int> stacks, Func<PassiveId, bool> has)
        {
            int heat = stacks(PassiveId.HeatCapacity);
            int ammo = stacks(PassiveId.AmmoCapacity);
            int regen = stacks(PassiveId.Regen);
            int cool = stacks(PassiveId.CoolantVent);
            int kill = stacks(PassiveId.MomentumKill);
            int trigger = stacks(PassiveId.HairTrigger);
            int coils = stacks(PassiveId.OverchargeCoils);
            int plating = stacks(PassiveId.AdaptivePlating);

            float triggerCut = Diminishing(EconomyTuning.TriggerFirst, trigger, EconomyTuning.TriggerCap);
            float plateCut = Diminishing(EconomyTuning.PlatingFirst, plating, EconomyTuning.PlatingCap);
            float incoming = 1f - plateCut;
            if (incoming < EconomyTuning.MinIncoming)
                incoming = EconomyTuning.MinIncoming;

            return new PassiveBonus
            {
                HeatCapacity = heat * EconomyTuning.HeatPerStack,
                AmmoCapacity = ammo * EconomyTuning.AmmoPerStack,
                Regen = regen * EconomyTuning.RegenPerStack,
                Cool = 1f + Diminishing(EconomyTuning.CoolantFirst, cool, EconomyTuning.CoolantCap),
                Incoming = incoming,
                FireInterval = 1f - triggerCut,
                Damage = 1f + Diminishing(EconomyTuning.CoilFirst, coils, EconomyTuning.CoilCap),
                Lock = has(PassiveId.QuickLock) ? EconomyTuning.QuickLockScale : 1f,
                Retention = 0f,
                KillRetention = Diminishing(EconomyTuning.KillRetentionFirst, kill, EconomyTuning.KillRetentionCap),
            };
        }

        static PassiveDef[] Build()
        {
            return new[]
            {
                Def(PassiveId.HeatCapacity, "Heat Capacity", Rarity.Common, PassiveShape.Common, "A larger heat lock.", null, 0f, 0f, 0f),
                Def(PassiveId.AmmoCapacity, "Ammo Capacity", Rarity.Common, PassiveShape.Common, "A deeper rare magazine.", null, 0f, 0f, 0f),
                Def(PassiveId.Regen, "Field Regen", Rarity.Common, PassiveShape.Common, "Slow hull repair.", null, 0f, 0f, 0f),
                Def(PassiveId.SalvageRate, "Salvage Rate", Rarity.Common, PassiveShape.Common, "More salvage from every drop.", null, 0f, 0f, 0f),
                Def(PassiveId.CoolantVent, "Coolant Vent", Rarity.Uncommon, PassiveShape.Magnitude, "Heat vents faster.", null, 0f, 0f, 0f),
                Def(PassiveId.QuickLock, "Quick Lock", Rarity.Uncommon, PassiveShape.Flag, "Lock-on acquires faster.", null, 0f, 0f, 0f),
                Def(PassiveId.MomentumKill, "Momentum Kill", Rarity.Uncommon, PassiveShape.Magnitude, "A kill keeps more of your speed.", null, 0f, 0f, 0f),
                Def(PassiveId.ScavengersInstinct, "Scavenger's Instinct", Rarity.Uncommon, PassiveShape.Magnitude, "Extra salvage on each drop.", null, 0f, 0f, 0f),
                Def(PassiveId.HairTrigger, "Hair Trigger", Rarity.Uncommon, PassiveShape.Magnitude, "Weapons cycle faster.", null, 0f, 0f, 0f),
                Def(PassiveId.SecondWind, "Second Wind", Rarity.Uncommon, PassiveShape.Flag, "Once, a low hull pulls back.", null, 0f, 0f, 0f),
                Def(PassiveId.SalvageMagnet, "Salvage Magnet", Rarity.Uncommon, PassiveShape.Flag, "Drops pay more salvage.", null, 0f, 0f, 0f),
                Def(PassiveId.OverchargeCoils, "Overcharge Coils", Rarity.Uncommon, PassiveShape.Magnitude, "Shots hit harder.", null, 0f, 0f, 0f),
                Def(PassiveId.HazardWard, "Hazard Ward", Rarity.Uncommon, PassiveShape.Flag, "The hazard tell hits lighter.", null, 0f, 0f, 0f),
                Def(PassiveId.AdaptivePlating, "Adaptive Plating", Rarity.Uncommon, PassiveShape.Magnitude, "Incoming fire lands lighter.", null, 0f, 0f, 0f),
                Def(PassiveId.TurretMount, "Turret Mount", Rarity.Rare, PassiveShape.Rare, "Chainsaw hardpoint, auto-fire.", "Chainsaw", 6f, 0.35f, 8f),
                Def(PassiveId.FireControlLink, "Fire Control Link", Rarity.Rare, PassiveShape.Rare, "Widowmaker hardpoint, auto-fire.", "Widowmaker", 10f, 0.55f, 14f),
                Def(PassiveId.SwarmPod, "Swarm Pod", Rarity.Rare, PassiveShape.Rare, "Needler hardpoint, auto-fire.", "Needler", 4f, 0.2f, 4f),
                Def(PassiveId.SentryOptic, "Sentry Optic", Rarity.Rare, PassiveShape.Rare, "Lance hardpoint, auto-fire.", "Lance", 12f, 0.8f, 18f),
                Def(PassiveId.ReactiveBlade, "Reactive Blade", Rarity.Rare, PassiveShape.Rare, "Buzzsaw hardpoint, auto-fire.", "Buzzsaw", 7f, 0.3f, 9f),
                Def(PassiveId.SuppressionDrone, "Suppression Drone", Rarity.Rare, PassiveShape.Rare, "Hailstorm hardpoint, auto-fire.", "Hailstorm", 9f, 0.45f, 7f),
            };
        }

        static PassiveDef Def(PassiveId id, string name, Rarity rarity, PassiveShape shape, string blurb, string weapon, float heat, float interval, float damage)
        {
            return new PassiveDef
            {
                Id = id,
                Name = name,
                Rarity = rarity,
                Shape = shape,
                Blurb = blurb,
                Weapon = weapon,
                Heat = heat,
                Interval = interval,
                Damage = damage,
            };
        }
    }
}
