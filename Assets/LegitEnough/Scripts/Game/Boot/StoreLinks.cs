using UnityEngine;

namespace LegitEnough.Game
{
    /// <summary>
    /// Where the demo sends players who want the full game: the Steam store page. Every store line in the
    /// demo goes through here, so the demo 1.0.0 launch update is one flip of <see cref="FullGameOut"/>.
    /// </summary>
    public static class StoreLinks
    {
        /// <summary>
        /// False until the demo 1.0.0 launch update. Flip to true in source on the day the full game ships; every
        /// store line follows. A plain static (like <see cref="GameRoot.DemoBuild"/>), so a test can flip it and the
        /// compiler doesn't warn about unreachable branches.
        /// </summary>
        public static bool FullGameOut = false;

        public const string StoreUrl = "https://store.steampowered.com/app/5394180/Legit_Enough/";

        /// <summary>The old name, kept for the harnesses.</summary>
        public const string WishlistUrl = StoreUrl;

        /// <summary>The store button: both texts are 17 characters, so the button keeps its width.</summary>
        public static string Button => FullGameOut ? "GET THE FULL GAME" : "WISHLIST ON STEAM";

        /// <summary>Appended to "... in the full game." nudges (starts with a space).</summary>
        public static string ToastTail => FullGameOut ? " Get it on Steam!" : " Wishlist us on Steam!";

        /// <summary>The demo's line in the title credits.</summary>
        public static string CreditsThanks => FullGameOut
            ? "Thanks for trying the demo. The full game is out now on Steam."
            : "Thanks for trying the demo. Wishlist us on Steam to hear when the shop opens for good.";

        /// <summary>The note under the demo end screen's button after it was pressed.</summary>
        public static string OpenedNote => FullGameOut
            ? "The store page opens in your browser. See you in the shop!"
            : "The store page opens in your browser. Thank you!";

        /// <summary>How many times a store button was pressed this run (the smoke test checks the wiring).</summary>
        public static int OpenCount { get; private set; }

        /// <summary>Opens the store page in the player's browser.</summary>
        public static void OpenStore()
        {
            OpenCount++;
            // Batch runs (smoke test, store shots) press the button too; never open a browser from them.
            if (Application.isBatchMode)
            {
                Debug.Log("Store page: " + StoreUrl);
                return;
            }
            // Mid-shift (a locked handbook page's button) the clock stops first: the player comes
            // back from the browser to PAUSED, not to a customer who walked out.
            if (GameRoot.Instance != null) GameRoot.Instance.PauseShift();
            Application.OpenURL(StoreUrl);
        }

        /// <summary>The old name, kept for existing call sites.</summary>
        public static void OpenWishlist() => OpenStore();
    }
}
