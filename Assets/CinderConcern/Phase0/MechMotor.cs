using UnityEngine;

namespace CinderConcern.Phase0
{
    public struct OverdriveModifiers
    {
        public float LegTurn;
        public float TorsoTurn;
        public float MaxSpeed;
        public float AirControl;

        public static OverdriveModifiers Identity => new OverdriveModifiers
        {
            LegTurn = 1f,
            TorsoTurn = 1f,
            MaxSpeed = 1f,
            AirControl = 1f,
        };
    }

    public struct MechPose
    {
        public Vector3 PlanarVelocity;
        public float VerticalVelocity;
        public float VerticalDisplacement;
        public float LegYaw;
        public float TorsoYaw;
        public float TorsoPitch;
        public float Fuel;
        public float Spool;
    }

    /// <summary>
    /// Corrective-circle legs, independent torso, and jump jets.
    /// Aim yaw is an input. This motor never writes it and never recenters it.
    /// </summary>
    public static class MechMotor
    {
        public const float Gravity = 9.81f;
        /// Downward speed once a landing has settled. Keeps the controller in contact.
        public const float LandingRestVelocity = -2f;
        /// How quickly impact speed eases toward <see cref="LandingRestVelocity"/>, in m/s².
        public const float LandingSettleRate = 40f;
        const float VerticalSubstep = 1f / 120f;

        // Unity yaw: Euler(0, yaw, 0) * forward. yaw 0 => +Z, yaw 90 => +X.
        public static Vector3 FlatForward(float yawDeg)
        {
            float r = yawDeg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(r), 0f, Mathf.Cos(r));
        }

