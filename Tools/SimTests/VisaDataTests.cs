using System;
using System.Collections.Generic;
using System.Linq;
using LegitEnough.Sim;

namespace LegitEnough.SimTests
{
    /// <summary>Visa content and scoring (Tools/Release/specs/spec_visas.md 7.1 items 1, 3, 7a).</summary>
    public static class VisaDataTests
    {
        public static (string, Action)[] Register =
        {
            ("Visa_SpecsValid", Visa_SpecsValid),
            ("Visa_EvaluatorScoresErrors", Visa_EvaluatorScoresErrors),
            ("Visa_RuleChangeData", Visa_RuleChangeData),
        };

        static readonly int[] Validities = { 1, 3, 6, 12, 24 };
        static readonly string[] VisaCountries =
            { Countries.France, Countries.Germany, Countries.UnitedKingdom, Countries.UnitedStates, Countries.Japan, Countries.Emirates };

        public static void Visa_SpecsValid()
        {
            var all = Countries.CreateAll();
            foreach (var c in all)
            {
                bool issues = VisaCountries.Contains(c.Id);
                Assert.Equal(issues, c.Visa != null, $"{c.Id} visa work");
                if (c.Visa != null) CheckSpec(c.Id, c.Visa);
            }

            // Clone is deep: a news change on a copy never reaches the original.
            var fr = all.First(c => c.Id == Countries.France);
            var copy = fr.Clone();
            copy.Visa.Classes[0].ValidityMonths = 24;
            copy.Visa.Classes[0].Purposes[0] = VisaPurpose.Work;
            copy.Visa.Photo.Backdrop = Backdrop.Red;
            copy.Visa.Notes[0] = "changed";
            Assert.Equal(3, fr.Visa.Classes[0].ValidityMonths, "original validity untouched");
            Assert.Equal(VisaPurpose.Tourism, fr.Visa.Classes[0].Purposes[0], "original purposes untouched");
            Assert.Equal(Backdrop.White, fr.Visa.Photo.Backdrop, "original visa photo untouched");
            Assert.True(fr.Visa.Notes[0] != "changed", "original notes untouched");

            // Every motivation maps to a purpose, and the visa photo differs from the passport somewhere for the
            // countries the design calls out.
            foreach (Motivation m in Enum.GetValues(typeof(Motivation))) _ = Visas.PurposeOf(m);
            Assert.Equal(VisaPurpose.Tourism, Visas.PurposeOf(Motivation.EscapingDebt), "escaping debt writes 'holiday'");
            Assert.Equal(VisaPurpose.Family, Visas.PurposeOf(Motivation.Relationship), "relationship is family");
            foreach (var id in new[] { Countries.France, Countries.Germany, Countries.Emirates })
            {
                var c = all.First(x => x.Id == id);
                Assert.True(c.Visa.Photo.Backdrop != c.Photo.Backdrop, $"{id}: the visa backdrop differs from the passport's");
            }
            var us = all.First(x => x.Id == Countries.UnitedStates);
            Assert.True(us.Photo.SmileAllowed && !us.Visa.Photo.SmileAllowed, "US: no smile on the visa");
            var uk = all.First(x => x.Id == Countries.UnitedKingdom);
            Assert.True(uk.Visa.DateFormat != uk.Passport.DateFormat, "UK: visa dates differ from passport dates");

            // Handbook pages come from the same specs.
            foreach (var c in all.Where(x => x.Visa != null))
            {
                var page = Handbook.Visa(c);
                Assert.True(page.Lines.Exists(l => l.Label == "DATE FORMAT" && l.Value == Labels.Pattern(c.Visa.DateFormat)), $"{c.Id} visa date format on the page");
                foreach (var k in c.Visa.Classes)
                    Assert.True(page.Lines.Exists(l => l.Label == k.Code), $"{c.Id} class {k.Code} on the page");
                var photo = Handbook.VisaPhoto(c);
                Assert.True(photo.Lines.Exists(l => l.Label == "BACKGROUND" && l.Value == Labels.Of(c.Visa.Photo.Backdrop)), $"{c.Id} visa backdrop on the page");
                Assert.True(Handbook.VisaNotes(c).Lines.Count >= 2, $"{c.Id} visa notes");
            }
            Assert.True(Handbook.Visa(all.First(x => x.Id == Countries.Italy)) == null, "no visa page for Italy");
            Assert.Equal("VISAS", Handbook.VisaBasics().Tab, "visa basics tab");
        }

