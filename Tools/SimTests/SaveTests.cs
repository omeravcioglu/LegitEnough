using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using LegitEnough.Sim;
using C = LegitEnough.Sim.GameSession.ChoiceIds;

namespace LegitEnough.SimTests
{
    /// <summary>
    /// Save/load (M1). The core promise: a campaign saved and loaded into a fresh session continues
    /// exactly as the original does: same customers, same dice, same money. Checked three ways:
    /// a reflection digest of every field of the session right after loading (catches a field the
    /// save forgot, including ones added later), the same digest after more days of identical bot
    /// play in both, and the next random numbers. Saves at night, in the morning and in a quiet
    /// moment of the open day (an empty shop) are all covered.
    /// </summary>
    public static class SaveTests
    {
        const ulong Seed = 4242;

        // ------------------------------------------------------------------ tests

        public static void Save_ResumeIsDeterministic()
        {
            var a = new GameSession(Seed);
            var trackerA = new AchievementTracker(a);
            var bot = new SaveBot(77);
            for (int day = 1; day <= 8; day++)
            {
                if (day > 1) a.StartNextDay();
                bot.PlayDay(a);
            }
            Settle(a);
            Assert.Equal(DayPhase.Closed, a.Phase, "saved at night");
            string text = SaveCodec.Write(a, "test", new DateTime(2026, 11, 30, 21, 0, 0, DateTimeKind.Utc));
            Assert.True(SaveCodec.RoundTrips(text, out string problem), "save text round-trips: " + problem);

            var b = SaveCodec.Read(text, out var summary);
            var trackerB = new AchievementTracker(b);
            Assert.Equal(8, summary.Day, "summary day");
            Assert.Equal(a.Ledger.Cash, summary.Cash, "summary cash");
            AssertSameState(a, b, "right after loading the night save");
            Assert.True(trackerA.Fired.OrderBy(x => x).SequenceEqual(trackerB.Fired.OrderBy(x => x)), "tracker remembers what it reported");

            var botB = bot.Clone();
            for (int day = 9; day <= 13; day++)
            {
                a.StartNextDay();
                b.StartNextDay();
                bot.PlayDay(a);
                botB.PlayDay(b);
                AssertSameState(a, b, $"end of day {day} after resuming");
            }
            AssertSameRng(a, b);
            Assert.True(trackerA.Fired.OrderBy(x => x).SequenceEqual(trackerB.Fired.OrderBy(x => x)),
                "the tracker reports the same achievements: " + string.Join(",", trackerA.Fired.Except(trackerB.Fired)) + " / " + string.Join(",", trackerB.Fired.Except(trackerA.Fired)));
            Console.WriteLine($"    day 13 after resume: cash {a.Ledger.Cash}, rep {a.Standing.Reputation:0}, orders {a.Orders.All.Count}, save {text.Length / 1024} KB at day 8");
        }

        /// <summary>The morning card (before the sign flips) and an empty shop mid-day both resume exactly.</summary>
        public static void Save_MorningAndMidDayResume()
        {
            var a = new GameSession(Seed + 1);
            var bot = new SaveBot(91);
            for (int day = 1; day <= 6; day++)
            {
                if (day > 1) a.StartNextDay();
                bot.PlayDay(a);
            }

            // Morning of day 7: news is out, the walk-ins are planned, the sign still says CLOSED.
            a.StartNextDay();
            Bot.Tick(a, 3f);
            Assert.Equal(DayPhase.Morning, a.Phase, "morning");
            var b = Reload(a, "morning");
            var botB = bot.Clone();
            AssertSameState(a, b, "morning save");

            // Day 7: play until the shop is empty in the open day, save there, then finish in both.
            bool saved = false;
            GameSession c = null;
            SaveBot botC = null;
            bot.PlayDay(a, s =>
            {
                if (saved || s.Phase != DayPhase.Open || s.Clock.Minute < Balance.OpenMinute + 120 || s.Visits.Count > 0 || s.ActivePhoto != null) return;
                Assert.True(s.CanSave(), "an empty open shop can save");
                c = Reload(s, "mid-day");
                botC = bot.Clone();
                AssertSameState(s, c, "mid-day save");
                saved = true;
            });
            botB.PlayDay(b);
            AssertSameState(a, b, "end of day 7 from the morning save");
            Assert.True(saved, "found a quiet moment on day 7 to save");
            botC.PlayDay(c, resume: true);
            AssertSameState(a, c, "end of day 7 from the mid-day save");

            for (int day = 8; day <= 12; day++)
            {
                a.StartNextDay();
                b.StartNextDay();
                c.StartNextDay();
                bot.PlayDay(a);
                botB.PlayDay(b);
                botC.PlayDay(c);
            }
            AssertSameState(a, b, "day 12 (morning save)");
            AssertSameState(a, c, "day 12 (mid-day save)");
            AssertSameRng(a, b, c);
        }

