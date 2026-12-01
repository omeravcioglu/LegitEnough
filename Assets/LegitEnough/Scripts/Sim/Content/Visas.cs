using System;
using System.Collections.Generic;

namespace LegitEnough.Sim
{
    /// <summary>Why someone travels (hidden truth of a visa order; the sheet's "Why:" says it in their words).</summary>
    public enum VisaPurpose { Tourism, Business, Work, Family }

    public enum VisaEntries { Single, Multiple }

    /// <summary>One visa class of a destination: a code, the purposes it covers, entries and validity.</summary>
    public sealed class VisaClass
    {
        public string Code = "";
        public string Name = "";
        public VisaPurpose[] Purposes = Array.Empty<VisaPurpose>();
        public VisaEntries Entries;
        public int ValidityMonths = 3;

        public bool Covers(VisaPurpose p) => Array.IndexOf(Purposes, p) >= 0;

        public VisaClass Clone()
        {
            var c = (VisaClass)MemberwiseClone();
            c.Purposes = (VisaPurpose[])Purposes.Clone();
            return c;
        }
    }

    /// <summary>
    /// A destination's visa sticker: invented rules, like the passports ("real names, invented rules").
    /// The photo rules differ from the country's passport photo on purpose.
    /// </summary>
    public sealed class VisaSpec
    {
        public int BasePrice = 300;
        public DateFormat DateFormat = DateFormat.DmyDots;
        public PhotoRules Photo = new PhotoRules();
        /// <summary>Personal fields printed on the sticker, in order (always includes NATIONALITY and PASSPORT NO.).</summary>
        public DocField[] PersonalFields = Array.Empty<DocField>();
        public VisaClass[] Classes = Array.Empty<VisaClass>();
        /// <summary>R.'s handwritten notes on the visa page.</summary>
        public string[] Notes = Array.Empty<string>();

        public static readonly DocField[] AdministrativeFields =
        {
            DocField.VisaClass, DocField.Entries, DocField.ValidFrom, DocField.ValidUntil, DocField.DocumentNumber,
        };

        public IEnumerable<DocField> AllFields()
        {
            foreach (var f in PersonalFields) yield return f;
            foreach (var f in AdministrativeFields) yield return f;
        }

        public bool HasField(DocField field) =>
            Array.IndexOf(PersonalFields, field) >= 0 || Array.IndexOf(AdministrativeFields, field) >= 0;

        /// <summary>The class that covers this purpose (every spec covers each purpose exactly once).</summary>
        public VisaClass ClassFor(VisaPurpose p)
        {
            foreach (var c in Classes) if (c.Covers(p)) return c;
            return Classes.Length > 0 ? Classes[0] : null;
        }

        public VisaClass ByCode(string code)
        {
            string k = Labels.Normalize(code);
            foreach (var c in Classes) if (Labels.Normalize(c.Code) == k) return c;
            return null;
        }

        public VisaSpec Clone()
        {
            var v = (VisaSpec)MemberwiseClone();
            v.Photo = Photo.Clone();
            v.PersonalFields = (DocField[])PersonalFields.Clone();
            v.Classes = new VisaClass[Classes.Length];
            for (int i = 0; i < Classes.Length; i++) v.Classes[i] = Classes[i].Clone();
            v.Notes = (string[])Notes.Clone();
            return v;
        }
    }

    /// <summary>The six visa specs (France, Germany, UK, US, Japan, UAE) and the purpose helpers.</summary>
    public static class Visas
    {
        /// <summary>Visa-stream salt ("VISA"): every visa decision draws from Rng.For(seed, VisaSalt + visitId).</summary>
        public const ulong VisaSalt = 0x56495341UL;

        static readonly DocField[] Sur = { DocField.Surname, DocField.GivenNames };

        static DocField[] Fields(params DocField[] middle)
        {
            var list = new List<DocField>(Sur);
            list.AddRange(middle);
            list.Add(DocField.Nationality);
            list.Add(DocField.PassportNumber);
            return list.ToArray();
        }

