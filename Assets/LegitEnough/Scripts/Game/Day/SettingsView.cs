using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace LegitEnough.Game
{
    /// <summary>
    /// The player's settings: volumes (master, music, effects), fullscreen, hints, FAST WAIT, the
    /// frame rate and larger text, plus the NEW BUSINESS card's last choices. Kept in PlayerPrefs and
    /// applied at boot. Batch runs (smoke test, store shots, trailer) neither read nor write them,
    /// so a player's choices never leak into a harness and a harness never changes them.
    /// </summary>
    public static class GameSettings
    {
        const string VolumeKey = "le.volume";
        const string FullscreenKey = "le.fullscreen";
        const string HintsKey = "le.hints";
        const string MusicKey = "le.music";
        const string SfxKey = "le.sfx";
        const string FastWaitKey = "le.fastwait";
        const string FpsKey = "le.fps";
        const string LargeTextKey = "le.largetext";
        const string TutorialKey = "le.tutorial";
        const string EasyBookKey = "le.easybook";
        public const int DefaultMusicVolume = 6;

        /// <summary>Master volume in tenths (0-10).</summary>
        public static int Volume { get; private set; } = 10;
        /// <summary>Music volume in tenths (0-10), under the master volume.</summary>
        public static int MusicVolume { get; private set; } = DefaultMusicVolume;
        /// <summary>Sound effects (and voice blips) in tenths (0-10), under the master volume.</summary>
        public static int SfxVolume { get; private set; } = 10;
        /// <summary>The effects gain on the same curve the music uses.</summary>
        public static float SfxGain => Mathf.Pow(SfxVolume / 10f, 1.5f);
        public static bool Fullscreen { get; private set; } = true;
        /// <summary>FAST WAIT: the clock runs 2x while nobody is in the shop and no screen is open.</summary>
        public static bool FastWait { get; private set; }
        /// <summary>60 or 30 frames a second (30 saves a Deck's battery).</summary>
        public static int FrameCap { get; private set; } = 60;
        /// <summary>LARGER TEXT: the small labels go up to 24px (<c>le-root--legible</c>). On by default on a Steam Deck.</summary>
        public static bool LargerText { get; private set; }

        /// <summary>NEW BUSINESS: WITH NOTES (true, the default) or JUST OPEN UP.</summary>
        public static bool TutorialPref
        {
            get => !Persist || PlayerPrefs.GetInt(TutorialKey, 1) != 0;
            set => Save(TutorialKey, value ? 1 : 0);
        }

        /// <summary>NEW BUSINESS: the EASY book (false, STANDARD, by default).</summary>
        public static bool EasyBookPref
        {
            get => Persist && PlayerPrefs.GetInt(EasyBookKey, 0) != 0;
            set => Save(EasyBookKey, value ? 1 : 0);
        }

        static bool Persist => !Application.isBatchMode;

        static FullScreenMode _lastMode = (FullScreenMode)(-1);
        static int _capCheck;

        public static void ApplySaved(GameRoot game)
        {
            Fullscreen = Screen.fullScreen;
            // A Deck starts with larger text; batch runs keep the PC layout every harness expects.
            LargerText = Persist && GamePlatform.Current.IsDeck;
            if (!Persist) return;
            Volume = Mathf.Clamp(PlayerPrefs.GetInt(VolumeKey, 10), 0, 10);
            AudioListener.volume = Volume / 10f;
            MusicVolume = Mathf.Clamp(PlayerPrefs.GetInt(MusicKey, DefaultMusicVolume), 0, 10);
            SfxVolume = Mathf.Clamp(PlayerPrefs.GetInt(SfxKey, 10), 0, 10);
            SfxPlayer.OnVolumeChanged();
            game.ShowHints = PlayerPrefs.GetInt(HintsKey, 1) != 0;
            FastWait = PlayerPrefs.GetInt(FastWaitKey, 0) != 0;
            FrameCap = PlayerPrefs.GetInt(FpsKey, 60) == 30 ? 30 : 60;
            if (PlayerPrefs.HasKey(LargeTextKey)) LargerText = PlayerPrefs.GetInt(LargeTextKey) != 0;
            if (PlayerPrefs.HasKey(FullscreenKey))
            {
                bool full = PlayerPrefs.GetInt(FullscreenKey) != 0;
                if (full != Screen.fullScreen) ApplyFullscreen(full);
                Fullscreen = full;
            }
            ApplyFrameCap();
        }

        public static void SetVolume(int tenths)
        {
            Volume = Mathf.Clamp(tenths, 0, 10);
            AudioListener.volume = Volume / 10f;
            Save(VolumeKey, Volume);
        }

        public static void SetMusicVolume(int tenths)
        {
            MusicVolume = Mathf.Clamp(tenths, 0, 10);
            Save(MusicKey, MusicVolume);
            MusicPlayer.OnVolumeChanged();
        }

        public static void SetSfxVolume(int tenths)
        {
            SfxVolume = Mathf.Clamp(tenths, 0, 10);
            Save(SfxKey, SfxVolume);
            SfxPlayer.OnVolumeChanged();
        }

        public static void SetFullscreen(bool on)
        {
            Fullscreen = on;
            ApplyFullscreen(on);
            Save(FullscreenKey, on ? 1 : 0);
        }

        public static void SetHints(GameRoot game, bool on)
        {
            game.ShowHints = on;
            Save(HintsKey, on ? 1 : 0);
        }

        public static void SetFastWait(bool on)
        {
            FastWait = on;
            Save(FastWaitKey, on ? 1 : 0);
        }

        public static void SetFrameCap(int fps)
        {
            FrameCap = fps == 30 ? 30 : 60;
            Save(FpsKey, FrameCap);
            ApplyFrameCap();
        }

        /// <summary>Switches LARGER TEXT and re-styles the open document at once.</summary>
        public static void SetLargerText(GameRoot game, bool on)
        {
            LargerText = on;
            Save(LargeTextKey, on ? 1 : 0);
            if (game != null) game.ApplyLegible();
        }

        /// <summary>
        /// Called every frame by GameRoot. Alt+Enter (or the OS) can switch fullscreen behind the
        /// settings card's back: take the new state, size it the game's way and remember it. Also
        /// re-checks the frame cap now and then, for a window dragged onto another monitor.
        /// </summary>
        public static void Poll()
        {
            if (Application.isEditor || Application.isBatchMode) return;
            if (++_capCheck >= 120)
            {
                _capCheck = 0;
                ApplyFrameCap();
            }
            var mode = Screen.fullScreenMode;
            if (mode == _lastMode) return;
            bool first = (int)_lastMode < 0;
            _lastMode = mode;
            bool full = mode != FullScreenMode.Windowed;
            // The first frame, or our own SetResolution landing: nothing changed behind our back.
            if (first || full == Fullscreen) return;
            Fullscreen = full;
            ApplyFullscreen(full);
            Save(FullscreenKey, full ? 1 : 0);
        }

        /// <summary>
        /// Smooth 60 fps (or 30 with FRAME RATE 30): vSync on a ~60 Hz display (every second refresh
        /// for 30), otherwise vSync off and a cap (Ultra's vSync would otherwise run the shop at 144 or
        /// 165 fps). Batch runs keep the plain 60 cap the trailer expects.
        /// </summary>
        public static void ApplyFrameCap()
        {
            int cap = Persist ? FrameCap : 60;
            Application.targetFrameRate = cap;
            if (Application.isBatchMode) return;
            double hz = Screen.currentResolution.refreshRateRatio.value;
            int vsync = hz >= 58.5 && hz <= 61.5 ? (cap == 30 ? 2 : 1) : 0;
            if (QualitySettings.vSyncCount != vsync) QualitySettings.vSyncCount = vsync;
        }

        /// <summary>
        /// Fullscreen fills the monitor the window is on. Windowed prefers a whole multiple of the
        /// 1920x1080 stage (crisp pixels and fonts) that fits with room for the title bar and the
        /// taskbar; on a smaller screen it falls back to the largest 16:9 window in 80% of it.
        /// </summary>
        static void ApplyFullscreen(bool on)
        {
            if (Application.isEditor || Application.isBatchMode) return;
            var di = Screen.mainWindowDisplayInfo;
            int sw = di.width, sh = di.height;
            if (sw <= 0 || sh <= 0)
            {
                sw = Display.main.systemWidth;
                sh = Display.main.systemHeight;
            }
            if (on)
            {
                Screen.SetResolution(sw, sh, FullScreenMode.FullScreenWindow);
            }
            else
            {
                int k = Mathf.Min(sw * 9 / 10 / (int)GameRoot.StageWidth, sh * 85 / 100 / (int)GameRoot.StageHeight);
                if (k >= 1)
                {
                    Screen.SetResolution((int)GameRoot.StageWidth * k, (int)GameRoot.StageHeight * k, FullScreenMode.Windowed);
                }
                else
                {
                    int w = Mathf.Min(sw * 4 / 5, sh * 4 / 5 * 16 / 9) & ~1;
                    Screen.SetResolution(w, (w * 9 / 16) & ~1, FullScreenMode.Windowed);
                }
            }
            ApplyFrameCap();
        }

        static void Save(string key, int value)
        {
            if (!Persist) return;
            PlayerPrefs.SetInt(key, value);
            PlayerPrefs.Save();
        }
    }

    /// <summary>Settings card, from the title or the pause menu. ESC or BACK returns to it.</summary>
    public sealed class SettingsView : Overlay
    {
        readonly VisualElement[] _pips = new VisualElement[10];
        readonly VisualElement[] _musicPips = new VisualElement[10];
        readonly VisualElement[] _sfxPips = new VisualElement[10];
        readonly Label _volume;
        readonly Label _music;
        readonly Label _sfx;
        /// <summary>The rows the arrow keys adjust: 0 = VOLUME, 1 = MUSIC, 2 = SFX (UP/DOWN picks).</summary>
        readonly Label[] _rowLabels = new Label[3];
        int _row;
        readonly Button _fullscreen;
        readonly Button _hints;
        readonly Button _fastWait;
        readonly Button _fps;
        readonly Button _largeText;
        /// <summary>The card that opened this one (title or pause): hidden meanwhile, so no edges show around it.</summary>
        readonly Overlay _under;
        bool _shownFull;
        bool _shownLarge;

        public SettingsView(GameRoot game) : base(game, "le-overlay--dim")
        {
            _under = game.Top; // Open() adds this view after the constructor runs
            var center = Ui.El("le-center", Root);
            var card = Ui.El("le-card le-settings", center);
            Ui.Text("SETTINGS", "le-h1 le-settings__title", card);

            var vol = Row(card, "VOLUME", out _rowLabels[0]);
            _volume = Pips(vol, "settings-volume", _pips, SetVolume, () => GameSettings.Volume);
            var mus = Row(card, "MUSIC", out _rowLabels[1]);
            _music = Pips(mus, "settings-music", _musicPips, SetMusic, () => GameSettings.MusicVolume);
            var sfx = Row(card, "SFX", out _rowLabels[2]);
            _sfx = Pips(sfx, "settings-sfx", _sfxPips, SetSfx, () => GameSettings.SfxVolume);

            var full = Row(card, "FULLSCREEN");
            _fullscreen = Ui.Btn("", () =>
            {
                GameSettings.SetFullscreen(!GameSettings.Fullscreen);
                Sync();
            }, "le-set__toggle", full);
            _fullscreen.name = "settings-fullscreen";

            bool guided = S.IsDemo || S.Rules.Tutorial;
            var hints = Row(card, guided ? "HINTS & TUTORIAL" : "HINTS");
            _hints = Ui.Btn("", () =>
            {
                GameSettings.SetHints(Game, !Game.ShowHints);
                Sync();
            }, "le-set__toggle", hints);
            _hints.name = "settings-hints";
            Ui.Text(S.IsDemo
                ? "R.'s notes on both days and the hint line at the bottom of the shop. F1 switches them in play."
                : guided
                    ? "R.'s notes on day one and the hint line at the bottom of the shop. F1 switches them in play."
                    : "The hint line at the bottom of the shop. F1 switches it in play.", "le-muted le-settings__help", card);

            var fast = Row(card, "FAST WAIT");
            _fastWait = Ui.Btn("", () =>
            {
                GameSettings.SetFastWait(!GameSettings.FastWait);
                Sync();
            }, "le-set__toggle", fast);
            _fastWait.name = "settings-fastwait";
            Ui.Text("2x clock while the shop is empty", "le-muted le-set__note", fast);

            var fps = Row(card, "FRAME RATE");
            _fps = Ui.Btn("", () =>
            {
                GameSettings.SetFrameCap(GameSettings.FrameCap == 30 ? 60 : 30);
                Sync();
            }, "le-set__toggle", fps);
            _fps.name = "settings-fps";
            Ui.Text("30 saves battery", "le-muted le-set__note", fps);

            var large = Row(card, "LARGER TEXT");
            _largeText = Ui.Btn("", () =>
            {
                GameSettings.SetLargerText(Game, !GameSettings.LargerText);
                Sync();
            }, "le-set__toggle", large);
            _largeText.name = "settings-largetext";
            Ui.Text("small labels at 24px", "le-muted le-set__note", large);

            var logs = Row(card, "LOGS");
            string logPath = Application.consoleLogPath ?? "";
            bool canOpen = !GamePlatform.Current.IsDeck && !string.IsNullOrEmpty(logPath);
            if (canOpen)
                Ui.Btn("OPEN LOG FOLDER", () => OpenLogFolder(logPath), "le-btn--small le-set__logs", logs).name = "settings-logs";
            else
                Ui.Text("Player.log", "le-set__note", logs).name = "settings-logs";
            Ui.Text(logPath, "le-muted le-set__path", card);

            var foot = Ui.El("le-row le-row--center le-settings__foot", card);
            Ui.Btn("BACK", Close, "le-btn--primary le-btn--big", foot).name = "settings-back";
            Ui.Text("▲ ▼ pick   ·   ◀ ▶ adjust   ·   ESC back", "le-muted le-settings__keys", card);
            Sync();
        }

        /// <summary>A -/pips/+ row (0-10), named "{prefix}-down", "{prefix}-1".."-10", "{prefix}-up".</summary>
        Label Pips(VisualElement row, string prefix, VisualElement[] pips, System.Action<int> set, System.Func<int> get)
        {
            Ui.Btn("-", () => set(get() - 1), "le-btn--small le-btn--icon", row).name = prefix + "-down";
            var box = Ui.El("le-row le-set__pips", row);
            for (int i = 0; i < pips.Length; i++)
            {
                int tenths = i + 1;
                var pip = Ui.Btn("", () => set(get() == tenths ? tenths - 1 : tenths), "le-set__pip", box);
                pip.name = prefix + "-" + tenths;
                pips[i] = pip;
            }
            Ui.Btn("+", () => set(get() + 1), "le-btn--small le-btn--icon", row).name = prefix + "-up";
            return Ui.Text("", "le-set__value", row);
        }

        static void OpenLogFolder(string logPath)
        {
            // Batch runs (the settings smoke) press it too: never open a file browser from them.
            if (Application.isBatchMode) return;
            string dir = System.IO.Path.GetDirectoryName(logPath);
            if (string.IsNullOrEmpty(dir)) return;
            Application.OpenURL("file://" + dir.Replace('\\', '/'));
        }

        static VisualElement Row(VisualElement card, string label)
        {
            return Row(card, label, out _);
        }

        static VisualElement Row(VisualElement card, string label, out Label text)
        {
            var row = Ui.El("le-row le-set__row", card);
            text = Ui.Text(label, "le-set__label", row);
            return row;
        }

        void SetVolume(int tenths)
        {
            _row = 0;
            GameSettings.SetVolume(tenths);
            Sync();
        }

        void SetMusic(int tenths)
        {
            _row = 1;
            GameSettings.SetMusicVolume(tenths);
            Sync();
        }

        void SetSfx(int tenths)
        {
            _row = 2;
            GameSettings.SetSfxVolume(tenths);
            Sync();
        }

        void Sync()
        {
            for (int i = 0; i < _pips.Length; i++) _pips[i].Toggle("le-set__pip--on", i < GameSettings.Volume);
            _volume.SetTextIfChanged(GameSettings.Volume * 10 + "%");
            for (int i = 0; i < _musicPips.Length; i++) _musicPips[i].Toggle("le-set__pip--on", i < GameSettings.MusicVolume);
            _music.SetTextIfChanged(GameSettings.MusicVolume * 10 + "%");
            for (int i = 0; i < _sfxPips.Length; i++) _sfxPips[i].Toggle("le-set__pip--on", i < GameSettings.SfxVolume);
            _sfx.SetTextIfChanged(GameSettings.SfxVolume * 10 + "%");
            for (int i = 0; i < _rowLabels.Length; i++) _rowLabels[i].Toggle("le-set__label--picked", i == _row);
            OnOff(_fullscreen, GameSettings.Fullscreen);
            _shownFull = GameSettings.Fullscreen;
            OnOff(_hints, Game.ShowHints);
            OnOff(_fastWait, GameSettings.FastWait);
            _fps.text = GameSettings.FrameCap == 30 ? "30 FPS" : "60 FPS";
            _fps.Toggle("le-set__toggle--on", GameSettings.FrameCap == 60);
            OnOff(_largeText, GameSettings.LargerText);
            _shownLarge = GameSettings.LargerText;
        }

        static void OnOff(Button b, bool on)
        {
            b.text = on ? "ON" : "OFF";
            b.Toggle("le-set__toggle--on", on);
        }

        public override void OnOpened()
        {
            if (_under != null) _under.Root.visible = false;
        }

        public override void OnClosed()
        {
            if (_under != null) _under.Root.visible = true;
        }

        int RowValue(int row) => row == 0 ? GameSettings.Volume : row == 1 ? GameSettings.MusicVolume : GameSettings.SfxVolume;

        public override void Tick(float dt)
        {
            // Alt+Enter while the card is up, or LARGER TEXT switched from elsewhere.
            if (_shownFull != GameSettings.Fullscreen || _shownLarge != GameSettings.LargerText) Sync();
            if (Game.Top != this) return;
            var kb = Keyboard.current;
            if (kb != null)
            {
                int pick = (kb.downArrowKey.wasPressedThisFrame ? 1 : 0) - (kb.upArrowKey.wasPressedThisFrame ? 1 : 0);
                if (pick != 0 && _row + pick >= 0 && _row + pick < _rowLabels.Length)
                {
                    _row += pick;
                    Sync();
                    Sfx.Play(SfxId.Click, 0.6f);
                }
                int step = (kb.rightArrowKey.wasPressedThisFrame ? 1 : 0) - (kb.leftArrowKey.wasPressedThisFrame ? 1 : 0);
                int now = RowValue(_row);
                if (step != 0 && now + step >= 0 && now + step <= 10)
                {
                    if (_row == 0) SetVolume(now + step);
                    else if (_row == 1) SetMusic(now + step);
                    else SetSfx(now + step);
                    Sfx.Play(SfxId.Click);
                }
            }
        }

        public override bool PausesGame => true;
    }
}
