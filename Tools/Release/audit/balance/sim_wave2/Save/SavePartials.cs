using System;
using System.Collections.Generic;

namespace LegitEnough.Sim
{
    // The save code for classes whose state is private. Each class got the `partial` keyword and
    // nothing else; everything that reads or restores that state lives here, next to the format.

    public sealed partial class Rng
    {
        internal void WriteState(JsonWriter w)
        {
            w.BeginObject();
            w.Prop("state", _state).Prop("inc", _inc);
            w.EndObject();
        }

        internal void ReadState(JsonNode n)
        {
            if (n == null) throw new SaveFormatException("The save has no random generator state.");
            ulong inc = n.ULong("inc", _inc);
            if (inc != _inc) throw new SaveFormatException("The save's random generator is from a different stream.");
            _state = n.ULong("state");
        }

        /// <summary>Makes this generator continue exactly where <paramref name="other"/> is (same stream only).</summary>
        internal void CopyStateFrom(Rng other)
        {
            if (other._inc != _inc) throw new InvalidOperationException("Different RNG streams.");
            _state = other._state;
        }
    }

    public sealed partial class Ledger
    {
        internal void Write(JsonWriter w)
        {
            w.BeginObject();
            w.Prop("cash", Cash).Prop("lifetime", LifetimeRevenue);
            w.Key("entries").BeginArray();
            foreach (var e in _entries)
            {
                w.BeginArray();
                w.Value(e.Day);
                w.Value(e.Minute);
                w.Enum(e.Kind);
                w.Value(e.Amount);
                w.Value(e.Note);
                w.EndArray();
            }
            w.EndArray();
            w.EndObject();
        }

        internal void Read(JsonNode n)
        {
            Cash = n.Int("cash");
            LifetimeRevenue = n.Int("lifetime");
            _entries.Clear();
            foreach (var e in n.Each("entries"))
                _entries.Add(new LedgerEntry(e[0]?.AsInt() ?? 0, e[1]?.AsFloat() ?? 0f, e[2]?.AsEnum(LedgerKind.Other) ?? LedgerKind.Other,
                    e[3]?.AsInt() ?? 0, e[4]?.AsString("") ?? ""));
        }
    }

    public sealed partial class Standing
    {
        internal void Write(JsonWriter w)
        {
            w.BeginObject();
            w.Prop("rep", Reputation).Prop("heat", Heat);
            w.EndObject();
        }

        internal void Read(JsonNode n)
        {
            Reputation = n.Float("rep");
            Heat = n.Float("heat");
        }
    }

    public sealed partial class Inbox
    {
        internal void Write(JsonWriter w)
        {
            w.BeginObject();
            w.Prop("nextId", _nextId);
            w.Key("delivered").BeginArray();
            foreach (var m in _delivered) SaveData.Message(w, m);
            w.EndArray();
            w.Key("scheduled").BeginArray();
            foreach (var m in _scheduled) SaveData.Message(w, m);
            w.EndArray();
            w.EndObject();
        }

        internal void Read(JsonNode n)
        {
            _nextId = n.Int("nextId", 1);
            _delivered.Clear();
            _scheduled.Clear();
            foreach (var m in n.Each("delivered")) _delivered.Add(SaveData.ReadMessage(m));
            foreach (var m in n.Each("scheduled")) _scheduled.Add(SaveData.ReadMessage(m));
        }
    }

    public sealed partial class ClientDatabase
    {
        /// <summary>
        /// Generated customers are a pure function of (id, world seed), so only their ids are saved
        /// (in the order they were met); handcrafted ones come from the story cast.
        /// </summary>
        internal void Write(JsonWriter w)
        {
            w.BeginObject();
            w.Prop("nextId", _nextGeneratedId);
            w.Key("profiles").BeginArray();
            foreach (var id in _profiles.Keys) w.Value(id);
            w.EndArray();
            w.Key("records").BeginArray();
            foreach (var r in _records.Values) SaveData.Record(w, r);
            w.EndArray();
            w.EndObject();
        }

        /// <summary>A profile already met, or null. Never generates one (saving must not change anything).</summary>
        internal CustomerProfile Peek(int id) => _profiles.TryGetValue(id, out var p) ? p : null;

        internal void Read(JsonNode n, IEnumerable<CustomerProfile> handcrafted)
        {
            var cast = new Dictionary<int, CustomerProfile>();
            foreach (var p in handcrafted) cast[p.Id] = p;
            _nextGeneratedId = n.Int("nextId", 1);
            _profiles.Clear();
            foreach (var idNode in n.Each("profiles"))
            {
                int id = idNode.AsInt();
                if (_profiles.ContainsKey(id)) continue;
                _profiles[id] = cast.TryGetValue(id, out var p) ? p : CustomerGenerator.Generate(id, _worldSeed);
            }
            // A character added to the cast after this save was made.
            foreach (var p in cast.Values)
                if (!_profiles.ContainsKey(p.Id)) _profiles[p.Id] = p;
            _records.Clear();
            foreach (var r in n.Each("records"))
            {
                var rec = SaveData.ReadRecord(r);
                _records[rec.CustomerId] = rec;
            }
        }
    }

