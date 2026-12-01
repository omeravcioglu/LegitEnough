using System;
using System.Collections.Generic;
using System.Text;

namespace LegitEnough.Sim
{
    /// <summary>
    /// Every campaign string (spec_campaign 5.6-5.8 and 7): R.'s letters, Varga's people, the headlines,
    /// the ending and game-over letters, the summary table and the title's CONTINUE line. In-game fiction.
    /// </summary>
    public static class CampaignText
    {
        public const string RFrom = "R.";
        public const string VFrom = "V.";
        public const string NoSubject = "(no subject)";

        static string M(int dollars) => Labels.Money(dollars);

        // ------------------------------------------------------------------ R.'s letters

        /// <summary>R.'s book letter: replaces the welcome mail's body in a campaign (From "R.", Subject "the shop").</summary>
        public static string WelcomeBody(GameSession s)
        {
            bool easy = s?.Campaign?.Easy ?? false;
            int total = CampaignBalance.Total(easy);
            int first = CampaignBalance.Installment(1, easy);
            return $"Keys are under the mat. The shop is yours, the way a loan is yours. I want {M(total)} for the place, " +
                   "the binder and my name on the street, paid every Sunday night out of the cash box. " +
                   $"The first week is {M(first)}. It goes up. So will you, if you're any good.\n\n" +
                   "Rent is due every night, the printer jams, the camera lags. Everything you need is in the HANDBOOK. " +
                   "Read it. Then read it again.\n\n" +
                   "Photograph them, make the document, print it, bind it, hand it over, get paid. " +
                   "Nobody needs it perfect. It needs to be legit enough.\n\nDon't get greedy. — R.";
        }

        static readonly string[] ReceiptSubjects = { "week one", "week two", "week three", "week four", "week five" };

        /// <summary>The Sunday receipt (lands on the next morning card). <paramref name="discount"/> is what the goal was worth.</summary>
        public static (string subject, string body) Receipt(int week, int paid, bool goalMet, int discount, int next, int shortfall, int owed, bool easy)
        {
            string goal = discount > 0
                ? goalMet ? $"You did what I asked, so I took {M(discount)} off." : "You didn't do what I asked. No discount."
                : "";
            string shortLine = shortfall > 0
                ? easy
                    ? $" You were {M(shortfall)} short. I put it on next Sunday."
                    : $" You were {M(shortfall)} short. I put {M(owed)} on next Sunday. That's the interest. It's also the last time."
                : "";
            string g = goal.Length > 0 ? " " + goal : "";
            switch (week)
            {
                case 1:
                    return (ReceiptSubjects[0], $"Got your {M(paid)}.{g} Next Sunday it's {M(next)}. And I want three sections in that binder. Turkey's cheap. Germany pays.{shortLine} — R.");
                case 2:
                    return (ReceiptSubjects[1], $"Paid.{g} {M(next)} next Sunday. Get your name around: 250 reputation by then and I'll take some off.{shortLine} — R.");
                case 3:
                    return (ReceiptSubjects[2], $"Paid.{g} {M(next)} next Sunday. Look like a professional: two pieces of decent gear. The customers notice. So do I.{shortLine} — R.");
                case 4:
                    return (ReceiptSubjects[3], $"Paid.{g} {M(next)} next Sunday. And keep it quiet. Heat under 60 on Sunday night and I'll knock some off. The police count too.{shortLine} — R.");
                case 5:
                    return (ReceiptSubjects[4], $"Paid.{g} One more: {M(next)}. I'll come by Friday to look at the place. Don't clean up for me.{shortLine} — R.");
                default:
                    return ("one more week", easy
                        ? $"You're short. One more week. {M(owed)} by next Sunday, and then we're done either way. — R."
                        : $"You're short. One more week, then the locks. {M(owed)} by next Sunday. — R.");
            }
        }

