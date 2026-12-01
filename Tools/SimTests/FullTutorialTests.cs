using System;
using System.Linq;
using LegitEnough.Sim;
using C = LegitEnough.Sim.GameSession.ChoiceIds;

namespace LegitEnough.SimTests
{
    /// <summary>
    /// The full game's guided Day 1 (M9, Tools/Release/specs/spec_platform_onboarding.md 1.2 and 5), the
    /// rules defaults, and the save follow-ups of wave 2 (format 2, visas, the tutorial and campaign saves).
    /// </summary>
    public static class FullTutorialTests
    {
        public static (string, Action)[] Register =
        {
            ("Full_DefaultRulesUnchanged", Full_DefaultRulesUnchanged),
            ("Full_TutorialDayOne", Full_TutorialDayOne),
            ("Save_VisaOrderAtNight", Save_VisaOrderAtNight),
            ("Save_FormatOneStillLoads", Save_FormatOneStillLoads),
            ("Save_CampaignRoundTrip", Save_CampaignRoundTrip),
        };

        static string Ids(Visit v) => string.Join(",", v.Choices.Select(c => c.Id));

        // ------------------------------------------------------------------ rules

        /// <summary>new GameSession(seed) is exactly GameRules.Full(false): same 20 days, field for field.</summary>
        public static void Full_DefaultRulesUnchanged()
        {
            var a = new GameSession(2024);
            var b = new GameSession(2024, GameRules.Full(false));
            var botA = new SaveBot(77);
            var botB = new SaveBot(77);
            for (int day = 1; day <= 20; day++)
            {
                if (day > 1)
                {
                    a.StartNextDay();
                    b.StartNextDay();
                }
                botA.PlayDay(a);
                botB.PlayDay(b);
                SaveTests.AssertSame(a, b, $"day {day}");
            }
            var rules = GameRules.Full();
            Assert.True(!rules.Tutorial && rules.Visas && !rules.Campaign && !rules.EasyBook, "Full(): the sandbox");
            var demo = GameRules.Demo();
            Assert.True(demo.Tutorial && !demo.Visas && demo.IsDemo, "Demo(): guided, no visas");
            var camp = GameRules.FullCampaign(true, true);
            Assert.True(camp.Campaign && camp.EasyBook && camp.Tutorial && camp.Visas && !camp.IsDemo, "FullCampaign(true, true)");
            Console.WriteLine($"    20 days identical; day 20 cash {a.Ledger.Cash}, rep {a.Standing.Reputation:0}, visas {a.VisasDelivered}");
        }

        // ------------------------------------------------------------------ guided Day 1

        public static void Full_TutorialDayOne()
        {
            // The guided day is the same for every seed; a seed whose Day 2 brings walk-ins shows the full replies after.
            for (ulong seed = 34; seed < 44; seed++)
                if (GuidedDayOne(seed)) return;
            throw new AssertException("no seed in 34-43 had a walk-in on Day 2");
        }

