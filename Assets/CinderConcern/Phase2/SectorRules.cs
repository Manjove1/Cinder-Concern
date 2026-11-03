using System.Collections.Generic;
using UnityEngine;

namespace CinderConcern.Phase2
{
    public struct SpawnBill
    {
        public int Rushers;
        public int Ranged;
        public int Grabbers;

        public int Total => Rushers + Ranged + Grabbers;
    }

    public struct SectorEffect
    {
        public float SalvageDrop;
        public bool RelayRecovered;
        public float RegenPerSecond;
        public float RangedWeight;
        public float OverdriveDuration;
        public float OverdriveCooldown;
        public float CountScale;
        public float LegTurn;
        public float Corrective;
        public float LateralThrust;
        public float AirControl;
        public float FireRate;
        public float AggressionDamage;
        public float HeatGeneration;

        public static SectorEffect Identity => new SectorEffect
        {
            SalvageDrop = 1f,
            RangedWeight = 1f,
            OverdriveDuration = 1f,
            OverdriveCooldown = 1f,
            CountScale = 1f,
            LegTurn = 1f,
            Corrective = 1f,
            LateralThrust = 1f,
            AirControl = 1f,
            FireRate = 1f,
            AggressionDamage = 1f,
            HeatGeneration = 1f,
        };
    }

    public static class SectorEffects
    {
        public static SectorEffect Resolve(IList<SectorModifierId> ids)
        {
            SectorEffect effect = SectorEffect.Identity;
            if (ids == null)
                return effect;

            for (int i = 0; i < ids.Count; i++)
            {
                switch (ids[i])
                {
                    case SectorModifierId.SalvageWindfall:
                        effect.SalvageDrop *= Phase2Tuning.SalvageWindfall;
                        break;
                    case SectorModifierId.SalvageBlackout:
                        effect.SalvageDrop *= Phase2Tuning.SalvageBlackout;
                        break;
                    case SectorModifierId.RelayRecovered:
                        effect.RelayRecovered = true;
                        break;
                    case SectorModifierId.RepairCacheSecured:
                        effect.RegenPerSecond = Phase2Tuning.RepairPerSecond;
                        break;
                    case SectorModifierId.LocalAirSuperiority:
                        effect.RangedWeight = Phase2Tuning.AirSuperiorityRangedWeight;
                        break;
                    case SectorModifierId.OverdriveSurplus:
                        effect.OverdriveDuration = Phase2Tuning.OverdriveDurationScale;
                        effect.OverdriveCooldown = Phase2Tuning.OverdriveCooldownScale;
                        break;
                    case SectorModifierId.ContestedAirspace:
                        effect.CountScale = Phase2Tuning.ContestedCountScale;
                        break;
                    case SectorModifierId.MagneticStorm:
                        // Lower turn rate lengthens the yaw arc. CorrectiveStrength is reduced
                        // as written. Jump jets stay available and the torso rate is not scaled.
                        effect.LegTurn = Phase2Tuning.StormLegTurn;
                        effect.Corrective = Phase2Tuning.StormCorrective;
                        effect.LateralThrust = Phase2Tuning.StormLateral;
                        effect.AirControl = Phase2Tuning.StormAirControl;
                        break;
                    case SectorModifierId.HeightenedAggression:
                        effect.FireRate = Phase2Tuning.AggressionFireRate;
                        effect.AggressionDamage = Phase2Tuning.AggressionDamage;
                        break;
                    case SectorModifierId.HeatInterference:
                        effect.HeatGeneration = Phase2Tuning.HeatGeneration;
                        break;
                }
            }

            return effect;
        }
    }

    public static class SectorRules
    {
        public static float StatMultiplier(int sector)
        {
            if (sector <= 1)
                return 1f;
            return Mathf.Pow(Phase2Tuning.SectorCompound, sector - 1);
        }

        public static int AlertSteps(int nodesCleared, bool relayRecovered)
        {
            int span = relayRecovered ? Phase2Tuning.AlertNodesSlowed : Phase2Tuning.AlertNodes;
            if (span < 1)
                span = 1;
            if (nodesCleared < 0)
                nodesCleared = 0;
            return nodesCleared / span;
        }

        public static SpawnBill Bill(int alertSteps, float rangedWeight, float countScale)
        {
            if (alertSteps < 0)
                alertSteps = 0;

            float population = Phase2Tuning.BaseCount
                * (1f + Phase2Tuning.AlertCountStep * alertSteps)
                * Mathf.Max(0f, countScale);
            int total = HalfUp(population);
            float ranged = Phase2Tuning.BaseRanged * Mathf.Max(0f, rangedWeight);
            return LargestRemainder(total, Phase2Tuning.BaseRushers, ranged, Phase2Tuning.BaseGrabbers);
        }

        public static bool TryAdd(List<SectorModifierId> active, SectorModifierId id)
        {
            if (active == null || id == SectorModifierId.None || active.Contains(id))
                return false;

            active.Add(id);
            return true;
        }

        public static void JumpSector(List<SectorModifierId> active, ref int sector, ref int nodesCleared)
        {
            if (active != null)
                active.Clear();
            sector++;
            nodesCleared = 0;
        }

        static int HalfUp(float value)
        {
            if (value <= 0f)
                return 0;
            return (int)Mathf.Floor(value + 0.5f);
        }

        static SpawnBill LargestRemainder(int total, float rusherW, float rangedW, float grabberW)
        {
            var bill = new SpawnBill();
            if (total <= 0)
                return bill;

            float sum = rusherW + rangedW + grabberW;
            if (sum <= 0.0001f)
            {
                bill.Rushers = total;
                return bill;
            }

            float[] weights = { rusherW, rangedW, grabberW };
            int[] counts = new int[3];
            float[] remainders = new float[3];
            int used = 0;
            for (int i = 0; i < 3; i++)
            {
                float share = total * weights[i] / sum;
                counts[i] = Mathf.FloorToInt(share);
                remainders[i] = share - counts[i];
                used += counts[i];
            }

            int left = total - used;
            while (left > 0)
            {
                int pick = -1;
                float best = -1f;
                for (int i = 0; i < 3; i++)
                {
                    if (remainders[i] > best)
                    {
                        best = remainders[i];
                        pick = i;
                    }
                }

                if (pick < 0)
                {
                    counts[0] += left;
                    break;
                }

                counts[pick]++;
                remainders[pick] = -1f;
                left--;
            }

            while (left < 0)
            {
                int pick = -1;
                int most = 0;
                for (int i = 0; i < 3; i++)
                {
                    if (counts[i] > most)
                    {
                        most = counts[i];
                        pick = i;
                    }
                }

                if (pick < 0)
                    break;

                counts[pick]--;
                left++;
            }

            bill.Rushers = counts[0];
            bill.Ranged = counts[1];
            bill.Grabbers = counts[2];
            return bill;
        }
    }
}
