using System;
using System.Globalization;

namespace LegitEnough.Sim
{
    /// <summary>The short description of a save shown on the title (also written to the .meta file).</summary>
    public sealed class SaveSummary
    {
        public int Version;
        public string Edition = "full";
        public string GameVersion = "";
        /// <summary>When it was written, UTC, ISO 8601 ("2026-11-30T21:04:11Z").</summary>
        public string SavedAtUtc = "";
        public int Day;
        public DayPhase Phase;
        public float Minute;
        public int Cash;
        public float Reputation;
        public float Heat;
        /// <summary>Campaign: the title's two CONTINUE lines (CampaignText.ContinueLine); empty in the sandbox.</summary>
        public string Line1 = "", Line2 = "";
        /// <summary>Campaign over (evicted or shut down): the title shows the lines and no CONTINUE.</summary>
        public bool Over;

        public DateTime? SavedAt =>
            DateTime.TryParse(SavedAtUtc, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var t)
                ? t : (DateTime?)null;

        /// <summary>"Day 12, night" / "Day 12, 09:00".</summary>
        public string When => Phase == DayPhase.Closed ? $"Day {Day}, after closing" : $"Day {Day}, {Calendar.ClockText(Minute)}";

        internal void Write(JsonWriter w)
        {
            w.BeginObject();
            w.Prop("format", SaveCodec.Magic).Prop("version", Version).Prop("edition", Edition).Prop("gameVersion", GameVersion);
            w.Prop("savedAt", SavedAtUtc).Prop("day", Day).PropEnum("phase", Phase).Prop("minute", Minute);
            w.Prop("cash", Cash).Prop("reputation", Reputation).Prop("heat", Heat);
            w.Prop("line1", Line1).Prop("line2", Line2).Prop("over", Over);
            w.EndObject();
        }

        internal static SaveSummary Read(JsonNode n)
        {
            if (n == null || n.Kind != JsonKind.Object) throw new SaveFormatException("The save has no summary.");
            if (n.Str("format") != SaveCodec.Magic) throw new SaveFormatException("This is not a Legit Enough save.");
            return new SaveSummary
            {
                Version = n.Int("version"),
                Edition = n.Str("edition", "full"),
                GameVersion = n.Str("gameVersion", ""),
                SavedAtUtc = n.Str("savedAt", ""),
                Day = n.Int("day", 1),
                Phase = n.Enum("phase", DayPhase.Morning),
                Minute = n.Float("minute"),
                Cash = n.Int("cash"),
                Reputation = n.Float("reputation"),
                Heat = n.Float("heat"),
                Line1 = n.Str("line1", ""),
                Line2 = n.Str("line2", ""),
                Over = n.Flag("over"),
            };
        }
    }

    /// <summary>
    /// Turns a campaign into save text and back. The file is one JSON object: a summary (the same
    /// thing the .meta file holds), then the full state. <see cref="Version"/> goes up whenever the
    /// layout changes in a way old readers can't follow; a newer save is refused with a clear message,
    /// older ones are read with defaults for anything they lack.
    /// </summary>
    public static class SaveCodec
    {
        public const string Magic = "legit-enough-save";
        /// <summary>
        /// 1: wave-1 saves (sandbox). 2: campaign state, visas, undercover arrivals, pinned news, the
        /// summary's CONTINUE lines. A version-1 save loads with Tutorial off (they all wrote true).
        /// </summary>
        public const int Version = 2;

        public static SaveSummary Summarize(GameSession s, string gameVersion, DateTime savedAtUtc)
        {
            var summary = new SaveSummary
            {
                Version = Version,
                Edition = s.IsDemo ? "demo" : "full",
                GameVersion = gameVersion ?? "",
                SavedAtUtc = savedAtUtc.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
                Day = s.Day,
                Phase = s.Phase,
                Minute = s.Clock.Minute,
                Cash = s.Ledger.Cash,
                Reputation = s.Standing.Reputation,
                Heat = s.Standing.Heat,
            };
            if (s.IsCampaign && s.Campaign != null)
            {
                var (line1, line2) = CampaignText.ContinueLine(s);
                summary.Line1 = line1 ?? "";
                summary.Line2 = line2 ?? "";
                summary.Over = s.Campaign.Phase == CampaignPhase.Evicted || s.Campaign.Phase == CampaignPhase.ShutDown;
            }
            return summary;
        }

        /// <summary>The save text for a campaign. Throws if it can't be saved right now (see <see cref="GameSession.CanSave(out string)"/>).</summary>
        public static string Write(GameSession s, string gameVersion, DateTime savedAtUtc) => Write(s, Summarize(s, gameVersion, savedAtUtc));

        public static string Write(GameSession s, SaveSummary summary)
        {
            if (s == null) throw new ArgumentNullException(nameof(s));
            if (!s.CanSave(out string reason)) throw new InvalidOperationException("Can't save now: " + reason);
            var w = new JsonWriter();
            w.BeginObject();
            w.Key("summary");
            summary.Write(w);
            w.Key("state").BeginObject();
            s.WriteState(w);
            w.EndObject();
            w.EndObject();
            return w.ToString();
        }

        /// <summary>The .meta file's text: the summary alone.</summary>
        public static string WriteSummary(SaveSummary summary)
        {
            var w = new JsonWriter();
            summary.Write(w);
            return w.ToString();
        }

        /// <summary>Reads a .meta file, or the summary at the top of a .sav.</summary>
        public static SaveSummary ReadSummary(string text)
        {
            var root = JsonNode.Parse(text);
            return SaveSummary.Read(root.Has("summary") ? root["summary"] : root);
        }

        /// <summary>Rebuilds the campaign from save text. Throws <see cref="SaveFormatException"/> with a readable reason.</summary>
        public static GameSession Read(string text) => Read(text, out _);

        public static GameSession Read(string text, out SaveSummary summary)
        {
            var root = JsonNode.Parse(text);
            summary = SaveSummary.Read(root["summary"]);
            if (summary.Version > Version)
                throw new SaveFormatException($"It was made by a newer version of the game (save format {summary.Version}, this one reads up to {Version}). Update the game to continue it.", true);
            if (summary.Version < 1) throw new SaveFormatException("The save has no format version.");
            if (summary.Edition != "full") throw new SaveFormatException("It isn't a save from the full game.", true);
            try
            {
                return GameSession.ReadState(root.Need("state"), summary.Version);
            }
            catch (SaveFormatException)
            {
                throw;
            }
            catch (Exception e)
            {
                throw new SaveFormatException("The save is damaged (" + e.GetType().Name + ": " + e.Message + ").", e);
            }
        }

        /// <summary>
        /// Writes, reads back and writes again: true when both texts match, so everything the writer
        /// puts in comes back out the same. Cheap enough to run on every save.
        /// </summary>
        public static bool RoundTrips(string text, out string problem)
        {
            problem = "";
            try
            {
                var again = Read(text, out var summary);
                // Carry the tracker state through (it's only taken when a tracker attaches).
                if (again.HasSavedTrackerState) _ = new AchievementTracker(again);
                string second = Write(again, summary);
                if (second == text) return true;
                int i = 0;
                while (i < text.Length && i < second.Length && text[i] == second[i]) i++;
                int from = Math.Max(0, i - 60);
                problem = "differs at " + i + ": ..." + text.Substring(from, Math.Min(120, text.Length - from)) + " vs ..." +
                    second.Substring(Math.Min(from, second.Length), Math.Min(120, Math.Max(0, second.Length - from)));
                return false;
            }
            catch (Exception e)
            {
                problem = e.Message;
                return false;
            }
        }
    }
}
