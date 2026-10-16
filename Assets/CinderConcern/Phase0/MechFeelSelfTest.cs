using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace CinderConcern.Phase0
{
    public static class MechFeelSelfTest
    {
        public static List<string> Run(ChassisData driftwork)
        {
            var failures = new List<string>();
            CheckBasis(failures);
            CheckCorrectiveCircle(failures);
            CheckAlignedThrust(failures);
            CheckAimRelativeMove(failures);
            CheckAirborneSuspendsCircle(failures);
            CheckTorsoLeadsLegs(failures);
            CheckFallThenClimb(failures);
            CheckHoverCeiling(failures);
            CheckGravityCeiling(failures);
            CheckFuel(failures);
            CheckOverdriveTightensCircle(failures);
            if (driftwork != null)
                CheckAssetConversion(failures, driftwork);
            return failures;
        }

        static void CheckBasis(List<string> failures)
        {
            ExpectClose(failures, "forward yaw 0", MechMotor.FlatForward(0f), new Vector3(0f, 0f, 1f));
            ExpectClose(failures, "right yaw 0", MechMotor.FlatRight(0f), new Vector3(1f, 0f, 0f));
            ExpectClose(failures, "forward yaw 90", MechMotor.FlatForward(90f), new Vector3(1f, 0f, 0f));
            ExpectClose(failures, "right yaw 90", MechMotor.FlatRight(90f), new Vector3(0f, 0f, -1f));

            try
            {
                foreach (float yaw in new[] { 0f, 90f, -90f, 180f, 37f })
                {
                    Vector3 engine = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                    ExpectClose(failures, "basis matches Unity yaw " + yaw.ToString(CultureInfo.InvariantCulture), MechMotor.FlatForward(yaw), engine);
                    Vector3 engineRight = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
                    ExpectClose(failures, "right matches Unity yaw " + yaw.ToString(CultureInfo.InvariantCulture), MechMotor.FlatRight(yaw), engineRight);
                }
            }
            catch (System.Security.SecurityException)
            {
                // Quaternion.Euler is a player call. The explicit yaw 0 / 90 checks above still ran.
            }
        }

        static void CheckCorrectiveCircle(List<string> failures)
        {
            var tuning = Baseline();
            tuning.CorrectiveStrength = 1f;
            MechPose pose = FullFuel(tuning);
            pose = Sim(pose, tuning, OverdriveModifiers.Identity, 0.25f, new Vector2(1f, 0f), 0f, 0f, false, true, 0f);

            if (pose.LegYaw < 18f || pose.LegYaw > 28f)
                failures.Add("corrective yaw expected near 22.5, got " + pose.LegYaw.ToString("0.0"));
            if (!(pose.PlanarVelocity.z > pose.PlanarVelocity.x + 0.4f))
                failures.Add("corrective thrust should stay on facing (+Z), velocity " + pose.PlanarVelocity);
        }

        static void CheckAlignedThrust(List<string> failures)
        {
            var tuning = Baseline();
            MechPose pose = FullFuel(tuning);
            pose.LegYaw = 90f;
            pose = Sim(pose, tuning, OverdriveModifiers.Identity, 0.4f, new Vector2(1f, 0f), 0f, 0f, false, true, 0f);
            if (pose.PlanarVelocity.x < 4f)
                failures.Add("aligned thrust should build +X speed, got " + pose.PlanarVelocity);
            if (Mathf.Abs(pose.PlanarVelocity.z) > 0.75f)
                failures.Add("aligned thrust leaked onto Z: " + pose.PlanarVelocity);
        }

        static void CheckAimRelativeMove(List<string> failures)
        {
            var tuning = Baseline();
            MechPose pose = FullFuel(tuning);
            pose.LegYaw = 90f;
            pose = Sim(pose, tuning, OverdriveModifiers.Identity, 0.3f, new Vector2(0f, 1f), 90f, 0f, false, true, 0f);
            if (pose.PlanarVelocity.x < 3f || Mathf.Abs(pose.PlanarVelocity.z) > 0.75f)
                failures.Add("aim yaw 90 + forward should move +X, got " + pose.PlanarVelocity);
        }

        static void CheckAirborneSuspendsCircle(List<string> failures)
        {
            var tuning = Baseline();
            MechPose pose = FullFuel(tuning);
            pose = Sim(pose, tuning, OverdriveModifiers.Identity, 0.4f, new Vector2(1f, 0f), 0f, 0f, true, false, 3f);
            if (Mathf.Abs(Mathf.DeltaAngle(pose.LegYaw, 0f)) > 8f)
                failures.Add("airborne legs should align to aim 0, not the strafe, yaw " + pose.LegYaw.ToString("0.0"));
        }

        static void CheckTorsoLeadsLegs(List<string> failures)
        {
            var tuning = Baseline();
            MechPose pose = FullFuel(tuning);
            pose = Sim(pose, tuning, OverdriveModifiers.Identity, 0.5f, Vector2.zero, 90f, 10f, false, true, 0f);
            if (Mathf.Abs(Mathf.DeltaAngle(pose.TorsoYaw, 90f)) > 25f)
                failures.Add("torso should acquire aim quickly, yaw " + pose.TorsoYaw.ToString("0.0"));
            if (Mathf.Abs(pose.LegYaw) > 20f)
                failures.Add("idle legs should ease toward aim slowly, yaw " + pose.LegYaw.ToString("0.0"));
            if (Mathf.Abs(pose.TorsoPitch - 10f) > 4f)
                failures.Add("torso pitch should track aim pitch, got " + pose.TorsoPitch.ToString("0.0"));
        }

        static void CheckFallThenClimb(List<string> failures)
        {
            var tuning = Baseline();
            MechPose falling = FullFuel(tuning);
            falling.VerticalVelocity = -20f;
            falling.Spool = 1f;
            falling = Sim(falling, tuning, OverdriveModifiers.Identity, 0.5f, Vector2.zero, 0f, 0f, true, false, 2f);
            if (!(falling.VerticalVelocity < -5f && falling.VerticalVelocity > -20f))
                failures.Add("jets should still be fighting the fall at 0.5s, vy " + falling.VerticalVelocity.ToString("0.00"));

            MechPose climbed = FullFuel(tuning);
            climbed.VerticalVelocity = -20f;
            climbed.Spool = 1f;
            climbed = Sim(climbed, tuning, OverdriveModifiers.Identity, 1.7f, Vector2.zero, 0f, 0f, true, false, 2f);
            if (climbed.VerticalVelocity <= 0f)
                failures.Add("jets should climb only after the fall is arrested, vy " + climbed.VerticalVelocity.ToString("0.00"));
        }

        static void CheckHoverCeiling(List<string> failures)
        {
            var tuning = Baseline();
            MechPose pose = FullFuel(tuning);
            pose.VerticalVelocity = 8f;
            pose.Spool = 1f;
            pose = Sim(pose, tuning, OverdriveModifiers.Identity, 0.05f, Vector2.zero, 0f, 0f, true, false, tuning.HoverCeiling + 0.2f);
            if (pose.VerticalVelocity > 0f)
                failures.Add("hover ceiling should kill climb, vy " + pose.VerticalVelocity.ToString("0.00"));
        }

        static void CheckGravityCeiling(List<string> failures)
        {
            float oneMeter = MechMotor.CeilingBrakeSpeed(4f, 5f);
            float expected = Mathf.Sqrt(2f * MechMotor.Gravity * 1f);
            if (Mathf.Abs(oneMeter - expected) > 0.02f)
                failures.Add("brake speed at 1 m under the ceiling should be sqrt(2gh), got " + oneMeter.ToString("0.00"));
            if (MechMotor.CeilingBrakeSpeed(5f, 5f) > 0.001f)
                failures.Add("brake speed at the ceiling should be 0");

            var grounded = Climb(24f, 5f, 0.3f, 3f, 1f / 60f, 0.2f);
            if (grounded.MinVy < -0.001f)
                failures.Add("grounded jets sank, min vy " + grounded.MinVy.ToString("0.00"));

            ClimbResult drift = Climb(24f, 5f, 0.3f, 3f, 1f / 60f, 3f);
            ClimbResult anvil = Climb(19f, 3.8f, 0.55f, 2f, 1f / 60f, 2f);
            ClimbResult sparrow = Climb(28f, 6.8f, 0.15f, 4.5f, 1f / 60f, 4.5f);
            ClimbResult driftSlow = Climb(24f, 5f, 0.3f, 3f, 0.05f, 3f);

            if (drift.Liftoff < 0f || drift.Liftoff > 0.45f)
                failures.Add("Driftwork liftoff should be near 0.3s, got " + drift.Liftoff.ToString("0.00"));
            if (drift.PeakVy < 5f)
                failures.Add("Driftwork peak climb should be a rocket, got " + drift.PeakVy.ToString("0.00"));
            if (!(sparrow.PeakVy > drift.PeakVy && drift.PeakVy > anvil.PeakVy))
                failures.Add("climb authority should be Sparrow > Driftwork > Anvil, got "
                    + sparrow.PeakVy.ToString("0.00") + " / " + drift.PeakVy.ToString("0.00") + " / " + anvil.PeakVy.ToString("0.00"));

            CheckHold(failures, "Driftwork", drift);
            CheckHold(failures, "Driftwork 20fps", driftSlow);
            CheckHold(failures, "Anvil", anvil);
            CheckHold(failures, "Sparrow", sparrow);
        }

        struct ClimbResult
        {
            public float Ceiling;
            public float Liftoff;
            public float PeakVy;
            public float PeakHeight;
            public float MinVy;
            public int ClampFrames;
            public float VyAtClamp;
        }

        static void CheckHold(List<string> failures, string name, ClimbResult climb)
        {
            if (climb.PeakHeight > climb.Ceiling + 0.02f)
                failures.Add(name + " punched through the ceiling, peak " + climb.PeakHeight.ToString("0.00"));
            if (climb.ClampFrames > 2)
                failures.Add(name + " backstop fired " + climb.ClampFrames + " times");
            if (climb.VyAtClamp > 2f)
                failures.Add(name + " backstop zeroed a large climb, vy " + climb.VyAtClamp.ToString("0.00"));
        }

        static ClimbResult Climb(float thrust, float ceiling, float spool, float fuel, float dt, float seconds)
        {
            var tuning = Baseline();
            tuning.VerticalThrust = thrust;
            tuning.HoverCeiling = ceiling;
            tuning.SpoolUpTime = spool;
            tuning.FuelDuration = fuel;
            MechPose pose = new MechPose { Fuel = fuel };
            float height = 0f;
            var result = new ClimbResult { Liftoff = -1f, MinVy = 0f, Ceiling = ceiling };
            var overdrive = OverdriveModifiers.Identity;
            int steps = Mathf.Max(1, Mathf.CeilToInt(seconds / dt));
            for (int i = 0; i < steps; i++)
            {
                if (pose.Fuel <= 0.0001f)
                    break;

                float time = (i + 1) * dt;
                float vyBefore = pose.VerticalVelocity;
                bool grounded = height < 0.15f && vyBefore <= 0.25f;
                MechMotor.Step(ref pose, tuning, overdrive, dt, Vector2.zero, 0f, 0f, true, grounded, height);
                float next = height + pose.VerticalDisplacement;
                if (next < 0f)
                    next = 0f;
                if (height <= ceiling && next >= ceiling - 0.0001f && vyBefore > result.VyAtClamp)
                    result.VyAtClamp = vyBefore;
                if (next > ceiling + 0.0001f || (height < ceiling && next >= ceiling - 0.0001f && vyBefore > 2f && pose.VerticalVelocity <= 0.05f))
                    result.ClampFrames++;
                height = next;
                if (pose.VerticalVelocity < result.MinVy)
                    result.MinVy = pose.VerticalVelocity;
                if (pose.VerticalVelocity > result.PeakVy)
                    result.PeakVy = pose.VerticalVelocity;
                if (height > result.PeakHeight)
                    result.PeakHeight = height;
                if (result.Liftoff < 0f && height > 0.2f)
                    result.Liftoff = time;
            }

            return result;
        }

        static void CheckFuel(List<string> failures)
        {
            var tuning = Baseline();
            MechPose burned = FullFuel(tuning);
            burned = Sim(burned, tuning, OverdriveModifiers.Identity, 1f, Vector2.zero, 0f, 0f, true, false, 2f);
            if (Mathf.Abs(burned.Fuel - 2f) > 0.05f)
                failures.Add("1s of jets should leave 2s fuel, got " + burned.Fuel.ToString("0.00"));

            MechPose refill = FullFuel(tuning);
            refill.Fuel = 1f;
            refill = Sim(refill, tuning, OverdriveModifiers.Identity, 1f, Vector2.zero, 0f, 0f, false, true, 0f);
            if (Mathf.Abs(refill.Fuel - 1.6f) > 0.05f)
                failures.Add("grounded refill should add 0.6s, got " + refill.Fuel.ToString("0.00"));

            MechPose air = FullFuel(tuning);
            air.Fuel = 1f;
            air = Sim(air, tuning, OverdriveModifiers.Identity, 1f, Vector2.zero, 0f, 0f, false, false, 3f);
            if (Mathf.Abs(air.Fuel - 1f) > 0.02f)
                failures.Add("fuel must not refill in the air, got " + air.Fuel.ToString("0.00"));
        }

        static void CheckOverdriveTightensCircle(List<string> failures)
        {
            var tuning = Baseline();
            tuning.CorrectiveStrength = 1f;
            MechPose normal = Sim(FullFuel(tuning), tuning, OverdriveModifiers.Identity, 0.25f, new Vector2(1f, 0f), 0f, 0f, false, true, 0f);
            var surge = OverdriveModifiers.Identity;
            surge.LegTurn = 1.6f;
            surge.MaxSpeed = 1.15f;
            MechPose boosted = Sim(FullFuel(tuning), tuning, surge, 0.25f, new Vector2(1f, 0f), 0f, 0f, false, true, 0f);
            if (boosted.LegYaw < normal.LegYaw + 8f)
                failures.Add("overdrive should tighten the circle, yaw " + boosted.LegYaw.ToString("0.0") + " vs " + normal.LegYaw.ToString("0.0"));
        }

        static void CheckAssetConversion(List<string> failures, ChassisData data)
        {
            ChassisTuning tuning = data.ToTuning();
            if (Mathf.Abs(tuning.MaxSpeed - data.MaxSpeed * ChassisData.UnrealUnitToMeters) > 0.0001f)
                failures.Add("MaxSpeed was not converted from uu to meters");
            if (Mathf.Abs(tuning.HoverCeiling - data.JumpJetHoverCeiling * ChassisData.UnrealUnitToMeters) > 0.0001f)
                failures.Add("hover ceiling was not converted from uu to meters");
            if (Mathf.Abs(tuning.LegTurnRate - data.LegTurnRate) > 0.0001f)
                failures.Add("leg turn rate should stay in degrees");
        }

        static ChassisTuning Baseline()
        {
            return new ChassisTuning
            {
                MaxSpeed = 8f,
                Acceleration = 15f,
                LegTurnRate = 90f,
                CorrectiveStrength = 0.85f,
                AlignmentThreshold = 12f,
                MomentumRetention = 0.62f,
                LowSpeedPivotAssist = 1f,
                TorsoTurnRate = 140f,
                FuelDuration = 3f,
                RefillTime = 5f,
                SpoolUpTime = 0.3f,
                VerticalThrust = 24f,
                LateralThrust = 15f,
                HoverCeiling = 5f,
                CeilingFadeBand = 1.2f,
                AirControlStrength = 0.35f,
            };
        }

        static MechPose FullFuel(ChassisTuning tuning)
        {
            return new MechPose { Fuel = tuning.FuelDuration };
        }

        static MechPose Sim(
            MechPose pose,
            ChassisTuning tuning,
            OverdriveModifiers overdrive,
            float seconds,
            Vector2 move,
            float aimYaw,
            float aimPitch,
            bool jets,
            bool grounded,
            float height)
        {
            const float dt = 0.02f;
            int steps = Mathf.RoundToInt(seconds / dt);
            for (int i = 0; i < steps; i++)
                MechMotor.Step(ref pose, tuning, overdrive, dt, move, aimYaw, aimPitch, jets, grounded, height);
            return pose;
        }

        static void ExpectClose(List<string> failures, string label, Vector3 actual, Vector3 expected)
        {
            if ((actual - expected).magnitude > 0.02f)
                failures.Add(label + " expected " + expected + " got " + actual);
        }
    }
}
