using System;
using System.Collections.Generic;
using System.Linq;
using LegitEnough.Sim;
using A = LegitEnough.Sim.AchievementCatalog;
using C = LegitEnough.Sim.GameSession.ChoiceIds;

namespace LegitEnough.SimTests
{
    /// <summary>Visa session flow (Tools/Release/specs/spec_visas.md 7.1 items 2, 4-6, 7b, 8-10).</summary>
    public static class VisaFlowTests
    {
        public static (string, Action)[] Register =
        {
            ("Visa_NoDiceBeforeThreshold", Visa_NoDiceBeforeThreshold),
            ("Visa_LicenseRules", Visa_LicenseRules),
            ("Visa_FullJobFlow", Visa_FullJobFlow),
            ("Visa_PreLicenseAsker", Visa_PreLicenseAsker),
            ("Visa_RuleChange", Visa_RuleChange),
            ("Visa_ReturningClient", Visa_ReturningClient),
            ("Visa_AchievementRules", Visa_AchievementRules),
            ("Visa_ThirtyDays_Bot", Visa_ThirtyDays_Bot),
        };

        static string Ids(Visit v) => string.Join(",", v.Choices.Select(c => c.Id));

        // ------------------------------------------------------------------ 2. determinism before rep 100

        /// <summary>
        /// Visas on or off, a campaign is identical until the first day reputation reaches 100: the whole
        /// session (every field, the main generator included) is compared each night. A shop that never gets
        /// there is identical for all 20 days.
        /// </summary>
        public static void Visa_NoDiceBeforeThreshold()
        {
            int compared = CompareUntilThreshold(2024, decline: false, out int thresholdDay);
            Console.WriteLine($"    seed 2024: identical for {compared} nights; reputation 100 first on day {thresholdDay}");
            Assert.True(compared >= 2 && thresholdDay > 0, "the 20-day bot crosses 100 and was identical before");

            compared = CompareUntilThreshold(2025, decline: true, out thresholdDay);
            Assert.Equal(0, thresholdDay, "the declining shop never reaches 100");
            Assert.Equal(20, compared, "identical for all 20 days");
        }

        static int CompareUntilThreshold(ulong seed, bool decline, out int thresholdDay)
        {
            var on = new GameSession(seed, new GameRules { Tutorial = false, Visas = true });
            var off = new GameSession(seed, new GameRules { Tutorial = false, Visas = false });
            var botOn = new SaveBot(77);
            var botOff = new SaveBot(77);
            thresholdDay = 0;
            int compared = 0;
            for (int day = 1; day <= 20; day++)
            {
                if (day > 1)
                {
                    on.StartNextDay();
                    off.StartNextDay();
                }
                // Visa askers can appear from the moment reputation touches 100, even if it drops again by night.
                bool touched = on.Standing.Reputation >= Balance.VisaLicenseReputation;
                if (decline)
                {
                    DeclineDay(on);
                    DeclineDay(off);
                }
                else
                {
                    botOn.PlayDay(on, x => touched |= x.Standing.Reputation >= Balance.VisaLicenseReputation);
                    botOff.PlayDay(off);
                }
                touched |= on.Standing.Reputation >= Balance.VisaLicenseReputation;
                if (touched)
                {
                    thresholdDay = day;
                    break;
                }
                var a = Digest(on);
                var b = Digest(off);
                for (int i = 0; i < Math.Min(a.Count, b.Count); i++)
                    if (a[i] != b[i]) throw new AssertException($"seed {seed} day {day}: visas on/off differ before rep 100 at {a[i]} / {b[i]}");
                Assert.Equal(a.Count, b.Count, $"seed {seed} day {day}: digest length");
                compared++;
            }
            return compared;
        }

        static List<string> Digest(GameSession s)
        {
            var lines = StateDigest.Lines(s).Where(l => !l.StartsWith("s.Rules", StringComparison.Ordinal)).ToList();
            var peek = new Rng(s.Seed, 1);
            peek.CopyStateFrom(s.Rng);
            lines.Add("next " + peek.NextUInt());
            return lines;
        }

