namespace LegitEnough.Sim
{
    /// <summary>
    /// The campaign's hooks into the session flow (R.'s book, undercover visitors, raids, story arcs).
    /// Declarations only: GameSession.Campaign.cs implements them. Each call site is marked
    /// "// CAMPAIGN hook". An unimplemented partial method compiles to nothing, so a session that isn't a
    /// campaign pays nothing. C# 9 partial void: ref allowed, no out, implicitly private.
    /// </summary>
    public sealed partial class GameSession
    {
        /// <summary>Constructor: after the story queue is set up, before StartDay(1).</summary>
        partial void CampaignInit();
        /// <summary>Constructor: the welcome mail's body (R.'s book letter in a campaign).</summary>
        partial void CampaignWelcome(ref string body);
        /// <summary>StartDay, full branch, before the morning news. Set closedToday to skip walk-ins (a raid).</summary>
        partial void CampaignMorning(int day, ref bool closedToday);
        /// <summary>StartDay, after the walk-ins are planned (skipped when closed today).</summary>
        partial void CampaignPlanned(int day);
        /// <summary>OpenShop: a non-null refusal is toasted and the sign stays CLOSED.</summary>
        partial void CampaignCanOpen(ref string refusal);
        /// <summary>DailyRent: the tier part of tonight's rent (suspended while R.'s book runs).</summary>
        partial void CampaignAdjustRent(ref int tierRent);
        /// <summary>EndDay: after heat decay, before the report is built. The result goes on the report.</summary>
        partial void CampaignNightHook(ref CampaignNight night);
        /// <summary>StartNextDay, first: the ending or a game over keeps tomorrow from starting.</summary>
        partial void CampaignBlocksNextDay(ref bool blocked);
        /// <summary>ApplyOutcome, last.</summary>
        partial void CampaignOutcome(PendingOutcome po);
        /// <summary>StartVisit, before NoteVisit and the customer count.</summary>
        partial void CampaignStartVisit(Visit v, ScheduledArrival a, ref bool countsAsCustomer);
        /// <summary>BeginJobConversation, before the beat branch (AnyCountry, tokens; may swap in a resolved copy).</summary>
        partial void CampaignPrepareBeat(Visit v, ref StoryBeat beat);
        /// <summary>BeginJobConversation, right after PrepareBeat: a talk-only beat runs its own conversation.</summary>
        partial void CampaignBeginTalk(Visit v, StoryBeat beat, ref bool handled);
        /// <summary>BeginJobConversation, after the request and its lines, before the negotiation shows.</summary>
        partial void CampaignRequestBuilt(Visit v, JobRequest req);
        /// <summary>Choose, after the choices are cleared.</summary>
        partial void CampaignChoose(Visit v, string choiceId, ref bool handled);
        /// <summary>Choose, the Decline case.</summary>
        partial void CampaignDeclined(Visit v);
        /// <summary>Choose, a haggle that ends with the customer walking out: after their line, before they leave (wave 3).</summary>
        partial void CampaignWalkedOut(Visit v);
        /// <summary>AcceptJob, first.</summary>
        partial void CampaignAccept(Visit v, int price, ref bool handled);
        /// <summary>DrainPatience, at patience zero, before LeaveAngry.</summary>
        partial void CampaignPatienceOut(Visit v, ref bool handled);
        /// <summary>CancelOrder, last.</summary>
        partial void CampaignOrderCancelled(Order o);
        /// <summary>Save: inside the root state object, under the key "campaign".</summary>
        partial void CampaignWrite(JsonWriter w);
        /// <summary>Load constructor: after every other field is restored.</summary>
        partial void CampaignRead(JsonNode root);
    }
}
