using System;
using System.Globalization;
using LegitEnough.Sim;
using UnityEngine;
using UnityEngine.UIElements;
using Calendar = LegitEnough.Sim.Calendar;

namespace LegitEnough.Game
{
    /// <summary>
    /// The computer's R.'S BOOK app (campaign only; ComputerView dispatches to it): the six installments,
    /// this week's request from R., early payment, and the heat box (what the police are up to). In endless
    /// mode: THE BOOK IS CLOSED and the LONG GAME milestones.
    /// </summary>
    public static class BookApp
    {
        /// <summary>Builds the app into the computer's main area.</summary>
        public static void Render(VisualElement into, GameRoot game)
        {
            var s = game?.Session;
            if (into == null || s == null) return;
            Ui.Text("R.'S BOOK", "le-os-h1", into).name = "book-title";
            var c = s.Campaign;
            if (c == null)
            {
                Ui.Text("No book. This shop was never R.'s.", "le-os-muted", into);
                return;
            }
            var sv = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            Ui.AddClasses(sv, "le-os-form le-os-form--full");
            into.Add(sv);

            if (c.Phase == CampaignPhase.Endless || c.Phase == CampaignPhase.EndingReady)
            {
                Ui.Text("THE BOOK IS CLOSED", "le-book__closed", sv).name = "book-closed";
                Ui.Text($"Paid to R.: {Labels.Money(c.BookPaid)}. The shop is ours. The landlord is back, and the rent climbs with our name.", "le-os-text", sv);
                LongGame(sv, s);
                HeatBox(sv, s);
                return;
            }

            int total = CampaignBalance.Total(c.Easy);
            Ui.Text($"Cash: {Labels.Money(s.Ledger.Cash)}    Paid to R.: {Labels.Money(c.BookPaid)} of {Labels.Money(total)}    Left: {Labels.Money(s.BookLeft)}", "le-os-text", sv).name = "book-summary";
            if (c.Easy) Ui.Text("The easy book: half the payments, no eviction.", "le-os-muted", sv);

            Table(sv, s);
            Goal(sv, s);
            Buttons(sv, game);
            HeatBox(sv, s);
        }

        /// <summary>Changes whenever the app must re-render.</summary>
        public static string StateKey(GameSession s)
        {
            var c = s?.Campaign;
            if (c == null) return "none";
            var g = c.Phase == CampaignPhase.Running || c.Phase == CampaignPhase.Endless ? s.Goal() : null;
            return string.Join("|", new[]
            {
                c.Phase.ToString(), s.Day.ToString(CultureInfo.InvariantCulture), s.Ledger.Cash.ToString(CultureInfo.InvariantCulture),
                c.BookPaid.ToString(CultureInfo.InvariantCulture), c.PaidThisWeek.ToString(CultureInfo.InvariantCulture),
                c.Owed.ToString(CultureInfo.InvariantCulture), c.BookPaidOff ? "off" : "on", c.Weeks.Count.ToString(CultureInfo.InvariantCulture),
                Mathf.RoundToInt(s.Standing.Heat).ToString(CultureInfo.InvariantCulture), c.Raids.ToString(CultureInfo.InvariantCulture),
                c.HotNights.ToString(CultureInfo.InvariantCulture), c.FileDueDay.ToString(CultureInfo.InvariantCulture),
                g != null ? g.Have + "/" + g.Need + (g.Met ? "+" : "-") : "",
            });
        }

        // ------------------------------------------------------------------ the book