        static void CheckSpec(string id, VisaSpec v)
        {
            foreach (VisaPurpose p in Enum.GetValues(typeof(VisaPurpose)))
                Assert.Equal(1, v.Classes.Count(k => k.Covers(p)), $"{id}: {p} maps to exactly one class");
            Assert.Equal(v.Classes.Length, v.Classes.Select(k => k.Code).Distinct().Count(), $"{id}: class codes are unique");
            foreach (var k in v.Classes)
                Assert.True(Validities.Contains(k.ValidityMonths), $"{id} {k.Code}: validity {k.ValidityMonths} is a step");
            Assert.True(VisaSpec.AdministrativeFields.SequenceEqual(new[]
                { DocField.VisaClass, DocField.Entries, DocField.ValidFrom, DocField.ValidUntil, DocField.DocumentNumber }), "admin fields in order");
            foreach (var f in new[] { DocField.Surname, DocField.GivenNames, DocField.DateOfBirth, DocField.Nationality, DocField.PassportNumber })
                Assert.True(v.PersonalFields.Contains(f), $"{id}: personal fields include {f}");
            Assert.True(v.BasePrice >= 250 && v.BasePrice <= 700, $"{id}: base price {v.BasePrice}");
        }

        // ------------------------------------------------------------------ evaluator

        /// <summary>A photo framed to the middle of the rules' band, on the given backdrop.</summary>
        internal static PhotoCapture Photo(GameSession s, CustomerProfile c, PhotoRules rules, Backdrop? backdrop = null,
            Expression expression = Expression.Neutral)
        {
            var p = new PhotoCapture
            {
                Id = s.Photos.NextId(), CustomerId = c.Id, Look = c.Look, Pose = HeadPose.Center, Expression = expression,
                Lid = 0f, Backdrop = backdrop ?? rules.Backdrop, Zoom = 2f, PanX = 0f, PanY = 0.25f, SensorHeightPx = 1600,
            };
            p.Glasses.Clear();
            var head = p.HeadInFrame;
            float cropH = head.H / ((rules.CoverageMin + rules.CoverageMax) * 0.5f);
            float top = head.Y - Framing.GuideTop * cropH;
            p.Crop = PortraitGeometry.MakeCrop(head.CenterX, top + cropH * 0.5f, cropH);
            s.Photos.Keep(p);
            return p;
        }

        internal static Order VisaOrder(GameSession s, CustomerProfile c, string countryId, VisaPurpose purpose, DateTime travel, ulong hostSalt)
        {
            var host = HostPassport.ForWalkIn(c, countryId, travel, Rng.For(99, hostSalt));
            // A long-valid passport unless a test shortens it.
            host.Issued = travel.AddDays(-400);
            host.Expiry = host.Issued.AddYears(10);
            var req = new JobRequest
            {
                CustomerId = c.Id, CountryId = countryId, DocType = DocType.Visa, Deadline = new GameTime(s.Day, Balance.CloseMinute),
                Purpose = purpose, TravelDate = travel, Host = host,
            };
            return s.Orders.Create(req, 400, s.Now);
        }

        static FinishedDocument Finish(GameSession s, Order o) => new FinishedDocument
        {
            Id = 1, OrderId = o.Id, Data = o.Draft.Clone(), IssuedDay = s.Day, BookletCover = o.Host?.Cover ?? CoverColor.Black, Host = o.Host,
        };

        static QualityReport Score(GameSession s, Order o, CustomerProfile c) =>
            DocumentEvaluator.Evaluate(Finish(s, o), o, s.Country(o.CountryId).Spec, c, s.Photos);

