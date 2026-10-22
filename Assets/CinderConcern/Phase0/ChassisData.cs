using System;
using UnityEngine;

namespace CinderConcern.Phase0
{
    public enum WeightClass
    {
        Heavy,
        Medium,
        Light,
    }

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
        public WeightClass WeightClass = WeightClass.Medium;

        [Header("Legs")]
        public float MaxSpeed = 800f;
        [Range(0f, 1f)]
        [Tooltip("fraction of MaxSpeed available while walking backwards.")]
        public float ReverseSpeedScale = 0.65f;
        public float Acceleration = 1500f;
        public float LegTurnRate = 90f;
        public float CorrectiveStrength = 0.85f;
        [Tooltip("Degrees. Leg facing inside this angle of the wish direction exits the corrective circle.")]
        public float AlignmentThreshold = 12f;
        [Range(0f, 1f)]
        public float MomentumRetention = 0.62f;
        [Tooltip("uu/s². How fast planar speed moves toward the retention floor. 100 uu/s² = 1 m/s².")]
        public float MomentumBleedRate = 1200f;
        [Tooltip("1/s. Speed perpendicular to the stick wish decays at this rate. Not a fraction of MaxSpeed.")]
        public float LateralDecayRate = 18f;
        [Tooltip("Turn-rate multiplier while moving slower than a quarter of MaxSpeed.")]
        public float LowSpeedPivotAssist = 1.35f;

        [Header("Torso")]
        public float TorsoTurnRate = 140f;

        [Header("Jump Jets")]
        public float JumpJetFuelDuration = 3f;
        public float JumpJetRefillTime = 5f;
        public float JumpJetSpoolUpTime = 0.3f;
        [Tooltip("Seconds. Spool falls from full to zero on release and fuel-out.")]
        public float JumpJetSpoolDownTime = 0.2f;
        public float JumpJetVerticalThrust = 2400f;
        public float JumpJetLateralThrust = 1500f;
        public float JumpJetHoverCeiling = 500f;
        [Range(0f, 1f)]
        public float JumpJetAirControlStrength = 0.35f;

        [Header("Later phases")]
        public GameObject MechMeshPrefab;
        public int HardpointCount = 3;

        public ChassisTuning ToTuning()
        {
            return new ChassisTuning
            {
                MaxSpeed = MaxSpeed * UnrealUnitToMeters,
                ReverseSpeedScale = ReverseSpeedScale,
                Acceleration = Acceleration * UnrealUnitToMeters,
                LegTurnRate = LegTurnRate,
                CorrectiveStrength = CorrectiveStrength,
                AlignmentThreshold = AlignmentThreshold,
                MomentumRetention = MomentumRetention,
                MomentumBleedRate = MomentumBleedRate * UnrealUnitToMeters,
                LateralDecayRate = LateralDecayRate,
                LowSpeedPivotAssist = LowSpeedPivotAssist,
                TorsoTurnRate = TorsoTurnRate,
                WeightClass = WeightClass,
                FuelDuration = JumpJetFuelDuration,
                RefillTime = JumpJetRefillTime,
                SpoolUpTime = JumpJetSpoolUpTime,
                SpoolDownTime = JumpJetSpoolDownTime,
                VerticalThrust = JumpJetVerticalThrust * UnrealUnitToMeters,
                LateralThrust = JumpJetLateralThrust * UnrealUnitToMeters,
                HoverCeiling = JumpJetHoverCeiling * UnrealUnitToMeters,
                AirControlStrength = JumpJetAirControlStrength,
            };
        }
    }

    /// <summary>Runtime copy. Linear values are meters. Angles are degrees. Durations are seconds.</summary>
    [Serializable]
    public struct ChassisTuning
    {
        public float MaxSpeed;
        // ratio, NOT scaled by UnrealUnitToMeters
        public float ReverseSpeedScale;
        public float Acceleration;
        public float LegTurnRate;
        public float CorrectiveStrength;
        public float AlignmentThreshold;
        public float MomentumRetention;
        public float MomentumBleedRate;
        // 1/s, NOT scaled by UnrealUnitToMeters
        public float LateralDecayRate;
        public float LowSpeedPivotAssist;
        public float TorsoTurnRate;
        public WeightClass WeightClass;
        public float FuelDuration;
        public float RefillTime;
        public float SpoolUpTime;
        public float SpoolDownTime;
        public float VerticalThrust;
        public float LateralThrust;
        public float HoverCeiling;
        public float AirControlStrength;
    }
}
