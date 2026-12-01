using System;
using System.IO;
using System.Text;
using LegitEnough.Sim;
using UnityEngine;

namespace LegitEnough.Game
{
    /// <summary>
    /// Save files on disk (the Sim's <see cref="SaveCodec"/> makes the text). One campaign slot:
    /// <c>Saves/slot1.sav</c> (the whole campaign) and <c>slot1.meta</c> (the summary the title shows),
    /// under <see cref="Application.persistentDataPath"/>:
    /// Windows <c>%USERPROFILE%\AppData\LocalLow\McHunter Studio\Legit Enough\Saves</c>,
    /// macOS <c>~/Library/Application Support/McHunter Studio/Legit Enough/Saves</c>
    /// (Steam Auto-Cloud syncs <c>*.sav</c> and <c>*.meta</c> there).
    /// Writes are atomic: the text goes to a .tmp file first, which then replaces the save while the
    /// previous save becomes the .bak. A save that can't be read falls back to its .bak.
    /// The demo never saves, and batch runs (smoke test, trailer, store shots) never touch a
    /// player's saves unless a harness opts in with <see cref="BatchDirectory"/>.
    /// </summary>
    public static class SaveSystem
    {
        /// <summary>The campaign slot (a harness may pick its own so it never touches a player's save).</summary>
        public static string Slot = "slot1";
        public const string SaveExt = ".sav";
        public const string MetaExt = ".meta";

        /// <summary>Batch mode only: save here instead of not at all (verification harnesses).</summary>
        public static string BatchDirectory;

        static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

        public static bool Enabled => !Application.isBatchMode || !string.IsNullOrEmpty(BatchDirectory);

        public static string Directory =>
            Application.isBatchMode && !string.IsNullOrEmpty(BatchDirectory)
                ? BatchDirectory
                : Path.Combine(Application.persistentDataPath, "Saves");

        public static string SavePath(string slot = null) => Path.Combine(Directory, (slot ?? Slot) + SaveExt);
        public static string MetaPath(string slot = null) => Path.Combine(Directory, (slot ?? Slot) + MetaExt);

        /// <summary>A save (or its backup) is on disk.</summary>
        public static bool HasSave(string slot = null)
        {
            if (!Enabled) return false;
            try
            {
                return File.Exists(SavePath(slot)) || File.Exists(SavePath(slot) + ".bak");
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>The summary for the title: the .meta file, else the top of the .sav, else the backup's. Null if none reads.</summary>
        public static SaveSummary Peek(string slot = null)
        {
            if (!Enabled) return null;
            foreach (var path in new[] { MetaPath(slot), SavePath(slot), MetaPath(slot) + ".bak", SavePath(slot) + ".bak" })
            {
                try
                {
                    if (File.Exists(path)) return SaveCodec.ReadSummary(File.ReadAllText(path, Utf8));
                }
                catch (Exception)
                {
                    // Try the next one.
                }
            }
            return null;
        }

        /// <summary>Saves the campaign if it can be saved right now. Never throws.</summary>
        public static bool TrySave(GameSession s, out string error, string slot = null)
        {
            error = "";
            if (s == null || !Enabled)
            {
                error = "Saving is off.";
                return false;
            }
            if (!s.CanSave(out error)) return false;
            try
            {
                var summary = SaveCodec.Summarize(s, Application.version, DateTime.UtcNow);
                string text = SaveCodec.Write(s, summary);
                // Cheap insurance: what we write must read back to the same campaign.
                if (!SaveCodec.RoundTrips(text, out string problem))
                    Debug.LogWarning("LEGIT ENOUGH: save does not round-trip exactly (" + problem + "). Saved anyway.");
                System.IO.Directory.CreateDirectory(Directory);
                WriteAtomic(SavePath(slot), text);
                WriteAtomic(MetaPath(slot), SaveCodec.WriteSummary(summary));
                Debug.Log($"LEGIT ENOUGH: saved {summary.When} to {SavePath(slot)} ({text.Length / 1024} KB)");
                return true;
            }
            catch (Exception e)
            {
                error = e.Message;
                Debug.LogWarning("LEGIT ENOUGH: save failed: " + e);
                return false;
            }
        }

        /// <summary>
        /// Loads the campaign. On a bad save, tries its backup and says so in <paramref name="message"/>;
        /// null (and the reason) when neither reads.
        /// </summary>
        public static GameSession TryLoad(out string message, string slot = null)
        {
            message = "";
            if (!Enabled)
            {
                message = "Saving is off.";
                return null;
            }
            string path = SavePath(slot);
            string firstError = null;
            foreach (var candidate in new[] { path, path + ".bak" })
            {
                try
                {
                    if (!File.Exists(candidate)) continue;
                    var s = SaveCodec.Read(File.ReadAllText(candidate, Utf8), out var summary);
                    if (candidate != path)
                    {
                        message = (firstError != null ? "Your last save couldn't be opened. " : "Your last save is missing. ")
                            + "We opened the backup from " + summary.When + " instead.";
                        Debug.LogWarning("LEGIT ENOUGH: " + message);
                    }
                    Debug.Log($"LEGIT ENOUGH: loaded {summary.When} from {candidate} (saved by v{summary.GameVersion})");
                    return s;
                }
                catch (Exception e)
                {
                    // Players get a plain reason; the details go to the log.
                    string why = e is SaveFormatException f && f.ForPlayers ? f.Message
                        : e is SaveFormatException ? "The file is damaged."
                        : "It couldn't be read (" + e.GetType().Name + ").";
                    firstError ??= why;
                    Debug.LogWarning("LEGIT ENOUGH: could not load " + candidate + ": " + e);
                }
            }
            message = firstError != null ? "We couldn't open your saved shop. " + firstError : "There is no saved shop.";
            if (firstError != null) Debug.LogWarning("LEGIT ENOUGH: " + message);
            return null;
        }

        /// <summary>
        /// Writes <paramref name="path"/>.tmp (flushed to disk), then swaps it in. The old file becomes
        /// <paramref name="path"/>.bak, so a crash mid-write never leaves the player without a save.
        /// </summary>
        static void WriteAtomic(string path, string text)
        {
            string tmp = path + ".tmp";
            string bak = path + ".bak";
            var bytes = Utf8.GetBytes(text);
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(true);
            }
            if (!File.Exists(path))
            {
                File.Move(tmp, path);
                return;
            }
            try
            {
                File.Replace(tmp, path, bak, true);
            }
            catch (Exception e) when (e is PlatformNotSupportedException || e is IOException || e is UnauthorizedAccessException)
            {
                // Some file systems can't replace in one step: do it in two, keeping the backup.
                if (File.Exists(bak)) File.Delete(bak);
                File.Move(path, bak);
                File.Move(tmp, path);
            }
        }
    }
}
