using System;
using System.Collections.Generic;

namespace LegitEnough.Sim
{
    public enum DayPhase
    {
        /// <summary>Sign says CLOSED; clock runs; no walk-ins yet.</summary>
        Morning,
        Open,
        /// <summary>Past closing time: no new customers, finish what's on the desk.</summary>
        AfterHours,
        /// <summary>Day is over; the report is showing.</summary>
        Closed,
    }

    /// <summary>
    /// The whole simulation: one campaign of LEGIT ENOUGH. Pure C# with no engine
    /// dependency, so it runs (and is tested) outside Unity. The presentation layer calls
    /// <see cref="Tick"/> every frame, reads state for drawing and issues player commands.
    /// </summary>
    public sealed partial class GameSession
    {
        public const int BenchSeats = 3;
        public const int ForcedCloseMinute = 23 * 60;

        public readonly ulong Seed;
        public readonly Rng Rng;
        /// <summary>Full game or demo. Fixed for the whole session.</summary>
        public readonly GameRules Rules;
        public readonly Clock Clock = new Clock();
        public readonly Ledger Ledger;
        public readonly Standing Standing = new Standing();
        public readonly Dictionary<string, CountryState> Countries = new Dictionary<string, CountryState>();
        public readonly List<CountryState> CountryList = new List<CountryState>();
        public readonly ClientDatabase Clients;
        public readonly OrderBook Orders = new OrderBook();
        public readonly PhotoLibrary Photos = new PhotoLibrary();
        public readonly Inbox Inbox = new Inbox();
        public readonly CustomerDirector Director = new CustomerDirector();
        public readonly Printer Printer;
        public readonly CameraRig Rig = new CameraRig();
        public readonly Dictionary<EquipmentSlot, EquipmentDef> Equipment = new Dictionary<EquipmentSlot, EquipmentDef>();
        public readonly List<Visit> Visits = new List<Visit>();
        public readonly List<FinishedDocument> DeskDocuments = new List<FinishedDocument>();
        public readonly List<CashPile> CounterCash = new List<CashPile>();
        public readonly List<PendingOutcome> PendingOutcomes = new List<PendingOutcome>();
        public readonly List<DayReport> Reports = new List<DayReport>();

        public DayPhase Phase { get; private set; } = DayPhase.Morning;
        /// <summary>Pause menu / transition cards. Nothing moves while paused.</summary>
        public bool Paused;
        public PhotoSession ActivePhoto { get; private set; }
        public Visit ActivePhotoVisit { get; private set; }
        public DayReport LastReport => Reports.Count > 0 ? Reports[Reports.Count - 1] : null;
        /// <summary>Read-only achievement observer; null unless one attaches (see AchievementTracker).</summary>
        public AchievementTracker Achievements { get; internal set; }

        readonly List<SimEvent> _events = new List<SimEvent>();
        readonly List<StoryBeat> _storyQueue = new List<StoryBeat>();
        readonly HashSet<string> _flags = new HashSet<string>();
        int _nextVisitId = 1;
        int _nextPageId = 1;
        int _nextDocId = 1;
        int _nextCashId = 1;
        float _counterFreeFor;

        // Day statistics.
        float _repAtStart;
        float _heatAtStart;
        int _customersToday;
        int _jobsAcceptedToday;
        int _jobsCompletedToday;
        int _messagesToday;

        public GameSession(ulong seed) : this(seed, null) { }

