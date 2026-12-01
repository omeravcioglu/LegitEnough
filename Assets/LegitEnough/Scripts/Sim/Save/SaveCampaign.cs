using System;
using System.Collections.Generic;

namespace LegitEnough.Sim
{
    /// <summary>
    /// Save and load for the campaign (spec_campaign 9, WAVE2_SPEC R13): all of <see cref="CampaignState"/>, the
    /// campaign's random generator and the campaign half of every saved night report, under the root key
    /// "campaign". Written only when the session is a campaign; a sandbox save has no such key.
    /// </summary>
    public sealed partial class GameSession
    {
        const string CampaignKey = "campaign";

        partial void CampaignWrite(JsonWriter w)
        {
            var c = Campaign;
            if (c == null) return;
            w.Key(CampaignKey).BeginObject();
            w.Key("rng");
            CampaignRng.WriteState(w);
            w.PropEnum("phase", c.Phase).Prop("easy", c.Easy);
            w.Prop("paidThisWeek", c.PaidThisWeek).Prop("owed", c.Owed).Prop("discountNext", c.DiscountNext);
            w.Prop("bookPaid", c.BookPaid).Prop("bookPaidOff", c.BookPaidOff);
            w.Prop("debtNights", c.DebtNights).Prop("hotNights", c.HotNights).Prop("raids", c.Raids).Prop("raidsTotal", c.RaidsTotal);
            w.Prop("fileDueDay", c.FileDueDay).Prop("lastUndercoverDay", c.LastUndercoverDay);
            w.Prop("raidTonight", c.RaidTonight).Prop("closedToday", c.ClosedToday).Prop("vargaMet", c.VargaMet);
            w.Prop("heat40Sent", c.Heat40Sent).Prop("plainclothesSent", c.PlainclothesSent).Prop("forceUndercover", c.ForceUndercover);
            w.Prop("debugHot", c.DebugHotTonight);
            w.Prop("undercoverSeen", c.UndercoverSeen).Prop("undercoverSpotted", c.UndercoverSpotted);
            w.Prop("feesPaid", c.FeesPaid).Prop("feesRefused", c.FeesRefused).Prop("filesOpened", c.FilesOpened);
            w.Prop("endedDay", c.EndedDay).Prop("marekCountry", c.MarekCountry);
            w.Key("lastRaid");
            if (c.LastRaid == null) w.Null();
            else w.BeginObject().Prop("day", c.LastRaid.Day).Prop("seized", c.LastRaid.Seized).Prop("ordersLost", c.LastRaid.OrdersLost).EndObject();

            w.Key("weeks").BeginArray();
            foreach (var r in c.Weeks)
            {
                w.BeginObject();
                w.Prop("week", r.Week).Prop("due", r.Due).Prop("paid", r.Paid).Prop("shortfall", r.Shortfall).Prop("discount", r.Discount).Prop("goalMet", r.GoalMet);
                w.EndObject();
            }
            w.EndArray();
            w.Key("deferred").BeginArray();
            foreach (var d in c.Deferred) w.BeginObject().Prop("day", d.Day).Prop("id", d.Id).Prop("arg", d.Arg).EndObject();
            w.EndArray();
            w.Key("arcs").BeginArray();
            foreach (var kv in c.Arcs) w.BeginArray().Value(kv.Key).Value(kv.Value).EndArray();
            w.EndArray();

            // The campaign half of the saved night reports, by report index.
            w.Key("nights").BeginArray();
            for (int i = 0; i < Reports.Count; i++)
            {
                var n = Reports[i].Campaign;
                if (n == null) continue;
                w.BeginObject();
                w.Prop("report", i).Prop("collected", n.Collected).Prop("due", n.Due).Prop("shortfall", n.Shortfall).Prop("discount", n.Discount);
                w.Prop("sunday", n.Sunday).Prop("goalMet", n.GoalMet).Prop("week", n.Week).Prop("owedAfter", n.OwedAfter);
                w.PropEnum("phaseAfter", n.PhaseAfter).Prop("raidTonight", n.RaidTonight).Prop("debtNights", n.DebtNights).Prop("hotNights", n.HotNights);
                w.Key("warnings").BeginArray();
                foreach (var s in n.Warnings) w.Value(s);
                w.EndArray();
                w.EndObject();
            }
            w.EndArray();
            w.EndObject();
        }

