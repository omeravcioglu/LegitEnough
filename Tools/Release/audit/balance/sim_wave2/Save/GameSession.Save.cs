using System;
using System.Collections.Generic;
using System.Reflection;

namespace LegitEnough.Sim
{
    /// <summary>
    /// Save and load for a campaign. A save is a complete snapshot of everything that affects play,
    /// the private random generator state included, so a loaded campaign continues exactly as the
    /// saved one would have (Tools/SimTests/SaveTests.cs proves it). Saves happen while nobody is in
    /// the shop: visits carry callbacks and a live photo sitting, so they never span a save. That
    /// covers the night report, the morning before the sign flips and any quiet moment in the day.
    /// The demo never saves.
    /// </summary>
    public sealed partial class GameSession
    {
        /// <summary>The tracker part of a loaded save, until the achievement tracker attaches and takes it.</summary>
        JsonNode _savedTracker;

        internal bool HasSavedTrackerState => _savedTracker != null;

        internal JsonNode TakeSavedTrackerState()
        {
            var n = _savedTracker;
            _savedTracker = null;
            return n;
        }

        /// <summary>True when the campaign can be saved right now (full game, empty shop, no photo sitting).</summary>
        public bool CanSave(out string reason)
        {
            reason = "";
            if (IsDemo)
            {
                reason = "The demo doesn't save.";
                return false;
            }
            if (TutorialActive && Phase != DayPhase.Closed)
            {
                // R.'s notes (the coach) aren't saved: the guided day saves tonight, at the report.
                reason = "R.'s first day doesn't save until tonight.";
                return false;
            }
            if (ActivePhoto != null)
            {
                reason = "Someone is sitting for a photo.";
                return false;
            }
            foreach (var v in Visits)
            {
                if (v.Phase == VisitPhase.Gone) continue;
                reason = "Customers are still in the shop.";
                return false;
            }
            return true;
        }

        public bool CanSave() => CanSave(out _);

        // ------------------------------------------------------------------ write

