using System.Collections.Generic;
using UnityEngine;

namespace CinderConcern.Phase2
{
    public enum SectorModifierId
    {
        None = 0,
        SalvageWindfall,
        RelayRecovered,
        RepairCacheSecured,
        LocalAirSuperiority,
        OverdriveSurplus,
        ContestedAirspace,
        MagneticStorm,
        HeightenedAggression,
        SalvageBlackout,
        HeatInterference,
    }

    public enum ModifierPolarity
    {
        Positive,
        Negative,
    }

    [CreateAssetMenu(fileName = "SectorModifier", menuName = "Cinder Concern/Sector Modifier")]
    public sealed class SectorModifierData : ScriptableObject
    {
        public SectorModifierId ModifierId;
        public string DisplayName;
        public ModifierPolarity Polarity;
        public string EffectLine;
    }

    public static class SectorModifierCatalog
    {
        static SectorModifierData[] all;

        public static IReadOnlyList<SectorModifierData> All
        {
            get
            {
                if (all == null)
                    all = Build();
                return all;
            }
        }

        public static SectorModifierData Find(SectorModifierId id)
        {
            IReadOnlyList<SectorModifierData> list = All;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null && list[i].ModifierId == id)
                    return list[i];
            }

            return null;
        }

        static SectorModifierData[] Build()
        {
            return new[]
            {
                Make(SectorModifierId.SalvageWindfall, "Salvage Windfall", ModifierPolarity.Positive, "Salvage drops more often"),
                Make(SectorModifierId.RelayRecovered, "Relay Recovered", ModifierPolarity.Positive, "Alert climbs every 3 nodes"),
                Make(SectorModifierId.RepairCacheSecured, "Repair Cache Secured", ModifierPolarity.Positive, "Passive repair"),
                Make(SectorModifierId.LocalAirSuperiority, "Local Air Superiority", ModifierPolarity.Positive, "Fewer ranged attackers"),
                Make(SectorModifierId.OverdriveSurplus, "Overdrive Surplus", ModifierPolarity.Positive, "Longer Overdrive, shorter cooldown"),
                Make(SectorModifierId.ContestedAirspace, "Contested Airspace", ModifierPolarity.Negative, "More enemies"),
                Make(SectorModifierId.MagneticStorm, "Magnetic Storm", ModifierPolarity.Negative, "Wider turns, weaker jump lateral"),
                Make(SectorModifierId.HeightenedAggression, "Heightened Aggression", ModifierPolarity.Negative, "Enemies fire faster and harder"),
                Make(SectorModifierId.SalvageBlackout, "Salvage Blackout", ModifierPolarity.Negative, "Salvage drops less often"),
                Make(SectorModifierId.HeatInterference, "Heat Interference", ModifierPolarity.Negative, "Shots build more heat"),
            };
        }

        static SectorModifierData Make(SectorModifierId id, string name, ModifierPolarity polarity, string effect)
        {
            var data = ScriptableObject.CreateInstance<SectorModifierData>();
            data.hideFlags = HideFlags.HideAndDontSave;
            data.ModifierId = id;
            data.DisplayName = name;
            data.Polarity = polarity;
            data.EffectLine = effect;
            return data;
        }
    }
}