        public GameSession(ulong seed, GameRules rules)
        {
            Seed = seed;
            Rules = rules ?? GameRules.Full();
            Rng = new Rng(seed, 1);
            Ledger = new Ledger(Balance.StartingCash);
            Clients = new ClientDatabase(seed);
            foreach (var p in StoryCast.CreateProfiles()) Clients.Register(p);
            if (IsDemo)
                foreach (var p in DemoCast.CreateProfiles()) Clients.Register(p);

            foreach (var spec in Sim.Countries.CreateAll())
            {
                if (IsDemo) DemoCast.Tune(spec);
                var state = new CountryState { Spec = spec, HandbookSpec = spec, Owned = spec.OwnedAtStart };
                state.FullGameOnly = IsDemo && Array.IndexOf(GameRules.DemoCountries, spec.Id) < 0;
                Countries[spec.Id] = state;
                CountryList.Add(state);
            }

            foreach (EquipmentSlot slot in Enum.GetValues(typeof(EquipmentSlot)))
                Equipment[slot] = EquipmentCatalog.Starter(slot);
            Printer = new Printer(Equipment[EquipmentSlot.Printer]);

            var samir = StoryCast.SamirArrives();
            if (IsDemo) samir.ArrivalMinute = DemoCast.SamirArrivalMinute;
            _storyQueue.Add(samir);
            if (IsDemo) _storyQueue.AddRange(DemoCast.DayTwoBeats());
            CampaignInit(); // CAMPAIGN hook
            string welcome = MessageTemplates.WelcomeBody;
            CampaignWelcome(ref welcome); // CAMPAIGN hook
            Inbox.Schedule(new Message
            {
                ArrivesAt = new GameTime(1, Balance.MorningMinute - 30),
                From = MessageTemplates.WelcomeFrom,
                Subject = MessageTemplates.WelcomeSubject,
                Body = welcome,
                Kind = MessageKind.System,
            });
            StartDay(1);
        }

        // ------------------------------------------------------------------ accessors

        public GameTime Now => Clock.Now;
        public int Day => Clock.Day;
        public EquipmentDef Camera => Equipment[EquipmentSlot.Camera];
        public EquipmentDef Computer => Equipment[EquipmentSlot.Computer];
        public EquipmentDef Station => Equipment[EquipmentSlot.PhotoStation];
        public CountryState Country(string id) => id != null && Countries.TryGetValue(id, out var c) ? c : null;
        public bool IsDemo => Rules.IsDemo;
        /// <summary>The guided first day (demo, or a full game started with R.'s notes).</summary>
        public bool TutorialActive => Rules.Tutorial && Day == 1;
        /// <summary>The demo's last report is showing; there is no tomorrow.</summary>
        public bool DemoOver => IsDemo && Day >= Rules.LastDay && Phase == DayPhase.Closed;
        /// <summary>Visible but locked in this edition ("FULL GAME").</summary>
        public bool IsCountryLocked(string countryId) => Country(countryId)?.FullGameOnly ?? false;
        /// <summary>Above this edition's equipment tier ("FULL GAME").</summary>
        public bool EquipmentLocked(EquipmentDef e) => IsDemo && e != null && e.Tier > Rules.MaxEquipmentTier;
        /// <summary>Tonight's rent. In the full game it climbs with the reputation tier (not while R.'s book runs).</summary>
        public int DailyRent
        {
            get
            {
                if (IsDemo) return Balance.DailyRent;
                int tierRent = Balance.RentPerRepTier * (int)Standing.Tier;
                CampaignAdjustRent(ref tierRent); // CAMPAIGN hook
                return Balance.DailyRent + tierRent;
            }
        }
        public CustomerProfile Customer(int id) => Clients.Get(id);
        public Visit GetVisit(int id) => Visits.Find(v => v.Id == id);
        public bool HasFlag(string flag) => _flags.Contains(flag);

        public List<SimEvent> DrainEvents()
        {
            var list = new List<SimEvent>(_events);
            _events.Clear();
            return list;
        }

        void Emit(SimEventType type, int visitId = 0, int orderId = 0, int amount = 0, string text = "")
        {
            var e = new SimEvent(type, visitId, orderId, amount, text);
            _events.Add(e);
            Achievements?.OnEvent(e);
        }

        // ------------------------------------------------------------------ main loop

        public void Tick(float dt)
        {
            if (Paused || dt <= 0f) return;
            dt = Math.Min(dt, 0.25f);

            if (Phase != DayPhase.Closed)
            {
                Clock.Running = true;
                Clock.Advance(dt);
                // The guided day never reaches closing time while Samir's job is still to come.
                if (TutorialActive && SamirPending()) Clock.Minute = Math.Min(Clock.Minute, Balance.CloseMinute - 30);
                if (Phase == DayPhase.Open && Clock.Minute >= Balance.CloseMinute) EnterAfterHours();
                if (Clock.Minute >= ForcedCloseMinute) ForceEndDay();
            }
            else
            {
                Clock.Running = false;
            }

            if (IsDemo) TickDemo();
            DeliverMessages();
            ResolveSilentOutcomes();
            if (Phase == DayPhase.Open) ProcessArrivals(dt);
            TickVisits(dt);
            TickPhoto(dt);
            TickPrinter(dt);
            Achievements?.Poll();
        }

