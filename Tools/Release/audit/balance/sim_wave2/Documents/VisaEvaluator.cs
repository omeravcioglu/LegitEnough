using System;
using System.Globalization;
using System.Text;

namespace LegitEnough.Sim
{
    /// <summary>
    /// Scores a visa sticker against the order: the destination's template, the class that covers the
    /// purpose on the sheet, the holder's details copied from their passport, the validity window and
    /// the visa photo rules. Same weights as a passport (QualityReport.Finish).
    /// </summary>
    public static class VisaEvaluator
    {
        const ScoreArea F = ScoreArea.Formatting;
        const ScoreArea I = ScoreArea.Information;

        public static QualityReport Evaluate(FinishedDocument doc, Order order, CountrySpec target,
            CustomerProfile customer, PhotoLibrary photos)
        {
            var report = new QualityReport();
            var d = doc.Data ?? new DocumentDraft();
            var host = HostOf(order, customer);

            if (d.DocType != DocType.Visa)
                report.Add(new Finding(Issue.WrongDocType, F, 60f, 0.15f));
            if (d.CountryId != order.CountryId)
            {
                bool hostTemplate = host.IsOurs && d.CountryId != null && d.CountryId == host.CountryId;
                report.Add(new Finding(Issue.WrongCountry, F, 60f, 0.12f, null,
                    hostTemplate ? "template of their passport" : $"template {d.CountryId ?? "none"} for {order.CountryId}"));
            }

            var visa = target?.Visa;
            if (visa == null)
            {
                report.Finish();
                return report;
            }

            var cls = visa.ClassFor(order.Purpose);
            string typedClass = Labels.Normalize(d.Get(DocField.VisaClass));
            if (cls != null && visa.ByCode(typedClass) != cls)
                report.Add(new Finding(Issue.WrongVisaClass, F, 20f, 0.70f, DocField.VisaClass,
                    $"{(typedClass.Length > 0 ? typedClass : "none")} for {Labels.Of(order.Purpose)} ({cls.Code})"));
            if (cls != null && Labels.Normalize(d.Get(DocField.Entries)) != Labels.Of(cls.Entries))
                report.Add(new Finding(Issue.WrongEntries, F, 10f, 0.90f, DocField.Entries, Labels.Of(cls.Entries)));
            if (doc.Smudged)
                report.Add(new Finding(Issue.Smudged, F, 15f, 0.92f));

            var id = host.AsIdentity();
            foreach (var field in visa.PersonalFields)
            {
                switch (field)
                {
                    case DocField.Nationality: CheckNationality(d.Get(field), host, report); break;
                    case DocField.PassportNumber: CheckPassportNumber(d.Get(field), host, report); break;
                    default: DocumentEvaluator.CheckPersonalField(field, d.Get(field), id, visa.DateFormat, report); break;
                }
            }

            DocumentEvaluator.CheckDate(d.Get(DocField.ValidFrom), order.TravelDate, visa.DateFormat, DocField.ValidFrom,
                Issue.WrongValidFrom, 15f, 0.85f, report);

            string until = Labels.Normalize(d.Get(DocField.ValidUntil));
            bool parsed = Labels.TryParse(until, visa.DateFormat, out var untilDate) || Labels.TryParseAnyFormat(until, out untilDate);
            if (until.Length > 0 && parsed && untilDate > host.Expiry.Date)
                report.Add(new Finding(Issue.PastPassportExpiry, F, 25f, 0.60f, DocField.ValidUntil,
                    $"'{until}' after their passport's {Labels.FormatDate(host.Expiry, visa.DateFormat)}"));
            else
                DocumentEvaluator.CheckDate(d.Get(DocField.ValidUntil), ExpectedValidUntil(order, visa), visa.DateFormat, DocField.ValidUntil,
                    Issue.WrongValidUntil, 20f, 0.80f, report);

            if (Labels.Normalize(d.Get(DocField.DocumentNumber)).Length == 0)
                report.Add(new Finding(Issue.MissingNumber, F, 20f, 0.85f, DocField.DocumentNumber));

            PhotoEvaluator.Assess(photos?.Get(d.PhotoId), visa.Photo, customer.Id, report);
            report.Finish();
            return report;
        }