        public static readonly (string subject, string body) Heat40 =
            ("people", "When the heat's up, they send people. People who pay too much and argue too little. Say no to the generous ones. — R.");
        public static readonly (string subject, string body) VargaMet =
            ("varga", "Varga came by? Then you're loud. Quiet days cool things down faster than you think. Turn people away for a day or two. — R.");
        public static readonly (string subject, string body) Short =
            ("short", "You're in the red. It happens once. — R.");
        public static readonly (string subject, string body) Letterhead =
            ("the landlord", "Second night in the red. The landlord's lawyer has a lawyer. One more and I can't help you. — R.");
        public static readonly (string subject, string body) LetterheadEndless =
            ("the landlord", "The landlord's lawyer wrote. Another night or two in the red and he changes the locks. I can't help you now. — R.");
        public static readonly (string subject, string body) Raid =
            ("heard", "Everyone heard. Lie low. Pay the book anyway. One more of those and there's no shop left to pay for. — R.");
        public static readonly (string subject, string body) RaidEndless =
            ("heard", "Everyone heard. Lie low. One more of those and there's no shop left. — R.");
        public static readonly (string subject, string body) File =
            (NoSubject, "Three days. Be quiet for three days and I lose your file. — V.");
        public static readonly (string subject, string body) Quiet =
            (NoSubject, "You've been quiet. I lost your file. Don't make me find it. — V.");
        public static readonly (string subject, string body) PaidOff =
            ("paid", "Paid in full. Early. I don't know whether to be proud or suspicious. Both, probably. — R.");
        /// <summary>R1: on KEEP THE SHOP OPEN the landlord is back, and the rent climbs with your name.</summary>
        public static readonly (string subject, string body) Endless =
            ("the landlord", "The book's closed, so the landlord is back. He reads the papers too. From tonight the rent climbs with your name: " +
                             "the better known the shop, the more he wants. Welcome to owning a shop. — R.");

        // ------------------------------------------------------------------ story letters

        public static readonly (string from, string subject, string body) MarekPension =
            ("M.", "pension", "You never met an accountant, so this isn't from one. Consider it a pension contribution. — M.");
        public static readonly (string from, string subject, string body) MiraTrack =
            ("MIRA", "track 4", "We're recording. Track 4 is about a shop with a crooked sign. It's called 'Legit Enough'. Don't sue. — M.");
        public static readonly (string from, string subject, string body) YoussefTold =
            ("YOUSSEF", NoSubject, "I told her. She didn't say anything. That was worse.");

        // ------------------------------------------------------------------ news (all pinned, LOCAL, no effect)

        public static (string headline, string body) News(string id) => id switch
        {
            "plainclothes" => ("PLAINCLOTHES OFFICERS \"MORE ACTIVE\" IN OLD TOWN", "A spokesman says they blend right in. Witnesses say they tip far too much."),
            "patrols" => ("POLICE STEP UP PATROLS IN OLD TOWN", "Residents report a van that never moves and a man in it who never blinks."),
            "raid" => ("POLICE RAID \"PHOTO STUDIO\" IN OLD TOWN", "\"A printer, some paper and a bad attitude,\" says a spokesman."),
            "port_car" => ("MISSING ACCOUNTANT'S CAR FOUND AT THE PORT", "Police see no reason to assume anything. They are not assuming."),
            "port_audit" => ("PORT AUTHORITY AUDIT \"GOING VERY BADLY,\" SAYS PORT AUTHORITY", "A parcel of ledgers arrived on the prosecutor's desk. Nobody knows who sent it."),
            "lantern_gone" => ("BLUE LANTERN CANCELS SHOWS \"INDEFINITELY\"", "The manager blames artistic differences. The artist could not be reached. She's somewhere else."),
            "lantern_back" => ("BLUE LANTERN: \"MIRA IS BACK, BY POPULAR DEMAND\"", "Popular demand declined to comment."),
            "retired" => ("LOCAL MAN SELLS SHOP, PLANS TO \"DO NOTHING, PROFESSIONALLY\"", "Friends say he has been practising for years."),
            _ => (id.ToUpperInvariant(), ""),
        };

        // ------------------------------------------------------------------ Varga's people

        public static readonly string[] UndercoverGreeting =
        {
            "Nice place. Quiet. You do passports, I hear.",
            "A friend of a friend said you're the one. Didn't say which friend.",
            "I'll be honest with you, because I'm an honest person.",
            "Is this where... you know. The thing.",
            "Hi. I'm a normal customer.",
            "Don't mind me. Just a regular guy with regular problems.",
            "So this is the famous shop. Smaller than in the file. Than I heard.",
            "Lovely weather. For a passport.",
        };

