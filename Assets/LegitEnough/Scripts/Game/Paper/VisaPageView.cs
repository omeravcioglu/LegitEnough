using LegitEnough.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace LegitEnough.Game
{
    /// <summary>
    /// A visa sticker drawn from a <see cref="DocumentDraft"/> (DocType Visa): the editor preview, the
    /// printed sticker in the tray and the sticker inside their passport. Pastel paper in the
    /// destination's tint, guilloche lines, "VISA" in the stamp font, the class code chip, photo, field
    /// grid, a bars-only code strip and a seal. Deliberately fictional: no real security features, no MRZ.
    /// </summary>
    public sealed class VisaPageView : VisualElement
    {
        readonly GameSession _s;
        readonly Painted _pattern;
        readonly Label _header;
        readonly Label _sub;
        readonly Label _class;
        readonly PortraitView _photo;
        readonly VisualElement _noPhoto;
        readonly VisualElement _fields;
        readonly Painted _codeStrip;
        readonly VisualElement _seal;
        readonly VisualElement _smudge;
        string _key = "";
        string _sealId;

        public DocumentDraft Data;
        public bool Smudged;

        public VisaPageView(GameSession s)
        {
            _s = s;
            AddToClassList("le-visapage");
            pickingMode = PickingMode.Ignore;
            _pattern = new Painted(DrawPattern, "le-visapage__pattern");
            Add(_pattern);
            var head = Ui.El("le-visapage__head", this);
            Ui.Text("VISA", "le-visapage__visa", head);
            var titles = Ui.El("le-visapage__titles", head);
            _header = Ui.Text("", "le-visapage__header", titles);
            // The class stamp shares the line under the header with "ENTRY VISA / ...", so a long header
            // (BUNDESREPUBLIK DEUTSCHLAND) keeps one line in the narrow editor preview (Visas.uss).
            var subRow = Ui.El("le-visapage__subrow", titles);
            _sub = Ui.Text("", "le-visapage__sub", subRow);
            _class = Ui.Text("", "le-visapage__class", subRow);
            var body = Ui.El("le-visapage__body", this);
            var photoBox = Ui.El("le-visapage__photo", body);
            _photo = new PortraitView("le-visapage__portrait") { ShowGrain = true };
            _photo.pickingMode = PickingMode.Ignore;
            photoBox.Add(_photo);
            _noPhoto = Ui.Text("NO PHOTO", "le-visapage__nophoto", photoBox);
            _fields = Ui.El("le-visapage__fields", body);
            _codeStrip = new Painted(DrawCode, "le-visapage__code");
            Add(_codeStrip);
            _seal = Ui.El("le-visapage__seal", this);
            _seal.pickingMode = PickingMode.Ignore;
            _smudge = Ui.Deco("le-visapage__smudge", this);
        }

        /// <summary>Re-read the draft. Cheap when nothing changed.</summary>
        public void Refresh()
        {
            var d = Data;
            if (d == null) return;
            var country = _s.Country(d.CountryId);
            string key = d.CountryId + "|" + d.PhotoId + "|" + Smudged;
            foreach (var kv in d.Fields) key += "|" + kv.Key + "=" + kv.Value;
            if (key == _key) return;
            _key = key;

            _header.text = country != null ? country.Spec.DocumentHeader : "- NO TEMPLATE -";
            _sub.text = "ENTRY VISA  /  " + (country != null ? country.Spec.Name.ToUpperInvariant() : "");
            string cls = Labels.Normalize(d.Get(DocField.VisaClass));
            _class.text = cls.Length > 0 ? cls : "CLASS ?";
            style.backgroundColor = Looks.VisaTint(d.CountryId);
            _pattern.MarkDirtyRepaint();

            var photo = _s.Photos.Get(d.PhotoId);
            _photo.Capture = photo;
            _photo.Show(photo != null);
            _noPhoto.Show(photo == null);
            if (photo != null)
            {
                _photo.View = photo.Crop;
                _photo.Refresh();
            }

            _fields.Clear();
            var visa = country?.Spec.Visa;
            if (visa != null)
            {
                foreach (var f in visa.PersonalFields) AddField(Labels.OfVisa(f), d.Get(f));
                // The class sits in its chip; the rest of the admin block follows the personal data.
                foreach (var f in VisaSpec.AdministrativeFields)
                    if (f != DocField.VisaClass) AddField(Labels.OfVisa(f), d.Get(f));
            }
            else
            {
                foreach (var kv in d.Fields) AddField(Labels.OfVisa(kv.Key), kv.Value);
            }

            if (_sealId != d.CountryId)
            {
                _sealId = d.CountryId;
                _seal.Clear();
                if (visa != null)
                {
                    var img = UiArt.Image(UiArt.VisaSeal(d.CountryId), 3, "le-visapage__sealart");
                    img.pickingMode = PickingMode.Ignore;
                    _seal.Add(img);
                }
            }
            _smudge.Show(Smudged);
            _codeStrip.MarkDirtyRepaint();
        }

        void AddField(string label, string value)
        {
            var row = Ui.El("le-visapage__field", _fields);
            Ui.Text(label, "le-visapage__label", row);
            Ui.Text(string.IsNullOrEmpty(value) ? " " : Labels.Normalize(value), "le-visapage__value", row);
        }

        void DrawPattern(Painter2D p, Rect r)
        {
            var tint = Looks.VisaTint(Data?.CountryId);
            var ink = new Color(tint.r * 0.55f, tint.g * 0.55f, tint.b * 0.6f, 0.22f);
            // Guilloche: two families of interleaved waves, then a rosette under the seal.
            for (int k = 0; k < 9; k++)
            {
                p.BeginPath();
                float baseY = r.height * (0.1f + k * 0.1f);
                p.MoveTo(new Vector2(0f, baseY));
                for (int i = 1; i <= 48; i++)
                {
                    float x = r.width * i / 48f;
                    float y = baseY + Mathf.Sin(i * 0.5f + k * 0.7f) * 9f + Mathf.Sin(i * 0.19f + k) * 5f;
                    p.LineTo(new Vector2(x, y));
                }
                p.strokeColor = ink;
                p.lineWidth = 1.1f;
                p.Stroke();
            }
            var center = new Vector2(r.width * 0.84f, r.height * 0.72f);
            for (int k = 0; k < 4; k++)
                Draw.EllipseStroke(p, center, r.height * (0.12f + k * 0.04f), r.height * (0.12f + k * 0.04f), new Color(ink.r, ink.g, ink.b, 0.16f), 2f);
        }

        void DrawCode(Painter2D p, Rect r)
        {
            int seed = Data != null ? (Data.OrderId * 173 + Data.Get(DocField.DocumentNumber).Length * 29 + 7) : 3;
            var rng = new System.Random(seed);
            var c = new Color(0.12f, 0.12f, 0.16f, 0.7f);
            float x = 6f;
            while (x < r.width - 6f)
            {
                float w = 1f + (float)rng.NextDouble() * 3f;
                Draw.Rect(p, new Rect(x, 4f, w, r.height - 8f), c);
                x += w + 1.5f + (float)rng.NextDouble() * 3f;
            }
        }
    }
}
