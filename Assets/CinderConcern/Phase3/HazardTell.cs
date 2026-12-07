namespace CinderConcern.Phase3
{
    /// <summary>
    /// A hazard deals damage only after a tell that lasts longer than nothing.
    /// </summary>
    public static class HazardTell
    {
        public static bool DamageAllowed(float tellSeconds, float elapsed)
        {
            return tellSeconds > 0f && elapsed + 0.0001f >= tellSeconds;
        }
    }
}
