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
    public sealed class AssertException : Exception
    {
        public AssertException(string m) : base(m) { }
    }

    public static class Assert
    {
        public static void True(bool cond, string msg)
        {
            if (!cond) throw new AssertException(msg);
        }
    }

    /// <summary>Bot personality for long FULL-mode campaigns.</summary>
    public sealed class Style
    {
        public string Name;
        public float CarefulPhoto;   // chance of a fully careful photo
        public float Typo;           // chance of a typo on the first print
        public float AskSmall;       // chance to haggle once
        public bool BuyEquipment, BuyUpdates, HeatAware, CallBackPhoto, LieLow;
        public bool Cooling;
        public int HandbookReserve, EquipmentReserve;

        public static Style Get(string name)
        {
            switch (name)
            {
                case "all":
                    // The existing Tests.Session_TwentyDays_Bot player: takes every job, buys handbook
                    // sections when it can (+300 reserve), never buys equipment or updates.
                    return new Style { Name = "all", CarefulPhoto = 0.8f, Typo = 0.2f, AskSmall = 0.3f, HandbookReserve = 300 };
                case "careful":
                    return new Style
                    {
                        Name = "careful", CarefulPhoto = 1f, Typo = 0.06f, AskSmall = 0.4f, BuyEquipment = true, BuyUpdates = true,
                        HeatAware = true, HandbookReserve = 400, EquipmentReserve = 600,
                    };
                case "mid":
                    // A plausible decent human: mostly careful, some slips, buys gear and updates, minds heat.
                    return new Style
                    {
                        Name = "mid", CarefulPhoto = 0.9f, Typo = 0.12f, AskSmall = 0.35f, BuyEquipment = true, BuyUpdates = true,
                        HeatAware = true, HandbookReserve = 400, EquipmentReserve = 600,
                    };
                case "lowkey":
                {
                    var s = Get("careful");
                    s.Name = "lowkey";
                    s.LieLow = true;
                    return s;
                }
                default: throw new ArgumentException("style " + name);
            }
        }
    }

    public static class Campaign
    {
        static Style St;
        static Rng BotRng;
        static GameSession S;
        static readonly HashSet<int> PrintedFor = new HashSet<int>();
        static readonly HashSet<int> CleanReprint = new HashSet<int>();

        // per-day counters
        static readonly Dictionary<string, float> RepSrc = new Dictionary<string, float>();
        static readonly Dictionary<string, float> HeatSrc = new Dictionary<string, float>();
        static float dQSum; static int dQN, dQ62;
        static int dDeclined, dWalkouts, dPaidPickup, dPaidPickupLate, dPaidPickupBoundInTime, dPaidShop, dPaidShopLate, dForced, dRedos, dTrust;

        public static int Main(string[] args)
        {
            Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
            ulong seed = ulong.Parse(args[0]);
            int days = int.Parse(args[1]);
            St = Style.Get(args[2]);
            string outDir = args[3];
            string variant = args.Length > 4 ? args[4] : "base";
            Directory.CreateDirectory(outDir);
            string tag = $"{variant}_{St.Name}_s{seed}";
            var csv = new StringBuilder();
            var log = new StringBuilder();
            csv.AppendLine("variant,style,seed,day,cash,revenue,expenses,rep,heat,owned,requestable,eq_cam,eq_prn,eq_pc,eq_stn,eq_tiersum," +
                           "customers,accepted,completed,declined,open_orders,succ,fail,missing,unknown,succ_cum,fail_cum,missing_cum," +
                           "walkouts,paid_pickup,paid_pickup_late,paid_pickup_bound_in_time,paid_shop,paid_shop_late,forced_close,redos,trust_me," +
                           "rep_pay_ontime,rep_pay_late,rep_outcome_pos,rep_outcome_neg,rep_angry,rep_choose,rep_persuade," +
                           "heat_jobs,heat_decay,heat_outcome,heat_payoff,spend_other,spend_rent,spend_equipment,spend_handbook,spend_supplies,lifetime_revenue,q_mean,q_n,q_below62,unlocks," +
                           "visa_licensed,visas_done,visa_accepted");

            Standing.RepLog = (caller, delta, applied) =>
            {
                string k = caller;
                if (caller == "Pay") k = delta < 0 ? "PayLate" : "PayOnTime";
                if (caller == "ApplyOutcome") k = delta < 0 ? "OutNeg" : "OutPos";
                RepSrc.TryGetValue(k, out var v);
                RepSrc[k] = v + delta;
                if (caller == "LeaveAngry" && delta <= -10f) dWalkouts++;
            };
            Standing.HeatLog = (caller, delta, applied) =>
            {
                HeatSrc.TryGetValue(caller, out var v);
                HeatSrc[caller] = v + applied;
            };

            S = new GameSession(seed);
            var tracker = new AchievementTracker(S);
            var book = new AchievementBook(new MemoryAchievementStore(), false);
            BotRng = new Rng(seed * 31 + 7);
            var unlockDay = new Dictionary<string, string>();
            int prevSucc = 0, prevFail = 0, prevMiss = 0, prevUnk = 0;
            var t0 = DateTime.Now;

            for (int day = 1; day <= days; day++)
            {
                RepSrc.Clear();
                HeatSrc.Clear();
                dQSum = 0; dQN = dQ62 = 0;
                dDeclined = dWalkouts = dPaidPickup = dPaidPickupLate = dPaidPickupBoundInTime = dPaidShop = dPaidShopLate = dForced = dRedos = dTrust = 0;
                var newUnlocks = new List<string>();
                try
                {
                    if (day > 1) S.StartNextDay();
                    if (S.Day != day) throw new Exception($"StartNextDay did not advance: Day={S.Day} expected {day} phase {S.Phase}");
                    Morning();
                    S.OpenShop();
                    PlayDay(day, log);
                }
                catch (Exception e)
                {
                    log.AppendLine($"!! EXCEPTION day {day} at {S.Now}: {e}");
                    Console.WriteLine($"[{tag}] EXCEPTION day {day}: {e.Message}");
                    File.AppendAllText(Path.Combine(outDir, $"log_{tag}.txt"), log.ToString());
                    File.WriteAllText(Path.Combine(outDir, $"days_{tag}.csv"), csv.ToString());
                    return 2;
                }
                foreach (var u in book.Apply(tracker.Drain()))
                {
                    if (!unlockDay.ContainsKey(u.Def.Id)) unlockDay[u.Def.Id] = day.ToString();
                    newUnlocks.Add(u.Def.Id);
                }

                var r = S.LastReport;
                int succ = S.Orders.All.Count(o => o.Outcome == OutcomeKind.Success);
                int fail = S.Orders.All.Count(o => o.Outcome == OutcomeKind.Failed);
                int miss = S.Orders.All.Count(o => o.Outcome == OutcomeKind.Missing);
                int unk = S.Orders.All.Count(o => o.Outcome == OutcomeKind.Unknown);
                int owned = S.CountryList.Count(c => c.Owned);
                int reqable = S.CountryList.Count(c => c.Requestable(S.Standing.Reputation));
                int T(EquipmentSlot sl) => S.Equipment[sl].Tier;
                int Spend(LedgerKind k) => -S.Ledger.Entries.Where(e => e.Day == day && e.Kind == k).Sum(e => e.Amount);
                float R(string k) => RepSrc.TryGetValue(k, out var v) ? v : 0f;
                float H(string k) => HeatSrc.TryGetValue(k, out var v) ? v : 0f;
                csv.AppendLine(string.Join(",", new object[]
                {
                    variant, St.Name, seed, day, r.CashEnd, r.Revenue, r.Expenses, F(r.ReputationEnd), F(r.HeatEnd), owned, reqable,
                    T(EquipmentSlot.Camera), T(EquipmentSlot.Printer), T(EquipmentSlot.Computer), T(EquipmentSlot.PhotoStation),
                    T(EquipmentSlot.Camera) + T(EquipmentSlot.Printer) + T(EquipmentSlot.Computer) + T(EquipmentSlot.PhotoStation),
                    r.Customers, r.JobsAccepted, r.JobsCompleted, dDeclined, r.OrdersOpen,
                    succ - prevSucc, fail - prevFail, miss - prevMiss, unk - prevUnk, succ, fail, miss,
                    dWalkouts, dPaidPickup, dPaidPickupLate, dPaidPickupBoundInTime, dPaidShop, dPaidShopLate, dForced, dRedos, dTrust,
                    F(R("PayOnTime")), F(R("PayLate")), F(R("OutPos")), F(R("OutNeg")), F(R("LeaveAngry")), F(R("Choose")), F(R("TryPersuade")),
                    F(H("AcceptJob")), F(H("EndDay")), F(H("ApplyOutcome")), F(H("PayOffPolice")), Spend(LedgerKind.Other), Spend(LedgerKind.Rent),
                    Spend(LedgerKind.Equipment), Spend(LedgerKind.Handbook), Spend(LedgerKind.Supplies), S.Ledger.LifetimeRevenue, dQN > 0 ? F(dQSum / dQN) : "", dQN, dQ62,
                    string.Join(" ", newUnlocks),
                    S.VisaLicensed ? 1 : 0, S.VisasDelivered, S.Orders.All.Count(o => o.DocType == DocType.Visa && o.Created.Day == day),
                }));
                prevSucc = succ; prevFail = fail; prevMiss = miss; prevUnk = unk;
            }

            var sb = new StringBuilder();
            sb.AppendLine("variant,style,seed,achievement,day");
            foreach (var d in AchievementCatalog.All)
                sb.AppendLine($"{variant},{St.Name},{seed},{d.Id},{(unlockDay.TryGetValue(d.Id, out var dd) ? dd : "")}");
            File.WriteAllText(Path.Combine(outDir, $"ach_{tag}.csv"), sb.ToString());
            File.WriteAllText(Path.Combine(outDir, $"days_{tag}.csv"), csv.ToString());
            foreach (var o in S.Orders.All.Where(o => o.CustomerId == StoryCast.YoussefId || o.CustomerId == StoryCast.SamirId))
                log.AppendLine($"STORY {(o.CustomerId == StoryCast.SamirId ? "samir" : "youssef")} day {o.Created.Day} status {o.Status} outcome {o.Outcome} q {o.Quality?.Final:0} heat_now {S.Standing.Heat:0} outcomeDay {o.OutcomeDay}");
            log.AppendLine($"done {days} days in {(DateTime.Now - t0).TotalSeconds:0}s; youssef flag {S.HasFlag("brother_scheduled")}; " +
                           $"orders {S.Orders.All.Count}; clients {S.Clients.Count}");
            File.AppendAllText(Path.Combine(outDir, $"log_{tag}.txt"), log.ToString());
            Console.WriteLine($"[{tag}] done in {(DateTime.Now - t0).TotalSeconds:0}s, cash {S.Ledger.Cash} rep {S.Standing.Reputation:0} heat {S.Standing.Heat:0}");
            return 0;
        }

        static string F(float f) => f.ToString("0.##", CultureInfo.InvariantCulture);

        // ------------------------------------------------------------------ morning shopping

        static void Morning()
        {
            if (S.PrinterBroken && S.Ledger.Cash > Balance.PrinterRepairCost + 200) S.RepairPrinter();
            if (St.BuyUpdates)
                foreach (var c in S.CountryList)
                    if (c.Owned && c.HandbookOutdated && S.Ledger.Cash > Balance.HandbookUpdateCost + 150) S.BuyHandbookUpdate(c.Id);

            foreach (var c in S.CountryList.OrderBy(c => c.Spec.UnlockReputation))
                if (!c.Owned && S.Standing.Reputation >= c.Spec.UnlockReputation && S.Ledger.Cash > c.Spec.HandbookPrice + St.HandbookReserve)
                    S.BuyHandbook(c.Id);
            // Visas (wave 2, R19): the license as soon as it's for sale, keeping the handbook reserve.
            if (S.VisaLicenseAvailable && S.Ledger.Cash >= Balance.VisaLicensePrice + St.HandbookReserve) S.BuyVisaLicense();

            if (St.BuyEquipment)
            {
                // Don't starve the next handbook section we can already request.
                int pendingBook = S.CountryList.Where(c => !c.Owned && S.Standing.Reputation >= c.Spec.UnlockReputation)
                    .Select(c => c.Spec.HandbookPrice).DefaultIfEmpty(0).Min();
                bool bought = true;
                while (bought)
                {
                    bought = false;
                    var next = EquipmentCatalog.All.Where(e => e.Tier == S.Equipment[e.Slot].Tier + 1 && !S.EquipmentLocked(e))
                        .OrderBy(e => S.PriceOf(e)).FirstOrDefault();
                    if (next != null && S.Ledger.Cash > S.PriceOf(next) + St.EquipmentReserve + pendingBook)
                        bought = S.BuyEquipment(next.Id);
                }
            }

            var payoff = typeof(GameSession).GetMethod("PayOffPolice");
            if (payoff != null && St.HeatAware && S.Standing.Heat >= 50f)
            {
                int cost = (int)typeof(GameSession).GetProperty("PayoffCost").GetValue(S);
                if (S.Ledger.Cash > cost + 2000) { payoff.Invoke(S, null); }
            }
            if (St.HeatAware)
            {
                foreach (var c in S.CountryList)
                {
                    if (!c.Owned) continue;
                    if (S.Standing.Heat >= 55f && c.Risk(S.Day) >= 0.4f) S.SetAcceptingJobs(c.Id, false);
                    else if (S.Standing.Heat < 40f) S.SetAcceptingJobs(c.Id, true);
                }
            }
        }

        // ------------------------------------------------------------------ the day

        static void PlayDay(int day, StringBuilder log)
        {
            float guard = 0f;
            bool dumped = false;
            while (true)
            {
                foreach (var v in S.Visits.ToArray())
                {
                    if (v.Phase == VisitPhase.Choosing)
                    {
                        string pick = PickChoice(v);
                        if (pick == C.Decline && v.Choices.Exists(c => c.Id == C.Accept)) dDeclined++;
                        if (pick == C.FixIt) dRedos++;
                        if (pick == C.TrustMe) dTrust++;
                        var holding = v.Holding;
                        S.Choose(v.Id, pick);
                        if (pick == C.FixIt && holding != null && v.Order != null)
                        {
                            // Actually fix it: shred the returned booklet and print a clean one.
                            S.ShredDocument(holding.Id);
                            PrintedFor.Remove(v.Order.Id);
                            CleanReprint.Add(v.Order.Id);
                        }
                    }
                    else if (v.Phase == VisitPhase.PhotoSitting && !v.Moving && S.ActivePhoto == null && !v.IsTalking)
                    {
                        TakePhoto(v, BotRng.Chance(St.CarefulPhoto));
                        if (!S.FinishPhotoSitting(v.Id)) throw new AssertException("could not finish sitting after keeping a photo");
                    }
                    else if (v.Phase == VisitPhase.AwaitingHandover && !v.Moving)
                    {
                        var doc = S.DeskDocuments.Find(dd => dd.OrderId == v.Order.Id);
                        if (doc != null) S.GiveDocument(v.Id, doc.Id);
                    }
                    else if (v.Phase == VisitPhase.Waiting && !v.Moving && v.Order != null && S.CounterVisit == null)
                    {
                        var doc = S.DeskDocuments.Find(dd => dd.OrderId == v.Order.Id);
                        if (doc != null) S.GiveDocument(v.Id, doc.Id);
                    }
                }

                foreach (var o in S.Orders.Open().ToList())
                {
                    if (o.Status != OrderStatus.InProduction || PrintedFor.Contains(o.Id)) continue;
                    var photo = S.Photos.ForCustomer(o.CustomerId).LastOrDefault();
                    if (photo == null) continue;
                    Fill(o, photo);
                    if (!CleanReprint.Contains(o.Id) && BotRng.Chance(St.Typo)) o.Draft.Set(DocField.Surname, o.Draft.Get(DocField.Surname) + "X");
                    S.PrintDraft(o.Id);
                    PrintedFor.Add(o.Id);
                }
                foreach (var p in S.Printer.Tray.ToList())
                {
                    var o = S.Orders.Get(p.OrderId);
                    if (o != null && o.IsOpen) S.BindPage(p.Id); else S.ShredPage(p.Id);
                }
                if (S.Printer.Jammed) S.ClearPrinterJam();
                foreach (var cash in S.CounterCash.ToList()) S.CollectCash(cash.Id);
                foreach (var e in S.DrainEvents()) OnEvent(e);

                if (S.Phase == DayPhase.AfterHours && S.CloseShop()) break;
                if (S.Phase == DayPhase.AfterHours && S.Clock.Minute > Balance.CloseMinute + 120 && !dumped)
                {
                    dumped = true;
                    log.AppendLine($"  day {day} still open at {S.Now.Clock}: " + string.Join(" | ", S.Visits.Select(x =>
                        $"{x.Customer.FirstName} phase={x.Phase} to={x.To} talking={x.IsTalking} choices=[{string.Join(",", x.Choices.Select(c => c.Id + (c.Enabled ? "" : "(off)")))}] " +
                        $"order={x.Order?.Status} kind={x.Kind} patience={x.PatienceFraction:0.00}")));
                }
                if (S.Phase == DayPhase.Closed) break;
                S.Tick(Bot.Step);
                guard += Bot.Step;
                if (guard > 4000f) throw new AssertException($"day {day} stuck: {S.Phase} {S.Now} visits={S.Visits.Count} " +
                    string.Join(",", S.Visits.Select(x => $"{x.Customer.FirstName}:{x.Phase}:{x.To}")));
            }
            foreach (var e in S.DrainEvents()) OnEvent(e);
        }

        static void OnEvent(SimEvent e)
        {
            switch (e.Type)
            {
                case SimEventType.CashPlaced:
                {
                    var v = S.GetVisit(e.VisitId);
                    var o = S.Orders.Get(e.OrderId);
                    if (v == null || o == null) break;
                    bool late = S.Clock.Now > o.Deadline;
                    if (o.Quality != null) { dQSum += o.Quality.Final; dQN++; if (o.Quality.Final < Balance.OutcomeMidpoint) dQ62++; }
                    if (v.Kind == ArrivalKind.Pickup)
                    {
                        dPaidPickup++;
                        if (late) dPaidPickupLate++;
                        if (o.Document != null && o.Document.BoundAt <= o.Deadline) dPaidPickupBoundInTime++;
                    }
                    else
                    {
                        dPaidShop++;
                        if (late) dPaidShopLate++;
                    }
                    break;
                }
                case SimEventType.Toast:
                    if (e.Text != null && e.Text.Contains("fell asleep")) dForced++;
                    break;
            }
        }

        // ------------------------------------------------------------------ choices

        static string PickChoice(Visit v)
        {
            bool Has(string id) => v.Choices.Exists(c => c.Id == id && c.Enabled);
            if (Has(C.Accept))
            {
                if (St.LieLow && v.Beat == null)
                {
                    if (S.Standing.Heat >= 60f) St.Cooling = true;
                    if (S.Standing.Heat < 20f) St.Cooling = false;
                    if (St.Cooling && Has(C.Decline)) return C.Decline;
                }
                if (St.HeatAware && v.Beat == null && v.Request != null)
                {
                    var c = S.Country(v.Request.CountryId);
                    float risk = c.Risk(S.Day) * 0.5f + v.Customer.Stats.Risk * 0.5f;
                    // A visa draws half the heat: a heat-aware player weighs it that way.
                    if (v.Request.DocType == DocType.Visa) risk *= Balance.VisaHeatFactor;
                    float heat = S.Standing.Heat;
                    if ((heat >= 75f || (heat >= 55f && risk >= 0.35f) || (heat >= 40f && risk >= 0.5f)) && Has(C.Decline)) return C.Decline;
                }
                if (Has(C.AskSmall) && BotRng.Chance(St.AskSmall)) return C.AskSmall;
                return C.Accept;
            }
            if (Has(C.TakePhoto)) return C.TakePhoto;
            if (Has(C.WaitBench)) return C.WaitBench;
            if (Has(C.TrustMe))
            {
                if (St.Name == "all" || St.Name == "mid") return BotRng.Chance(St.Name == "all" ? 0.5f : 0.3f) ? C.TrustMe : C.FixIt;
                return v.Order != null && v.Order.Redos >= 1 ? C.TrustMe : C.FixIt;
            }
            if (Has(C.FixIt)) return C.FixIt;
            if (Has(C.GiveHour)) return C.GiveHour;
            if (Has(C.ComeTomorrow)) return C.ComeTomorrow;
            if (Has(C.AlmostDone)) return C.AlmostDone;
            return v.Choices.First(c => c.Enabled).Id;
        }

        // ------------------------------------------------------------------ work

        /// <summary>The spec the bot works from: the handbook (falls behind after rule changes unless updated).</summary>
        static CountrySpec Rules(string countryId) => S.HandbookRules(countryId);

        static void Fill(Order o, PhotoCapture photo)
        {
            var spec = Rules(o.CountryId);
            if (o.DocType == DocType.Visa)
            {
                // A visa from the binder's visa page (it lags behind a visa rule change until updated).
                var d0 = o.Draft;
                d0.CountryId = o.CountryId;
                d0.DocType = DocType.Visa;
                d0.Category = null;
                d0.Cover = null;
                d0.Pages = null;
                d0.PhotoId = photo?.Id;
                if (spec.Visa != null)
                    foreach (var f in spec.Visa.AllFields())
                        if (f != DocField.DocumentNumber) d0.Set(f, VisaEvaluator.Expected(f, o, spec));
                S.GenerateDocumentNumber(o.Id);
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
        static PhotoCapture TakePhoto(Visit v, bool careful)
        {
            var s = S;
            var session = s.BeginPhotoSession(v.Id);
            Assert.True(session != null, "photo session should start");
            var rules = Framing.HandbookPhotoRules(S, v.Order) ?? Rules(v.Order.CountryId).Photo;
            var subj = session.Subject;
            float zoomTarget = Math.Min(s.Camera.MaxZoom, 2f);

            if (careful)
            {
                int guard = 0;
                while (subj.HasGlasses && (!rules.GlassesAllowed || subj.WearingSunglasses) && guard++ < 4)
                    subj.Command(PhotoCommand.RemoveGlasses);
                if (subj.HatOn && !rules.HeadwearAllowed) subj.Command(PhotoCommand.RemoveHat);
                session.PullBackdrop(rules.Backdrop);
                Bot.TickUntil(s, () => !session.Rig.SwappingBackdrop, 10f, "backdrop swap");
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
                    Bot.TickUntil(s, () => subj.Pose == HeadPose.Center, 3f, "pose centered");
                    subj.EndDrag();
                    Bot.Tick(s, 0.3f);
                    if (Math.Abs(subj.GazeX) > 0.2f || Math.Abs(subj.GazeY) > 0.2f)
                    {
                        subj.Command(PhotoCommand.LookAtCamera);
                        Bot.Tick(s, 0.4f);
                    }
                    var head = PortraitGeometry.HeadWorld(subj.Customer.Look, subj.Pose, subj.SeatOffset, subj.Slouch, subj.HatOn);
                    session.Rig.PanX = head.CenterX;
                    session.Rig.PanY = head.CenterY + 0.25f;
                    session.Rig.ClampTo(s.Camera);
                    if (subj.Customer.Behavior.LidDroop > 0f || subj.Expression == Expression.Tired)
                        subj.Command(PhotoCommand.OpenEyes);
                    Bot.TickUntil(s, () => subj.Lid < 0.2f && !subj.InMotion, 10f, "eyes open");
                }
                session.PressShutter();
                Bot.TickUntil(s, () => session.JustCaptured != null, 2f, "capture");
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
            s.KeepPhoto(shot);
            return shot;
        }
    }
}
