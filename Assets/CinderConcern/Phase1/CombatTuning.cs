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
        public const float BandNear = 12f;
        public const float BandFar = 18f;
        public const float RetreatFraction = 0.25f;

        public const float ImpactShake = 0.06f;
        public const float HurtShake = 0.18f;
        public const float RetryDelay = 1.5f;
    }
}
