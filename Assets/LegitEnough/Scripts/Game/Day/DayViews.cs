using System.Globalization;
using LegitEnough.Sim;
using UnityEngine;
using UnityEngine.UIElements;
using Calendar = LegitEnough.Sim.Calendar;

namespace LegitEnough.Game
{
    /// <summary>Morning card: date, overnight mail, today's deadlines and the headline (design doc §44).</summary>
    public sealed class DayStartView : Overlay
    {
        public DayStartView(GameRoot game) : base(game, "le-overlay--black")
        {
            bool campaign = S.IsCampaign;
            // The demo's Day-2 morning carries word from yesterday's client; a campaign morning carries word
            // from the story clients (Samir, Marek, Mira...). A little more room either way.
            var word = S.IsDemo || campaign ? OvernightWord(!S.IsDemo) : new System.Collections.Generic.List<Message>();
            var book = campaign ? CampaignLines() : null;
            var raid = campaign ? TodaysRaid() : null;
            string note = Note();
            // A guided campaign morning: R.'s note first, then the book (R7).
            bool noteFirst = campaign && note != null && S.TutorialActive;
            bool tall = word.Count > 0 || (campaign && (book.Count > 2 || noteFirst || raid != null));
            int pinned = 0;
            foreach (var n in S.NewsFor(S.Day))
                if (n.Effect != NewsEffect.None || n.Pinned) pinned++;
            bool dense = campaign && book.Count + word.Count * 2 + pinned + (raid != null ? 4 : 0) + (noteFirst ? 2 : 0) > 7;
            var card = Ui.El("le-daycard" + (tall ? " le-daycard--word" : "") + (dense ? " le-daycard--dense" : ""), Root)
                .At(460, tall ? 64 : 120, 1000, tall ? 960 : 840);
            card.Add(UiArt.Image(UiArt.Logo(), 3, "le-daycard__logo"));
            Ui.Text($"DAY {S.Day}", "le-daycard__day", card);
            Ui.Text(Calendar.LongDate(S.Day), "le-daycard__date", card);
            if (S.IsDemo)
                Ui.Text(S.Day >= S.Rules.LastDay ? "LAST DAY OF THE DEMO" : $"DEMO  ·  DAY {S.Day} OF {S.Rules.LastDay}", "le-daycard__demo", card);
            if (campaign) WeekStamp(card);
            if (noteFirst) Ui.Text(note, "le-daycard__note le-daycard__note--first", card).name = "daycard-note";
            if (raid != null) RaidBlock(card, raid);

            var list = Ui.El("le-daycard__list", card);
            int unread = S.Inbox.Unread;
            Ui.Text(unread > 0 ? $"✉  {unread} unread message{(unread > 1 ? "s" : "")} on the computer" : "✉  No new messages.", "le-daycard__item", list);
            if (book != null)
                foreach (var (text, cls, name) in book)
                {
                    var l = Ui.Text(text, "le-daycard__item " + cls, list);
                    if (name != null) l.name = name;
                }
            foreach (var m in word) Word(list, m);
            int dueToday = 0, pickups = 0;
            foreach (var o in S.Orders.Open())
            {
                if (o.Deadline.Day <= S.Day) dueToday++;
                if (!o.WaitsInShop && o.Deadline.Day == S.Day) pickups++;
            }
            if (dueToday > 0) Ui.Text($"⏰  {dueToday} order{(dueToday > 1 ? "s" : "")} due today" + (pickups > 0 ? $" ({pickups} pickup{(pickups > 1 ? "s" : "")})" : ""), "le-daycard__item", list);
            // Pinned items (the campaign's local headlines) show even though they change nothing in the shop.
            foreach (var n in S.NewsFor(S.Day))
                if (n.Effect != NewsEffect.None || n.Pinned) Ui.Text("▸  " + n.Headline, "le-daycard__item le-daycard__item--news", list);
            Ui.Text($"Cash: {Labels.Money(S.Ledger.Cash)}", "le-daycard__item", list);
            // On the tutorial morning R.'s pointer hangs above the button: leave it room.
            if (note != null && !noteFirst) Ui.Text(note, "le-daycard__note" + (S.TutorialActive ? " le-daycard__note--coached" : ""), card);

            if (raid != null)
            {
                // Police tape on the door: the day is skipped (it still costs rent and utilities).
                Ui.Btn("SIT IT OUT", () =>
                {
                    Close();
                    S.SitOutClosedDay();
                }, "le-btn--primary le-btn--big", card).name = "daycard-sitout";
                return;
            }
            Ui.Btn("START THE DAY", Close, "le-btn--primary le-btn--big" + (noteFirst ? " le-daycard__start--coached" : ""), card).name = "daycard-start";
        }