        // ------------------------------------------------------------------ day cycle

        void StartDay(int day)
        {
            Clock.Day = day;
            Clock.Minute = Balance.MorningMinute;
            Phase = DayPhase.Morning;
            _repAtStart = Standing.Reputation;
            _heatAtStart = Standing.Heat;
            _customersToday = 0;
            _jobsAcceptedToday = 0;
            _jobsCompletedToday = 0;
            _messagesToday = 0;

            for (int i = _storyQueue.Count - 1; i >= 0; i--)
            {
                var beat = _storyQueue[i];
                if (beat.EarliestDay > day) continue;
                _storyQueue.RemoveAt(i);
                Director.Add(new ScheduledArrival
                {
                    At = new GameTime(day, beat.ArrivalMinute),
                    Kind = ArrivalKind.Story,
                    CustomerId = beat.CustomerId,
                    Beat = beat,
                });
            }
            // Day 1 of a guided game teaches the jam: the first page sticks on purpose and clears cleanly.
            Printer.ForceJamNextPage = TutorialActive;
            if (IsDemo)
            {
                // The demo is scripted: no dice for news or walk-ins.
                RunDemoMorning(day);
            }
            else
            {
                bool closedToday = false;
                CampaignMorning(day, ref closedToday); // CAMPAIGN hook
                RunMorningNews();
                if (!closedToday)
                {
                    // Licensed: people who already have a passport come for visas too.
                    float expected = Standing.ExpectedCustomersPerDay + (VisaLicensed ? Balance.VisaExtraCustomersPerDay : 0f);
                    Director.PlanWalkIns(day, expected, TrafficMultiplier, Rng);
                    CampaignPlanned(day); // CAMPAIGN hook
                }
            }
            DeliverMessages();
            Emit(SimEventType.DayStarted, amount: day);
        }

        /// <summary>Flip the sign to OPEN.</summary>
        public void OpenShop()
        {
            if (Phase != DayPhase.Morning) return;
            string refusal = null;
            CampaignCanOpen(ref refusal); // CAMPAIGN hook
            if (refusal != null)
            {
                Emit(SimEventType.Toast, text: refusal);
                return;
            }
            Phase = Clock.Minute >= Balance.CloseMinute ? DayPhase.AfterHours : DayPhase.Open;
            if (IsDemo && Phase == DayPhase.Open) ShiftDemoArrivals();
            Emit(SimEventType.ShopOpened);
        }

        public bool CanCloseShop(out string reason)
        {
            reason = "";
            if (Phase == DayPhase.Closed) { reason = "Already closed."; return false; }
            foreach (var v in Visits)
            {
                if (v.Phase == VisitPhase.Gone) continue;
                reason = "Customers are still inside.";
                return false;
            }
            if (IsDemo && Phase == DayPhase.Open && DemoVisitorStillDue())
            {
                reason = TutorialActive ? "Not yet. Your first customer is on his way." : "Not yet. Someone's still due today.";
                return false;
            }
            if (TutorialActive && Phase == DayPhase.Open && SamirPending())
            {
                reason = "Not yet. Your first customer is on his way.";
                return false;
            }
            return true;
        }

        /// <summary>Flip the sign to CLOSED and end the day. Requires an empty shop.</summary>
        public bool CloseShop()
        {
            if (!CanCloseShop(out _)) return false;
            EndDay();
            return true;
        }

        void EnterAfterHours()
        {
            Phase = DayPhase.AfterHours;
            Director.DropNewJobsBefore(new GameTime(Day, 1440f));
            Emit(SimEventType.ClosingTime);
            if (IsDemo)
            {
                // The demo has no tomorrow: whoever is already being served stays until the work is done
                // (or 23:00). Only a rush job keeps its deadline.
                var late = new GameTime(Day, ForcedCloseMinute);
                foreach (var v in Visits)
                    if (v.Order != null && v.Order.IsOpen && !v.Order.Urgent && v.Order.Deadline < late) v.Order.Deadline = late;
            }
            foreach (var v in Visits.ToArray())
            {
                if (v.Phase == VisitPhase.Queueing)
                {
                    v.Say(Lines.ClosingTime(v.Customer, Rng));
                    LeaveAfterLines(v);
                }
                else if (v.Phase == VisitPhase.Waiting && v.Order != null && v.Order.IsOpen && v.PendingHandover == null)
                {
                    if (IsDemo)
                    {
                        if (!v.IsTalking) v.Say(DemoCast.AfterHoursWait);
                        continue;
                    }
                    v.Say(Lines.ClosingTime(v.Customer, Rng));
                    ConvertToPickup(v.Order, new GameTime(Day + 1, Balance.OpenMinute + 60 + Rng.Range(0, 5) * 30));
                    LeaveAfterLines(v);
                }
            }
        }

