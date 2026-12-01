using System;
using System.Collections.Generic;

namespace LegitEnough.Sim
{
    /// <summary>
    /// The campaign (Tools/Release/specs/spec_campaign.md with WAVE2_SPEC rules R1, R2, R6, R12, R13): R.'s book
    /// of six Sunday installments with a goal a week, eviction, Detective Varga's people and raids, the
    /// accountant and the singer, R.'s visit, THE KEYS ending and endless mode. Everything runs behind the
    /// hooks in GameSession.Hooks.cs and only when <see cref="IsCampaign"/>; the sandbox and the demo never
    /// create a <see cref="CampaignState"/>, so they behave exactly as before. Every campaign dice roll uses
    /// <see cref="CampaignRng"/> (stream 23), never the main generator.
    /// </summary>
    public sealed partial class GameSession
    {
        /// <summary>R.'s book and its stakes; null unless this session is a campaign.</summary>
        public CampaignState Campaign { get; private set; }
        /// <summary>The campaign's own dice (stream 23); null unless this session is a campaign.</summary>
        public Rng CampaignRng { get; private set; }
        /// <summary>A campaign session (Rules.Campaign, never the demo).</summary>
        public bool IsCampaign => Campaign != null;

        int CampaignWeek => CampaignBalance.WeekOf(Day);

        // ------------------------------------------------------------------ the book: queries

        /// <summary>What R. collects this Sunday (after early payments, discounts and anything owed).</summary>
        public int BookDueThisWeek => Campaign == null ? 0 : DueFor(CampaignWeek);

        /// <summary>Everything still owed to R. (this week's due plus the installments after it).</summary>
        public int BookLeft
        {
            get
            {
                var c = Campaign;
                if (c == null || c.BookPaidOff || c.Phase != CampaignPhase.Running) return 0;
                int week = CampaignWeek;
                int left = DueFor(week);
                for (int w = week + 1; w <= CampaignBalance.Weeks; w++) left += CampaignBalance.Installment(w, c.Easy);
                return left;
            }
        }

        int DueFor(int week)
        {
            var c = Campaign;
            if (c == null || c.BookPaidOff || c.Phase != CampaignPhase.Running) return 0;
            int installment = CampaignBalance.Installment(week, c.Easy);
            return Math.Max(0, installment - c.DiscountNext + c.Owed - c.PaidThisWeek);
        }

        /// <summary>R.'s request for this week with live progress (the next LONG GAME milestone in endless).</summary>
        public GoalStatus Goal()
        {
            var c = Campaign;
            if (c == null) return new GoalStatus();
            if (c.Phase == CampaignPhase.Endless)
            {
                foreach (var g in LongGameGoals())
                    if (!g.Met) return g;
                return new GoalStatus { Text = "Every milestone done. The shop runs itself.", Met = true };
            }
            if (c.BookPaidOff || c.Phase != CampaignPhase.Running) return new GoalStatus { Text = CampaignText.GoalsDone, Met = true };
            int week = CampaignWeek;
            var (text, need) = CampaignText.Goal(week);
            var s = new GoalStatus { Text = text, Need = need };
            switch (week)
            {
                case 1: s.Have = DeliveredCount(); break;
                case 2: s.Have = OwnedSections(); break;
                case 3: s.Have = (int)Standing.Reputation; break;
                case 4: s.Have = DecentGear(); break;
                case 5:
                    s.Have = (int)Math.Ceiling(Standing.Heat);
                    s.Below = true;
                    s.Met = Standing.Heat < need;
                    return s;
                default:
                    s.Have = c.PaidThisWeek;
                    s.Need = c.PaidThisWeek + BookDueThisWeek;
                    s.Met = BookDueThisWeek == 0;
                    return s;
            }
            s.Met = s.Have >= need;
            return s;
        }

        /// <summary>Endless mode's milestones (they mirror existing achievements; none are new).</summary>
        public List<GoalStatus> LongGameGoals()
        {
            int tier3 = 0;
            foreach (var e in Equipment.Values) if (e.Tier >= 3) tier3++;
            int owned = OwnedSections();
            int delivered = DeliveredCount();
            return new List<GoalStatus>
            {
                new GoalStatus { Text = "Every handbook section", Have = owned, Need = CountryList.Count, Met = owned >= CountryList.Count },
                new GoalStatus { Text = "The whole tier-3 kit", Have = tier3, Need = Equipment.Count, Met = tier3 >= Equipment.Count },
                new GoalStatus { Text = "1,000 reputation", Have = (int)Standing.Reputation, Need = 1000, Met = Standing.Reputation >= 1000f },
                new GoalStatus { Text = "$10,000 in the drawer", Have = Ledger.Cash, Need = 10000, Met = Ledger.Cash >= 10000 },
                new GoalStatus { Text = "100 passports", Have = delivered, Need = 100, Met = delivered >= 100 },
            };
        }

        int DeliveredCount()
        {
            int n = 0;
            foreach (var o in Orders.All) if (o.Status == OrderStatus.Delivered) n++;
            return n;
        }

        int OwnedSections()
        {
            int n = 0;
            foreach (var c in CountryList) if (c.Owned) n++;
            return n;
        }

        int DecentGear()
        {
            int n = 0;
            foreach (var e in Equipment.Values) if (e.Tier >= 2) n++;
            return n;
        }

