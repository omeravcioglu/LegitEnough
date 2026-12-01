using System;
using System.Collections.Generic;
using System.Globalization;

namespace LegitEnough.Sim
{
    /// <summary>
    /// Writers and readers for the plain data objects inside a save (orders, drafts, photos, mail,
    /// news, story beats...). Enums are stored by name, so reordering an enum never breaks a save.
    /// Every reader tolerates missing members (defaults), so a save from an older version still loads.
    /// </summary>
    static class SaveData
    {
        // ------------------------------------------------------------------ country rules

        public static void Spec(JsonWriter w, CountrySpec s)
        {
            w.BeginObject();
            w.Prop("id", s.Id).Prop("name", s.Name).Prop("adjective", s.Adjective).Prop("header", s.DocumentHeader);
            w.Prop("tier", s.Tier).Prop("unlockRep", s.UnlockReputation).Prop("handbookPrice", s.HandbookPrice);
            w.Prop("ownedAtStart", s.OwnedAtStart).Prop("basePrice", s.BasePassportPrice).Prop("baseRisk", s.BaseRisk);
            w.Key("photo").BeginObject();
            w.PropEnum("backdrop", s.Photo.Backdrop).Prop("smile", s.Photo.SmileAllowed).Prop("glasses", s.Photo.GlassesAllowed);
            w.Prop("headwear", s.Photo.HeadwearAllowed).Prop("coverMin", s.Photo.CoverageMin).Prop("coverMax", s.Photo.CoverageMax);
            w.EndObject();
            w.Key("passport").BeginObject();
            w.PropEnum("category", s.Passport.Category).PropEnum("cover", s.Passport.Cover).Prop("pages", s.Passport.Pages);
            w.Prop("validity", s.Passport.ValidityYears).PropEnum("dateFormat", s.Passport.DateFormat);
            w.Key("fields").BeginArray();
            foreach (var f in s.Passport.PersonalFields) w.Enum(f);
            w.EndArray();
            w.EndObject();
            w.Key("notes").BeginArray();
            foreach (var n in s.Notes) w.Value(n);
            w.EndArray();
            w.Key("visa");
            Visa(w, s.Visa);
            w.EndObject();
        }

        static void Rules(JsonWriter w, PhotoRules r)
        {
            w.BeginObject();
            w.PropEnum("backdrop", r.Backdrop).Prop("smile", r.SmileAllowed).Prop("glasses", r.GlassesAllowed);
            w.Prop("headwear", r.HeadwearAllowed).Prop("coverMin", r.CoverageMin).Prop("coverMax", r.CoverageMax);
            w.EndObject();
        }

        static PhotoRules ReadRules(JsonNode p)
        {
            var r = new PhotoRules();
            if (p == null) return r;
            r.Backdrop = p.Enum("backdrop", Backdrop.White);
            r.SmileAllowed = p.Flag("smile");
            r.GlassesAllowed = p.Flag("glasses");
            r.HeadwearAllowed = p.Flag("headwear");
            r.CoverageMin = p.Float("coverMin", 0.6f);
            r.CoverageMax = p.Float("coverMax", 0.7f);
            return r;
        }

        /// <summary>A visa spec (the rules can change by news, like the passport's), or null.</summary>
        public static void Visa(JsonWriter w, VisaSpec v)
        {
            if (v == null)
            {
                w.Null();
                return;
            }
            w.BeginObject();
            w.Prop("basePrice", v.BasePrice).PropEnum("dateFormat", v.DateFormat);
            w.Key("photo");
            Rules(w, v.Photo);
            w.Key("fields").BeginArray();
            foreach (var f in v.PersonalFields) w.Enum(f);
            w.EndArray();
            w.Key("classes").BeginArray();
            foreach (var c in v.Classes)
            {
                w.BeginObject();
                w.Prop("code", c.Code).Prop("name", c.Name).PropEnum("entries", c.Entries).Prop("months", c.ValidityMonths);
                w.Key("purposes").BeginArray();
                foreach (var p in c.Purposes) w.Enum(p);
                w.EndArray();
                w.EndObject();
            }
            w.EndArray();
            w.Key("notes").BeginArray();
            foreach (var n in v.Notes) w.Value(n);
            w.EndArray();
            w.EndObject();
        }

