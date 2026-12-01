using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using LegitEnough.Sim;
using C = LegitEnough.Sim.GameSession.ChoiceIds;

namespace LegitEnough.SimTests
{
    /// <summary>
    /// The release audit's 90-day full-mode bot campaign (Tools/Release/audit/balance/harness), kept as a
    /// long-run regression check: several seeds and bot styles play 90 days each, and the campaign has to
    /// stay inside sane bands (no stuck days, pickups not counted late, reputation climbs, heat bounded,
    /// rent eats into cash without bankrupting anyone, the content and the story pay off).
    /// The bands come from 8-seed runs of the tuned sim (charts in Tools/Release/audit/balance/charts_after);
    /// they're wide on purpose: they catch a broken economy, not a one-point tuning change.
    /// Wave 2 (visas in the sandbox from rep 100; the bot buys the license and fills visas, R19), medians of
    /// the 3 seeds, wave 1 -> wave 2: careful jobs/day 41-90 1.7 -> 2.0, rep d40 965 -> 1000, heat d90 73 -> 72,
    /// cash d40 14.4k -> 24.0k, d90 66.9k -> 94.3k; mid 1.6 -> 1.9, 745 -> 797, 72 -> 65, 6.5k -> 7.5k, 49.7k -> 66.6k.
    /// Every band below still holds (LE_LONGRUN_NOVISA=1 replays wave 1).
    /// </summary>
    public static class LongRunTests
    {
        const int Days = 90;
        static readonly ulong[] Seeds = { 101, 202, 303 };

        public static void LongRun_NinetyDayCampaigns()
        {
            var jobs = new List<CampaignRun>();
            foreach (var style in new[] { "careful", "mid" })
                foreach (var seed in Seeds)
                    jobs.Add(new CampaignRun(seed, BotStyle.Get(style)));

            // Each run owns its own GameSession; the sim has no shared mutable state, so they run side by side.
            var t0 = DateTime.Now;
            var threads = jobs.Select(j => new Thread(() =>
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("tr-TR");
                j.Run(Days);
            }, 16 * 1024 * 1024)).ToList();
            foreach (var t in threads) t.Start();
            foreach (var t in threads) t.Join();
            Console.WriteLine($"    {jobs.Count} campaigns x {Days} days in {(DateTime.Now - t0).TotalSeconds:0.0} s");

            foreach (var j in jobs)
            {
                if (j.Error != null) throw new AssertException($"{j.Tag}: {j.Error}");
                Console.WriteLine("    " + j.Summary());
            }

            foreach (var style in new[] { "careful", "mid" })
            {
                var runs = jobs.Where(j => j.Style.Name == style).ToList();
                float Med(Func<CampaignRun, float> f) => Median(runs.Select(f));

                // Pickups: a booklet bound by the deadline is never "late" (M2).
                int bound = runs.Sum(r => r.PickupsBoundInTime), penalised = runs.Sum(r => r.PickupsBoundInTimePenalised);
                Assert.True(bound >= 10, $"{style}: pickups happen ({bound} bound in time)");
                Assert.True(penalised <= bound / 10, $"{style}: pickups bound in time aren't counted late ({penalised}/{bound})");

                // Reputation climbs: the audit's base sim had the mid bot at ~370 on day 40.
                Assert.True(Med(r => r.RepAt(40)) >= (style == "careful" ? 550f : 450f), $"{style}: median rep on day 40 {Med(r => r.RepAt(40)):0}");
                Assert.True(Med(r => r.RepAt(90)) >= 750f, $"{style}: median rep on day 90 {Med(r => r.RepAt(90)):0}");

                // Heat is felt but doesn't lock at the ceiling.
                float heat40 = Med(r => r.HeatAt(40)), heat90 = Med(r => r.HeatAt(90));
                Assert.True(heat40 >= 35f && heat40 <= 88f, $"{style}: median heat on day 40 {heat40:0}");
                Assert.True(heat90 >= 35f && heat90 <= 88f, $"{style}: median heat on day 90 {heat90:0}");

                // Work keeps flowing in the long middle.
                float jobsPerDay = Med(r => r.JobsPerDay(41, 90));
                Assert.True(jobsPerDay >= 0.9f && jobsPerDay <= 4f, $"{style}: jobs per day, days 41-90 {jobsPerDay:0.00}");

                // Money: rent per reputation tier and the tier-3 prices keep cash from piling up, nobody goes broke.
                float cash40 = Med(r => r.CashAt(40)), cash90 = Med(r => r.CashAt(90));
                Assert.True(cash40 >= 1000f && cash40 <= 60000f, $"{style}: median cash on day 40 {cash40:0}");
                Assert.True(cash90 >= 15000f && cash90 <= 200000f, $"{style}: median cash on day 90 {cash90:0}");
                // Rent jumps with each tier, so a dry day or two can dip below zero (the audit saw -$2k at worst); it must not stick.
                foreach (var r in runs)
                    Assert.True(r.MinCash >= -5000 && r.LongestDebt <= 5, $"{r.Tag}: lowest end-of-day cash {r.MinCash}, {r.LongestDebt} days in a row below zero");

                // Content: every handbook section and the whole tier-3 kit get bought within 90 days.
                Assert.True(runs.Count(r => r.AllSectionsDay > 0) >= runs.Count - 1, $"{style}: all sections owned by day {Days}");
                Assert.True(runs.Count(r => r.FullKitDay > 0) >= runs.Count - 1, $"{style}: full tier-3 kit by day {Days}");

                // Achievements with published targets still fire (REP_LEGEND = 1000 rep, SECTIONS_ALL = 10 sections).
                Assert.True(runs.Count(r => r.Unlocked.ContainsKey(AchievementCatalog.RepLegend)) >= runs.Count - 1, $"{style}: REP_LEGEND fires");
                Assert.True(runs.Count(r => r.Unlocked.ContainsKey(AchievementCatalog.SectionsAll)) >= runs.Count - 1, $"{style}: SECTIONS_ALL fires");

                // The story always writes back, and good passports get the brothers through (S1).
                foreach (var r in runs)
                {
                    Assert.True(r.SamirOutcome == OutcomeKind.Success || r.SamirOutcome == OutcomeKind.Failed, $"{r.Tag}: Samir writes back ({r.SamirOutcome})");
                    if (r.SamirOutcome == OutcomeKind.Success && r.YoussefQuality >= Balance.StoryPassQuality)
                        Assert.Equal(OutcomeKind.Success, r.YoussefOutcome, $"{r.Tag}: Youssef with a q{r.YoussefQuality:0} passport");
                }
                if (style == "careful")
                    Assert.True(runs.All(r => r.Unlocked.ContainsKey(AchievementCatalog.YoussefMadeIt)), "careful: YOUSSEF_MADE_IT in every run");
            }
        }