        static bool GuidedDayOne(ulong seed)
        {
            var s = new GameSession(seed, GameRules.Full(true));
            Assert.True(!s.IsDemo && s.TutorialActive, "full game, guided Day 1");
            Assert.True(s.Printer.ForceJamNextPage, "the first print will jam");
            Assert.True(s.Director.Upcoming.All(a => a.Kind == ArrivalKind.Story && a.Beat?.BeatId == StoryCast.SamirBeatId),
                "Day 1's only arrival is Samir's story beat");
            Assert.True(!s.CanSave(out string saveWhy) && saveWhy.Length > 0, "the guided day doesn't save: " + saveWhy);

            s.OpenShop();
            Assert.True(!s.CanCloseShop(out string why), "can't close before he comes");
            Assert.Equal("Not yet. Your first customer is on his way.", why, "close refusal");
            Assert.True(!s.CloseShop(), "CloseShop refused");

            var v = Bot.WaitForChoice(s, C.Accept, 300f);
            Assert.Equal(StoryCast.SamirId, v.Customer.Id, "Samir first");
            Assert.Equal("accept,ask_small", Ids(v), "first offer: take it or ask once");
            s.Choose(v.Id, C.Accept);
            Bot.WaitForChoice(s, C.TakePhoto, 60f);

            // Out of patience: he grumbles but stays.
            v.Patience = -10f;
            Bot.Tick(s, 5f);
            Assert.True(!v.Leaving && s.Visits.Contains(v), "Samir never storms out of the guided day");

            s.Choose(v.Id, C.TakePhoto);
            Bot.TickUntil(s, () => v.Phase == VisitPhase.PhotoSitting && !v.Moving, 30f, "seated");
            var photo = Bot.TakeGoodPhoto(s, v);
            Assert.True(s.FinishPhotoSitting(v.Id), "gets up");
            Bot.TickUntil(s, () => v.Phase == VisitPhase.Waiting && !v.Moving, 60f, "bench");

            // The clock holds just before closing while he's still in the shop.
            float now = s.Clock.Minute;
            s.Clock.Minute = Balance.CloseMinute - 20;
            Bot.Tick(s, 2f);
            Assert.True(s.Clock.Minute <= Balance.CloseMinute - 30 + 0.01f, $"the guided clock holds ({s.Now})");
            s.Clock.Minute = now;

            Bot.FillPerfect(s, v.Order, photo);
            var page = s.PrintDraft(v.Order.Id);
            Bot.TickUntil(s, () => s.Printer.Jammed, 30f, "the first page jams");
            Assert.Near(0.4f, s.Printer.Progress, 0.001f, "at 40%");
            Assert.True(s.Printer.SafeJam, "the teaching jam");
            s.ClearPrinterJam();
            Bot.TickUntil(s, () => s.Printer.Tray.Exists(p => p.Id == page.Id), 60f, "page in the tray");
            Assert.True(!page.Smudged, "the teaching jam never smudges");
            var doc = s.BindPage(page.Id);
            Assert.True(s.GiveDocument(v.Id, doc.Id), "hand over");
            Bot.TickUntil(s, () =>
            {
                if (v.Phase == VisitPhase.Choosing && v.Choices.Count > 0) s.Choose(v.Id, v.Choices[0].Id);
                return s.CounterCash.Count > 0;
            }, 120f, "paid");
            foreach (var c in s.CounterCash.ToList()) s.CollectCash(c.Id);
            Bot.TickUntil(s, () => s.Visits.Count == 0, 120f, "Samir leaves");
            Assert.True(s.CloseShop(), "close once he's been");
            Assert.True(s.CanSave(), "the guided day saves at night");

            s.StartNextDay();
            Assert.True(!s.TutorialActive, "Day 2 isn't guided");
            Assert.True(!s.Printer.ForceJamNextPage, "no scripted jam on Day 2");
            Assert.True(s.CanSave(), "Day 2 saves");
            if (!s.Director.Upcoming.Any(a => a.Kind == ArrivalKind.NewJob && a.At.Day == 2)) return false;
            s.OpenShop();
            var w = Bot.WaitForChoice(s, C.Accept, 900f);
            Assert.Equal("accept,ask_small,ask_big,decline", Ids(w), "the full reply set is back");
            Console.WriteLine($"    seed {seed}: guided Day 1 done, Day 2 walk-in {w.Customer.FirstName} with every reply");
            return true;
        }

        // ------------------------------------------------------------------ saves (R13)

        /// <summary>A licensed visa session with a half-done visa order (printed, not affixed) saved at night.</summary>
        public static void Save_VisaOrderAtNight()
        {
            var a = new GameSession(5151);
            Assert.True(a.CloseShop(), "close day 1");
            a.StartNextDay();
            a.DebugGrant(20000, 150f);
            Assert.True(a.BuyVisaLicense(), "license");
            a.Director.DropAll(x => x.Kind == ArrivalKind.NewJob || x.Kind == ArrivalKind.Story);
            a.InjectNews(new NewsItem { Effect = NewsEffect.VisaBacklog, CountryId = Countries.France, Days = 5, Magnitude = 1.5f, Headline = "BACKLOG" });
            a.InjectNews(new NewsItem { Effect = NewsEffect.RuleChange, CountryId = Countries.Germany, VisaRule = true, Headline = "VISA RULES" });
            a.DebugForceNextRequest(DocType.Visa, Countries.France);
            a.DebugSpawnWalkIn();
            var v = a.Visits.Last();
            Bot.TickUntil(a, () => v.Phase == VisitPhase.Choosing, 120f, "offer");
            a.Choose(v.Id, C.Accept);
            Bot.TickUntil(a, () => v.Phase == VisitPhase.Choosing && v.Choices.Exists(c => c.Id == C.TakePhoto), 60f, "photo offer");
            a.Choose(v.Id, C.TakePhoto);
            Bot.TickUntil(a, () => v.Phase == VisitPhase.PhotoSitting && !v.Moving, 30f, "seated");
            var photo = Bot.TakeGoodPhoto(a, v);
            Assert.True(a.FinishPhotoSitting(v.Id), "gets up");
            Bot.FillPerfectVisa(a, v.Order, photo);
            var o = v.Order;
            // Print it and let them go home: the sticker waits in the tray overnight.
            a.PrintDraft(o.Id);
            Bot.TickUntil(a, () =>
            {
                if (a.Printer.Jammed) a.ClearPrinterJam();
                return a.Printer.Tray.Count > 0;
            }, 120f, "sticker printed");
            // Skip to closing: the bench customer becomes a pickup for tomorrow and goes home.
            Bot.TickUntil(a, () => v.Phase == VisitPhase.Waiting && !v.Moving, 60f, "bench");
            a.Clock.Minute = Balance.CloseMinute - 0.5f;
            Bot.TickUntil(a, () => a.Phase == DayPhase.AfterHours && a.Visits.Count == 0, 600f, "closing time, shop empty");
            Assert.True(a.CloseShop(), "close");
            Assert.True(o.IsOpen && o.Host != null && a.Printer.Tray.Count > 0, "a half-done visa order is open at night");

            string text = SaveCodec.Write(a, "test", DateTime.UtcNow);
            Assert.True(text.Contains("\"host\"") && text.Contains("\"visas\""), "visa state is in the save");
            var b = SaveTests.RoundTrip(a);
            SaveTests.AssertSame(a, b, "visa session right after loading");
            Assert.True(b.VisaLicensed && b.Orders.Get(o.Id).Host != null, "license and host come back");

            var botA = new SaveBot(3);
            var botB = new SaveBot(3);
            for (int day = 0; day < 4; day++)
            {
                a.StartNextDay();
                b.StartNextDay();
                botA.PlayDay(a);
                botB.PlayDay(b);
                SaveTests.AssertSame(a, b, $"night {day + 1} after loading");
            }
            Console.WriteLine($"    after 4 more days: visas {a.VisasDelivered}, cash {a.Ledger.Cash}, save {text.Length / 1024} KB");
        }