        static void Table(VisualElement parent, GameSession s)
        {
            var c = s.Campaign;
            int now = CampaignBalance.WeekOf(s.Day);
            var table = Ui.El("le-book__table", parent);
            var head = Ui.El("le-os-row le-os-row--head", table);
            foreach (var h in new[] { "WEEK", "DUE", "AMOUNT", "PAID", "NOTE" }) Ui.Text(h, "le-os-cell", head);
            int weeks = now > CampaignBalance.Weeks || c.Weeks.Count > CampaignBalance.Weeks ? CampaignBalance.Weeks + 1 : CampaignBalance.Weeks;
            for (int w = 1; w <= weeks; w++)
            {
                var rec = c.Weeks.Find(x => x.Week == w);
                bool current = rec == null && w == now;
                var row = Ui.El("le-os-row" + (current ? " le-book__row--now" : ""), table);
                row.name = "book-week-" + w;
                Ui.Text(w > CampaignBalance.Weeks ? "EXTRA" : w.ToString(CultureInfo.InvariantCulture), "le-os-cell", row);
                int sunday = w * 7;
                Ui.Text("Sun " + Calendar.ShortDate(sunday), "le-os-cell", row);
                int amount;
                string paid, note, noteCls = "";
                if (rec != null)
                {
                    amount = rec.Due;
                    paid = Labels.Money(rec.Paid);
                    if (rec.Shortfall > 0)
                    {
                        note = $"short {Labels.Money(rec.Shortfall)}";
                        noteCls = " le-os-bad";
                    }
                    else if (rec.Discount > 0)
                    {
                        note = $"{Labels.Money(rec.Discount)} off (goal)";
                        noteCls = " le-os-good";
                    }
                    else note = rec.GoalMet ? "goal met" : "paid";
                    if (rec.GoalMet && rec.Shortfall == 0 && rec.Discount == 0 && w < CampaignBalance.Weeks) note = "goal met";
                }
                else if (current)
                {
                    amount = s.BookDueThisWeek + c.PaidThisWeek;
                    paid = c.PaidThisWeek > 0 ? Labels.Money(c.PaidThisWeek) : "-";
                    note = c.BookPaidOff ? "paid off" : s.Day == sunday ? "due tonight" : "this week";
                    if (c.DiscountNext > 0 && !c.BookPaidOff) note += $", {Labels.Money(c.DiscountNext)} off";
                    if (c.Owed > 0 && !c.BookPaidOff) note += $", {Labels.Money(c.Owed)} owed";
                }
                else if (w < now)
                {
                    amount = CampaignBalance.Installment(w, c.Easy);
                    paid = "-";
                    note = c.BookPaidOff ? "paid off" : "";
                }
                else
                {
                    amount = CampaignBalance.Installment(w, c.Easy);
                    paid = c.BookPaidOff ? "paid off" : "-";
                    note = "";
                }
                Ui.Text(Labels.Money(amount), "le-os-cell", row);
                Ui.Text(paid, "le-os-cell", row);
                Ui.Text(note, "le-os-cell" + noteCls, row);
            }
        }

        static void Goal(VisualElement parent, GameSession s)
        {
            var c = s.Campaign;
            var box = Ui.El("le-book__goal", parent);
            box.name = "book-goal";
            if (c.BookPaidOff)
            {
                Ui.Text("Book's paid. R. has no more requests.", "le-os-text", box);
                return;
            }
            var g = s.Goal();
            if (g == null || string.IsNullOrEmpty(g.Text))
            {
                Ui.Text("R. has no request this week.", "le-os-text", box);
                return;
            }
            box.Toggle("le-book__goal--met", g.Met);
            int week = CampaignBalance.WeekOf(s.Day);
            int disc = CampaignBalance.Discount(week, c.Easy);
            Ui.Text("R. WANTS", "le-os-text le-os-strong", box);
            Ui.Text(g.Text + (g.Progress.Length > 0 ? "   " + g.Progress : ""), "le-os-text", box);
            if (disc > 0)
                Ui.Text(g.Met ? $"Done. If it still holds on Sunday night, R. takes {Labels.Money(disc)} off next week."
                    : $"Do it by Sunday night and R. takes {Labels.Money(disc)} off next week.", g.Met ? "le-os-good" : "le-os-muted", box);
        }

        static void Buttons(VisualElement parent, GameRoot game)
        {
            var s = game.Session;
            var c = s.Campaign;
            if (c.BookPaidOff) return;
            int due = s.BookDueThisWeek;
            int left = s.BookLeft;
            var row = Ui.El("le-row le-row--wrap le-book__buttons", parent);
            var pay = Ui.Btn(due > 0 ? $"PAY THIS WEEK NOW ({Labels.Money(due)})" : "THIS WEEK IS PAID", () =>
            {
                if (!s.PayBookNow()) game.Toasts.Show("Not enough cash in the box.", "bad");
            }, "le-os-btn", row);
            pay.name = "book-pay";
            pay.SetEnabled(due > 0 && s.Ledger.Cash >= due);
            var off = Ui.Btn($"PAY OFF THE BOOK ({Labels.Money(left)})", () => game.Open(new ConfirmView(game, "Pay off the book?",
                $"{Labels.Money(left)} to R. now, and the shop is paid for. R. stops asking for things, so no more discounts. The ending still comes on day {CampaignBalance.EndingDay}.",
                "PAY IT OFF", () =>
                {
                    if (!s.PayOffBook()) game.Toasts.Show("Not enough cash in the box.", "bad");
                })), "le-os-btn", row);
            off.name = "book-payoff";
            off.SetEnabled(left > 0 && s.Ledger.Cash >= left);
            Ui.Text("Money paid to R. is safe if the police come.", "le-os-muted", parent);
        }

