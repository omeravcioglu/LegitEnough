using UnityEditor;

namespace LegitEnough.EditorTools
{
    /// <summary>
    /// Legit Enough > Play Full Game in Editor: a checked menu item that makes Play mode start the
    /// full game instead of the demo. It only writes an EditorPrefs switch that GameRoot.Awake reads
    /// in the Editor (never in batch mode or a player). The player's edition comes from the build:
    /// the LE_FULL define (build-full*.ps1) makes the full game, without it the build is the demo.
    /// Steam (the overlay, the Deck keyboard, achievements) starts in the Editor too when the switch
    /// is on and the Steam client is running.
    /// </summary>
    public static class FullGameToggle
    {
        const string Menu = "Legit Enough/Play Full Game in Editor";
        /// <summary>Must match the key GameRoot.Awake reads.</summary>
        public const string PrefKey = "LegitEnough.PlayFullGameInEditor";

        [MenuItem(Menu)]
        static void Toggle()
        {
            bool full = !EditorPrefs.GetBool(PrefKey, false);
            EditorPrefs.SetBool(PrefKey, full);
            UnityEditor.Menu.SetChecked(Menu, full);
            UnityEngine.Debug.Log(full
                ? "Legit Enough: Play mode now starts the FULL GAME (Editor only). Builds are still the demo."
                : "Legit Enough: Play mode now starts the DEMO.");
        }

        [MenuItem(Menu, true)]
        static bool ToggleValidate()
        {
            UnityEditor.Menu.SetChecked(Menu, EditorPrefs.GetBool(PrefKey, false));
            return !EditorApplication.isPlaying;
        }
    }
}