        internal void WriteState(JsonWriter w)
        {
            w.Prop("seed", Seed);
            w.Key("rng");
            Rng.WriteState(w);
            w.Key("rules");
            WriteRules(w, Rules);
            w.PropEnum("phase", Phase);
            w.Key("clock").BeginObject().Prop("day", Clock.Day).Prop("minute", Clock.Minute).Prop("running", Clock.Running).EndObject();
            w.Key("standing");
            Standing.Write(w);
            w.Key("ledger");
            Ledger.Write(w);

            w.Key("countries").BeginArray();
            foreach (var c in CountryList)
            {
                w.BeginObject();
                w.Key("spec");
                SaveData.Spec(w, c.Spec);
                // The handbook usually *is* the current spec (same object): only a stale one is written out.
                w.Key("handbook");
                if (c.HandbookSpec == null) w.Null();
                else if (ReferenceEquals(c.HandbookSpec, c.Spec)) w.Value("current");
                else SaveData.Spec(w, c.HandbookSpec);
                w.Prop("owned", c.Owned).Prop("accepting", c.AcceptingJobs);
                w.Prop("riskMod", c.RiskModifier).Prop("riskUntil", c.RiskModifierUntilDay);
                w.Prop("priceMul", c.PriceMultiplier).Prop("priceUntil", c.PriceMultiplierUntilDay);
                w.Prop("jobsDone", c.JobsDone).Prop("ruleDay", c.LastRuleChangeDay).Prop("rule", c.LastRuleChange);
                w.Prop("fullGameOnly", c.FullGameOnly);
                w.Prop("visaMul", c.VisaDemandMultiplier).Prop("visaUntil", c.VisaDemandUntilDay).Prop("ruleVisa", c.LastRuleChangeVisa);
                w.EndObject();
            }
            w.EndArray();

            w.Key("equipment").BeginArray();
            foreach (var kv in Equipment)
                w.BeginObject().PropEnum("slot", kv.Key).Prop("id", kv.Value?.Id).Prop("tier", kv.Value?.Tier ?? 1).EndObject();
            w.EndArray();

            w.Key("clients");
            Clients.Write(w);

            // Booklets: one table, referenced by id from the desk and from the orders (the same object
            // can be both, and ShredDocument compares references).
            var docs = new List<FinishedDocument>();
            var seen = new HashSet<FinishedDocument>();
            foreach (var d in DeskDocuments)
                if (d != null && seen.Add(d)) docs.Add(d);
            foreach (var o in Orders.All)
                if (o.Document != null && seen.Add(o.Document)) docs.Add(o.Document);
            w.Key("documents").BeginArray();
            foreach (var d in docs) SaveData.Document(w, d);
            w.EndArray();
            w.Key("desk").BeginArray();
            foreach (var d in DeskDocuments) w.Value(d.Id);
            w.EndArray();

            w.Key("orders");
            Orders.Write(w);
            w.Key("photos");
            Photos.Write(w, Clients);
            w.Key("inbox");
            Inbox.Write(w);
            w.Key("director");
            Director.Write(w);
            w.Key("printer");
            Printer.Write(w);
            w.Key("rig").BeginObject();
            w.PropEnum("backdrop", Rig.Backdrop).Prop("zoom", Rig.Zoom).Prop("panX", Rig.PanX).Prop("panY", Rig.PanY);
            w.Prop("swap", Rig.BackdropSwapRemaining).PropEnum("pending", Rig.PendingBackdrop);
            w.EndObject();

            w.Key("counterCash").BeginArray();
            foreach (var c in CounterCash) SaveData.Cash(w, c);
            w.EndArray();
            w.Key("outcomes").BeginArray();
            foreach (var p in PendingOutcomes) SaveData.Outcome(w, p);
            w.EndArray();
            w.Key("reports").BeginArray();
            foreach (var r in Reports) SaveData.Report(w, r);
            w.EndArray();

            w.Key("news").BeginArray();
            foreach (var n in News) SaveData.News(w, n);
            w.EndArray();
            w.Key("world").BeginObject();
            w.Prop("nextNewsId", _nextNewsId).Prop("trafficMul", _trafficMultiplier).Prop("trafficUntil", _trafficUntilDay);
            w.Prop("outageStart", _outageStart).Prop("outageEnd", _outageEnd).Prop("outageDay", _outageDay);
            w.Prop("internetDownDay", _internetDownDay).Prop("saleMul", _saleMultiplier).Prop("saleUntil", _saleUntilDay);
            w.Prop("printerBroken", PrinterBroken);
            w.EndObject();

            w.Key("story").BeginArray();
            foreach (var b in _storyQueue) SaveData.Beat(w, b);
            w.EndArray();
            w.Key("flags").BeginArray();
            foreach (var f in _flags) w.Value(f);
            w.EndArray();

            w.Key("ids").BeginObject();
            w.Prop("visit", _nextVisitId).Prop("page", _nextPageId).Prop("doc", _nextDocId).Prop("cash", _nextCashId);
            w.EndObject();
            w.Prop("counterFreeFor", _counterFreeFor);
            w.Key("today").BeginObject();
            w.Prop("repStart", _repAtStart).Prop("heatStart", _heatAtStart).Prop("customers", _customersToday);
            w.Prop("accepted", _jobsAcceptedToday).Prop("completed", _jobsCompletedToday).Prop("messages", _messagesToday);
            w.EndObject();
            w.Key("visas").BeginObject();
            w.Prop("licensed", VisaLicensed).Prop("delivered", VisasDelivered).PropEnum("forceNext", _forceNextDocType);
            w.Prop("forceCountry", _forceNextCountry).Prop("forceCustomer", _forceNextCustomer);
            w.EndObject();

            CampaignWrite(w); // CAMPAIGN hook: writes its own "campaign" member (nothing outside a campaign)

            if (Achievements != null)
            {
                w.Key("tracker");
                Achievements.Write(w);
            }
        }

        /// <summary>
        /// The rules are written field by field through reflection (plain values only), so a rule
        /// added later (a tutorial switch, a relaxed mode...) is saved without touching this code.
        /// </summary>
        static void WriteRules(JsonWriter w, GameRules rules)
        {
            w.BeginObject();
            foreach (var f in typeof(GameRules).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                object v = f.GetValue(rules);
                switch (v)
                {
                    case bool b: w.Prop(f.Name, b); break;
                    case int i: w.Prop(f.Name, i); break;
                    case float x: w.Prop(f.Name, x); break;
                    case string s: w.Prop(f.Name, s); break;
                    case Enum e: w.Key(f.Name).Value(e.ToString()); break;
                }
            }
            w.EndObject();
        }