        public static Vector3 FlatRight(float yawDeg)
        {
            float r = yawDeg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(r), 0f, -Mathf.Sin(r));
        }

        public static void Step(
            ref MechPose pose,
            in ChassisTuning tuning,
            in OverdriveModifiers overdrive,
            float dt,
            Vector2 move,
            float aimYaw,
            float aimPitch,
            bool jetsHeld,
            bool groundedContact,
            float heightAboveGround)
        {
            pose.VerticalDisplacement = 0f;
            if (dt <= 0f)
                return;

            bool jetting = jetsHeld && pose.Fuel > 0.0001f;
            IntegrateVertical(ref pose, tuning, dt, jetting, groundedContact, heightAboveGround);

            bool airborne = !groundedContact || heightAboveGround > 0.45f || pose.VerticalVelocity > 0.2f;
            Vector3 wish = FlatForward(aimYaw) * move.y + FlatRight(aimYaw) * move.x;

            if (airborne)
                StepAirborne(ref pose, tuning, overdrive, dt, wish, aimYaw);
            else
                StepGrounded(ref pose, tuning, overdrive, dt, wish, aimYaw);

            float torsoRate = tuning.TorsoTurnRate * overdrive.TorsoTurn;
            pose.TorsoYaw = Mathf.MoveTowardsAngle(pose.TorsoYaw, aimYaw, torsoRate * dt);
            pose.TorsoPitch = Mathf.MoveTowardsAngle(pose.TorsoPitch, aimPitch, torsoRate * dt);
        }

        static void IntegrateVertical(
            ref MechPose pose,
            in ChassisTuning tuning,
            float dt,
            bool jetting,
            bool groundedContact,
            float heightAboveGround)
        {
            if (jetting)
            {
                float spoolStep = tuning.SpoolUpTime <= 0.0001f ? 1f : dt / tuning.SpoolUpTime;
                pose.Spool = Mathf.MoveTowards(pose.Spool, 1f, spoolStep);
                pose.Fuel = Mathf.Max(0f, pose.Fuel - dt);

                // Ceiling is a gravity-limited braking curve, not a wall and not a thrust fade.
                // Substeps keep a long frame on that curve instead of jumping the ceiling.
                float height = heightAboveGround;
                float left = dt;
                while (left > 0.0000001f)
                {
                    float hdt = left < VerticalSubstep ? left : VerticalSubstep;
                    float appliedThrust = tuning.VerticalThrust * pose.Spool;
                    // Airborne and falling: full thrust still fights gravity before climb.
                    pose.VerticalVelocity += (appliedThrust - Gravity) * hdt;

                    float brake = CeilingBrakeSpeed(height, tuning.HoverCeiling);
                    if (pose.VerticalVelocity > brake)
                        pose.VerticalVelocity = brake;

                    // Spool can be under 1g. Do not sink into the floor and then pay that -vy back.
                    if (groundedContact && pose.VerticalVelocity < 0f)
                        pose.VerticalVelocity = 0f;

                    float step = pose.VerticalVelocity * hdt;
                    height += step;
                    pose.VerticalDisplacement += step;

                    if (height > tuning.HoverCeiling && pose.VerticalVelocity > 0f)
                    {
                        // Last-resort backstop. The brake curve should already have bled the climb.
                        pose.VerticalDisplacement -= height - tuning.HoverCeiling;
                        height = tuning.HoverCeiling;
                        pose.VerticalVelocity = 0f;
                    }
                    else if (height > tuning.HoverCeiling)
                    {
                        float overshoot = height - tuning.HoverCeiling;
                        pose.VerticalDisplacement -= overshoot;
                        height = tuning.HoverCeiling;
                        pose.VerticalVelocity = -Mathf.Clamp(overshoot, 0f, 3f);
                    }

                    left -= hdt;
                }
            }
            else
            {
                pose.Spool = 0f;
                if (groundedContact && pose.VerticalVelocity <= 0.2f)
                {
                    // Landing settle replaces the old hard snap to rest speed.
                    pose.VerticalVelocity = Mathf.MoveTowards(
                        pose.VerticalVelocity,
                        LandingRestVelocity,
                        LandingSettleRate * dt);
                }
                else
                    pose.VerticalVelocity -= Gravity * dt;

                pose.VerticalDisplacement = pose.VerticalVelocity * dt;

                if (groundedContact)
                {
                    float refillPerSecond = tuning.RefillTime <= 0.0001f
                        ? tuning.FuelDuration
                        : tuning.FuelDuration / tuning.RefillTime;
                    pose.Fuel = Mathf.Min(tuning.FuelDuration, pose.Fuel + refillPerSecond * dt);
                }
            }
        }

        /// <summary>
        /// Fastest climb speed gravity can still stop before the hover ceiling.
        /// The ceiling is a gravity-limited braking curve, not a wall and not a thrust fade.
        /// </summary>
        public static float CeilingBrakeSpeed(float height, float hoverCeiling)
        {
            float remaining = Mathf.Max(hoverCeiling - height, 0f);
            return Mathf.Sqrt(2f * Gravity * remaining);
        }

        static void StepGrounded(
            ref MechPose pose,
            in ChassisTuning tuning,
            in OverdriveModifiers overdrive,
            float dt,
            Vector3 wish,
            float aimYaw)
        {
            float input = Mathf.Clamp01(wish.magnitude);
            float legRate = tuning.LegTurnRate * overdrive.LegTurn;

            if (input < 0.2f)
            {
                pose.LegYaw = Mathf.MoveTowardsAngle(pose.LegYaw, aimYaw, legRate * 0.25f * dt);
                pose.PlanarVelocity = Vector3.MoveTowards(pose.PlanarVelocity, Vector3.zero, tuning.Acceleration * dt);
                return;
            }

            if (pose.PlanarVelocity.magnitude < tuning.MaxSpeed * 0.25f)
                legRate *= tuning.LowSpeedPivotAssist;

            Vector3 wishDir = wish / wish.magnitude;
            float desiredYaw = Mathf.Atan2(wishDir.x, wishDir.z) * Mathf.Rad2Deg;
            float gap = Mathf.Abs(Mathf.DeltaAngle(pose.LegYaw, desiredYaw));
            pose.LegYaw = Mathf.MoveTowardsAngle(pose.LegYaw, desiredYaw, legRate * dt);

            bool corrective = gap > tuning.AlignmentThreshold;
            Vector3 facing = FlatForward(pose.LegYaw);
            Vector3 thrustDir = wishDir;
            if (corrective)
            {
                // Strength 1 keeps thrust on the facing. Strength 0 thrusts along the wish direction.
                Vector3 blended = Vector3.Lerp(wishDir, facing, Mathf.Clamp01(tuning.CorrectiveStrength));
                thrustDir = blended.sqrMagnitude > 0.0001f ? blended.normalized : facing;
            }

            float carriedSpeed = pose.PlanarVelocity.magnitude;
            pose.PlanarVelocity += thrustDir * (tuning.Acceleration * input) * dt;
            ShedLateral(ref pose, thrustDir, tuning.MomentumRetention, dt);

            float max = tuning.MaxSpeed * overdrive.MaxSpeed;
            if (pose.PlanarVelocity.magnitude > max)
                pose.PlanarVelocity = pose.PlanarVelocity.normalized * max;

            // BleedHeading rate-limits planar speed toward the retention floor — mass, not a hitch.
            BleedHeading(ref pose, wishDir, tuning.MomentumRetention, tuning.MomentumBleedRate, max, carriedSpeed, dt);
        }

        static void StepAirborne(
            ref MechPose pose,
            in ChassisTuning tuning,
            in OverdriveModifiers overdrive,
            float dt,
            Vector3 wish,
            float aimYaw)
        {
            // Corrective circle is suspended. Feet align to aim, not to the move stick.
            float align = tuning.TorsoTurnRate * overdrive.TorsoTurn;
            pose.LegYaw = Mathf.MoveTowardsAngle(pose.LegYaw, aimYaw, align * dt);

            float input = Mathf.Clamp01(wish.magnitude);
            if (input >= 0.2f)
            {
                Vector3 wishDir = wish / wish.magnitude;
                float airAccel = tuning.LateralThrust * tuning.AirControlStrength * overdrive.AirControl;
                pose.PlanarVelocity += wishDir * (airAccel * input) * dt;
            }

            float max = tuning.MaxSpeed * overdrive.MaxSpeed;
            if (pose.PlanarVelocity.magnitude > max)
                pose.PlanarVelocity = pose.PlanarVelocity.normalized * max;
        }

        /// <summary>
        /// Walks planar speed toward MaxSpeed * retention as the stick opposes velocity.
        /// While above that floor, this frame's acceleration does not raise the speed being walked down.
        /// </summary>
        static void BleedHeading(
            ref MechPose pose,
            Vector3 wishDir,
            float retention,
            float bleedRate,
            float maxSpeed,
            float carriedSpeed,
            float dt)
        {
            float speed = pose.PlanarVelocity.magnitude;
            if (speed <= 0.0001f || maxSpeed <= 0.0001f || dt <= 0f)
                return;

            float alignment = Vector3.Dot(pose.PlanarVelocity / speed, wishDir);
            float opposition = Mathf.Clamp01((1f - alignment) * 0.5f);
            float keep = Mathf.Lerp(1f, Mathf.Clamp01(retention), opposition);
            float allowed = maxSpeed * keep;
            float step = Mathf.Max(0f, bleedRate) * dt;

            float next;
            if (carriedSpeed > allowed)
            {
                // One budget for the whole frame. Thrust and the walk share it, so neither can hitch.
                next = Mathf.MoveTowards(carriedSpeed, allowed, step);
            }
            else
            {
                next = Mathf.MoveTowards(speed, allowed, step);
            }

            if (speed > 0.0000001f && Mathf.Abs(next - speed) > 0.0000001f)
                pose.PlanarVelocity *= next / speed;
        }

        static void ShedLateral(ref MechPose pose, Vector3 thrustDir, float retention, float dt)
        {
            Vector3 along = Vector3.Project(pose.PlanarVelocity, thrustDir);
            Vector3 perp = pose.PlanarVelocity - along;
            float keep = Mathf.Pow(Mathf.Clamp01(retention), dt);
            pose.PlanarVelocity = along + perp * keep;
        }
    }
}