        partial void CampaignRead(JsonNode root)
        {
            if (!Rules.Campaign || IsDemo) return;
            var n = root?[CampaignKey];
            var c = new CampaignState { Easy = Rules.EasyBook };
            CampaignRng = new Rng(Seed, CampaignBalance.RngStream);
            Campaign = c;
            RestoreCampaignCast();
            if (n == null || n.IsNull) return; // A campaign saved before its state was written: start the book fresh.

            CampaignRng.ReadState(n.Need("rng"));
            c.Phase = n.Enum("phase", CampaignPhase.Running);
            c.Easy = n.Flag("easy", c.Easy);
            c.PaidThisWeek = n.Int("paidThisWeek");
            c.Owed = n.Int("owed");
            c.DiscountNext = n.Int("discountNext");
            c.BookPaid = n.Int("bookPaid");
            c.BookPaidOff = n.Flag("bookPaidOff");
            c.DebtNights = n.Int("debtNights");
            c.HotNights = n.Int("hotNights");
            c.Raids = n.Int("raids");
            c.RaidsTotal = n.Int("raidsTotal", c.Raids);
            c.FileDueDay = n.Int("fileDueDay");
            c.LastUndercoverDay = n.Int("lastUndercoverDay", -100);
            c.RaidTonight = n.Flag("raidTonight");
            c.ClosedToday = n.Flag("closedToday");
            c.VargaMet = n.Flag("vargaMet");
            c.Heat40Sent = n.Flag("heat40Sent");
            c.PlainclothesSent = n.Flag("plainclothesSent");
            c.ForceUndercover = n.Flag("forceUndercover");
            c.DebugHotTonight = n.Flag("debugHot");
            c.UndercoverSeen = n.Int("undercoverSeen");
            c.UndercoverSpotted = n.Int("undercoverSpotted");
            c.FeesPaid = n.Int("feesPaid");
            c.FeesRefused = n.Int("feesRefused");
            c.FilesOpened = n.Int("filesOpened");
            c.EndedDay = n.Int("endedDay");
            c.MarekCountry = n.Str("marekCountry", "");
            var lr = n["lastRaid"];
            if (lr != null && !lr.IsNull) c.LastRaid = new RaidReport { Day = lr.Int("day"), Seized = lr.Int("seized"), OrdersLost = lr.Int("ordersLost") };

            foreach (var r in n.Each("weeks"))
                c.Weeks.Add(new WeekRecord
                {
                    Week = r.Int("week"), Due = r.Int("due"), Paid = r.Int("paid"), Shortfall = r.Int("shortfall"),
                    Discount = r.Int("discount"), GoalMet = r.Flag("goalMet"),
                });
            foreach (var d in n.Each("deferred"))
                c.Deferred.Add(new DeferredEffect { Day = d.Int("day"), Id = d.Str("id", ""), Arg = d.Int("arg") });
            foreach (var a in n.Each("arcs"))
            {
                string key = a[0]?.AsString("") ?? "";
                if (key.Length > 0) c.Arcs[key] = a[1]?.AsString("") ?? "";
            }

            foreach (var nn in n.Each("nights"))
            {
                int i = nn.Int("report", -1);
                if (i < 0 || i >= Reports.Count) continue;
                var night = new CampaignNight
                {
                    Collected = nn.Int("collected"), Due = nn.Int("due"), Shortfall = nn.Int("shortfall"), Discount = nn.Int("discount"),
                    Sunday = nn.Flag("sunday"), GoalMet = nn.Flag("goalMet"), Week = nn.Int("week"), OwedAfter = nn.Int("owedAfter"),
                    PhaseAfter = nn.Enum("phaseAfter", CampaignPhase.Running), RaidTonight = nn.Flag("raidTonight"),
                    DebtNights = nn.Int("debtNights"), HotNights = nn.Int("hotNights"),
                };
                foreach (var s in nn.Each("warnings")) night.Warnings.Add(s.AsString(""));
                Reports[i].Campaign = night;
            }
        }

        /// <summary>
        /// The campaign's people are handcrafted, not generated: a load that met them as generated profiles gets the
        /// real ones back (in place, so the client list keeps its order), and photos that shared the stand-in's look
        /// share the real look again.
        /// </summary>
        void RestoreCampaignCast()
        {
            foreach (var p in CampaignCast.CreateProfiles())
            {
                var old = Clients.Peek(p.Id);
                if (old != null && old.StoryId != null) continue; // Already the handcrafted one.
                Clients.Register(p);
                if (old == null) continue;
                foreach (var photo in Photos.All)
                    if (photo.CustomerId == p.Id && ReferenceEquals(photo.Look, old.Look)) photo.Look = p.Look;
            }
        }
    }
}
