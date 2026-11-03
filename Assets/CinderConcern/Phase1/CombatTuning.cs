namespace CinderConcern.Phase1
{
    /// <summary>
    /// Heat, the lock cone, and the acquire time are GDD locks.
    /// Damage, fire intervals, and enemy movement are first guesses.
    /// </summary>
    public static class CombatTuning
    {
        public const float BallisticHeat = 8f;
        public const float MissileHeat = 15f;
        public const float IdleCoolPerSecond = 10f;
        public const float OverheatLock = 100f;
        public const float OverheatUnlock = 50f;

        public const float LockHalfAngle = 30f;
        public const float LockRange = 30f;
        public const float LockAcquireSeconds = 0.5f;

        public const float BallisticDamage = 10f;
        public const float BallisticInterval = 0.18f;
        public const float BallisticRange = 40f;
        public const float ReticleDistance = 30f;

        public const float MissileDamage = 25f;
        public const float MissileInterval = 0.7f;
        public const float MissileSpeed = 28f;
        public const float MissileSteerDegrees = 220f;
        public const float MissileLifetime = 4f;

        public const float PlayerHp = 100f;
        public const float EnemyHp = 40f;
        public const float DummyHp = 40f;

        public const float EnemyMaxSpeed = 5f;
        public const float EnemyAcceleration = 8f;
        public const float EnemyTurnRate = 70f;
        public const float EnemyDamage = 8f;
        public const float EnemyShotInterval = 0.8f;
        public const float EnemyFireAngle = 15f;
        /// <summary>Leave Fire for Strafe only past this angle. The 15° line was flipping every frame.</summary>
        public const float EnemyStrafeEnter = 18f;
        /// <summary>Leave Strafe for Fire only inside this angle.</summary>
        public const float EnemyStrafeExit = 10f;
        public const float EnemyStateDwell = 0.25f;
        public const float BandNear = 12f;
        public const float BandFar = 18f;
        public const float RetreatFraction = 0.25f;

        /// <summary>Collision diameter of the greybox capsule. Avoidance probes 1.5× this.</summary>
        public const float EnemyBodyLength = 1f;
        public const float EnemyAvoidDistance = 1.5f * EnemyBodyLength;
        public const float EnemyWhiskerDegrees = 35f;
        /// <summary>Keep the current whisker unless the other side is clearer by this much. Stops the pillar shuttle.</summary>
        public const float EnemyAvoidSideMargin = 0.4f;
        public const float EnemyAvoidSlideScale = 0.65f;
        public const float EnemyAvoidSideMemory = 0.6f;
        /// <summary>Fallback chest height when the player has no Torso child. Matches the Phase 0 torso pivot.</summary>
        public const float EnemyAimHeight = 1.35f;

        /// <summary>
        /// Broken sight walks to the last known point and stops there. Stopping from 5 m/s at
        /// 8 m/s² takes 1.56 m, so this radius has to be wider than that or the hold is
        /// crossed before the body can shed speed and the leg re-arms on the far side.
        /// </summary>
        public const float EnemySearchArriveRadius = 2f;
        /// <summary>Once holding, stay holding until this far out. The gap is the hysteresis.</summary>
        public const float EnemySearchDepartRadius = 3.5f;

        public const float ImpactShake = 0.06f;
        public const float HurtShake = 0.18f;
        public const float RetryDelay = 1.5f;
    }
}
