using System;
using System.Collections.Generic;
using System.Linq;
using LegitEnough.Sim;
using C = LegitEnough.Sim.GameSession.ChoiceIds;

namespace LegitEnough.SimTests
{
    /// <summary>
    /// How a campaign bot plays (spec_campaign 11.2). The shop-floor play is the long-run bot's (LongRunTests /
    /// the audit harness); on top of it: the book's due this week stays in reserve before any purchase, and
    /// the campaign's choices (Varga's fee, the story's talk-only visitors) follow the style.
    /// </summary>
    public sealed class CampaignStyle
    {
        public string Name;
        public float CarefulPhoto, Typo, AskSmall;
        public bool BuyEquipment, BuyUpdates, BuyHandbooks = true, HeatAware, LieLow;
        /// <summary>Turns every customer away (the "broke" style).</summary>
        public bool DeclineAll;
        /// <summary>Refuses Varga's fee and Castell, never sells Marek out (the sloppy "all" style).</summary>
        public bool Defiant;
        /// <summary>Buys the visa license and takes visa jobs (the "+visa" copies).</summary>
        public bool Visa;
        public int HandbookReserve, EquipmentReserve;

        public static readonly string[] SweepStyles = { "careful", "mid", "lowkey", "all", "broke" };

        public static CampaignStyle Get(string name)
        {
            bool visa = name.EndsWith("+visa", StringComparison.Ordinal);
            string baseName = visa ? name.Substring(0, name.Length - 5) : name;
            CampaignStyle s = baseName switch
            {
                "careful" => new CampaignStyle
                {
                    CarefulPhoto = 1f, Typo = 0.06f, AskSmall = 0.4f, BuyEquipment = true, BuyUpdates = true, HeatAware = true,
                    HandbookReserve = 400, EquipmentReserve = 600,
                },
                "mid" => new CampaignStyle
                {
                    CarefulPhoto = 0.9f, Typo = 0.12f, AskSmall = 0.35f, BuyEquipment = true, BuyUpdates = true, HeatAware = true,
                    HandbookReserve = 400, EquipmentReserve = 600,
                },
                "lowkey" => new CampaignStyle
                {
                    CarefulPhoto = 1f, Typo = 0.06f, AskSmall = 0.4f, BuyEquipment = true, BuyUpdates = true, HeatAware = true, LieLow = true,
                    HandbookReserve = 400, EquipmentReserve = 600,
                },
                // Takes every job, sloppy, buys only handbook sections, never thinks about heat.
                "all" => new CampaignStyle { CarefulPhoto = 0.8f, Typo = 0.2f, AskSmall = 0.3f, Defiant = true, HandbookReserve = 300 },
                // Turns everyone away.
                "broke" => new CampaignStyle { CarefulPhoto = 1f, DeclineAll = true, BuyHandbooks = false },
                _ => throw new ArgumentException("campaign style " + name),
            };
            s.Name = name;
            s.Visa = visa;
            return s;
        }
    }

    /// <summary>Plays a campaign the way a player would, day after day, and records what happened.</summary>
    public sealed class CampaignPlayer
    {
        public readonly GameSession S;
        public readonly CampaignStyle Style;
        public readonly ulong Seed;
        public readonly AchievementTracker Tracker;
        public readonly Dictionary<string, int> Unlocked = new Dictionary<string, int>();
        public readonly List<DayReport> Reports = new List<DayReport>();
        public string Tag => $"{Style.Name}/s{Seed}";

        /// <summary>Tests: a choice id to force at the counter (null = the style decides).</summary>
        public Func<Visit, string> ChoiceOverride;
        /// <summary>Tests: true makes a careless passport for this order (and the bot insists on delivering it).</summary>
        public Func<Order, bool> Sloppy;
        /// <summary>Tests: called every tick of the day loop.</summary>
        public Action<GameSession> OnTick;

