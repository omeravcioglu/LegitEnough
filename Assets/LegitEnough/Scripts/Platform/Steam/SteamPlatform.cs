using System;
using LegitEnough.Game;
using Steamworks;
using UnityEngine;

namespace LegitEnough.Steam
{
    /// <summary>
    /// The Steam side of <see cref="IPlatformServices"/>: the overlay (pause when it opens), the floating
    /// on-screen keyboard for text fields on a Steam Deck or in Big Picture, and the Deck itself.
    /// Made by <see cref="SteamBoot"/> only after SteamAPI is up.
    /// </summary>
    sealed class SteamPlatform : IPlatformServices
    {
        // Kept in fields: a collected callback stops firing.
        readonly Callback<GameOverlayActivated_t> _overlay;
        readonly Callback<FloatingGamepadTextInputDismissed_t> _kbDismissed;
        readonly bool _deck;
        bool _kbUp;
        float _kbAt = -10f;

        public event Action OverlayOpened;

        public SteamPlatform()
        {
            _overlay = Callback<GameOverlayActivated_t>.Create(OnOverlay);
            _kbDismissed = Callback<FloatingGamepadTextInputDismissed_t>.Create(_ => _kbUp = false);
            try
            {
                _deck = SteamUtils.IsSteamRunningOnSteamDeck();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Steam] Deck check failed: " + e.Message);
                _deck = NullPlatform.Instance.IsDeck;
            }
        }

        public string Name => "steam";

        public bool IsDeck => _deck;

        public bool ShowTextInput(Rect r)
        {
            if (!(_deck || SteamUtils.IsSteamInBigPictureMode())) return false;
            // Single line for every field: dates hold letters ("12 MAR 1985") and numbers are alphanumeric.
            bool shown = SteamUtils.ShowFloatingGamepadTextInput(
                EFloatingGamepadTextInputMode.k_EFloatingGamepadTextInputModeModeSingleLine,
                Mathf.RoundToInt(r.x), Mathf.RoundToInt(r.y), Mathf.RoundToInt(r.width), Mathf.RoundToInt(r.height));
            _kbUp = shown;
            _kbAt = Time.unscaledTime;
            return shown;
        }

        public void HideTextInput()
        {
            if (_kbUp) SteamUtils.DismissFloatingGamepadTextInput();
            _kbUp = false;
        }

        void OnOverlay(GameOverlayActivated_t e)
        {
            if (e.m_bActive == 0) return;
            // The floating keyboard may report itself as an overlay: typing in the editor must never
            // pop the pause card over it.
            if (_kbUp || Time.unscaledTime - _kbAt < 1f) return;
            OverlayOpened?.Invoke();
        }

        public void Tick() => SteamBoot.Pump();
    }
}
