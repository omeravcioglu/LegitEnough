using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace LegitEnough.Game
{
    /// <summary>
    /// What the store platform does for the game: the on-screen keyboard, the overlay, the Deck.
    /// The Game assembly can't reference Steam (Steam references Game), so the Steam assembly
    /// registers a factory at load, the same way achievements do.
    /// </summary>
    public interface IPlatformServices
    {
        /// <summary>"steam" or "none": for the boot log line.</summary>
        string Name { get; }
        /// <summary>Steam Deck: larger text by default, the floating keyboard for text fields.</summary>
        bool IsDeck { get; }
        /// <summary>Opens a floating keyboard over the focused field (window pixels, top-left origin). False when none was shown.</summary>
        bool ShowTextInput(Rect screenRect);
        void HideTextInput();
        /// <summary>The platform overlay opened (Steam: Shift+Tab, the Steam button, the Quick Access Menu).</summary>
        event Action OverlayOpened;
        /// <summary>Once a frame (Steam: callbacks).</summary>
        void Tick();
    }

    /// <summary>No platform: the demo, batch runs, and the full game when Steam isn't up.</summary>
    public sealed class NullPlatform : IPlatformServices
    {
        public static readonly NullPlatform Instance = new NullPlatform();

        public string Name => "none";

        /// <summary>Steam sets SteamDeck=1 for games it starts on a Deck, even when the game never initialises Steam.</summary>
        public bool IsDeck => Environment.GetEnvironmentVariable("SteamDeck") == "1";

        public bool ShowTextInput(Rect screenRect) => false;

        public void HideTextInput() { }

        public event Action OverlayOpened { add { } remove { } }

        public void Tick() { }
    }

    public static class GamePlatform
    {
        /// <summary>Set by SteamBoot at BeforeSceneLoad. Returns null when Steam can't start.</summary>
        public static Func<IPlatformServices> SteamFactory;

        public static IPlatformServices Current { get; private set; } = NullPlatform.Instance;

        /// <summary>Set by SteamBoot when RestartAppIfNecessary relaunches the game through Steam: nothing else may boot.</summary>
        public static bool Restarting;

        static VisualElement _textRoot;
        static TextField _typing;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            // Domain reload is off in the Editor: start every play session clean.
            SteamFactory = null;
            Current = NullPlatform.Instance;
            Restarting = false;
            _textRoot = null;
            _typing = null;
        }

        /// <summary>The full game outside batch mode asks Steam; the demo and batch runs get no platform.</summary>
        public static void Init(bool demo)
        {
            IPlatformServices p = null;
            if (!demo && !Application.isBatchMode && SteamFactory != null)
            {
                try
                {
                    p = SteamFactory();
                }
                catch (Exception e)
                {
                    Debug.LogWarning("LEGIT ENOUGH: platform init failed: " + e.Message);
                    p = null;
                }
            }
            Current = p ?? NullPlatform.Instance;
        }

        public static void Tick() => Current.Tick();

        /// <summary>
        /// One focus listener at the root: a focused TextField asks the platform for its floating
        /// keyboard, leaving the field puts it away. Nothing changes where fields are made.
        /// </summary>
        public static void AttachTextInput(VisualElement root)
        {
            if (root == null) return;
            _textRoot = root;
            root.RegisterCallback<FocusInEvent>(OnFocusIn, TrickleDown.TrickleDown);
            root.RegisterCallback<FocusOutEvent>(OnFocusOut, TrickleDown.TrickleDown);
        }

        static TextField FieldOf(IEventHandler target)
        {
            var ve = target as VisualElement;
            if (ve == null) return null;
            return ve as TextField ?? ve.GetFirstAncestorOfType<TextField>();
        }

        static void OnFocusIn(FocusInEvent e)
        {
            var tf = FieldOf(e.target);
            if (tf == null || tf.isReadOnly || tf == _typing) return;
            _typing = tf;
            var input = tf.Q(className: TextField.inputUssClassName) ?? (VisualElement)tf;
            var wb = input.worldBound;
            float panelW = _textRoot != null ? _textRoot.layout.width : 0f;
            float px = panelW > 0f && !float.IsNaN(panelW) ? Screen.width / panelW : 1f;
            var rect = new Rect(wb.x * px, wb.y * px, wb.width * px, wb.height * px);
            try
            {
                Current.ShowTextInput(rect);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("LEGIT ENOUGH: text input failed: " + ex.Message);
            }
        }

        static void OnFocusOut(FocusOutEvent e)
        {
            var from = FieldOf(e.target);
            if (from == null) return;
            // Focus moving inside the same field (its inner text element) keeps the keyboard up.
            var to = FieldOf(e.relatedTarget);
            if (to != null && to == from) return;
            _typing = null;
            try
            {
                Current.HideTextInput();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("LEGIT ENOUGH: text input failed: " + ex.Message);
            }
        }
    }
}
