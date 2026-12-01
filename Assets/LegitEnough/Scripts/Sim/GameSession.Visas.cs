using System;
using System.Collections.Generic;
using System.Globalization;

namespace LegitEnough.Sim
{
    /// <summary>
    /// Visa work (full game, Tools/Release/specs/spec_visas.md): the license, visa requests, host
    /// passports. Every visa decision draws from its own stream, Rng.For(Seed, VisaSalt + visitId), so
    /// the main generator's draw order never changes because of visas; the few main draws visas add
    /// (news branches, extra walk-ins) only happen after the license is bought.
    /// </summary>
    public sealed partial class GameSession
    {
        const string VisaTeaserFlag = "visa_teaser";
        const string VisaIntroFlag = "visa_intro";

        /// <summary>Owns the VISA LICENSE (saved).</summary>
        public bool VisaLicensed { get; private set; }
        /// <summary>Visa orders delivered and paid (saved; 1.1 can unlock visa achievements from it).</summary>
        public int VisasDelivered { get; private set; }

        /// <summary>Visa work exists in this session at all (full game with visas on).</summary>
        public bool VisasOn => Rules.Visas && !IsDemo;
        /// <summary>The license is for sale right now (reputation 100, not owned).</summary>
        public bool VisaLicenseAvailable => VisasOn && !VisaLicensed && Standing.Reputation >= Balance.VisaLicenseReputation;

        /// <summary>Dev keys and tests: the next walk-in's request is forced to this document type (and country).</summary>
        DocType? _forceNextDocType;
        string _forceNextCountry;
        /// <summary>Tests: the next walk-in is this (already known) customer.</summary>
        int _forceNextCustomer;

        public void DebugForceNextRequest(DocType t) => _forceNextDocType = t;

        /// <summary>Tests: the next walk-in asks for this document of this country (it should be in the customer's pool).</summary>
        public void DebugForceNextRequest(DocType t, string countryId)
        {
            _forceNextDocType = t;
            _forceNextCountry = countryId;
        }

        /// <summary>Tests: the next walk-in is this customer (a former client coming back).</summary>
        public void DebugForceNextCustomer(int customerId) => _forceNextCustomer = customerId;

        /// <summary>The forced walk-in customer, if a test set one (no dice).</summary>
        CustomerProfile TakeForcedCustomer()
        {
            if (_forceNextCustomer == 0) return null;
            var p = Clients.Get(_forceNextCustomer);
            _forceNextCustomer = 0;
            return p;
        }

        /// <summary>The forced country, if a test set one; applied after the normal country draw (same dice).</summary>
        void ApplyForcedCountry(JobRequest req)
        {
            if (_forceNextCountry == null) return;
            if (Country(_forceNextCountry) != null) req.CountryId = _forceNextCountry;
            _forceNextCountry = null;
        }

        /// <summary>Buy the VISA LICENSE in the computer's SHOP.</summary>
        public bool BuyVisaLicense()
        {
            if (!VisaLicenseAvailable) return false;
            if (!Ledger.CanAfford(Balance.VisaLicensePrice)) return false;
            Ledger.Record(Clock.Now, LedgerKind.Other, -Balance.VisaLicensePrice, "Visa license");
            VisaLicensed = true;
            if (!_flags.Contains(VisaIntroFlag))
            {
                _flags.Add(VisaIntroFlag);
                Inbox.Schedule(new Message
                {
                    ArrivesAt = Clock.Now,
                    From = MessageTemplates.WelcomeFrom,
                    Subject = MessageTemplates.VisaIntroSubject,
                    Body = MessageTemplates.VisaIntroBody,
                    Kind = MessageKind.System,
                });
                DeliverMessages();
            }
            // Someone at the counter who could only hear "we don't do visas" gets a real offer now.
            ReofferJobs(null, Lines.VisaLicenseBoughtLine, DocType.Visa);
            Emit(SimEventType.Purchase, text: "Visa license");
            return true;
        }

        /// <summary>The morning after reputation first reaches 100: R. mentions the license.</summary>
        void ScheduleVisaTeaser()
        {
            _flags.Add(VisaTeaserFlag);
            if (VisaLicensed) return;
            Inbox.Schedule(new Message
            {
                ArrivesAt = new GameTime(Day + 1, Balance.MorningMinute - 30),
                From = MessageTemplates.WelcomeFrom,
                Subject = MessageTemplates.VisaTeaserSubject,
                Body = MessageTemplates.VisaTeaserBody,
                Kind = MessageKind.System,
            });
        }

        /// <summary>The true photo rules for an order: the destination's visa photo for a visa order.</summary>
        public PhotoRules PhotoRulesFor(Order o)
        {
            var c = Country(o?.CountryId);
            if (c == null) return null;
            if (o.DocType == DocType.Visa && c.Spec.Visa != null) return c.Spec.Visa.Photo;
            return c.Spec.Photo;
        }

        /// <summary>Hidden risk factor of the passport the visa goes into.</summary>
        static float HostRisk(Order o) =>
            o.Host != null && o.Host.IsOurs ? Balance.VisaOurPassportRisk : Balance.VisaOwnPassportRisk;