        public static readonly string[] UndercoverMotivation =
        {
            "Reasons. Personal ones. Very personal. Don't write that down.",
            "I need to travel. For travelling purposes.",
            "My cousin needs it. I'm the cousin.",
            "Work. I work in... sales. Of things.",
            "It's a surprise. You'd be surprised.",
            "Let's say I'm a man with a past. And a present. Mostly a present.",
        };

        public static readonly string[] UndercoverReveal =
        {
            "Good. That's all I needed to hear.",
            "Relax. If this was an arrest, you'd be on the floor.",
            "Detective Varga looks after this street. He'd like you to contribute.",
        };

        public static readonly string[] UndercoverDeclined = { "Shame. I heard good things.", "Careful. I like that.", "Another time, maybe." };

        public const string FeePaidReply = "Pleasure doing business. We were never here.";
        public const string FeeRefusedReply = "Nobody ever does. See you soon.";
        public static string FeePayChoice(int fee) => $"Pay the \"fee\" ({M(fee)})";
        public const string FeeRefuseChoice = "I don't know what you mean.";
        public const string NotACustomerLog = "NOT A CUSTOMER";
        public const string YoussefWalks = "No. $350. That's what's left. I'll find someone who does it properly.";

        // ------------------------------------------------------------------ talk-only openings built at the door

        /// <summary>Opening lines decided when the visitor walks in (R.'s visit reads the shop); null = the beat's own.</summary>
        public static string[] TalkLines(string id, GameSession s)
        {
            if (id != CampaignCast.RVisit) return null;
            var lines = new List<string> { "So. This is what you did with my shop." };
            lines.Add(s.Standing.Reputation >= 500f
                ? "The sign's crooked. Everything else is better than I left it."
                : "The sign's crooked. So's everything else. It suits you.");
            if ((s.Campaign?.RaidsTotal ?? 0) >= 1)
                lines.Add("They raided you. I read it in the paper with my coffee. Ruined the coffee.");
            lines.Add(s.Campaign != null && s.Campaign.BookPaidOff
                ? "You paid me off early. Sunday I'm a man who used to own a shop."
                : "Sunday's the last payment. After that I'm a man who used to own a shop.");
            return lines.ToArray();
        }

        // ------------------------------------------------------------------ goals

        /// <summary>R.'s request for a week: text and target.</summary>
        public static (string text, int need) Goal(int week) => week switch
        {
            1 => ("Deliver 5 jobs", 5),
            2 => ("Own 3 handbook sections", 3),
            3 => ("Get your name around: 250 reputation", 250),
            4 => ("Two pieces of decent gear", 2),
            5 => ("Heat under 60 on Sunday night", 60),
            6 => ("Pay the book", 0),
            _ => ("Pay what you owe", 0),
        };

        public const string GoalsDone = "Book's paid. R. has no more requests.";

        // ------------------------------------------------------------------ morning card / report helpers

        /// <summary>"WEEK 2 OF 6", "EXTRA WEEK", "THE SHOP IS YOURS" (endless) or "" outside a campaign.</summary>
        public static string WeekStamp(GameSession s)
        {
            var c = s?.Campaign;
            if (c == null) return "";
            if (c.Phase == CampaignPhase.Endless) return "THE SHOP IS YOURS";
            int w = CampaignBalance.WeekOf(s.Day);
            return w > CampaignBalance.Weeks ? "EXTRA WEEK" : $"WEEK {w} OF {CampaignBalance.Weeks}";
        }

        /// <summary>The red raid block on the morning card.</summary>
        public static string RaidMorning(GameSession s)
        {
            var r = s?.Campaign?.LastRaid;
            return r == null ? "" : "RAIDED. " + RaidText(r);
        }

        /// <summary>The raid block's text under its RAIDED. title: what was seized and what went with them.</summary>
        public static string RaidText(RaidReport r)
        {
            string took = r.OrdersLost == 0 ? "Every booklet on the desk went with them."
                : r.OrdersLost == 1 ? "1 open order and every booklet on the desk went with them."
                : $"{r.OrdersLost} open orders and every booklet on the desk went with them.";
            return $"They came at six with a warrant and a van. {M(r.Seized)} seized. {took} " +
                   "Police tape on the door: no customers today.";
        }

