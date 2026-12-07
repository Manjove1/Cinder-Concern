using CinderConcern.Phase0;

namespace CinderConcern.Phase3
{
    /// <summary>
    /// Weight-class Overdrive. No second resource. Heat stays the only weapon gate.
    /// </summary>
    public struct OverdriveEffect
    {
        public OverdriveModifiers Motion;
        public float Corrective;
        public float Lateral;
        public float RetentionAdd;
        public float Incoming;
        public float FireInterval;
        public float DamageDealt;
        public float HeatSpend;
        public float LockAcquire;
        public float Kick;

        public static OverdriveEffect Identity => new OverdriveEffect
        {
            Motion = OverdriveModifiers.Identity,
            Corrective = 1f,
            Lateral = 1f,
            RetentionAdd = 0f,
            Incoming = 1f,
            FireInterval = 1f,
            DamageDealt = 1f,
            HeatSpend = 1f,
            LockAcquire = 1f,
            Kick = 1f,
        };
    }

    public static class OverdriveIdentity
    {
        public const bool SecondaryPool = false;

        public static OverdriveEffect For(WeightClass weight)
        {
            OverdriveEffect effect = OverdriveEffect.Identity;
            switch (weight)
            {
                case WeightClass.Heavy:
                    effect.Incoming = EconomyTuning.HeavyIncoming;
                    effect.RetentionAdd = EconomyTuning.HeavyRetention;
                    effect.Kick = EconomyTuning.HeavyKick;
                    break;
                case WeightClass.Light:
                    effect.Motion.MaxSpeed = EconomyTuning.LightMaxSpeed;
                    effect.Motion.LegTurn = EconomyTuning.LightLegTurn;
                    effect.Motion.AirControl = EconomyTuning.LightAirControl;
                    effect.Corrective = EconomyTuning.LightCorrective;
                    effect.Lateral = EconomyTuning.LightLateral;
                    effect.Kick = EconomyTuning.LightKick;
                    break;
                default:
                    effect.FireInterval = EconomyTuning.MediumFireInterval;
                    effect.DamageDealt = EconomyTuning.MediumDamage;
                    effect.HeatSpend = EconomyTuning.MediumHeatSpend;
                    effect.LockAcquire = EconomyTuning.MediumLock;
                    break;
            }

            return effect;
        }

        public static string Label(WeightClass weight, bool active)
        {
            string name = weight == WeightClass.Heavy
                ? "Armor"
                : weight == WeightClass.Light ? "Agility" : "Weapons";
            return active ? "OVERDRIVE  " + name : "Overdrive  " + name;
        }
    }
}
