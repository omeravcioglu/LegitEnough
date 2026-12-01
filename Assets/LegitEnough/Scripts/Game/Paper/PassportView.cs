using LegitEnough.Sim;
using UnityEngine.UIElements;

namespace LegitEnough.Game
{
    /// <summary>
    /// Open a finished booklet and look at it before it leaves your hands (design doc §23, §27). A visa
    /// shows their passport instead: its own data page on the left, our sticker on the right over a
    /// couple of entry stamps from earlier trips.
    /// </summary>
    public sealed class PassportView : Overlay
    {
        readonly FinishedDocument _doc;

        public PassportView(GameRoot game, FinishedDocument doc) : base(game, "le-overlay--dim")
        {
            _doc = doc;
            Root.RegisterCallback<ClickEvent>(_ => Close());
            var book = Ui.El("le-passport", Root).At(260, 120, 1400, 760);
            book.RegisterCallback<ClickEvent>(e => e.StopPropagation());

            if (doc.Host != null) BuildVisa(book, doc);
            else BuildBooklet(book, doc);

            var order = S.Orders.Get(doc.OrderId);
            string who = order != null ? $"Order #{order.Id} for {S.Customer(order.CustomerId).DisplayName}" : $"Order #{doc.OrderId}";
            // Above the book on its own plate: clear of the desk art, the buttons and the coach's arrow.
            var whoRow = Ui.El("le-row le-row--center", Root).At(260, 70, 1400, 44);
            whoRow.pickingMode = PickingMode.Ignore;
            Ui.Text(who + $"  -  {(doc.Host != null ? "affixed" : "bound")} {Calendar.Relative(doc.BoundAt.Day, S.Day).ToLowerInvariant()} {doc.BoundAt.Clock}", "le-passport__who", whoRow);

            var row = Ui.El("le-row le-row--center", Root).At(260, 940, 1400, 80);
            row.RegisterCallback<ClickEvent>(e => e.StopPropagation());
            string shredTitle = doc.Host != null ? "Shred this visa?" : "Shred this booklet?";
            string shredText = doc.Host != null
                ? "The sticker comes off and goes in the shredder. Their passport stays. You'll have to print and affix again."
                : "The booklet and the page are gone. You'll have to print and bind again.";
            Ui.Btn("SHRED IT", () => Game.Open(new ConfirmView(Game, shredTitle, shredText, "SHRED", () =>
            {
                S.ShredDocument(_doc.Id);
                Close();
            })), "le-btn--danger", row).name = "passport-shred";
            Ui.Btn("CLOSE", Close, "le-btn--ghost", row).name = "passport-close";
            var counter = S.CounterVisit;
            if (counter != null && counter.Order != null && !counter.Moving)
            {
                Ui.Btn($"HAND TO {counter.Customer.FirstName.ToUpperInvariant()}", () =>
                {
                    if (!S.GiveDocument(counter.Id, _doc.Id)) Game.Toasts.Show("They're not ready to take it.", "bad");
                    Close();
                }, "le-btn--primary", row);
            }
        }

        void BuildBooklet(VisualElement book, FinishedDocument doc)
        {
            var cover = Ui.El("le-passport__cover", book);
            cover.style.backgroundColor = Looks.Of(doc.BookletCover);
            var spec = S.Country(doc.Data.CountryId)?.Spec;
            Ui.Text(spec != null ? spec.DocumentHeader : "", "le-passport__cover-title", cover);
            cover.Add(UiArt.Image(UiArt.Emblem(), 6, "le-passport__emblem"));
            Ui.Text("PASSPORT", "le-passport__cover-title", cover);
            Ui.Text($"{doc.Data.Pages?.ToString() ?? "??"} PAGES", "le-passport__pages", cover);
            Ui.Text($"Cover: {Labels.Of(doc.BookletCover)}", "le-passport__meta", cover);

            var page = new DataPageView(S) { Data = doc.Data, Smudged = doc.Smudged };
            page.AddToClassList("le-datapage--book");
            book.Add(page);
            page.Refresh();
        }

        /// <summary>Their passport, open: the host data page, then the sticker page with old entry stamps.</summary>
        void BuildVisa(VisualElement book, FinishedDocument doc)
        {
            var order = S.Orders.Get(doc.OrderId);
            var customer = order != null ? S.Customer(order.CustomerId) : null;
            var left = Ui.El("le-passport__leaf le-passport__leaf--left", book);
            left.style.borderLeftColor = Looks.Of(doc.BookletCover);
            left.Add(new HostPassportView(S, doc.Host, customer, "le-hostpass--book"));

            var right = Ui.El("le-passport__leaf le-passport__leaf--right", book);
            var stamps = Ui.El("le-passport__stamps", right);
            stamps.pickingMode = PickingMode.Ignore;
            int count = 1 + (doc.Id & 1);
            for (int i = 0; i < count; i++)
            {
                var st = UiArt.Image(UiArt.EntryStamp(doc.Id * 3 + i), 3, "le-passport__stamp le-passport__stamp--" + i);
                st.pickingMode = PickingMode.Ignore;
                stamps.Add(st);
            }
            var sticker = new VisaPageView(S) { Data = doc.Data, Smudged = doc.Smudged };
            sticker.AddToClassList("le-visapage--book");
            right.Add(sticker);
            sticker.Refresh();
        }
    }
}