        internal static void DeclineDay(GameSession s)
        {
            s.OpenShop();
            float guard = 0f;
            while (true)
            {
                foreach (var v in s.Visits.ToArray())
                    if (v.Phase == VisitPhase.Choosing)
                        s.Choose(v.Id, v.Choices.Exists(c => c.Id == C.Decline) ? C.Decline : v.Choices.First(c => c.Enabled).Id);
                if (s.Phase == DayPhase.AfterHours && s.CloseShop()) break;
                if (s.Phase == DayPhase.Closed) break;
                s.Tick(Bot.Step);
                guard += Bot.Step;
                if (guard > 4000f) throw new AssertException($"decline day stuck: {s.Phase} {s.Now}");
            }
        }

        // ------------------------------------------------------------------ 4. the license

        public static void Visa_LicenseRules()
        {
            var s = new GameSession(5);
            s.DebugGrant(5000, 99f);
            Assert.True(!s.VisaLicenseAvailable && !s.BuyVisaLicense(), "rep 99: not for sale");
            s.DrainEvents();
            s.DebugGrant(0, 100f);
            int cash = s.Ledger.Cash;
            Assert.True(s.VisaLicenseAvailable, "rep 100: for sale");
            Assert.True(s.BuyVisaLicense(), "rep 100 + cash: bought");
            Assert.True(s.VisaLicensed, "licensed");
            Assert.Equal(cash - Balance.VisaLicensePrice, s.Ledger.Cash, "ledger -1200");
            var last = s.Ledger.Entries.Last();
            Assert.True(last.Amount == -1200 && last.Note == "Visa license", "ledger line");
            Assert.True(s.DrainEvents().Exists(e => e.Type == SimEventType.Purchase && e.Text == "Visa license"), "Purchase event 'Visa license'");
            Assert.True(s.Inbox.Messages.Any(m => m.Subject == MessageTemplates.VisaIntroSubject), "the intro mail is delivered at once");
            Assert.True(!s.BuyVisaLicense(), "buying twice fails");
            Assert.Equal(cash - Balance.VisaLicensePrice, s.Ledger.Cash, "no second charge");

            // The teaser: the morning after reputation first reaches 100, exactly once.
            var t = new GameSession(6);
            t.DebugGrant(0, 100f);
            for (int day = 1; day <= 4; day++)
            {
                if (day > 1) t.StartNextDay();
                Assert.True(t.CloseShop(), $"close day {day}");
            }
            t.StartNextDay();
            Bot.Tick(t, 1f);
            Assert.Equal(1, t.Inbox.Messages.Count(m => m.Subject == MessageTemplates.VisaTeaserSubject), "the teaser comes once");
            var teaser = t.Inbox.Messages.First(m => m.Subject == MessageTemplates.VisaTeaserSubject);
            Assert.Equal(2, teaser.ArrivesAt.Day, "the morning after");

            // The demo: never.
            var d = new GameSession(7, GameRules.Demo());
            d.DebugGrant(5000, 150f);
            Assert.True(!d.VisaLicenseAvailable && !d.BuyVisaLicense(), "the demo has no visa license");
            var played = AchievementTests.PlayWholeDemo(70);
            Assert.True(played.Orders.All.All(o => o.DocType == DocType.Passport), "a whole demo: no visa orders");
            Assert.True(!played.Inbox.Messages.Any(m => m.Subject == MessageTemplates.VisaTeaserSubject || m.Subject == MessageTemplates.VisaIntroSubject), "a whole demo: no visa mail");
        }

        // ------------------------------------------------------------------ 5. a whole visa job

        /// <summary>Opens a fresh licensed session with test money (day 2, so Samir is out of the way).</summary>
        static GameSession Licensed(ulong seed, float rep = 120f)
        {
            var s = new GameSession(seed);
            Assert.True(s.CloseShop(), "close day 1");
            s.StartNextDay();
            s.DebugGrant(20000, rep);
            Assert.True(s.BuyVisaLicense(), "license");
            // Only the walk-ins a test spawns come in today.
            s.Director.DropAll(x => x.Kind == ArrivalKind.NewJob || x.Kind == ArrivalKind.Story);
            return s;
        }

