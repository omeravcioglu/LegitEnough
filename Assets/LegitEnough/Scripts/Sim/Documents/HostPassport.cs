using System;
using System.Globalization;
using System.Text;

namespace LegitEnough.Sim
{
    /// <summary>
    /// The passport a visa sticker goes into: the customer's own real one (85%), or a booklet we made
    /// for them earlier (a returning client). Its data is what the visa must copy.
    /// </summary>
    public sealed class HostPassport
    {
        /// <summary>"MOROCCO", or a game country's name for one of ours.</summary>
        public string CountryName = "";
        /// <summary>"MOROCCAN" / "FRENCH".</summary>
        public string Nationality = "";
        /// <summary>"MA4419082", or the DocumentNumber we printed.</summary>
        public string Number = "";
        public DateTime Issued, Expiry;
        /// <summary>How dates are printed inside it.</summary>
        public DateFormat Format;
        public CoverColor Cover;
        public string Surname = "", GivenNames = "", PlaceOfBirth = "";
        public Sex Sex;
        public DateTime DateOfBirth;
        /// <summary>0 = their own passport; otherwise the id of our FinishedDocument.</summary>
        public int FromDocumentId;
        /// <summary>Game country id for one of ours ("" for their own).</summary>
        public string CountryId = "";

        public bool IsOurs => FromDocumentId > 0;

        /// <summary>
        /// A walk-in's own passport for a trip to <paramref name="destinationId"/> on <paramref name="travel"/>.
        /// Every draw comes from the visa stream. Null if no valid host can be made.
        /// </summary>
        public static HostPassport ForWalkIn(CustomerProfile p, string destinationId, DateTime travel, Rng visaRng)
        {
            if (p == null) return null;
            var id = p.Identity;
            var nat = Nationalities.For(id.PlaceOfBirth, visaRng);
            if (nat == null) return null;
            var sb = new StringBuilder(nat.Code);
            for (int i = 0; i < 7; i++) sb.Append((char)('0' + visaRng.Range(0, 10)));
            var h = new HostPassport
            {
                CountryName = nat.Country,
                Nationality = nat.Adjective,
                Number = sb.ToString(),
                Format = nat.Format,
                Cover = nat.Cover,
                Surname = id.Surname,
                GivenNames = id.GivenNames,
                PlaceOfBirth = id.PlaceOfBirth,
                Sex = id.Sex,
                DateOfBirth = id.DateOfBirth,
            };
            if (visaRng.Chance(Balance.VisaHostExpiringChance))
            {
                h.Expiry = travel.Date.AddDays(visaRng.Range(20, 301));
                h.Issued = h.Expiry.AddYears(-10);
            }
            else
            {
                h.Issued = travel.Date.AddDays(-visaRng.Range(200, 3301));
                h.Expiry = h.Issued.AddYears(10);
            }
            return h;
        }

        /// <summary>One of our booklets, as printed (names, number and expiry come from what we typed).</summary>
        public static HostPassport FromDocument(FinishedDocument doc, CountrySpec country, CustomerProfile p)
        {
            if (doc == null || country == null || p == null) return null;
            var d = doc.Data ?? new DocumentDraft();
            var fmt = country.Passport.DateFormat;
            DateTime issued = Labels.TryParse(d.Get(DocField.DateOfIssue), fmt, out var iss) ? iss : Calendar.DateOf(doc.IssuedDay);
            DateTime expiry = Labels.TryParse(d.Get(DocField.DateOfExpiry), fmt, out var exp) ? exp : issued.AddYears(country.Passport.ValidityYears);
            string surname = Labels.Normalize(d.Get(DocField.Surname));
            string given = Labels.Normalize(d.Get(DocField.GivenNames));
            string place = Labels.Normalize(d.Get(DocField.PlaceOfBirth));
            return new HostPassport
            {
                CountryName = country.Name.ToUpperInvariant(),
                Nationality = country.Adjective.ToUpperInvariant(),
                CountryId = country.Id,
                Number = d.Get(DocField.DocumentNumber),
                Issued = issued,
                Expiry = expiry,
                Format = fmt,
                Cover = doc.BookletCover,
                Surname = surname.Length > 0 ? surname : p.Identity.Surname,
                GivenNames = given.Length > 0 ? given : p.Identity.GivenNames,
                PlaceOfBirth = place.Length > 0 ? place.Split(',')[0].Trim() : p.Identity.PlaceOfBirth,
                Sex = p.Identity.Sex,
                DateOfBirth = p.Identity.DateOfBirth,
                FromDocumentId = doc.Id,
            };
        }

        /// <summary>Expected values for the personal fields of the visa (what the passport says).</summary>
        public Identity AsIdentity() => new Identity
        {
            Surname = Surname,
            GivenNames = GivenNames,
            Sex = Sex,
            DateOfBirth = DateOfBirth,
            PlaceOfBirth = PlaceOfBirth,
        };

        /// <summary>A date as this passport prints it.</summary>
        public string Date(DateTime d) => Labels.FormatDate(d, Format);

        public HostPassport Clone() => (HostPassport)MemberwiseClone();

        public override string ToString() =>
            $"{CountryName} {Number} exp {Expiry.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}" + (IsOurs ? $" (ours #{FromDocumentId})" : "");
    }
}
