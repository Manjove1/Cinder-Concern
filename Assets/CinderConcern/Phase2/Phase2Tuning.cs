namespace CinderConcern.Phase2
{
    /// <summary>
    /// First-guess numbers for the sector loop. The human checkpoint still owns feel.
    /// </summary>
    public static class Phase2Tuning
    {
        public const int BaseCount = 10;
        public const float BaseRushers = 8f;
        public const float BaseRanged = 1f;
        public const float BaseGrabbers = 1f;

        /// <summary>Middle of the 12–15% count step.</summary>
        public const float AlertCountStep = 0.13f;

        /// <summary>Every 2 clears. Relay Recovered stretches that to 3.</summary>
        public const int AlertNodes = 2;
        public const int AlertNodesSlowed = 3;

        /// <summary>Compound per sector. S1 = 1, then ×1.13.</summary>
        public const float SectorCompound = 1.13f;

        public const float SalvageWindfall = 1.5f;
        public const float SalvageBlackout = 0.5f;
        public const float RepairPerSecond = 4f;
        public const float AirSuperiorityRangedWeight = 0.35f;
        public const float OverdriveDurationScale = 1.25f;
        public const float OverdriveCooldownScale = 0.75f;
        public const float ContestedCountScale = 1.25f;

        public const float StormLegTurn = 0.7f;
        public const float StormCorrective = 0.75f;
        public const float StormLateral = 0.65f;
        public const float StormAirControl = 0.65f;

        public const float AggressionFireRate = 1.3f;
        public const float AggressionDamage = 1.15f;
        public const float HeatGeneration = 1.4f;

        public const float RusherHp = 0.7f;
        public const float RusherDamage = 0.75f;
        public const float RusherSpeed = 1.35f;
        public const float RusherFireInterval = 1.15f;
        public const float RusherSensedDistance = 1.4f;

        public const float RangedHp = 1f;
        public const float RangedDamage = 1f;
        public const float RangedSpeed = 0.9f;
        public const float RangedFireInterval = 0.85f;
        public const float RangedSensedDistance = 0.7f;

        public const float GrabberHp = 1.8f;
        public const float GrabberDamage = 1.4f;
        public const float GrabberSpeed = 0.75f;
        public const float GrabberFireInterval = 1f;
        public const float GrabberSensedDistance = 1f;

        public const float HazardDamage = 12f;
        public const float HazardTellSeconds = 1.2f;
        public const float FadeSeconds = 0.35f;

        public static int SeedFor(int sector)
        {
            if (sector < 1)
                sector = 1;
            return 17021 + sector * 97;
        }
    }
}