        /// <summary>
        /// Client mail that came in overnight, oldest first: the demo's delayed payoff (Samir's verdict), or in a
        /// campaign the story clients' word (<paramref name="storyOnly"/>: ordinary clients stay in MESSAGES).
        /// </summary>
        System.Collections.Generic.List<Message> OvernightWord(bool storyOnly)
        {
            var word = new System.Collections.Generic.List<Message>();
            foreach (var m in S.Inbox.Messages)
            {
                if (m.Read || m.Kind != MessageKind.Outcome || !m.OrderId.HasValue || m.ArrivesAt.Day != S.Day) continue;
                if (storyOnly)
                {
                    int orderId = m.OrderId.Value;
                    var po = S.PendingOutcomes.Find(p => p.OrderId == orderId);
                    if (po == null || string.IsNullOrEmpty(S.Customer(po.CustomerId).StoryId)) continue;
                }
                word.Insert(0, m);
            }
            return word;
        }

        /// <summary>"Samir made it. Reputation +17" and his own words under it.</summary>
        void Word(VisualElement list, Message m)
        {
            int orderId = m.OrderId.Value;
            var po = S.PendingOutcomes.Find(p => p.OrderId == orderId);
            if (po == null) return;
            string name = StreetName.Person(S.Customer(po.CustomerId).FirstName);
            bool good = po.Kind == OutcomeKind.Success;
            string head = po.Kind switch
            {
                OutcomeKind.Success => $"✉  {name} made it.",
                OutcomeKind.Failed => $"✉  {name} was caught.",
                _ => $"✉  Nobody has heard from {name}.",
            };
            int rep = Mathf.RoundToInt(OutcomeModel.ReputationDelta(po.Kind, po.Price, S.IsDemo));
            if (rep != 0) head += $"   Reputation {(rep > 0 ? "+" : "")}{rep}";
            Ui.Text(head, "le-daycard__item le-daycard__item--" + (good ? "good" : "bad"), list);
            Ui.Text("\"" + m.Body + "\"", "le-daycard__item le-daycard__item--quote", list);
        }

        /// <summary>R.'s note on the counter: the full game's first morning, or the demo's two days.</summary>
        string Note()
        {
            if (!S.IsDemo)
            {
                if (S.Day != 1) return null;
                // A game started WITH NOTES: R. talks you through Day 1, as in the demo.
                return S.TutorialActive && Game.ShowHints
                    ? "A note on the counter says: \"First day. Don't panic. I'll stick notes up as you go. Do what they say. - R.\""
                    : "A note on the counter says: \"Read the handbook. Flip the sign when you're ready. - R.\"";
            }
            if (S.Day == 1)
                return Game.ShowHints
                    ? "A note on the counter says: \"First day. Don't panic. I'll stick notes up as you go. Do what they say. - R.\""
                    : "A note on the counter says: \"One customer today. Read the handbook. Flip the sign when you're ready. - R.\"";
            if (S.Day >= S.Rules.LastDay)
                return "A note on the counter says: \"Busier today. Read your mail and the news before you flip the sign. - R.\"";
            return null;
        }

        // ------------------------------------------------------------------ campaign

        /// <summary>WEEK 2 OF 6, EXTRA WEEK, or THE SHOP IS YOURS (endless).</summary>
        void WeekStamp(VisualElement card)
        {
            var c = S.Campaign;
            int week = CampaignBalance.WeekOf(S.Day);
            string text, cls = "le-daycard__week";
            if (c.Phase == CampaignPhase.Endless)
            {
                text = "THE SHOP IS YOURS";
                cls += " le-daycard__week--endless";
            }
            else if (week > CampaignBalance.Weeks)
            {
                text = "EXTRA WEEK";
                cls += " le-daycard__week--extra";
            }
            else text = $"WEEK {week} OF {CampaignBalance.Weeks}";
            Ui.Text(text, cls, card).name = "daycard-week";
        }