        Rng VisaRngFor(Visit v) => Rng.For(Seed, Visas.VisaSalt + (ulong)v.Id);

        /// <summary>
        /// Decides whether a walk-in's request is a visa (before the offer is computed). Draws only from
        /// the visa stream. Returns the host passport when it's one of ours (a returning client).
        /// </summary>
        bool DecideVisa(Visit v, JobRequest req, Rng visaRng, out FinishedDocument ourPassport)
        {
            ourPassport = null;
            DocType? forced = _forceNextDocType;
            _forceNextDocType = null;
            if (forced == DocType.Passport || v.Beat != null || v.Undercover || !VisasOn) return false;
            if (forced == DocType.Visa)
            {
                if (Country(req.CountryId)?.Spec.Visa == null)
                {
                    // Forced (dev key, tests): fall back to an owned visa country.
                    foreach (var c in CountryList)
                        if (c.Owned && c.Spec.Visa != null) { req.CountryId = c.Id; break; }
                }
                // A former client whose passport worked brings that passport.
                if (VisaLicensed && LastGoodPassport(v.Customer.Id) is FinishedDocument mine
                    && Orders.Get(mine.OrderId)?.CountryId != req.CountryId)
                    ourPassport = mine;
                return Country(req.CountryId)?.Spec.Visa != null;
            }
            if (!VisasOn || Standing.Reputation < Balance.VisaLicenseReputation) return false;
            var country = Country(req.CountryId);

            // A returning client whose last passport worked asks for a visa into it.
            if (VisaLicensed && LastGoodPassport(v.Customer.Id) is FinishedDocument doc && visaRng.Chance(Balance.VisaReturningShare))
            {
                var hostCountry = Orders.Get(doc.OrderId)?.CountryId;
                if (country?.Spec.Visa != null && hostCountry != req.CountryId)
                {
                    ourPassport = doc;
                    return true;
                }
                return false;
            }
            if (country?.Spec.Visa == null) return false;
            return visaRng.Chance(Balance.VisaRequestShare * country.VisaDemand(Day));
        }

        /// <summary>The booklet of this customer's last delivered passport order, if it worked.</summary>
        FinishedDocument LastGoodPassport(int customerId)
        {
            if (!Clients.TryGetRecord(customerId, out var rec) || rec.Jobs <= 0) return null;
            Order last = null;
            foreach (var o in Orders.All)
                if (o.CustomerId == customerId && o.Status == OrderStatus.Delivered && (last == null || o.Id > last.Id)) last = o;
            if (last == null || last.DocType != DocType.Passport || last.Outcome != OutcomeKind.Success || last.Document == null) return null;
            return last.Document;
        }

        /// <summary>After the deadline is known: the trip, the purpose and the passport the sticker goes into.</summary>
        bool FillVisaRequest(Visit v, JobRequest req, Rng visaRng, FinishedDocument ourPassport)
        {
            var p = v.Customer;
            req.Purpose = Visas.PurposeOf(p.Motivation);
            req.TravelDate = Calendar.DateOf(req.Deadline.Day + visaRng.Range(1, 10));
            var country = Country(req.CountryId);
            HostPassport host = null;
            if (ourPassport != null)
            {
                var hostSpec = Country(Orders.Get(ourPassport.OrderId)?.CountryId)?.Spec;
                host = HostPassport.FromDocument(ourPassport, hostSpec, p);
            }
            host ??= HostPassport.ForWalkIn(p, req.CountryId, req.TravelDate, visaRng);
            if (host == null) return false;
            req.Host = host;
            req.Trip = new List<SlipLine>
            {
                new SlipLine("Going to", string.IsNullOrEmpty(req.DestinationCity) ? country.Spec.Name : req.DestinationCity),
                new SlipLine("Why", Visas.WhyPhrase(req.Purpose, visaRng)),
                new SlipLine("Leaving", HandwrittenDate(req.TravelDate, visaRng)),
            };
            return true;
        }

        static readonly string[] MonthNames =
        {
            "January", "February", "March", "April", "May", "June",
            "July", "August", "September", "October", "November", "December",
        };

        /// <summary>A date the way customers write it on their sheet (the "Born" styles, no year for a trip date).</summary>
        static string HandwrittenDate(DateTime d, Rng visaRng)
        {
            int style = visaRng.Range(0, 4);
            return style switch
            {
                0 => $"{d.Day} {MonthNames[d.Month - 1]} {d.Year}",
                1 => $"{MonthNames[d.Month - 1]} {d.Day}, {d.Year}",
                2 => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                _ => d.Day > 12
                    ? $"{d.Day:00}/{d.Month:00}/{d.Year}"
                    : $"{d.Day} {MonthNames[d.Month - 1].Substring(0, 3)}. {d.Year}",
            };
        }

        // ------------------------------------------------------------------ test and dev helpers

        /// <summary>Test and dev helper: add (or take) cash with a "Debug" ledger line and set reputation outright.</summary>
        public void DebugGrant(int cash, float reputation)
        {
            if (cash != 0) Ledger.Record(Clock.Now, LedgerKind.Other, cash, "Debug");
            Standing.SetReputation(reputation);
        }
    }
}