        static VisaClass Cls(string code, string name, VisaEntries e, int months, params VisaPurpose[] p) =>
            new VisaClass { Code = code, Name = name, Purposes = p, Entries = e, ValidityMonths = months };

        public static VisaSpec France() => new VisaSpec
        {
            BasePrice = 250, DateFormat = DateFormat.DmyDots,
            PersonalFields = Fields(DocField.DateOfBirth),
            Photo = new PhotoRules { Backdrop = Backdrop.White, CoverageMin = 0.60f, CoverageMax = 0.70f },
            Classes = new[]
            {
                Cls("TOURISME", "Tourism", VisaEntries.Single, 3, VisaPurpose.Tourism),
                Cls("AFFAIRES", "Business", VisaEntries.Multiple, 6, VisaPurpose.Business),
                Cls("TRAVAIL", "Work", VisaEntries.Single, 12, VisaPurpose.Work),
                Cls("FAMILLE", "Family", VisaEntries.Multiple, 12, VisaPurpose.Family),
            },
            Notes = new[] { "WHITE for visas. Gray is for passports. Same country. Don't ask.", "Template = where they're GOING." },
        };

        public static VisaSpec Germany() => new VisaSpec
        {
            BasePrice = 275, DateFormat = DateFormat.YmdDashes,
            PersonalFields = Fields(DocField.Sex, DocField.DateOfBirth),
            Photo = new PhotoRules { Backdrop = Backdrop.LightGray, CoverageMin = 0.65f, CoverageMax = 0.75f },
            Classes = new[]
            {
                Cls("BESUCH", "Visit", VisaEntries.Single, 3, VisaPurpose.Tourism, VisaPurpose.Family),
                Cls("GESCHAEFT", "Business", VisaEntries.Multiple, 6, VisaPurpose.Business),
                Cls("ARBEIT", "Work", VisaEntries.Single, 24, VisaPurpose.Work),
            },
            Notes = new[] { "Family visits are BESUCH. Same as tourists.", "Visa photo is GRAY. Not blue." },
        };

        public static VisaSpec UnitedKingdom() => new VisaSpec
        {
            BasePrice = 425, DateFormat = DateFormat.DMonY,
            PersonalFields = Fields(DocField.Sex, DocField.DateOfBirth),
            Photo = new PhotoRules { Backdrop = Backdrop.LightGray, CoverageMin = 0.65f, CoverageMax = 0.75f },
            Classes = new[]
            {
                Cls("VISITOR", "Visitor", VisaEntries.Multiple, 6, VisaPurpose.Tourism, VisaPurpose.Business, VisaPurpose.Family),
                Cls("WORKER", "Worker", VisaEntries.Single, 12, VisaPurpose.Work),
            },
            Notes = new[] { "Visa dates look like 14 MAR 2027. No slashes.", "Visitors come and go. Workers get one way in." },
        };

        public static VisaSpec UnitedStates() => new VisaSpec
        {
            BasePrice = 525, DateFormat = DateFormat.MdySlashes,
            PersonalFields = Fields(DocField.Sex, DocField.DateOfBirth, DocField.PlaceOfBirth),
            Photo = new PhotoRules { Backdrop = Backdrop.White, SmileAllowed = false, CoverageMin = 0.50f, CoverageMax = 0.69f },
            Classes = new[]
            {
                Cls("VS-1", "Visitor", VisaEntries.Single, 6, VisaPurpose.Tourism, VisaPurpose.Family),
                Cls("BN-2", "Business", VisaEntries.Multiple, 12, VisaPurpose.Business),
                Cls("WT-4", "Work", VisaEntries.Single, 12, VisaPurpose.Work),
            },
            Notes = new[] { "No smiling on the visa. I don't care what the passport allows." },
        };