        /// <summary>The book, R.'s request and the warnings, as (text, class, element name) lines.</summary>
        System.Collections.Generic.List<(string, string, string)> CampaignLines()
        {
            var lines = new System.Collections.Generic.List<(string, string, string)>();
            var c = S.Campaign;
            if (c == null) return lines;
            if (c.Phase == CampaignPhase.Running)
            {
                if (c.BookPaidOff) lines.Add(("R.'S BOOK  Paid off. Nothing more to pay.", "le-daycard__book le-daycard__book--paid", "daycard-book"));
                else
                {
                    int due = S.BookDueThisWeek;
                    bool sunday = S.Day % 7 == 0;
                    int days = (7 - S.Day % 7) % 7;
                    string owed = c.Owed > 0 ? $"  (incl. {Labels.Money(c.Owed)} owed)" : "";
                    if (due <= 0)
                        lines.Add(("R.'S BOOK  This week's payment: PAID", "le-daycard__book le-daycard__book--paid", "daycard-book"));
                    else if (sunday)
                        lines.Add(($"R.'S BOOK  {Labels.Money(due)} due TONIGHT{owed}", "le-daycard__book", "daycard-book"));
                    else
                        lines.Add(($"R.'S BOOK  {Labels.Money(due)} due Sunday ({days} day{(days == 1 ? "" : "s")}){owed}", "le-daycard__book", "daycard-book"));
                }
            }
            if (c.Phase == CampaignPhase.Running || c.Phase == CampaignPhase.Endless)
            {
                var g = S.Goal();
                if (g != null && !string.IsNullOrEmpty(g.Text))
                {
                    string head = c.Phase == CampaignPhase.Endless ? "LONG GAME" : "R. WANTS";
                    string progress = g.Progress.Length > 0 ? "  " + g.Progress : "";
                    lines.Add(($"{head}  {g.Text}{progress}{(g.Met ? "  DONE" : "")}",
                        "le-daycard__goal" + (g.Met ? " le-daycard__goal--met" : ""), "daycard-goal"));
                }
            }
            foreach (var w in Warnings(S)) lines.Add((w, "le-daycard__warn", null));
            return lines;
        }

        /// <summary>The counts that end a campaign, while they're running: debt nights, hot nights, Varga's file.</summary>
        internal static System.Collections.Generic.List<string> Warnings(GameSession s)
        {
            var list = new System.Collections.Generic.List<string>();
            var c = s.Campaign;
            if (c == null || c.Over) return list;
            bool endless = c.Phase == CampaignPhase.Endless;
            if (c.DebtNights > 0 && !c.Easy)
                list.Add(CampaignText.DebtWarning(c.DebtNights, endless ? CampaignBalance.DebtNightsToEvictEndless : CampaignBalance.DebtNightsToEvict));
            if (c.HotNights > 0)
                list.Add($"Heat above {Mathf.RoundToInt(CampaignBalance.RaidHeat)}: night {c.HotNights} of {(c.Easy ? CampaignBalance.RaidNightsEasy : CampaignBalance.RaidNights)}");
            if (c.FileDueDay >= s.Day && c.FileDueDay > 0)
                list.Add(c.FileDueDay == s.Day ? "Varga's file: decided tonight" : CampaignText.FileWarning(c.FileDueDay));
            return list;
        }

        /// <summary>This morning's raid (the shop stays closed today), or null.</summary>
        RaidReport TodaysRaid()
        {
            var c = S.Campaign;
            if (c == null || !c.ClosedToday) return null;
            return c.LastRaid != null && c.LastRaid.Day == S.Day ? c.LastRaid : new RaidReport { Day = S.Day };
        }

        static void RaidBlock(VisualElement card, RaidReport raid)
        {
            var block = Ui.El("le-daycard__raid", card);
            block.name = "daycard-raid";
            Ui.Text("RAIDED.", "le-daycard__raid-title", block);
            Ui.Text(CampaignText.RaidText(raid), "le-daycard__raid-text", block);
        }

        public override bool PausesGame => true;
    }