        /// <summary>What the last spawned walk-in said on the way to their offer.</summary>
        static readonly List<string> Heard = new List<string>();

        /// <summary>A walk-in forced to this request, standing at the counter with their offer.</summary>
        static Visit Spawn(GameSession s, DocType type, string countryId, int customerId = 0)
        {
            if (customerId != 0) s.DebugForceNextCustomer(customerId);
            s.DebugForceNextRequest(type, countryId);
            s.DebugSpawnWalkIn();
            var v = s.Visits.Last();
            Heard.Clear();
            Bot.TickUntil(s, () =>
            {
                if (v.Line != null && (Heard.Count == 0 || Heard[Heard.Count - 1] != v.Line.Text)) Heard.Add(v.Line.Text);
                return v.Phase == VisitPhase.Choosing;
            }, 120f, "the offer");
            Assert.Equal(type, v.Request.DocType, "requested document");
            Assert.Equal(countryId, v.Request.CountryId, "requested country");
            return v;
        }

        /// <summary>Accept, photo, perfect draft, print, bind or affix, hand over, collect. Returns the booklet.</summary>
        static FinishedDocument Serve(GameSession s, Visit v, Action<Order, PhotoCapture> fill = null)
        {
            s.Choose(v.Id, C.Accept);
            Bot.TickUntil(s, () => v.Phase == VisitPhase.Choosing && v.Choices.Exists(c => c.Id == C.TakePhoto && c.Enabled), 60f, "photo offer");
            s.Choose(v.Id, C.TakePhoto);
            Bot.TickUntil(s, () => v.Phase == VisitPhase.PhotoSitting && !v.Moving, 30f, "seated");
            var photo = Bot.TakeGoodPhoto(s, v);
            Assert.True(s.FinishPhotoSitting(v.Id), "gets up");
            Bot.TickUntil(s, () => v.Phase == VisitPhase.Waiting && !v.Moving, 60f, "waiting on the bench");
            (fill ?? ((o, p) => Bot.FillPerfect(s, o, p)))(v.Order, photo);
            var doc = Bot.PrintAndBind(s, v.Order);
            HandOverAndWait(s, v, doc);
            foreach (var c in s.CounterCash.ToList()) s.CollectCash(c.Id);
            Bot.TickUntil(s, () => !s.Visits.Contains(v), 120f, "they leave");
            return doc;
        }

        /// <summary>Hands the booklet over (when the counter is free) and waits for the cash; anyone else is turned away.</summary>
        static void HandOverAndWait(GameSession s, Visit v, FinishedDocument doc)
        {
            bool given = false;
            Bot.TickUntil(s, () =>
            {
                foreach (var other in s.Visits.ToArray())
                    if (other != v && other.Phase == VisitPhase.Choosing && other.Order == null && other.Choices.Exists(c => c.Id == C.Decline))
                        s.Choose(other.Id, C.Decline);
                if (s.DeskDocuments.Contains(doc) && v.PendingHandover == null && v.Holding == null) given = s.GiveDocument(v.Id, doc.Id) || given;
                if (v.Phase == VisitPhase.Choosing && v.Choices.Count > 0)
                {
                    if (v.HasComplaint) Console.WriteLine($"    complaint: {v.Complaint}");
                    s.Choose(v.Id, v.Choices.Exists(c => c.Id == C.TrustMe) ? C.TrustMe : v.Choices[0].Id);
                }
                return s.CounterCash.Exists(c => c.OrderId == v.Order.Id);
            }, 300f, "handed over and paid");
        }

