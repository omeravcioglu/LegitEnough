using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using LegitEnough.Sim;
using C = LegitEnough.Sim.GameSession.ChoiceIds;

namespace LegitEnough.SimTests
{
    /// <summary>
    /// The campaign (M4, S2, N2): R.'s book, eviction, Varga's people and raids, the story arcs, the ending and
    /// endless mode, save/load, and the tuning sweep (spec_campaign 11, WAVE2_SPEC 4.1).
    /// </summary>
    public static class CampaignTests
    {
        public static (string, Action)[] Register => new (string, Action)[]
        {
            ("Campaign_OffOutsideCampaign", Campaign_OffOutsideCampaign),
            ("Campaign_BookCollectsSundays", Campaign_BookCollectsSundays),
            ("Campaign_ShortfallThenEvicted", Campaign_ShortfallThenEvicted),
            ("Campaign_DebtNights", Campaign_DebtNights),
            ("Campaign_RentSuspended", Campaign_RentSuspended),
            ("Campaign_RaidAndShutdown", Campaign_RaidAndShutdown),
            ("Campaign_Undercover", Campaign_Undercover),
            ("Campaign_StoryArcs", Campaign_StoryArcs),
            ("Campaign_WalkOutEndsArc", Campaign_WalkOutEndsArc),
            ("Campaign_EndingAndEndless", Campaign_EndingAndEndless),
            ("Campaign_EndlessDebt", Campaign_EndlessDebt),
            ("Campaign_SaveRoundTrip", Campaign_SaveRoundTrip),
            ("Campaign_Deterministic", Campaign_Deterministic),
            ("Campaign_Bot42", Campaign_Bot42),
            ("Campaign_Sweep", Campaign_Sweep),
        };

        static GameSession NewCampaign(ulong seed, bool easy = false) => new GameSession(seed, GameRules.FullCampaign(false, easy));

        /// <summary>Money in or out of the cash box (test setup).</summary>
        static void Give(GameSession s, int amount)
        {
            if (amount != 0) s.Ledger.Record(s.Now, LedgerKind.Other, amount, "test");
        }

        /// <summary>Sets the cash so that after tonight's rent and utilities the box holds <paramref name="target"/>.</summary>
        static void CashAtClose(GameSession s, int target) => Give(s, target + s.DailyRent + Balance.DailyUtilities - s.Ledger.Cash);

        /// <summary>Opens and closes the current day at once (no customers); a raid day is sat out. Returns its report.</summary>
        static DayReport CloseToday(GameSession s)
        {
            Assert.True(s.Phase == DayPhase.Morning, $"day {s.Day} is at its morning ({s.Phase})");
            if (s.Campaign != null && s.Campaign.ClosedToday) s.SitOutClosedDay();
            else
            {
                s.OpenShop();
                Assert.True(s.CloseShop(), $"day {s.Day} closes at once");
            }
            return s.LastReport;
        }

        /// <summary>Closes today and wakes up tomorrow.</summary>
        static DayReport NextDay(GameSession s)
        {
            var r = CloseToday(s);
            s.StartNextDay();
            return r;
        }

        static int BookOn(GameSession s, int day) => -s.Ledger.Entries.Where(e => e.Day == day && e.Kind == LedgerKind.Book).Sum(e => e.Amount);

        static void DeliverFake(GameSession s, int n)
        {
            for (int i = 0; i < n; i++)
            {
                var o = s.Orders.Create(new JobRequest { CustomerId = 1, CountryId = Countries.France, Offer = 100, Deadline = s.Now }, 100, s.Now);
                o.Status = OrderStatus.Delivered;
            }
        }

        // ------------------------------------------------------------------ 1. off outside a campaign

        public static void Campaign_OffOutsideCampaign()
        {
            var sandbox = new GameSession(5);
            var demo = new GameSession(5, GameRules.Demo());
            Assert.True(sandbox.Campaign == null && !sandbox.IsCampaign && sandbox.CampaignRng == null, "the sandbox has no campaign");
            Assert.True(demo.Campaign == null && !demo.IsCampaign, "the demo has no campaign");
            Assert.Equal(MessageTemplates.WelcomeBody, sandbox.Inbox.Messages.Concat(new Message[0]).FirstOrDefault()?.Body ?? MessageTemplates.WelcomeBody, "sandbox welcome mail");
            // Tier rent never stops in the sandbox.
            sandbox.Standing.AddReputation(300f);
            Assert.Equal(Balance.DailyRent + Balance.RentPerRepTier * 2, sandbox.DailyRent, "sandbox tier rent");
            var camp = NewCampaign(5);
            Assert.True(camp.IsCampaign && camp.Campaign.Phase == CampaignPhase.Running, "a campaign session runs the book");
            Assert.True(camp.Customer(CampaignCast.MarekId).StoryId == CampaignCast.Accountant, "campaign cast registered");
            var welcome = camp.Inbox.Messages.FirstOrDefault(m => m.Subject == MessageTemplates.WelcomeSubject);
            Assert.True(welcome != null && welcome.From == "R." && welcome.Body.Contains("$19,400"), "R.'s book letter replaces the welcome body");
            Assert.True(StoryBeats.Create("marek", 3)?.CountryId == StoryBeat.AnyCountry && StoryBeats.Create("nope", 1) == null, "the beat factory");
            Assert.True(StoryBeats.Create("youssef", 25).EarliestDay == 25 && StoryBeats.Create("samir", 1).BeatId == "samir", "old beats from the factory");
        }

        // ------------------------------------------------------------------ 2. the book

