using System;
using UnityEngine;

namespace CinderConcern.Phase0
{
    /// <summary>
    /// Distances, speeds, and accelerations are authored in Unreal centimeters (1 uu = 1 cm)
    /// so the inspector matches the design doc. <see cref="ToTuning"/> converts those to meters.
    /// </summary>
    [CreateAssetMenu(fileName = "Chassis", menuName = "Cinder Concern/Chassis Data")]
    public sealed class ChassisData : ScriptableObject
    {
        public const float UnrealUnitToMeters = 0.01f;

        [Header("Identity")]
        public string DisplayName = "Driftwork";
        public string ChassisID = "Driftwork";

        [Header("Legs")]
        public float MaxSpeed = 800f;
        public float Acceleration = 1500f;
        public float LegTurnRate = 90f;
        public float CorrectiveStrength = 0.85f;
        [Tooltip("Degrees. Leg facing inside this angle of the wish direction exits the corrective circle.")]
        public float AlignmentThreshold = 12f;
        [Range(0f, 1f)]
        public float MomentumRetention = 0.62f;
        [Tooltip("Turn-rate multiplier while moving slower than a quarter of MaxSpeed.")]
        public float LowSpeedPivotAssist = 1.35f;

        [Header("Torso")]
        public float TorsoTurnRate = 140f;

        [Header("Jump Jets")]
        public float JumpJetFuelDuration = 3f;
        public float JumpJetRefillTime = 5f;
        public float JumpJetSpoolUpTime = 0.3f;
        public float JumpJetVerticalThrust = 2400f;
        public float JumpJetLateralThrust = 1500f;
        public float JumpJetHoverCeiling = 500f;
        [Tooltip("Legacy. Not a climb limiter. Ceiling speed is a gravity braking curve; this value does not reduce thrust.")]
        public float JumpJetCeilingFadeBand = 100f;
        [Range(0f, 1f)]
        public float JumpJetAirControlStrength = 0.35f;

        [Header("Later phases")]
        public int HardpointCount = 3;

        public ChassisTuning ToTuning()
        {
            return new ChassisTuning
            {
                MaxSpeed = MaxSpeed * UnrealUnitToMeters,
                Acceleration = Acceleration * UnrealUnitToMeters,
                LegTurnRate = LegTurnRate,
                CorrectiveStrength = CorrectiveStrength,
                AlignmentThreshold = AlignmentThreshold,
                MomentumRetention = MomentumRetention,
                LowSpeedPivotAssist = LowSpeedPivotAssist,
                TorsoTurnRate = TorsoTurnRate,
                FuelDuration = JumpJetFuelDuration,
                RefillTime = JumpJetRefillTime,
                SpoolUpTime = JumpJetSpoolUpTime,
                VerticalThrust = JumpJetVerticalThrust * UnrealUnitToMeters,
                LateralThrust = JumpJetLateralThrust * UnrealUnitToMeters,
                HoverCeiling = JumpJetHoverCeiling * UnrealUnitToMeters,
                CeilingFadeBand = JumpJetCeilingFadeBand * UnrealUnitToMeters,
                AirControlStrength = JumpJetAirControlStrength,
            };
        }
    }

    /// <summary>Runtime copy. Linear values are meters. Angles are degrees. Durations are seconds.</summary>
    [Serializable]
    public struct ChassisTuning
    {
        public float MaxSpeed;
        public float Acceleration;
        public float LegTurnRate;
        public float CorrectiveStrength;
        public float AlignmentThreshold;
        public float MomentumRetention;
        public float LowSpeedPivotAssist;
        public float TorsoTurnRate;
        public float FuelDuration;
        public float RefillTime;
        public float SpoolUpTime;
        public float VerticalThrust;
        public float LateralThrust;
        public float HoverCeiling;
        public float CeilingFadeBand;
        public float AirControlStrength;
    }
}