        /// <summary>A wave-1 save (format 1, no visa or campaign members) still loads; Tutorial is forced off.</summary>
        public static void Save_FormatOneStillLoads()
        {
            var a = new GameSession(6161);
            var bot = new SaveBot(9);
            for (int day = 1; day <= 3; day++)
            {
                if (day > 1) a.StartNextDay();
                bot.PlayDay(a);
            }
            string text = SaveCodec.Write(a, "0.9.2", DateTime.UtcNow);
            // Make it look like 0.9.2 wrote it: format 1, Tutorial true, no visa members anywhere.
            string old = text.Replace("\"version\":" + SaveCodec.Version, "\"version\":1")
                .Replace("\"Tutorial\":false", "\"Tutorial\":true");
            old = StripMember(old, "visas");
            old = StripMember(old, "visa");
            Assert.True(!old.Contains("\"visa\":") && old.Contains("\"version\":1"), "a format-1 text");
            var b = SaveCodec.Read(old);
            Assert.True(!b.Rules.Tutorial && !b.TutorialActive, "format 1 loads with Tutorial off");
            Assert.True(b.Country(Countries.France).Spec.Visa != null, "this version's visa specs fill in");
            Assert.True(ReferenceEquals(b.Country(Countries.France).Spec, b.Country(Countries.France).HandbookSpec), "the handbook is still the current rules");
            Assert.True(!b.VisaLicensed && b.VisasDelivered == 0, "no license yet");
            b.StartNextDay();
            bot.PlayDay(b);
            Assert.Equal(4, b.Day, "plays on");
        }

        /// <summary>Removes every member named <paramref name="key"/> (object, array or scalar value) from JSON text.</summary>
        static string StripMember(string json, string key)
        {
            string needle = "\"" + key + "\":";
            int i;
            while ((i = json.IndexOf(needle, StringComparison.Ordinal)) >= 0)
            {
                int j = i + needle.Length;
                int depth = 0;
                bool str = false;
                for (; j < json.Length; j++)
                {
                    char ch = json[j];
                    if (str)
                    {
                        if (ch == '\\') j++;
                        else if (ch == '"') str = false;
                        continue;
                    }
                    if (ch == '"') str = true;
                    else if (ch == '{' || ch == '[') depth++;
                    else if (ch == '}' || ch == ']')
                    {
                        if (depth == 0) break;
                        depth--;
                        if (depth == 0) { j++; break; }
                    }
                    else if (ch == ',' && depth == 0) break;
                }
                int start = i;
                if (j < json.Length && json[j] == ',') j++;
                else if (start > 0 && json[start - 1] == ',') start--;
                json = json.Substring(0, start) + json.Substring(j);
            }
            return json;
        }

        /// <summary>A campaign session round-trips (W1's campaign hooks fill in its state).</summary>
        public static void Save_CampaignRoundTrip()
        {
            var a = new GameSession(7171, GameRules.FullCampaign(false, false));
            Assert.True(a.IsCampaign, "a campaign");
            var bot = new SaveBot(13);
            for (int day = 1; day <= 8; day++)
            {
                if (day > 1) a.StartNextDay();
                bot.PlayDay(a);
                if (a.Phase != DayPhase.Closed) break;
            }
            var summary = SaveCodec.Summarize(a, "test", DateTime.UtcNow);
            Assert.True(summary.Line1.Length > 0, "a campaign summary has CONTINUE lines: " + summary.Line1 + " / " + summary.Line2);
            var b = SaveTests.RoundTrip(a);
            SaveTests.AssertSame(a, b, "campaign right after loading");
            var botB = bot.Clone();
            for (int day = 0; day < 3; day++)
            {
                a.StartNextDay();
                b.StartNextDay();
                if (a.Phase == DayPhase.Closed) break;
                bot.PlayDay(a);
                botB.PlayDay(b);
                SaveTests.AssertSame(a, b, $"campaign night {day + 1} after loading");
            }
        }
    }
}