        /// <summary>Saving and loading every night for 15 days ends exactly where the unbroken campaign does.</summary>
        public static void Save_EveryNightChain()
        {
            var a = new GameSession(Seed + 2);
            var c = new GameSession(Seed + 2);
            var botA = new SaveBot(5);
            var botC = new SaveBot(5);
            int bytes = 0;
            for (int day = 1; day <= 15; day++)
            {
                if (day > 1)
                {
                    a.StartNextDay();
                    c.StartNextDay();
                }
                botA.PlayDay(a);
                botC.PlayDay(c);
                Settle(a);
                Settle(c);
                string text = SaveCodec.Write(c, "test", DateTime.UtcNow);
                bytes = text.Length;
                c = SaveCodec.Read(text);
            }
            AssertSameState(a, c, "after 15 nightly save/load cycles");
            AssertSameRng(a, c);
            Console.WriteLine($"    day 15: save {bytes / 1024} KB, cash {a.Ledger.Cash}, rep {a.Standing.Reputation:0}");
        }

        /// <summary>The demo never saves; a busy shop can't save; bad files fail with a reason, never a crash.</summary>
        public static void Save_RefusalsAndBadFiles()
        {
            var demo = new GameSession(1, GameRules.Demo());
            Assert.True(!demo.CanSave(out string why) && why.Length > 0, "the demo doesn't save");
            Assert.True(Throws<InvalidOperationException>(() => SaveCodec.Write(demo, "t", DateTime.UtcNow)), "writing a demo save throws");

            var s = new GameSession(Seed + 3);
            Assert.True(s.CanSave(), "Day 1 morning can save");
            s.OpenShop();
            Bot.TickUntil(s, () => s.Visits.Count > 0, 600f, "Samir walks in");
            Assert.True(!s.CanSave(out why) && why.Length > 0, "a customer inside blocks saving: " + why);
            Assert.True(Throws<InvalidOperationException>(() => SaveCodec.Write(s, "t", DateTime.UtcNow)), "writing with a customer inside throws");

            var fresh = new GameSession(Seed + 4);
            string text = SaveCodec.Write(fresh, "1.0.0", DateTime.UtcNow);
            Assert.True(Throws<SaveFormatException>(() => SaveCodec.Read(text.Substring(0, text.Length / 2))), "a truncated file is a SaveFormatException");
            Assert.True(Throws<SaveFormatException>(() => SaveCodec.Read("")), "an empty file is a SaveFormatException");
            Assert.True(Throws<SaveFormatException>(() => SaveCodec.Read("{\"hello\":1}")), "a foreign file is a SaveFormatException");
            string newer = text.Replace("\"version\":" + SaveCodec.Version, "\"version\":" + (SaveCodec.Version + 1));
            Assert.True(Throws<SaveFormatException>(() => SaveCodec.Read(newer)), "a newer format is refused");
            string broken = text.Replace("\"rng\":", "\"rnx\":");
            Assert.True(Throws<SaveFormatException>(() => SaveCodec.Read(broken)), "a missing part is a SaveFormatException");

            var meta = SaveCodec.ReadSummary(SaveCodec.WriteSummary(SaveCodec.Summarize(fresh, "1.0.0", new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc))));
            Assert.Equal(1, meta.Day, "meta day");
            Assert.Equal("1.0.0", meta.GameVersion, "meta version");
            Assert.Equal("2026-01-02T03:04:05Z", meta.SavedAtUtc, "meta time");
            Assert.Equal(meta.Day, SaveCodec.ReadSummary(text).Day, "the .sav carries the same summary");