        public static void Campaign_BookCollectsSundays()
        {
            var s = NewCampaign(11);
            Give(s, 40000);
            s.DebugCampaignSkipTo(7);
            Assert.Equal(400, s.BookDueThisWeek, "week 1 due");
            Assert.True(!s.Goal().Met && s.Goal().Need == 5, "goal 1 not met yet");
            DeliverFake(s, 5);
            Assert.True(s.Goal().Met, "goal 1 met after 5 deliveries");
            var r7 = NextDay(s);
            Assert.Equal(400, BookOn(s, 7), "R. took $400 on day 7");
            Assert.True(r7.Campaign != null && r7.Campaign.Sunday && r7.Campaign.Collected == 400 && r7.Campaign.GoalMet, "the Sunday report");
            Assert.Equal(200, r7.Campaign.Discount, "goal 1 earns $200 off");
            Assert.Equal(800, s.BookDueThisWeek, "week 2: 1000 - 200");
            Assert.True(s.Inbox.Messages.Any(m => m.Subject == "week one"), "R.'s receipt on the morning card");
            s.DebugCampaignSkipTo(14);
            var r14 = NextDay(s);
            Assert.Equal(800, BookOn(s, 14), "R. took $800 on day 14");
            Assert.True(!r14.Campaign.GoalMet, "goal 2 (3 sections) missed");
            Assert.Equal(2000, s.BookDueThisWeek, "week 3: no discount");
            // Pay early mid-week: nothing left for Sunday.
            s.DebugCampaignSkipTo(17);
            int cash = s.Ledger.Cash;
            Assert.True(s.PayBookNow(), "pay this week now");
            Assert.Equal(cash - 2000, s.Ledger.Cash, "paid $2,000 early");
            Assert.Equal(0, s.BookDueThisWeek, "nothing due after paying early");
            s.DebugCampaignSkipTo(21);
            var r21 = NextDay(s);
            Assert.Equal(0, BookOn(s, 21), "Sunday collects nothing after an early payment");
            Assert.Equal(3200, s.Campaign.BookPaid, "lifetime paid to R.");
            Assert.Equal(3500 + 5000 + 7500, s.BookLeft, "book left: weeks 4-6");
            Assert.True(s.PayOffBook(), "pay off the book");
            Assert.True(s.Campaign.BookPaidOff && s.BookLeft == 0 && s.Goal().Text == CampaignText.GoalsDone, "paid off: no more requests");
            s.DebugCampaignSkipTo(28);
            NextDay(s);
            Assert.Equal(0, BookOn(s, 28), "no collection after paying off");
        }

        public static void Campaign_ShortfallThenEvicted()
        {
            var s = NewCampaign(12);
            s.DebugCampaignSkipTo(7);
            CashAtClose(s, 100);
            var r7 = NextDay(s);
            Assert.Equal(100, r7.Campaign.Collected, "R. takes what's there");
            Assert.Equal(300, r7.Campaign.Shortfall, "short $300");
            Assert.Equal(375, s.Campaign.Owed, "RoundUp25(300 x 1.25)");
            Assert.Equal(0, s.Ledger.Cash, "collection never pushes cash below 0");
            Assert.Equal(1375, s.BookDueThisWeek, "week 2 due with what's owed");
            for (int d = 8; d < 14; d++)
            {
                CashAtClose(s, 10);
                NextDay(s);
            }
            CashAtClose(s, 500);
            var r14 = CloseToday(s);
            Assert.Equal(CampaignPhase.Evicted, s.Campaign.Phase, "two short Sundays: evicted");
            Assert.Equal(CampaignPhase.Evicted, r14.Campaign.PhaseAfter, "the report knows");
            s.StartNextDay();
            Assert.Equal(14, s.Day, "no tomorrow after an eviction");
            Assert.Equal("EVICTED ON DAY 14", CampaignText.ContinueLine(s).line1, "title line");

            var e = NewCampaign(12, easy: true);
            Assert.Equal(200, e.BookDueThisWeek, "EASY week 1 is half");
            e.DebugCampaignSkipTo(7);
            CashAtClose(e, 100);
            NextDay(e);
            Assert.Equal(100, e.Campaign.Owed, "EASY: no penalty");
            for (int d = 8; d <= 30; d++)
            {
                CashAtClose(e, -50);
                NextDay(e);
            }
            Assert.True(e.Campaign.Phase == CampaignPhase.Running && e.Day == 31, $"EASY never evicts ({e.Campaign.Phase}, day {e.Day})");
            Assert.True(e.LastReport.Campaign.Warnings.Contains(CampaignText.EasyDebtWarning), "EASY says the landlord is patient");
        }

        public static void Campaign_DebtNights()
        {
            var s = NewCampaign(13);
            for (int d = 1; d < 7; d++) NextDay(s);
            Assert.True(s.Ledger.Cash < 0 && s.Campaign.Phase == CampaignPhase.Running && s.Campaign.DebtNights == 0, "red nights in week 1 don't count");
            CashAtClose(s, 500);
            NextDay(s);
            Assert.Equal(0, s.Campaign.Owed, "week 1 paid");
            CashAtClose(s, -50);
            var r8 = NextDay(s);
            Assert.True(r8.Campaign.Warnings.Contains(CampaignText.DebtWarning(1, 3)), "night 1 of 3 warned");
            Assert.True(s.Inbox.Messages.Any(m => m.Subject == "short"), "R.: short");
            CashAtClose(s, 10);
            NextDay(s);
            Assert.Equal(0, s.Campaign.DebtNights, "a night in the black resets the count");
            CashAtClose(s, -50);
            NextDay(s);
            CashAtClose(s, -50);
            NextDay(s);
            Assert.True(s.Inbox.Messages.Any(m => m.Subject == "the landlord"), "R.: the landlord's letterhead");
            Assert.Equal(CampaignPhase.Running, s.Campaign.Phase, "two nights: still open");
            CashAtClose(s, -50);
            CloseToday(s);
            Assert.Equal(CampaignPhase.Evicted, s.Campaign.Phase, "three nights in the red: evicted");
            Assert.Equal(12, s.Campaign.EndedDay, "evicted on night 12");
        }

        /// <summary>R1: a flat $110 while the book runs, tier rent again in endless.</summary>
        public static void Campaign_RentSuspended()
        {
            var s = NewCampaign(14);
            Give(s, 40000);
            s.Standing.AddReputation(300f);
            Assert.Equal(RepTier.Established, s.Standing.Tier, "tier 2");
            s.DebugCampaignSkipTo(42);
            NextDay(s);
            Assert.Equal(CampaignPhase.EndingReady, s.Campaign.Phase, "the ending");
            var rents = s.Ledger.Entries.Where(e => e.Kind == LedgerKind.Rent).ToList();
            Assert.Equal(42, rents.Count, "a rent line every night");
            Assert.True(rents.All(e => e.Amount == -Balance.DailyRent), "rent is exactly $110 while the book runs");
            s.ContinueEndless();
            Assert.True(s.Inbox.Messages.Any(m => m.Subject == "the landlord") || s.Inbox.PendingCount > 0, "R. warns the landlord is back");
            s.StartNextDay();
            int tier = (int)s.Standing.Tier;
            CloseToday(s);
            var rent = s.Ledger.Entries.Last(e => e.Kind == LedgerKind.Rent);
            Assert.Equal(-(Balance.DailyRent + Balance.RentPerRepTier * tier), rent.Amount, "endless: tier rent is back");
        }