        /// <summary>
        /// Reads a visa spec. A save from before visas (no "visa" member) gets this version's content;
        /// an explicit null stays null. The base price follows the content, like the passport's.
        /// </summary>
        public static VisaSpec ReadVisa(JsonNode n, VisaSpec content)
        {
            if (n == null) return content?.Clone();
            if (n.IsNull) return null;
            var v = new VisaSpec
            {
                BasePrice = content?.BasePrice ?? n.Int("basePrice", 300),
                DateFormat = n.Enum("dateFormat", DateFormat.DmyDots),
                Photo = ReadRules(n["photo"]),
            };
            var fields = new List<DocField>();
            foreach (var f in n.Each("fields"))
            {
                var df = f.AsEnumOrNull<DocField>();
                if (df.HasValue) fields.Add(df.Value);
            }
            v.PersonalFields = fields.ToArray();
            var classes = new List<VisaClass>();
            foreach (var cn in n.Each("classes"))
            {
                var purposes = new List<VisaPurpose>();
                foreach (var p in cn.Each("purposes"))
                {
                    var vp = p.AsEnumOrNull<VisaPurpose>();
                    if (vp.HasValue) purposes.Add(vp.Value);
                }
                classes.Add(new VisaClass
                {
                    Code = cn.Str("code", ""),
                    Name = cn.Str("name", ""),
                    Entries = cn.Enum("entries", VisaEntries.Single),
                    ValidityMonths = cn.Int("months", 3),
                    Purposes = purposes.ToArray(),
                });
            }
            v.Classes = classes.ToArray();
            var notes = new List<string>();
            foreach (var t in n.Each("notes")) notes.Add(t.AsString(""));
            v.Notes = notes.ToArray();
            return v;
        }

        // ------------------------------------------------------------------ host passports (visas)

        public static void Host(JsonWriter w, HostPassport h)
        {
            if (h == null)
            {
                w.Null();
                return;
            }
            w.BeginObject();
            w.Prop("country", h.CountryName).Prop("nationality", h.Nationality).Prop("number", h.Number).Prop("countryId", h.CountryId);
            w.Prop("issued", Date(h.Issued)).Prop("expiry", Date(h.Expiry)).PropEnum("format", h.Format).PropEnum("cover", h.Cover);
            w.Prop("surname", h.Surname).Prop("given", h.GivenNames).Prop("place", h.PlaceOfBirth).PropEnum("sex", h.Sex);
            w.Prop("dob", Date(h.DateOfBirth)).Prop("fromDoc", h.FromDocumentId);
            w.EndObject();
        }

        public static HostPassport ReadHost(JsonNode n)
        {
            if (n == null || n.IsNull) return null;
            return new HostPassport
            {
                CountryName = n.Str("country", ""),
                Nationality = n.Str("nationality", ""),
                Number = n.Str("number", ""),
                CountryId = n.Str("countryId", ""),
                Issued = ReadDate(n, "issued"),
                Expiry = ReadDate(n, "expiry"),
                Format = n.Enum("format", DateFormat.DmyDots),
                Cover = n.Enum("cover", CoverColor.Black),
                Surname = n.Str("surname", ""),
                GivenNames = n.Str("given", ""),
                PlaceOfBirth = n.Str("place", ""),
                Sex = n.Enum("sex", Sex.Male),
                DateOfBirth = ReadDate(n, "dob"),
                FromDocumentId = n.Int("fromDoc"),
            };
        }