    /// <summary>End-of-day report (design doc §44).</summary>
    public sealed class DayReportView : Overlay
    {
        public DayReportView(GameRoot game) : base(game, "le-overlay--black")
        {
            var r = S.LastReport;
            bool campaign = S.IsCampaign;
            var night = campaign ? r.Campaign : null;
            // R.'s book isn't an expense of the shop: it gets its own row under the profit.
            int book = 0;
            if (campaign)
                foreach (var kv in r.Lines)
                    if (kv.Key == nameof(LedgerKind.Book)) book += kv.Value;
            var card = campaign
                ? Ui.El("le-ledger le-ledger--campaign", Root).At(460, 40, 1000, -1)
                : Ui.El("le-ledger", Root).At(460, 80, 1000, 920);
            if (campaign) card.style.minHeight = 920;
            card.name = "report-card";
            Ui.Text($"DAY {r.Day}  -  {Calendar.LongDate(r.Day)}", "le-ledger__title", card);

            Line(card, "Revenue", Labels.Money(r.Revenue));
            foreach (var kv in r.Lines)
                if (kv.Value < 0 && !(campaign && kv.Key == nameof(LedgerKind.Book))) Line(card, "  " + Pretty(kv.Key), Labels.Money(kv.Value), "le-ledger__row--minor");
            int expenses = r.Expenses + book; // book is negative
            int profit = r.Profit - book;
            Line(card, "Expenses", Labels.Money(-expenses));
            Line(card, "Profit", Labels.Money(profit), profit >= 0 ? "le-ledger__row--good" : "le-ledger__row--bad");
            if (book != 0) Line(card, "R.'s book", Labels.Money(book), "le-ledger__row--book").name = "report-book";
            if (night != null && night.Sunday && night.Week >= 1 && night.Week < CampaignBalance.Weeks && !S.Campaign.BookPaidOff)
            {
                int disc = night.Discount > 0 ? night.Discount : CampaignBalance.Discount(night.Week, S.Campaign.Easy);
                Line(card, "R.'s goal", night.GoalMet ? $"met: {Labels.Money(disc)} off next Sunday" : "missed",
                    night.GoalMet ? "le-ledger__row--goal-met" : "le-ledger__row--goal-missed").name = "report-goal";
            }
            Ui.Deco("le-ledger__rule", card);
            Line(card, "Customers", r.Customers.ToString(CultureInfo.InvariantCulture));
            Line(card, "Jobs accepted", r.JobsAccepted.ToString(CultureInfo.InvariantCulture));
            Line(card, "Jobs completed", r.JobsCompleted.ToString(CultureInfo.InvariantCulture));
            Line(card, "Orders remaining", r.OrdersOpen.ToString(CultureInfo.InvariantCulture));
            Ui.Deco("le-ledger__rule", card);
            float dRep = r.ReputationEnd - r.ReputationStart;
            float dHeat = r.HeatEnd - r.HeatStart;
            Line(card, "Reputation", $"{Mathf.RoundToInt(r.ReputationEnd)} {Arrow(dRep)}   ({StreetName.Of(S.Standing.Tier)})");
            Line(card, "Heat", $"{Mathf.RoundToInt(r.HeatEnd)} {Arrow(dHeat)}   ({Standing.Name(S.Standing.HeatLevel)})");
            Line(card, "Cash", Labels.Money(r.CashEnd), r.CashEnd >= 0 ? "" : "le-ledger__row--bad");
            if (campaign)
            {
                // The campaign's own warnings (debt nights, hot nights, the van) replace the landlord line.
                bool any = false;
                if (night != null)
                    foreach (var w in night.Warnings)
                    {
                        Ui.Text(w, "le-ledger__warn", card).name = "report-warn";
                        any = true;
                    }
                if (!any && r.CashEnd < 0)
                    Ui.Text(S.Campaign.Easy ? "The landlord is patient. R. isn't, usually." : "You're in debt. The landlord has started knocking.", "le-ledger__warn", card);
            }
            else if (r.CashEnd < 0) Ui.Text("You're in debt. The landlord has started knocking.", "le-ledger__warn", card);

            var row = Ui.El("le-row le-row--center", card);
            if (S.DemoOver)
            {
                // The demo stops here: no next day, the thank-you screen instead.
                Ui.Btn("FINISH DEMO", () =>
                {
                    Close();
                    Game.Open(new DemoEndView(Game));
                }, "le-btn--primary le-btn--big", row).name = "report-finish";
                return;
            }
            if (campaign && S.Campaign.Phase == CampaignPhase.EndingReady)
            {
                // The last payment is in: R.'s letter and THE KEYS.
                Ui.Btn("SUNDAY NIGHT", () =>
                {
                    Close();
                    Game.Open(new EndingView(Game));
                }, "le-btn--primary le-btn--big", row).name = "report-ending";
                return;
            }
            if (campaign && S.Campaign.Over)
            {
                Ui.Btn("THE END", () =>
                {
                    Close();
                    Game.Open(new GameOverView(Game));
                }, "le-btn--primary le-btn--big", row).name = "report-end";
                return;
            }
            Ui.Btn("NEXT DAY", () =>
            {
                Close();
                S.StartNextDay();
            }, "le-btn--primary le-btn--big", row).name = "report-next";
        }

        public override bool PausesGame => true;

        public override bool OnEscape() => true;

        static string Arrow(float d) => d > 0.5f ? "↑" : d < -0.5f ? "↓" : "-";

        static string Pretty(string kind) => kind switch
        {
            "Rent" => "Rent",
            "Utilities" => "Electricity & water",
            "Supplies" => "Paper, ink, booklets",
            "Equipment" => "Equipment",
            "Handbook" => "Handbook",
            "Book" => "R.'s book",
            "Fine" => "\"Fees\"",
            "Seized" => "Seized by police",
            _ => kind,
        };

