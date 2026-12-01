using System;
using System.Collections.Generic;

namespace LegitEnough.Sim
{
    public readonly struct HandbookLine
    {
        public readonly string Label;
        public readonly string Value;
        /// <summary>Handwritten margin note rather than printed rule.</summary>
        public readonly bool Handwritten;

        public HandbookLine(string label, string value, bool handwritten = false)
        {
            Label = label;
            Value = value;
            Handwritten = handwritten;
        }
    }

    public sealed class HandbookPage
    {
        public string Tab = "";
        public string Title = "";
        public readonly List<HandbookLine> Lines = new List<HandbookLine>();

        public HandbookPage Add(string label, string value)
        {
            Lines.Add(new HandbookLine(label, value));
            return this;
        }

        public HandbookPage Note(string text)
        {
            Lines.Add(new HandbookLine("", text, true));
            return this;
        }
    }

    /// <summary>
    /// The physical binder on the desk (design doc §13). Country pages are generated from
    /// the same specs the evaluator uses, so the handbook can never disagree with the rules.
    /// </summary>
    public static class Handbook
    {
        public static HandbookPage General()
        {
            var p = new HandbookPage { Tab = "BASICS", Title = "HOW THIS SHOP WORKS" };
            p.Add("1. LISTEN", "Customer says what they need and what they'll pay. Accept, haggle or refuse.");
            p.Add("2. THE SHEET", "They hand over their details. Keep it next to the computer.");
            p.Add("3. PHOTO", "Send them to the stool. Use the CAMERA. Check this binder for the country's photo rules.");
            p.Add("4. CROP", "Top of head on the dashed line, chin in the country's band. Measure. Don't guess.");
            p.Add("5. OFFICIAL-ISH", "On the computer: pick the order, the template, category, cover, pages. Type the data. Insert the photo.");
            p.Add("6. PRINT & BIND", "Print the data page. Bind it into a booklet. Look at it before it leaves your hands.");
            p.Add("7. HAND OVER", "Drag the booklet to the customer. They'll look it over. Then they pay. Probably.");
            p.Add("8. WAIT", "You'll hear how it went. Eventually. Maybe.");
            p.Note("Every country is different. That's the job.");
            p.Note("Nothing needs to be perfect. It needs to be legit enough.");
            return p;
        }

        public static HandbookPage Photo(CountrySpec c)
        {
            var r = c.Photo;
            var p = new HandbookPage { Tab = "PHOTO", Title = $"{c.Name.ToUpperInvariant()} - PHOTO" };
            p.Add("BACKGROUND", Labels.Of(r.Backdrop));
            p.Add("EXPRESSION", r.SmileAllowed ? "NEUTRAL OR NATURAL SMILE" : "NEUTRAL, MOUTH CLOSED");
            p.Add("EYES", "OPEN, LOOKING INTO THE CAMERA");
            p.Add("HEAD", "FACING FORWARD, LEVEL");
            p.Add("GLASSES", r.GlassesAllowed ? "ALLOWED (NO TINTED LENSES)" : "NOT ALLOWED");
            p.Add("HEADWEAR", r.HeadwearAllowed ? "ALLOWED" : "NOT ALLOWED");
            p.Add("HEAD SIZE", $"{Labels.Percent(r.CoverageMin)} - {Labels.Percent(r.CoverageMax)}");
            p.Add("", "(top of hair or hat to chin, measured on the crop ruler)");
            p.Add("PHOTO SIZE", "35 x 45, head centred");
            return p;
        }

        public static HandbookPage Passport(CountrySpec c)
        {
            var s = c.Passport;
            var p = new HandbookPage { Tab = "PASSPORT", Title = $"{c.Name.ToUpperInvariant()} - PASSPORT" };
            p.Add("TEMPLATE", $"{c.Name.ToUpperInvariant()} / PASSPORT");
            p.Add("CATEGORY", Labels.Of(s.Category));
            p.Add("COVER", Labels.Of(s.Cover));
            p.Add("PAGES", s.Pages.ToString());
            p.Add("VALIDITY", $"{s.ValidityYears} YEARS");
            p.Add("DATE FORMAT", Labels.Pattern(s.DateFormat));
            var fields = new List<string>();
            foreach (var f in s.PersonalFields) fields.Add(Labels.Of(f));
            p.Add("DATA FIELDS", string.Join(", ", fields));
            p.Add("DATE OF ISSUE", "The day it is printed");
            p.Add("DATE OF EXPIRY", $"Issue date + {s.ValidityYears} years");
            p.Add("DOCUMENT NO.", "Generate in the editor");
            return p;
        }

        public static HandbookPage Notes(CountrySpec c)
        {
            var p = new HandbookPage { Tab = "NOTES", Title = $"{c.Name.ToUpperInvariant()} - NOTES" };
            p.Add("BASE PRICE", $"~{Labels.Money(c.BasePassportPrice)}");
            if (c.Notes.Length == 0) p.Note("(nothing written here yet)");
            foreach (var n in c.Notes) p.Note(n);
            return p;
        }

        // ------------------------------------------------------------------ visas (full game, licensed)