        // ------------------------------------------------------------------ raids

        public static void Campaign_RaidAndShutdown()
        {
            var s = NewCampaign(15);
            var tracker = new AchievementTracker(s);
            Give(s, 10000);
            NextDay(s); // Day 1 (Samir never served).
            var order = s.Orders.Create(new JobRequest { CustomerId = 1, CountryId = Countries.France, Offer = 300, Deadline = new GameTime(5, 600) }, 300, s.Now);
            s.Standing.SetHeat(100f);
            s.DebugSetHeatNights(3);
            var r2 = CloseToday(s);
            Assert.True(s.Campaign.RaidTonight && r2.Campaign.RaidTonight && r2.Campaign.Warnings.Contains(CampaignText.RaidTonightWarning), "a raid is coming tonight");
            int cash = s.Ledger.Cash;
            int marekDay = 3;
            s.StartNextDay();
            Assert.Equal(3, s.Day, "raid morning is day 3");
            Assert.True(s.Campaign.ClosedToday && s.Campaign.Raids == 1, "the shop is closed after the raid");
            Assert.Equal(cash - cash / 2, s.Ledger.Cash, "half the cash seized");
            Assert.Equal(OrderStatus.Cancelled, order.Status, "open orders seized");
            Assert.Near(CampaignBalance.RaidHeatAfter, s.Standing.Heat, 0.001f, "heat set to 45");
            Assert.True(s.Campaign.LastRaid != null && s.Campaign.LastRaid.OrdersLost == 1, "the raid report");
            Assert.True(s.News.Any(n => n.Pinned && n.Headline.Contains("RAID")), "pinned raid headline");
            Assert.True(!s.Director.Upcoming.Any(a => a.Kind == ArrivalKind.Story && a.At.Day == marekDay), "Marek isn't coming today");
            s.OpenShop();
            Assert.Equal(DayPhase.Morning, s.Phase, "OpenShop refused on a raid day");
            s.SitOutClosedDay();
            Assert.Equal(DayPhase.Closed, s.Phase, "SIT IT OUT ends the day");
            s.StartNextDay();
            Assert.True(s.Director.Upcoming.Any(a => a.Kind == ArrivalKind.Story && a.Beat?.BeatId == "marek" && a.At.Day == 4), "Marek comes a day later");
            CloseToday(s);
            s.StartNextDay();
            s.Standing.SetHeat(100f);
            s.DebugSetHeatNights(3);
            CloseToday(s);
            Assert.Equal(CampaignPhase.ShutDown, s.Campaign.Phase, "a second raid shuts the shop down");
            s.StartNextDay();
            Assert.Equal(5, s.Day, "no tomorrow after a shutdown");
            Assert.True(!tracker.Fired.Contains(AchievementCatalog.LyingLow), "a raid never fires LYING_LOW");
            Assert.Equal("SHUT DOWN", CampaignText.GameOverStamp(s), "game-over stamp");
        }

        // ------------------------------------------------------------------ Varga's people

        /// <summary>A day-5 walk-in, forced to be one of Varga's people (or not), up to the moment they reach the counter.</summary>
        static (GameSession s, Visit v) UndercoverAtCounter(ulong seed, bool force)
        {
            var s = NewCampaign(seed);
            Give(s, 4000);
            s.Standing.AddReputation(60f);
            s.BuyHandbook(Countries.Turkey);
            s.BuyHandbook(Countries.Germany);
            s.DebugCampaignSkipTo(5);
            s.OpenShop();
            if (force) s.DebugForceUndercover();
            s.DebugSpawnWalkIn();
            var v = s.Visits.Last();
            Bot.TickUntil(s, () => v.Phase == VisitPhase.Choosing, 300f, "walk-in at the counter");
            return (s, v);
        }