            // Text with every awkward character survives.
            var t = new GameSession(Seed + 5);
            t.Inbox.Schedule(new Message { ArrivesAt = new GameTime(1, 0), From = "Ç\"\\\n\t\u0001é€", Subject = "x", Body = "y" });
            Bot.Tick(t, 0.2f);
            var back = SaveCodec.Read(SaveCodec.Write(t, "t", DateTime.UtcNow));
            Assert.True(back.Inbox.Messages.Any(m => m.From == "Ç\"\\\n\t\u0001é€"), "escaped text comes back");
        }

        // ------------------------------------------------------------------ helpers (shared with other test files)

        /// <summary>Every field of the session as one text (reflection digest, private fields included). Equal text = equal state.</summary>
        internal static string Digest(GameSession s) => string.Join("\n", StateDigest.Lines(s));

        /// <summary>Saves, checks the text round-trips, and loads it into a fresh session.</summary>
        internal static GameSession RoundTrip(GameSession s) => Reload(s, "round trip");

        /// <summary>Throws with the first differing line when two sessions' digests differ.</summary>
        internal static void AssertSame(GameSession a, GameSession b, string when) => AssertSameState(a, b, when);

        static GameSession Reload(GameSession s, string what)
        {
            string text = SaveCodec.Write(s, "test", DateTime.UtcNow);
            Assert.True(SaveCodec.RoundTrips(text, out string problem), what + " save round-trips: " + problem);
            return SaveCodec.Read(text);
        }

        /// <summary>Lets customers who just left drop out of the list (they're never saved).</summary>
        static void Settle(GameSession s)
        {
            if (s.Visits.Count > 0) s.Tick(Bot.Step);
            Assert.True(s.Visits.Count == 0, "the shop is empty");
        }

        static bool Throws<T>(Action a) where T : Exception
        {
            try
            {
                a();
                return false;
            }
            catch (T)
            {
                return true;
            }
        }

        static void AssertSameRng(GameSession a, params GameSession[] others)
        {
            for (int i = 0; i < 8; i++)
            {
                uint expected = a.Rng.NextUInt();
                foreach (var b in others) Assert.Equal(expected, b.Rng.NextUInt(), $"next random number #{i}");
            }
        }

        static void AssertSameState(GameSession a, GameSession b, string when)
        {
            var da = StateDigest.Lines(a);
            var db = StateDigest.Lines(b);
            int n = Math.Min(da.Count, db.Count);
            for (int i = 0; i < n; i++)
                if (da[i] != db[i]) throw new AssertException($"{when}: state differs at line {i}:\n      original: {Cut(da[i])}\n      loaded:   {Cut(db[i])}");
            if (da.Count != db.Count)
                throw new AssertException($"{when}: state has {da.Count} vs {db.Count} lines; first extra: {Cut(da.Count > n ? da[n] : db[n])}");
        }