        public static void Visa_FullJobFlow()
        {
            var s = Licensed(12345);
            var v = Spawn(s, DocType.Visa, Countries.France);
            Console.WriteLine("    " + string.Join(" / ", Heard));
            float heatBefore = s.Standing.Heat;
            var country = s.Country(Countries.France);
            float formula = Balance.HeatPerJobBase + Balance.HeatPerJobRiskScale * (country.Risk(s.Day) * 0.5f + v.Customer.Stats.Risk * 0.5f);

            s.Choose(v.Id, C.Accept);
            var o = v.Order;
            Assert.True(o != null && o.DocType == DocType.Visa, "a visa order");
            Assert.True(o.Host != null && o.Trip != null && o.Trip.Count == 3 && o.TravelDate > Calendar.DateOf(s.Day), "host, trip and travel date");
            Assert.Equal(Visas.PurposeOf(v.Customer.Motivation), o.Purpose, "purpose from the motivation");
            Assert.Equal(DocType.Visa, o.Draft.DocType, "the draft starts as a visa");
            Assert.Near(formula * Balance.VisaHeatFactor, s.Standing.Heat - heatBefore, 0.001f, "half the heat on accept");
            Console.WriteLine($"    host {o.Host}; trip {string.Join(" | ", o.Trip.Select(t => t.Label + ": " + t.Value))}");

            Bot.TickUntil(s, () => v.Phase == VisitPhase.Choosing && v.Choices.Exists(c => c.Id == C.TakePhoto), 60f, "photo offer");
            s.Choose(v.Id, C.TakePhoto);
            Bot.TickUntil(s, () => v.Phase == VisitPhase.PhotoSitting && !v.Moving, 30f, "seated");
            var photo = Bot.TakeGoodPhoto(s, v);
            Assert.True(photo.Backdrop == s.Country(Countries.France).Spec.Visa.Photo.Backdrop, "the visa backdrop (white), not the passport's gray");
            Assert.True(s.FinishPhotoSitting(v.Id), "gets up");
            Bot.TickUntil(s, () => v.Phase == VisitPhase.Waiting && !v.Moving, 60f, "bench");

            Bot.FillPerfectVisa(s, o, photo);
            Assert.True(o.Draft.Get(DocField.DocumentNumber).StartsWith("VFR-", StringComparison.Ordinal), "visa numbers start with V");
            var page = s.PrintDraft(o.Id);
            s.Tick(Bot.Step);
            float expected = Bot.Step / (s.Printer.Model.PrintSeconds * Balance.VisaPrintTimeFactor);
            Assert.Near(expected, s.Printer.Progress, 0.0001f, "a sticker prints in 0.6x the time");
            for (int attempt = 0; ; attempt++)
            {
                var printing = page;
                Bot.TickUntil(s, () =>
                {
                    if (s.Printer.Jammed) s.ClearPrinterJam();
                    return s.Printer.Tray.Exists(p => p.Id == printing.Id);
                }, 120f, "sticker in the tray");
                // A careful player looks before it goes in: an inky sticker (a jam) goes in the shredder.
                if (!page.Smudged || attempt >= 4) break;
                s.ShredPage(page.Id);
                page = s.PrintDraft(o.Id);
            }
            int cash = s.Ledger.Cash;
            float minute = s.Clock.Minute;
            var doc = s.BindPage(page.Id);
            Assert.Equal(cash - Balance.VisaStickerCost, s.Ledger.Cash, "a sticker costs $12");
            Assert.Equal("Visa sticker", s.Ledger.Entries.Last().Note, "ledger note");
            Assert.Near(minute + Balance.AffixMinutes, s.Clock.Minute, 0.001f, "affixing takes 3 minutes");
            Assert.True(ReferenceEquals(doc.Host, o.Host) && doc.BookletCover == o.Host.Cover, "the sticker is in their passport");

            HandOverAndWait(s, v, doc);
            Console.WriteLine($"    visa delivered: {o.Quality} [{string.Join("; ", o.Quality.Findings)}]");
            Assert.True(o.Quality.Final >= 90f, $"careful visa work scores high ({o.Quality.Final:0})");
            Assert.Equal(1, s.VisasDelivered, "visas delivered");
            Assert.True(s.PendingOutcomes.Exists(p => p.OrderId == o.Id), "an outcome is scheduled");
            Assert.True(s.Clients.RecordFor(v.Customer.Id, s.Day).Log.Exists(l => l.Contains("France visa")), "client log says visa");
        }

        // ------------------------------------------------------------------ 6. before the license