        // ---- results
        public int EndingDay, EvictedDay, ShutDownDay, FirstRaidDay, StuckDays, CashAtD42 = int.MinValue, MinCash = int.MaxValue;
        public int VisasDelivered;

        readonly AchievementBook _book;
        readonly Rng _rng;
        readonly HashSet<int> _printedFor = new HashSet<int>();
        readonly HashSet<int> _cleanReprint = new HashSet<int>();
        int _coolUntil;
        bool _cooling;

        public CampaignPlayer(ulong seed, string style, GameRules rules = null)
            : this(new GameSession(seed, rules ?? GameRules.FullCampaign(false, false)), style, seed) { }

        /// <summary>Plays an existing session (a loaded save, a test's setup). Its bot dice come from <paramref name="botSeed"/>.</summary>
        public CampaignPlayer(GameSession s, string style, ulong botSeed, bool tracker = true)
        {
            S = s;
            Seed = botSeed;
            Style = CampaignStyle.Get(style);
            _rng = new Rng(botSeed * 31 + 7, 77);
            if (tracker)
            {
                Tracker = new AchievementTracker(s);
                _book = new AchievementBook(new MemoryAchievementStore(), false);
            }
        }

        public bool Over => S.Campaign != null && S.Campaign.Over;

        /// <summary>Plays until the report of <paramref name="lastDay"/> (or until the campaign is over).</summary>
        public void Run(int lastDay)
        {
            while (true)
            {
                if (S.Phase == DayPhase.Closed)
                {
                    if (S.Day >= lastDay || !NextDay()) return;
                }
                PlayDay();
            }
        }

        /// <summary>From the report to tomorrow's morning: endless after THE KEYS. False when the campaign is over.</summary>
        public bool NextDay()
        {
            if (S.Campaign != null && S.Campaign.Phase == CampaignPhase.EndingReady) S.ContinueEndless();
            int before = S.Day;
            S.StartNextDay();
            return S.Day != before;
        }

        /// <summary>Plays the current day from the morning card to the night report.</summary>
        public void PlayDay()
        {
            int day = S.Day;
            if (S.Phase == DayPhase.Morning)
            {
                Morning();
                if (S.Campaign != null && S.Campaign.ClosedToday) S.SitOutClosedDay();
                else S.OpenShop();
            }
            if (S.Phase != DayPhase.Closed) Shop(day);
            Night(day);
        }

        void Night(int day)
        {
            Drain(day);
            var r = S.LastReport;
            if (r == null || r.Day != day) return;
            Reports.Add(r);
            MinCash = Math.Min(MinCash, r.CashEnd);
            var c = S.Campaign;
            if (c == null) return;
            if (day == CampaignBalance.EndingDay) CashAtD42 = r.CashEnd;
            if (FirstRaidDay == 0 && (c.RaidTonight || c.Phase == CampaignPhase.ShutDown)) FirstRaidDay = day + (c.RaidTonight ? 1 : 0);
            if (EndingDay == 0 && c.Phase == CampaignPhase.EndingReady) EndingDay = day;
            if (EvictedDay == 0 && c.Phase == CampaignPhase.Evicted) EvictedDay = day;
            if (ShutDownDay == 0 && c.Phase == CampaignPhase.ShutDown) ShutDownDay = day;
        }

        void Drain(int day)
        {
            if (Tracker == null) return;
            foreach (var u in _book.Apply(Tracker.Drain()))
                if (!Unlocked.ContainsKey(u.Def.Id)) Unlocked[u.Def.Id] = day;
        }

        int Reserve => S.IsCampaign ? S.BookDueThisWeek : 0;

