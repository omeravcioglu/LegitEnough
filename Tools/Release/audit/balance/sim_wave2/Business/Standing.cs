using System.Runtime.CompilerServices;
using System;

namespace LegitEnough.Sim
{
    public enum RepTier { Unknown, WordSpreading, Established, Professional, HighlyRespected, Legendary }

    public enum HeatLevel { LowProfile, Attention, Watched, HighRisk, Extreme }

    /// <summary>Reputation (design doc §34) and Heat (§35) — how known the shop is, and how watched.</summary>
    public sealed partial class Standing
    {
        public float Reputation { get; private set; }
        public float Heat { get; private set; }

        /// <summary>HARNESS INSTRUMENTATION: who changed rep/heat.</summary>
        public static Action<string, float, float> RepLog, HeatLog;

        public void AddReputation(float delta, [CallerMemberName] string caller = "")
        {
            float before = Reputation;
            Reputation = Math.Max(0f, Math.Min(Balance.ReputationMax, Reputation + delta));
            RepLog?.Invoke(caller, delta, Reputation - before);
        }

        public void AddHeat(float delta, [CallerMemberName] string caller = "")
        {
            float before = Heat;
            Heat = Math.Max(0f, Math.Min(100f, Heat + delta));
            HeatLog?.Invoke(caller, delta, Heat - before);
        }

        /// <summary>Heat set outright (a raid, tests, dev tools). Clamped to 0..100.</summary>
        public void SetHeat(float v) => Heat = Math.Max(0f, Math.Min(100f, v));

        /// <summary>Reputation set outright (tests, dev tools). Clamped to 0..max.</summary>
        public void SetReputation(float v) => Reputation = Math.Max(0f, Math.Min(Balance.ReputationMax, v));

        public RepTier Tier =>
            Reputation >= 1000f ? RepTier.Legendary :
            Reputation >= 750f ? RepTier.HighlyRespected :
            Reputation >= 500f ? RepTier.Professional :
            Reputation >= 250f ? RepTier.Established :
            Reputation >= 100f ? RepTier.WordSpreading : RepTier.Unknown;

        public HeatLevel HeatLevel =>
            Heat >= 80f ? HeatLevel.Extreme :
            Heat >= 60f ? HeatLevel.HighRisk :
            Heat >= 40f ? HeatLevel.Watched :
            Heat >= 20f ? HeatLevel.Attention : HeatLevel.LowProfile;

        public static string Name(RepTier t) => t switch
        {
            RepTier.Unknown => "Unknown",
            RepTier.WordSpreading => "Word spreading",
            RepTier.Established => "Established",
            RepTier.Professional => "Professional",
            RepTier.HighlyRespected => "Highly respected",
            RepTier.Legendary => "Legendary underground specialist",
            _ => t.ToString(),
        };

        public static string Name(HeatLevel h) => h switch
        {
            HeatLevel.LowProfile => "LOW PROFILE",
            HeatLevel.Attention => "ATTENTION",
            HeatLevel.Watched => "WATCHED",
            HeatLevel.HighRisk => "HIGH RISK",
            HeatLevel.Extreme => "EXTREME RISK",
            _ => h.ToString(),
        };

        /// <summary>Average new-job customers per day.</summary>
        public float ExpectedCustomersPerDay
        {
            get
            {
                float rep = Tier switch
                {
                    RepTier.Unknown => 1.6f,
                    RepTier.WordSpreading => 2.6f,
                    RepTier.Established => 3.6f,
                    RepTier.Professional => 4.6f,
                    RepTier.HighlyRespected => 5.6f,
                    _ => 6.5f,
                };
                rep += Reputation / 250f * 0.4f;
                float heat = HeatLevel switch
                {
                    HeatLevel.Watched => 0.8f,
                    HeatLevel.HighRisk => 0.65f,
                    HeatLevel.Extreme => 0.5f,
                    _ => 1f,
                };
                return rep * heat;
            }
        }
    }

    public enum RiskLevel { Low, Moderate, High }

    /// <summary>Per-campaign state for a country: ownership, today's risk, job toggle (design doc §36-§37).</summary>
    public sealed class CountryState
    {
        /// <summary>The rules as they are today. The evaluator always uses these.</summary>
        public CountrySpec Spec;
        /// <summary>The rules as printed in the player's handbook. Falls behind after a rule change.</summary>
        public CountrySpec HandbookSpec;
        public bool Owned;
        public bool AcceptingJobs = true;
        public float RiskModifier;
        public int RiskModifierUntilDay;
        public float PriceMultiplier = 1f;
        public int PriceMultiplierUntilDay;
        public int JobsDone;
        public int LastRuleChangeDay = -100;
        public string LastRuleChange = "";
        /// <summary>Demo only: visible but locked ("FULL GAME"). Never requested, sold or in the news.</summary>
        public bool FullGameOnly;
        /// <summary>Visa backlog news: visa prices and visa share go up until this day.</summary>
        public float VisaDemandMultiplier = 1f;
        public int VisaDemandUntilDay;
        /// <summary>The last rule change hit the visa page, not the passport (SHOP and handbook say "visa rules").</summary>
        public bool LastRuleChangeVisa;

        public string Id => Spec.Id;

        public float VisaDemand(int day) => day <= VisaDemandUntilDay ? VisaDemandMultiplier : 1f;

        /// <summary>Playable at this reputation: customers may ask for it, news may cover it, its handbook is for sale.</summary>
        public bool Requestable(float rep) => !FullGameOnly && (Owned || rep >= Spec.UnlockReputation);

        public float Demand(int day) => day <= PriceMultiplierUntilDay ? PriceMultiplier : 1f;

        public float Risk(int day)
        {
            float mod = day <= RiskModifierUntilDay ? RiskModifier : 0f;
            return Math.Max(0f, Math.Min(1f, Spec.BaseRisk + mod));
        }

        public RiskLevel RiskLevel(int day)
        {
            float r = Risk(day);
            return r >= 0.45f ? Sim.RiskLevel.High : r >= 0.25f ? Sim.RiskLevel.Moderate : Sim.RiskLevel.Low;
        }

        public bool HandbookOutdated => HandbookSpec != null && HandbookSpec != Spec;
    }
}