        static VisualElement Line(VisualElement card, string label, string value, string extra = "")
        {
            var row = Ui.El("le-ledger__row " + extra, card);
            Ui.Text(label, "le-ledger__label", row);
            Ui.Text(value, "le-ledger__value", row);
            return row;
        }
    }

    /// <summary>
    /// The reputation tier as the street puts it. The lowest tier reads as a standing ("New in
    /// town"), not as missing data ("Unknown").
    /// </summary>
    public static class StreetName
    {
        public static string Of(RepTier tier) => tier == RepTier.Unknown ? "New in town" : Standing.Name(tier);

        /// <summary>"SAMIR" → "Samir": client names as they'd sign a letter.</summary>
        public static string Person(string name) => string.IsNullOrEmpty(name) ? name
            : CultureInfo.InvariantCulture.TextInfo.ToTitleCase(name.ToLowerInvariant());
    }

    public sealed class PauseView : Overlay
    {
        public PauseView(GameRoot game) : base(game, "le-overlay--dim")
        {
            var center = Ui.El("le-center", Root);
            var card = Ui.El("le-card le-pause", center);
            card.style.width = 600;
            card.Add(UiArt.Image(UiArt.Mark(), 4, "le-pause__mark"));
            Ui.Text("PAUSED", "le-h1", card);
            Ui.Btn("RESUME", Close, "le-btn--primary le-btn--big", card).name = "pause-resume";
            Ui.Btn("HANDBOOK", () =>
            {
                Close();
                Game.ToggleHandbook();
            }, "le-btn--big", card).name = "pause-handbook";
            Ui.Btn("SETTINGS", () => Game.Open(new SettingsView(Game)), "le-btn--big", card).name = "pause-settings";
            Ui.Btn("ACHIEVEMENTS", () => Game.Open(new AchievementsView(Game)), "le-btn--big", card).name = "pause-achievements";
            bool demo = S.IsDemo;
            if (demo)
            {
                Ui.Btn("RESTART DEMO", () => Game.Open(new ConfirmView(Game, "Start over?",
                    "Back to the title. This run of the demo is lost.", "RESTART", () =>
                    {
                        Game.NewGame((ulong)System.DateTime.Now.Ticks);
                        Game.Open(new TitleView(Game));
                    })), "le-btn--big le-btn--ghost", card).name = "pause-newgame";
                Ui.Btn("QUIT", () => Game.Open(new ConfirmView(Game, "Quit?",
                    "The demo doesn't save. Your shop closes with you.",
                    "QUIT", Game.QuitGame)), "le-btn--big le-btn--ghost", card).name = "pause-quit";
            }
            else
            {
                Ui.Btn("NEW GAME", () => Game.Open(new ConfirmView(Game, "Start a new business?",
                    "Back to the title, where NEW BUSINESS starts a new shop. Anything since the last save is lost.",
                    "NEW GAME", () =>
                    {
                        // Back to the title over a fresh backdrop: NEW BUSINESS there starts the new campaign.
                        Game.NewGame((ulong)System.DateTime.Now.Ticks);
                        Game.Open(new TitleView(Game));
                    })), "le-btn--big le-btn--ghost", card).name = "pause-newgame";
                Ui.Btn("SAVE & QUIT", SaveAndQuit, "le-btn--big le-btn--ghost", card).name = "pause-savequit";
                Ui.Text(SaveLine(), "le-muted le-pause__keys", card).name = "pause-saved";
            }
            Ui.Text("F1 hints on/off   ·   H handbook", "le-muted le-pause__keys", card);
            Ui.Text("SPACE shutter   ·   ESC back", "le-muted", card);
        }

        /// <summary>When the shop is quiet it saves right now; with customers inside, the last save stands.</summary>
        void SaveAndQuit()
        {
            if (S.CanSave(out _) || !SaveSystem.Enabled)
            {
                Game.SaveAndQuit();
                return;
            }
            var last = SaveSystem.Peek();
            Game.Open(new ConfirmView(Game, "Quit now?",
                last != null
                    ? $"Customers are still in the shop, so we can't save this moment. Next time you'll continue from {last.When}."
                    : "Customers are still in the shop, so we can't save this moment, and there's no earlier save yet.",
                "QUIT", Game.QuitGame));
        }

        /// <summary>The full game saves every morning and night, and when you quit with the shop empty.</summary>
        string SaveLine()
        {
            var last = SaveSystem.Peek();
            string when = last != null ? "Last save: " + last.When + "." : "No save yet.";
            return S.CanSave(out _) ? when + " Quitting now saves." : when + " It saves when the shop is empty.";
        }

        public override bool PausesGame => true;
    }
}
