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
        // Hysteresis for the back-step. ThrustYaw slews so the gate cannot flip thrust in one frame.
        public bool Reversing;
        public float ThrustYaw;
    }

    /// <summary>
    /// Corrective-circle legs, independent torso, and jump jets.
    /// Aim yaw is an input. This motor never writes it and never recenters it.
    /// </summary>
    public static class MechMotor
    {
        public const float Gravity = 9.81f;
        // Wish versus legs. 140° commits, and so does the 135° back-step: aim 45° with the
        // stick fully back is 135° off the legs and must reverse. Release is only below 125°.
        public const float ReverseEnter = 140f;
        public const float ReverseExit = 125f;
        public const float ReverseBackStep = 135f;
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
            IntegrateVertical(ref pose, tuning, dt, jetting, jetsHeld, groundedContact, heightAboveGround);

            // A negative height is a missed probe: no ground, not a distance. Do not treat it as airborne-by-altitude.
            bool airborne = !groundedContact || pose.VerticalVelocity > 0.2f
                || (heightAboveGround >= 0f && heightAboveGround > 0.45f);
            Vector3 wish = FlatForward(aimYaw) * move.y + FlatRight(aimYaw) * move.x;

            if (airborne)
            {
                pose.Reversing = false;
                StepAirborne(ref pose, tuning, overdrive, dt, wish, aimYaw);
            }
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
            bool jetsHeld,
            bool groundedContact,
            float heightAboveGround)
        {
            if (jetting)
            {
                float spoolStep = tuning.SpoolUpTime <= 0.0001f ? 1f : dt / tuning.SpoolUpTime;
                pose.Spool = Mathf.MoveTowards(pose.Spool, 1f, spoolStep);
                pose.Fuel = Mathf.Max(0f, pose.Fuel - dt);
            }
            else
            {
                // Spool-down on release and fuel-out — symmetric to spool-up, not a hard cut.
                float spoolStep = tuning.SpoolDownTime <= 0.0001f ? 1f : dt / tuning.SpoolDownTime;
                pose.Spool = Mathf.MoveTowards(pose.Spool, 0f, spoolStep);
            }

            // Supported release keeps the spool ramp. Residual thrust does not lift the capsule.
            // Fuel-out still holds the button, so that ramp keeps its thrust.
            if (pose.Spool > 0.0001f && groundedContact && !jetsHeld)
                pose.VerticalVelocity = 0f;
            else if (pose.Spool > 0.0001f)
            {
                // Ceiling is a gravity-limited braking curve, not a wall and not a thrust fade.
                // A missed probe is no ground, not a height to subtract.
                bool hasGround = heightAboveGround >= 0f;
                float height = hasGround ? heightAboveGround : 0f;
                float left = dt;
                while (left > 0.0000001f)
                {
                    float hdt = left < VerticalSubstep ? left : VerticalSubstep;
                    float appliedThrust = tuning.VerticalThrust * pose.Spool;
                    // Airborne and falling: full thrust still fights gravity before climb.
                    pose.VerticalVelocity += (appliedThrust - Gravity) * hdt;

                    if (hasGround)
                    {
                        float brake = CeilingBrakeSpeed(height, tuning.HoverCeiling);
                        if (pose.VerticalVelocity > brake)
                            pose.VerticalVelocity = brake;
                    }

                    // Spool can be under 1g. Do not sink into the floor and then pay that -vy back.
                    if (groundedContact && pose.VerticalVelocity < 0f)
                        pose.VerticalVelocity = 0f;

                    float step = pose.VerticalVelocity * hdt;
                    height += step;
                    pose.VerticalDisplacement += step;

                    // Last-resort backstop for a climb that crosses the ceiling inside this substep.
                    // Only the metres just crossed are pulled back. A chassis already far above, or a
                    // missed ray, is not dragged to the ceiling.
                    if (hasGround && height > tuning.HoverCeiling && pose.VerticalVelocity > 0f)
                    {
                        float overshoot = height - tuning.HoverCeiling;
                        if (overshoot <= 1f)
                        {
                            pose.VerticalDisplacement -= overshoot;
                            height = tuning.HoverCeiling;
                        }
                        pose.VerticalVelocity = 0f;
                    }

                    left -= hdt;
                }
            }
            else if (groundedContact && pose.VerticalVelocity <= 0.2f)
            {
                // Landing settle replaces the old hard snap to rest speed.
                pose.VerticalVelocity = Mathf.MoveTowards(
                    pose.VerticalVelocity,
                    LandingRestVelocity,
                    LandingSettleRate * dt);
                pose.VerticalDisplacement = pose.VerticalVelocity * dt;
            }
            else
            {
                pose.VerticalVelocity -= Gravity * dt;
                pose.VerticalDisplacement = pose.VerticalVelocity * dt;
            }

            if (groundedContact && !jetting)
            {
                float refillPerSecond = tuning.RefillTime <= 0.0001f
                    ? tuning.FuelDuration
                    : tuning.FuelDuration / tuning.RefillTime;
                pose.Fuel = Mathf.Min(tuning.FuelDuration, pose.Fuel + refillPerSecond * dt);
            }
        }

        /// <summary>
        /// Remaining fuel fraction carries to the next chassis. A swap does not grant a full tank.
        /// No previous chassis (duration 0) starts full.
        /// </summary>
        public static float FuelAfterSwap(float currentFuel, float previousDuration, float nextDuration)
        {
            if (previousDuration <= 0.0001f)
                return Mathf.Max(0f, nextDuration);

            float fraction = Mathf.Clamp01(currentFuel / previousDuration);
            return Mathf.Max(0f, nextDuration) * fraction;
        }

        /// <summary>
        /// Capsule contact counts even when the centre ray has walked off a ledge.
        /// A negative probed height is no ground, not a sample under 0.4 m.
        /// </summary>
        public static bool IsSupported(bool capsuleGrounded, float probedHeight, float verticalVelocity)
        {
            if (verticalVelocity > 0.25f)
                return false;
            if (capsuleGrounded)
                return true;
            return probedHeight >= 0f && probedHeight < 0.4f;
        }

        /// <summary>
        /// Height passed into the motor. Negative means the probe missed: no ground, not a height to subtract.
        /// A supported capsule whose centre ray hit the floor below the ledge reports feet-on-surface, not that gap.
        /// </summary>
        public static float HeightForMotor(bool supported, float probedHeight)
        {
            if (probedHeight < 0f)
                return supported ? 0f : -1f;
            if (supported && probedHeight > 0.4f)
                return 0f;
            return probedHeight;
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

            const float hold = 0.2f;
            if (input < hold)
            {
                // Legs hold their facing. Aim is the torso's job.
                // Depth is 0 on the threshold and 1 at rest, so the brake does not step on the crossing.
                // Square root so a stick at 0.15 still gives up speed.
                float depth = Mathf.Sqrt(1f - input / hold);
                pose.PlanarVelocity = Vector3.MoveTowards(pose.PlanarVelocity, Vector3.zero, tuning.Acceleration * depth * dt);
                return;
            }

            Vector3 wishDir = wish / wish.magnitude;
            float desiredYaw = Mathf.Atan2(wishDir.x, wishDir.z) * Mathf.Rad2Deg;
            // Gap is the stick wish against the legs, not the camera-versus-legs offset.
            float gap = Mathf.Abs(Mathf.DeltaAngle(pose.LegYaw, desiredYaw));
            if (pose.Reversing)
            {
                if (gap < ReverseExit)
                    pose.Reversing = false;
            }
            else if (gap > ReverseEnter || gap >= ReverseBackStep - 0.05f)
            {
                pose.Reversing = true;
            }

            if (pose.Reversing)
            {
                // Back-step. BleedHeading does not run. Legs creep; they do not circle at full rate.
                StepReverse(ref pose, tuning, overdrive, dt, input, wishDir, legRate);
                return;
            }

            if (pose.PlanarVelocity.magnitude < tuning.MaxSpeed * 0.25f)
                legRate *= tuning.LowSpeedPivotAssist;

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

            thrustDir = SlewThrust(ref pose, thrustDir);

            float carriedSpeed = pose.PlanarVelocity.magnitude;
            pose.PlanarVelocity += thrustDir * (tuning.Acceleration * input) * dt;
            // Drop the part perpendicular to the stick. Keep that speed on the steered direction
            // so BleedHeading still owns the walk toward the retention floor.
            float steered = pose.PlanarVelocity.magnitude;
            ShedLateral(ref pose, wishDir, tuning.LateralDecayRate, dt);
            if (steered > 0.0001f && pose.PlanarVelocity.sqrMagnitude > 0.0000001f)
                pose.PlanarVelocity = pose.PlanarVelocity.normalized * steered;

            float max = tuning.MaxSpeed * overdrive.MaxSpeed;
            if (pose.PlanarVelocity.magnitude > max)
                pose.PlanarVelocity = pose.PlanarVelocity.normalized * max;

            // BleedHeading rate-limits planar speed toward the retention floor — mass, not a hitch.
            BleedHeading(ref pose, wishDir, tuning.MomentumRetention, tuning.MomentumBleedRate, max, carriedSpeed, dt);
        }

        static void StepReverse(
            ref MechPose pose,
            in ChassisTuning tuning,
            in OverdriveModifiers overdrive,
            float dt,
            float input,
            Vector3 wishDir,
            float legRate)
        {
            // Point the legs' back at the wish. 0.4× keeps this off the full corrective circle.
            float wishYaw = Mathf.Atan2(wishDir.x, wishDir.z) * Mathf.Rad2Deg;
            pose.LegYaw = Mathf.MoveTowardsAngle(pose.LegYaw, wishYaw + 180f, legRate * 0.4f * dt);

            Vector3 facing = FlatForward(pose.LegYaw);
            // Thrust stays on the back of the legs, including while they creep.
            Vector3 thrustDir = SlewThrust(ref pose, -facing);
            pose.PlanarVelocity += thrustDir * (tuning.Acceleration * input) * dt;
            // Reverse keeps the retention-shaped decay on the thrust axis.
            ShedLateral(ref pose, thrustDir, RetentionDecay(tuning.MomentumRetention), dt);

            float speed = pose.PlanarVelocity.magnitude;
            if (speed <= 0.0001f)
                return;

            float max = tuning.MaxSpeed * overdrive.MaxSpeed;
            float along = Vector3.Dot(pose.PlanarVelocity, facing);
            float limit = along < 0f ? max * Mathf.Clamp01(tuning.ReverseSpeedScale) : max;
            if (speed > limit)
                pose.PlanarVelocity *= limit / speed;
        }

        /// <summary>
        /// Caps the thrust-direction change at 60° per step. That keeps |new − old| ≤ 1,
        /// so the step cannot spend more than one acceleration budget on the flip.
        /// </summary>
        static Vector3 SlewThrust(ref MechPose pose, Vector3 target)
        {
            float targetYaw = Mathf.Atan2(target.x, target.z) * Mathf.Rad2Deg;
            pose.ThrustYaw = Mathf.MoveTowardsAngle(pose.ThrustYaw, targetYaw, 60f);
            return FlatForward(pose.ThrustYaw);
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

        static float RetentionDecay(float retention)
        {
            float clamped = Mathf.Clamp(retention, 0.0001f, 1f);
            if (clamped >= 0.9999f)
                return 0f;
            return -Mathf.Log(clamped);
        }

        static void ShedLateral(ref MechPose pose, Vector3 axis, float decayPerSecond, float dt)
        {
            if (dt <= 0f || decayPerSecond <= 0f || axis.sqrMagnitude < 0.0000001f)
                return;

            Vector3 along = Vector3.Project(pose.PlanarVelocity, axis);
            Vector3 perp = pose.PlanarVelocity - along;
            float keep = Mathf.Exp(-decayPerSecond * dt);
            pose.PlanarVelocity = along + perp * keep;
        }
    }
}
