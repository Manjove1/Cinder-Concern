using UnityEngine;

namespace CinderConcern.Phase1
{
    public enum EnemyState
    {
        Approach,
        Strafe,
        Retreat,
        Fire,
    }

    /// <summary>Spawn profile on the simplified motor. Generic keeps the Phase 1 greybox.</summary>
    public enum EnemyArchetype
    {
        Generic,
        Rusher,
        RangedAttacker,
        AttentionGrabber,
    }

    public struct EnemyTuning
    {
        public float MaxSpeed;
        public float Acceleration;
        public float TurnRate;

        public static EnemyTuning Greybox => new EnemyTuning
        {
            MaxSpeed = CombatTuning.EnemyMaxSpeed,
            Acceleration = CombatTuning.EnemyAcceleration,
            TurnRate = CombatTuning.EnemyTurnRate,
        };
    }

    public struct EnemyPose
    {
        public Vector3 PlanarVelocity;
        public Vector3 Position;
        public float Yaw;
    }

    /// <summary>
    /// Acceleration plus turn rate. Thrust follows the wish directly.
    /// Facing does not hold the old thrust, so there is no corrective circle.
    /// Yaw 0 is +Z, matching the player basis.
    /// </summary>
    public static class EnemyMotor
    {
        public static Vector3 FlatForward(float yawDeg)
        {
            float r = yawDeg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(r), 0f, Mathf.Cos(r));
        }

        public static float YawToward(Vector3 planar)
        {
            return Mathf.Atan2(planar.x, planar.z) * Mathf.Rad2Deg;
        }

        public static void Step(
            ref EnemyPose pose,
            in EnemyTuning tuning,
            float dt,
            Vector3 wishPlanar,
            float faceYaw,
            float speedScale = 1f)
        {
            if (dt <= 0f)
                return;

            pose.Yaw = Mathf.MoveTowardsAngle(pose.Yaw, faceYaw, tuning.TurnRate * dt);

            float scale = Mathf.Clamp01(speedScale);
            Vector3 wish = wishPlanar;
            wish.y = 0f;
            float cap = tuning.MaxSpeed * scale;
            Vector3 desired = Vector3.zero;
            if (wish.sqrMagnitude > 0.0001f)
                desired = wish.normalized * cap;

            pose.PlanarVelocity = Vector3.MoveTowards(pose.PlanarVelocity, desired, tuning.Acceleration * dt);
            pose.PlanarVelocity.y = 0f;
            // Full speed cannot stop inside the 1.5 m probe. Cut it before integrating.
            if (scale < 1f && pose.PlanarVelocity.sqrMagnitude > cap * cap)
                pose.PlanarVelocity = pose.PlanarVelocity.normalized * cap;
            pose.Position += pose.PlanarVelocity * dt;
        }
    }

    public static class EnemyBrain
    {
        const float RadialBias = 0.65f;

        public static EnemyState Choose(float hpFraction, float distance, float angleToPlayer)
        {
            if (hpFraction < CombatTuning.RetreatFraction)
                return EnemyState.Retreat;
            if (distance > CombatTuning.BandFar)
                return EnemyState.Approach;
            if (angleToPlayer > CombatTuning.EnemyFireAngle)
                return EnemyState.Strafe;
            return EnemyState.Fire;
        }

        public static Vector3 Wish(EnemyState state, Vector3 toward, int strafeSign, float distance)
        {
            Vector3 flat = toward;
            flat.y = 0f;
            if (flat.sqrMagnitude > 0.0001f)
                flat.Normalize();

            switch (state)
            {
                case EnemyState.Approach:
                    return flat;
                case EnemyState.Retreat:
                    return -flat;
                case EnemyState.Fire:
                    return Vector3.zero;
                default:
                    Vector3 side = Vector3.Cross(Vector3.up, flat) * (strafeSign >= 0 ? 1f : -1f);
                    Vector3 radial = Vector3.zero;
                    if (distance < CombatTuning.BandNear)
                        radial = -flat;
                    else if (distance > CombatTuning.BandFar)
                        radial = flat;
                    return side + radial * RadialBias;
            }
        }
    }
}
