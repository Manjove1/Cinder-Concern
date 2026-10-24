using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace CinderConcern.Phase0
{
    public static class MechFeelSelfTest
    {
        public static List<string> Run(IList<ChassisData> roster)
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
            CheckMissedGroundDoesNotTeleport(failures);
            CheckLandingSettle(failures);
            CheckFuel(failures);
            CheckOverdriveTightensCircle(failures);

            ChassisData driftwork = FindChassis(roster, "Driftwork");
            ChassisData anvil = FindChassis(roster, "Anvil");
            ChassisData sparrow = FindChassis(roster, "Sparrow");
            if (ReferenceEquals(driftwork, null) || ReferenceEquals(anvil, null) || ReferenceEquals(sparrow, null))
            {
                failures.Add("self-test requires the Driftwork, Anvil, and Sparrow assets");
                return failures;
            }

            CheckGravityCeiling(failures, driftwork, anvil, sparrow);
            CheckAssetConversion(failures, driftwork);
            CheckAssetConversion(failures, anvil);
            CheckAssetConversion(failures, sparrow);
            ExpectClass(failures, driftwork, WeightClass.Medium);
            ExpectClass(failures, anvil, WeightClass.Heavy);
            ExpectClass(failures, sparrow, WeightClass.Light);
            CheckIdleLegsHold(failures, driftwork);
            CheckIdleLegsHold(failures, anvil);
            CheckIdleLegsHold(failures, sparrow);
            CheckStickThreshold(failures, driftwork);
            CheckStickThreshold(failures, anvil);
            CheckStickThreshold(failures, sparrow);
            CheckIce(failures, driftwork);
            CheckIce(failures, anvil);
            CheckIce(failures, sparrow);
            CheckArc(failures, driftwork);
            CheckTurnBleed(failures, driftwork, anvil, sparrow);
            CheckReverse(failures, driftwork);
            CheckReverse(failures, anvil);
            CheckReverse(failures, sparrow);
            CheckReverseGate(failures, driftwork);
            CheckReverseGate(failures, anvil);
            CheckReverseGate(failures, sparrow);
            CheckReverseEntry(failures, driftwork);
            CheckReverseEntry(failures, anvil);
            CheckReverseEntry(failures, sparrow);
            CheckTurnaround(failures, driftwork);
            CheckTurnaround(failures, anvil);
            CheckTurnaround(failures, sparrow);
            CheckSpoolDown(failures, driftwork, anvil, sparrow);
            CheckGroundedRelease(failures, driftwork);
            CheckGroundedRelease(failures, anvil);
            CheckGroundedRelease(failures, sparrow);
            CheckSwapKeepsFuelFraction(failures);
            return failures;
        }

        static ChassisData FindChassis(IList<ChassisData> roster, string chassisId)
        {
            if (roster == null)
                return null;

            for (int i = 0; i < roster.Count; i++)
            {
                // UnityEngine.Object's == reports an asset with no native instance as null.
                if (!ReferenceEquals(roster[i], null) && roster[i].ChassisID == chassisId)
                    return roster[i];
            }

            return null;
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
            if (Mathf.Abs(Mathf.DeltaAngle(pose.ThrustYaw, pose.LegYaw)) > 12f)
                failures.Add("corrective thrust should stay on facing, thrust " + pose.ThrustYaw.ToString("0.0")
                    + " legs " + pose.LegYaw.ToString("0.0"));
            if (pose.PlanarVelocity.x <= 0.4f)
                failures.Add("corrective circle skated on +Z, velocity " + pose.PlanarVelocity);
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
            if (Mathf.Abs(pose.LegYaw) > 0.5f)
                failures.Add("idle legs must hold facing, yaw " + pose.LegYaw.ToString("0.0"));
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

        static void CheckGravityCeiling(List<string> failures, ChassisData driftwork, ChassisData anvilData, ChassisData sparrowData)
        {
            float oneMeter = MechMotor.CeilingBrakeSpeed(4f, 5f);
            float expected = Mathf.Sqrt(2f * MechMotor.Gravity * 1f);
            if (Mathf.Abs(oneMeter - expected) > 0.02f)
                failures.Add("brake speed at 1 m under the ceiling should be sqrt(2gh), got " + oneMeter.ToString("0.00"));
            if (MechMotor.CeilingBrakeSpeed(5f, 5f) > 0.001f)
                failures.Add("brake speed at the ceiling should be 0");

            ChassisTuning driftTuning = driftwork.ToTuning();
            ChassisTuning anvilTuning = anvilData.ToTuning();
            ChassisTuning sparrowTuning = sparrowData.ToTuning();

            var grounded = Climb(driftTuning, 1f / 60f, 0.2f);
            if (grounded.MinVy < -0.001f)
                failures.Add("grounded jets sank, min vy " + grounded.MinVy.ToString("0.00"));

            ClimbResult drift = Climb(driftTuning, 1f / 60f, driftTuning.FuelDuration);
            ClimbResult anvil = Climb(anvilTuning, 1f / 60f, anvilTuning.FuelDuration);
            ClimbResult sparrow = Climb(sparrowTuning, 1f / 60f, sparrowTuning.FuelDuration);
            ClimbResult driftSlow = Climb(driftTuning, 0.05f, driftTuning.FuelDuration);

            if (drift.Liftoff < 0f || drift.Liftoff > driftTuning.SpoolUpTime + 0.2f)
                failures.Add("Driftwork liftoff should track spool " + driftTuning.SpoolUpTime.ToString("0.00")
                    + "s, got " + drift.Liftoff.ToString("0.00"));
            if (drift.PeakVy < 5f)
                failures.Add("Driftwork peak climb should be a rocket, got " + drift.PeakVy.ToString("0.00"));
            if (!(sparrow.PeakVy > drift.PeakVy && drift.PeakVy > anvil.PeakVy))
                failures.Add("climb authority should be Sparrow > Driftwork > Anvil, got "
                    + sparrow.PeakVy.ToString("0.00") + " / " + drift.PeakVy.ToString("0.00") + " / " + anvil.PeakVy.ToString("0.00"));

            CheckHold(failures, driftwork.ChassisID, drift);
            CheckHold(failures, driftwork.ChassisID + " 20fps", driftSlow);
            CheckHold(failures, anvilData.ChassisID, anvil);
            CheckHold(failures, sparrowData.ChassisID, sparrow);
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

        static ClimbResult Climb(ChassisTuning tuning, float dt, float seconds)
        {
            float ceiling = tuning.HoverCeiling;
            float fuel = tuning.FuelDuration;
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

        static void CheckMissedGroundDoesNotTeleport(List<string> failures)
        {
            var tuning = Baseline();
            const float dt = 1f / 60f;

            // The old centre-ray miss returned 80. The lower backstop then subtracted ~75 m in one frame.
            MechPose sentinel = new MechPose { Fuel = tuning.FuelDuration, Spool = 1f };
            MechMotor.Step(ref sentinel, tuning, OverdriveModifiers.Identity, dt, Vector2.zero, 0f, 0f, true, false, 80f);
            if (sentinel.VerticalDisplacement < -1f || sentinel.VerticalDisplacement > 1f)
                failures.Add("ceiling backstop teleported on a far height, displacement "
                    + sentinel.VerticalDisplacement.ToString("0.00"));

            // A missed probe is no ground, not a height to subtract.
            MechPose miss = new MechPose { Fuel = tuning.FuelDuration, Spool = 1f };
            MechMotor.Step(ref miss, tuning, OverdriveModifiers.Identity, dt, Vector2.zero, 0f, 0f, true, false, -1f);
            if (miss.VerticalDisplacement < -1f || miss.VerticalDisplacement > 1f)
                failures.Add("missed ground teleported, displacement " + miss.VerticalDisplacement.ToString("0.00"));

            // Centre ray past the pillar reports the floor ~5 m down. Capsule contact still supports.
            const float ledgeProbe = 5f;
            bool supported = MechMotor.IsSupported(true, ledgeProbe, 0f);
            float motorHeight = MechMotor.HeightForMotor(supported, ledgeProbe);
            if (!supported)
                failures.Add("supported ledge was read as airborne");
            if (Mathf.Abs(motorHeight) > 0.001f)
                failures.Add("supported ledge passed the floor gap as altitude, height " + motorHeight.ToString("0.00"));
            if (MechMotor.IsSupported(false, ledgeProbe, 0f))
                failures.Add("an unsupported 5 m gap was read as grounded");
            if (MechMotor.HeightForMotor(false, -1f) >= 0f)
                failures.Add("a missed probe was treated as a height");
            if (!MechMotor.IsSupported(false, 0.1f, 0f))
                failures.Add("a near probe without capsule contact should still be grounded");
            if (MechMotor.IsSupported(true, 0f, 2f))
                failures.Add("upward speed should leave the ground");

            MechPose refill = new MechPose { Fuel = 1f };
            refill = Sim(refill, tuning, OverdriveModifiers.Identity, 1f, Vector2.zero, 0f, 0f, false, supported, motorHeight);
            if (refill.Fuel < 1.5f)
                failures.Add("supported ledge should refill fuel, got " + refill.Fuel.ToString("0.00"));

            MechPose circle = new MechPose { Fuel = tuning.FuelDuration };
            circle = Sim(circle, tuning, OverdriveModifiers.Identity, 0.25f, new Vector2(1f, 0f), 0f, 0f, false, supported, motorHeight);
            if (circle.LegYaw < 10f)
                failures.Add("supported ledge should keep the corrective circle, yaw " + circle.LegYaw.ToString("0.0"));
        }

        static void CheckLandingSettle(List<string> failures)
        {
            var tuning = Baseline();
            MechPose impact = FullFuel(tuning);
            impact.VerticalVelocity = -11.6f;
            MechMotor.Step(ref impact, tuning, OverdriveModifiers.Identity, 1f / 60f, Vector2.zero, 0f, 0f, false, true, 0f);
            if (impact.VerticalVelocity <= -11.6f)
                failures.Add("landing should ease impact speed, vy " + impact.VerticalVelocity.ToString("0.00"));
            if (Mathf.Abs(impact.VerticalVelocity - MechMotor.LandingRestVelocity) < 0.05f)
                failures.Add("landing settle assigned rest speed in one frame, vy " + impact.VerticalVelocity.ToString("0.00"));

            MechPose settled = FullFuel(tuning);
            settled.VerticalVelocity = -11.6f;
            settled = Sim(settled, tuning, OverdriveModifiers.Identity, 0.6f, Vector2.zero, 0f, 0f, false, true, 0f);
            if (Mathf.Abs(settled.VerticalVelocity - MechMotor.LandingRestVelocity) > 0.05f)
                failures.Add("landing should settle near rest speed, vy " + settled.VerticalVelocity.ToString("0.00"));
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

        struct BleedResult
        {
            public float MaxSpeed;
            public float MinSpeed;
            public float Drop;
            public float Retention;
            public float BiggestFrameDrop;
            public float FloorAtMin;
        }

        /// <summary>
        /// A 90° stick must pull velocity onto the wish, and a 0.15 stick must not coast.
        /// </summary>
        static void CheckIce(List<string> failures, ChassisData data)
        {
            ChassisTuning tuning = data.ToTuning();
            const float dt = 1f / 60f;
            OverdriveModifiers idn = OverdriveModifiers.Identity;
            string name = data.ChassisID;

            MechPose pose = new MechPose { Fuel = tuning.FuelDuration };
            for (int i = 0; i < 240; i++)
                MechMotor.Step(ref pose, tuning, idn, dt, new Vector2(0f, 1f), 0f, 0f, false, true, 0f);

            Vector3 wish = new Vector3(1f, 0f, 0f);
            float initialPerp = PerpSpeed(pose.PlanarVelocity, wish);
            float align = -1f;
            float gone = -1f;
            float distance = 0f;
            float distanceAtAlign = -1f;
            for (int i = 0; i < 180; i++)
            {
                MechMotor.Step(ref pose, tuning, idn, dt, new Vector2(1f, 0f), 0f, 0f, false, true, 0f);
                distance += pose.PlanarVelocity.magnitude * dt;
                float perp = PerpSpeed(pose.PlanarVelocity, wish);
                float angle = pose.PlanarVelocity.sqrMagnitude > 0.01f
                    ? Vector3.Angle(pose.PlanarVelocity, wish) : 0f;
                if (align < 0f && angle <= 10f)
                {
                    align = (i + 1) * dt;
                    distanceAtAlign = distance;
                }
                if (gone < 0f && perp <= initialPerp * 0.05f)
                    gone = (i + 1) * dt;
                if (pose.Turnaround)
                    failures.Add(name + " 90 took the reverse-exit yaw");
            }

            // The arc follows the legs. Driftwork is inside 1 s. Heavier legs take longer than the old corner.
            float alignLimit = name == "Anvil" ? 1.6f : 1.0f;
            if (align < 0f || align >= alignLimit)
                failures.Add(name + " 90 did not reach 10 deg in " + alignLimit.ToString("0.0")
                    + " s, t " + align.ToString("0.00") + " dist " + distanceAtAlign.ToString("0.00"));
            if (name == "Driftwork" && (distanceAtAlign < 0f || distanceAtAlign >= 12f))
                failures.Add(name + " 90 drifted " + distanceAtAlign.ToString("0.00") + " m before aligning");
            if (name == "Sparrow" && (gone < 0f || gone >= 1.2f))
                failures.Add(name + " cross-track 95% took " + gone.ToString("0.00") + " s");

            pose = new MechPose { Fuel = tuning.FuelDuration };
            for (int i = 0; i < 240; i++)
                MechMotor.Step(ref pose, tuning, idn, dt, new Vector2(0f, 1f), 0f, 0f, false, true, 0f);
            float leg = pose.LegYaw;
            for (int i = 0; i < 60; i++)
                MechMotor.Step(ref pose, tuning, idn, dt, new Vector2(0f, 0.15f), 0f, 0f, false, true, 0f);
            if (pose.PlanarVelocity.magnitude > tuning.MaxSpeed * 0.5f)
                failures.Add(name + " stick 0.15 held " + pose.PlanarVelocity.magnitude.ToString("0.00")
                    + " m/s after 1 s, half of " + tuning.MaxSpeed.ToString("0.00"));
            if (Mathf.Abs(Mathf.DeltaAngle(pose.LegYaw, leg)) > 0.5f)
                failures.Add(name + " stick 0.15 yawed the legs to " + pose.LegYaw.ToString("0.0"));
        }

        /// <summary>
        /// Corrective arc, not a stick-snap. Driftwork from cruise keeps dV on the thrust,
        /// gives up speed, and banks on the old heading. Once aligned, cross-track still dies on the wish.
        /// </summary>
        static void CheckArc(List<string> failures, ChassisData data)
        {
            ChassisTuning tuning = data.ToTuning();
            const float dt = 1f / 60f;
            OverdriveModifiers idn = OverdriveModifiers.Identity;
            string name = data.ChassisID;

            MechPose pose = new MechPose { Fuel = tuning.FuelDuration };
            for (int i = 0; i < 240; i++)
                MechMotor.Step(ref pose, tuning, idn, dt, new Vector2(0f, 1f), 0f, 0f, false, true, 0f);

            Vector3 oldForward = MechMotor.FlatForward(0f);
            Vector3 pos = Vector3.zero;
            float minSpeed = pose.PlanarVelocity.magnitude;
            float align = -1f;
            float angleAt02 = -1f;
            float worstAngle = 0f;
            for (int i = 0; i < 120; i++)
            {
                Vector3 before = pose.PlanarVelocity;
                MechMotor.Step(ref pose, tuning, idn, dt, new Vector2(1f, 0f), 0f, 0f, false, true, 0f);
                Vector3 dV = pose.PlanarVelocity - before;
                Vector3 thrust = MechMotor.FlatForward(pose.ThrustYaw);
                float ang = dV.sqrMagnitude < 1e-8f ? 0f : Vector3.Angle(dV, thrust);
                float t = (i + 1) * dt;
                // The retention walk owns the opening frames and points dV backward even with no shed.
                // Once that walk has landed, the arc itself has to stay with the thrust.
                if (t >= 0.18f - 0.0001f && t <= 0.4f + 0.0001f && ang > worstAngle)
                    worstAngle = ang;
                if (t >= 0.2f - 0.0001f && t <= 0.2f + 0.0001f)
                    angleAt02 = ang;
                float speed = pose.PlanarVelocity.magnitude;
                if (speed < minSpeed)
                    minSpeed = speed;
                pos += pose.PlanarVelocity * dt;
                float velAng = speed > 0.05f ? Vector3.Angle(pose.PlanarVelocity, new Vector3(1f, 0f, 0f)) : 0f;
                if (align < 0f && velAng <= 10f)
                    align = t;
            }

            float bank = Mathf.Abs(Vector3.Dot(pos, oldForward));
            if (worstAngle >= 60f)
                failures.Add(name + " 90 dV left the thrust, worst " + worstAngle.ToString("0.0")
                    + " deg, at 0.2 s " + angleAt02.ToString("0.0"));
            if (!(minSpeed < tuning.MaxSpeed * 0.90f))
                failures.Add(name + " 90 held speed, min " + minSpeed.ToString("0.00")
                    + " of " + tuning.MaxSpeed.ToString("0.00"));
            if (align < 0f || align >= 1.0f)
                failures.Add(name + " 90 align " + align.ToString("0.00") + " s");
            if (bank <= 1.5f)
                failures.Add(name + " 90 bank " + bank.ToString("0.00") + " m");

            pose = new MechPose { Fuel = tuning.FuelDuration };
            pos = Vector3.zero;
            for (int i = 0; i < 60; i++)
            {
                MechMotor.Step(ref pose, tuning, idn, dt, new Vector2(1f, 0f), 0f, 0f, false, true, 0f);
                pos += pose.PlanarVelocity * dt;
            }

            float restBank = Mathf.Abs(Vector3.Dot(pos, oldForward));
            if (restBank <= 1.2f)
                failures.Add(name + " standstill bank " + restBank.ToString("0.00") + " m");

            pose = new MechPose { Fuel = tuning.FuelDuration };
            for (int i = 0; i < 240; i++)
                MechMotor.Step(ref pose, tuning, idn, dt, new Vector2(0f, 1f), 0f, 0f, false, true, 0f);
            float offset = tuning.AlignmentThreshold * 0.5f;
            Vector3 wish = MechMotor.FlatForward(offset);
            Vector3 crossed = MechMotor.FlatForward(offset + 40f) * tuning.MaxSpeed;
            pose.PlanarVelocity = crossed;
            float perpBefore = PerpSpeed(pose.PlanarVelocity, wish);
            Vector2 stick = new Vector2(Mathf.Sin(offset * Mathf.Deg2Rad), Mathf.Cos(offset * Mathf.Deg2Rad));
            for (int i = 0; i < 30; i++)
                MechMotor.Step(ref pose, tuning, idn, dt, stick, 0f, 0f, false, true, 0f);
            float perpAfter = PerpSpeed(pose.PlanarVelocity, wish);
            if (!(perpAfter < perpBefore * 0.25f))
                failures.Add(name + " aligned offset skated, perp " + perpBefore.ToString("0.00")
                    + " to " + perpAfter.ToString("0.00"));
        }

        static float PerpSpeed(Vector3 velocity, Vector3 axis)
        {
            return (velocity - Vector3.Project(velocity, axis)).magnitude;
        }

        static void CheckTurnBleed(List<string> failures, ChassisData driftwork, ChassisData anvilData, ChassisData sparrowData)
        {
            BleedResult drift = MeasureReversal(driftwork.ToTuning());
            BleedResult anvil = MeasureReversal(anvilData.ToTuning());
            BleedResult sparrow = MeasureReversal(sparrowData.ToTuning());
            RequireDip(failures, driftwork.ChassisID, drift);
            RequireDip(failures, anvilData.ChassisID, anvil);
            RequireDip(failures, sparrowData.ChassisID, sparrow);

            ChassisTuning driftBare = driftwork.ToTuning();
            ChassisTuning anvilBare = anvilData.ToTuning();
            ChassisTuning sparrowBare = sparrowData.ToTuning();
            driftBare.LateralDecayRate = 0f;
            anvilBare.LateralDecayRate = 0f;
            sparrowBare.LateralDecayRate = 0f;
            BleedResult driftFloor = MeasureReversal(driftBare);
            BleedResult anvilFloor = MeasureReversal(anvilBare);
            BleedResult sparrowFloor = MeasureReversal(sparrowBare);
            RequireSpread(failures, driftwork.ChassisID, driftFloor);
            RequireSpread(failures, anvilData.ChassisID, anvilFloor);
            RequireSpread(failures, sparrowData.ChassisID, sparrowFloor);

            if (!(anvilFloor.Drop > sparrowFloor.Drop))
                failures.Add("Anvil should bleed more speed than Sparrow on a 90, drops "
                    + anvilFloor.Drop.ToString("0.00") + " vs " + sparrowFloor.Drop.ToString("0.00"));

            if (!(anvil.Retention < drift.Retention && drift.Retention < sparrow.Retention))
            {
                failures.Add("shipped retention should be Anvil < Driftwork < Sparrow so heavy bleeds most, got "
                    + anvil.Retention.ToString("0.00") + " / " + drift.Retention.ToString("0.00") + " / " + sparrow.Retention.ToString("0.00"));
                return;
            }

            if (!(anvilFloor.Drop > driftFloor.Drop && driftFloor.Drop > sparrowFloor.Drop))
                failures.Add("lower MomentumRetention should bleed more, drops Anvil/Driftwork/Sparrow "
                    + anvilFloor.Drop.ToString("0.00") + " / " + driftFloor.Drop.ToString("0.00") + " / " + sparrowFloor.Drop.ToString("0.00"));

            ExpectRetentionDrop(failures, anvilData.ChassisID, anvilFloor);
            ExpectRetentionDrop(failures, driftwork.ChassisID, driftFloor);
            ExpectRetentionDrop(failures, sparrowData.ChassisID, sparrowFloor);
        }

        static void RequireDip(List<string> failures, string name, BleedResult bleed)
        {
            if (!(bleed.MinSpeed < bleed.MaxSpeed - 0.05f))
                failures.Add(name + " 90 should drop below MaxSpeed " + bleed.MaxSpeed.ToString("0.00")
                    + ", min " + bleed.MinSpeed.ToString("0.00"));
        }

        static void RequireSpread(List<string> failures, string name, BleedResult bleed)
        {
            // 15 m/s² is 0.25 m/s at 60 Hz. Float division lands a hair over the literal.
            if (bleed.BiggestFrameDrop > 0.25f + 0.001f)
                failures.Add(name + " 90 bled " + bleed.BiggestFrameDrop.ToString("0.00")
                    + " m/s in one 60 Hz frame; the retention floor must be approached, not clamped");
        }

        static void ExpectRetentionDrop(List<string> failures, string name, BleedResult bleed)
        {
            // The circle closes the angle while speed is still walking down, so the floor is the one at the bottom.
            if (Mathf.Abs(bleed.MinSpeed - bleed.FloorAtMin) > 0.08f)
                failures.Add(name + " 90 min should sit on the retention floor, floor " + bleed.FloorAtMin.ToString("0.00")
                    + " got " + bleed.MinSpeed.ToString("0.00"));
        }

        static BleedResult MeasureReversal(ChassisTuning tuning)
        {
            MechPose pose = new MechPose { Fuel = tuning.FuelDuration };
            OverdriveModifiers id = OverdriveModifiers.Identity;
            const float dt = 1f / 60f;
            for (int i = 0; i < 240; i++)
                MechMotor.Step(ref pose, tuning, id, dt, new Vector2(1f, 0f), 0f, 0f, false, true, 0f);

            float prev = pose.PlanarVelocity.magnitude;
            float min = prev;
            float biggest = 0f;
            float floorAtMin = 0f;
            Vector3 wishDir = MechMotor.FlatForward(0f);
            for (int i = 0; i < 180; i++)
            {
                MechMotor.Step(ref pose, tuning, id, dt, new Vector2(0f, 1f), 0f, 0f, false, true, 0f);
                float speed = pose.PlanarVelocity.magnitude;
                float frameDrop = prev - speed;
                if (frameDrop > biggest)
                    biggest = frameDrop;
                if (speed < min)
                {
                    min = speed;
                    float alignment = speed > 0.0001f ? Vector3.Dot(pose.PlanarVelocity / speed, wishDir) : 1f;
                    float opposition = Mathf.Clamp01((1f - alignment) * 0.5f);
                    float keep = Mathf.Lerp(1f, Mathf.Clamp01(tuning.MomentumRetention), opposition);
                    floorAtMin = tuning.MaxSpeed * keep;
                }
                prev = speed;
            }

            return new BleedResult
            {
                MaxSpeed = tuning.MaxSpeed,
                MinSpeed = min,
                Drop = tuning.MaxSpeed - min,
                Retention = tuning.MomentumRetention,
                BiggestFrameDrop = biggest,
                FloorAtMin = floorAtMin,
            };
        }

        static void CheckIdleLegsHold(List<string> failures, ChassisData data)
        {
            ChassisTuning tuning = data.ToTuning();
            MechPose pose = new MechPose { Fuel = tuning.FuelDuration };
            pose = Sim(pose, tuning, OverdriveModifiers.Identity, 0.5f, Vector2.zero, 90f, 0f, false, true, 0f);
            if (Mathf.Abs(pose.LegYaw) > 0.5f)
                failures.Add(data.ChassisID + " idle legs must hold facing, yaw " + pose.LegYaw.ToString("0.0"));
        }

        /// <summary>
        /// A stick just under 0.20 brakes by a slice of Acceleration, not the whole step.
        /// Rest still spends one full step. Legs do not yaw toward a side wish in that band.
        /// </summary>
        static void CheckStickThreshold(List<string> failures, ChassisData data)
        {
            ChassisTuning tuning = data.ToTuning();
            const float dt = 1f / 60f;
            float budget = tuning.Acceleration * dt;

            MechPose pose = CruiseForward(tuning, dt);
            float leg = pose.LegYaw;
            float before = pose.PlanarVelocity.magnitude;
            MechMotor.Step(ref pose, tuning, OverdriveModifiers.Identity, dt, new Vector2(0.19f, 0f), 0f, 0f, false, true, 0f);
            float drop = before - pose.PlanarVelocity.magnitude;
            if (drop > budget * 0.25f)
                failures.Add(data.ChassisID + " crossing 0.20 dropped " + drop.ToString("0.000")
                    + " m/s in one frame, budget " + budget.ToString("0.000"));
            if (Mathf.Abs(Mathf.DeltaAngle(pose.LegYaw, leg)) > 0.5f)
                failures.Add(data.ChassisID + " sub-threshold stick yawed the legs to " + pose.LegYaw.ToString("0.0"));

            pose = CruiseForward(tuning, dt);
            before = pose.PlanarVelocity.magnitude;
            MechMotor.Step(ref pose, tuning, OverdriveModifiers.Identity, dt, Vector2.zero, 90f, 0f, false, true, 0f);
            float idleDrop = before - pose.PlanarVelocity.magnitude;
            if (idleDrop > budget + 0.001f || idleDrop < budget - 0.001f)
                failures.Add(data.ChassisID + " rest brake " + idleDrop.ToString("0.000")
                    + " left the one-frame budget " + budget.ToString("0.000"));
            if (Mathf.Abs(pose.LegYaw) > 0.5f)
                failures.Add(data.ChassisID + " rest stick yawed the legs to " + pose.LegYaw.ToString("0.0"));
        }

        static MechPose CruiseForward(ChassisTuning tuning, float dt)
        {
            MechPose pose = new MechPose { Fuel = tuning.FuelDuration };
            for (int i = 0; i < 240; i++)
                MechMotor.Step(ref pose, tuning, OverdriveModifiers.Identity, dt, new Vector2(0f, 1f), 0f, 0f, false, true, 0f);
            return pose;
        }

        static void CheckReverse(List<string> failures, ChassisData data)
        {
            ChassisTuning tuning = data.ToTuning();
            OverdriveModifiers id = OverdriveModifiers.Identity;
            const float dt = 1f / 60f;
            MechPose pose = new MechPose { Fuel = tuning.FuelDuration };
            for (int i = 0; i < 240; i++)
                MechMotor.Step(ref pose, tuning, id, dt, new Vector2(0f, 1f), 0f, 0f, false, true, 0f);

            float leg = pose.LegYaw;
            if (Mathf.Abs(leg) > 1f)
                failures.Add(data.ChassisID + " forward run yawed the legs to " + leg.ToString("0.0"));

            float min = pose.PlanarVelocity.magnitude;
            float prevSpeed = min;
            float worstDrop = 0f;
            for (int i = 0; i < 240; i++)
            {
                MechMotor.Step(ref pose, tuning, id, dt, new Vector2(0f, -1f), 0f, 0f, false, true, 0f);
                float speed = pose.PlanarVelocity.magnitude;
                if (speed < min)
                    min = speed;
                float drop = prevSpeed - speed;
                if (drop > worstDrop)
                    worstDrop = drop;
                prevSpeed = speed;
            }

            if (Mathf.Abs(Mathf.DeltaAngle(pose.LegYaw, leg)) > 0.5f)
                failures.Add(data.ChassisID + " reverse yawed the legs to " + pose.LegYaw.ToString("0.0"));
            if (min > 0.5f)
                failures.Add(data.ChassisID + " reverse did not pass through zero, min " + min.ToString("0.00"));

            Vector3 back = -MechMotor.FlatForward(pose.LegYaw);
            float align = pose.PlanarVelocity.sqrMagnitude > 0.01f
                ? Vector3.Dot(pose.PlanarVelocity.normalized, back)
                : 0f;
            if (align < 0.98f)
                failures.Add(data.ChassisID + " reverse velocity should oppose facing, alignment " + align.ToString("0.00"));

            float cap = tuning.MaxSpeed * tuning.ReverseSpeedScale;
            float settled = pose.PlanarVelocity.magnitude;
            if (settled > cap + 0.05f)
                failures.Add(data.ChassisID + " reverse settled " + settled.ToString("0.00")
                    + " exceeded cap " + cap.ToString("0.00"));
            if (settled < cap - 0.2f)
                failures.Add(data.ChassisID + " reverse settled " + settled.ToString("0.00")
                    + " did not reach cap " + cap.ToString("0.00"));
            float budget = tuning.Acceleration * dt + 0.001f;
            if (worstDrop > budget)
                failures.Add(data.ChassisID + " reverse entry dropped " + worstDrop.ToString("0.000")
                    + " m/s in one frame, budget " + budget.ToString("0.000"));

            float legBeforeResume = pose.LegYaw;
            for (int i = 0; i < 20; i++)
                MechMotor.Step(ref pose, tuning, id, dt, new Vector2(1f, 0f), 0f, 0f, false, true, 0f);
            if (Mathf.Abs(Mathf.DeltaAngle(pose.LegYaw, legBeforeResume)) < 5f)
                failures.Add(data.ChassisID + " a 90 degree wish should resume the corrective circle, yaw "
                    + pose.LegYaw.ToString("0.0"));
        }

        /// <summary>
        /// Reverse is wish-versus-legs, with a band, and the legs can creep.
        /// aim 45° with the stick fully back must reverse from rest and from a forward run.
        /// A latched reverse stays reversing when the camera offsets to 45°.
        /// Lateral stick must change heading within 1 s.
        /// </summary>
        static void CheckReverseGate(List<string> failures, ChassisData data)
        {
            ChassisTuning tuning = data.ToTuning();
            const float dt = 1f / 60f;
            OverdriveModifiers idn = OverdriveModifiers.Identity;
            string name = data.ChassisID;

            MechPose pose = new MechPose { Fuel = tuning.FuelDuration };
            for (int i = 0; i < 180; i++)
                MechMotor.Step(ref pose, tuning, idn, dt, new Vector2(0f, -1f), 45f, 0f, false, true, 0f);
            float backAlign = PlanarAlign(pose.PlanarVelocity, -MechMotor.FlatForward(pose.LegYaw));
            float alongLegs = pose.PlanarVelocity.sqrMagnitude > 0.01f
                ? Vector3.Dot(pose.PlanarVelocity.normalized, MechMotor.FlatForward(pose.LegYaw))
                : 0f;
            if (!pose.Reversing || backAlign < 0.9f || alongLegs > 0f)
                failures.Add(name + " aim 45 pure back walked forward, align " + backAlign.ToString("0.00")
                    + " along " + alongLegs.ToString("0.00") + " reversing " + pose.Reversing);

            pose = new MechPose { Fuel = tuning.FuelDuration };
            Vector2 legBack = StickToward(180f, 45f);
            for (int i = 0; i < 180; i++)
                MechMotor.Step(ref pose, tuning, idn, dt, legBack, 45f, 0f, false, true, 0f);
            float legAlign = PlanarAlign(pose.PlanarVelocity, -MechMotor.FlatForward(pose.LegYaw));
            if (!pose.Reversing || legAlign < 0.9f)
                failures.Add(name + " aim 45 leg-back walked forward, align " + legAlign.ToString("0.00")
                    + " reversing " + pose.Reversing);

            pose = new MechPose { Fuel = tuning.FuelDuration };
            for (int i = 0; i < 90; i++)
                MechMotor.Step(ref pose, tuning, idn, dt, new Vector2(0f, -1f), 0f, 0f, false, true, 0f);
            for (int i = 0; i < 60; i++)
                MechMotor.Step(ref pose, tuning, idn, dt, new Vector2(0f, -1f), 45f, 0f, false, true, 0f);
            float alongStart = Vector3.Dot(pose.PlanarVelocity, MechMotor.FlatForward(pose.LegYaw));
            if (!pose.Reversing || alongStart > 0f)
                failures.Add(name + " aim 45 camera offset left reverse, along " + alongStart.ToString("0.00"));

            pose = new MechPose { Fuel = tuning.FuelDuration };
            for (int i = 0; i < 90; i++)
                MechMotor.Step(ref pose, tuning, idn, dt, new Vector2(0f, -1f), 0f, 0f, false, true, 0f);
            Vector2 lateral = new Vector2(1f, -1f);
            Vector3 wish = StickWorld(lateral, 0f);
            float errorBefore = HeadingError(pose.PlanarVelocity, wish);
            float legBefore = pose.LegYaw;
            for (int i = 0; i < 24; i++)
                MechMotor.Step(ref pose, tuning, idn, dt, lateral, 0f, 0f, false, true, 0f);
            float signedEarly = Mathf.DeltaAngle(legBefore, pose.LegYaw);
            float yawEarly = Mathf.Abs(signedEarly);
            if (name == "Driftwork")
            {
                // 0.7× of 90°/s is 25° in 0.4 s. Full rate is 36°. The old 0.4× creep is 14°.
                if (yawEarly > 32f)
                    failures.Add(name + " reverse steer used the full circle, yaw " + yawEarly.ToString("0.0"));
                if (yawEarly < 20f)
                    failures.Add(name + " reverse steer still creeping at 0.4×, yaw " + yawEarly.ToString("0.0"));
                if (signedEarly > -20f)
                    failures.Add(name + " reverse steer yawed toward the wish, signed " + signedEarly.ToString("0.0"));
            }

            for (int i = 0; i < 36; i++)
                MechMotor.Step(ref pose, tuning, idn, dt, lateral, 0f, 0f, false, true, 0f);
            float errorAfter = HeadingError(pose.PlanarVelocity, wish);
            float yawed = Mathf.Abs(Mathf.DeltaAngle(legBefore, pose.LegYaw));
            if (yawed < 10f)
                failures.Add(name + " lateral reverse left the heading pinned, yaw " + yawed.ToString("0.0"));
            if (errorAfter > errorBefore - 8f)
                failures.Add(name + " lateral reverse heading error " + errorAfter.ToString("0.0")
                    + " did not close from " + errorBefore.ToString("0.0"));
            if (name == "Driftwork" && yawed > 70f)
                failures.Add(name + " reverse steer used the full circle, yaw " + yawed.ToString("0.0"));

            CheckGateSide(failures, name, tuning, true);
            CheckGateSide(failures, name, tuning, false);

            pose = new MechPose { Fuel = tuning.FuelDuration };
            for (int i = 0; i < 180; i++)
                MechMotor.Step(ref pose, tuning, idn, dt, new Vector2(0f, 1f), 0f, 0f, false, true, 0f);
            float yawBefore = pose.ThrustYaw;
            Vector3 run = pose.PlanarVelocity;
            float runSpeed = run.magnitude;
            Vector3 runDir = runSpeed > 0.01f ? run / runSpeed : MechMotor.FlatForward(pose.LegYaw);
            MechMotor.Step(ref pose, tuning, idn, dt, new Vector2(0f, -1f), 45f, 0f, false, true, 0f);
            float cameraJump = Mathf.Abs(Mathf.DeltaAngle(yawBefore, pose.ThrustYaw));
            if (!pose.Reversing)
                failures.Add(name + " aim 45 back from a run did not enter reverse");
            if (cameraJump > 60.5f)
                failures.Add(name + " aim 45 enter flipped thrust " + cameraJump.ToString("0.0") + " deg");
            float runBefore = Vector3.Dot(run, runDir);
            float runAfter = Vector3.Dot(pose.PlanarVelocity, runDir);
            float cameraReversal = runBefore - runAfter;
            if (cameraReversal > tuning.Acceleration * dt + 0.05f)
                failures.Add(name + " aim 45 enter reversed " + cameraReversal.ToString("0.000")
                    + " in one frame, budget " + (tuning.Acceleration * dt).ToString("0.000"));
        }

        static void CheckGateSide(List<string> failures, string name, ChassisTuning tuning, bool enter)
        {
            const float dt = 1f / 60f;
            OverdriveModifiers idn = OverdriveModifiers.Identity;
            MechPose pose = new MechPose { Fuel = tuning.FuelDuration };
            if (enter)
            {
                for (int i = 0; i < 180; i++)
                    MechMotor.Step(ref pose, tuning, idn, dt, new Vector2(0f, 1f), 0f, 0f, false, true, 0f);
            }
            else
            {
                for (int i = 0; i < 180; i++)
                    MechMotor.Step(ref pose, tuning, idn, dt, new Vector2(0f, -1f), 0f, 0f, false, true, 0f);
            }

            float thrustBefore = pose.ThrustYaw;
            Vector3 travel = pose.PlanarVelocity;
            float travelSpeed = travel.magnitude;
            Vector3 travelDir = travelSpeed > 0.01f ? travel / travelSpeed : MechMotor.FlatForward(pose.LegYaw);
            Vector2 stick = StickToward(enter ? 150f : 100f, 0f);
            MechMotor.Step(ref pose, tuning, idn, dt, stick, 0f, 0f, false, true, 0f);

            float jumped = Mathf.Abs(Mathf.DeltaAngle(thrustBefore, pose.ThrustYaw));
            if (jumped > 60.5f)
                failures.Add(name + (enter ? " enter" : " exit") + " flipped thrust " + jumped.ToString("0.0") + " deg");

            float alongBefore = Vector3.Dot(travel, travelDir);
            float alongAfter = Vector3.Dot(pose.PlanarVelocity, travelDir);
            float reversal = alongBefore - alongAfter;
            float budget = tuning.Acceleration * dt;
            // Exit lands on the circle, which may shed cross-track in the same step as the thrust slew.
            float shed = travelSpeed * (1f - Mathf.Exp(-Mathf.Max(0f, tuning.LateralDecayRate) * dt));
            if (reversal > budget + shed + 0.05f)
                failures.Add(name + (enter ? " enter" : " exit") + " reversed " + reversal.ToString("0.000")
                    + " in one frame, budget " + (budget + shed).ToString("0.000"));
        }

        static Vector2 StickToward(float worldYaw, float aimYaw)
        {
            Vector3 wish = MechMotor.FlatForward(worldYaw);
            return new Vector2(
                Vector3.Dot(wish, MechMotor.FlatRight(aimYaw)),
                Vector3.Dot(wish, MechMotor.FlatForward(aimYaw)));
        }

        static Vector3 StickWorld(Vector2 move, float aimYaw)
        {
            return MechMotor.FlatForward(aimYaw) * move.y + MechMotor.FlatRight(aimYaw) * move.x;
        }

        static float PlanarAlign(Vector3 velocity, Vector3 dir)
        {
            if (velocity.sqrMagnitude < 0.0001f || dir.sqrMagnitude < 0.0001f)
                return 0f;
            return Vector3.Dot(velocity.normalized, dir.normalized);
        }

        static float HeadingError(Vector3 velocity, Vector3 wish)
        {
            if (velocity.sqrMagnitude < 0.0001f || wish.sqrMagnitude < 0.0001f)
                return 180f;
            return Vector3.Angle(velocity, wish);
        }

        /// <summary>
        /// A sideways velocity is not a reverse. The cap applies only once the velocity is
        /// substantially opposite the legs, and the walk down to it is one acceleration step.
        /// </summary>
        static void CheckReverseEntry(List<string> failures, ChassisData data)
        {
            ChassisTuning tuning = data.ToTuning();
            const float dt = 1f / 60f;
            float budget = tuning.Acceleration * dt + 0.001f;
            string name = data.ChassisID;

            MechPose side = new MechPose
            {
                Fuel = tuning.FuelDuration,
                Reversing = true,
                ThrustYaw = 180f,
                PlanarVelocity = MechMotor.FlatForward(90f) * tuning.MaxSpeed,
            };
            float sideBefore = side.PlanarVelocity.magnitude;
            MechMotor.Step(ref side, tuning, OverdriveModifiers.Identity, dt, new Vector2(0f, -1f), 0f, 0f, false, true, 0f);
            float sideDrop = sideBefore - side.PlanarVelocity.magnitude;
            if (sideDrop > budget)
                failures.Add(name + " sideways reverse entry dropped " + sideDrop.ToString("0.000")
                    + " m/s in one frame, budget " + budget.ToString("0.000"));
            float cap = tuning.MaxSpeed * tuning.ReverseSpeedScale;
            if (side.PlanarVelocity.magnitude < cap + 1f)
                failures.Add(name + " sideways reverse entry clamped to " + side.PlanarVelocity.magnitude.ToString("0.00")
                    + ", cap " + cap.ToString("0.00"));

            // Just short of 120° off the legs: along/speed = -0.45, still not a reverse.
            float angle = Mathf.Acos(-0.45f) * Mathf.Rad2Deg;
            MechPose near = new MechPose
            {
                Fuel = tuning.FuelDuration,
                Reversing = true,
                ThrustYaw = 180f,
                PlanarVelocity = MechMotor.FlatForward(angle) * tuning.MaxSpeed,
            };
            float nearBefore = near.PlanarVelocity.magnitude;
            MechMotor.Step(ref near, tuning, OverdriveModifiers.Identity, dt, new Vector2(0f, -1f), 0f, 0f, false, true, 0f);
            float nearDrop = nearBefore - near.PlanarVelocity.magnitude;
            if (nearDrop > budget)
                failures.Add(name + " near-side reverse entry dropped " + nearDrop.ToString("0.000")
                    + " m/s in one frame, budget " + budget.ToString("0.000"));

            MechPose back = new MechPose
            {
                Fuel = tuning.FuelDuration,
                Reversing = true,
                ThrustYaw = 180f,
                PlanarVelocity = -MechMotor.FlatForward(0f) * tuning.MaxSpeed,
            };
            float backBefore = back.PlanarVelocity.magnitude;
            MechMotor.Step(ref back, tuning, OverdriveModifiers.Identity, dt, new Vector2(0f, -1f), 0f, 0f, false, true, 0f);
            float backDrop = backBefore - back.PlanarVelocity.magnitude;
            if (backDrop > budget)
                failures.Add(name + " backward reverse cap dropped " + backDrop.ToString("0.000")
                    + " m/s in one frame, budget " + budget.ToString("0.000"));
            float expected = Mathf.Min(budget, backBefore - cap);
            if (backBefore > cap + 0.5f && backDrop < expected - 0.02f)
                failures.Add(name + " backward reverse cap only dropped " + backDrop.ToString("0.000")
                    + ", expected about " + expected.ToString("0.000"));
        }

        /// <summary>
        /// Back-step, then stick forward. Velocity yaws toward the wish instead of sitting on 180°.
        /// BleedHeading must not refill speed while the stick still opposes that velocity.
        /// </summary>
        static void CheckTurnaround(List<string> failures, ChassisData data)
        {
            ChassisTuning tuning = data.ToTuning();
            const float dt = 1f / 60f;
            OverdriveModifiers idn = OverdriveModifiers.Identity;
            string name = data.ChassisID;

            MechPose pose = new MechPose { Fuel = tuning.FuelDuration };
            for (int i = 0; i < 240; i++)
                MechMotor.Step(ref pose, tuning, idn, dt, new Vector2(0f, -1f), 0f, 0f, false, true, 0f);

            Vector3 wish = MechMotor.FlatForward(0f);
            float speed0 = pose.PlanarVelocity.magnitude;
            Vector3 pos = Vector3.zero;
            float worstBack = 0f;
            float tForward = -1f;
            float speedAtForward = speed0;
            bool raised = false;
            for (int i = 0; i < 120; i++)
            {
                float before = pose.PlanarVelocity.magnitude;
                float align = before > 0.0001f ? Vector3.Dot(pose.PlanarVelocity / before, wish) : 1f;
                float thrustGap = Mathf.Abs(Mathf.DeltaAngle(pose.ThrustYaw, 0f));
                MechMotor.Step(ref pose, tuning, idn, dt, new Vector2(0f, 1f), 0f, 0f, false, true, 0f);
                pos += pose.PlanarVelocity * dt;
                if (pos.z < worstBack)
                    worstBack = pos.z;
                // Thrust slews onto the wish over a few frames. Once it is there, an opposing
                // stick must not gain speed — that gain would be BleedHeading refilling the floor.
                if (align < -0.5f && thrustGap < 15f && pose.PlanarVelocity.magnitude > before + 0.001f)
                    raised = true;
                if (tForward < 0f && Vector3.Dot(pose.PlanarVelocity, wish) > 0f)
                {
                    tForward = (i + 1) * dt;
                    speedAtForward = pose.PlanarVelocity.magnitude;
                    break;
                }
            }

            if (tForward < 0f || tForward >= 0.6f)
                failures.Add(name + " 180 forward motion at " + tForward.ToString("0.00") + " s");
            if (name == "Driftwork" && -worstBack >= 3f)
                failures.Add(name + " 180 backed up " + (-worstBack).ToString("0.00") + " m");
            if (tForward > 0f)
            {
                float net = (speed0 - speedAtForward) / tForward;
                if (net < tuning.Acceleration * 0.5f - 0.01f)
                    failures.Add(name + " 180 net decel " + net.ToString("0.00")
                        + " m/s², half of " + tuning.Acceleration.ToString("0.00"));
            }

            if (raised)
                failures.Add(name + " speed rose while the stick opposed velocity");

            // Below the retention floor, thrust already aimed at the wish. Bleed must not refill.
            float slow = tuning.MaxSpeed * tuning.MomentumRetention * 0.5f;
            MechPose coast = new MechPose
            {
                Fuel = tuning.FuelDuration,
                ThrustYaw = 0f,
                PlanarVelocity = -wish * slow,
            };
            float coastBefore = coast.PlanarVelocity.magnitude;
            MechMotor.Step(ref coast, tuning, idn, dt, new Vector2(0f, 1f), 0f, 0f, false, true, 0f);
            if (coast.PlanarVelocity.magnitude > coastBefore + 0.001f)
                failures.Add(name + " BleedHeading raised " + coastBefore.ToString("0.00")
                    + " to " + coast.PlanarVelocity.magnitude.ToString("0.00") + " against the stick");
        }

        static void CheckSpoolDown(List<string> failures, ChassisData driftwork, ChassisData anvilData, ChassisData sparrowData)
        {
            CheckSpoolRamp(failures, driftwork.ToTuning(), true);
            CheckSpoolRamp(failures, anvilData.ToTuning(), true);
            CheckSpoolRamp(failures, sparrowData.ToTuning(), true);
            CheckSpoolRamp(failures, driftwork.ToTuning(), false);
            CheckSpoolRamp(failures, anvilData.ToTuning(), false);
            CheckSpoolRamp(failures, sparrowData.ToTuning(), false);

            var fast = Baseline();
            fast.SpoolDownTime = 0.15f;
            var slow = Baseline();
            slow.SpoolDownTime = 0.25f;
            float fastTime = TimeUntilSpoolClear(fast, true);
            float slowTime = TimeUntilSpoolClear(slow, true);
            if (!(fastTime < slowTime - 0.05f))
                failures.Add("spool-down should follow SpoolDownTime, 0.15s took " + fastTime.ToString("0.00")
                    + " and 0.25s took " + slowTime.ToString("0.00"));
        }

        static void CheckGroundedRelease(List<string> failures, ChassisData data)
        {
            ChassisTuning tuning = data.ToTuning();
            const float dt = 1f / 60f;
            float peak = ReleasePeak(tuning, 0f);
            if (peak >= 0.02f)
                failures.Add(data.ChassisID + " grounded release hopped " + peak.ToString("0.000") + " m");

            float hot = ReleasePeak(tuning, 0.24f);
            if (hot >= 0.02f)
                failures.Add(data.ChassisID + " grounded release carried climb into a hop " + hot.ToString("0.000") + " m");

            var pose = new MechPose { Fuel = tuning.FuelDuration, Spool = 1f };
            MechMotor.Step(ref pose, tuning, OverdriveModifiers.Identity, dt, Vector2.zero, 0f, 0f, false, true, 0f);
            if (pose.Spool <= 0.0001f)
                failures.Add(data.ChassisID + " grounded release cut spool");
            if (pose.Spool > 0.98f)
                failures.Add(data.ChassisID + " grounded release did not ramp spool, spool " + pose.Spool.ToString("0.00"));
            if (pose.VerticalDisplacement > 0.0001f)
                failures.Add(data.ChassisID + " grounded release displaced up " + pose.VerticalDisplacement.ToString("0.000"));
        }

        static float ReleasePeak(ChassisTuning tuning, float initialVy)
        {
            const float dt = 1f / 60f;
            var pose = new MechPose { Fuel = tuning.FuelDuration, Spool = 1f, VerticalVelocity = initialVy };
            float height = 0f;
            float peak = 0f;
            for (int i = 0; i < 60; i++)
            {
                bool capsule = height <= 0.02f;
                float probed = height > 0f ? height : 0f;
                bool supported = MechMotor.IsSupported(capsule, probed, pose.VerticalVelocity);
                float motorHeight = MechMotor.HeightForMotor(supported, probed);
                MechMotor.Step(ref pose, tuning, OverdriveModifiers.Identity, dt, Vector2.zero, 0f, 0f, false, supported, motorHeight);
                height += pose.VerticalDisplacement;
                if (height < 0f)
                    height = 0f;
                if (height > peak)
                    peak = height;
            }

            return peak;
        }

        static void CheckSpoolRamp(List<string> failures, ChassisTuning tuning, bool release)
        {
            string mode = release ? "release" : "fuel-out";
            const float dt = 1f / 60f;
            var pose = new MechPose
            {
                Fuel = release ? tuning.FuelDuration : 0f,
                Spool = 1f,
            };
            float fuelBefore = pose.Fuel;
            MechMotor.Step(ref pose, tuning, OverdriveModifiers.Identity, dt, Vector2.zero, 0f, 0f, !release, false, 2f);
            if (pose.Spool <= 0.0001f)
                failures.Add(tuning.MaxSpeed.ToString("0.00") + " " + mode + " cut spool in one frame");
            if (pose.Spool > 0.98f)
                failures.Add(tuning.MaxSpeed.ToString("0.00") + " " + mode + " did not start spool-down, spool " + pose.Spool.ToString("0.00"));
            if (pose.VerticalVelocity <= 0f)
                failures.Add(tuning.MaxSpeed.ToString("0.00") + " " + mode + " cut thrust, vy " + pose.VerticalVelocity.ToString("0.000"));
            if (release && Mathf.Abs(pose.Fuel - fuelBefore) > 0.0001f)
                failures.Add("release should not burn fuel during spool-down, fuel " + pose.Fuel.ToString("0.00"));

            float time = TimeUntilSpoolClear(tuning, release);
            if (time <= dt)
                failures.Add(mode + " spool cleared in one frame");
            if (Mathf.Abs(time - tuning.SpoolDownTime) > dt + 0.001f)
                failures.Add(mode + " spool-down took " + time.ToString("0.00") + "s, asset " + tuning.SpoolDownTime.ToString("0.00"));
        }

        static float TimeUntilSpoolClear(ChassisTuning tuning, bool release)
        {
            const float dt = 1f / 60f;
            var pose = new MechPose
            {
                Fuel = release ? tuning.FuelDuration : 0f,
                Spool = 1f,
            };
            for (int i = 0; i < 120; i++)
            {
                MechMotor.Step(ref pose, tuning, OverdriveModifiers.Identity, dt, Vector2.zero, 0f, 0f, !release, false, 2f);
                if (pose.Spool <= 0.0001f)
                    return (i + 1) * dt;
            }

            return 99f;
        }

        static void CheckSwapKeepsFuelFraction(List<string> failures)
        {
            float sparrow = MechMotor.FuelAfterSwap(1.5f, 3f, 4.5f);
            if (Mathf.Abs(sparrow - 2.25f) > 0.001f)
                failures.Add("mid-burn swap should keep the fuel fraction, Sparrow got " + sparrow.ToString("0.00"));
            float anvil = MechMotor.FuelAfterSwap(1.5f, 3f, 2f);
            if (Mathf.Abs(anvil - 1f) > 0.001f)
                failures.Add("mid-burn swap should keep the fuel fraction, Anvil got " + anvil.ToString("0.00"));
            if (MechMotor.FuelAfterSwap(0f, 3f, 4.5f) > 0.001f)
                failures.Add("an empty tank should stay empty across a swap");
            if (Mathf.Abs(MechMotor.FuelAfterSwap(0f, 0f, 3f) - 3f) > 0.001f)
                failures.Add("the first chassis apply should start with a full tank");
        }

        static void CheckAssetConversion(List<string> failures, ChassisData data)
        {
            ChassisTuning tuning = data.ToTuning();
            string id = data.ChassisID;
            ExpectMeters(failures, id, "MaxSpeed", tuning.MaxSpeed, data.MaxSpeed);
            ExpectSame(failures, id, "ReverseSpeedScale", tuning.ReverseSpeedScale, data.ReverseSpeedScale);
            ExpectMeters(failures, id, "Acceleration", tuning.Acceleration, data.Acceleration);
            ExpectSame(failures, id, "LegTurnRate", tuning.LegTurnRate, data.LegTurnRate);
            ExpectSame(failures, id, "CorrectiveStrength", tuning.CorrectiveStrength, data.CorrectiveStrength);
            ExpectSame(failures, id, "AlignmentThreshold", tuning.AlignmentThreshold, data.AlignmentThreshold);
            ExpectSame(failures, id, "MomentumRetention", tuning.MomentumRetention, data.MomentumRetention);
            ExpectMeters(failures, id, "MomentumBleedRate", tuning.MomentumBleedRate, data.MomentumBleedRate);
            ExpectSame(failures, id, "LateralDecayRate", tuning.LateralDecayRate, data.LateralDecayRate);
            ExpectSame(failures, id, "LowSpeedPivotAssist", tuning.LowSpeedPivotAssist, data.LowSpeedPivotAssist);
            ExpectSame(failures, id, "TorsoTurnRate", tuning.TorsoTurnRate, data.TorsoTurnRate);
            if (tuning.WeightClass != data.WeightClass)
                failures.Add(id + " WeightClass did not reach runtime tuning, got " + tuning.WeightClass);
            ExpectSame(failures, id, "JumpJetFuelDuration", tuning.FuelDuration, data.JumpJetFuelDuration);
            ExpectSame(failures, id, "JumpJetRefillTime", tuning.RefillTime, data.JumpJetRefillTime);
            ExpectSame(failures, id, "JumpJetSpoolUpTime", tuning.SpoolUpTime, data.JumpJetSpoolUpTime);
            ExpectSame(failures, id, "JumpJetSpoolDownTime", tuning.SpoolDownTime, data.JumpJetSpoolDownTime);
            ExpectMeters(failures, id, "JumpJetVerticalThrust", tuning.VerticalThrust, data.JumpJetVerticalThrust);
            ExpectMeters(failures, id, "JumpJetLateralThrust", tuning.LateralThrust, data.JumpJetLateralThrust);
            ExpectMeters(failures, id, "JumpJetHoverCeiling", tuning.HoverCeiling, data.JumpJetHoverCeiling);
            ExpectSame(failures, id, "JumpJetAirControlStrength", tuning.AirControlStrength, data.JumpJetAirControlStrength);
        }

        static void ExpectMeters(List<string> failures, string chassis, string field, float actual, float authoredUu)
        {
            ExpectSame(failures, chassis, field, actual, authoredUu * ChassisData.UnrealUnitToMeters);
        }

        static void ExpectClass(List<string> failures, ChassisData data, WeightClass expected)
        {
            if (data.WeightClass != expected)
                failures.Add(data.ChassisID + " WeightClass expected " + expected + " got " + data.WeightClass);
            if (data.ToTuning().WeightClass != expected)
                failures.Add(data.ChassisID + " runtime WeightClass expected " + expected + " got " + data.ToTuning().WeightClass);
        }

        static void ExpectSame(List<string> failures, string chassis, string field, float actual, float expected)
        {
            if (Mathf.Abs(actual - expected) > 0.0001f)
                failures.Add(chassis + " " + field + " expected " + expected.ToString("0.###") + " got " + actual.ToString("0.###"));
        }

        static ChassisTuning Baseline()
        {
            return new ChassisTuning
            {
                MaxSpeed = 8f,
                ReverseSpeedScale = 0.65f,
                Acceleration = 15f,
                LegTurnRate = 90f,
                CorrectiveStrength = 0.85f,
                AlignmentThreshold = 12f,
                MomentumRetention = 0.62f,
                MomentumBleedRate = 12f,
                LateralDecayRate = 18f,
                LowSpeedPivotAssist = 1f,
                TorsoTurnRate = 140f,
                FuelDuration = 3f,
                RefillTime = 5f,
                SpoolUpTime = 0.3f,
                SpoolDownTime = 0.2f,
                VerticalThrust = 24f,
                LateralThrust = 15f,
                HoverCeiling = 5f,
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