        static float Median(IEnumerable<float> values)
        {
            var a = values.OrderBy(x => x).ToArray();
            if (a.Length == 0) return float.NaN;
            return a.Length % 2 == 1 ? a[a.Length / 2] : (a[a.Length / 2 - 1] + a[a.Length / 2]) * 0.5f;
        }
    }

    /// <summary>Bot personality for long full-mode campaigns (same as the audit harness).</summary>
    public sealed class BotStyle
    {
        public string Name;
        public float CarefulPhoto, Typo, AskSmall;
        public bool BuyEquipment, BuyUpdates, HeatAware;
        public int HandbookReserve, EquipmentReserve;

        public static BotStyle Get(string name) => name switch
        {
            // A careful, heat-aware player: buys gear and rule updates, turns down risky jobs when hot.
            "careful" => new BotStyle
            {
                Name = name, CarefulPhoto = 1f, Typo = 0.06f, AskSmall = 0.4f, BuyEquipment = true, BuyUpdates = true,
                HeatAware = true, HandbookReserve = 400, EquipmentReserve = 600,
            },
            // A plausible decent human: mostly careful, some slips.
            "mid" => new BotStyle
            {
                Name = name, CarefulPhoto = 0.9f, Typo = 0.12f, AskSmall = 0.35f, BuyEquipment = true, BuyUpdates = true,
                HeatAware = true, HandbookReserve = 400, EquipmentReserve = 600,
            },
            _ => throw new ArgumentException("style " + name),
        };
    }

    /// <summary>One 90-day campaign, played the way the audit harness plays it.</summary>
    public sealed class CampaignRun
    {
        public readonly ulong Seed;
        public readonly BotStyle Style;
        public string Tag => $"{Style.Name}/s{Seed}";
        public string Error;

        readonly List<DayReport> _reports = new List<DayReport>();
        public readonly Dictionary<string, int> Unlocked = new Dictionary<string, int>();
        public int PickupsBoundInTime, PickupsBoundInTimePenalised, MinCash = int.MaxValue, LongestDebt, AllSectionsDay, FullKitDay;
        public OutcomeKind SamirOutcome = OutcomeKind.Pending, YoussefOutcome = OutcomeKind.Pending;
        public float YoussefQuality = -1f;

        GameSession S;
        Rng _rng;
        readonly HashSet<int> _printedFor = new HashSet<int>();
        readonly HashSet<int> _cleanReprint = new HashSet<int>();

        public CampaignRun(ulong seed, BotStyle style)
        {
            Seed = seed;
            Style = style;
        }

        public float RepAt(int day) => _reports[day - 1].ReputationEnd;
        public float HeatAt(int day) => _reports[day - 1].HeatEnd;
        public float CashAt(int day) => _reports[day - 1].CashEnd;
        public float JobsPerDay(int from, int to) => (float)_reports.Skip(from - 1).Take(to - from + 1).Average(r => r.JobsCompleted);

        public string Summary() =>
            $"{Tag,-12} rep d20/40/90 {RepAt(20),4:0}/{RepAt(40),4:0}/{RepAt(90),4:0}  heat {HeatAt(20),3:0}/{HeatAt(40),3:0}/{HeatAt(90),3:0}  " +
            $"cash {CashAt(20),6:0}/{CashAt(40),6:0}/{CashAt(90),7:0}  jobs/day {JobsPerDay(41, 90):0.0}  all sections d{AllSectionsDay} full kit d{FullKitDay}  " +
            $"pickups late {PickupsBoundInTimePenalised}/{PickupsBoundInTime}  samir {SamirOutcome} youssef {YoussefOutcome}  " +
            $"legend d{Day(AchievementCatalog.RepLegend)} sections d{Day(AchievementCatalog.SectionsAll)} youssef d{Day(AchievementCatalog.YoussefMadeIt)}";

        string Day(string id) => Unlocked.TryGetValue(id, out var d) ? d.ToString() : "-";

        public void Run(int days)
        {
            try
            {
                // LE_LONGRUN_NOVISA=1 replays the wave-1 economy (no visa askers) for before/after comparisons.
                S = Environment.GetEnvironmentVariable("LE_LONGRUN_NOVISA") == "1"
                    ? new GameSession(Seed, new GameRules { Tutorial = false, Visas = false })
                    : new GameSession(Seed);
                _rng = new Rng(Seed * 31 + 7);
                var tracker = new AchievementTracker(S);
                var book = new AchievementBook(new MemoryAchievementStore(), false);
                int debt = 0;
                for (int day = 1; day <= days; day++)
                {
                    if (day > 1) S.StartNextDay();
                    if (S.Day != day) throw new AssertException($"day {day} didn't start (Day={S.Day}, {S.Phase})");
                    Morning();
                    S.OpenShop();
                    PlayDay(day);
                    foreach (var u in book.Apply(tracker.Drain()))
                        if (!Unlocked.ContainsKey(u.Def.Id)) Unlocked[u.Def.Id] = day;
                    var r = S.LastReport;
                    _reports.Add(r);
                    MinCash = Math.Min(MinCash, r.CashEnd);
                    debt = r.CashEnd < 0 ? debt + 1 : 0;
                    LongestDebt = Math.Max(LongestDebt, debt);
                    if (AllSectionsDay == 0 && S.CountryList.All(c => c.Owned)) AllSectionsDay = day;
                    if (FullKitDay == 0 && S.Equipment.Values.All(e => e.Tier >= 3)) FullKitDay = day;
                }
                foreach (var o in S.Orders.All)
                {
                    if (o.CustomerId == StoryCast.SamirId && o.Outcome != OutcomeKind.Pending) SamirOutcome = o.Outcome;
                    if (o.CustomerId == StoryCast.YoussefId && o.Outcome != OutcomeKind.Pending)
                    {
                        YoussefOutcome = o.Outcome;
                        YoussefQuality = o.Quality?.Final ?? -1f;
                    }
                }
            }
            catch (Exception e)
            {
                Error = $"day {S?.Day} {S?.Now}: {e}";
            }
        }

        void Morning()
        {
            if (S.PrinterBroken && S.Ledger.Cash > Balance.PrinterRepairCost + 200) S.RepairPrinter();
            if (Style.BuyUpdates)
                foreach (var c in S.CountryList)
                    if (c.Owned && c.HandbookOutdated && S.Ledger.Cash > Balance.HandbookUpdateCost + 150) S.BuyHandbookUpdate(c.Id);

            foreach (var c in S.CountryList.OrderBy(c => c.Spec.UnlockReputation))
                if (!c.Owned && S.Standing.Reputation >= c.Spec.UnlockReputation && S.Ledger.Cash > c.Spec.HandbookPrice + Style.HandbookReserve)
                    S.BuyHandbook(c.Id);
            // Visas (R19): the license as soon as it's for sale, keeping the usual handbook reserve.
            Bot.BuyVisaLicenseWhenReady(S, Style.HandbookReserve);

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
                    if (next != null && S.Ledger.Cash > S.PriceOf(next) + Style.EquipmentReserve + pendingBook)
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

        void PlayDay(int day)
        {
            float guard = 0f;
            while (true)
            {
                float repBefore = S.Standing.Reputation;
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
                        TakePhoto(v, _rng.Chance(Style.CarefulPhoto));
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
                    Fill(o, photo);
                    if (!_cleanReprint.Contains(o.Id) && _rng.Chance(Style.Typo)) o.Draft.Set(DocField.Surname, o.Draft.Get(DocField.Surname) + "X");
                    S.PrintDraft(o.Id);
                    _printedFor.Add(o.Id);
                }
                foreach (var p in S.Printer.Tray.ToList())
                {
                    var o = S.Orders.Get(p.OrderId);
                    if (o != null && o.IsOpen) S.BindPage(p.Id); else S.ShredPage(p.Id);
                }
                if (S.Printer.Jammed) S.ClearPrinterJam();
                foreach (var cash in S.CounterCash.ToList()) S.CollectCash(cash.Id);

                if (S.Phase == DayPhase.AfterHours && S.CloseShop()) break;
                if (S.Phase == DayPhase.Closed) break;
                S.Tick(Bot.Step);
                guard += Bot.Step;
                if (guard > 4000f) throw new AssertException($"day {day} stuck: {S.Phase} {S.Now} visits={S.Visits.Count}");
                CountPickups(S.DrainEvents(), S.Standing.Reputation - repBefore);
            }
            S.DrainEvents();
        }

        /// <summary>A pickup whose booklet was bound in time pays +3 (or 0 when haggled down), never the late -5.</summary>
        void CountPickups(List<SimEvent> events, float repDelta)
        {
            foreach (var e in events)
            {
                if (e.Type != SimEventType.CashPlaced) continue;
                var v = S.GetVisit(e.VisitId);
                var o = S.Orders.Get(e.OrderId);
                if (v == null || o == null || v.Kind != ArrivalKind.Pickup) continue;
                if (o.Document == null || o.Document.BoundAt > o.Deadline) continue;
                PickupsBoundInTime++;
                if (Math.Abs(repDelta + 5f) < 0.001f) PickupsBoundInTimePenalised++;
            }
        }

        string PickChoice(Visit v)
        {
            bool Has(string id) => v.Choices.Exists(c => c.Id == id && c.Enabled);
            if (Has(C.Accept))
            {
                if (Style.HeatAware && v.Beat == null && v.Request != null)
                {
                    var c = S.Country(v.Request.CountryId);
                    float risk = c.Risk(S.Day) * 0.5f + v.Customer.Stats.Risk * 0.5f;
                    // A visa draws half the heat: a heat-aware player weighs it that way (same as the harness).
                    if (v.Request.DocType == DocType.Visa) risk *= Balance.VisaHeatFactor;
                    float heat = S.Standing.Heat;
                    if ((heat >= 75f || (heat >= 55f && risk >= 0.35f) || (heat >= 40f && risk >= 0.5f)) && Has(C.Decline)) return C.Decline;
                }
                if (Has(C.AskSmall) && _rng.Chance(Style.AskSmall)) return C.AskSmall;
                return C.Accept;
            }
            if (Has(C.TakePhoto)) return C.TakePhoto;
            if (Has(C.WaitBench)) return C.WaitBench;
            if (Has(C.TrustMe))
            {
                if (Style.Name == "mid") return _rng.Chance(0.3f) ? C.TrustMe : C.FixIt;
                return v.Order != null && v.Order.Redos >= 1 ? C.TrustMe : C.FixIt;
            }
            if (Has(C.FixIt)) return C.FixIt;
            if (Has(C.GiveHour)) return C.GiveHour;
            if (Has(C.ComeTomorrow)) return C.ComeTomorrow;
            if (Has(C.AlmostDone)) return C.AlmostDone;
            return v.Choices.First(c => c.Enabled).Id;
        }

        /// <summary>Fills the draft from the handbook (which falls behind after a rule change until updated).</summary>
        void Fill(Order o, PhotoCapture photo)
        {
            var spec = S.HandbookRules(o.CountryId);
            if (o.DocType == DocType.Visa)
            {
                Bot.FillPerfectVisa(S, o, photo, spec);
                return;
            }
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
            var issue = LegitEnough.Sim.Calendar.DateOf(S.Day);
            d.Set(DocField.DateOfIssue, Labels.FormatDate(issue, spec.Passport.DateFormat));
            d.Set(DocField.DateOfExpiry, Labels.FormatDate(issue.AddYears(spec.Passport.ValidityYears), spec.Passport.DateFormat));
            S.GenerateDocumentNumber(o.Id);
        }

        /// <summary>Bot.TakeGoodPhoto, but from the handbook's rules and with zoom capped at 2x.</summary>
        void TakePhoto(Visit v, bool careful)
        {
            var session = S.BeginPhotoSession(v.Id);
            Assert.True(session != null, "photo session should start");
            var rules = Framing.HandbookPhotoRules(S, v.Order) ?? S.HandbookRules(v.Order.CountryId).Photo;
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
    }
}