        void ForceEndDay()
        {
            if (ActivePhoto != null) EndPhotoSession();
            foreach (var v in Visits.ToArray())
            {
                if (v.Order != null && v.Order.IsOpen && !Director.HasPickupFor(v.Order.Id))
                    ConvertToPickup(v.Order, new GameTime(Day + 1, Balance.OpenMinute + 60));
                if (v.PendingHandover != null) DeskDocuments.Add(v.PendingHandover);
                if (v.Holding != null) DeskDocuments.Add(v.Holding);
                v.Phase = VisitPhase.Gone;
            }
            Visits.Clear();
            Emit(SimEventType.Toast, text: "You fell asleep at the desk.");
            EndDay();
        }

        void EndDay()
        {
            if (ActivePhoto != null) EndPhotoSession();
            Phase = DayPhase.Closed;
            Clock.Running = false;

            // Cash nobody swept off the counter still counts.
            foreach (var pile in CounterCash.ToArray()) CollectCash(pile.Id);

            var now = Clock.Now;
            Ledger.Record(now, LedgerKind.Rent, -DailyRent, "Rent");
            Ledger.Record(now, LedgerKind.Utilities, -Balance.DailyUtilities, "Electricity & water");

            float quietBonus = IsDemo ? Balance.DemoHeatQuietDayBonusDecay : Balance.HeatQuietDayBonusDecay;
            float decay = Balance.HeatDailyDecay + (_jobsAcceptedToday == 0 ? quietBonus : 0f);
            Standing.AddHeat(-decay);

            CampaignNight night = null;
            CampaignNightHook(ref night); // CAMPAIGN hook

            // R. notices the visa askers the night reputation first reaches 100 (mail next morning, no dice).
            if (VisasOn && Standing.Reputation >= Balance.VisaLicenseReputation && !_flags.Contains(VisaTeaserFlag))
                ScheduleVisaTeaser();

            int openOrders = 0;
            foreach (var o in Orders.Open()) openOrders++;

            var report = new DayReport
            {
                Day = Day,
                Revenue = Ledger.Revenue(Day),
                Expenses = Ledger.Expenses(Day),
                CashEnd = Ledger.Cash,
                Customers = _customersToday,
                JobsAccepted = _jobsAcceptedToday,
                JobsCompleted = _jobsCompletedToday,
                OrdersOpen = openOrders,
                MessagesReceived = _messagesToday,
                ReputationStart = _repAtStart,
                ReputationEnd = Standing.Reputation,
                HeatStart = _heatAtStart,
                HeatEnd = Standing.Heat,
                Campaign = night,
            };
            var byKind = new Dictionary<string, int>();
            foreach (var e in Ledger.Entries)
            {
                if (e.Day != Day) continue;
                string key = e.Kind.ToString();
                byKind.TryGetValue(key, out int sum);
                byKind[key] = sum + e.Amount;
            }
            foreach (var kv in byKind) report.Lines.Add(kv);
            Reports.Add(report);
            Emit(SimEventType.DayEnded, amount: Day);
        }

        /// <summary>After the report: wake up, it's tomorrow.</summary>
        public void StartNextDay()
        {
            bool blocked = false;
            CampaignBlocksNextDay(ref blocked); // CAMPAIGN hook
            if (blocked) return;
            if (Phase != DayPhase.Closed) return;
            if (IsDemo && Day >= Rules.LastDay) return; // The demo-end screen takes it from here.
            StartDay(Day + 1);
        }

        // ------------------------------------------------------------------ messages & outcomes

