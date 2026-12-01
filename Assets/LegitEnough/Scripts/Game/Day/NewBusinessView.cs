using System;
using LegitEnough.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace LegitEnough.Game
{
    /// <summary>
    /// NEW BUSINESS (full game): the one card between the title and a new campaign. Two choices:
    /// R.'S NOTES (a guided first day, or none) and THE BOOK (STANDARD or EASY). OPEN THE SHOP starts the
    /// campaign; BACK (or ESC) returns to the title. The last choices are remembered (PlayerPrefs, never in
    /// batch runs). TitleView asks about overwriting a save before this card opens.
    /// </summary>
    public sealed class NewBusinessView : Overlay
    {
        readonly Overlay _under;
        readonly Button _notes, _quick, _standard, _easy;
        readonly Label _notesHelp, _bookHelp;
        bool _tutorial;
        bool _easyBook;

        public NewBusinessView(GameRoot game) : base(game, "le-overlay--dim")
        {
            _under = game.Top; // the title (Open() adds this view after the constructor runs)
            _tutorial = GameSettings.TutorialPref;
            _easyBook = GameSettings.EasyBookPref;

            var center = Ui.El("le-center", Root);
            var card = Ui.El("le-card le-newbiz", center);
            card.name = "newbiz-card";
            Ui.Text("NEW BUSINESS", "le-h1 le-newbiz__title", card);
            Ui.Text("R. sold us the shop on credit. Here's how we start.", "le-muted le-newbiz__lede", card);

            var notes = Row(card, "R.'S NOTES");
            _notes = Ui.Btn("WITH NOTES", () => SetTutorial(true), "le-set__toggle le-newbiz__choice", notes);
            _notes.name = "newbiz-tutorial";
            _quick = Ui.Btn("JUST OPEN UP", () => SetTutorial(false), "le-set__toggle le-newbiz__choice", notes);
            _quick.name = "newbiz-quick";
            _notesHelp = Ui.Text("", "le-muted le-newbiz__help", card);
            _notesHelp.name = "newbiz-notes-help";

            var book = Row(card, "THE BOOK");
            _standard = Ui.Btn("STANDARD", () => SetEasy(false), "le-set__toggle le-newbiz__choice", book);
            _standard.name = "newbiz-standard";
            _easy = Ui.Btn("EASY", () => SetEasy(true), "le-set__toggle le-newbiz__choice", book);
            _easy.name = "newbiz-easy";
            _bookHelp = Ui.Text("", "le-muted le-newbiz__help", card);
            _bookHelp.name = "newbiz-book-help";

            if (PlayedTheDemo())
                Ui.Text("Played the demo? Day one is the same shop. Your call.", "le-muted le-newbiz__demo", card).name = "newbiz-demo";

            var row = Ui.El("le-row le-row--center le-newbiz__buttons", card);
            Ui.Btn("BACK", Close, "le-btn--big le-btn--ghost", row).name = "newbiz-back";
            Ui.Btn("OPEN THE SHOP", OpenShop, "le-btn--primary le-btn--big", row).name = "newbiz-open";
            Sync();
        }

        static VisualElement Row(VisualElement card, string label)
        {
            var row = Ui.El("le-row le-set__row le-newbiz__row", card);
            Ui.Text(label, "le-set__label", row);
            return row;
        }

        void SetTutorial(bool on)
        {
            _tutorial = on;
            Sync();
        }

        void SetEasy(bool on)
        {
            _easyBook = on;
            Sync();
        }

        void Sync()
        {
            _notes.Toggle("le-set__toggle--on", _tutorial);
            _quick.Toggle("le-set__toggle--on", !_tutorial);
            _standard.Toggle("le-set__toggle--on", !_easyBook);
            _easy.Toggle("le-set__toggle--on", _easyBook);
            _notesHelp.text = _tutorial
                ? "R. talks you through your first customer. Recommended."
                : "No notes. The hint line stays on (F1).";
            _bookHelp.text = _easyBook
                ? "Half the book. No eviction. Raids are rarer."
                : "$19,400 to R. over six weeks, every Sunday night. Fall short twice and we're out.";
        }

        /// <summary>The seed for the new campaign: the scene's fixed seed (testing), else the clock.</summary>
        ulong Seed => Game.FixedSeed != 0 ? Game.FixedSeed : (ulong)DateTime.Now.Ticks;

        void OpenShop()
        {
            GameSettings.TutorialPref = _tutorial;
            GameSettings.EasyBookPref = _easyBook;
            // Choosing the notes means wanting them: they need the hints switched on.
            if (_tutorial && !Game.ShowHints) GameSettings.SetHints(Game, true);
            // NewGame closes every overlay (this card and the title); DayFlow opens the Day-1 card.
            Game.NewGame(Seed, GameRules.FullCampaign(_tutorial, _easyBook));
        }

        /// <summary>
        /// The demo was played on this computer: its local achievement store has an unlock, a banked
        /// achievement or a stat. Never in batch runs (they keep everything in memory).
        /// </summary>
        static bool PlayedTheDemo()
        {
            if (Application.isBatchMode) return false;
            var demo = new LocalAchievementBackend(LocalAchievementBackend.DemoPrefix);
            foreach (var d in AchievementCatalog.All)
                if (demo.IsUnlocked(d.Id) || demo.IsBanked(d.Id)) return true;
            foreach (var stat in AchievementCatalog.Stats)
                if (demo.GetStat(stat) > 0) return true;
            return false;
        }

        public override bool PausesGame => true;

        public override bool IsMenu => true;

        public override void OnOpened()
        {
            if (_under != null) _under.Root.visible = false;
        }

        public override void OnClosed()
        {
            if (_under != null) _under.Root.visible = true;
        }
    }
}