        /// <summary>A calendar date (no time of day) as "yyyy-MM-dd".</summary>
        public static string Date(DateTime d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        public static DateTime ReadDate(JsonNode n, string key)
        {
            string s = n?.Str(key, "") ?? "";
            return DateTime.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : default;
        }

        public static void Trip(JsonWriter w, List<SlipLine> trip)
        {
            if (trip == null)
            {
                w.Null();
                return;
            }
            w.BeginArray();
            foreach (var l in trip) w.BeginArray().Value(l.Label).Value(l.Value).EndArray();
            w.EndArray();
        }

        public static List<SlipLine> ReadTrip(JsonNode n)
        {
            if (n == null || n.IsNull) return null;
            var list = new List<SlipLine>();
            foreach (var l in n.Each()) list.Add(new SlipLine(l[0]?.AsString("") ?? "", l[1]?.AsString("") ?? ""));
            return list;
        }

        /// <summary>
        /// Reads a spec. <paramref name="content"/> is this version's spec for the same country: the
        /// economy (names, tier, unlock, prices, risk) follows the game's current content so balance
        /// patches reach old saves; the rules (photo, passport, notes) are the saved ones, because
        /// news can change them mid-campaign and the handbook may lag behind.
        /// </summary>
        public static CountrySpec ReadSpec(JsonNode n, CountrySpec content)
        {
            var s = new CountrySpec();
            if (content != null)
            {
                s.Id = content.Id;
                s.Name = content.Name;
                s.Adjective = content.Adjective;
                s.DocumentHeader = content.DocumentHeader;
                s.Tier = content.Tier;
                s.UnlockReputation = content.UnlockReputation;
                s.HandbookPrice = content.HandbookPrice;
                s.OwnedAtStart = content.OwnedAtStart;
                s.BasePassportPrice = content.BasePassportPrice;
                s.BaseRisk = content.BaseRisk;
            }
            else
            {
                s.Id = n.Str("id", "");
                s.Name = n.Str("name", "");
                s.Adjective = n.Str("adjective", "");
                s.DocumentHeader = n.Str("header", "");
                s.Tier = n.Int("tier", 1);
                s.UnlockReputation = n.Int("unlockRep");
                s.HandbookPrice = n.Int("handbookPrice");
                s.OwnedAtStart = n.Flag("ownedAtStart");
                s.BasePassportPrice = n.Int("basePrice", 400);
                s.BaseRisk = n.Float("baseRisk", 0.2f);
            }
            var p = n["photo"];
            if (p != null)
            {
                s.Photo.Backdrop = p.Enum("backdrop", Backdrop.White);
                s.Photo.SmileAllowed = p.Flag("smile");
                s.Photo.GlassesAllowed = p.Flag("glasses");
                s.Photo.HeadwearAllowed = p.Flag("headwear");
                s.Photo.CoverageMin = p.Float("coverMin", 0.6f);
                s.Photo.CoverageMax = p.Float("coverMax", 0.7f);
            }
            var pp = n["passport"];
            if (pp != null)
            {
                s.Passport.Category = pp.Enum("category", DocCategory.TypeA);
                s.Passport.Cover = pp.Enum("cover", CoverColor.Navy);
                s.Passport.Pages = pp.Int("pages", 32);
                s.Passport.ValidityYears = pp.Int("validity", 10);
                s.Passport.DateFormat = pp.Enum("dateFormat", DateFormat.DmyDots);
                var fields = new List<DocField>();
                foreach (var f in pp.Each("fields"))
                {
                    var df = f.AsEnumOrNull<DocField>();
                    if (df.HasValue) fields.Add(df.Value);
                }
                s.Passport.PersonalFields = fields.ToArray();
            }
            var notes = new List<string>();
            foreach (var t in n.Each("notes")) notes.Add(t.AsString(""));
            s.Notes = notes.ToArray();
            s.Visa = ReadVisa(n["visa"], content?.Visa);
            return s;
        }

        // ------------------------------------------------------------------ documents

        public static void Draft(JsonWriter w, DocumentDraft d)
        {
            if (d == null)
            {
                w.Null();
                return;
            }
            w.BeginObject();
            w.Prop("order", d.OrderId).Prop("country", d.CountryId).PropEnum("docType", d.DocType);
            w.PropEnum("category", d.Category).PropEnum("cover", d.Cover).Prop("pages", d.Pages).Prop("photo", d.PhotoId);
            w.Key("fields").BeginArray();
            foreach (var kv in d.Fields)
            {
                w.BeginArray();
                w.Enum(kv.Key);
                w.Value(kv.Value);
                w.EndArray();
            }
            w.EndArray();
            w.EndObject();
        }

        public static DocumentDraft ReadDraft(JsonNode n)
        {
            if (n == null || n.IsNull) return null;
            var d = new DocumentDraft
            {
                OrderId = n.Int("order"),
                CountryId = n.Str("country"),
                DocType = n.Enum("docType", DocType.Passport),
                Category = n.EnumOrNull<DocCategory>("category"),
                Cover = n.EnumOrNull<CoverColor>("cover"),
                Pages = n.IntOrNull("pages"),
                PhotoId = n.IntOrNull("photo"),
            };
            foreach (var kv in n.Each("fields"))
            {
                var f = kv[0]?.AsEnumOrNull<DocField>();
                if (f.HasValue) d.Fields[f.Value] = kv[1]?.AsString("") ?? "";
            }
            return d;
        }

        public static void Page(JsonWriter w, PrintedPage p)
        {
            if (p == null)
            {
                w.Null();
                return;
            }
            w.BeginObject();
            w.Prop("id", p.Id).Prop("order", p.OrderId).Prop("printedAt", p.PrintedAt).Prop("smudged", p.Smudged);
            w.Key("data");
            Draft(w, p.Data);
            w.EndObject();
        }

        public static PrintedPage ReadPage(JsonNode n)
        {
            if (n == null || n.IsNull) return null;
            return new PrintedPage
            {
                Id = n.Int("id"),
                OrderId = n.Int("order"),
                PrintedAt = n.Time("printedAt"),
                Smudged = n.Flag("smudged"),
                Data = ReadDraft(n["data"]) ?? new DocumentDraft(),
            };
        }

        public static void Document(JsonWriter w, FinishedDocument d)
        {
            w.BeginObject();
            w.Prop("id", d.Id).Prop("order", d.OrderId).Prop("issuedDay", d.IssuedDay).PropEnum("cover", d.BookletCover);
            w.Prop("boundAt", d.BoundAt).Prop("smudged", d.Smudged);
            w.Key("data");
            Draft(w, d.Data);
            // The host is the order's own object; the loader links it back (see GameSession.Save.cs).
            w.Key("host");
            Host(w, d.Host);
            w.EndObject();
        }

        public static FinishedDocument ReadDocument(JsonNode n) => new FinishedDocument
        {
            Id = n.Int("id"),
            OrderId = n.Int("order"),
            IssuedDay = n.Int("issuedDay"),
            BookletCover = n.Enum("cover", CoverColor.Black),
            BoundAt = n.Time("boundAt"),
            Smudged = n.Flag("smudged"),
            Data = ReadDraft(n["data"]) ?? new DocumentDraft(),
            Host = ReadHost(n["host"]),
        };

        public static void Quality(JsonWriter w, QualityReport q)
        {
            if (q == null)
            {
                w.Null();
                return;
            }
            w.BeginObject();
            w.Prop("photo", q.Photo).Prop("info", q.Information).Prop("format", q.Formatting).Prop("final", q.Final);
            w.Prop("bonus", q.PhotoBonus);
            w.Key("findings").BeginArray();
            foreach (var f in q.Findings)
            {
                w.BeginArray();
                w.Enum(f.Issue);
                w.Enum(f.Area);
                w.Enum(f.Field);
                w.Value(f.Penalty);
                w.Value(f.Multiplier);
                w.Value(f.Detail);
                w.EndArray();
            }
            w.EndArray();
            w.EndObject();
        }

        public static QualityReport ReadQuality(JsonNode n)
        {
            if (n == null || n.IsNull) return null;
            var q = new QualityReport
            {
                Photo = n.Float("photo", 100f),
                Information = n.Float("info", 100f),
                Formatting = n.Float("format", 100f),
                Final = n.Float("final"),
                PhotoBonus = n.Float("bonus"),
            };
            foreach (var f in n.Each("findings"))
            {
                var issue = f[0]?.AsEnumOrNull<Issue>();
                if (!issue.HasValue) continue;
                q.Findings.Add(new Finding(issue.Value, f[1]?.AsEnum(ScoreArea.Photo) ?? ScoreArea.Photo,
                    f[3]?.AsFloat() ?? 0f, f[4]?.AsFloat(1f) ?? 1f, f[2]?.AsEnumOrNull<DocField>(), f[5]?.AsString("") ?? ""));
            }
            return q;
        }

        // ------------------------------------------------------------------ photos

        public static void Look(JsonWriter w, Appearance a)
        {
            if (a == null)
            {
                w.Null();
                return;
            }
            w.BeginObject();
            w.Prop("skin", a.SkinTone).PropEnum("face", a.Face).Prop("faceWidth", a.FaceWidth).PropEnum("hair", a.Hair);
            w.Prop("hairColor", a.HairColor).PropEnum("facialHair", a.FacialHair).PropEnum("eyes", a.Eyes);
            w.Prop("eyeSize", a.EyeSize).Prop("noseSize", a.NoseSize).Prop("mouthWidth", a.MouthWidth).Prop("brow", a.BrowThickness);
            w.Prop("freckles", a.Freckles).Prop("age", a.Age).Prop("build", a.Build).PropEnum("top", a.Top);
            w.Prop("topColor", a.TopColor).Prop("innerColor", a.InnerColor).Prop("scarf", a.Scarf).Prop("scarfColor", a.ScarfColor);
            w.Prop("earrings", a.Earrings).PropEnum("hat", a.Hat);
            w.Key("glasses").BeginArray();
            foreach (var g in a.Glasses) w.Enum(g);
            w.EndArray();
            w.EndObject();
        }

        public static Appearance ReadLook(JsonNode n)
        {
            if (n == null || n.IsNull) return null;
            var a = new Appearance
            {
                SkinTone = n.Int("skin"),
                Face = n.Enum("face", default(FaceShape)),
                FaceWidth = n.Float("faceWidth", 0.78f),
                Hair = n.Enum("hair", default(HairStyle)),
                HairColor = n.Int("hairColor"),
                FacialHair = n.Enum("facialHair", FacialHair.None),
                Eyes = n.Enum("eyes", default(EyeColor)),
                EyeSize = n.Float("eyeSize", 1f),
                NoseSize = n.Float("noseSize", 1f),
                MouthWidth = n.Float("mouthWidth", 1f),
                BrowThickness = n.Float("brow", 1f),
                Freckles = n.Flag("freckles"),
                Age = n.Int("age", 30),
                Build = n.Float("build", 1f),
                Top = n.Enum("top", default(TopStyle)),
                TopColor = n.Int("topColor"),
                InnerColor = n.Int("innerColor"),
                Scarf = n.Flag("scarf"),
                ScarfColor = n.Int("scarfColor"),
                Earrings = n.Flag("earrings"),
                Hat = n.Enum("hat", HatStyle.None),
            };
            foreach (var g in n.Each("glasses"))
            {
                var gs = g.AsEnumOrNull<GlassesStyle>();
                if (gs.HasValue) a.Glasses.Add(gs.Value);
            }
            return a;
        }

        /// <summary>A photo is saved as the subject and camera state it froze, never as pixels.</summary>
        /// <param name="profileLook">The photo's look is its customer's own (the usual case): stored as "profile".</param>
        public static void Photo(JsonWriter w, PhotoCapture p, bool profileLook)
        {
            w.BeginObject();
            w.Prop("id", p.Id).Prop("customer", p.CustomerId).Prop("takenAt", p.TakenAt);
            w.Key("look");
            if (profileLook) w.Value("profile");
            else Look(w, p.Look);
            w.Key("pose").BeginArray().Value(p.Pose.Yaw).Value(p.Pose.Pitch).EndArray();
            w.Prop("gazeX", p.GazeX).Prop("gazeY", p.GazeY).PropEnum("expression", p.Expression).Prop("lid", p.Lid);
            w.Prop("blurred", p.Blurred).Prop("hatOn", p.HatOn).Prop("seat", p.SeatOffset).Prop("slouch", p.Slouch);
            w.Key("glasses").BeginArray();
            foreach (var g in p.Glasses) w.Enum(g);
            w.EndArray();
            w.PropEnum("backdrop", p.Backdrop).Prop("zoom", p.Zoom).Prop("panX", p.PanX).Prop("panY", p.PanY);
            w.Prop("sensor", p.SensorHeightPx).Prop("noise", p.Noise).Prop("light", p.LightingBonus).Prop("backdropMoving", p.BackdropMoving);
            w.Key("crop").BeginArray().Value(p.Crop.X).Value(p.Crop.Y).Value(p.Crop.W).Value(p.Crop.H).EndArray();
            w.Prop("kept", p.Kept);
            w.EndObject();
        }

        public static PhotoCapture ReadPhoto(JsonNode n)
        {
            var pose = n["pose"];
            var crop = n["crop"];
            var p = new PhotoCapture
            {
                Id = n.Int("id"),
                CustomerId = n.Int("customer"),
                TakenAt = n.Time("takenAt"),
                // null = the customer's own look (the caller links it).
                Look = n["look"]?.Kind == JsonKind.Object ? ReadLook(n["look"]) : null,
                Pose = pose != null ? new HeadPose(pose[0]?.AsInt() ?? 0, pose[1]?.AsInt() ?? 0) : HeadPose.Center,
                GazeX = n.Float("gazeX"),
                GazeY = n.Float("gazeY"),
                Expression = n.Enum("expression", default(Expression)),
                Lid = n.Float("lid"),
                Blurred = n.Flag("blurred"),
                HatOn = n.Flag("hatOn"),
                SeatOffset = n.Float("seat"),
                Slouch = n.Float("slouch"),
                Backdrop = n.Enum("backdrop", Backdrop.White),
                Zoom = n.Float("zoom", 1f),
                PanX = n.Float("panX"),
                PanY = n.Float("panY"),
                SensorHeightPx = n.Int("sensor"),
                Noise = n.Float("noise"),
                LightingBonus = n.Float("light"),
                BackdropMoving = n.Flag("backdropMoving"),
                Kept = n.Flag("kept"),
            };
            if (crop != null && crop.Count >= 4)
                p.Crop = new Box(crop[0].AsFloat(), crop[1].AsFloat(), crop[2].AsFloat(), crop[3].AsFloat());
            foreach (var g in n.Each("glasses"))
            {
                var gs = g.AsEnumOrNull<GlassesStyle>();
                if (gs.HasValue) p.Glasses.Add(gs.Value);
            }
            return p;
        }

        // ------------------------------------------------------------------ mail, news, outcomes

        public static void Message(JsonWriter w, Message m)
        {
            w.BeginObject();
            w.Prop("id", m.Id).Prop("at", m.ArrivesAt).Prop("from", m.From).Prop("customer", m.CustomerId).Prop("order", m.OrderId);
            w.Prop("subject", m.Subject).Prop("body", m.Body).PropEnum("kind", m.Kind).Prop("read", m.Read);
            w.EndObject();
        }

        public static Message ReadMessage(JsonNode n) => new Message
        {
            Id = n.Int("id"),
            ArrivesAt = n.Time("at"),
            From = n.Str("from", ""),
            CustomerId = n.IntOrNull("customer"),
            OrderId = n.IntOrNull("order"),
            Subject = n.Str("subject", ""),
            Body = n.Str("body", ""),
            Kind = n.Enum("kind", MessageKind.System),
            Read = n.Flag("read"),
        };

        public static void News(JsonWriter w, NewsItem i)
        {
            w.BeginObject();
            w.Prop("id", i.Id).Prop("day", i.Day).Prop("section", i.Section).Prop("headline", i.Headline).Prop("body", i.Body);
            w.PropEnum("effect", i.Effect).Prop("country", i.CountryId).Prop("days", i.Days).Prop("magnitude", i.Magnitude);
            w.Prop("ruleCoverage", i.RuleCoverageMin).PropEnum("ruleBackdrop", i.RuleBackdrop).Prop("ruleNote", i.RuleNote);
            w.Prop("pinned", i.Pinned).Prop("visaRule", i.VisaRule);
            w.EndObject();
        }

        public static NewsItem ReadNews(JsonNode n) => new NewsItem
        {
            Id = n.Int("id"),
            Day = n.Int("day"),
            Section = n.Str("section", "WORLD"),
            Headline = n.Str("headline", ""),
            Body = n.Str("body", ""),
            Effect = n.Enum("effect", NewsEffect.None),
            CountryId = n.Str("country"),
            Days = n.Int("days"),
            Magnitude = n.Float("magnitude"),
            RuleCoverageMin = n.Float("ruleCoverage"),
            RuleBackdrop = n.EnumOrNull<Backdrop>("ruleBackdrop"),
            RuleNote = n.Str("ruleNote"),
            Pinned = n.Flag("pinned"),
            VisaRule = n.Flag("visaRule"),
        };

        public static void Outcome(JsonWriter w, PendingOutcome p)
        {
            w.BeginObject();
            w.Prop("order", p.OrderId).Prop("customer", p.CustomerId).PropEnum("kind", p.Kind).Prop("at", p.ResolvesAt);
            w.Prop("price", p.Price).Prop("country", p.CountryId).Prop("city", p.City).Prop("applied", p.Applied);
            w.EndObject();
        }

        public static PendingOutcome ReadOutcome(JsonNode n) => new PendingOutcome
        {
            OrderId = n.Int("order"),
            CustomerId = n.Int("customer"),
            Kind = n.Enum("kind", OutcomeKind.Pending),
            ResolvesAt = n.Time("at"),
            Price = n.Int("price"),
            CountryId = n.Str("country", ""),
            City = n.Str("city", ""),
            Applied = n.Flag("applied"),
        };

        public static void Report(JsonWriter w, DayReport r)
        {
            w.BeginObject();
            w.Prop("day", r.Day).Prop("revenue", r.Revenue).Prop("expenses", r.Expenses).Prop("cashEnd", r.CashEnd);
            w.Prop("customers", r.Customers).Prop("accepted", r.JobsAccepted).Prop("completed", r.JobsCompleted);
            w.Prop("ordersOpen", r.OrdersOpen).Prop("messages", r.MessagesReceived);
            w.Prop("repStart", r.ReputationStart).Prop("repEnd", r.ReputationEnd).Prop("heatStart", r.HeatStart).Prop("heatEnd", r.HeatEnd);
            w.Key("lines").BeginArray();
            foreach (var kv in r.Lines) w.BeginArray().Value(kv.Key).Value(kv.Value).EndArray();
            w.EndArray();
            w.EndObject();
        }

        public static DayReport ReadReport(JsonNode n)
        {
            var r = new DayReport
            {
                Day = n.Int("day"),
                Revenue = n.Int("revenue"),
                Expenses = n.Int("expenses"),
                CashEnd = n.Int("cashEnd"),
                Customers = n.Int("customers"),
                JobsAccepted = n.Int("accepted"),
                JobsCompleted = n.Int("completed"),
                OrdersOpen = n.Int("ordersOpen"),
                MessagesReceived = n.Int("messages"),
                ReputationStart = n.Float("repStart"),
                ReputationEnd = n.Float("repEnd"),
                HeatStart = n.Float("heatStart"),
                HeatEnd = n.Float("heatEnd"),
            };
            foreach (var kv in n.Each("lines"))
                r.Lines.Add(new KeyValuePair<string, int>(kv[0]?.AsString("") ?? "", kv[1]?.AsInt() ?? 0));
            return r;
        }

        public static void Cash(JsonWriter w, CashPile c)
        {
            w.BeginObject();
            w.Prop("id", c.Id).Prop("amount", c.Amount).Prop("order", c.OrderId).Prop("from", c.From);
            w.EndObject();
        }

        public static CashPile ReadCash(JsonNode n) => new CashPile
        {
            Id = n.Int("id"),
            Amount = n.Int("amount"),
            OrderId = n.Int("order"),
            From = n.Str("from", ""),
        };

        // ------------------------------------------------------------------ story & schedule

        public static void Beat(JsonWriter w, StoryBeat b)
        {
            if (b == null)
            {
                w.Null();
                return;
            }
            w.BeginObject();
            w.Prop("story", b.StoryId).Prop("beat", b.BeatId).Prop("customer", b.CustomerId).Prop("companion", b.CompanionId);
            w.Prop("country", b.CountryId).Prop("offer", b.Offer).Prop("waits", b.WaitsInShop).Prop("city", b.DestinationCity);
            w.Key("opening").BeginArray();
            foreach (var line in b.Opening) w.Value(line);
            w.EndArray();
            w.Prop("request", b.Request).Prop("motivation", b.Motivation).Prop("offerLine", b.OfferLine);
            w.Prop("success", b.SuccessMessage).Prop("failure", b.FailureMessage);
            w.Prop("earliestDay", b.EarliestDay).Prop("minute", b.ArrivalMinute);
            w.Prop("reservation", b.Reservation).Prop("urgent", b.Urgent).Prop("deadlineMinutes", b.DeadlineMinutes);
            w.Prop("patience", b.PatienceMultiplier).Prop("declineReply", b.DeclineReply);
            w.EndObject();
        }

        public static StoryBeat ReadBeat(JsonNode n)
        {
            if (n == null || n.IsNull) return null;
            // A beat the game knows is rebuilt from its factory (this version's text, talk-only choices
            // and all); only its schedule comes from the save.
            int earliest = n.Int("earliestDay", 1);
            var known = StoryBeats.Create(n.Str("beat", ""), earliest);
            if (known != null)
            {
                known.EarliestDay = earliest;
                known.ArrivalMinute = n.Float("minute", known.ArrivalMinute);
                return known;
            }
            var opening = new List<string>();
            foreach (var l in n.Each("opening")) opening.Add(l.AsString(""));
            return new StoryBeat
            {
                StoryId = n.Str("story", ""),
                BeatId = n.Str("beat", ""),
                CustomerId = n.Int("customer"),
                CompanionId = n.IntOrNull("companion"),
                CountryId = n.Str("country", Countries.France),
                Offer = n.Int("offer"),
                WaitsInShop = n.Flag("waits", true),
                DestinationCity = n.Str("city", ""),
                Opening = opening.ToArray(),
                Request = n.Str("request"),
                Motivation = n.Str("motivation"),
                OfferLine = n.Str("offerLine"),
                SuccessMessage = n.Str("success"),
                FailureMessage = n.Str("failure"),
                EarliestDay = n.Int("earliestDay", 1),
                ArrivalMinute = n.Float("minute", 9 * 60 + 12),
                Reservation = n.Int("reservation"),
                Urgent = n.Flag("urgent"),
                DeadlineMinutes = n.Int("deadlineMinutes"),
                PatienceMultiplier = n.Float("patience", 1f),
                DeclineReply = n.Str("declineReply"),
            };
        }

        public static void Arrival(JsonWriter w, ScheduledArrival a)
        {
            w.BeginObject();
            w.Prop("at", a.At).PropEnum("kind", a.Kind).Prop("customer", a.CustomerId).Prop("order", a.OrderId).Prop("referredBy", a.ReferredBy);
            w.Prop("undercover", a.Undercover);
            w.Key("beat");
            Beat(w, a.Beat);
            w.EndObject();
        }

        public static ScheduledArrival ReadArrival(JsonNode n) => new ScheduledArrival
        {
            At = n.Time("at"),
            Kind = n.Enum("kind", ArrivalKind.NewJob),
            CustomerId = n.Int("customer"),
            OrderId = n.Int("order"),
            ReferredBy = n.Int("referredBy"),
            Undercover = n.Flag("undercover"),
            Beat = ReadBeat(n["beat"]),
        };

        // ------------------------------------------------------------------ clients

        public static void Record(JsonWriter w, ClientRecord r)
        {
            w.BeginObject();
            w.Prop("customer", r.CustomerId).Prop("first", r.FirstVisitDay).Prop("last", r.LastVisitDay).Prop("visits", r.Visits);
            w.Prop("jobs", r.Jobs).Prop("paid", r.TotalPaid).PropEnum("status", r.Status);
            w.Key("log").BeginArray();
            foreach (var l in r.Log) w.Value(l);
            w.EndArray();
            w.EndObject();
        }

        public static ClientRecord ReadRecord(JsonNode n)
        {
            var r = new ClientRecord
            {
                CustomerId = n.Int("customer"),
                FirstVisitDay = n.Int("first"),
                LastVisitDay = n.Int("last"),
                Visits = n.Int("visits"),
                Jobs = n.Int("jobs"),
                TotalPaid = n.Int("paid"),
                Status = n.Enum("status", ClientStatus.Unknown),
            };
            foreach (var l in n.Each("log")) r.Log.Add(l.AsString(""));
            return r;
        }

        // ------------------------------------------------------------------ equipment

        /// <summary>Equipment by id; a piece renamed or removed in a later version falls back to the same slot and tier.</summary>
        public static EquipmentDef ReadEquipment(string id, EquipmentSlot slot, int tier)
        {
            var e = id != null ? EquipmentCatalog.Get(id) : null;
            if (e != null && e.Slot == slot) return e;
            e = EquipmentCatalog.All.Find(x => x.Slot == slot && x.Tier == tier);
            return e ?? EquipmentCatalog.Starter(slot);
        }
    }
}
