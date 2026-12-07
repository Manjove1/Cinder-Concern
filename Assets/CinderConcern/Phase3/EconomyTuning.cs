namespace CinderConcern.Phase3
{
    /// <summary>
    /// First-guess numbers for the run economy and weight-class Overdrive.
    /// The human checkpoint still owns feel.
    /// </summary>
    public static class EconomyTuning
    {
        public const int RequisitionPerSector = 6;
        public const int RequisitionPerNode = 4;
        public const int EliteRequisition = 8;
        public const int SiegeRequisition = 15;

        public const int FlagDuplicateSalvage = 14;
        public const int RareDeclineSalvage = 16;

        public const int BaseAmmo = 24;
        public const int AmmoPerStack = 8;
        public const float HeatPerStack = 20f;
        public const float RegenPerStack = 1.25f;
        public const float SalvagePerStack = 0.12f;
        public const float MagnetRate = 1.3f;

        public const float CoolantFirst = 0.35f;
        public const float CoolantCap = 1f;
        public const float KillRetentionFirst = 0.08f;
        public const float KillRetentionCap = 0.2f;
        public const float KillRetentionSeconds = 2.5f;
        public const float ScavengeFirst = 5f;
        public const float ScavengeCap = 14f;
        public const float TriggerFirst = 0.1f;
        public const float TriggerCap = 0.28f;
        public const float CoilFirst = 0.12f;
        public const float CoilCap = 0.35f;
        public const float PlatingFirst = 0.08f;
        public const float PlatingCap = 0.28f;
        public const float Diminish = 0.55f;

        public const float QuickLockScale = 0.6f;
        public const float SecondWindHeal = 35f;
        public const float SecondWindFraction = 0.25f;
        public const float HazardWardScale = 0.5f;

        public const float RareStackBonus = 0.22f;
        public const float RareStackCap = 0.55f;

        public const float HeavyIncoming = 0.6f;
        public const float HeavyRetention = 0.18f;
        public const float HeavyKick = 0.65f;

        public const float MediumFireInterval = 0.72f;
        public const float MediumDamage = 1.25f;
        public const float MediumHeatSpend = 0.75f;
        public const float MediumLock = 0.65f;

        public const float LightMaxSpeed = 1.22f;
        public const float LightLegTurn = 1.9f;
        public const float LightAirControl = 1.4f;
        public const float LightCorrective = 1.15f;
        public const float LightLateral = 1.5f;
        public const float LightKick = 1.4f;

        public const float MinIncoming = 0.2f;
        public const float MinInterval = 0.35f;
        public const float MinHeatSpend = 0.4f;
        public const float MinAcquire = 0.2f;
        public const float MaxRetention = 0.95f;
    }
}