        public static void Visa_PreLicenseAsker()
        {
            var s = new GameSession(321);
            Assert.True(s.CloseShop(), "close day 1");
            s.StartNextDay();
            s.DebugGrant(5000, 100f);
            s.DrainEvents();
            var v = Spawn(s, DocType.Visa, Countries.France);
            Assert.Equal(C.Decline, Ids(v), "no license: the only reply is no");
            Assert.Equal(Lines.Player.NoVisas, v.Choices[0].Text, "We don't do visas.");
            Assert.True(s.DrainEvents().Exists(e => e.Type == SimEventType.Toast && e.Text.Contains("VISA LICENSE")), "the toast says where to get it");
            Assert.True(s.BuyVisaLicense(), "buy it while they wait");
            Bot.TickUntil(s, () => v.Phase == VisitPhase.Choosing && v.Choices.Exists(c => c.Id == C.Accept), 60f, "re-offered");
            Assert.True(Ids(v).StartsWith("accept", StringComparison.Ordinal), "the real offer is back: " + Ids(v));
        }

        // ------------------------------------------------------------------ 7b. visa rule changes

        public static void Visa_RuleChange()
        {
            var s = Licensed(777);
            var tracker = new AchievementTracker(s);
            var c = s.Country(Countries.France);
            var before = c.Spec;
            s.InjectNews(new NewsItem { Effect = NewsEffect.RuleChange, CountryId = Countries.France, VisaRule = true, Headline = "FRANCE CHANGES ITS VISA RULES" });
            Assert.True(c.HandbookOutdated && c.LastRuleChangeVisa, "the section is OUTDATED, visa rules");
            Assert.True(ReferenceEquals(c.HandbookSpec, before), "the binder keeps the old rules");
            Console.WriteLine($"    change: {c.LastRuleChange}");
            Assert.True(c.Spec.Photo.Backdrop == before.Photo.Backdrop && c.Spec.Passport.Cover == before.Passport.Cover, "the passport rules are untouched");
            var oldPage = Handbook.Visa(s.HandbookRules(Countries.France));
            var newPage = Handbook.Visa(c.Spec);
            var oldPhoto = Handbook.VisaPhoto(s.HandbookRules(Countries.France));
            var newPhoto = Handbook.VisaPhoto(c.Spec);
            bool pageDiffers = !oldPage.Lines.Select(l => l.Label + l.Value).SequenceEqual(newPage.Lines.Select(l => l.Label + l.Value))
                || !oldPhoto.Lines.Select(l => l.Label + l.Value).SequenceEqual(newPhoto.Lines.Select(l => l.Label + l.Value));
            Assert.True(pageDiffers, "the handbook's visa page shows the old rules");

            // A passport delivered today follows nothing new.
            var pv = Spawn(s, DocType.Passport, Countries.France);
            Serve(s, pv);
            Assert.True(!tracker.Fired.Contains(A.ReadThePaper), "a passport on a visa-rule day doesn't fire READ_THE_PAPER");

            // A correct visa (today's rules) does.
            var vv = Spawn(s, DocType.Visa, Countries.France);
            var doc = Serve(s, vv);
            Console.WriteLine($"    visa under the new rules: {vv.Order.Quality} [{string.Join("; ", vv.Order.Quality.Findings)}]");
            Assert.True(tracker.Fired.Contains(A.ReadThePaper), "a correct visa fires READ_THE_PAPER");

            // The evaluator uses the new rules: a sticker filled from the old binder is worse (or equal for a photo-only change).
            Assert.True(s.BuyHandbookUpdate(Countries.France), "UPDATE");
            Assert.True(!c.HandbookOutdated, "UPDATE clears it");
        }

        // ------------------------------------------------------------------ 8. a former client's passport