        public static VisaSpec Japan() => new VisaSpec
        {
            BasePrice = 600, DateFormat = DateFormat.YmdDots,
            PersonalFields = Fields(DocField.Sex, DocField.DateOfBirth),
            Photo = new PhotoRules { Backdrop = Backdrop.White, CoverageMin = 0.60f, CoverageMax = 0.70f },
            Classes = new[]
            {
                Cls("TANKI", "Short stay", VisaEntries.Single, 3, VisaPurpose.Tourism, VisaPurpose.Business),
                Cls("SHUROU", "Work", VisaEntries.Single, 12, VisaPurpose.Work),
                Cls("KAZOKU", "Family", VisaEntries.Multiple, 12, VisaPurpose.Family),
            },
            Notes = new[] { "Smaller head on the visa. 60 to 70. Zoom OUT." },
        };

        public static VisaSpec Emirates() => new VisaSpec
        {
            BasePrice = 700, DateFormat = DateFormat.DmySlashes,
            PersonalFields = Fields(DocField.DateOfBirth),
            Photo = new PhotoRules { Backdrop = Backdrop.White, HeadwearAllowed = true, CoverageMin = 0.65f, CoverageMax = 0.75f },
            Classes = new[]
            {
                Cls("VISIT-30", "Visit, 30 days", VisaEntries.Single, 1, VisaPurpose.Tourism),
                Cls("VISIT-90", "Visit, 90 days", VisaEntries.Single, 3, VisaPurpose.Family),
                Cls("MISSION", "Business", VisaEntries.Multiple, 6, VisaPurpose.Business),
                Cls("RESIDENCE", "Work", VisaEntries.Multiple, 24, VisaPurpose.Work),
            },
            Notes = new[] { "White background. The red is for passports.", "Tourists get ONE month. Families three." },
        };

        /// <summary>The visa spec for a country id at 1.0 (null: no visa work).</summary>
        public static VisaSpec For(string countryId) => countryId switch
        {
            Countries.France => France(),
            Countries.Germany => Germany(),
            Countries.UnitedKingdom => UnitedKingdom(),
            Countries.UnitedStates => UnitedStates(),
            Countries.Japan => Japan(),
            Countries.Emirates => Emirates(),
            _ => null,
        };

        public static VisaPurpose PurposeOf(Motivation m) => m switch
        {
            Motivation.FamilyReunion => VisaPurpose.Family,
            Motivation.Employment => VisaPurpose.Work,
            Motivation.NewLife => VisaPurpose.Work,
            Motivation.EscapingDebt => VisaPurpose.Tourism,
            Motivation.Relationship => VisaPurpose.Family,
            Motivation.Criminal => VisaPurpose.Business,
            Motivation.Business => VisaPurpose.Business,
            Motivation.Political => VisaPurpose.Tourism,
            Motivation.PersonalSafety => VisaPurpose.Family,
            Motivation.RunningAway => VisaPurpose.Tourism,
            Motivation.Mysterious => VisaPurpose.Business,
            _ => VisaPurpose.Tourism,
        };

        static readonly string[] TourismWhy = { "holiday", "a long holiday", "sightseeing", "to see the sea", "just visiting" };
        static readonly string[] BusinessWhy = { "meetings", "a trade fair", "signing contracts", "business, obviously" };
        static readonly string[] WorkWhy = { "a job in a kitchen", "construction work", "my cousin's restaurant needs me", "a factory job" };
        static readonly string[] FamilyWhy = { "my mother is sick", "my wife and kids", "my fiance", "my brother's wedding" };

        /// <summary>The "Why:" line on the sheet, in the customer's words (visa stream only).</summary>
        public static string WhyPhrase(VisaPurpose p, Rng visaRng) => visaRng.Pick(p switch
        {
            VisaPurpose.Business => BusinessWhy,
            VisaPurpose.Work => WorkWhy,
            VisaPurpose.Family => FamilyWhy,
            _ => TourismWhy,
        });
    }
}
