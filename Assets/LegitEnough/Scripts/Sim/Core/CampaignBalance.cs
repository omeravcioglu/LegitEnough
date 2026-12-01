using System;

namespace LegitEnough.Sim
{
    /// <summary>
    /// Every number of R.'s book and its stakes (Tools/Release/specs/spec_campaign.md, wave-2 rules R1/R2/R12).
    /// Kept out of Balance.cs so the shop's own tuning and the campaign's tuning never collide.
    /// The sandbox (new GameSession(seed)) and the demo never read any of this.
    /// </summary>
    public static class CampaignBalance
    {
        public const int Weeks = 6, EndingDay = 42, ExtraWeekDay = 49, RngStream = 23;

        /// <summary>Scales every installment and goal discount (the sweep's first knob).</summary>
        public static float BookScale = 1f;
        /// <summary>The EASY book: installments and discounts at this share.</summary>
        public const float EasyShare = 0.5f;
        public static readonly int[] Installments = { 400, 1000, 2000, 3500, 5000, 7500 };
        /// <summary>Taken off next week's installment when this week's goal is met (week 6 has none).</summary>
        public static readonly int[] GoalDiscounts = { 200, 400, 700, 1000, 1500 };
        public const float ShortfallPenalty = 1.25f;

        // ---------- Eviction ----------
        public const int DebtNightsToEvict = 3, DebtNightsFromDay = 8;
        /// <summary>Endless mode tolerates a few more dry nights: tier rent can meet a day with no revenue (R12).</summary>
        public const int DebtNightsToEvictEndless = 5;

        // ---------- Raids ----------
        public const float RaidHeat = 90f;
        public const int RaidNights = 3, RaidNightsEasy = 4;
        public const float RaidCashSeized = 0.5f, RaidHeatAfter = 45f, RaidRepLoss = 40f;
        public const int RaidsToShutDown = 2, RaidsToShutDownEasy = 3;

        // ---------- Varga's people ----------
        public const int UndercoverFirstDay = 5, UndercoverCooldown = 4;
        /// <summary>Chance a walk-in is one of Varga's people, by heat (wave 3: 60-79 tuned 0.30 -> 0.20, see audit/campaign/sweep.txt).</summary>
        public static float UndercoverChance(float heat) => heat >= 80f ? 0.45f : heat >= 60f ? 0.20f : heat >= 40f ? 0.15f : 0f;
        public const float UndercoverOfferX = 1.4f, UndercoverReservationX = 2f;
        public const float FeeShare = 0.25f;
        public const int FeeMin = 300, FeeMax = 5000;
        public const float FeeHeatRelief = 10f, RefuseHeat = 20f, DeclineHeatRelief = 5f;
        public const int FileDays = 3;
        public const float FileRaidHeat = 60f;
        /// <summary>The first night heat ends at or above this (from day 3), Varga comes in person the next day.</summary>
        public const float VargaHeat = 60f;
        public const int VargaFirstDay = 3;
        /// <summary>R.'s "people" warning: the first morning heat is at or above this.</summary>
        public const float Heat40 = 40f;

        // ---------- Story ----------
        public const float MarekCaughtHeat = 15f, VukoLieHeat = 8f, CastellRefuseHeat = 12f;
        public const int VukoEnvelope = 1000, MarekPackage = 1500, CastellFee = 500, SoldOutRepLoss = 25;

        /// <summary>Week of the campaign for a day: 1..6, then 7 for the extra week (days 43-49).</summary>
        public static int WeekOf(int day) => Math.Max(1, Math.Min(Weeks + 1, (day - 1) / 7 + 1));

        /// <summary>This week's installment (0 for the extra week), scaled and halved for EASY.</summary>
        public static int Installment(int week, bool easy) =>
            week < 1 || week > Weeks ? 0 : Scaled(Installments[week - 1], easy);

        /// <summary>What meeting this week's goal takes off next week (0 for week 6).</summary>
        public static int Discount(int week, bool easy) =>
            week < 1 || week > GoalDiscounts.Length ? 0 : Scaled(GoalDiscounts[week - 1], easy);

        static int Scaled(int amount, bool easy)
        {
            float v = amount * BookScale * (easy ? EasyShare : 1f);
            return Math.Max(0, (int)Math.Round(v / 25.0) * 25);
        }

        /// <summary>The whole book with no discounts.</summary>
        public static int Total(bool easy)
        {
            int sum = 0;
            for (int w = 1; w <= Weeks; w++) sum += Installment(w, easy);
            return sum;
        }

        /// <summary>Rounds up to the next multiple of 25 (the shortfall penalty).</summary>
        public static int RoundUp25(float amount) => (int)Math.Ceiling(amount / 25.0 - 1e-6) * 25;
    }
}