        public const string ClosedToast = "Police tape on the door. Not today.";
        public const string RaidTonightWarning = "Lights in the van. They're coming tonight.";
        public const string EasyDebtWarning = "The landlord is patient. R. isn't, usually.";

        public static string HotNightWarning(int nights, int limit) => nights switch
        {
            1 => $"Varga's car was outside all afternoon. (1 of {limit})",
            2 => $"A van parked across the street. Nobody got out. (2 of {limit})",
            _ => $"The van is still there. ({nights} of {limit})",
        };

        public static string DebtWarning(int nights, int limit) => $"In the red: night {nights} of {limit}";
        public static string FileWarning(int dueDay) => $"Varga's file: decided {Calendar.WeekdayName(dueDay)} night";

        // ------------------------------------------------------------------ title CONTINUE line (each at most 28 characters)

        static string StreetName(RepTier t) => t switch
        {
            RepTier.Unknown => "UNKNOWN",
            RepTier.WordSpreading => "WORD SPREADING",
            RepTier.Established => "ESTABLISHED",
            RepTier.Professional => "PROFESSIONAL",
            RepTier.HighlyRespected => "HIGHLY RESPECTED",
            _ => "LEGENDARY",
        };

        public static (string line1, string line2) ContinueLine(GameSession s)
        {
            var c = s.Campaign;
            string cash = M(s.Ledger.Cash);
            if (c == null) return ($"DAY {s.Day}", cash);
            switch (c.Phase)
            {
                case CampaignPhase.Evicted:
                    return ($"EVICTED ON DAY {Ended(s)}", "NEW BUSINESS to start again");
                case CampaignPhase.ShutDown:
                    return ($"SHUT DOWN ON DAY {Ended(s)}", "NEW BUSINESS to start again");
                case CampaignPhase.Endless:
                    return ($"DAY {s.Day} · ENDLESS", $"{cash} · {StreetName(s.Standing.Tier)}");
                case CampaignPhase.EndingReady:
                    return ($"DAY {s.Day} · BOOK CLOSED", $"{cash} · THE KEYS");
            }
            int w = CampaignBalance.WeekOf(s.Day);
            if (w > CampaignBalance.Weeks) return ($"DAY {s.Day} · EXTRA WEEK", $"{cash} · OWED {M(s.BookLeft)}");
            return ($"DAY {s.Day} · WEEK {w} OF {CampaignBalance.Weeks}", $"{cash} · BOOK {M(s.BookLeft)} LEFT");
        }

        static int Ended(GameSession s) => s.Campaign.EndedDay > 0 ? s.Campaign.EndedDay : s.Day;

        // ------------------------------------------------------------------ ending and game over

        public static string EndingLetter(GameSession s)
        {
            var c = s.Campaign;
            var p = new List<string> { "Last payment's in. The book is closed. The keys were always under the mat; now they're yours." };
            float rep = s.Standing.Reputation;
            p.Add(rep >= 750f ? "Half the city knows your name, and the other half pretends not to. I never got that far."
                : rep >= 250f ? "People ask for you by name now. Not your real one. That's the trick."
                : "You kept the lights on. In this business that's most of it.");
            float heat = s.Standing.Heat;
            int raids = c?.RaidsTotal ?? 0;
            p.Add(raids >= 1 ? "They raided you and you opened again the next day. That's either brave or stupid. Usually it's both."
                : heat >= 80f ? "Varga's car is outside more than mine ever was. Watch that."
                : heat < 40f ? "Quiet. Good. Quiet is the whole job."
                : "Keep an eye on Varga. He keeps one on you.");

            var people = new List<string>();
            string brothers = c?.Arc(CampaignCast.ArcBrothers) ?? "";
            bool youssefMade = (c?.Arc(CampaignCast.ArcYoussef) ?? "") == "made";
            if (brothers == "made") people.Add("Samir sends a photo from Lyon every month. I don't know how he got my address.");
            else if (brothers == "caught" && youssefMade) people.Add("The Haddad boy says you're forgiven. He says it like he means maybe.");
            else if (brothers == "caught") people.Add("Samir Haddad gets out in the spring. Nobody's told him the shop changed hands. Let's keep it that way.");
            switch (c?.Arc(CampaignCast.ArcAccountant) ?? "")
            {
                case "kept": people.Add("The accountant's alive and the port's in trouble. Both of those are your fault."); break;
                case "sold": people.Add("They found the accountant's car. You know the rest. So do I."); break;
                case "caught": people.Add("The accountant talked. Not about you, mostly."); break;
            }
            switch (c?.Arc(CampaignCast.ArcSinger) ?? "")
            {
                case "free": people.Add("And somebody sings about this place on the radio. Change the sign before people start visiting."); break;
                case "back": people.Add("Mira Solano is back at the Blue Lantern. Don't go."); break;
            }
            if (people.Count > 0) p.Add(string.Join(" ", people));
            p.Add("Don't get greedy. — R.");
            return string.Join("\n\n", p);
        }