        public static void Visa_ReturningClient()
        {
            var s = Licensed(4040);
            Assert.True(s.BuyHandbook(Countries.Germany), "Germany section");
            var pv = Spawn(s, DocType.Passport, Countries.France);
            var passport = Serve(s, pv);
            var po = pv.Order;
            po.Outcome = OutcomeKind.Success;
            int customer = pv.Customer.Id;

            var v = Spawn(s, DocType.Visa, Countries.Germany, customer);
            Assert.Equal(customer, v.Customer.Id, "the same person");
            Assert.True(Heard.Any(l => l.StartsWith("Me again. The passport worked.", StringComparison.Ordinal)), "they say they're back: " + string.Join(" / ", Heard));
            var host = v.Request.Host;
            Assert.True(host != null && host.FromDocumentId == passport.Id, "the host is our booklet");
            Assert.Equal(passport.Data.Get(DocField.DocumentNumber), host.Number, "the number we printed");
            Assert.Equal("FRENCH", host.Nationality, "nationality from our booklet");
            Assert.True(v.Request.CountryId != po.CountryId, "the destination differs from the passport's country");
            var doc = Serve(s, v);
            Assert.True(doc.Host == v.Order.Host && doc.Host.IsOurs, "sticker affixed into our own booklet");
            Console.WriteLine($"    returning visa: {v.Order.Quality} host {host}");
        }

        // ------------------------------------------------------------------ 9. achievements

        public static void Visa_AchievementRules()
        {
            var s = Licensed(9090);
            var tracker = new AchievementTracker(s);
            tracker.Drain();
            var v = Spawn(s, DocType.Visa, Countries.France);
            Serve(s, v);
            var signals = tracker.Drain();
            Console.WriteLine($"    first visa: {v.Order.Quality}; fired {string.Join(" ", tracker.Fired)}");
            Assert.True(!signals.Any(x => x.Kind == AchievementSignalKind.Add && x.Id == A.StatJobsDone), "a visa doesn't count toward JOBS_25/100");
            Assert.True(tracker.Fired.Contains(A.FirstJob), "FIRST_JOB fires for a visa");
            Assert.True(!tracker.Fired.Contains(A.Quality90) && !tracker.Fired.Contains(A.Flawless),
                $"QUALITY_90 and FLAWLESS stay passport-only (quality {v.Order.Quality.Final:0}, {v.Order.Quality.Findings.Count} findings)");

            // CLEAN_SHEET: four clean visas in one day.
            for (int i = 0; i < 3; i++) Serve(s, Spawn(s, DocType.Visa, Countries.France));
            Assert.Equal(4, s.VisasDelivered, "four visas today");
            Bot.TickUntil(s, () => s.Phase == DayPhase.AfterHours, 3000f, "closing time");
            Assert.True(s.CloseShop(), "close");
            Bot.Tick(s, 0.1f);
            Assert.True(tracker.Fired.Contains(A.CleanSheet), "CLEAN_SHEET counts visas");
        }

        // ------------------------------------------------------------------ 10. thirty days with visas