        static CustomerProfile PlainCustomer(GameSession s)
        {
            // A generated customer without a hat (head height is the plain head), the same every run.
            for (int i = 0; i < 200; i++)
            {
                var c = s.Clients.CreateNew();
                if (c.Look.Hat == HatStyle.None) return c;
            }
            throw new AssertException("no hatless customer");
        }

        public static void Visa_EvaluatorScoresErrors()
        {
            var s = new GameSession(7);
            var c = PlainCustomer(s);
            var travel = Calendar.DateOf(9);
            var uk = s.Country(Countries.UnitedKingdom).Spec;
            var o = VisaOrder(s, c, Countries.UnitedKingdom, VisaPurpose.Work, travel, 1);
            var photo = Photo(s, c, uk.Visa.Photo);
            Bot.FillPerfectVisa(s, o, photo);

            var perfect = Score(s, o, c);
            Console.WriteLine($"    perfect UK WORKER visa: {perfect} [{string.Join("; ", perfect.Findings)}]");
            Assert.Equal(0, perfect.Findings.Count, "a perfect visa has no findings");
            Assert.True(perfect.Final >= 99f, $"a perfect visa scores at the top ({perfect.Final:0})");
            Assert.Equal("WORKER", o.Draft.Get(DocField.VisaClass), "work goes to WORKER");
            Assert.Equal(Labels.FormatDate(travel.AddMonths(12), DateFormat.DMonY), o.Draft.Get(DocField.ValidUntil), "until = from + 12 months");

            QualityReport With(DocField f, string value)
            {
                string old = o.Draft.Get(f);
                o.Draft.Set(f, value);
                var r = Score(s, o, c);
                o.Draft.Set(f, old);
                return r;
            }
            Finding First(QualityReport r, Issue i) => r.Findings.First(x => x.Issue == i);

            // Template of somewhere else.
            o.Draft.CountryId = Countries.France;
            var wrongTemplate = Score(s, o, c);
            o.Draft.CountryId = Countries.UnitedKingdom;
            Assert.True(wrongTemplate.Has(Issue.WrongCountry) && wrongTemplate.Final < 20f, "the wrong template is fatal");

            var cls = With(DocField.VisaClass, "VISITOR");
            Assert.True(cls.Has(Issue.WrongVisaClass), "wrong class");
            Assert.Near(0.70f, First(cls, Issue.WrongVisaClass).Multiplier, 0.001f, "wrong class x0.7");

            Assert.True(With(DocField.Entries, "MULTIPLE").Has(Issue.WrongEntries), "wrong entries");

            var fmt = With(DocField.ValidFrom, Labels.FormatDate(travel, uk.Passport.DateFormat));
            Assert.True(fmt.Has(Issue.WrongDateFormat) && !fmt.Has(Issue.WrongValidFrom), "valid-from in the passport's format: right date, wrong format");

            Assert.True(With(DocField.ValidFrom, Labels.FormatDate(travel.AddDays(3), DateFormat.DMonY)).Has(Issue.WrongValidFrom), "wrong valid-from day");

            string number = o.Host.Number;
            char last = number[number.Length - 1];
            var typo = With(DocField.PassportNumber, number.Substring(0, number.Length - 1) + (last == '9' ? '8' : (char)(last + 1)));
            Assert.True(typo.Findings.Exists(x => x.Issue == Issue.Misspelled && x.Field == DocField.PassportNumber), "a one-digit passport number typo");
            Assert.True(With(DocField.PassportNumber, number.Substring(0, 2) + " " + number.Substring(2, 3) + "-" + number.Substring(5)).Findings.Count == 0,
                "spaces and dashes in the passport number are fine");

            Assert.Equal(0, With(DocField.Nationality, o.Host.CountryName).Findings.Count, "nationality as the country name is accepted");
            Assert.True(With(DocField.Nationality, "MARTIAN").Findings.Exists(x => x.Issue == Issue.WrongValue && x.Field == DocField.Nationality), "wrong nationality");

            // Passport runs out inside the visa window: VALID UNTIL is the passport's expiry.
            o.Host.Expiry = travel.AddDays(40);
            var past = With(DocField.ValidUntil, Labels.FormatDate(travel.AddMonths(12), DateFormat.DMonY));
            Assert.True(past.Has(Issue.PastPassportExpiry), "valid past the passport's expiry");
            Assert.Equal(0, With(DocField.ValidUntil, Labels.FormatDate(travel.AddDays(40), DateFormat.DMonY)).Findings.Count, "capped at the passport's expiry");
            Assert.Equal(Labels.FormatDate(travel.AddDays(40), DateFormat.DMonY), VisaEvaluator.Expected(DocField.ValidUntil, o, uk), "Expected caps too");
            o.Host.Expiry = o.Host.Issued.AddYears(10);

            // A passport draft for a visa order.
            o.Draft.DocType = DocType.Passport;
            Assert.True(Score(s, o, c).Has(Issue.WrongDocType), "a passport for a visa job");
            o.Draft.DocType = DocType.Visa;

            // France: WHITE visa photos (gray is for passports).
            var fr = s.Country(Countries.France).Spec;
            var of = VisaOrder(s, c, Countries.France, VisaPurpose.Tourism, travel, 2);
            Bot.FillPerfectVisa(s, of, Photo(s, c, fr.Visa.Photo, Backdrop.LightGray));
            Assert.True(Score(s, of, c).Has(Issue.WrongBackdrop), "France visa on LIGHT GRAY");
            Bot.FillPerfectVisa(s, of, Photo(s, c, fr.Visa.Photo));
            Assert.True(!Score(s, of, c).Has(Issue.WrongBackdrop), "France visa on WHITE");

            // United States: no smile on the visa.
            var us = s.Country(Countries.UnitedStates).Spec;
            var ou = VisaOrder(s, c, Countries.UnitedStates, VisaPurpose.Family, travel, 3);
            Bot.FillPerfectVisa(s, ou, Photo(s, c, us.Visa.Photo, null, Expression.Smile));
            Assert.True(Score(s, ou, c).Has(Issue.WrongExpression), "smiling on a US visa");
            Assert.Equal("VS-1", ou.Draft.Get(DocField.VisaClass), "US family is VS-1");
        }

