using System;
using System.Collections.Generic;
using System.Linq;
using LegitEnough.Sim;
using C = LegitEnough.Sim.GameSession.ChoiceIds;

namespace LegitEnough.SimTests
{
    public sealed class AssertException : Exception { public AssertException(string m) : base(m) { } }
    public static class Assert { public static void True(bool c, string m) { if (!c) throw new AssertException(m); } }

    public static class Probe
    {
        public static int Main(string[] args)
        {
            int days = args.Length > 0 ? int.Parse(args[0]) : 60;
            foreach (ulong seed in new ulong[] { 2024, 7, 991 }) Run(seed, days);
            return 0;
        }

        static void Run(ulong seed, int days)
        {
            var s = new GameSession(seed);
            var rng = new Rng(seed * 3 + 1);
            var printedFor = new HashSet<int>();
            int pickupPaid = 0, pickupLate = 0, walkPaid = 0, walkLate = 0;
            float realSeconds = 0f;
            int youssefDay = -1, samirOutcomeDay = -1; OutcomeKind samirOutcome = OutcomeKind.Pending;
            int allGearDay = -1, lastCountryDay = -1, ownedCount = 1;
            float maxRep = 0f; float minCashAfter10 = float.MaxValue;
            var newsKinds = new Dictionary<NewsEffect, int>();
            Console.WriteLine($"== seed {seed}");
            for (int day = 1; day <= days; day++)
            {
                if (day > 1) s.StartNextDay();
                foreach (var n in s.NewsFor(s.Day)) { newsKinds.TryGetValue(n.Effect, out int k); newsKinds[n.Effect] = k + 1; }
                // Buy handbook sections and outdated updates, then equipment.
                foreach (var c in s.CountryList)
                {
                    if (!c.Owned && s.Standing.Reputation >= c.Spec.UnlockReputation && s.Ledger.Cash > c.Spec.HandbookPrice + 300)
                        if (s.BuyHandbook(c.Id)) { ownedCount++; lastCountryDay = day; }
                    if (c.Owned && c.HandbookOutdated && s.Ledger.Cash > 400) s.BuyHandbookUpdate(c.Id);
                }
                if (s.PrinterBroken && s.Ledger.Cash > 500) s.RepairPrinter();
                foreach (var e in EquipmentCatalog.All.OrderBy(e => e.Price))
                    if (s.Equipment[e.Slot].Tier < e.Tier && s.Ledger.Cash > s.PriceOf(e) + 600) s.BuyEquipment(e.Id);
                if (allGearDay < 0 && s.Equipment.Values.All(e => e.Tier == 3)) allGearDay = day;
                s.OpenShop();

                float guard = 0f;
                while (true)
                {
                    foreach (var v in s.Visits.ToArray())
                    {
                        if (v.Phase == VisitPhase.Choosing) s.Choose(v.Id, PickChoice(v, rng));
                        else if (v.Phase == VisitPhase.PhotoSitting && !v.Moving && s.ActivePhoto == null && !v.IsTalking)
                        {
                            Bot.TakeGoodPhoto(s, v, careful: true);
                            s.FinishPhotoSitting(v.Id);
                        }
                        else if ((v.Phase == VisitPhase.AwaitingHandover || (v.Phase == VisitPhase.Waiting && s.CounterVisit == null)) && !v.Moving && v.Order != null)
                        {
                            var doc = s.DeskDocuments.Find(dd => dd.OrderId == v.Order.Id);
                            if (doc != null) s.GiveDocument(v.Id, doc.Id);
                        }
                    }
                    foreach (var o in s.Orders.Open().ToList())
                    {
                        if (o.Status != OrderStatus.InProduction || printedFor.Contains(o.Id)) continue;
                        var photo = s.Photos.ForCustomer(o.CustomerId).LastOrDefault();
                        if (photo == null) continue;
                        Bot.FillPerfect(s, o, photo);
                        s.PrintDraft(o.Id);
                        printedFor.Add(o.Id);
                    }
                    foreach (var p in s.Printer.Tray.ToList()) s.BindPage(p.Id);
                    if (s.Printer.Jammed) s.ClearPrinterJam();
                    foreach (var cash in s.CounterCash.ToList()) s.CollectCash(cash.Id);
                    if (s.Phase == DayPhase.AfterHours && s.CloseShop()) break;
                    if (s.Phase == DayPhase.Closed) break;
                    s.Tick(Bot.Step);
                    realSeconds += Bot.Step;
                    foreach (var e in s.DrainEvents())
                    {
                        if (e.Type == SimEventType.VisitArrived)
                        {
                            var v = s.GetVisit(e.VisitId);
                            if (v != null && v.Customer.Id == StoryCast.YoussefId && youssefDay < 0) youssefDay = s.Day;
                        }
                        if (e.Type == SimEventType.CashPlaced)
                        {
                            var v = s.GetVisit(e.VisitId);
                            var o = s.Orders.Get(e.OrderId);
                            if (v == null || o == null) continue;
                            bool late = o.DeliveredAt.HasValue && o.DeliveredAt.Value > o.Deadline;
                            if (v.Kind == ArrivalKind.Pickup) { pickupPaid++; if (late) pickupLate++; }
                            else { walkPaid++; if (late) walkLate++; }
                        }
                    }
                    guard += Bot.Step;
                    if (guard > 6000f) throw new Exception($"day {day} stuck");
                }
                var samirOrder = s.Orders.All.FirstOrDefault(o => o.CustomerId == StoryCast.SamirId);
                if (samirOrder != null && samirOrder.Outcome != OutcomeKind.Pending && samirOutcomeDay < 0) { samirOutcomeDay = day; samirOutcome = samirOrder.Outcome; }
                maxRep = Math.Max(maxRep, s.Standing.Reputation);
                if (day >= 10) minCashAfter10 = Math.Min(minCashAfter10, s.Ledger.Cash);
                var r = s.LastReport;
                if (day % 5 == 0 || day <= 3)
                    Console.WriteLine($"  day {r.Day,2}: real {realSeconds / 3600f:0.00}h cust {r.Customers} done {r.JobsCompleted} cash {r.CashEnd,6} rep {r.ReputationEnd,5:0} heat {r.HeatEnd,4:0} owned {ownedCount}");
            }
            Console.WriteLine($"  pickups paid {pickupPaid}, late {pickupLate} | in-shop paid {walkPaid}, late {walkLate}");
            Console.WriteLine($"  samir outcome {samirOutcome} on day {samirOutcomeDay}; youssef arrived day {youssefDay}; all tier-3 gear day {allGearDay}; last country bought day {lastCountryDay} ({ownedCount} owned); max rep {maxRep:0}; min cash after d10 {minCashAfter10}");
            Console.WriteLine($"  real play time (clock running only) for {days} days: {realSeconds / 3600f:0.0} h");
            Console.WriteLine("  news effects: " + string.Join(", ", newsKinds.Select(kv => kv.Key + "=" + kv.Value)));
        }

        static string PickChoice(Visit v, Rng rng)
        {
            bool Has(string id) => v.Choices.Exists(c => c.Id == id && c.Enabled);
            if (Has(C.Accept)) return C.Accept;
            if (Has(C.TakePhoto)) return C.TakePhoto;
            if (Has(C.WaitBench)) return C.WaitBench;
            if (Has(C.FixIt)) return C.FixIt;
            if (Has(C.GiveHour)) return C.GiveHour;
            if (Has(C.ComeTomorrow)) return C.ComeTomorrow;
            if (Has(C.AlmostDone)) return C.AlmostDone;
            return v.Choices.First(c => c.Enabled).Id;
        }
    }
}