        static GameRules ReadRules(JsonNode n)
        {
            var rules = new GameRules();
            if (n == null) return rules;
            foreach (var f in typeof(GameRules).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                var v = n[f.Name];
                if (v == null || f.IsInitOnly) continue;
                var t = f.FieldType;
                if (t == typeof(bool)) f.SetValue(rules, v.AsBool((bool)f.GetValue(rules)));
                else if (t == typeof(int)) f.SetValue(rules, v.AsInt((int)f.GetValue(rules)));
                else if (t == typeof(float)) f.SetValue(rules, v.AsFloat((float)f.GetValue(rules)));
                else if (t == typeof(string)) f.SetValue(rules, v.AsString((string)f.GetValue(rules)));
                else if (t.IsEnum && v.Kind == JsonKind.String)
                {
                    try { f.SetValue(rules, Enum.Parse(t, v.Text)); }
                    catch (ArgumentException) { }
                }
            }
            return rules;
        }

        // ------------------------------------------------------------------ read

        internal static GameSession ReadState(JsonNode root, int version = SaveCodec.Version)
        {
            var rules = ReadRules(root["rules"]);
            // Format 1 (wave-1 sandbox saves) wrote Tutorial = true for every game; none of them was guided.
            if (version < 2) rules.Tutorial = false;
            return new GameSession(root.ULong("seed"), rules, root);
        }