        // ------------------------------------------------------------------ rule changes (data)

        public static void Visa_RuleChangeData()
        {
            var kinds = new HashSet<string>();
            foreach (var id in VisaCountries)
            {
                var spec = Visas.For(id);
                for (ulong seed = 1; seed <= 40; seed++)
                {
                    var a = spec.Clone();
                    var b = spec.Clone();
                    string da = NewsDesk.ChangeVisaRule(a, new Rng(seed, 5));
                    string db = NewsDesk.ChangeVisaRule(b, new Rng(seed, 5));
                    Assert.Equal(da, db, $"{id} seed {seed}: same dice, same change");
                    Assert.True(da.Length > 0 && da.Contains("->"), $"{id}: a readable description ({da})");
                    Assert.True(Same(a, b), $"{id} seed {seed}: same result");
                    Assert.True(!Same(a, spec), $"{id} seed {seed}: something changed ({da})");
                    CheckSpec(id + " after " + da, a);
                    kinds.Add(da.Split(':')[0].Split(' ').Last());
                }
                Assert.True(Same(spec, Visas.For(id)), $"{id}: the original spec is untouched");
            }
            Console.WriteLine("    visa rule change kinds: " + string.Join(", ", kinds.OrderBy(k => k)));
            Assert.True(kinds.Count >= 4, "several kinds of visa rule change happen");
        }

        static bool Same(VisaSpec a, VisaSpec b)
        {
            if (a.DateFormat != b.DateFormat || a.Photo.Backdrop != b.Photo.Backdrop || a.Classes.Length != b.Classes.Length) return false;
            for (int i = 0; i < a.Classes.Length; i++)
            {
                var x = a.Classes[i];
                var y = b.Classes[i];
                if (x.Code != y.Code || x.Entries != y.Entries || x.ValidityMonths != y.ValidityMonths || !x.Purposes.SequenceEqual(y.Purposes)) return false;
            }
            return true;
        }
    }
}