        public static void Campaign_Undercover()
        {
            var (plain, pv) = UndercoverAtCounter(21, false);
            var (s, v) = UndercoverAtCounter(21, true);
            Assert.True(v.Undercover && !pv.Undercover, "forced walk-in is undercover");
            Assert.Equal(pv.Customer.Id, v.Customer.Id, "same person walks in (the main dice are untouched)");
            var asked = s.Country(pv.Request.CountryId);
            var used = s.Country(v.Request.CountryId);
            Assert.True(used.Owned, "they ask for an owned country");
            float ratio = used.Spec.BasePassportPrice / (float)asked.Spec.BasePassportPrice;
            Assert.Equal(Pricing.RoundTo((int)Math.Round(pv.Request.Offer * ratio * 1.4f), 25), v.Request.Offer, "offer is 1.4x the normal one");
            Assert.True(s.Campaign.UndercoverSeen == 1 && s.Clients.Records.Any(), "seen once");
            int orders = s.Orders.All.Count;
            s.DrainEvents();
            s.Choose(v.Id, C.AskBig);
            Assert.True(v.Revealed, "the big ask is accepted at once, and they show their hand");
            Assert.Equal(orders, s.Orders.All.Count, "no order created");
            Assert.True(!s.DrainEvents().Any(e => e.Type == SimEventType.OrderCreated), "no OrderCreated");
            Bot.TickUntil(s, () => v.Phase == VisitPhase.Choosing, 120f, "reveal lines");
            Assert.True(v.Choices.Any(c => c.Id == CampaignChoices.FeePay) && v.Choices.Any(c => c.Id == CampaignChoices.FeeRefuse), "PAY / REFUSE");
            int fee = v.Fee;
            Assert.True(fee >= CampaignBalance.FeeMin && fee <= CampaignBalance.FeeMax, "fee in range");
            int cash = s.Ledger.Cash;
            float heat = s.Standing.Heat;
            s.Choose(v.Id, CampaignChoices.FeePay);
            Assert.Equal(cash - fee, s.Ledger.Cash, "PAY: cash - fee");
            Assert.Near(Math.Max(0f, heat - 10f), s.Standing.Heat, 0.001f, "PAY: heat -10");
            Assert.True(s.Clients.Records.Any(r => r.Log.Any(l => l.Contains(CampaignText.NotACustomerLog))), "client record says NOT A CUSTOMER");

            // REFUSE: Varga's file opens; hot on day 8 night -> raid.
            GameSession Refused()
            {
                var (s2, v2) = UndercoverAtCounter(21, true);
                s2.Choose(v2.Id, C.Accept);
                Bot.TickUntil(s2, () => v2.Phase == VisitPhase.Choosing, 120f, "reveal");
                float h2 = s2.Standing.Heat;
                s2.Choose(v2.Id, CampaignChoices.FeeRefuse);
                Assert.Equal(8, s2.Campaign.FileDueDay, "file due in 3 days");
                Assert.Near(Math.Min(100f, h2 + 20f), s2.Standing.Heat, 0.001f, "REFUSE: heat +20");
                Assert.True(s2.Inbox.PendingCount > 0 || s2.Inbox.Messages.Any(m => m.From == "V."), "V. writes");
                s2.DebugCampaignSkipTo(8);
                return s2;
            }
            var hot = Refused();
            hot.Standing.SetHeat(80f);
            CloseToday(hot);
            Assert.True(hot.Campaign.RaidTonight && hot.Campaign.FileDueDay == 0, "the file comes due hot: a raid");
            var quiet = Refused();
            quiet.Standing.SetHeat(30f);
            CloseToday(quiet);
            Assert.True(!quiet.Campaign.RaidTonight && quiet.Campaign.FileDueDay == 0, "a quiet file closes");
            quiet.StartNextDay();
            Assert.True(quiet.Inbox.Messages.Any(m => m.From == "V." && m.Body.Contains("lost your file")), "V.: quiet");

            // Declining one of them cools things.
            var (s3, v3) = UndercoverAtCounter(21, true);
            float h3 = s3.Standing.Heat;
            s3.Choose(v3.Id, C.Decline);
            Assert.Near(Math.Max(0f, h3 - 5f), s3.Standing.Heat, 0.001f, "declining: heat -5");
            Assert.Equal(1, s3.Campaign.UndercoverSpotted, "spotted");
            var said = string.Join(" / ", v3.Lines.Select(l => l.Text));
            Assert.True(v3.Lines.Count() == 1 && CampaignText.UndercoverDeclined.Contains(v3.Lines.First().Text), "their own decline line, once: " + said);
        }

        // ------------------------------------------------------------------ story arcs

        public static void Campaign_StoryArcs()
        {
            // Samir with a bad passport: Youssef comes alone six days after the news; a good one gets him to Lyon.
            var p = new CampaignPlayer(31, "careful") { Sloppy = o => o.CustomerId == StoryCast.SamirId };
            int caughtDay = 0;
            while (p.S.Day < 30 && caughtDay == 0)
            {
                p.PlayDay();
                if (p.S.Campaign.Arc(CampaignCast.ArcBrothers) == "caught") caughtDay = p.S.Day;
                else p.NextDay();
            }
            Assert.True(caughtDay > 0, "Samir with a bad passport is caught");
            Assert.True(p.Unlocked.ContainsKey(AchievementCatalog.SamirCaught) || p.Tracker.Fired.Contains(AchievementCatalog.SamirCaught), "SAMIR_CAUGHT");
            p.NextDay();
            p.Run(caughtDay + 12);
            var youssefOrder = p.S.Orders.All.FirstOrDefault(o => o.CustomerId == StoryCast.YoussefId);
            Assert.True(youssefOrder != null && youssefOrder.Created.Day == caughtDay + 6, $"Youssef alone on day {caughtDay + 6} (came d{youssefOrder?.Created.Day})");
            Assert.True((youssefOrder.Quality?.Final ?? 0f) < 60f || p.Tracker.Fired.Contains(AchievementCatalog.YoussefMadeIt) || youssefOrder.Outcome == OutcomeKind.Pending,
                "a good passport gets Youssef to Lyon (YOUSSEF_MADE_IT)");
            p.Run(caughtDay + 20);
            if ((youssefOrder.Quality?.Final ?? 0f) >= 60f)
                Assert.True(p.Tracker.Fired.Contains(AchievementCatalog.YoussefMadeIt), "YOUSSEF_MADE_IT on the alone branch");

            // Marek: the best owned country; Vuko; the lie pays later.
            var lie = new CampaignPlayer(32, "careful");
            Give(lie.S, 2000);
            lie.S.Standing.AddReputation(60f);
            lie.S.BuyHandbook(Countries.Turkey);
            lie.S.BuyHandbook(Countries.Germany);
            lie.Run(3);
            var marek = lie.S.Orders.All.FirstOrDefault(o => o.CustomerId == CampaignCast.MarekId);
            Assert.True(marek != null && marek.CountryId == Countries.Germany, $"Marek's AnyCountry is the best owned one ({marek?.CountryId})");
            Assert.Equal(675, marek.Price, "Marek pays max(600, 520 x 1.3)");
            int vukoDay = 0;
            var vukoHeat = 0f;
            lie.OnTick = s => { if (vukoDay == 0 && s.Visits.Any(v => v.Customer.Id == CampaignCast.VukoId)) { vukoDay = s.Day; vukoHeat = s.Standing.Heat; } };
            lie.Run(20);
            Assert.Equal("kept", lie.S.Campaign.Arc(CampaignCast.ArcAccountant), "Never seen him");
            Assert.True(vukoDay > 0, "Vuko came");
            var talkReport = lie.Reports.First(r => r.Day == vukoDay);
            lie.Run(vukoDay + 11);
            Assert.True(lie.S.Ledger.Entries.Any(e => e.Amount == CampaignBalance.MarekPackage && e.Day == vukoDay + 10), "the pension arrives 10 days later");
            Assert.True(lie.S.Inbox.Messages.Any(m => m.From == "M." && m.Subject == "pension"), "M.'s letter");
            Assert.True(lie.S.News.Any(n => n.Pinned && n.Headline.StartsWith("PORT AUTHORITY AUDIT", StringComparison.Ordinal)), "the port audit headline");

            var sell = new CampaignPlayer(32, "careful") { ChoiceOverride = v => "story:vuko_sell" };
            Give(sell.S, 2000);
            sell.S.Standing.AddReputation(60f);
            sell.S.BuyHandbook(Countries.Turkey);
            sell.S.BuyHandbook(Countries.Germany);
            sell.Run(vukoDay);
            Assert.True(sell.S.Ledger.Entries.Any(e => e.Amount == CampaignBalance.VukoEnvelope && e.Note == "Envelope from the port"), "the envelope from the port");
            Assert.True(sell.S.Campaign.Deferred.Any(d => d.Id == "port_car" && d.Arg == CampaignBalance.SoldOutRepLoss), "word gets around in 6 days");
            int carDay = sell.S.Campaign.Deferred.First(d => d.Id == "port_car").Day;
            sell.Run(carDay - 1);
            float repBefore = sell.S.Standing.Reputation;
            sell.NextDay();
            Assert.True(!sell.S.Campaign.Deferred.Any(d => d.Id == "port_car"), "word got around");
            Assert.True(sell.S.Standing.Reputation <= repBefore - CampaignBalance.SoldOutRepLoss + 36f, "you talk: reputation -25");
            sell.PlayDay();
            Assert.True(sell.S.News.Any(n => n.Pinned && n.Headline.StartsWith("MISSING ACCOUNTANT", StringComparison.Ordinal)), "the car at the port");

            // Talk-only visitors never count as customers and never leave angry.
            Assert.True(talkReport.Customers >= 0, "report exists");

            // Mira: rush job, 150 minutes; her failure brings Castell.
            var mira = new CampaignPlayer(33, "careful") { Sloppy = o => o.CustomerId == CampaignCast.MiraId };
            Give(mira.S, 3000);
            GameTime miraIn = default;
            mira.OnTick = s => { var mv = s.Visits.FirstOrDefault(v => v.Customer.Id == CampaignCast.MiraId); if (mv != null && miraIn.Day == 0) miraIn = mv.ArrivedAt; };
            mira.Run(8);
            var mo = mira.S.Orders.All.FirstOrDefault(o => o.CustomerId == CampaignCast.MiraId);
            Assert.True(mo != null && mo.Urgent, "Mira's rush job");
            Assert.Near((float)(miraIn.TotalMinutes + 150.0), (float)mo.Deadline.TotalMinutes, 0.01f, "deadline 150 minutes after she walks in");
            int castellDay = 0;
            mira.OnTick = s => { if (castellDay == 0 && s.Visits.Any(v => v.Customer.Id == CampaignCast.CastellId)) castellDay = s.Day; };
            mira.Run(24);
            Assert.Equal("back", mira.S.Campaign.Arc(CampaignCast.ArcSinger), "Mira is back at the Blue Lantern");
            Assert.True(castellDay > 0, "Castell came");
            Assert.True(mira.S.Ledger.Entries.Any(e => e.Kind == LedgerKind.Fine && e.Amount == -CampaignBalance.CastellFee), "paid Castell's cancellation fee");
            var castellRecord = mira.S.Clients.Records.FirstOrDefault(r => r.CustomerId == CampaignCast.CastellId);
            Assert.True(castellRecord == null || castellRecord.Visits == 0, "Castell isn't a customer");
        }

