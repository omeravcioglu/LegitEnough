using System;
using LegitEnough.Sim;
using UnityEngine.UIElements;

namespace LegitEnough.Game
{
    /// <summary>
    /// The customer's handwritten client sheet (design doc §4 "they place a folder on your
    /// desk"). Formats are the customer's own; converting them is the player's job. A visa job adds
    /// the TRIP block, and their own passport lies open beside the sheet.
    /// </summary>
    public sealed class SlipView : Overlay
    {
        public SlipView(GameRoot game, int orderId) : base(game, "le-overlay--dim")
        {
            var o = S.Orders.Get(orderId);
            var c = S.Customer(o.CustomerId);
            bool visa = o.DocType == DocType.Visa && o.Host != null;
            var paper = Ui.El("le-slip" + (visa ? " le-slip--visa" : ""), Root).At(visa ? 420 : 560, visa ? 40 : 90, 800, visa ? 990 : 860);
            paper.RegisterCallback<ClickEvent>(e => e.StopPropagation());
            Root.RegisterCallback<ClickEvent>(_ => Close());
            BuildSheet(paper, S, o, c);
            if (visa)
            {
                // Their passport, open at the data page: the visa's personal fields come from here.
                var host = new HostPassportView(S, o.Host, c);
                // Below the toasts' corner, beside the sheet.
                host.At(1260, 300, 560);
                host.RegisterCallback<ClickEvent>(e => e.StopPropagation());
                Root.Add(host);
            }

            var buttons = Ui.El("le-row le-slip__buttons", paper);
            Ui.Btn("OPEN IN EDITOR", () =>
            {
                Close();
                Game.OpenComputer(orderId);
            }, "le-btn--primary", buttons).name = "slip-open-editor";
            Ui.Btn("CLOSE", Close, "le-btn--ghost", buttons).name = "slip-close";
        }

        /// <summary>Shared by this overlay and the copy pinned beside the monitor.</summary>
        public static void BuildSheet(VisualElement paper, GameSession s, Order o, CustomerProfile c)
        {
            Ui.Text("CLIENT SHEET", "le-slip__title", paper);
            Ui.Text($"Order #{o.Id}", "le-slip__order", paper);
            var lines = Ui.El("le-slip__lines", paper);
            foreach (var line in c.Slip)
            {
                var row = Ui.El("le-slip__row", lines);
                Ui.Text(line.Label + ":", "le-slip__label", row);
                Ui.Text(line.Value, "le-slip__hand", row);
            }
            bool visa = o.DocType == DocType.Visa;
            Ui.Text(visa ? "(their passport is clipped to the sheet.)" : "(no ID. no questions.)", "le-slip__aside", lines);
            if (visa && o.Trip != null && o.Trip.Count > 0)
            {
                Ui.Text("TRIP", "le-slip__section", paper);
                var trip = Ui.El("le-slip__lines le-slip__trip", paper);
                foreach (var line in o.Trip)
                {
                    var row = Ui.El("le-slip__row", trip);
                    Ui.Text(line.Label + ":", "le-slip__label", row);
                    Ui.Text(line.Value, "le-slip__hand", row);
                }
            }
            if (visa && o.Host != null)
            {
                var pass = Ui.El("le-slip__passport", paper);
                Ui.Text("THEIR PASSPORT", "le-slip__section", pass);
                Ui.Text($"{o.Host.CountryName}  ·  No. {o.Host.Number}", "le-slip__jobline", pass);
                Ui.Text($"Valid until {o.Host.Date(o.Host.Expiry)}", "le-slip__jobline", pass);
            }

            var job = Ui.El("le-slip__job", paper);
            var country = s.Country(o.CountryId).Spec;
            Ui.Text($"{country.Name.ToUpperInvariant()}  -  {Labels.Of(o.DocType)}", "le-slip__jobtitle", job);
            Ui.Text($"Agreed: {Labels.Money(o.Price)}" + (o.Urgent ? "   URGENT" : ""), "le-slip__jobline", job);
            string when = o.WaitsInShop
                ? $"Due: {Calendar.Relative(o.Deadline.Day, s.Day)} {o.Deadline.Clock} (waiting in the shop)"
                : $"Pickup: {Calendar.Relative(o.Deadline.Day, s.Day)} at {o.Deadline.Clock}";
            Ui.Text(when, "le-slip__jobline", job);
        }
    }