    public sealed partial class CustomerDirector
    {
        internal void Write(JsonWriter w)
        {
            w.BeginArray();
            foreach (var a in _arrivals) SaveData.Arrival(w, a);
            w.EndArray();
        }

        /// <summary>Restores the schedule in its saved order (Add would re-sort, and ties could swap).</summary>
        internal void Read(JsonNode n)
        {
            _arrivals.Clear();
            foreach (var a in n.Each()) _arrivals.Add(SaveData.ReadArrival(a));
        }
    }

    public sealed partial class Printer
    {
        internal void Write(JsonWriter w)
        {
            w.BeginObject();
            w.Prop("model", Model?.Id).Prop("modelTier", Model?.Tier ?? 1).Prop("slowdown", Slowdown).Prop("powered", Powered);
            w.Prop("progress", Progress).Prop("jammed", Jammed).Prop("forceJam", ForceJamNextPage).Prop("safeJam", SafeJam).Prop("jamAt", _jamAt);
            w.Key("printing");
            SaveData.Page(w, Printing);
            w.Key("queue").BeginArray();
            foreach (var p in _queue) SaveData.Page(w, p);
            w.EndArray();
            w.Key("tray").BeginArray();
            foreach (var p in Tray) SaveData.Page(w, p);
            w.EndArray();
            w.EndObject();
        }

        internal void Read(JsonNode n)
        {
            Model = SaveData.ReadEquipment(n.Str("model"), EquipmentSlot.Printer, n.Int("modelTier", 1));
            Slowdown = n.Float("slowdown", 1f);
            Powered = n.Flag("powered", true);
            Progress = n.Float("progress");
            Jammed = n.Flag("jammed");
            ForceJamNextPage = n.Flag("forceJam");
            SafeJam = n.Flag("safeJam");
            _jamAt = n.Float("jamAt", 2f);
            Printing = SaveData.ReadPage(n["printing"]);
            _queue.Clear();
            foreach (var p in n.Each("queue")) _queue.Add(SaveData.ReadPage(p));
            Tray.Clear();
            foreach (var p in n.Each("tray")) Tray.Add(SaveData.ReadPage(p));
        }
    }

    public sealed partial class OrderBook
    {
        internal void Write(JsonWriter w)
        {
            w.BeginObject();
            w.Prop("nextId", _nextId);
            w.Key("list").BeginArray();
            foreach (var o in _orders)
            {
                w.BeginObject();
                w.Prop("id", o.Id).Prop("customer", o.CustomerId).Prop("country", o.CountryId).PropEnum("docType", o.DocType);
                w.Prop("price", o.Price).Prop("urgent", o.Urgent).Prop("created", o.Created).Prop("deadline", o.Deadline);
                w.Prop("waits", o.WaitsInShop).PropEnum("status", o.Status).Prop("document", o.Document?.Id);
                w.Prop("pagesPrinted", o.PagesPrinted).Prop("redos", o.Redos).Prop("needsRetake", o.NeedsRetake);
                w.PropEnum("outcome", o.Outcome).Prop("paid", o.Paid).Prop("outcomeDay", o.OutcomeDay);
                w.Key("deliveredAt");
                if (o.DeliveredAt.HasValue) w.Time(o.DeliveredAt.Value);
                else w.Null();
                w.Key("draft");
                SaveData.Draft(w, o.Draft);
                w.Key("quality");
                SaveData.Quality(w, o.Quality);
                if (o.DocType == DocType.Visa || o.Host != null || o.Trip != null)
                {
                    w.PropEnum("purpose", o.Purpose).Prop("travel", SaveData.Date(o.TravelDate));
                    w.Key("host");
                    SaveData.Host(w, o.Host);
                    w.Key("trip");
                    SaveData.Trip(w, o.Trip);
                }
                w.EndObject();
            }
            w.EndArray();
            w.EndObject();
        }

        internal void Read(JsonNode n, Dictionary<int, FinishedDocument> docs)
        {
            _nextId = n.Int("nextId", 1);
            _orders.Clear();
            foreach (var on in n.Each("list"))
            {
                var o = new Order
                {
                    Id = on.Int("id"),
                    CustomerId = on.Int("customer"),
                    CountryId = on.Str("country"),
                    DocType = on.Enum("docType", DocType.Passport),
                    Price = on.Int("price"),
                    Urgent = on.Flag("urgent"),
                    Created = on.Time("created"),
                    Deadline = on.Time("deadline"),
                    WaitsInShop = on.Flag("waits", true),
                    Status = on.Enum("status", OrderStatus.AwaitingPhoto),
                    PagesPrinted = on.Int("pagesPrinted"),
                    Redos = on.Int("redos"),
                    NeedsRetake = on.Flag("needsRetake"),
                    Outcome = on.Enum("outcome", OutcomeKind.Pending),
                    Paid = on.Int("paid"),
                    OutcomeDay = on.Int("outcomeDay"),
                    DeliveredAt = on.TimeOrNull("deliveredAt"),
                    Draft = SaveData.ReadDraft(on["draft"]),
                    Quality = SaveData.ReadQuality(on["quality"]),
                    Purpose = on.Enum("purpose", VisaPurpose.Tourism),
                    Host = SaveData.ReadHost(on["host"]),
                    Trip = SaveData.ReadTrip(on["trip"]),
                };
                if (on.Has("travel")) o.TravelDate = SaveData.ReadDate(on, "travel");
                o.Draft ??= new DocumentDraft { OrderId = o.Id };
                int? doc = on.IntOrNull("document");
                if (doc.HasValue && docs.TryGetValue(doc.Value, out var d)) o.Document = d;
                _orders.Add(o);
            }
            // A sticker affixed into a passport shares the order's host object (one passport, many stickers).
            foreach (var d in docs.Values)
            {
                if (d.Host == null) continue;
                var o = _orders.Find(x => x.Id == d.OrderId);
                if (o?.Host != null) d.Host = o.Host;
            }
        }
    }