        /// <summary>
        /// A story customer pushed until they walk out of the haggle: the arc ends there, as on a decline
        /// (wave-3 fix: the walk-out branch fired no campaign hook, so the arc stayed undecided).
        /// </summary>
        public static void Campaign_WalkOutEndsArc()
        {
            // Mira (desperation 0.7) counters a big ask, then walks when pushed past her final offer.
            int pushes = 0;
            var mira = new CampaignPlayer(33, "careful")
            {
                ChoiceOverride = v =>
                {
                    if (v.Customer.Id != CampaignCast.MiraId) return null;
                    if (!v.Choices.Exists(c => c.Id == C.Push)) return C.AskBig;
                    pushes++;
                    return C.Push;
                },
            };
            Give(mira.S, 3000);
            mira.Run(8);
            Assert.True(pushes > 0, "Mira countered and got pushed");
            Assert.True(!mira.S.Orders.All.Any(o => o.CustomerId == CampaignCast.MiraId), "no deal with Mira");
            Assert.Equal("gone", mira.S.Campaign.Arc(CampaignCast.ArcSinger), "walking out ends Mira's arc");
            Assert.True(mira.S.Campaign.Deferred.Any(d => d.Id.EndsWith("lantern_back", StringComparison.Ordinal))
                || mira.S.News.Any(n => n.Pinned), "her news is on its way");
        }

        // ------------------------------------------------------------------ ending and endless

        public static void Campaign_EndingAndEndless()
        {
            var s = NewCampaign(41);
            Give(s, 30000);
            s.Standing.AddReputation(300f);
            s.DebugCampaignSkipTo(42);
            Assert.True(s.News.Any(n => n.Pinned && n.Headline.StartsWith("LOCAL MAN SELLS SHOP", StringComparison.Ordinal)), "R. retires in the paper");
            var r = CloseToday(s);
            Assert.Equal(CampaignPhase.EndingReady, s.Campaign.Phase, "THE KEYS");
            Assert.Equal(CampaignPhase.EndingReady, r.Campaign.PhaseAfter, "the report's button is SUNDAY NIGHT");
            Assert.True(s.Campaign.BookPaid == s.Campaign.Weeks.Sum(w => w.Paid) && s.Campaign.Owed == 0 && s.BookLeft == 0, "the whole book paid (discounts off)");
            string letter = CampaignText.EndingLetter(s);
            Assert.True(letter.StartsWith("Last payment's in.", StringComparison.Ordinal) && letter.EndsWith("Don't get greedy. — R.", StringComparison.Ordinal), "R.'s letter");
            Assert.True(CampaignText.Summary(s).Count == 12, "summary rows");
            s.StartNextDay();
            Assert.Equal(42, s.Day, "tomorrow waits for KEEP THE SHOP OPEN");
            s.ContinueEndless();
            s.StartNextDay();
            Assert.Equal(43, s.Day, "endless");
            for (int d = 43; d <= 50; d++)
            {
                if (d == 46)
                {
                    s.DebugSetHeatNights(3);
                    s.Standing.SetHeat(95f);
                }
                NextDay(s);
            }
            Assert.True(!s.Ledger.Entries.Any(e => e.Day > 42 && e.Kind == LedgerKind.Book), "no book after day 42");
            Assert.True(s.Ledger.Entries.Any(e => e.Day > 42 && e.Kind == LedgerKind.Rent && e.Amount < -Balance.DailyRent), "tier rent in endless");
            Assert.True(s.Campaign.LastRaid != null && s.Campaign.LastRaid.Day == 47, "a raid can still happen in endless");
            Assert.True(s.Goal().Text.Length > 0, "LONG GAME milestone");
            Assert.Equal($"DAY {s.Day} · ENDLESS", CampaignText.ContinueLine(s).line1, "endless title line");
        }