        /// <summary>The goal of a closing week, checked at its Sunday close (after the night's heat decay).</summary>
        bool GoalMetAtClose(int week) => week switch
        {
            1 => DeliveredCount() >= 5,
            2 => OwnedSections() >= 3,
            3 => Standing.Reputation >= 250f,
            4 => DecentGear() >= 2,
            5 => Standing.Heat < 60f,
            _ => false,
        };

        // ------------------------------------------------------------------ the book: commands

        /// <summary>Pays the rest of this week's due now (R.'S BOOK app). Money paid to R. is safe from a raid.</summary>
        public bool PayBookNow()
        {
            var c = Campaign;
            int due = BookDueThisWeek;
            if (c == null || due <= 0 || !Ledger.CanAfford(due)) return false;
            Ledger.Record(Clock.Now, LedgerKind.Book, -due, "R.'s book");
            c.PaidThisWeek += due;
            c.BookPaid += due;
            Emit(SimEventType.BookPaid, amount: due);
            return true;
        }

        /// <summary>Pays off everything still owed. Future discounts are forfeited; goals stop; the ending still comes on day 42.</summary>
        public bool PayOffBook()
        {
            var c = Campaign;
            int left = BookLeft;
            if (c == null || left <= 0 || !Ledger.CanAfford(left)) return false;
            Ledger.Record(Clock.Now, LedgerKind.Book, -left, "R.'s book (paid off)");
            c.BookPaid += left;
            c.PaidThisWeek += left;
            c.BookPaidOff = true;
            c.Owed = 0;
            c.DiscountNext = 0;
            SendMail(CampaignText.RFrom, CampaignText.PaidOff, Clock.Now);
            Emit(SimEventType.BookPaid, amount: left);
            return true;
        }

        /// <summary>Raid morning: the shop stays shut. Ends the day straight away (rent still runs).</summary>
        public void SitOutClosedDay()
        {
            var c = Campaign;
            if (c == null || !c.ClosedToday || Phase != DayPhase.Morning) return;
            Director.DropNewJobsBefore(new GameTime(Day, 1440f));
            EndDay();
        }

        /// <summary>KEEP THE SHOP OPEN after THE KEYS: endless mode (the caller then starts the next day).</summary>
        public void ContinueEndless()
        {
            var c = Campaign;
            if (c == null || c.Phase != CampaignPhase.EndingReady) return;
            c.Phase = CampaignPhase.Endless;
            c.Raids = 0;
            c.HotNights = 0;
            c.DebtNights = 0;
            SendMail(CampaignText.RFrom, CampaignText.Endless, Clock.Now);
        }

        // ------------------------------------------------------------------ debug and test helpers

        /// <summary>The next walk-in is one of Varga's people (smoke and tests).</summary>
        public void DebugForceUndercover()
        {
            if (Campaign != null) Campaign.ForceUndercover = true;
        }

        /// <summary>
        /// Smoke and tests: tonight's close counts as night <paramref name="nights"/> above 90 heat, whatever the heat
        /// (3 means a raid tonight, or a shutdown if the shop was raided before). 0 clears the run.
        /// </summary>
        public void DebugSetHeatNights(int nights)
        {
            var c = Campaign;
            if (c == null) return;
            c.HotNights = Math.Max(0, nights - 1);
            c.DebugHotTonight = nights > 0;
        }

        /// <summary>
        /// Skips ahead to the morning of <paramref name="day"/> (sign still CLOSED): every day in between opens
        /// and closes at once with no customers; a raid day is sat out. Stops early if the campaign ends.
        /// </summary>
        public void DebugCampaignSkipTo(int day)
        {
            int guard = 0;
            while (guard++ < 400)
            {
                if (Phase == DayPhase.Morning && Day >= day) return;
                if (Phase == DayPhase.Closed)
                {
                    int before = Day;
                    StartNextDay();
                    if (Day == before) return; // The ending or a game over blocks tomorrow.
                    continue;
                }
                if (Phase == DayPhase.Morning)
                {
                    if (Campaign != null && Campaign.ClosedToday)
                    {
                        SitOutClosedDay();
                        continue;
                    }
                    OpenShop();
                }
                if (!CloseShop()) ForceEndDay();
            }
        }

        // ------------------------------------------------------------------ hooks: session start

        partial void CampaignInit()
        {
            if (Campaign != null || !Rules.Campaign || IsDemo) return;
            Campaign = new CampaignState { Easy = Rules.EasyBook };
            CampaignRng = new Rng(Seed, CampaignBalance.RngStream);
            foreach (var p in CampaignCast.CreateProfiles()) Clients.Register(p);
            _storyQueue.Add(CampaignCast.Create(CampaignCast.Marek, 3));
            _storyQueue.Add(CampaignCast.Create(CampaignCast.Mira, 8));
            _storyQueue.Add(CampaignCast.Create(CampaignCast.RVisit, 40));
        }

        partial void CampaignWelcome(ref string body)
        {
            if (Campaign != null) body = CampaignText.WelcomeBody(this);
        }

        partial void CampaignAdjustRent(ref int tierRent)
        {
            // R1: while R.'s book runs the book is the money sink; tier rent returns in endless mode.
            if (Campaign != null && Campaign.Phase != CampaignPhase.Endless) tierRent = 0;
        }

