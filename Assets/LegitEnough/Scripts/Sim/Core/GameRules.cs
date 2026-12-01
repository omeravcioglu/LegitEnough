namespace LegitEnough.Sim
{
    public enum Edition { Full, Demo }

    /// <summary>
    /// Which game this session is: the full game or the short guided demo, and inside the full game
    /// the choices made on the NEW BUSINESS card. The full game is the default everywhere; every
    /// demo-only behaviour checks <see cref="IsDemo"/>. Saved by reflection (plain fields only).
    /// </summary>
    public sealed class GameRules
    {
        public Edition Edition = Edition.Full;
        public bool IsDemo => Edition == Edition.Demo;
        /// <summary>The demo ends after this day's report.</summary>
        public int LastDay = 2;
        /// <summary>
        /// Guided Day 1: Samir can't be lost, the first print jams on purpose, the clock holds while he's
        /// due. Demo: always. Full game: the NEW BUSINESS choice (R.'S NOTES).
        /// </summary>
        public bool Tutorial = true;
        /// <summary>Highest equipment tier for sale. Tier 3 is full-game only in the demo.</summary>
        public int MaxEquipmentTier = 3;
        /// <summary>R.'s book: six weeks of payments, goals, eviction, raids and the ending (full game, NEW BUSINESS).</summary>
        public bool Campaign;
        /// <summary>The EASY book: half the payments, no eviction, rarer raids.</summary>
        public bool EasyBook;
        /// <summary>Visa work (license, visa requests). Off in the demo.</summary>
        public bool Visas = true;

        /// <summary>The countries the demo can play. The other five stay visible but locked.</summary>
        public static readonly string[] DemoCountries =
        {
            Countries.France, Countries.Turkey, Countries.Germany, Countries.Italy, Countries.UnitedStates,
        };

        /// <summary>The sandbox: no book, no guided day. Tests, bots, the trailer and the store shots run this.</summary>
        public static GameRules Full() => new GameRules { Tutorial = false };
        public static GameRules Full(bool tutorial) => new GameRules { Tutorial = tutorial };
        /// <summary>A real game started from NEW BUSINESS.</summary>
        public static GameRules FullCampaign(bool tutorial, bool easy) =>
            new GameRules { Campaign = true, EasyBook = easy, Tutorial = tutorial, Visas = true };
        public static GameRules Demo() => new GameRules { Edition = Edition.Demo, MaxEquipmentTier = 2, Visas = false };
    }
}