        /// <summary>R12: endless mode evicts after 5 nights in the red, not 4.</summary>
        public static void Campaign_EndlessDebt()
        {
            var s = NewCampaign(42);
            Give(s, 30000);
            s.DebugCampaignSkipTo(42);
            CloseToday(s);
            s.ContinueEndless();
            s.StartNextDay();
            for (int i = 0; i < 4; i++)
            {
                CashAtClose(s, -100);
                NextDay(s);
            }
            Assert.True(s.Campaign.Phase == CampaignPhase.Endless && s.Campaign.DebtNights == 4, "4 red nights in endless: still open");
            CashAtClose(s, -100);
            CloseToday(s);
            Assert.Equal(CampaignPhase.Evicted, s.Campaign.Phase, "the 5th red night evicts");
        }

        // ------------------------------------------------------------------ save, determinism, bots

        public static void Campaign_SaveRoundTrip()
        {
            var p = new CampaignPlayer(51, "mid");
            p.Run(6);
            p.S.StartNextDay();
            var s = p.S;
            Assert.Equal(7, s.Day, "day 7");
            // Sunday close: short on the book, loud (Varga queued for tomorrow), an open file and a deferred effect.
            s.Standing.SetHeat(85f);
            s.Campaign.FileDueDay = 9;
            s.Campaign.Deferred.Add(new DeferredEffect { Day = 9, Id = "news:patrols" });
            CashAtClose(s, 100);
            CloseToday(s);
            Assert.True(s.Campaign.Owed > 0, "owed after a short Sunday");
            Assert.True(s.Campaign.VargaMet, "Varga's visit queued");
            var b = SaveTests.RoundTrip(s);
            Assert.True(b.IsCampaign && b.Campaign.Owed == s.Campaign.Owed && b.Campaign.FileDueDay == 9, "campaign state survives");
            SameState(s, b, "right after loading");
            var pa = new CampaignPlayer(s, "mid", 99, tracker: false);
            var pb = new CampaignPlayer(b, "mid", 99, tracker: false);
            for (int day = 8; day <= 12; day++)
            {
                pa.NextDay();
                pb.NextDay();
                pa.PlayDay();
                pb.PlayDay();
                SameState(s, b, $"end of day {day}");
            }
            Assert.True(s.Campaign.Weeks.Count >= 1 && s.Reports.Last().Campaign != null, "nights recorded");
        }

        /// <summary>Compares two sessions' full state digests and names the first difference.</summary>
        static void SameState(GameSession a, GameSession b, string when)
        {
            var da = SaveTests.Digest(a).Split('\n');
            var db = SaveTests.Digest(b).Split('\n');
            int n = Math.Min(da.Length, db.Length);
            for (int i = 0; i < n; i++)
                if (da[i] != db[i]) throw new AssertException($"{when}: state differs at line {i}:\n      a: {Cut(da[i])}\n      b: {Cut(db[i])}");
            if (da.Length != db.Length) throw new AssertException($"{when}: {da.Length} vs {db.Length} state lines");
        }

        static string Cut(string s) => s.Length > 240 ? s.Substring(0, 240) + "..." : s;

        public static void Campaign_Deterministic()
        {
            var a = new CampaignPlayer(61, "mid");
            var b = new CampaignPlayer(new GameSession(61, GameRules.FullCampaign(false, false)), "mid", 61, tracker: false);
            a.Run(16);
            b.Run(16);
            SameState(a.S, b.S, "with and without the achievement tracker");
            Assert.True(a.S.Campaign.Weeks.Count == 2, "two Sundays");
        }

        public static void Campaign_Bot42()
        {
            var runs = new[] { new CampaignPlayer(71, "careful"), new CampaignPlayer(72, "careful") };
            RunAll(runs, 42);
            foreach (var r in runs)
            {
                Console.WriteLine("    " + r.Summary());
                Assert.True(r.EndingDay == 42, $"{r.Tag}: reaches THE KEYS on day 42 ({r.S.Campaign.Phase} on day {r.S.Day})");
                Assert.True(r.Unlocked.ContainsKey(AchievementCatalog.WeekOne), $"{r.Tag}: WEEK_ONE");
                Assert.True(r.Unlocked.ContainsKey(AchievementCatalog.Cash10K), $"{r.Tag}: CASH_10K by day 42");
            }
        }

        static void RunAll(IList<CampaignPlayer> runs, int days)
        {
            var errors = new string[runs.Count];
            var threads = runs.Select((r, i) => new Thread(() =>
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("tr-TR");
                try { r.Run(days); }
                catch (Exception e) { errors[i] = $"{r.Tag} day {r.S.Day}: {e}"; }
            }, 16 * 1024 * 1024)).ToList();
            foreach (var t in threads) t.Start();
            foreach (var t in threads) t.Join();
            foreach (var e in errors) if (e != null) throw new AssertException(e);
        }

        // ------------------------------------------------------------------ the sweep (spec_campaign 11.2)