        public static string GameOverLetter(GameSession s)
        {
            if (s.Campaign?.Phase == CampaignPhase.ShutDown)
                return "Your printer is evidence now. So is your camera. So, technically, are you. — V.\n\nI told you not to get greedy. — R.";
            return "The locks are changed. Your things are on the street, which is where I found you. It's not personal. It's the book. — R.";
        }

        /// <summary>"EVICTED" or "SHUT DOWN" (the game-over stamp), or "" when the campaign isn't over.</summary>
        public static string GameOverStamp(GameSession s) => s.Campaign?.Phase switch
        {
            CampaignPhase.Evicted => "EVICTED",
            CampaignPhase.ShutDown => "SHUT DOWN",
            _ => "",
        };

        /// <summary>The summary table shared by the ending and game-over screens.</summary>
        public static List<(string label, string value)> Summary(GameSession s)
        {
            var c = s.Campaign;
            int delivered = 0;
            foreach (var o in s.Orders.All) if (o.Status == OrderStatus.Delivered) delivered++;
            int made = 0, caught = 0, vanished = 0, silent = 0;
            foreach (var po in s.PendingOutcomes)
            {
                if (!po.Applied) continue;
                switch (po.Kind)
                {
                    case OutcomeKind.Success: made++; break;
                    case OutcomeKind.Failed: caught++; break;
                    case OutcomeKind.Missing: vanished++; break;
                    case OutcomeKind.Unknown: silent++; break;
                }
            }
            int owned = 0;
            foreach (var cs in s.CountryList) if (cs.Owned) owned++;
            bool easy = c?.Easy ?? false;
            // A closed book shows what R.'s goals took off (paid + off = the book), not "of" the undiscounted total.
            int paid = c?.BookPaid ?? 0, off = 0;
            if (c != null) foreach (var w in c.Weeks) off += w.Discount;
            bool closed = c != null && (c.BookPaidOff || c.Phase == CampaignPhase.EndingReady || c.Phase == CampaignPhase.Endless);
            string paidText = !closed ? $"{M(paid)} of {M(CampaignBalance.Total(easy))}"
                : off > 0 ? $"{M(paid)} ({M(off)} off)" : M(paid);
            return new List<(string, string)>
            {
                ("Days in business", s.Day.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                ("Jobs delivered", delivered.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                ("Clients made it / caught", $"{made} / {caught}"),
                ("Vanished / never wrote", $"{vanished} / {silent}"),
                ("Countries in the binder", $"{owned} / {s.CountryList.Count}"),
                ("Money taken in", M(s.Ledger.LifetimeRevenue)),
                ("Paid to R.", paidText),
                ("Cash", M(s.Ledger.Cash)),
                ("Reputation", Standing.Name(s.Standing.Tier)),
                ("Heat", Standing.Name(s.Standing.HeatLevel)),
                ("Raids", (c?.RaidsTotal ?? 0).ToString(System.Globalization.CultureInfo.InvariantCulture)),
                ("Varga's people", $"spotted {c?.UndercoverSpotted ?? 0}, paid {c?.FeesPaid ?? 0}, refused {c?.FeesRefused ?? 0}"),
            };
        }

        // ------------------------------------------------------------------ ledger names

        /// <summary>Report names for the campaign's ledger kinds ("R.'s book", "\"Fees\"", "Seized by police"); others by name.</summary>
        public static string PrettyLedger(LedgerKind kind) => kind switch
        {
            LedgerKind.Book => "R.'s book",
            LedgerKind.Fine => "\"Fees\"",
            LedgerKind.Seized => "Seized by police",
            _ => kind.ToString(),
        };
    }
}