        void Morning()
        {
            if (Style.DeclineAll) return;
            int reserve = Reserve;
            if (S.PrinterBroken && S.Ledger.Cash > Balance.PrinterRepairCost + 200 + reserve) S.RepairPrinter();
            if (Style.BuyUpdates)
                foreach (var c in S.CountryList)
                    if (c.Owned && c.HandbookOutdated && S.Ledger.Cash > Balance.HandbookUpdateCost + 150 + reserve) S.BuyHandbookUpdate(c.Id);

            if (Style.BuyHandbooks)
                foreach (var c in S.CountryList.OrderBy(c => c.Spec.UnlockReputation))
                    if (!c.Owned && !c.FullGameOnly && S.Standing.Reputation >= c.Spec.UnlockReputation && S.Ledger.Cash > c.Spec.HandbookPrice + Style.HandbookReserve + reserve)
                        S.BuyHandbook(c.Id);

            if (Style.Visa && !S.VisaLicensed && S.Standing.Reputation >= 100f && S.Ledger.Cash >= 1200 + reserve + Style.EquipmentReserve)
                S.BuyVisaLicense();

            if (Style.BuyEquipment)
            {
                int pendingBook = S.CountryList.Where(c => !c.Owned && S.Standing.Reputation >= c.Spec.UnlockReputation)
                    .Select(c => c.Spec.HandbookPrice).DefaultIfEmpty(0).Min();
                bool bought = true;
                while (bought)
                {
                    bought = false;
                    var next = EquipmentCatalog.All.Where(e => e.Tier == S.Equipment[e.Slot].Tier + 1 && !S.EquipmentLocked(e))
                        .OrderBy(e => S.PriceOf(e)).FirstOrDefault();
                    if (next != null && S.Ledger.Cash > S.PriceOf(next) + Style.EquipmentReserve + pendingBook + reserve)
                        bought = S.BuyEquipment(next.Id);
                }
            }

            if (Style.HeatAware)
                foreach (var c in S.CountryList)
                {
                    if (!c.Owned) continue;
                    if (S.Standing.Heat >= 55f && c.Risk(S.Day) >= 0.4f) S.SetAcceptingJobs(c.Id, false);
                    else if (S.Standing.Heat < 40f) S.SetAcceptingJobs(c.Id, true);
                }
        }

        void Shop(int day)
        {
            float guard = 0f;
            while (true)
            {
                foreach (var v in S.Visits.ToArray())
                {
                    if (v.Phase == VisitPhase.Choosing)
                    {
                        string pick = PickChoice(v);
                        var holding = v.Holding;
                        S.Choose(v.Id, pick);
                        if (pick == C.FixIt && holding != null && v.Order != null)
                        {
                            S.ShredDocument(holding.Id);
                            _printedFor.Remove(v.Order.Id);
                            _cleanReprint.Add(v.Order.Id);
                        }
                    }
                    else if (v.Phase == VisitPhase.PhotoSitting && !v.Moving && S.ActivePhoto == null && !v.IsTalking)
                    {
                        bool sloppy = Sloppy?.Invoke(v.Order) ?? false;
                        TakePhoto(v, !sloppy && _rng.Chance(Style.CarefulPhoto));
                        if (!S.FinishPhotoSitting(v.Id)) throw new AssertException("could not finish sitting after keeping a photo");
                    }
                    else if ((v.Phase == VisitPhase.AwaitingHandover || (v.Phase == VisitPhase.Waiting && v.Order != null && S.CounterVisit == null)) && !v.Moving)
                    {
                        var doc = S.DeskDocuments.Find(dd => dd.OrderId == v.Order.Id);
                        if (doc != null) S.GiveDocument(v.Id, doc.Id);
                    }
                }

                foreach (var o in S.Orders.Open().ToList())
                {
                    if (o.Status != OrderStatus.InProduction || _printedFor.Contains(o.Id)) continue;
                    var photo = S.Photos.ForCustomer(o.CustomerId).LastOrDefault();
                    if (photo == null) continue;
                    if (!Fill(o, photo)) continue;
                    bool sloppy = Sloppy?.Invoke(o) ?? false;
                    if (sloppy) MakeSloppy(o);
                    else if (!_cleanReprint.Contains(o.Id) && _rng.Chance(Style.Typo)) o.Draft.Set(DocField.Surname, o.Draft.Get(DocField.Surname) + "X");
                    S.PrintDraft(o.Id);
                    _printedFor.Add(o.Id);
                }
                foreach (var p in S.Printer.Tray.ToList())
                {
                    var o = S.Orders.Get(p.OrderId);
                    if (o != null && o.IsOpen) BindOrAffix(p);
                    else S.ShredPage(p.Id);
                }
                if (S.Printer.Jammed) S.ClearPrinterJam();
                foreach (var cash in S.CounterCash.ToList()) S.CollectCash(cash.Id);

                if (S.Phase == DayPhase.AfterHours && S.CloseShop()) break;
                if (S.Phase == DayPhase.Closed) break;
                S.Tick(Bot.Step);
                OnTick?.Invoke(S);
                guard += Bot.Step;
                if (guard > 4000f)
                {
                    StuckDays++;
                    throw new AssertException($"{Tag} day {day} stuck: {S.Phase} {S.Now} visits={S.Visits.Count}");
                }
                if ((int)(guard / Bot.Step) % 200 == 0) Drain(day);
            }
            S.DrainEvents();
        }

