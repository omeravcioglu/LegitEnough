using System.Collections.Generic;
using LegitEnough.Sim;
using UnityEngine.UIElements;

namespace LegitEnough.Game
{
    /// <summary>
    /// The data page of the passport a visa customer brought: what the visa's personal fields are copied
    /// from. Their own passport is a plain cream page in its own date format. One we made earlier
    /// (a returning client) is our old data page, typos and all.
    /// </summary>
    public sealed class HostPassportView : VisualElement
    {
        public HostPassportView(GameSession s, HostPassport host, CustomerProfile customer, string extraClasses = null)
        {
            AddToClassList("le-hostpass");
            Ui.AddClasses(this, extraClasses);
            pickingMode = PickingMode.Ignore;
            if (host == null) return;

            var ours = host.IsOurs ? OurDocument(s, host.FromDocumentId) : null;
            if (ours != null)
            {
                AddToClassList("le-hostpass--ours");
                Ui.Text("ONE OF OURS", "le-hostpass__tag", this);
                var page = new DataPageView(s) { Data = ours.Data, Smudged = ours.Smudged };
                page.AddToClassList("le-hostpass__ourpage");
                Add(page);
                page.Refresh();
                return;
            }

            var head = Ui.El("le-hostpass__head", this);
            Ui.Text("PASSPORT", "le-hostpass__title", head);
            Ui.Text(host.CountryName, "le-hostpass__country", head);
            var body = Ui.El("le-hostpass__body", this);
            var photoBox = Ui.El("le-hostpass__photo", body);
            if (customer != null)
            {
                var face = new PortraitView("le-hostpass__face") { Capture = ClientFace.MugShot(customer), ShowGrain = false };
                face.pickingMode = PickingMode.Ignore;
                photoBox.Add(face);
            }
            var fields = Ui.El("le-hostpass__fields", body);
            Field(fields, "SURNAME", host.Surname);
            Field(fields, "GIVEN NAMES", host.GivenNames);
            Field(fields, "NATIONALITY", host.Nationality);
            Field(fields, "DATE OF BIRTH", host.Date(host.DateOfBirth));
            Field(fields, "DATE OF EXPIRY", host.Date(host.Expiry));
            Field(fields, "PASSPORT NO.", host.Number);
        }

        static void Field(VisualElement parent, string label, string value)
        {
            var row = Ui.El("le-hostpass__field", parent);
            Ui.Text(label, "le-hostpass__label", row);
            Ui.Text(string.IsNullOrEmpty(value) ? " " : value, "le-hostpass__value", row);
        }

        /// <summary>The booklet we bound for this client earlier, if its order is still on file.</summary>
        static FinishedDocument OurDocument(GameSession s, int documentId)
        {
            foreach (var o in s.Orders.All)
                if (o.Document != null && o.Document.Id == documentId) return o.Document;
            return null;
        }
    }

    /// <summary>A customer's face as a passport-style photo (client files, their own passport).</summary>
    internal static class ClientFace
    {
        public static PhotoCapture MugShot(CustomerProfile c) => new PhotoCapture
        {
            Id = c.Id,
            CustomerId = c.Id,
            Look = c.Look,
            Pose = HeadPose.Center,
            Expression = c.Behavior.Resting,
            Glasses = new List<GlassesStyle>(c.Look.Glasses),
            HatOn = c.Look.Hat != HatStyle.None,
            Backdrop = Backdrop.LightGray,
            Zoom = 2f,
            PanY = 0.3f,
            SensorHeightPx = 2000,
        };
    }
}
