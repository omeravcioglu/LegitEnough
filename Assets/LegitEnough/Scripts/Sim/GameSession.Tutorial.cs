namespace LegitEnough.Sim
{
    /// <summary>
    /// The guided first day (demo Day 1, or Day 1 of a full game started with R.'s notes): Samir can't
    /// be lost, the first print jams on purpose, the shop can't close before he comes and the clock holds
    /// while he's due. The rules themselves sit where they act (TutorialActive checks); this file holds
    /// the shared queries. Coach state lives in the Game layer and is never saved (see CanSave).
    /// </summary>
    public sealed partial class GameSession
    {
        /// <summary>Samir hasn't come yet, or is still in the shop.</summary>
        bool SamirPending()
        {
            foreach (var a in Director.Upcoming)
                if (a.Kind == ArrivalKind.Story && a.Beat?.BeatId == StoryCast.SamirBeatId) return true;
            foreach (var v in Visits)
                if (v.Phase != VisitPhase.Gone && v.Customer.Id == StoryCast.SamirId) return true;
            return false;
        }

        /// <summary>The first customer of a guided day is still to come or still inside (the coach and the hint line ask).</summary>
        public bool TutorialGuestPending => TutorialActive && SamirPending();
    }
}