        /// <summary>The VISAS tab once licensed: how visa work goes.</summary>
        public static HandbookPage VisaBasics()
        {
            var p = new HandbookPage { Tab = "VISAS", Title = "VISA WORK" };
            p.Add("1. THEIR PASSPORT", "They bring it. It stays clipped to their sheet.");
            p.Add("2. TEMPLATE", "Where they're GOING. Not where they're from.");
            p.Add("3. CLASS", "Match the 'Why' on their sheet to the country's classes.");
            p.Add("4. DATES", "Valid from the day they leave. Until = from + the class's months.");
            p.Add("5. EXPIRY", "Never past their passport's own expiry.");
            p.Add("6. PHOTO", "Visa photos have their own rules. Read the VISA PHOTO page.");
            p.Add("7. PRINT & AFFIX", "Print the sticker. Stick it in their passport. No booklet.");
            p.Note("The class goes by what's on the sheet. What they tell YOU stays here.");
            p.Note("Wrong passport, wrong person. Check the number twice.");
            return p;
        }

        static string Purposes(VisaClass k)
        {
            var parts = new List<string>();
            foreach (var x in k.Purposes) parts.Add(Labels.Of(x));
            return string.Join(" + ", parts);
        }

        /// <summary>A country's visa template page (null if it has no visa work).</summary>
        public static HandbookPage Visa(CountrySpec c)
        {
            var v = c.Visa;
            if (v == null) return null;
            var p = new HandbookPage { Tab = "VISA", Title = $"{c.Name.ToUpperInvariant()} - VISA" };
            p.Add("TEMPLATE", $"{c.Name.ToUpperInvariant()} / VISA");
            p.Add("DATE FORMAT", Labels.Pattern(v.DateFormat));
            var fields = new List<string>();
            foreach (var f in v.PersonalFields) fields.Add(Labels.Of(f));
            p.Add("DATA FIELDS", string.Join(", ", fields));
            foreach (var k in v.Classes)
                p.Add(k.Code, $"{Purposes(k)} · {Labels.Of(k.Entries)} ENTRY · VALID {Labels.Months(k.ValidityMonths)}");
            p.Add("VALID FROM", "The day they travel (client sheet)");
            p.Add("VALID UNTIL", "Valid from + the class's months. Never past their passport's expiry.");
            p.Add("VISA NO.", "Generate in the editor");
            return p;
        }

        /// <summary>A country's visa photo page, with the rules that differ from its passport photo called out.</summary>
        public static HandbookPage VisaPhoto(CountrySpec c)
        {
            var v = c.Visa;
            if (v == null) return null;
            var r = v.Photo;
            var pass = c.Photo;
            var p = new HandbookPage { Tab = "VISA PHOTO", Title = $"{c.Name.ToUpperInvariant()} - VISA PHOTO" };
            p.Add("BACKGROUND", Labels.Of(r.Backdrop));
            p.Add("EXPRESSION", r.SmileAllowed ? "NEUTRAL OR NATURAL SMILE" : "NEUTRAL, MOUTH CLOSED");
            p.Add("EYES", "OPEN, LOOKING INTO THE CAMERA");
            p.Add("HEAD", "FACING FORWARD, LEVEL");
            p.Add("GLASSES", r.GlassesAllowed ? "ALLOWED (NO TINTED LENSES)" : "NOT ALLOWED");
            p.Add("HEADWEAR", r.HeadwearAllowed ? "ALLOWED" : "NOT ALLOWED");
            p.Add("HEAD SIZE", $"{Labels.Percent(r.CoverageMin)} - {Labels.Percent(r.CoverageMax)}");
            p.Add("", "(top of hair or hat to chin, measured on the crop ruler)");
            p.Add("PHOTO SIZE", "35 x 45, head centred");
            if (r.Backdrop != pass.Backdrop) p.Add("NOT LIKE THE PASSPORT", $"BACKGROUND (passport: {Labels.Of(pass.Backdrop)})");
            if (r.SmileAllowed != pass.SmileAllowed)
                p.Add("NOT LIKE THE PASSPORT", $"EXPRESSION (passport: {(pass.SmileAllowed ? "SMILE ALLOWED" : "NEUTRAL")})");
            if (r.GlassesAllowed != pass.GlassesAllowed)
                p.Add("NOT LIKE THE PASSPORT", $"GLASSES (passport: {(pass.GlassesAllowed ? "ALLOWED" : "NOT ALLOWED")})");
            if (r.HeadwearAllowed != pass.HeadwearAllowed)
                p.Add("NOT LIKE THE PASSPORT", $"HEADWEAR (passport: {(pass.HeadwearAllowed ? "ALLOWED" : "NOT ALLOWED")})");
            if (Math.Abs(r.CoverageMin - pass.CoverageMin) > 0.001f || Math.Abs(r.CoverageMax - pass.CoverageMax) > 0.001f)
                p.Add("NOT LIKE THE PASSPORT", $"HEAD SIZE (passport: {Labels.Percent(pass.CoverageMin)} - {Labels.Percent(pass.CoverageMax)})");
            return p;
        }

        /// <summary>R.'s notes on a country's visa page.</summary>
        public static HandbookPage VisaNotes(CountrySpec c)
        {
            var v = c.Visa;
            if (v == null) return null;
            var p = new HandbookPage { Tab = "VISA NOTES", Title = $"{c.Name.ToUpperInvariant()} - VISA NOTES" };
            p.Add("BASE PRICE", $"~{Labels.Money(v.BasePrice)}");
            if (v.Notes.Length == 0) p.Note("(nothing written here yet)");
            foreach (var n in v.Notes) p.Note(n);
            return p;
        }

        public static IEnumerable<HandbookPage> CountryPages(CountrySpec c)
        {
            yield return Passport(c);
            yield return Photo(c);
            yield return Notes(c);
        }
    }
}
