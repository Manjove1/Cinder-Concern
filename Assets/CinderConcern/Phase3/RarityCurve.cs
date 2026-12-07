namespace CinderConcern.Phase3
{
    public enum Rarity
    {
        Common,
        Uncommon,
        Rare,
    }

    /// <summary>
    /// Sector rarity weights. Rolls are 0–99 against these percents.
    /// </summary>
    public static class RarityCurve
    {
        public struct Weights
        {
            public int Common;
            public int Uncommon;
            public int Rare;
        }

        public static Weights ForSector(int sector)
        {
            if (sector < 1)
                sector = 1;
            if (sector > 5)
                sector = 5;

            switch (sector)
            {
                case 1: return new Weights { Common = 50, Uncommon = 40, Rare = 10 };
                case 2: return new Weights { Common = 42, Uncommon = 41, Rare = 17 };
                case 3: return new Weights { Common = 35, Uncommon = 42, Rare = 23 };
                case 4: return new Weights { Common = 27, Uncommon = 44, Rare = 29 };
                default: return new Weights { Common = 20, Uncommon = 45, Rare = 35 };
            }
        }

        public static Rarity FromRoll(int sector, int roll)
        {
            Weights weights = ForSector(sector);
            int ticket = roll;
            if (ticket < 0)
                ticket = 0;
            if (ticket > 99)
                ticket = 99;

            if (ticket < weights.Common)
                return Rarity.Common;
            if (ticket < weights.Common + weights.Uncommon)
                return Rarity.Uncommon;
            return Rarity.Rare;
        }

        public static Rarity Roll(int sector, System.Random rng)
        {
            int ticket = rng != null ? rng.Next(100) : 0;
            return FromRoll(sector, ticket);
        }

        /// <summary>Common and uncommon only, using the sector weights renormalized.</summary>
        public static Rarity RollCommonOrUncommon(int sector, System.Random rng)
        {
            Weights weights = ForSector(sector);
            int span = weights.Common + weights.Uncommon;
            if (span <= 0)
                return Rarity.Common;
            int ticket = rng != null ? rng.Next(span) : 0;
            return ticket < weights.Common ? Rarity.Common : Rarity.Uncommon;
        }

        public static int ChoiceCount(int sector)
        {
            return sector <= 1 ? 2 : 3;
        }
    }
}