        // ------------------------------------------------------------------ heat (S9)

        static void HeatBox(VisualElement parent, GameSession s)
        {
            var c = s.Campaign;
            int heat = Mathf.RoundToInt(s.Standing.Heat);
            var box = Ui.El("le-book__heat" + (heat >= 60 ? " le-book__heat--high" : heat >= 40 ? " le-book__heat--watched" : ""), parent);
            box.name = "book-heat";
            Ui.Text($"HEAT {heat} — {Standing.Name(s.Standing.HeatLevel).ToUpperInvariant()}", "le-book__heat-title", box);
            string what = heat >= 80 ? "Not everyone at the counter is a customer, and Varga's people come often now."
                : heat >= 60 ? "Not everyone at the counter is a customer. Varga knows the address."
                : heat >= 40 ? "Not everyone at the counter is a customer."
                : "Quiet. The police have other shops to watch.";
            int hotLimit = c.Easy ? CampaignBalance.RaidNightsEasy : CampaignBalance.RaidNights;
            Ui.Text($"{what} {Words(hotLimit)} nights above {Mathf.RoundToInt(CampaignBalance.RaidHeat)} in a row means a raid. Quiet days cool things down.", "le-os-text", box);
            int raidLimit = c.Easy ? CampaignBalance.RaidsToShutDownEasy : CampaignBalance.RaidsToShutDown;
            string hot = c.HotNights > 0 ? $"    Nights above {Mathf.RoundToInt(CampaignBalance.RaidHeat)}: {c.HotNights} of {hotLimit}" : "";
            Ui.Text($"Raids: {c.Raids} of {raidLimit}{hot}", "le-os-text" + (c.Raids > 0 || c.HotNights > 0 ? " le-os-bad" : ""), box).name = "book-raids";
            string file = c.FileDueDay >= s.Day && c.FileDueDay > 0
                ? (c.FileDueDay == s.Day ? "Varga's file: open, decided tonight." : $"Varga's file: open, decided {Calendar.WeekdayName(c.FileDueDay)} night.") + " Stay under 60 until then."
                : "Varga's file: nothing open on us.";
            Ui.Text(file, "le-os-text" + (c.FileDueDay >= s.Day && c.FileDueDay > 0 ? " le-os-bad" : ""), box).name = "book-file";
        }

        static string Words(int n) => n switch { 3 => "Three", 4 => "Four", _ => n.ToString(CultureInfo.InvariantCulture) };

        // ------------------------------------------------------------------ endless

        /// <summary>The LONG GAME milestones (they mirror existing achievements; none are new).</summary>
        static void LongGame(VisualElement parent, GameSession s)
        {
            Ui.Text("LONG GAME", "le-os-h2", parent);
            int owned = 0;
            foreach (var cs in s.CountryList) if (cs.Owned) owned++;
            int top = 0, slots = 0;
            foreach (EquipmentSlot slot in Enum.GetValues(typeof(EquipmentSlot)))
            {
                slots++;
                if (s.Equipment[slot].Tier >= 3) top++;
            }
            int delivered = 0;
            foreach (var o in s.Orders.All) if (o.Status == OrderStatus.Delivered) delivered++;
            Milestone(parent, "Every section in the binder", owned, s.CountryList.Count);
            Milestone(parent, "The top-of-the-line kit", top, slots);
            Milestone(parent, "Reputation 1,000", Mathf.RoundToInt(s.Standing.Reputation), 1000);
            Milestone(parent, "$10,000 in the drawer", s.Ledger.Cash, 10000);
            Milestone(parent, "100 passports delivered", delivered, 100);
        }

        static void Milestone(VisualElement parent, string text, int have, int need)
        {
            var row = Ui.El("le-os-row", parent);
            bool met = have >= need;
            Ui.Text(text, "le-os-cell", row);
            Ui.Text(met ? "DONE" : $"{Math.Max(0, Math.Min(have, need)).ToString("N0", CultureInfo.InvariantCulture)} / {need.ToString("N0", CultureInfo.InvariantCulture)}",
                "le-os-cell" + (met ? " le-os-good" : ""), row);
        }
    }
}