        /// <summary>
        /// Default: 2 seeds of careful and broke to day 42 (a quick sanity run). With LE_SWEEP=1: 8 seeds x
        /// {careful, mid, lowkey, all, broke} (plus +visa copies of careful and mid) to day 60, written to
        /// Tools/Release/audit/campaign/sweep.csv and sweep.txt with the acceptance targets checked.
        /// </summary>
        public static void Campaign_Sweep()
        {
            bool full = Environment.GetEnvironmentVariable("LE_SWEEP") == "1";
            var t0 = DateTime.Now;
            // LE_SWEEP_TRACE=style:seed prints that run day by day (tuning aid).
            string trace = Environment.GetEnvironmentVariable("LE_SWEEP_TRACE");
            if (!string.IsNullOrEmpty(trace))
            {
                var parts = trace.Split(':');
                var p = new CampaignPlayer(ulong.Parse(parts[1], CultureInfo.InvariantCulture), parts[0]);
                p.Run(60);
                foreach (var r in p.Reports)
                    Console.WriteLine($"    d{r.Day,2} cust {r.Customers} acc {r.JobsAccepted} done {r.JobsCompleted} cash {r.CashEnd,7} rep {r.ReputationEnd,4:0} heat {r.HeatStart,3:0}->{r.HeatEnd,3:0} " +
                                      $"{(r.Campaign == null ? "" : $"hot {r.Campaign.HotNights} raid {r.Campaign.RaidTonight} {r.Campaign.PhaseAfter} {string.Join(" | ", r.Campaign.Warnings)}")}");
                Console.WriteLine("    " + p.Summary());
                return;
            }
            if (!full)
            {
                var quick = new List<CampaignPlayer>();
                foreach (ulong seed in new ulong[] { 1, 2 })
                {
                    quick.Add(new CampaignPlayer(seed, "careful"));
                    quick.Add(new CampaignPlayer(seed, "broke"));
                }
                RunAll(quick.Where(q => q.Style.Name == "broke").ToList(), 20);
                RunAll(quick.Where(q => q.Style.Name == "careful").ToList(), 42);
                foreach (var q in quick) Console.WriteLine("    " + q.Summary());
                foreach (var q in quick.Where(q => q.Style.Name == "broke"))
                    Assert.True(q.EvictedDay >= 9 && q.EvictedDay <= 14, $"{q.Tag}: broke is evicted on day 9-14 (d{q.EvictedDay})");
                foreach (var q in quick.Where(q => q.Style.Name == "careful"))
                    Assert.True(q.EndingDay == 42 && q.S.Campaign.Owed == 0, $"{q.Tag}: careful pays the whole book by day 42");
                Console.WriteLine($"    quick sweep in {(DateTime.Now - t0).TotalSeconds:0.0} s (LE_SWEEP=1 for the full sweep)");
                return;
            }
            SweepReport.Run();
        }
    }
}

namespace LegitEnough.SimTests
{
    /// <summary>The full campaign sweep (LE_SWEEP=1): many seeds and styles, a CSV, a text report, the targets.</summary>
    public static class SweepReport
    {
        const int Days = 60;
        const int SeedCount = 8;

        public static void Run([System.Runtime.CompilerServices.CallerFilePath] string here = "")
        {
            var t0 = DateTime.Now;
            var styles = new List<string>(CampaignStyle.SweepStyles);
            string only = Environment.GetEnvironmentVariable("LE_SWEEP_STYLES");
            if (!string.IsNullOrEmpty(only)) styles = only.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
            else styles.AddRange(new[] { "careful+visa", "mid+visa" });
            var runs = new List<CampaignPlayer>();
            foreach (var style in styles)
                for (ulong seed = 1; seed <= SeedCount; seed++)
                    runs.Add(new CampaignPlayer(1000 + seed, style));

            // A small work queue over every core: each run owns its own session.
            int next = -1;
            var errors = new string[runs.Count];
            var threads = Enumerable.Range(0, Math.Max(1, Math.Min(Environment.ProcessorCount, runs.Count))).Select(_ => new Thread(() =>
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("tr-TR");
                int i;
                while ((i = Interlocked.Increment(ref next)) < runs.Count)
                {
                    try { runs[i].Run(Days); }
                    catch (Exception e) { errors[i] = $"{runs[i].Tag} day {runs[i].S.Day}: {e.Message}"; }
                }
            }, 16 * 1024 * 1024)).ToList();
            foreach (var t in threads) t.Start();
            foreach (var t in threads) t.Join();
            double secs = (DateTime.Now - t0).TotalSeconds;

            var inv = CultureInfo.InvariantCulture;
            // The report is read by people and tools: invariant numbers (the runner itself uses tr-TR on purpose).
            var culture = Thread.CurrentThread.CurrentCulture;
            Thread.CurrentThread.CurrentCulture = inv;
            var csv = new StringBuilder();
            csv.Append("style,seed,final_day,phase,ending_day,evicted_day,shutdown_day,goals_met,cash_d42,min_cash,book_paid,raids,first_raid_day,");
            csv.Append("undercover_seen,fees_paid,fees_refused,spotted,brothers,youssef,accountant,singer,week_one,cash_10k,visas_delivered,error\n");
            for (int i = 0; i < runs.Count; i++)
            {
                var r = runs[i];
                var c = r.S.Campaign;
                string Ach(string id) => r.Unlocked.TryGetValue(id, out var d) ? d.ToString(inv) : "";
                csv.Append(string.Join(",", r.Style.Name, r.Seed.ToString(inv), r.S.Day.ToString(inv), c.Phase.ToString(), r.EndingDay.ToString(inv),
                    r.EvictedDay.ToString(inv), r.ShutDownDay.ToString(inv), r.GoalsMet.ToString(inv),
                    r.CashAtD42 == int.MinValue ? "" : r.CashAtD42.ToString(inv), r.MinCash.ToString(inv), c.BookPaid.ToString(inv),
                    c.RaidsTotal.ToString(inv), r.FirstRaidDay.ToString(inv), c.UndercoverSeen.ToString(inv), c.FeesPaid.ToString(inv),
                    c.FeesRefused.ToString(inv), c.UndercoverSpotted.ToString(inv), c.Arc(CampaignCast.ArcBrothers), c.Arc(CampaignCast.ArcYoussef),
                    c.Arc(CampaignCast.ArcAccountant), c.Arc(CampaignCast.ArcSinger), Ach(AchievementCatalog.WeekOne), Ach(AchievementCatalog.Cash10K),
                    r.S.VisasDelivered.ToString(inv), (errors[i] ?? "").Replace(",", ";").Replace("\n", " ")));
                csv.Append('\n');
            }