        string PickChoice(Visit v)
        {
            string forced = ChoiceOverride?.Invoke(v);
            if (forced != null && v.Choices.Exists(c => c.Id == forced && c.Enabled)) return forced;
            bool Has(string id) => v.Choices.Exists(c => c.Id == id && c.Enabled);

            if (v.Choices.Exists(c => c.Id.StartsWith(CampaignChoices.StoryPrefix, StringComparison.Ordinal))) return StoryPick(v);
            if (Has(CampaignChoices.FeePay) || v.Choices.Exists(c => c.Id == CampaignChoices.FeeRefuse))
            {
                if (!Style.Defiant && Has(CampaignChoices.FeePay) && S.Ledger.Cash >= 3 * v.Fee) return CampaignChoices.FeePay;
                // Refuse; a careful player then lies low until Varga's file is decided (the sloppy one doesn't care).
                _cooling = !Style.Defiant;
                _coolUntil = S.Day + CampaignBalance.FileDays;
                return CampaignChoices.FeeRefuse;
            }
            if (Style.DeclineAll && Has(C.Decline)) return C.Decline;

            if (Has(C.Accept))
            {
                if (_cooling && S.Day > _coolUntil) _cooling = false;
                if (v.Beat == null && Has(C.Decline))
                {
                    if (_cooling) return C.Decline;
                    if (Style.LieLow)
                    {
                        if (S.Standing.Heat >= 60f) _lieLow = true;
                        if (S.Standing.Heat < 20f) _lieLow = false;
                        if (_lieLow) return C.Decline;
                    }
                    if (Style.HeatAware && v.Request != null)
                    {
                        var c = S.Country(v.Request.CountryId);
                        float risk = c.Risk(S.Day) * 0.5f + v.Customer.Stats.Risk * 0.5f;
                        float heat = S.Standing.Heat;
                        if (heat >= 75f || (heat >= 55f && risk >= 0.35f) || (heat >= 40f && risk >= 0.5f)) return C.Decline;
                    }
                    if (v.Request != null && v.Request.DocType == DocType.Visa && !Style.Visa) return C.Decline;
                }
                if (v.Beat == null && Has(C.AskSmall) && _rng.Chance(Style.AskSmall)) return C.AskSmall;
                return C.Accept;
            }
            if (Has(C.TakePhoto)) return C.TakePhoto;
            if (Has(C.WaitBench)) return C.WaitBench;
            if (Has(C.TrustMe))
            {
                if (v.Order != null && (Sloppy?.Invoke(v.Order) ?? false)) return C.TrustMe;
                if (Style.Name.StartsWith("all", StringComparison.Ordinal) || Style.Name.StartsWith("mid", StringComparison.Ordinal))
                    return _rng.Chance(Style.Name.StartsWith("all", StringComparison.Ordinal) ? 0.5f : 0.3f) ? C.TrustMe : C.FixIt;
                return v.Order != null && v.Order.Redos >= 1 ? C.TrustMe : C.FixIt;
            }
            if (Has(C.FixIt)) return C.FixIt;
            if (Has(C.GiveHour)) return C.GiveHour;
            if (Has(C.ComeTomorrow)) return C.ComeTomorrow;
            if (Has(C.AlmostDone)) return C.AlmostDone;
            var first = v.Choices.FirstOrDefault(c => c.Enabled);
            return first?.Id ?? v.Choices[0].Id;
        }