    public sealed partial class PhotoLibrary
    {
        /// <summary>A photo shares its customer's look (the same object); that link is kept, not copied.</summary>
        internal void Write(JsonWriter w, ClientDatabase clients)
        {
            w.BeginObject();
            w.Prop("nextId", _nextId);
            w.Key("list").BeginArray();
            foreach (var p in _photos.Values)
                SaveData.Photo(w, p, ReferenceEquals(p.Look, clients.Peek(p.CustomerId)?.Look));
            w.EndArray();
            w.EndObject();
        }

        internal void Read(JsonNode n, ClientDatabase clients)
        {
            _nextId = n.Int("nextId", 1);
            _photos.Clear();
            foreach (var pn in n.Each("list"))
            {
                var p = SaveData.ReadPhoto(pn);
                if (p.Look == null) p.Look = clients.Get(p.CustomerId).Look;
                _photos[p.Id] = p;
            }
        }
    }

    public sealed partial class AchievementTracker
    {
        /// <summary>
        /// What the tracker remembers across days: achievements already reported, the rule changes it
        /// noticed, referred customers, heat history, agreed deadlines of open orders, today's
        /// counters and the stat values already sent. Visits never span a save, so their maps don't.
        /// </summary>
        internal void Write(JsonWriter w)
        {
            w.BeginObject();
            w.Key("fired").BeginArray();
            foreach (var id in _fired) w.Value(id);
            w.EndArray();
            w.Key("changed").BeginArray();
            foreach (var kv in _changed)
            {
                w.BeginObject();
                w.Prop("country", kv.Key).Prop("day", kv.Value.Day).PropEnum("docType", kv.Value.Type);
                w.Key("issues").BeginArray();
                foreach (var i in kv.Value.Issues) w.Enum(i);
                w.EndArray();
                w.EndObject();
            }
            w.EndArray();
            w.Key("referred").BeginArray();
            foreach (var id in _referred) w.Value(id);
            w.EndArray();
            w.Prop("hot", _hot);
            w.Key("due").BeginArray();
            foreach (var kv in _due) w.BeginArray().Value(kv.Key).Time(kv.Value).EndArray();
            w.EndArray();
            w.Key("boundInTime").BeginArray();
            foreach (var id in _boundInTime) w.Value(id);
            w.EndArray();
            w.Prop("pagesToday", _pagesToday).Prop("jamsToday", _jamsToday).Prop("deliveredToday", _deliveredToday).Prop("dirtyToday", _dirtyToday);
            w.Prop("repBest", _repBest).Prop("cashBest", _cashBest).Prop("sections", _sections).Prop("tier3", _tier3).Prop("days", _days);
            w.EndObject();
        }

        void RestoreSaved()
        {
            var n = _s.TakeSavedTrackerState();
            if (n == null) return;
            foreach (var id in n.Each("fired")) _fired.Add(id.AsString(""));
            foreach (var c in n.Each("changed"))
            {
                var issues = new List<Issue>();
                foreach (var i in c.Each("issues"))
                {
                    var issue = i.AsEnumOrNull<Issue>();
                    if (issue.HasValue) issues.Add(issue.Value);
                }
                _changed[c.Str("country", "")] = (c.Int("day"), issues.ToArray(), c.Enum("docType", DocType.Passport));
            }
            foreach (var id in n.Each("referred")) _referred.Add(id.AsInt());
            _hot = n.Flag("hot");
            foreach (var d in n.Each("due")) _due[d[0]?.AsInt() ?? 0] = d[1]?.AsTime() ?? default;
            foreach (var id in n.Each("boundInTime")) _boundInTime.Add(id.AsInt());
            _pagesToday = n.Int("pagesToday");
            _jamsToday = n.Int("jamsToday");
            _deliveredToday = n.Int("deliveredToday");
            _dirtyToday = n.Flag("dirtyToday");
            _repBest = n.Int("repBest");
            _cashBest = n.Int("cashBest");
            _sections = n.Int("sections");
            _tier3 = n.Int("tier3");
            _days = n.Int("days");
        }
    }
}