        void DeliverMessages()
        {
            if (InternetDown) return;
            foreach (var m in Inbox.DeliverDue(Clock.Now))
            {
                _messagesToday++;
                if (m.OrderId.HasValue)
                {
                    var po = PendingOutcomes.Find(p => p.OrderId == m.OrderId.Value && !p.Applied);
                    if (po != null) ApplyOutcome(po);
                }
                Emit(SimEventType.MessageArrived, orderId: m.OrderId ?? 0, text: m.From);
            }
        }

        void ResolveSilentOutcomes()
        {
            foreach (var po in PendingOutcomes)
            {
                if (po.Applied || po.Kind != OutcomeKind.Unknown || po.ResolvesAt > Clock.Now) continue;
                ApplyOutcome(po);
            }
        }

        void ApplyOutcome(PendingOutcome po)
        {
            po.Applied = true;
            var order = Orders.Get(po.OrderId);
            if (order != null) order.Outcome = po.Kind;

            float rep = OutcomeModel.ReputationDelta(po.Kind, po.Price, IsDemo);
            if (rep != 0f)
            {
                Standing.AddReputation(rep);
                Emit(SimEventType.ReputationChanged, amount: (int)Math.Round(rep));
            }
            Standing.AddHeat(OutcomeModel.HeatDelta(po.Kind, order?.DocType ?? DocType.Passport, IsDemo));

            var record = Clients.RecordFor(po.CustomerId, Day);
            record.Status = po.Kind switch
            {
                OutcomeKind.Success => ClientStatus.Success,
                OutcomeKind.Failed => ClientStatus.Failed,
                OutcomeKind.Missing => ClientStatus.Missing,
                _ => record.Status,
            };
            if (po.Kind != OutcomeKind.Unknown) record.Log.Add($"Day {Day}: {po.Kind.ToString().ToUpperInvariant()}");

            var customer = Clients.Get(po.CustomerId);
            if (po.Kind == OutcomeKind.Success)
            {
                if (customer.Id == StoryCast.SamirId && !_flags.Contains("brother_scheduled"))
                {
                    _flags.Add("brother_scheduled");
                    _storyQueue.Add(StoryCast.BrotherArrives(Day + 20));
                }
                if (customer.StoryId == null && Rng.Chance(0.35f))
                {
                    Director.Add(new ScheduledArrival
                    {
                        At = new GameTime(Day + Rng.Range(1, 5), Rng.Range(Balance.OpenMinute + 30, Balance.LastArrivalMinute)),
                        Kind = ArrivalKind.Referral,
                        ReferredBy = customer.Id,
                    });
                }
            }
            CampaignOutcome(po); // CAMPAIGN hook
        }

        // ------------------------------------------------------------------ purchases & settings

        public bool BuyHandbook(string countryId)
        {
            var c = Country(countryId);
            if (c == null || c.Owned) return false;
            if (!c.Requestable(Standing.Reputation)) return false;
            if (!Ledger.CanAfford(c.Spec.HandbookPrice)) return false;
            Ledger.Record(Clock.Now, LedgerKind.Handbook, -c.Spec.HandbookPrice, $"Handbook: {c.Spec.Name}");
            c.Owned = true;
            // Someone at the counter who could only hear "no" for this country gets a real offer now.
            ReofferJobs(countryId, DemoCast.HandbookBoughtLine);
            Emit(SimEventType.Purchase, text: c.Spec.Name);
            return true;
        }

        public bool BuyEquipment(string equipmentId)
        {
            var e = EquipmentCatalog.Get(equipmentId);
            if (e == null || Equipment[e.Slot].Tier >= e.Tier) return false;
            if (EquipmentLocked(e)) return false;
            int price = PriceOf(e);
            if (!Ledger.CanAfford(price)) return false;
            Ledger.Record(Clock.Now, LedgerKind.Equipment, -price, e.Name);
            Equipment[e.Slot] = e;
            if (e.Slot == EquipmentSlot.Printer)
            {
                Printer.Model = e;
                PrinterBroken = false;
                Printer.Slowdown = 1f;
            }
            if (e.Slot == EquipmentSlot.Camera) Rig.ClampTo(e);
            Emit(SimEventType.Purchase, text: e.Name);
            return true;
        }

        public void SetAcceptingJobs(string countryId, bool accepting)
        {
            var c = Country(countryId);
            if (c == null) return;
            c.AcceptingJobs = accepting;
            if (IsDemo && accepting) ReofferJobs(countryId, DemoCast.TakingJobsAgainLine);
        }
    }
}