        bool _lieLow;

        string StoryPick(Visit v)
        {
            string[] prefs = Style.Defiant
                ? new[] { "vuko_lie", "castell_refuse", "r_coffee", "varga_noted" }
                : new[] { "vuko_lie", "castell_pay", "castell_refuse", "r_why", "varga_noted" };
            foreach (var p in prefs)
            {
                string id = CampaignChoices.StoryPrefix + p;
                if (v.Choices.Exists(c => c.Id == id && c.Enabled)) return id;
            }
            return v.Choices.First(c => c.Enabled).Id;
        }

        /// <summary>Fills the draft from the handbook. False when this bot can't make the document (a visa without the visa kit).</summary>
        bool Fill(Order o, PhotoCapture photo)
        {
            if (o.DocType == DocType.Visa)
            {
                if (!Style.Visa) return false;
                Bot.FillPerfectVisa(S, o, photo, S.HandbookRules(o.CountryId));
                return true;
            }
            var spec = S.HandbookRules(o.CountryId);
            var id = S.Customer(o.CustomerId).Identity;
            var d = o.Draft;
            d.CountryId = o.CountryId;
            d.DocType = DocType.Passport;
            d.Category = spec.Passport.Category;
            d.Cover = spec.Passport.Cover;
            d.Pages = spec.Passport.Pages;
            d.PhotoId = photo?.Id;
            foreach (var f in spec.Passport.PersonalFields)
                d.Set(f, DocumentEvaluator.Expected(f, id, spec.Passport.DateFormat));
            var issue = Calendar.DateOf(S.Day);
            d.Set(DocField.DateOfIssue, Labels.FormatDate(issue, spec.Passport.DateFormat));
            d.Set(DocField.DateOfExpiry, Labels.FormatDate(issue.AddYears(spec.Passport.ValidityYears), spec.Passport.DateFormat));
            S.GenerateDocumentNumber(o.Id);
            return true;
        }

        /// <summary>Wrong template details and misspelt names: a passport well under the story's pass mark.</summary>
        static void MakeSloppy(Order o)
        {
            var d = o.Draft;
            d.Cover = d.Cover == CoverColor.Navy ? CoverColor.DarkRed : CoverColor.Navy;
            d.Pages = d.Pages == 24 ? 32 : 24;
            d.Set(DocField.Surname, (d.Get(DocField.Surname) ?? "") + "XQ");
            d.Set(DocField.GivenNames, "X" + (d.Get(DocField.GivenNames) ?? ""));
            d.Set(DocField.DateOfBirth, "31/31/1900");
        }

        /// <summary>A visa page is affixed into its host passport by the same call (BindPage).</summary>
        void BindOrAffix(PrintedPage p) => S.BindPage(p.Id);