        /// <summary>Rebuilds a campaign from a save. Mirrors the main constructor, minus Day 1.</summary>
        GameSession(ulong seed, GameRules rules, JsonNode n)
        {
            Seed = seed;
            Rules = rules ?? GameRules.Full();
            Rng = new Rng(seed, 1);
            Rng.ReadState(n.Need("rng"));
            Ledger = new Ledger(0);
            Ledger.Read(n.Need("ledger"));
            Standing.Read(n.Need("standing"));

            var clock = n.Need("clock");
            Clock.Day = clock.Int("day", 1);
            Clock.Minute = clock.Float("minute", Balance.MorningMinute);
            Clock.Running = clock.Flag("running");
            Phase = n.Enum("phase", DayPhase.Morning);

            Clients = new ClientDatabase(seed);
            var cast = new List<CustomerProfile>(StoryCast.CreateProfiles());
            if (IsDemo) cast.AddRange(DemoCast.CreateProfiles());
            Clients.Read(n.Need("clients"), cast);

            // Countries in their saved order; a country added by a later version joins at the end.
            var content = new Dictionary<string, CountrySpec>();
            var contentOrder = new List<CountrySpec>();
            foreach (var spec in Sim.Countries.CreateAll())
            {
                if (IsDemo) DemoCast.Tune(spec);
                content[spec.Id] = spec;
                contentOrder.Add(spec);
            }
            foreach (var cn in n.Each("countries"))
            {
                var sn = cn.Need("spec");
                content.TryGetValue(sn.Str("id", ""), out var fresh);
                var spec = SaveData.ReadSpec(sn, fresh);
                if (Countries.ContainsKey(spec.Id)) continue;
                var hn = cn["handbook"];
                CountrySpec handbook = hn == null || hn.IsNull ? null
                    : hn.Kind == JsonKind.String ? spec
                    : SaveData.ReadSpec(hn, fresh);
                var state = new CountryState
                {
                    Spec = spec,
                    HandbookSpec = handbook,
                    Owned = cn.Flag("owned"),
                    AcceptingJobs = cn.Flag("accepting", true),
                    RiskModifier = cn.Float("riskMod"),
                    RiskModifierUntilDay = cn.Int("riskUntil"),
                    PriceMultiplier = cn.Float("priceMul", 1f),
                    PriceMultiplierUntilDay = cn.Int("priceUntil"),
                    JobsDone = cn.Int("jobsDone"),
                    LastRuleChangeDay = cn.Int("ruleDay", -100),
                    LastRuleChange = cn.Str("rule", ""),
                    FullGameOnly = cn.Flag("fullGameOnly"),
                    VisaDemandMultiplier = cn.Float("visaMul", 1f),
                    VisaDemandUntilDay = cn.Int("visaUntil"),
                    LastRuleChangeVisa = cn.Flag("ruleVisa"),
                };
                Countries[spec.Id] = state;
                CountryList.Add(state);
            }
            foreach (var spec in contentOrder)
            {
                if (Countries.ContainsKey(spec.Id)) continue;
                var state = new CountryState { Spec = spec, HandbookSpec = spec, Owned = spec.OwnedAtStart };
                state.FullGameOnly = IsDemo && Array.IndexOf(GameRules.DemoCountries, spec.Id) < 0;
                Countries[spec.Id] = state;
                CountryList.Add(state);
            }

            var owned = new Dictionary<EquipmentSlot, EquipmentDef>();
            foreach (var en in n.Each("equipment"))
            {
                var slot = en.EnumOrNull<EquipmentSlot>("slot");
                if (slot.HasValue) owned[slot.Value] = SaveData.ReadEquipment(en.Str("id"), slot.Value, en.Int("tier", 1));
            }
            foreach (EquipmentSlot slot in Enum.GetValues(typeof(EquipmentSlot)))
                Equipment[slot] = owned.TryGetValue(slot, out var e) ? e : EquipmentCatalog.Starter(slot);
            Printer = new Printer(Equipment[EquipmentSlot.Printer]);
            Printer.Read(n.Need("printer"));

            var docs = new Dictionary<int, FinishedDocument>();
            foreach (var dn in n.Each("documents"))
            {
                var d = SaveData.ReadDocument(dn);
                docs[d.Id] = d;
            }
            foreach (var id in n.Each("desk"))
                if (docs.TryGetValue(id.AsInt(), out var d)) DeskDocuments.Add(d);
            Orders.Read(n.Need("orders"), docs);
            Photos.Read(n.Need("photos"), Clients);
            Inbox.Read(n.Need("inbox"));
            Director.Read(n.Need("director"));

            var rig = n["rig"];
            if (rig != null)
            {
                Rig.Backdrop = rig.Enum("backdrop", Backdrop.White);
                Rig.Zoom = rig.Float("zoom", 1f);
                Rig.PanX = rig.Float("panX");
                Rig.PanY = rig.Float("panY", CameraRig.DefaultPanY);
                Rig.BackdropSwapRemaining = rig.Float("swap");
                Rig.PendingBackdrop = rig.EnumOrNull<Backdrop>("pending");
            }

            foreach (var c in n.Each("counterCash")) CounterCash.Add(SaveData.ReadCash(c));
            foreach (var p in n.Each("outcomes")) PendingOutcomes.Add(SaveData.ReadOutcome(p));
            foreach (var r in n.Each("reports")) Reports.Add(SaveData.ReadReport(r));
            foreach (var i in n.Each("news")) News.Add(SaveData.ReadNews(i));

            var world = n["world"];
            if (world != null)
            {
                _nextNewsId = world.Int("nextNewsId", 1);
                _trafficMultiplier = world.Float("trafficMul", 1f);
                _trafficUntilDay = world.Int("trafficUntil");
                _outageStart = world.Float("outageStart", -1f);
                _outageEnd = world.Float("outageEnd", -1f);
                _outageDay = world.Int("outageDay");
                _internetDownDay = world.Int("internetDownDay");
                _saleMultiplier = world.Float("saleMul", 1f);
                _saleUntilDay = world.Int("saleUntil");
                PrinterBroken = world.Flag("printerBroken");
            }

            foreach (var b in n.Each("story"))
            {
                var beat = SaveData.ReadBeat(b);
                if (beat != null) _storyQueue.Add(beat);
            }
            foreach (var f in n.Each("flags")) _flags.Add(f.AsString(""));

            var ids = n["ids"];
            _nextVisitId = ids?.Int("visit", 1) ?? 1;
            _nextPageId = ids?.Int("page", 1) ?? 1;
            _nextDocId = ids?.Int("doc", 1) ?? 1;
            _nextCashId = ids?.Int("cash", 1) ?? 1;
            _counterFreeFor = n.Float("counterFreeFor");
            var today = n["today"];
            if (today != null)
            {
                _repAtStart = today.Float("repStart");
                _heatAtStart = today.Float("heatStart");
                _customersToday = today.Int("customers");
                _jobsAcceptedToday = today.Int("accepted");
                _jobsCompletedToday = today.Int("completed");
                _messagesToday = today.Int("messages");
            }
            var visas = n["visas"];
            if (visas != null)
            {
                VisaLicensed = visas.Flag("licensed");
                VisasDelivered = visas.Int("delivered");
                _forceNextDocType = visas.EnumOrNull<DocType>("forceNext");
                _forceNextCountry = visas.Str("forceCountry");
                _forceNextCustomer = visas.Int("forceCustomer");
            }
            _savedTracker = n["tracker"];
            CampaignRead(n); // CAMPAIGN hook: after every other field is restored
        }
    }
}
