using System;
using System.Collections.Generic;

namespace LegitEnough.Sim
{
    /// <summary>Where R.'s book stands. Append-only (saves store names).</summary>
    public enum CampaignPhase { Running, EndingReady, Endless, Evicted, ShutDown }

    /// <summary>One Sunday close of the book.</summary>
    public sealed class WeekRecord
    {
        public int Week, Due, Paid, Shortfall, Discount;
        public bool GoalMet;
    }

    /// <summary>Something that happens on a later morning: an envelope, a headline, a reputation hit.</summary>
    public sealed class DeferredEffect
    {
        public int Day;
        public string Id = "";
        public int Arg;
    }

    /// <summary>What the last raid took (for the morning card).</summary>
    public sealed class RaidReport
    {
        public int Day, Seized, OrdersLost;
    }

    /// <summary>Progress on R.'s request for the week (or the next LONG GAME milestone in endless).</summary>
    public sealed class GoalStatus
    {
        public string Text = "";
        public int Have, Need;
        public bool Met;
        /// <summary>The target is a ceiling (heat under 60): Have must stay below Need.</summary>
        public bool Below;
        /// <summary>"2 / 3" style progress ("heat 45 / under 60" for a ceiling), or "" when there is nothing to count.</summary>
        public string Progress => Need <= 0 ? "" : Below ? $"heat {Have} / under {Need}" : $"{Math.Min(Have, Need)} / {Need}";
    }

    /// <summary>
    /// All campaign state (R.'s book, Varga, the story arcs) in plain public fields, so the save
    /// writes and restores it as is. Null on a session that isn't a campaign.
    /// </summary>
    public sealed class CampaignState
    {
        public CampaignPhase Phase;
        public bool Easy;

        // ---- the book
        /// <summary>Paid early this week (R.'S BOOK app); comes off Sunday's collection.</summary>
        public int PaidThisWeek;
        /// <summary>A shortfall (with the penalty) carried to next Sunday.</summary>
        public int Owed;
        /// <summary>Earned by last week's goal: comes off this week's installment.</summary>
        public int DiscountNext;
        /// <summary>Lifetime paid to R.</summary>
        public int BookPaid;
        public bool BookPaidOff;

        // ---- stakes
        public int DebtNights, HotNights, Raids, FileDueDay, LastUndercoverDay = -100;
        public bool RaidTonight, ClosedToday, VargaMet, Heat40Sent, PlainclothesSent;
        /// <summary>Raids over the whole campaign (<see cref="Raids"/> restarts in endless mode).</summary>
        public int RaidsTotal;
        /// <summary>Test/dev: the next walk-in is one of Varga's people.</summary>
        public bool ForceUndercover;
        /// <summary>Test/dev: tonight counts as a night above 90 heat whatever the heat (DebugSetHeatNights).</summary>
        public bool DebugHotTonight;
        public RaidReport LastRaid;
        public int UndercoverSeen, UndercoverSpotted, FeesPaid, FeesRefused, FilesOpened;
        /// <summary>The day the campaign ended (eviction or shutdown), or the ending day.</summary>
        public int EndedDay;

        // ---- story
        /// <summary>The country on Marek's passport (Vuko asks where he went).</summary>
        public string MarekCountry = "";

        public readonly List<WeekRecord> Weeks = new List<WeekRecord>();
        public readonly List<DeferredEffect> Deferred = new List<DeferredEffect>();
        /// <summary>"brothers", "youssef", "accountant", "singer" -> where that story stands.</summary>
        public readonly Dictionary<string, string> Arcs = new Dictionary<string, string>();

        public bool Over => Phase == CampaignPhase.Evicted || Phase == CampaignPhase.ShutDown;
        /// <summary>The book still runs (weeks 1-6 and the extra week): tier rent is suspended (R1).</summary>
        public bool BookRunning => Phase == CampaignPhase.Running;

        /// <summary>Week of the campaign for a day: 1..6, then 7 for the extra week.</summary>
        public int Week(int day) => CampaignBalance.WeekOf(day);

        public string Arc(string id) => Arcs.TryGetValue(id, out var v) ? v : "";

        public int GoalsMet
        {
            get
            {
                int n = 0;
                foreach (var w in Weeks) if (w.GoalMet) n++;
                return n;
            }
        }
    }

    /// <summary>The campaign half of a night's report.</summary>
    public sealed class CampaignNight
    {
        /// <summary>Taken by R. tonight (Sunday collection).</summary>
        public int Collected, Due, Shortfall, Discount;
        /// <summary>A collection night (the Sunday close, or day 49 of the extra week).</summary>
        public bool Sunday, GoalMet;
        /// <summary>The week that just closed (Sunday) or is running.</summary>
        public int Week;
        /// <summary>Owed now, after the penalty (shortfall nights).</summary>
        public int OwedAfter;
        public readonly List<string> Warnings = new List<string>();
        public CampaignPhase PhaseAfter;
        public bool RaidTonight;
        public int DebtNights, HotNights;
    }

    /// <summary>Choice ids the campaign adds at the counter.</summary>
    public static class CampaignChoices
    {
        /// <summary>A story choice reaches Choose as this prefix + the StoryChoice id.</summary>
        public const string StoryPrefix = "story:";
        public const string FeePay = "fee_pay";
        public const string FeeRefuse = "fee_refuse";
    }
}
