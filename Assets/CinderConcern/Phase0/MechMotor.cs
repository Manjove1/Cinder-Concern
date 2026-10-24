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
        // Latched when the stick is within 45° of opposite the velocity, and held until that
        // velocity is no longer opposing. Shed steers onto the wish axis, which is backward
        // the whole time, so it cannot clear this heading on its own.
        public bool Turnaround;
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
                pose.Turnaround = false;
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
                pose.Turnaround = false;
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
                pose.Turnaround = false;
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
            float max = tuning.MaxSpeed * overdrive.MaxSpeed;
            // The 45° cone is the reverse exit. That yaw is its own pass; the arc shed stays off it.
            bool opposing = pose.PlanarVelocity.sqrMagnitude > 0.0001f
                && Vector3.Angle(wishDir, -pose.PlanarVelocity) <= 45f;
            if (corrective && !pose.Turnaround && !opposing)
            {
                // Arc. Lateral speed dies on the facing and is not put back. The authored rate
                // is the cap: if spending it would swing this frame off the thrust, shed less.
                // Restoring magnitude here would slide the body onto the stick.
                ShedLateralWithinThrust(
                    ref pose, facing, thrustDir, wishDir, tuning, input, carriedSpeed, max, dt);
            }

            pose.PlanarVelocity += thrustDir * (tuning.Acceleration * input) * dt;

            // 360°/s clears a 180° in 0.5 s. The 45° cone is a back-step exit, not a 90° slide.
            const float turnaroundRate = 360f;
            float planar = pose.PlanarVelocity.magnitude;
            if (planar > 0.0001f && Vector3.Angle(wishDir, -pose.PlanarVelocity / planar) <= 45f)
                pose.Turnaround = true;

            bool yawingOut = false;
            if (pose.Turnaround && planar > 0.0001f)
            {
                Vector3 velDir = pose.PlanarVelocity / planar;
                if (Vector3.Dot(velDir, wishDir) >= 0f)
                    pose.Turnaround = false;
                else
                {
                    float velYaw = Mathf.Atan2(pose.PlanarVelocity.x, pose.PlanarVelocity.z) * Mathf.Rad2Deg;
                    float wishYawNow = Mathf.Atan2(wishDir.x, wishDir.z) * Mathf.Rad2Deg;
                    float turned = Mathf.MoveTowardsAngle(velYaw, wishYawNow, turnaroundRate * dt);
                    pose.PlanarVelocity = FlatForward(turned) * planar;
                    yawingOut = true;
                }
            }

            if (!yawingOut && !corrective)
            {
                // Aligned. Ice brake: cross-track dies on the wish, speed stays.
                float steered = pose.PlanarVelocity.magnitude;
                ShedLateral(ref pose, wishDir, tuning.LateralDecayRate, dt);
                if (steered > 0.0001f && pose.PlanarVelocity.sqrMagnitude > 0.0000001f)
                    pose.PlanarVelocity = pose.PlanarVelocity.normalized * steered;
            }

            if (pose.PlanarVelocity.magnitude > max)
                pose.PlanarVelocity = pose.PlanarVelocity.normalized * max;

            // BleedHeading rate-limits planar speed toward the retention floor — mass, not a hitch.
            BleedHeading(ref pose, wishDir, tuning.MomentumRetention, tuning.MomentumBleedRate, max, carriedSpeed, dt);

            // The yaw clears the heading before thrust has spent a full stop against it, and the
            // thrust slew spends its first steps partly along the old velocity. While this stick
            // is still a turnaround, speed falls by at least half an acceleration step.
            if (yawingOut)
            {
                float speedNow = pose.PlanarVelocity.magnitude;
                float floor = Mathf.Max(0f, carriedSpeed - tuning.Acceleration * 0.5f * dt);
                if (speedNow > floor && speedNow > 0.0000001f)
                    pose.PlanarVelocity *= floor / speedNow;
            }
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
            // Point the legs' back at the wish. 0.7× lets the reverse release before the gate
            // re-triggers, and stays off the full corrective circle.
            float wishYaw = Mathf.Atan2(wishDir.x, wishDir.z) * Mathf.Rad2Deg;
            pose.LegYaw = Mathf.MoveTowardsAngle(pose.LegYaw, wishYaw + 180f, legRate * 0.7f * dt);

            Vector3 facing = FlatForward(pose.LegYaw);
            // Thrust stays on the back of the legs, including while they creep.
            Vector3 thrustDir = SlewThrust(ref pose, -facing);
            float preSpeed = pose.PlanarVelocity.magnitude;
            pose.PlanarVelocity += thrustDir * (tuning.Acceleration * input) * dt;
            // Reverse keeps the retention-shaped decay on the thrust axis.
            ShedLateral(ref pose, thrustDir, RetentionDecay(tuning.MomentumRetention), dt);

            float speed = pose.PlanarVelocity.magnitude;
            if (speed <= 0.0001f)
                return;

            float max = tuning.MaxSpeed * overdrive.MaxSpeed;
            float along = Vector3.Dot(pose.PlanarVelocity, facing);
            // More than ~120° off the legs. Sideways (along near 0) is not a reverse.
            bool substantial = along < -0.5f * speed;
            float cap = max * Mathf.Clamp01(tuning.ReverseSpeedScale);
            if (substantial && speed > cap)
            {
                // One acceleration step off the speed we entered the frame with, not a multiply
                // down to the cap. Thrust added this frame does not get to refill that step.
                float limited = Mathf.Max(cap, preSpeed - tuning.Acceleration * dt);
                if (speed > limited)
                    pose.PlanarVelocity *= limited / speed;
            }
            else if (speed > max)
            {
                pose.PlanarVelocity *= max / speed;
            }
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

            // The retention floor is a coast. It must not push speed back up against the brake.
            if (alignment < 0f && next > speed)
                next = speed;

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

        /// <summary>
        /// Shed toward <paramref name="axis"/> at up to LateralDecayRate. The frame's velocity
        /// change has to stay within 60° of the thrust, which is the corrective arc rather than
        /// a free pivot. Magnitude is left where the shed put it.
        /// </summary>
        static void ShedLateralWithinThrust(
            ref MechPose pose,
            Vector3 axis,
            Vector3 thrustDir,
            Vector3 wishDir,
            in ChassisTuning tuning,
            float input,
            float carriedSpeed,
            float max,
            float dt)
        {
            // Inside the acceptance cone, with a degree of room so the step does not land on 60.
            const float arcDegrees = 59f;
            if (dt <= 0f || tuning.LateralDecayRate <= 0f || axis.sqrMagnitude < 0.0000001f)
                return;

            Vector3 original = pose.PlanarVelocity;
            float fullKeep = Mathf.Exp(-tuning.LateralDecayRate * dt);
            float fullAngle = PredictedArcAngle(original, axis, fullKeep, thrustDir, wishDir, tuning, input, carriedSpeed, max, dt);
            if (fullAngle < arcDegrees)
            {
                pose.PlanarVelocity = KeptLateral(original, axis, fullKeep);
                return;
            }

            float openAngle = PredictedArcAngle(original, axis, 1f, thrustDir, wishDir, tuning, input, carriedSpeed, max, dt);
            if (openAngle >= arcDegrees)
                return;

            float lo = fullKeep;
            float hi = 1f;
            float chosen = 1f;
            for (int i = 0; i < 12; i++)
            {
                float mid = (lo + hi) * 0.5f;
                float ang = PredictedArcAngle(original, axis, mid, thrustDir, wishDir, tuning, input, carriedSpeed, max, dt);
                if (ang < arcDegrees)
                {
                    chosen = mid;
                    hi = mid;
                }
                else
                {
                    lo = mid;
                }
            }

            pose.PlanarVelocity = KeptLateral(original, axis, chosen);
        }

        static float PredictedArcAngle(
            Vector3 original,
            Vector3 axis,
            float keep,
            Vector3 thrustDir,
            Vector3 wishDir,
            in ChassisTuning tuning,
            float input,
            float carriedSpeed,
            float max,
            float dt)
        {
            var probe = new MechPose();
            probe.PlanarVelocity = KeptLateral(original, axis, keep);
            probe.PlanarVelocity += thrustDir * (tuning.Acceleration * input) * dt;
            if (probe.PlanarVelocity.magnitude > max && probe.PlanarVelocity.sqrMagnitude > 0.0000001f)
                probe.PlanarVelocity = probe.PlanarVelocity.normalized * max;
            BleedHeading(ref probe, wishDir, tuning.MomentumRetention, tuning.MomentumBleedRate, max, carriedSpeed, dt);
            Vector3 dV = probe.PlanarVelocity - original;
            if (dV.sqrMagnitude < 1e-8f || thrustDir.sqrMagnitude < 0.0000001f)
                return 0f;
            return Vector3.Angle(dV, thrustDir);
        }

        static Vector3 KeptLateral(Vector3 velocity, Vector3 axis, float keep)
        {
            Vector3 along = Vector3.Project(velocity, axis);
            return along + (velocity - along) * keep;
        }

        static void ShedLateral(ref MechPose pose, Vector3 axis, float decayPerSecond, float dt)
        {
            if (dt <= 0f || decayPerSecond <= 0f || axis.sqrMagnitude < 0.0000001f)
                return;

            pose.PlanarVelocity = KeptLateral(pose.PlanarVelocity, axis, Mathf.Exp(-decayPerSecond * dt));
        }
    }
}