        /// <summary>The long-run bot's photo: Bot.TakeGoodPhoto from the handbook's rules, zoom capped at 2x.</summary>
        void TakePhoto(Visit v, bool careful)
        {
            var session = S.BeginPhotoSession(v.Id);
            Assert.True(session != null, "photo session should start");
            var rules = v.Order.DocType == DocType.Visa ? S.PhotoRulesFor(v.Order) : S.HandbookRules(v.Order.CountryId).Photo;
            var subj = session.Subject;
            float zoomTarget = Math.Min(S.Camera.MaxZoom, 2f);

            if (careful)
            {
                int guard = 0;
                while (subj.HasGlasses && (!rules.GlassesAllowed || subj.WearingSunglasses) && guard++ < 4)
                    subj.Command(PhotoCommand.RemoveGlasses);
                if (subj.HatOn && !rules.HeadwearAllowed) subj.Command(PhotoCommand.RemoveHat);
                session.PullBackdrop(rules.Backdrop);
                Bot.TickUntil(S, () => !session.Rig.SwappingBackdrop, 10f, "backdrop swap");
                int zg = 0;
                while (session.Rig.Zoom < zoomTarget - 0.01f && zg++ < 40) session.ZoomBy(0.25f);
                while (session.Rig.Zoom > zoomTarget + 0.01f && zg++ < 80) session.ZoomBy(-0.25f);
            }

            PhotoCapture shot = null;
            for (int attempt = 0; attempt < 40; attempt++)
            {
                if (careful)
                {
                    if (!rules.ExpressionOk(subj.Expression)) subj.Command(PhotoCommand.NeutralFace);
                    subj.Command(PhotoCommand.HoldStill);
                    subj.BeginDrag();
                    subj.DragTo(0, 0);
                    Bot.TickUntil(S, () => subj.Pose == HeadPose.Center, 3f, "pose centered");
                    subj.EndDrag();
                    Bot.Tick(S, 0.3f);
                    if (Math.Abs(subj.GazeX) > 0.2f || Math.Abs(subj.GazeY) > 0.2f)
                    {
                        subj.Command(PhotoCommand.LookAtCamera);
                        Bot.Tick(S, 0.4f);
                    }
                    var head = PortraitGeometry.HeadWorld(subj.Customer.Look, subj.Pose, subj.SeatOffset, subj.Slouch, subj.HatOn);
                    session.Rig.PanX = head.CenterX;
                    session.Rig.PanY = head.CenterY + 0.25f;
                    session.Rig.ClampTo(S.Camera);
                    if (subj.Customer.Behavior.LidDroop > 0f || subj.Expression == Expression.Tired)
                        subj.Command(PhotoCommand.OpenEyes);
                    Bot.TickUntil(S, () => subj.Lid < 0.2f && !subj.InMotion, 10f, "eyes open");
                }
                session.PressShutter();
                Bot.TickUntil(S, () => session.JustCaptured != null, 2f, "capture");
                shot = session.TakeJustCaptured();
                if (!careful) break;
                bool good = !shot.EyesClosed && !shot.EyesHalfClosed && shot.Pose == HeadPose.Center && !shot.Blurred
                    && rules.ExpressionOk(shot.Expression) && Math.Abs(shot.GazeX) < 0.3f;
                if (good) break;
            }

            if (careful)
            {
                var head = shot.HeadInFrame;
                float target = (rules.CoverageMin + rules.CoverageMax) * 0.5f;
                float cropH = head.H / target;
                float top = head.Y - 0.1f * cropH;
                shot.Crop = PortraitGeometry.MakeCrop(head.CenterX, top + cropH * 0.5f, cropH);
            }
            S.KeepPhoto(shot);
        }

        // ------------------------------------------------------------------ summary

        public int GoalsMet => S.Campaign?.GoalsMet ?? 0;
        public int Raids => S.Campaign?.RaidsTotal ?? 0;
        public int UndercoverSeen => S.Campaign?.UndercoverSeen ?? 0;

        public string Summary()
        {
            var c = S.Campaign;
            return $"{Tag,-16} day {S.Day,2} {c?.Phase,-11} ending d{EndingDay} evicted d{EvictedDay} shut d{ShutDownDay} " +
                   $"goals {GoalsMet} cash@42 {(CashAtD42 == int.MinValue ? "-" : CashAtD42.ToString())} raids {Raids} (first d{FirstRaidDay}) " +
                   $"undercover {UndercoverSeen} paid {c?.FeesPaid} refused {c?.FeesRefused} spotted {c?.UndercoverSpotted} book {c?.BookPaid}";
        }
    }
}