        static string Cut(string s) => s.Length > 300 ? s.Substring(0, 300) + "..." : s;
    }

    /// <summary>
    /// Every field of a session, walked by reflection (private ones included) into "path = value"
    /// lines. Object identity is part of it: an object met again prints as a back-reference, so a
    /// handbook that is the same object as the current rules must stay the same object after loading.
    /// Skipped: the achievement observer, queued presentation events and delegates.
    /// </summary>
    public static class StateDigest
    {
        static readonly HashSet<string> SkipFields = new HashSet<string>
        {
            "<Achievements>k__BackingField", "_events", "_savedTracker",
        };

        public static List<string> Lines(GameSession s)
        {
            var lines = new List<string>();
            var ids = new Dictionary<object, int>(ReferenceComparer.Instance);
            Walk("s", s, lines, ids, 0);
            return lines;
        }

        static void Walk(string path, object o, List<string> lines, Dictionary<object, int> ids, int depth)
        {
            if (depth > 40) throw new AssertException("digest too deep at " + path);
            if (o == null)
            {
                lines.Add(path + " = null");
                return;
            }
            var t = o.GetType();
            if (o is Delegate) return;
            if (t.IsPrimitive || o is string || o is decimal || t.IsEnum)
            {
                lines.Add(path + " = " + Scalar(o));
                return;
            }
            if (o is DateTime dt)
            {
                lines.Add(path + " = " + dt.Ticks.ToString(CultureInfo.InvariantCulture));
                return;
            }
            if (!t.IsValueType)
            {
                if (ids.TryGetValue(o, out int id))
                {
                    lines.Add(path + " = #" + id);
                    return;
                }
                ids[o] = ids.Count + 1;
            }
            if (o is IDictionary dict)
            {
                lines.Add(path + " : " + t.Name + "[" + dict.Count + "]");
                int i = 0;
                foreach (DictionaryEntry kv in dict)
                {
                    Walk(path + "{" + i + "}.key", kv.Key, lines, ids, depth + 1);
                    Walk(path + "{" + i + "}.val", kv.Value, lines, ids, depth + 1);
                    i++;
                }
                return;
            }
            if (o is IEnumerable seq && !(o is string))
            {
                int i = 0;
                var items = new List<object>();
                foreach (var item in seq) items.Add(item);
                lines.Add(path + " : " + t.Name + "[" + items.Count + "]");
                foreach (var item in items) Walk(path + "[" + i++ + "]", item, lines, ids, depth + 1);
                return;
            }
            for (var type = t; type != null && type != typeof(object); type = type.BaseType)
            {
                foreach (var f in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (SkipFields.Contains(f.Name)) continue;
                    if (typeof(Delegate).IsAssignableFrom(f.FieldType)) continue;
                    Walk(path + "." + f.Name, f.GetValue(o), lines, ids, depth + 1);
                }
            }
        }

        static string Scalar(object o) => o switch
        {
            float f => f.ToString("R", CultureInfo.InvariantCulture),
            double d => d.ToString("R", CultureInfo.InvariantCulture),
            string s => "\"" + s + "\"",
            IFormattable x => x.ToString(null, CultureInfo.InvariantCulture),
            _ => o.ToString(),
        };

        sealed class ReferenceComparer : IEqualityComparer<object>
        {
            public static readonly ReferenceComparer Instance = new ReferenceComparer();
            public new bool Equals(object x, object y) => ReferenceEquals(x, y);
            public int GetHashCode(object o) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(o);
        }
    }

    /// <summary>
    /// The 20-day bot's player, with its own dice and memory held in an object so a run can be
    /// cloned at the save point: the original and the loaded campaign then get identical players.
    /// </summary>
    public sealed class SaveBot
    {
        public readonly Rng Rng;
        public readonly HashSet<int> PrintedFor = new HashSet<int>();

        public SaveBot(ulong seed)
        {
            Rng = new Rng(seed);
        }

        public SaveBot Clone()
        {
            var b = new SaveBot(0);
            b.Rng.CopyStateFrom(Rng);
            b.PrintedFor.UnionWith(PrintedFor);
            return b;
        }

        /// <summary>
        /// Opens the shop and works until the report. <paramref name="everyTick"/> runs right before each
        /// tick; <paramref name="resume"/> picks up a day saved at that point (it starts with the tick).
        /// </summary>
        public void PlayDay(GameSession s, Action<GameSession> everyTick = null, bool resume = false)
        {
            if (!resume)
            {
                s.OpenShop();
                foreach (var c in s.CountryList)
                    if (!c.Owned && s.Standing.Reputation >= c.Spec.UnlockReputation && s.Ledger.Cash > c.Spec.HandbookPrice + 300)
                        s.BuyHandbook(c.Id);
                Bot.BuyVisaLicenseWhenReady(s);
                foreach (var e in EquipmentCatalog.All)
                    if (s.Equipment[e.Slot].Tier + 1 == e.Tier && s.Ledger.Cash > s.PriceOf(e) + 1500)
                        s.BuyEquipment(e.Id);
            }
            else
            {
                s.Tick(Bot.Step);
            }

            float guard = 0f;
            while (true)
            {
                foreach (var v in s.Visits.ToArray())
                {
                    if (v.Phase == VisitPhase.Choosing)
                    {
                        s.Choose(v.Id, Pick(v));
                    }
                    else if (v.Phase == VisitPhase.PhotoSitting && !v.Moving && s.ActivePhoto == null && !v.IsTalking)
                    {
                        Bot.TakeGoodPhoto(s, v, careful: Rng.Chance(0.8f));
                        if (!s.FinishPhotoSitting(v.Id)) throw new AssertException("could not finish sitting after keeping a photo");
                    }
                    else if ((v.Phase == VisitPhase.AwaitingHandover && !v.Moving)
                             || (v.Phase == VisitPhase.Waiting && !v.Moving && v.Order != null && s.CounterVisit == null))
                    {
                        var doc = s.DeskDocuments.Find(dd => dd.OrderId == v.Order.Id);
                        if (doc != null) s.GiveDocument(v.Id, doc.Id);
                    }
                }
                foreach (var o in s.Orders.Open().ToList())
                {
                    if (o.Status != OrderStatus.InProduction || PrintedFor.Contains(o.Id)) continue;
                    var photo = s.Photos.ForCustomer(o.CustomerId).LastOrDefault();
                    if (photo == null) continue;
                    Bot.FillPerfect(s, o, photo);
                    if (Rng.Chance(0.2f)) o.Draft.Set(DocField.Surname, o.Draft.Get(DocField.Surname) + "X");
                    s.PrintDraft(o.Id);
                    PrintedFor.Add(o.Id);
                }
                foreach (var p in s.Printer.Tray.ToList()) s.BindPage(p.Id);
                if (s.Printer.Jammed) s.ClearPrinterJam();
                foreach (var cash in s.CounterCash.ToList()) s.CollectCash(cash.Id);

                if (s.Phase == DayPhase.AfterHours && s.CloseShop()) break;
                if (s.Phase == DayPhase.Closed) break;
                everyTick?.Invoke(s);
                s.Tick(Bot.Step);
                guard += Bot.Step;
                if (guard > 4000f) throw new AssertException($"day {s.Day} stuck: {s.Phase} {s.Now}");
            }
        }

        string Pick(Visit v)
        {
            bool Has(string id) => v.Choices.Exists(c => c.Id == id && c.Enabled);
            if (Has(C.Accept)) return Rng.Chance(0.3f) && Has(C.AskSmall) ? C.AskSmall : C.Accept;
            if (Has(C.TakePhoto)) return C.TakePhoto;
            if (Has(C.WaitBench)) return C.WaitBench;
            if (Has(C.TrustMe)) return Rng.Chance(0.5f) ? C.TrustMe : C.FixIt;
            if (Has(C.FixIt)) return C.FixIt;
            if (Has(C.GiveHour)) return C.GiveHour;
            if (Has(C.ComeTomorrow)) return C.ComeTomorrow;
            if (Has(C.AlmostDone)) return C.AlmostDone;
            return v.Choices.First(c => c.Enabled).Id;
        }
    }
}
