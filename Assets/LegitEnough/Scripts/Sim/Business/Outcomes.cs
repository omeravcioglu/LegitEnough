using System;

namespace LegitEnough.Sim
{
    /// <summary>A consequence waiting to land: decided at delivery, revealed days later.</summary>
    public sealed class PendingOutcome
    {
        public int OrderId;
        public int CustomerId;
        public OutcomeKind Kind;
        public GameTime ResolvesAt;
        public int Price;
        public string CountryId = "";
        public string City = "";
        public bool Applied;
    }

    /// <summary>How hidden quality, border risk and heat turn into success or failure (design doc §39, §57).</summary>
    public static class OutcomeModel
    {
        public static float SuccessChance(float quality, float countryRisk, float heat, float customerRisk)
        {
            double logistic = 1.0 / (1.0 + Math.Exp(-(quality - Balance.OutcomeMidpoint) / Balance.OutcomeSpread));
            double factor = (1.0 - countryRisk * 0.3) * (1.0 - heat / 100.0 * 0.25) * (1.0 - customerRisk * 0.15);
            return (float)Math.Max(0.0, Math.Min(1.0, logistic * factor));
        }

        /// <param name="alwaysWrites">True: the customer always writes back with a clear success or failure.</param>
        public static PendingOutcome Decide(Order order, CustomerProfile customer, float countryRisk, float heat,
            GameTime deliveredAt, string city, Rng rng, bool alwaysWrites = false)
        {
            float p = SuccessChance(order.Quality?.Final ?? 0f, countryRisk, heat, customer.Stats.Risk);
            OutcomeKind kind = rng.Chance(p) ? OutcomeKind.Success : OutcomeKind.Failed;

            if (!alwaysWrites)
            {
                // Some people simply never write back.
                if (rng.Chance(Balance.UnknownOutcomeChance)) kind = OutcomeKind.Unknown;
                // High-risk customers occasionally vanish.
                if (kind == OutcomeKind.Failed && rng.Chance(0.12f * customer.Stats.Risk)) kind = OutcomeKind.Missing;
            }

            int travelDays = rng.Range(1, 4);
            int silenceDays = kind == OutcomeKind.Missing ? rng.Range(5, 9) : rng.Range(0, 4);
            int day = deliveredAt.Day + travelDays + silenceDays;
            float minute = rng.Range(8 * 60, 17 * 60 + 30);

            return new PendingOutcome
            {
                OrderId = order.Id,
                CustomerId = customer.Id,
                Kind = kind,
                ResolvesAt = new GameTime(day, minute),
                Price = order.Price,
                CountryId = order.CountryId,
                City = city,
            };
        }

        /// <param name="demo">The live demo keeps its original (harsher) failure penalty.</param>
        public static float ReputationDelta(OutcomeKind kind, int price, bool demo = false) => kind switch
        {
            OutcomeKind.Success => Math.Min(35f, 10f + price / 60f),
            OutcomeKind.Failed => demo
                ? -Math.Min(Balance.DemoFailureRepCap, Balance.DemoFailureRepBase + price / Balance.DemoFailureRepPriceDivisor)
                : -Math.Min(Balance.FailureRepCap, Balance.FailureRepBase + price / Balance.FailureRepPriceDivisor),
            OutcomeKind.Missing => -5f,
            _ => 0f,
        };

        public static float HeatDelta(OutcomeKind kind, bool demo = false) => kind switch
        {
            OutcomeKind.Failed => demo ? Balance.DemoHeatOnFailure : Balance.HeatOnFailure,
            OutcomeKind.Missing => 6f,
            _ => 0f,
        };

        /// <summary>Heat from an outcome by document type: a caught visa draws less (their own passport did most of the talking).</summary>
        public static float HeatDelta(OutcomeKind kind, DocType type, bool demo = false)
        {
            float h = HeatDelta(kind, demo);
            return type == DocType.Visa ? h * Balance.VisaFailureHeatFactor : h;
        }
    }
}