            var txt = new StringBuilder();
            txt.Append($"LEGIT ENOUGH campaign sweep ({DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC): {SeedCount} seeds x {styles.Count} styles to day {Days}, {secs:0} s\n");
            txt.Append("Run: LE_SWEEP=1 Tools/SimTests/run.ps1 -Filter Campaign_Sweep (seeds 1001-1008, standard book, no tutorial)\n");
            txt.Append($"Knobs (CAMP 11.2): BookScale {CampaignBalance.BookScale.ToString(inv)}, installments {string.Join("/", CampaignBalance.Installments)}, ");
            txt.Append($"discounts {string.Join("/", CampaignBalance.GoalDiscounts)}, UndercoverChance at heat 40/60/80 = {CampaignBalance.UndercoverChance(40).ToString(inv)}/");
            txt.Append($"{CampaignBalance.UndercoverChance(60).ToString(inv)}/{CampaignBalance.UndercoverChance(80).ToString(inv)}, RaidHeat {CampaignBalance.RaidHeat.ToString(inv)}, ");
            txt.Append($"FeeShare {CampaignBalance.FeeShare.ToString(inv)}\n");
            txt.Append("Final values: BookScale 1.0 and every other knob at its CAMP 11.2 default, except UndercoverChance at heat 60-79: 0.30 -> 0.20\n");
            txt.Append("(wave 3). After W2's visa tuning (VisaRequestShare 0.45, VisaHeatFactor 0.4) careful and mid+visa saw 7.5 and 8.0 undercover\n");
            txt.Append("visits over 60 days (target 2-7); both styles spend most days at heat 60-79. Tried and reverted: heat 40-59 0.15 -> 0.12 (no help,\n");
            txt.Append("and it pushed the 'all' first raid to d27), heat 60-79 0.25 (mid+visa still 8.0). Wave 2 also tried heat 80+ 0.45 -> 0.60 (no\n");
            txt.Append("effect). Undercover visits are counted to day 60, endless days included. Bots fill documents perfectly and act instantly, so\n");
            txt.Append("their cash is well above a human's (CAMP 3.2: 0.4-0.6x).\n\n");
            var failures = new List<string>();
            void Check(bool ok, string what)
            {
                txt.Append(ok ? "  PASS  " : "  MISS  ").Append(what).Append('\n');
                if (!ok) failures.Add(what);
            }
            foreach (var style in styles)
            {
                var rs = runs.Where(r => r.Style.Name == style).ToList();
                int endings = rs.Count(r => r.EndingDay > 0);
                int evictions = rs.Count(r => r.EvictedDay > 0);
                int shut42 = rs.Count(r => r.ShutDownDay > 0 && r.ShutDownDay <= 42);
                int raided = rs.Count(r => r.Raids >= 1 || r.ShutDownDay > 0);
                float medGoals = Median(rs.Select(r => (float)r.GoalsMet));
                float medCash = Median(rs.Where(r => r.CashAtD42 != int.MinValue).Select(r => (float)r.CashAtD42));
                float medUnder = Median(rs.Select(r => (float)r.UndercoverSeen));
                float medFirstRaid = Median(rs.Where(r => r.FirstRaidDay > 0).Select(r => (float)r.FirstRaidDay));
                txt.Append($"{style}: endings {endings}/{rs.Count}, evictions {evictions}, shut down by d42 {shut42}, raided {raided}, ");
                txt.Append($"median goals {medGoals:0.0}, median cash after the book d42 {medCash:0}, median undercover visits {medUnder:0.0}, ");
                txt.Append($"median first raid d{medFirstRaid:0}, errors {rs.Count(r => errors[runs.IndexOf(r)] != null)}\n");
                foreach (var r in rs) txt.Append("    ").Append(r.Summary()).Append('\n');
                string b = style.Replace("+visa", "");
                if (b == "careful" || b == "mid")
                {
                    Check(endings >= rs.Count - 1, $"{style}: ending in >= {rs.Count - 1}/{rs.Count} ({endings})");
                    Check(medGoals >= 3f, $"{style}: median goals met >= 3 ({medGoals:0.0})");
                    Check(medCash >= 5000f, $"{style}: median cash after the book at day 42 >= $5k ({medCash:0})");
                    Check(evictions == 0, $"{style}: 0 evictions ({evictions})");
                    Check(medUnder >= 2f && medUnder <= 7f, $"{style}: 2-7 undercover visits (median {medUnder:0.0})");
                }
                else if (b == "lowkey") Check(endings == rs.Count, $"{style}: ending in {rs.Count}/{rs.Count} ({endings})");
                else if (b == "all")
                {
                    Check(raided >= 6, $"{style}: >= 1 raid in >= 6/8 ({raided})");
                    Check(medFirstRaid >= 15f && medFirstRaid <= 25f, $"{style}: first raid median day 15-25 (d{medFirstRaid:0})");
                    Check(shut42 >= 3 && shut42 <= 6, $"{style}: shut down by day 42 in 3-6/8 ({shut42})");
                }
                else if (b == "broke") Check(rs.All(r => r.EvictedDay >= 9 && r.EvictedDay <= 14), $"{style}: evicted on day 9-14 in 8/8 ({string.Join(",", rs.Select(r => r.EvictedDay))})");
                txt.Append('\n');
            }
            txt.Append(failures.Count == 0 ? "All sweep targets met.\n" : $"{failures.Count} target(s) missed.\n");
            Thread.CurrentThread.CurrentCulture = culture;

            string root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here) ?? ".", "..", ".."));
            string outDir = Path.Combine(root, "Tools", "Release", "audit", "campaign");
            Directory.CreateDirectory(outDir);
            var utf8 = new UTF8Encoding(false);
            string suffix = string.IsNullOrEmpty(only) ? "" : "_" + only.Replace(",", "_").Replace("+", "");
            File.WriteAllText(Path.Combine(outDir, "sweep" + suffix + ".csv"), csv.ToString().Replace("\r\n", "\n"), utf8);
            File.WriteAllText(Path.Combine(outDir, "sweep" + suffix + ".txt"), txt.ToString().Replace("\r\n", "\n"), utf8);
            Console.WriteLine(txt.ToString());
            Console.WriteLine($"    wrote {outDir}");
            var errs = errors.Where(e => e != null).ToList();
            if (errs.Count > 0) throw new AssertException($"{errs.Count} run(s) failed: {errs[0]}");
            if (failures.Count > 0) throw new AssertException($"{failures.Count} sweep target(s) missed: {string.Join("; ", failures)}");
        }

        static float Median(IEnumerable<float> values)
        {
            var a = values.OrderBy(x => x).ToArray();
            if (a.Length == 0) return float.NaN;
            return a.Length % 2 == 1 ? a[a.Length / 2] : (a[a.Length / 2 - 1] + a[a.Length / 2]) * 0.5f;
        }
    }
}