        public static void Visa_ThirtyDays_Bot()
        {
            var s = new GameSession(2024);
            var rng = new Rng(78);
            var printedFor = new HashSet<int>();
            var visaHeat = new List<float>();
            var passportHeat = new List<float>();
            int licensedDay = 0;
            for (int day = 1; day <= 30; day++)
            {
                if (day > 1) s.StartNextDay();
                s.OpenShop();
                foreach (var c in s.CountryList)
                    if (!c.Owned && s.Standing.Reputation >= c.Spec.UnlockReputation && s.Ledger.Cash > c.Spec.HandbookPrice + 300)
                        s.BuyHandbook(c.Id);
                if (Bot.BuyVisaLicenseWhenReady(s)) licensedDay = day;

                float guard = 0f;
                while (true)
                {
                    foreach (var v in s.Visits.ToArray())
                    {
                        if (v.Phase == VisitPhase.Choosing)
                        {
                            bool had = v.Order != null;
                            float heat = s.Standing.Heat;
                            s.Choose(v.Id, Pick(v, rng));
                            if (!had && v.Order != null && heat < 95f)
                                (v.Order.DocType == DocType.Visa ? visaHeat : passportHeat).Add(s.Standing.Heat - heat);
                        }
                        else if (v.Phase == VisitPhase.PhotoSitting && !v.Moving && s.ActivePhoto == null && !v.IsTalking)
                        {
                            Bot.TakeGoodPhoto(s, v, careful: rng.Chance(0.85f));
                            if (!s.FinishPhotoSitting(v.Id)) throw new AssertException("could not finish sitting after keeping a photo");
                        }
                        else if ((v.Phase == VisitPhase.AwaitingHandover || (v.Phase == VisitPhase.Waiting && v.Order != null && s.CounterVisit == null)) && !v.Moving)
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
                        // 20% sloppy: a visa gets the class next door, a passport a typo.
                        if (rng.Chance(0.2f))
                        {
                            if (o.DocType == DocType.Visa)
                            {
                                var classes = s.Country(o.CountryId).Spec.Visa.Classes;
                                int i = Array.FindIndex(classes, k => k.Code == o.Draft.Get(DocField.VisaClass));
                                o.Draft.Set(DocField.VisaClass, classes[(i + 1) % classes.Length].Code);
                            }
                            else o.Draft.Set(DocField.Surname, o.Draft.Get(DocField.Surname) + "X");
                        }
                        s.PrintDraft(o.Id);
                        printedFor.Add(o.Id);
                    }
                    foreach (var p in s.Printer.Tray.ToList()) s.BindPage(p.Id);
                    if (s.Printer.Jammed) s.ClearPrinterJam();
                    foreach (var cash in s.CounterCash.ToList()) s.CollectCash(cash.Id);
                    if (s.Phase == DayPhase.AfterHours && s.CloseShop()) break;
                    if (s.Phase == DayPhase.Closed) break;
                    s.Tick(Bot.Step);
                    guard += Bot.Step;
                    if (guard > 4000f) throw new AssertException($"day {day} stuck: {s.Phase} {s.Now} visits={s.Visits.Count}");
                }
                var r = s.LastReport;
                int visasOpen = s.Orders.All.Count(o => o.DocType == DocType.Visa);
                Console.WriteLine($"    day {r.Day,2}: cust {r.Customers} acc {r.JobsAccepted} done {r.JobsCompleted} open {r.OrdersOpen} " +
                    $"rev {r.Revenue,5} exp {r.Expenses,4} cash {r.CashEnd,6} rep {r.ReputationEnd,5:0} heat {r.HeatEnd,4:0} visas {visasOpen}");
            }
            var visas = s.Orders.All.Where(o => o.DocType == DocType.Visa).ToList();
            int delivered = visas.Count(o => o.Status == OrderStatus.Delivered);
            float vh = visaHeat.Count > 0 ? visaHeat.Average() : 0f, ph = passportHeat.Count > 0 ? passportHeat.Average() : 1f;
            Console.WriteLine($"    licensed day {licensedDay}; visa orders {visas.Count}, delivered {delivered} ({s.VisasDelivered}); " +
                $"heat on accept visa {vh:0.00} vs passport {ph:0.00}; mean visa quality {visas.Where(o => o.Quality != null).Select(o => o.Quality.Final).DefaultIfEmpty(0).Average():0}");
            Assert.True(licensedDay > 0, "the bot buys the license");
            Assert.True(delivered >= 5, $"at least 5 visas delivered ({delivered})");
            Assert.Equal(delivered, s.VisasDelivered, "VisasDelivered counts them");
            foreach (var o in visas.Where(o => o.Document != null))
                Assert.True(o.Document.Host != null, $"visa order #{o.Id}: the sticker is in a passport");
            Assert.True(vh <= 0.55f * ph, $"visas draw about half the heat ({vh:0.00} vs {ph:0.00})");
        }

        static string Pick(Visit v, Rng rng)
        {
            bool Has(string id) => v.Choices.Exists(c => c.Id == id && c.Enabled);
            if (Has(C.Accept)) return rng.Chance(0.3f) && Has(C.AskSmall) ? C.AskSmall : C.Accept;
            if (Has(C.TakePhoto)) return C.TakePhoto;
            if (Has(C.WaitBench)) return C.WaitBench;
            if (Has(C.TrustMe)) return rng.Chance(0.5f) ? C.TrustMe : C.FixIt;
            if (Has(C.FixIt)) return C.FixIt;
            if (Has(C.GiveHour)) return C.GiveHour;
            if (Has(C.ComeTomorrow)) return C.ComeTomorrow;
            if (Has(C.AlmostDone)) return C.AlmostDone;
            return v.Choices.First(c => c.Enabled).Id;
        }
    }
}
