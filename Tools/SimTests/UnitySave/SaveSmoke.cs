#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using LegitEnough.Game;
using LegitEnough.Sim;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace LegitEnoughCI
{
    /// <summary>
    /// Batch-mode check of save/load in the real game (full edition), on a throwaway copy of the
    /// project. Saves go to the real folder, Application.persistentDataPath/Saves (what Steam
    /// Auto-Cloud syncs), but under a slot of their own ("harness-*"), which is deleted at the end:
    /// a player's slot1 is never read or written.
    /// Steps: title without a save (no CONTINUE, real version string), NEW BUSINESS (the card: JUST OPEN UP,
    /// STANDARD, OPEN THE SHOP; a guided Day 1 makes no morning save), the morning autosave lands on disk, Day 1 played to the night report (night autosave), a relaunch to the
    /// title (CONTINUE + summary, NEW BUSINESS asks first), CONTINUE resumes the exact campaign
    /// (same save text), NEXT DAY, the pause menu (SAVE &amp; QUIT, saved-progress line), a broken
    /// save opens its backup, two broken files give a message, and SAVE &amp; QUIT saves and quits.
    /// Run: Unity -batchmode -projectPath COPY -executeMethod LegitEnoughCI.SaveSmoke.Run
    /// </summary>
    public static class SaveSmoke
    {
        const string ArmedKey = "LegitEnoughCI.SaveSmoke.Armed";
        static readonly List<string> Errors = new List<string>();
        static string _out;
        static IEnumerator _script;
        static double _waitUntil;
        static RenderTexture _rt;
        static bool _savesDirExisted;
        static string _expectedDir;
        static bool _quitting;
        static int _shots;

        static GameRoot G => GameRoot.Instance;
        static GameSession S => G != null ? G.Session : null;

        public static void Run()
        {
            SessionState.SetBool(ArmedKey, true);
            Boot.Arm();
        }

        [InitializeOnLoad]
        static class Boot
        {
            static double _stableSince = -1;
            static bool _armed;

            static Boot()
            {
                if (!SessionState.GetBool(ArmedKey, false)) return;
                if (EditorApplication.isPlaying) EditorApplication.isPlaying = false;
                Arm();
            }

            public static void Arm()
            {
                if (_armed) return;
                _armed = true;
                EditorApplication.update += Wait;
            }

            static void Wait()
            {
                if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    _stableSince = -1;
                    return;
                }
                double now = EditorApplication.timeSinceStartup;
                if (_stableSince < 0) { _stableSince = now; return; }
                if (now - _stableSince < 5.0) return;
                EditorApplication.update -= Wait;
                SessionState.SetBool(ArmedKey, false);
                Begin();
            }
        }

        static void Begin()
        {
            _out = Environment.GetEnvironmentVariable("LE_SAVE_OUT");
            if (string.IsNullOrEmpty(_out)) _out = Path.GetFullPath("SaveSmokeOut");
            Directory.CreateDirectory(_out);
            File.WriteAllText(Path.Combine(_out, "log.txt"), "save smoke start " + DateTime.Now + "\n");
            Application.logMessageReceived += OnLog;
            EditorApplication.playModeStateChanged += OnPlayMode;

            GameRoot.DemoBuild = false;
            _expectedDir = Path.Combine(Application.persistentDataPath, "Saves");
            _savesDirExisted = Directory.Exists(_expectedDir);
            SaveSystem.BatchDirectory = _expectedDir;
            SaveSystem.Slot = "harness-" + System.Diagnostics.Process.GetCurrentProcess().Id;
            Cleanup();
            Note("persistentDataPath = " + Application.persistentDataPath);
            Note("save path = " + SaveSystem.SavePath());

            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            EditorApplication.isPlaying = true;
        }

        static void OnLog(string msg, string stack, LogType type)
        {
            File.AppendAllText(Path.Combine(_out, "log.txt"), $"[{type}] {msg}\n");
            if ((type == LogType.Error || type == LogType.Exception || type == LogType.Assert) && !msg.Contains("Curl error") && !msg.Contains("licens"))
                Errors.Add(msg + "\n" + stack);
        }

        static void Note(string text) => File.AppendAllText(Path.Combine(_out, "log.txt"), "## " + text + "\n");

        static void Check(bool ok, string what)
        {
            Note((ok ? "ok: " : "CHECK FAILED: ") + what);
            if (!ok) Errors.Add("CHECK FAILED: " + what);
        }

        static void OnPlayMode(PlayModeStateChange s)
        {
            if (s == PlayModeStateChange.EnteredPlayMode)
            {
                _script = Script();
                EditorApplication.update += Drive;
            }
            else if (s == PlayModeStateChange.EnteredEditMode && _quitting)
            {
                AfterQuit();
            }
        }

        static void Drive()
        {
            if (EditorApplication.timeSinceStartup < _waitUntil) return;
            try
            {
                if (!_script.MoveNext()) Finish();
            }
            catch (Exception e)
            {
                Errors.Add("DRIVER EXCEPTION: " + e);
                Finish();
            }
        }

        /// <summary>Yield a number: wait that many seconds. Yield a Func&lt;bool&gt;: wait until true (30 s max).</summary>
        static IEnumerable Until(Func<bool> cond, string what, double timeout = 30)
        {
            double start = EditorApplication.timeSinceStartup;
            while (!cond())
            {
                if (EditorApplication.timeSinceStartup - start > timeout)
                {
                    Check(false, "timed out waiting for " + what);
                    yield break;
                }
                yield return null;
            }
        }

        /// <summary>
        /// The NEW BUSINESS card: JUST OPEN UP (a guided Day 1 makes no morning save), STANDARD, OPEN THE SHOP.
        /// </summary>
        static IEnumerable OpenNewBusiness(bool shot)
        {
            foreach (var x in Until(() => G.Top is NewBusinessView, "the NEW BUSINESS card")) yield return x;
            foreach (var x in Pause(0.3)) yield return x;
            Submit("newbiz-quick");
            Submit("newbiz-standard");
            foreach (var x in Pause(0.2)) yield return x;
            if (shot) Shot("new_business_card");
            Submit("newbiz-open");
        }

        static IEnumerable Pause(double seconds)
        {
            _waitUntil = EditorApplication.timeSinceStartup + seconds;
            yield return null;
        }

        static IEnumerator Script()
        {
            foreach (var x in Until(() => G != null && G.Session != null && G.Top is TitleView, "the title")) yield return x;
            var doc = G.GetComponentInChildren<UIDocument>();
            _rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            _rt.Create();
            doc.panelSettings.targetTexture = _rt;
            foreach (var x in Pause(1.0)) yield return x;

            // ---- 1. the title with no save
            Check(!S.IsDemo, "the full game is running");
            Check(SaveSystem.Enabled, "saving is on for this harness");
            Check(G.Stage.Q("title-continue") == null, "no CONTINUE without a save");
            Check(G.Stage.Q("title-play") is Button, "NEW BUSINESS is there");
            Check(G.Stage.Q("title-settings") is Button, "SETTINGS is on the full title");
            var version = G.Stage.Q<Label>("title-version");
            Check(version != null && version.text == "v" + Application.version, "the real version: " + version?.text);
            Check(!HasText(G.Stage, "No saves yet") && !HasText(G.Stage, "v0.2 pixel"), "the placeholder footer is gone");
            Shot("title_no_save");

            // ---- 2. NEW BUSINESS: the card, then the morning card autosaves
            Submit("title-play");
            foreach (var x in OpenNewBusiness(true)) yield return x;
            foreach (var x in Until(() => G.Top is DayStartView, "the Day 1 morning card")) yield return x;
            Check(S.IsCampaign && !S.Rules.Tutorial, "a campaign without R.'s notes");
            foreach (var x in Pause(0.5)) yield return x;
            string sav = SaveSystem.SavePath();
            Check(File.Exists(sav) && File.Exists(SaveSystem.MetaPath()), "the morning autosave is on disk: " + sav);
            Check(Path.GetFullPath(sav).StartsWith(Path.GetFullPath(Application.persistentDataPath), StringComparison.OrdinalIgnoreCase),
                "the save is under persistentDataPath");
            var meta = SaveSystem.Peek();
            Check(meta != null && meta.Day == 1 && meta.Phase == DayPhase.Morning, "the .meta says Day 1, morning: " + meta?.When);
            Check(meta != null && meta.GameVersion == Application.version, "the .meta carries the game version");
            Shot("day1_morning");

            // ---- 3. play Day 1 to the night report (no customers: the clock runs out)
            Submit("daycard-start");
            foreach (var x in Pause(0.3)) yield return x;
            S.OpenShop();
            S.SetAcceptingJobs(Countries.France, false);
            S.Inbox.MarkRead(1);
            S.DebugAdvanceMinutes(Balance.CloseMinute - S.Clock.Minute + 5);
            foreach (var x in Until(() => S.Phase == DayPhase.AfterHours, "closing time")) yield return x;
            Check(S.CloseShop(), "the empty shop closes");
            foreach (var x in Until(() => G.Top is DayReportView, "the night report")) yield return x;
            foreach (var x in Pause(0.5)) yield return x;
            meta = SaveSystem.Peek();
            Check(meta != null && meta.Day == 1 && meta.Phase == DayPhase.Closed, "the night autosave: " + meta?.When);
            Check(File.Exists(sav + ".bak"), "the morning save became the .bak");
            Check(!File.Exists(sav + ".tmp"), "no .tmp left behind");
            var summary = SaveCodec.Summarize(S, "check", new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
            string before = SaveCodec.Write(S, summary);
            int cashBefore = S.Ledger.Cash;
            var original = S;
            Shot("day1_report");

            // ---- 4. "relaunch": a fresh session behind a fresh title, as at boot
            G.NewGame(12345);
            G.Open(new TitleView(G));
            foreach (var x in Pause(0.6)) yield return x;
            Check(G.Stage.Q("title-continue") is Button, "CONTINUE shows when a save exists");
            // A campaign save shows its two lines ("DAY 1 · WEEK 1 OF 6") in place of the save note.
            var note = G.Stage.Q<Label>("title-line1") ?? G.Stage.Q<Label>("title-save");
            Check(note != null && note.text.IndexOf("Day 1", StringComparison.OrdinalIgnoreCase) >= 0, "the title says which day is saved: " + note?.text);
            Shot("title_continue");
            Submit("title-play");
            foreach (var x in Pause(0.4)) yield return x;
            Check(G.Top is ConfirmView, "NEW BUSINESS asks before overwriting the save");
            Shot("title_overwrite_confirm");
            Submit("confirm-cancel");
            foreach (var x in Pause(0.3)) yield return x;
            Check(G.Top is TitleView, "CANCEL keeps the title (and the save)");

            // ---- 5. CONTINUE resumes the exact campaign
            Submit("title-continue");
            foreach (var x in Until(() => G.Top is DayReportView, "the night report after CONTINUE")) yield return x;
            Check(S != original, "a new session was loaded");
            Check(S.Day == 1 && S.Phase == DayPhase.Closed && S.Ledger.Cash == cashBefore, $"Day 1 night, cash {S.Ledger.Cash} = {cashBefore}");
            Check(!S.Country(Countries.France).AcceptingJobs, "France switched off on Day 1 is still off");
            Check(SaveCodec.Write(S, summary) == before, "the loaded campaign is identical to the one saved (same save text)");
            Shot("continued_report");

            // ---- 6. the next day, the pause menu
            Submit("report-next");
            foreach (var x in Until(() => G.Top is DayStartView && S.Day == 2, "the Day 2 morning card")) yield return x;
            foreach (var x in Pause(0.5)) yield return x;
            meta = SaveSystem.Peek();
            Check(meta != null && meta.Day == 2, "the Day 2 morning autosave: " + meta?.When);
            Submit("daycard-start");
            foreach (var x in Pause(0.3)) yield return x;
            G.Open(new PauseView(G));
            foreach (var x in Pause(0.4)) yield return x;
            Check(G.Stage.Q("pause-savequit") is Button, "SAVE & QUIT is on the full pause menu");
            Check(G.Stage.Q("pause-quit") == null, "the old QUIT (\"this campaign will be lost\") is gone");
            Check(!HasText(G.Stage, "will be lost"), "no \"will be lost\" wording");
            var saved = G.Stage.Q<Label>("pause-saved");
            Check(saved != null && saved.text.Contains("Day 2"), "the pause menu says what's saved: " + saved?.text);
            Shot("pause_menu");
            Submit("pause-resume");
            foreach (var x in Pause(0.3)) yield return x;

            // ---- 7. a broken save opens its backup; two broken files give a message
            File.WriteAllText(sav, "{\"summary\": garbage");
            G.NewGame(222);
            G.Open(new TitleView(G));
            foreach (var x in Pause(0.5)) yield return x;
            Submit("title-continue");
            foreach (var x in Until(() => G.Find<TitleView>() == null, "CONTINUE from the backup")) yield return x;
            foreach (var x in Pause(0.5)) yield return x;
            Check(S.Day >= 1 && !S.IsDemo, "the backup opened (Day " + S.Day + ", " + S.Phase + ")");
            Check(HasText(G.Stage, "backup"), "a toast says the backup was opened");
            Shot("continued_from_backup");
            File.WriteAllText(sav, "not json");
            File.WriteAllText(sav + ".bak", "not json either");
            G.NewGame(333);
            G.Open(new TitleView(G));
            foreach (var x in Pause(0.5)) yield return x;
            Submit("title-continue");
            foreach (var x in Pause(0.5)) yield return x;
            Check(G.Top is ConfirmView && HasText(G.Stage, "couldn't open"), "two broken files: a message, no crash");
            Shot("broken_save_message");
            Submit("confirm-ok"); // NEW BUSINESS instead
            foreach (var x in OpenNewBusiness(false)) yield return x;
            foreach (var x in Until(() => G.Top is DayStartView, "a new business after the broken save")) yield return x;
            foreach (var x in Pause(0.5)) yield return x;
            meta = SaveSystem.Peek();
            Check(meta != null && meta.Day == 1 && meta.Phase == DayPhase.Morning, "the new business saved over the broken file: " + meta?.When);
            Submit("daycard-start");
            foreach (var x in Pause(0.3)) yield return x;

            // ---- 8. SAVE & QUIT in a quiet moment of the open day
            S.OpenShop();
            foreach (var x in Pause(0.5)) yield return x;
            Check(S.CanSave(), "the empty open shop can save");
            G.Open(new PauseView(G));
            foreach (var x in Pause(0.3)) yield return x;
            _expectMinute = S.Clock.Minute;
            _quitting = true;
            Submit("pause-savequit");
            // Play mode ends; AfterQuit checks the file and finishes.
            foreach (var x in Pause(30)) yield return x;
            Check(false, "SAVE & QUIT did not leave play mode");
        }

        static float _expectMinute;

        static void AfterQuit()
        {
            EditorApplication.update -= Drive;
            var meta = SaveSystem.Peek();
            Check(meta != null && meta.Day == 1 && meta.Phase == DayPhase.Open && Math.Abs(meta.Minute - _expectMinute) < 5f,
                $"SAVE & QUIT saved the open day: {meta?.When} (expected about {Calendar.ClockText(_expectMinute)})");
            var loaded = SaveSystem.TryLoad(out string msg);
            Check(loaded != null && loaded.Phase == DayPhase.Open && msg.Length == 0, "and it loads: " + msg);
            Finish();
        }

        static void Finish()
        {
            EditorApplication.update -= Drive;
            Cleanup();
            Note($"DONE: {Errors.Count} errors");
            File.WriteAllText(Path.Combine(_out, "errors.txt"), string.Join("\n-----\n", Errors));
            EditorApplication.Exit(Errors.Count == 0 ? 0 : 1);
        }

        /// <summary>Deletes this harness's slot (never slot1), and the Saves folder if this run made it.</summary>
        static void Cleanup()
        {
            try
            {
                if (!Directory.Exists(_expectedDir)) return;
                foreach (var f in Directory.GetFiles(_expectedDir, SaveSystem.Slot + ".*")) File.Delete(f);
                if (!_savesDirExisted && Directory.GetFileSystemEntries(_expectedDir).Length == 0) Directory.Delete(_expectedDir);
            }
            catch (Exception e)
            {
                Note("cleanup: " + e.Message);
            }
        }

        static void Shot(string name)
        {
            if (_rt == null) return;
            var prev = RenderTexture.active;
            RenderTexture.active = _rt;
            var tex = new Texture2D(_rt.width, _rt.height, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, _rt.width, _rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(_out, $"{++_shots:00}_{name}.png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        static void Submit(string name)
        {
            var el = G.Stage.Q(name);
            Check(el != null, "element '" + name + "' exists");
            if (el == null) return;
            using (var e = NavigationSubmitEvent.GetPooled())
            {
                e.target = el;
                el.SendEvent(e);
            }
        }

        static bool HasText(VisualElement root, string text)
        {
            bool found = false;
            root.Query<Label>().ForEach(l =>
            {
                if (l.text != null && l.text.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0 && l.resolvedStyle.display != DisplayStyle.None) found = true;
            });
            root.Query<Button>().ForEach(b =>
            {
                if (b.text != null && b.text.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0) found = true;
            });
            return found;
        }
    }
}
#endif