        partial void CampaignBlocksNextDay(ref bool blocked)
        {
            var c = Campaign;
            if (c != null && (c.Phase == CampaignPhase.EndingReady || c.Over)) blocked = true;
        }

        partial void CampaignCanOpen(ref string refusal)
        {
            if (Campaign != null && Campaign.ClosedToday) refusal = CampaignText.ClosedToast;
        }

        // ------------------------------------------------------------------ hooks: morning

        partial void CampaignMorning(int day, ref bool closedToday)
        {
            var c = Campaign;
            if (c == null) return;
            c.ClosedToday = false;
            if (c.RaidTonight) ApplyRaid(day);
            ApplyDeferred(day);
            if (!c.Heat40Sent && Standing.Heat >= CampaignBalance.Heat40)
            {
                c.Heat40Sent = true;
                SendMail(CampaignText.RFrom, CampaignText.Heat40, Clock.Now);
            }
            if (day == CampaignBalance.EndingDay && c.Phase == CampaignPhase.Running) PinNews("retired");
            closedToday = c.ClosedToday;
        }

        void ApplyRaid(int day)
        {
            var c = Campaign;
            c.RaidTonight = false;
            int seized = (int)Math.Floor(Math.Max(Ledger.Cash, 0) * CampaignBalance.RaidCashSeized);
            Ledger.Record(Clock.Now, LedgerKind.Seized, -seized, "Seized by police");
            int lost = 0;
            var open = new List<Order>();
            foreach (var o in Orders.Open()) open.Add(o);
            foreach (var o in open)
            {
                CancelOrder(o, "seized");
                lost++;
            }
            Director.DropAll(a => a.Kind == ArrivalKind.Pickup);
            DeskDocuments.Clear();
            Printer.ClearAll();
            Standing.AddReputation(-CampaignBalance.RaidRepLoss);
            Standing.SetHeat(CampaignBalance.RaidHeatAfter);
            c.HotNights = 0;
            c.FileDueDay = 0;
            c.Raids++;
            c.RaidsTotal++;
            c.ClosedToday = true;
            // Today's story visitors come tomorrow instead.
            foreach (var a in Director.TakeStoryOn(day))
            {
                if (a.Beat == null) continue;
                a.Beat.EarliestDay = day + 1;
                _storyQueue.Add(a.Beat);
            }
            c.LastRaid = new RaidReport { Day = day, Seized = seized, OrdersLost = lost };
            PinNews("raid");
            SendMail(CampaignText.RFrom, c.Phase == CampaignPhase.Endless ? CampaignText.RaidEndless : CampaignText.Raid, Clock.Now);
            Emit(SimEventType.Raided, amount: seized, text: lost.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        void ApplyDeferred(int day)
        {
            var c = Campaign;
            if (c.Deferred.Count == 0) return;
            var due = c.Deferred.FindAll(d => d.Day <= day);
            if (due.Count == 0) return;
            c.Deferred.RemoveAll(d => d.Day <= day);
            foreach (var d in due)
            {
                if (d.Id.StartsWith(NewsPrefix, StringComparison.Ordinal))
                {
                    PinNews(d.Id.Substring(NewsPrefix.Length));
                    continue;
                }
                switch (d.Id)
                {
                    case "port_car":
                        PinNews("port_car");
                        if (d.Arg > 0) Standing.AddReputation(-d.Arg);
                        break;
                    case "marek_package":
                        Ledger.Record(Clock.Now, LedgerKind.Other, CampaignBalance.MarekPackage, "Envelope, no return address");
                        SendMail(CampaignText.MarekPension.from, (CampaignText.MarekPension.subject, CampaignText.MarekPension.body), Clock.Now, MessageKind.Story);
                        Defer(day + 1, NewsPrefix + "port_audit");
                        break;
                }
            }
        }

        const string NewsPrefix = "news:";

        void Defer(int day, string id, int arg = 0) => Campaign.Deferred.Add(new DeferredEffect { Day = day, Id = id, Arg = arg });

        void PinNews(string id)
        {
            var (headline, body) = CampaignText.News(id);
            InjectNews(new NewsItem { Day = Day, Section = "LOCAL", Headline = headline, Body = body, Effect = NewsEffect.None, Pinned = true });
        }

        void SendMail(string from, (string subject, string body) text, GameTime at, MessageKind kind = MessageKind.System)
        {
            Inbox.Schedule(new Message { ArrivesAt = at, From = from, Subject = text.subject, Body = text.body, Kind = kind });
        }

        partial void CampaignPlanned(int day)
        {
            var c = Campaign;
            if (c == null || c.ClosedToday) return;
            // Varga's people (spec_campaign 4.1): at most one every 4 days, never while his file is open.
            bool eligible = day >= CampaignBalance.UndercoverFirstDay && day - c.LastUndercoverDay >= CampaignBalance.UndercoverCooldown && c.FileDueDay == 0;
            float p = CampaignBalance.UndercoverChance(Standing.Heat);
            if (!eligible || p <= 0f || !CampaignRng.Chance(p)) return;
            var walkIns = new List<ScheduledArrival>();
            foreach (var a in Director.Upcoming)
                if (a.Kind == ArrivalKind.NewJob && a.At.Day == day && !a.Undercover) walkIns.Add(a);
            if (walkIns.Count == 0) return;
            CampaignRng.Pick(walkIns).Undercover = true;
            c.LastUndercoverDay = day;
            if (!c.PlainclothesSent)
            {
                c.PlainclothesSent = true;
                PinNews("plainclothes");
            }
        }

        // ------------------------------------------------------------------ hooks: night

        partial void CampaignNightHook(ref CampaignNight night)
        {
            var c = Campaign;
            if (c == null || c.Over || c.Phase == CampaignPhase.EndingReady) return;
            night = new CampaignNight { Week = Math.Min(CampaignWeek, CampaignBalance.Weeks + 1) };
            var morning = new GameTime(Day + 1, Balance.MorningMinute - 30);
            bool endless = c.Phase == CampaignPhase.Endless;

            // 1. Sunday: R. collects (spec_campaign 3.3).
            if (!endless && Day % 7 == 0 && Day <= CampaignBalance.ExtraWeekDay) CollectBook(night, morning);

            // 2. Nights in the red (from day 8; never in EASY).
            if (c.Phase != CampaignPhase.EndingReady && !c.Over && (Day >= CampaignBalance.DebtNightsFromDay || endless))
            {
                int limit = endless ? CampaignBalance.DebtNightsToEvictEndless : CampaignBalance.DebtNightsToEvict;
                c.DebtNights = Ledger.Cash < 0 ? c.DebtNights + 1 : 0;
                if (c.DebtNights > 0)
                {
                    if (c.Easy)
                    {
                        night.Warnings.Add(CampaignText.EasyDebtWarning);
                    }
                    else if (c.DebtNights >= limit)
                    {
                        End(CampaignPhase.Evicted);
                    }
                    else
                    {
                        night.Warnings.Add(CampaignText.DebtWarning(c.DebtNights, limit));
                        if (c.DebtNights == 1) SendMail(CampaignText.RFrom, CampaignText.Short, morning);
                        if (c.DebtNights == limit - 1) SendMail(CampaignText.RFrom, endless ? CampaignText.LetterheadEndless : CampaignText.Letterhead, morning);
                    }
                }
            }

            // 3. Heat: nights above 90, Varga's file, raids (spec_campaign 4.1, 4.3).
            if (c.Phase != CampaignPhase.EndingReady && !c.Over)
            {
                float heat = Standing.Heat;
                int raidNights = c.Easy ? CampaignBalance.RaidNightsEasy : CampaignBalance.RaidNights;
                bool hot = heat >= CampaignBalance.RaidHeat || c.DebugHotTonight;
                c.DebugHotTonight = false;
                c.HotNights = hot ? c.HotNights + 1 : 0;
                bool raid = c.HotNights >= raidNights;
                if (!raid && c.HotNights > 0)
                {
                    night.Warnings.Add(CampaignText.HotNightWarning(c.HotNights, raidNights));
                    if (c.HotNights == raidNights - 1) Defer(Day + 1, NewsPrefix + "patrols");
                }
                if (c.FileDueDay > 0 && Day >= c.FileDueDay)
                {
                    c.FileDueDay = 0;
                    if (heat >= CampaignBalance.FileRaidHeat) raid = true;
                    else SendMail(CampaignText.VFrom, CampaignText.Quiet, morning);
                }
                else if (c.FileDueDay > 0)
                {
                    night.Warnings.Add(CampaignText.FileWarning(c.FileDueDay));
                }
                if (raid)
                {
                    int limit = c.Easy ? CampaignBalance.RaidsToShutDownEasy : CampaignBalance.RaidsToShutDown;
                    if (c.Raids + 1 >= limit)
                    {
                        c.Raids++;
                        c.RaidsTotal++;
                        End(CampaignPhase.ShutDown);
                    }
                    else
                    {
                        c.RaidTonight = true;
                        night.Warnings.Add(CampaignText.RaidTonightWarning);
                    }
                }

                // 4. Varga comes in person once, the day after the first loud night.
                if (!c.Over && !c.VargaMet && Day >= CampaignBalance.VargaFirstDay && heat >= CampaignBalance.VargaHeat)
                {
                    c.VargaMet = true;
                    _storyQueue.Add(CampaignCast.Create(CampaignCast.Varga, Day + 1));
                }
            }

            if (c.Over) Emit(SimEventType.CampaignOver, amount: Day, text: c.Phase.ToString());
            night.PhaseAfter = c.Phase;
            night.RaidTonight = c.RaidTonight;
            night.DebtNights = c.DebtNights;
            night.HotNights = c.HotNights;
            night.OwedAfter = c.Owed;
        }

        void CollectBook(CampaignNight night, GameTime morning)
        {
            var c = Campaign;
            int week = CampaignWeek;
            night.Sunday = true;
            night.Week = week;
            if (c.BookPaidOff)
            {
                if (week >= CampaignBalance.Weeks) ReachEnding();
                return;
            }
            int installment = CampaignBalance.Installment(week, c.Easy);
            int fullDue = Math.Max(0, installment - c.DiscountNext + c.Owed);
            int due = DueFor(week);
            int take = Math.Min(Math.Max(Ledger.Cash, 0), due);
            if (take > 0)
            {
                Ledger.Record(Clock.Now, LedgerKind.Book, -take, "R.'s book");
                c.BookPaid += take;
                Emit(SimEventType.BookPaid, amount: take);
            }
            int shortfall = due - take;
            bool goalMet = week <= 5 && GoalMetAtClose(week);
            int discount = goalMet ? CampaignBalance.Discount(week, c.Easy) : 0;
            if (goalMet) Emit(SimEventType.GoalMet, amount: discount, text: week.ToString(System.Globalization.CultureInfo.InvariantCulture));
            c.Weeks.Add(new WeekRecord { Week = week, Due = fullDue, Paid = c.PaidThisWeek + take, Shortfall = shortfall, Discount = discount, GoalMet = goalMet });
            night.Collected = take;
            night.Due = due;
            night.Shortfall = shortfall;
            night.Discount = discount;
            night.GoalMet = goalMet;

            bool wasShort = c.Owed > 0;
            c.PaidThisWeek = 0;
            c.DiscountNext = discount;
            if (shortfall > 0)
            {
                if (wasShort && !c.Easy)
                {
                    c.Owed = 0;
                    End(CampaignPhase.Evicted);
                    return;
                }
                c.Owed = c.Easy ? shortfall : CampaignBalance.RoundUp25(shortfall * CampaignBalance.ShortfallPenalty);
            }
            else
            {
                c.Owed = 0;
            }

            if (week >= CampaignBalance.Weeks)
            {
                // Day 42 paid (or day 49 paid): THE KEYS. Day 42 short: one extra week. EASY never evicts.
                if (shortfall == 0 || (week > CampaignBalance.Weeks && c.Easy))
                {
                    ReachEnding();
                }
                else if (week == CampaignBalance.Weeks)
                {
                    SendMail(CampaignText.RFrom, CampaignText.Receipt(7, take, false, 0, 0, shortfall, c.Owed, c.Easy), morning);
                }
                else
                {
                    End(CampaignPhase.Evicted);
                }
                return;
            }

            int next = CampaignBalance.Installment(week + 1, c.Easy) - c.DiscountNext + c.Owed;
            SendMail(CampaignText.RFrom, CampaignText.Receipt(week, take, goalMet, CampaignBalance.Discount(week, c.Easy), next, shortfall, c.Owed, c.Easy), morning);
        }

        void ReachEnding()
        {
            var c = Campaign;
            c.Phase = CampaignPhase.EndingReady;
            c.EndedDay = Day;
            c.Owed = 0;
            Emit(SimEventType.EndingReached, amount: Day);
        }

        void End(CampaignPhase phase)
        {
            var c = Campaign;
            c.Phase = phase;
            c.EndedDay = Day;
            c.RaidTonight = false;
        }

        // ------------------------------------------------------------------ hooks: visits

        partial void CampaignStartVisit(Visit v, ScheduledArrival a, ref bool countsAsCustomer)
        {
            var c = Campaign;
            if (c == null) return;
            // R. and Varga aren't customers (NOT_TODAY and the report's count are unaffected).
            if (a.Beat != null && a.Beat.TalkOnly)
            {
                countsAsCustomer = false;
                return;
            }
            if (a.Kind != ArrivalKind.NewJob) return;
            bool forced = c.ForceUndercover;
            if (!a.Undercover && !forced) return;
            // A returning client came instead: the cop didn't come today (a forced one waits for the next walk-in).
            bool returning = Clients.TryGetRecord(v.Customer.Id, out var r0) && r0.Jobs > 0;
            if (returning) return;
            if (forced) c.ForceUndercover = false;
            v.Undercover = true;
            c.UndercoverSeen++;
        }

        partial void CampaignPrepareBeat(Visit v, ref StoryBeat beat)
        {
            var c = Campaign;
            if (c == null || beat == null || beat.TalkOnly) return;
            bool any = beat.CountryId == StoryBeat.AnyCountry;
            if (!any && !HasTokens(beat)) return;
            var copy = beat.Clone();
            var country = any ? BestOwnedCountry() : Country(beat.CountryId) ?? Countries[Sim.Countries.France];
            copy.CountryId = country.Id;
            if (any)
            {
                copy.Offer = Math.Max(beat.Offer, Pricing.RoundTo((int)Math.Round(country.Spec.BasePassportPrice * beat.OfferScale), 25));
                copy.Reservation = beat.ReservationOverOffer > 0 ? copy.Offer + beat.ReservationOverOffer : 0;
            }
            if (string.IsNullOrEmpty(copy.DestinationCity)) copy.DestinationCity = NamePools.DestinationCity(country.Id, CampaignRng);
            string Fill(string s) => s?.Replace("{country}", country.Spec.Name).Replace("{adjective}", country.Spec.Adjective)
                .Replace("{offer}", Labels.Money(copy.Offer));
            var opening = new string[beat.Opening.Length];
            for (int i = 0; i < opening.Length; i++) opening[i] = Fill(beat.Opening[i]);
            copy.Opening = opening;
            copy.Request = Fill(beat.Request);
            copy.Motivation = Fill(beat.Motivation);
            copy.OfferLine = Fill(beat.OfferLine);
            copy.DeclineReply = Fill(beat.DeclineReply);
            copy.SuccessMessage = Fill(beat.SuccessMessage);
            copy.FailureMessage = Fill(beat.FailureMessage);
            if (beat.BeatId == CampaignCast.Marek) c.MarekCountry = country.Id;
            beat = copy;
            v.Beat = copy;
        }

        static bool HasTokens(StoryBeat b)
        {
            bool T(string s) => s != null && (s.Contains("{country}") || s.Contains("{adjective}") || s.Contains("{offer}"));
            if (T(b.Request) || T(b.Motivation) || T(b.OfferLine) || T(b.DeclineReply) || T(b.SuccessMessage) || T(b.FailureMessage)) return true;
            foreach (var l in b.Opening) if (T(l)) return true;
            return false;
        }

        /// <summary>The owned, accepting country with the highest base passport price (no dice).</summary>
        CountryState BestOwnedCountry()
        {
            CountryState best = null, bestAny = null;
            foreach (var c in CountryList)
            {
                if (!c.Owned || c.FullGameOnly) continue;
                if (bestAny == null || c.Spec.BasePassportPrice > bestAny.Spec.BasePassportPrice) bestAny = c;
                if (c.AcceptingJobs && (best == null || c.Spec.BasePassportPrice > best.Spec.BasePassportPrice)) best = c;
            }
            return best ?? bestAny ?? Countries[Sim.Countries.France];
        }

        partial void CampaignBeginTalk(Visit v, StoryBeat beat, ref bool handled)
        {
            if (Campaign == null || beat == null || !beat.TalkOnly) return;
            handled = true;
            if (!v.Talked)
            {
                v.Talked = true;
                foreach (var line in CampaignText.TalkLines(beat.BeatId, this) ?? beat.Opening) v.Say(FillTalk(line));
                if (beat.Request != null) v.Say(FillTalk(beat.Request));
                if (beat.BeatId == CampaignCast.Varga)
                    SendMail(CampaignText.RFrom, CampaignText.VargaMet, new GameTime(Day, Balance.CloseMinute));
            }
            Then(v, () => ShowTalkChoices(v));
        }

        void ShowTalkChoices(Visit v)
        {
            var beat = v.Beat;
            var choices = new List<Choice>();
            foreach (var sc in beat.Choices)
            {
                string text = FillTalk(sc.Text);
                if (sc.Cost > 0) text += $" ({Labels.Money(sc.Cost)})";
                choices.Add(new Choice(CampaignChoices.StoryPrefix + sc.Id, text, sc.Cost <= 0 || Ledger.Cash >= sc.Cost));
            }
            ShowChoices(v, choices.ToArray());
        }

        string FillTalk(string s)
        {
            if (s == null) return null;
            var c = Country(Campaign?.MarekCountry) ?? Countries[Sim.Countries.France];
            return s.Replace("{country}", c.Spec.Name).Replace("{adjective}", c.Spec.Adjective);
        }

        partial void CampaignRequestBuilt(Visit v, JobRequest req)
        {
            if (Campaign == null || !v.Undercover) return;
            // Varga's people (spec_campaign 4.1): an owned country, a generous offer, and they take any counter.
            var asked = Country(req.CountryId);
            var country = asked;
            if (asked == null || !asked.Owned) country = BestOwnedCountry();
            float priceRatio = asked != null && asked.Spec.BasePassportPrice > 0 ? country.Spec.BasePassportPrice / (float)asked.Spec.BasePassportPrice : 1f;
            int oldOffer = req.Offer;
            req.CountryId = country.Id;
            req.Offer = Pricing.RoundTo((int)Math.Round(oldOffer * priceRatio * CampaignBalance.UndercoverOfferX), 25);
            req.Reservation = Pricing.RoundTo((int)Math.Round(req.Offer * CampaignBalance.UndercoverReservationX), 25);
            if (country != asked) req.DestinationCity = NamePools.DestinationCity(country.Id, CampaignRng);
            v.Negotiation = new Negotiation(v.Customer, req.Offer, req.Reservation);

            // The lines were said by the usual rules (same main dice); now the talk goes slightly wrong.
            var lines = v.TakeLines();
            bool returning = Clients.TryGetRecord(v.Customer.Id, out var rec) && rec.Jobs > 0;
            int motivationAt = lines.Count >= 4 ? 2 : -1;
            for (int i = 0; i < lines.Count; i++)
            {
                string text = lines[i].Text;
                if (i == 0 && (v.Kind != ArrivalKind.Referral || returning)) text = CampaignRng.Pick(CampaignText.UndercoverGreeting);
                else if (i == motivationAt) text = CampaignRng.Pick(CampaignText.UndercoverMotivation);
                else
                {
                    if (country != asked && asked != null)
                        text = text.Replace(asked.Spec.Adjective, country.Spec.Adjective).Replace(asked.Spec.Name, country.Spec.Name);
                    text = text.Replace(Labels.Money(oldOffer), Labels.Money(req.Offer));
                }
                v.Say(text, lines[i].ByCompanion);
            }
        }

        partial void CampaignChoose(Visit v, string choiceId, ref bool handled)
        {
            if (Campaign == null) return;
            if (choiceId.StartsWith(CampaignChoices.StoryPrefix, StringComparison.Ordinal))
            {
                handled = true;
                ChooseStory(v, choiceId.Substring(CampaignChoices.StoryPrefix.Length));
                return;
            }
            if (choiceId == CampaignChoices.FeePay || choiceId == CampaignChoices.FeeRefuse)
            {
                handled = true;
                if (choiceId == CampaignChoices.FeePay) PayFee(v);
                else RefuseFee(v);
                return;
            }
            // Youssef alone doesn't haggle: ask for more and he walks.
            if (v.Beat?.BeatId == CampaignCast.YoussefAlone && v.Order == null
                && (choiceId == ChoiceIds.AskSmall || choiceId == ChoiceIds.AskBig || choiceId == ChoiceIds.Push))
            {
                handled = true;
                v.Negotiation?.Decline();
                v.Say(CampaignText.YoussefWalks);
                Standing.AddReputation(-1f);
                OnStoryDeclined(v.Beat);
                LeaveAfterLines(v);
            }
        }

        void ChooseStory(Visit v, string id)
        {
            var beat = v.Beat;
            StoryChoice sc = null;
            if (beat != null)
                foreach (var x in beat.Choices)
                    if (x.Id == id) sc = x;
            if (sc == null)
            {
                LeaveAfterLines(v);
                return;
            }
            if (sc.Cost > 0)
            {
                if (!Ledger.CanAfford(sc.Cost) && beat.TimeoutChoiceId != null && beat.TimeoutChoiceId != id)
                {
                    ChooseStory(v, beat.TimeoutChoiceId);
                    return;
                }
                Ledger.Record(Clock.Now, LedgerKind.Fine, -sc.Cost, "Cancellation fee");
            }
            foreach (var line in sc.Reply) v.Say(FillTalk(line));
            var c = Campaign;
            switch (id)
            {
                case "vuko_lie":
                    Standing.AddHeat(CampaignBalance.VukoLieHeat);
                    c.Arcs[CampaignCast.ArcAccountant] = "kept";
                    Defer(Day + 10, "marek_package");
                    Emit(SimEventType.Toast, v.Id, text: "He made a phone call on his way out.");
                    break;
                case "vuko_sell":
                    Ledger.Record(Clock.Now, LedgerKind.Other, CampaignBalance.VukoEnvelope, "Envelope from the port");
                    c.Arcs[CampaignCast.ArcAccountant] = "sold";
                    Defer(Day + 6, "port_car", CampaignBalance.SoldOutRepLoss);
                    break;
                case "castell_refuse":
                    Standing.AddHeat(CampaignBalance.CastellRefuseHeat);
                    break;
            }
            LeaveAfterLines(v);
        }

        partial void CampaignDeclined(Visit v)
        {
            var c = Campaign;
            if (c == null) return;
            if (v.Undercover)
            {
                // They say a "declined" line (theirs, in place of the usual one) and leave; turning down the generous ones cools things.
                v.SayInstead = CampaignRng.Pick(CampaignText.UndercoverDeclined);
                Standing.AddHeat(-CampaignBalance.DeclineHeatRelief);
                c.UndercoverSpotted++;
                return;
            }
            if (v.Beat != null) OnStoryDeclined(v.Beat);
        }

        partial void CampaignWalkedOut(Visit v)
        {
            // A story customer who walks out of a haggle before a deal: that story ends here, as on a decline.
            if (Campaign == null) return;
            if (v.Beat != null && v.Order == null && StoryCast.IsStoryBeat(v.Beat)) OnStoryDeclined(v.Beat);
        }

        void OnStoryDeclined(StoryBeat beat)
        {
            var c = Campaign;
            switch (beat.BeatId)
            {
                case StoryCast.SamirBeatId:
                    SetArcOnce(CampaignCast.ArcBrothers, "never");
                    break;
                case CampaignCast.YoussefAlone:
                    if (SetArcOnce(CampaignCast.ArcYoussef, "declined"))
                        SendMail(CampaignText.YoussefTold.from, (CampaignText.YoussefTold.subject, CampaignText.YoussefTold.body),
                            new GameTime(Day + 1, Balance.OpenMinute), MessageKind.Story);
                    break;
                case CampaignCast.Marek:
                    if (SetArcOnce(CampaignCast.ArcAccountant, "gone")) Defer(Day + 7, NewsPrefix + "port_car");
                    break;
                case CampaignCast.Mira:
                    if (SetArcOnce(CampaignCast.ArcSinger, "gone")) Defer(Day + 2, NewsPrefix + "lantern_back");
                    break;
            }
        }

        /// <summary>Sets an arc only if it hasn't been decided yet; true when it was set now.</summary>
        bool SetArcOnce(string arc, string state)
        {
            var c = Campaign;
            if (c.Arcs.ContainsKey(arc)) return false;
            c.Arcs[arc] = state;
            return true;
        }

        partial void CampaignAccept(Visit v, int price, ref bool handled)
        {
            var c = Campaign;
            if (c == null || !v.Undercover) return;
            // No order, no OrderCreated, no heat for the job: the "customer" shows their hand.
            handled = true;
            v.Revealed = true;
            v.ClearLines();
            int fee = Pricing.RoundTo((int)(Ledger.Cash * CampaignBalance.FeeShare), 50);
            fee = Math.Max(CampaignBalance.FeeMin, Math.Min(CampaignBalance.FeeMax, fee));
            v.Fee = fee;
            foreach (var line in CampaignText.UndercoverReveal) v.Say(line);
            Clients.RecordFor(v.Customer.Id, Day).Log.Add($"Day {Day}: {CampaignText.NotACustomerLog}");
            Emit(SimEventType.UndercoverRevealed, v.Id, amount: fee);
            Then(v, () => ShowChoices(v,
                new Choice(CampaignChoices.FeePay, CampaignText.FeePayChoice(fee), Ledger.Cash >= fee),
                new Choice(CampaignChoices.FeeRefuse, CampaignText.FeeRefuseChoice)));
        }

        void PayFee(Visit v)
        {
            var c = Campaign;
            if (!Ledger.CanAfford(v.Fee))
            {
                RefuseFee(v);
                return;
            }
            Ledger.Record(Clock.Now, LedgerKind.Fine, -v.Fee, "\"Consultancy fee\"");
            Standing.AddHeat(-CampaignBalance.FeeHeatRelief);
            c.FeesPaid++;
            v.Say(CampaignText.FeePaidReply);
            LeaveAfterLines(v);
        }

        void RefuseFee(Visit v)
        {
            var c = Campaign;
            v.Say(CampaignText.FeeRefusedReply);
            Standing.AddHeat(CampaignBalance.RefuseHeat);
            c.FileDueDay = Day + CampaignBalance.FileDays;
            c.FilesOpened++;
            c.FeesRefused++;
            SendMail(CampaignText.VFrom, CampaignText.File, Clock.Now);
            LeaveAfterLines(v);
        }

        partial void CampaignPatienceOut(Visit v, ref bool handled)
        {
            var c = Campaign;
            if (c == null) return;
            if (v.Beat != null && v.Beat.TalkOnly)
            {
                // Talk-only visitors never leave angry: the timeout choice applies, then they go.
                handled = true;
                v.Patience = 0f;
                v.Choices.Clear();
                v.ClearLines();
                if (v.Beat.TimeoutChoiceId != null) ChooseStory(v, v.Beat.TimeoutChoiceId);
                else LeaveAfterLines(v);
                return;
            }
            if (v.Undercover)
            {
                handled = true;
                v.Patience = 0f;
                v.Choices.Clear();
                v.ClearLines();
                if (v.Revealed) RefuseFee(v);
                else
                {
                    v.Say(CampaignRng.Pick(CampaignText.UndercoverDeclined));
                    LeaveAfterLines(v);
                }
                return;
            }
            // A story customer who gives up before a deal: that story ends here.
            if (v.Beat != null && v.Order == null && StoryCast.IsStoryBeat(v.Beat)) OnStoryDeclined(v.Beat);
        }

        partial void CampaignOrderCancelled(Order o)
        {
            var c = Campaign;
            if (c == null || o == null) return;
            switch (o.CustomerId)
            {
                case CampaignCast.MarekId:
                    if (SetArcOnce(CampaignCast.ArcAccountant, "gone")) Defer(Day + 7, NewsPrefix + "port_car");
                    break;
                case CampaignCast.MiraId:
                    if (SetArcOnce(CampaignCast.ArcSinger, "gone")) Defer(Day + 2, NewsPrefix + "lantern_back");
                    break;
                case StoryCast.SamirId:
                    SetArcOnce(CampaignCast.ArcBrothers, "never");
                    break;
            }
        }

        // ------------------------------------------------------------------ hooks: outcomes (the story's branches)

        partial void CampaignOutcome(PendingOutcome po)
        {
            var c = Campaign;
            if (c == null) return;
            int d = Day;
            bool success = po.Kind == OutcomeKind.Success;
            bool failed = po.Kind == OutcomeKind.Failed || po.Kind == OutcomeKind.Missing;
            if (!success && !failed) return;
            switch (po.CustomerId)
            {
                case StoryCast.SamirId:
                    if (success) c.Arcs[CampaignCast.ArcBrothers] = "made";
                    else
                    {
                        c.Arcs[CampaignCast.ArcBrothers] = "caught";
                        _storyQueue.Add(CampaignCast.Create(CampaignCast.YoussefAlone, d + 6));
                    }
                    break;
                case StoryCast.YoussefId:
                    c.Arcs[CampaignCast.ArcYoussef] = success ? "made" : "caught";
                    break;
                case CampaignCast.MarekId:
                    if (success)
                    {
                        c.Arcs[CampaignCast.ArcAccountant] = "safe";
                        _storyQueue.Add(CampaignCast.Create(CampaignCast.Vuko, d + 4));
                    }
                    else
                    {
                        c.Arcs[CampaignCast.ArcAccountant] = "caught";
                        Standing.AddHeat(CampaignBalance.MarekCaughtHeat);
                        Emit(SimEventType.Toast, text: "The accountant is cooperating.");
                    }
                    break;
                case CampaignCast.MiraId:
                    if (success)
                    {
                        c.Arcs[CampaignCast.ArcSinger] = "free";
                        Defer(d + 2, NewsPrefix + "lantern_gone");
                        Director.Add(new ScheduledArrival
                        {
                            At = new GameTime(d + CampaignRng.Range(3, 6), 13 * 60),
                            Kind = ArrivalKind.Referral,
                            ReferredBy = CampaignCast.MiraId,
                        });
                        SendMail(CampaignText.MiraTrack.from, (CampaignText.MiraTrack.subject, CampaignText.MiraTrack.body),
                            new GameTime(d + 12, 8 * 60 + 10), MessageKind.Story);
                    }
                    else
                    {
                        c.Arcs[CampaignCast.ArcSinger] = "back";
                        Defer(d + 1, NewsPrefix + "lantern_back");
                        _storyQueue.Add(CampaignCast.Create(CampaignCast.Castell, d + 3));
                    }
                    break;
            }
        }
    }
}
