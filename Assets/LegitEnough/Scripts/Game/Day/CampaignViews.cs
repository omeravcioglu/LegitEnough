using LegitEnough.Sim;
using UnityEngine.UIElements;

namespace LegitEnough.Game
{
    /// <summary>
    /// The campaign's end screens share one layout on the 1920x1080 stage: a stamp title, the letter on the
    /// left (on paper) and the summary ledger on the right, buttons at the bottom centre.
    /// </summary>
    public abstract class CampaignEndView : Overlay
    {
        protected readonly VisualElement Buttons;

        protected CampaignEndView(GameRoot game, string prefix, string stamp, bool bad, string letter) : base(game, "le-overlay--black le-campaign-end")
        {
            var title = Ui.Text(stamp, "le-campaign-end__stamp" + (bad ? " le-campaign-end__stamp--bad" : ""), Root).At(0, 56, GameRoot.StageWidth, -1);
            title.name = prefix + "-stamp";
            Ui.Text($"DAY {S.Day}  ·  {Calendar.LongDate(S.Day)}", "le-campaign-end__date", Root).At(0, 160, GameRoot.StageWidth, -1);

            var paper = Ui.El("le-letter", Root).At(160, 230, 820, -1);
            paper.name = prefix + "-letter";
            foreach (var para in Paragraphs(letter)) Ui.Text(para, "le-letter__text", paper);

            var sum = Ui.El("le-ledger le-campaign-end__summary", Root).At(1060, 230, 700, -1);
            sum.name = prefix + "-summary";
            Ui.Text("THE SHOP, IN NUMBERS", "le-ledger__title", sum);
            var rows = CampaignText.Summary(S);
            if (rows != null)
                foreach (var (label, value) in rows)
                {
                    var row = Ui.El("le-ledger__row", sum);
                    Ui.Text(label, "le-ledger__label", row);
                    Ui.Text(value, "le-ledger__value", row);
                }

            Buttons = Ui.El("le-row le-row--center le-campaign-end__buttons", Root).At(0, 920, GameRoot.StageWidth, -1);
        }

        /// <summary>A letter's paragraphs: blank lines split them, single line breaks stay inside one.</summary>
        static string[] Paragraphs(string letter)
        {
            if (string.IsNullOrEmpty(letter)) return new string[0];
            return letter.Replace("\r", "").Split(new[] { "\n\n" }, System.StringSplitOptions.RemoveEmptyEntries);
        }

        /// <summary>Back to the title over a fresh backdrop shop (the save stays as it was written last night).</summary>
        protected void BackToTitle()
        {
            Game.NewGame((ulong)System.DateTime.Now.Ticks);
            Game.Open(new TitleView(Game));
        }

        public override bool PausesGame => true;

        public override bool IsMenu => true;

        public override bool OnEscape() => true;

        public override void OnOpened() => Sfx.Play(SfxId.Stamp, 0.8f);
    }

    /// <summary>
    /// THE KEYS: the last payment is in (day 42, or 49 after the extra week). R.'s letter and the summary.
    /// KEEP THE SHOP OPEN goes on in endless mode; BACK TO TITLE leaves the save at this night, so CONTINUE
    /// comes back here.
    /// </summary>
    public sealed class EndingView : CampaignEndView
    {
        public EndingView(GameRoot game) : base(game, "ending", "THE KEYS", false, CampaignText.EndingLetter(game.Session))
        {
            Ui.Btn("BACK TO TITLE", BackToTitle, "le-btn--big le-btn--ghost", Buttons).name = "ending-title";
            Ui.Btn("KEEP THE SHOP OPEN", KeepOpen, "le-btn--primary le-btn--big", Buttons).name = "ending-keep";
        }

        void KeepOpen()
        {
            S.ContinueEndless();
            Close();
            S.StartNextDay();
        }
    }

    /// <summary>
    /// EVICTED (the book or the landlord) or SHUT DOWN (the second raid). The save is marked over, so the
    /// title shows how it ended and no CONTINUE.
    /// </summary>
    public sealed class GameOverView : CampaignEndView
    {
        public GameOverView(GameRoot game) : base(game, "gameover", Stamp(game.Session), true, CampaignText.GameOverLetter(game.Session))
        {
            Ui.Btn("BACK TO TITLE", BackToTitle, "le-btn--big le-btn--ghost", Buttons).name = "gameover-title";
            Ui.Btn("START OVER", StartOver, "le-btn--primary le-btn--big", Buttons).name = "gameover-again";
        }

        static string Stamp(GameSession s)
        {
            string stamp = CampaignText.GameOverStamp(s);
            return string.IsNullOrEmpty(stamp) ? "EVICTED" : stamp;
        }

        /// <summary>The title with the NEW BUSINESS card already open.</summary>
        void StartOver()
        {
            BackToTitle();
            Game.Open(new NewBusinessView(Game));
        }
    }
}
