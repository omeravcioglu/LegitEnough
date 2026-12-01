using System.Globalization;
using LegitEnough.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace LegitEnough.Game
{
    /// <summary>
    /// The main menu is the empty shop itself (visual direction: computer glowing, rain outside,
    /// the printer quiet, the desk lamp on), with the stamp logo and a short menu on top.
    /// The demo build stamps DEMO under the logo and adds the store link. The full game offers
    /// CONTINUE when a save exists (see <see cref="SaveSystem"/>); NEW BUSINESS then asks first.
    /// </summary>
    public sealed class TitleView : Overlay
    {
        VisualElement _credits;
        VisualElement _licenses;
        /// <summary>The save on disk (full game), or null.</summary>
        readonly SaveSummary _save;
        readonly bool _hasSave;

        public TitleView(GameRoot game) : base(game, "le-overlay--title")
        {
            game.Shop.Renderer.TitleMood = true;
            bool demo = S.IsDemo;
            // le-title--ach: the demo menu sits a little tighter so the extra row keeps the panel off the CRT.
            var panel = Ui.El("le-title le-title--ach" + (demo ? " le-title--demo" : ""), Root).At(72, 64, 520, -1);
            // The demo logo is taller (DEMO stamp under ENOUGH): x5 keeps the panel above the CRT.
            panel.Add(UiArt.Image(demo ? DemoLogo() : UiArt.Logo(), demo ? 5 : 6, "le-title__logo"));
            var menu = Ui.El("le-title__menu", panel);
            if (demo)
            {
                Ui.Btn("▶ PLAY DEMO", Close, "le-btn--menu", menu).name = "title-play";
                Ui.Btn("SETTINGS", () => Game.Open(new SettingsView(Game)), "le-btn--menu", menu).name = "title-settings";
                Ui.Btn("ACHIEVEMENTS", OpenAchievements, "le-btn--menu", menu).name = "title-achievements";
                Ui.Btn("CREDITS", ToggleCredits, "le-btn--menu", menu).name = "title-credits";
                Ui.Btn(StoreLinks.Button, StoreLinks.OpenStore, "le-btn--menu le-btn--wish", menu).name = "title-wishlist";
                Ui.Btn("QUIT", game.QuitGame, "le-btn--menu", menu).name = "title-quit";
                Ui.Text("About 15 minutes. No saves in the demo.", "le-title__note", panel);
                var foot = Ui.El("le-title__foot", panel);
                Ui.Text("McHunter Studio", "", foot);
                Ui.Text("v" + Application.version + " · DEMO", "", foot).name = "title-version";
            }
            else
            {
                _save = SaveSystem.Peek();
                _hasSave = _save != null || SaveSystem.HasSave();
                // A campaign that ended (evicted, shut down) can't be continued: the title says how it ended.
                bool over = _save != null && _save.Over;
                // Six rows like the demo's: the same tighter rows keep the panel above the CRT.
                menu.style.marginTop = 4;
                menu.style.marginBottom = 8;
                if (_hasSave && !over) Row(Ui.Btn("▶ CONTINUE", Continue, "le-btn--menu", menu)).name = "title-continue";
                Row(Ui.Btn(_hasSave && !over ? "NEW BUSINESS" : "▶ NEW BUSINESS", NewBusiness, "le-btn--menu", menu)).name = "title-play";
                Row(Ui.Btn("SETTINGS", () => Game.Open(new SettingsView(Game)), "le-btn--menu", menu)).name = "title-settings";
                Row(Ui.Btn("ACHIEVEMENTS", OpenAchievements, "le-btn--menu", menu)).name = "title-achievements";
                Row(Ui.Btn("CREDITS", ToggleCredits, "le-btn--menu", menu)).name = "title-credits";
                Row(Ui.Btn("QUIT", game.QuitGame, "le-btn--menu", menu)).name = "title-quit";
                // A campaign save carries two short lines ("DAY 17 · WEEK 3 OF 6" / "$4,210 · BOOK $3,400 LEFT", or how
                // it ended); they take the save note's place (two lines, so the panel stays above the CRT).
                if (_save != null && !string.IsNullOrEmpty(_save.Line1))
                {
                    var lines = Ui.El("le-title__campaign" + (over ? " le-title__campaign--over" : ""), panel);
                    lines.name = "title-campaign";
                    Ui.Text(_save.Line1, "le-title__campaign-line", lines).name = "title-line1";
                    if (!string.IsNullOrEmpty(_save.Line2)) Ui.Text(_save.Line2, "le-title__campaign-line le-title__campaign-line--soft", lines).name = "title-line2";
                }
                else Ui.Text(SaveNote(), "le-title__note", panel).name = "title-save";
                var foot = Ui.El("le-title__foot", panel);
                Ui.Text("McHunter Studio", "", foot);
                Ui.Text("v" + Application.version, "", foot).name = "title-version";
            }
        }

        static Button Row(Button b)
        {
            b.style.paddingTop = 2;
            b.style.paddingBottom = 2;
            return b;
        }

        /// <summary>"Saved: Day 12, after closing · $3,450 · 30 Nov 21:04", or how saving works.</summary>
        string SaveNote()
        {
            if (_save == null)
                return _hasSave ? "A saved shop is on this computer." : "Your shop saves every morning and every night.";
            string when = _save.SavedAt.HasValue
                ? " · " + _save.SavedAt.Value.ToLocalTime().ToString("d MMM HH:mm", CultureInfo.InvariantCulture)
                : "";
            return $"Saved: {_save.When} · {Labels.Money(_save.Cash)}{when}";
        }

        void Continue()
        {
            var loaded = SaveSystem.TryLoad(out string message);
            if (loaded == null)
            {
                Game.Open(new ConfirmView(Game, "Can't open your shop", message + " You can start a new business instead.",
                    "NEW BUSINESS", StartNewBusiness));
                return;
            }
            Game.ContinueGame(loaded);
            // A backup was opened instead of the last save: say so once the shop is up.
            if (message.Length > 0) Game.Toasts.Show(message, "bad");
        }

        void NewBusiness()
        {
            // Nothing to lose: no save, or a campaign that already ended.
            if (!_hasSave || (_save != null && _save.Over))
            {
                StartNewBusiness();
                return;
            }
            string which = _save != null ? $"Your saved shop ({_save.When})" : "Your saved shop";
            Game.Open(new ConfirmView(Game, "Start a new business?",
                which + " will be overwritten when the new one opens. This can't be undone.",
                "NEW BUSINESS", StartNewBusiness));
        }

        /// <summary>
        /// The NEW BUSINESS card: R.'s notes and the book. OPEN THE SHOP there starts the campaign; its first
        /// morning autosave replaces the old save.
        /// </summary>
        void StartNewBusiness()
        {
            if (_credits != null) ToggleCredits();
            Game.Open(new NewBusinessView(Game));
        }

        /// <summary>The stamp logo with the red DEMO stamp tucked under ENOUGH (70x49).</summary>
        static PixelBuffer DemoLogo()
        {
            var logo = UiArt.Logo();
            var tag = DemoArt.DemoTag();
            var b = new PixelBuffer(logo.W, Mathf.Max(logo.H, DemoArt.DemoTagY + tag.H));
            b.Blit(logo, 0, 0);
            b.Blit(tag, DemoArt.DemoTagX, DemoArt.DemoTagY);
            return b;
        }

        void OpenAchievements()
        {
            if (_credits != null) ToggleCredits();
            Game.Open(new AchievementsView(Game));
        }

        void ToggleCredits()
        {
            if (_licenses != null) ToggleLicenses();
            if (_credits != null)
            {
                _credits.RemoveFromHierarchy();
                _credits = null;
                return;
            }
            _credits = Ui.El("le-card le-credits", Root).At(640, 64, 640, -1);
            _credits.name = "title-credits-card";
            Ui.Text("CREDITS", "le-h2", _credits);
            _credits.Add(UiArt.Image(DemoArt.StudioLogo(), 3, "le-credits__studio"));
            Ui.Text("LEGIT ENOUGH: a game about paperwork that is legit enough. Made by McHunter Studio.", "le-text", _credits);
            Ui.Text("We drew every pixel, every customer and both fonts (Legit Pixel, Legit Stamp) in code, and synthesized every sound.", "le-text", _credits);
            if (S.IsDemo) Ui.Text(StoreLinks.CreditsThanks, "le-text", _credits);
            Ui.Text("Made with Unity. Steam support uses Steamworks.NET by Riley Labrecque (MIT License).", "le-muted", _credits);
            var row = Ui.El("le-row le-row--end", _credits);
            Ui.Btn("LICENSES", ToggleLicenses, "le-btn--ghost le-credits__close", row).name = "title-licenses";
            Ui.Btn("CLOSE", ToggleCredits, "le-btn--ghost le-credits__close", row);
        }

        /// <summary>Third-party notices: the licenses that ask to be shown with the game.</summary>
        void ToggleLicenses()
        {
            if (_licenses != null)
            {
                _licenses.RemoveFromHierarchy();
                _licenses = null;
                return;
            }
            _licenses = Ui.El("le-card le-credits", Root).At(640, 64, 1208, -1);
            _licenses.name = "title-licenses-card";
            Ui.Text("THIRD-PARTY NOTICES", "le-h2", _licenses);
            Ui.Text("Steamworks.NET", "le-text", _licenses);
            Ui.Text(SteamworksNetLicense, "le-muted", _licenses);
            Ui.Btn("CLOSE", ToggleLicenses, "le-btn--ghost le-credits__close", _licenses);
        }

        /// <summary>Steamworks.NET's LICENSE.md, word for word.</summary>
        const string SteamworksNetLicense =
            "The MIT License (MIT)\n\nCopyright (c) 2013-2022 Riley Labrecque\n\n" +
            "Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated " +
            "documentation files (the \"Software\"), to deal in the Software without restriction, including without limitation " +
            "the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to " +
            "permit persons to whom the Software is furnished to do so, subject to the following conditions:\n\n" +
            "The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.\n\n" +
            "THE SOFTWARE IS PROVIDED \"AS IS\", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE " +
            "WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR " +
            "COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, " +
            "ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.";

        public override bool PausesGame => true;

        /// <summary>ESC closes the licenses, then the credits card; the title itself stays.</summary>
        public override bool OnEscape()
        {
            if (_licenses != null) ToggleLicenses();
            else if (_credits != null) ToggleCredits();
            return true;
        }

        public override void OnClosed() => Game.Shop.Renderer.TitleMood = false;
    }
}