    /// <summary>Simple yes/no card.</summary>
    public sealed class ConfirmView : Overlay
    {
        public ConfirmView(GameRoot game, string title, string text, string confirm, Action onConfirm) : base(game, "le-overlay--dim")
        {
            // Sized to its text and centred, so short questions don't leave a slab of empty card.
            Root.style.justifyContent = Justify.Center;
            Root.style.alignItems = Align.Center;
            var card = Ui.El("le-card le-confirm", Root);
            card.style.width = 700;
            Ui.Text(title, "le-h2", card);
            Ui.Text(text, "le-text", card);
            var row = Ui.El("le-row le-row--end", card);
            Ui.Btn("CANCEL", Close, "le-btn--ghost", row).name = "confirm-cancel";
            Ui.Btn(confirm, () =>
            {
                Close();
                onConfirm?.Invoke();
            }, "le-btn--danger", row).name = "confirm-ok";
        }

        public override bool PausesGame => true;
    }

    /// <summary>What to do with a page from the printer tray.</summary>
    public sealed class PrintMenu : Overlay
    {
        public PrintMenu(GameRoot game, int pageId) : base(game, "le-overlay--dim")
        {
            var page = S.Printer.Tray.Find(p => p.Id == pageId);
            var card = Ui.El("le-card le-printmenu", Root).At(420, 120, 1080, 820);
            if (page == null)
            {
                Ui.Text("The tray is empty.", "le-h2", card);
                Ui.Btn("CLOSE", Close, "le-btn--ghost", card);
                return;
            }
            var order = S.Orders.Get(page.OrderId);
            if (page.Data.DocType == DocType.Visa)
            {
                VisaMenu(card, page, order, pageId);
                return;
            }
            Ui.Text($"PRINTED DATA PAGE  -  ORDER #{page.OrderId}", "le-h2", card);
            Ui.Text("Check it before it goes into a booklet. A booklet costs " + Labels.Money(Balance.BlankBookletCost) + ".", "le-muted", card);
            var preview = new DataPageView(S) { Data = page.Data, Smudged = page.Smudged };
            preview.AddToClassList("le-datapage--large");
            card.Add(preview);
            preview.Refresh();

            var row = Ui.El("le-row le-row--end", card);
            Ui.Btn("SHRED", () =>
            {
                S.ShredPage(pageId);
                Close();
            }, "le-btn--danger", row);
            Ui.Btn("LEAVE IT", Close, "le-btn--ghost", row).name = "print-leave";
            Ui.Btn("BIND INTO BOOKLET", () =>
            {
                S.BindPage(pageId);
                Close();
            }, "le-btn--primary", row).name = "print-bind";
        }

        /// <summary>A printed visa sticker: check it, then AFFIX it into their passport (the same BindPage command).</summary>
        void VisaMenu(VisualElement card, PrintedPage page, Order order, int pageId)
        {
            Ui.Text($"PRINTED VISA STICKER  -  ORDER #{page.OrderId}", "le-h2", card);
            Ui.Text("Check it before it goes in. A sticker costs " + Labels.Money(Balance.VisaStickerCost) + ".", "le-muted", card);
            var preview = new VisaPageView(S) { Data = page.Data, Smudged = page.Smudged };
            preview.AddToClassList("le-visapage--large");
            card.Add(preview);
            preview.Refresh();

            var row = Ui.El("le-row le-row--end", card);
            Ui.Btn("SHRED", () =>
            {
                S.ShredPage(pageId);
                Close();
            }, "le-btn--danger", row);
            Ui.Btn("LEAVE IT", Close, "le-btn--ghost", row).name = "print-leave";
            // A sticker for an order with no passport (a passport job) goes into a blank booklet instead.
            string surname = order?.Host != null ? order.Host.Surname : null;
            string label = !string.IsNullOrEmpty(surname)
                ? $"AFFIX INTO {Labels.Normalize(surname)}'S PASSPORT"
                : "STICK IT IN A BLANK BOOKLET";
            Ui.Btn(label, () =>
            {
                S.BindPage(pageId);
                Close();
            }, "le-btn--primary", row).name = "print-affix";
        }
    }
}