        static void CheckNationality(string typed, HostPassport host, QualityReport r)
        {
            string value = Labels.Normalize(typed);
            if (value.Length == 0)
            {
                r.Add(new Finding(Issue.MissingField, I, 15f, 0.85f, DocField.Nationality));
                return;
            }
            string adj = Labels.Normalize(host.Nationality), country = Labels.Normalize(host.CountryName);
            if (value == adj || value == country) return;
            if (Labels.Levenshtein(value, adj) <= 1 || Labels.Levenshtein(value, country) <= 1)
                r.Add(new Finding(Issue.Misspelled, I, 10f, 0.95f, DocField.Nationality, $"'{value}' vs '{adj}'"));
            else
                r.Add(new Finding(Issue.WrongValue, I, 20f, 0.80f, DocField.Nationality, $"'{value}' vs '{adj}'"));
        }

        static void CheckPassportNumber(string typed, HostPassport host, QualityReport r)
        {
            string value = Compact(typed);
            if (value.Length == 0)
            {
                r.Add(new Finding(Issue.MissingField, I, 25f, 0.70f, DocField.PassportNumber));
                return;
            }
            string expected = Compact(host.Number);
            if (value == expected) return;
            if (Labels.Levenshtein(value, expected) <= 1)
                r.Add(new Finding(Issue.Misspelled, I, 14f, 0.90f, DocField.PassportNumber, $"'{value}' vs '{expected}'"));
            else
                r.Add(new Finding(Issue.WrongValue, I, 25f, 0.70f, DocField.PassportNumber, $"'{value}' vs '{expected}'"));
        }

        /// <summary>Uppercase, no spaces or dashes ("ma 441-9082" = "MA4419082").</summary>
        static string Compact(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in Labels.Normalize(s))
                if (c != ' ' && c != '-') sb.Append(c);
            return sb.ToString();
        }

        static HostPassport HostOf(Order order, CustomerProfile customer)
        {
            if (order.Host != null) return order.Host;
            // Never happens in play (visa orders always carry a host); keeps the scorer total.
            var id = customer?.Identity ?? new Identity();
            return new HostPassport
            {
                Surname = id.Surname, GivenNames = id.GivenNames, Sex = id.Sex, DateOfBirth = id.DateOfBirth,
                PlaceOfBirth = id.PlaceOfBirth, Expiry = DateTime.MaxValue.Date, Issued = DateTime.MinValue,
            };
        }

        /// <summary>VALID UNTIL: from + the class's months, never past the passport's expiry.</summary>
        public static DateTime ExpectedValidUntil(Order order, VisaSpec visa)
        {
            var cls = visa?.ClassFor(order.Purpose);
            var until = order.TravelDate.Date.AddMonths(cls?.ValidityMonths ?? 3);
            if (order.Host != null && order.Host.Expiry.Date < until) until = order.Host.Expiry.Date;
            return until;
        }

        /// <summary>The perfect value for a field of this visa order (bots, tests, the editor's dev fill).</summary>
        public static string Expected(DocField f, Order order, CountrySpec target)
        {
            var visa = target?.Visa;
            if (visa == null || order == null) return "";
            var host = order.Host ?? new HostPassport();
            var cls = visa.ClassFor(order.Purpose);
            switch (f)
            {
                case DocField.Nationality: return host.Nationality;
                case DocField.PassportNumber: return host.Number;
                case DocField.VisaClass: return cls?.Code ?? "";
                case DocField.Entries: return cls != null ? Labels.Of(cls.Entries) : "";
                case DocField.ValidFrom: return Labels.FormatDate(order.TravelDate, visa.DateFormat);
                case DocField.ValidUntil: return Labels.FormatDate(ExpectedValidUntil(order, visa), visa.DateFormat);
                case DocField.DocumentNumber:
                    return $"V{order.CountryId}-{order.Id.ToString("0000", CultureInfo.InvariantCulture)}";
                default: return DocumentEvaluator.Expected(f, host.AsIdentity(), visa.DateFormat);
            }
        }
    }
}
