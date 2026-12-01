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
using C = LegitEnough.Sim.GameSession.ChoiceIds;

namespace LegitEnoughCI
{
    /// <summary>
    /// Batch-mode check of the FULL game's visa flow, the new settings rows and LARGER TEXT, on a throwaway
    /// copy of the project (Tools/SimTests/unity-visa.ps1). The sandbox (GameRoot.NewGame(seed)) with test
    /// money and reputation: buy the VISA LICENSE in the SHOP (shop-buy-VISA), a forced visa walk-in, the
    /// client sheet with their passport, the editor's visa form (editor-type-visa, class, entries, fields
    /// from VisaEvaluator.Expected), PRINT STICKER, the tray sticker, AFFIX (print-affix), their passport
    /// with our sticker, hand over and get paid (quality 90+), the handbook's VISAS tab and a country's VISA
    /// page, the settings card's new rows (SFX, FAST WAIT, FRAME RATE, LARGER TEXT, LOGS), FAST WAIT running
    /// the empty shop at 2x, and le-root--legible pictures at 1280x800. No saves are written.
    /// The import of the copy also compiles the Steam assembly (Steamworks.NET from Packages/manifest.json).
    /// Run: Unity -batchmode -projectPath COPY -executeMethod LegitEnoughCI.VisaSmoke.Run
    /// </summary>
    public static class VisaSmoke
    {
        const string ArmedKey = "LegitEnoughCI.VisaSmoke.Armed";
        const ulong Seed = 12345;
        static readonly List<string> Errors = new List<string>();
        static string _out;
        static IEnumerator _script;
        static double _waitUntil;
        static RenderTexture _rt;
        static RenderTexture _deck;
        static int _shots;
        static readonly List<string> Small = new List<string>();

        static GameRoot G => GameRoot.Instance;
        static GameSession S => G != null ? G.Session : null;
        static UIDocument Doc => G.GetComponentInChildren<UIDocument>();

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
            _out = Environment.GetEnvironmentVariable("LE_VISA_OUT");
            if (string.IsNullOrEmpty(_out)) _out = Path.GetFullPath("VisaSmokeOut");
            Directory.CreateDirectory(_out);
            File.WriteAllText(Path.Combine(_out, "log.txt"), "visa smoke start " + DateTime.Now + "\n");
            Application.logMessageReceived += OnLog;
            EditorApplication.playModeStateChanged += OnPlayMode;

            // The Steam assembly compiled with the import: say so, so the log shows it.
            bool steam = false;
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
                if (a.GetName().Name == "LegitEnough.Steam") steam = true;
            Check(steam, "the LegitEnough.Steam assembly compiled and loaded (Steamworks.NET resolved)");

            GameRoot.DemoBuild = false;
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
            if (s != PlayModeStateChange.EnteredPlayMode) return;
            _script = Script();
            EditorApplication.update += Drive;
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

        static IEnumerable Pause(double seconds)
        {
            _waitUntil = EditorApplication.timeSinceStartup + seconds;
            yield return null;
        }

        // ------------------------------------------------------------------ the sim, driven like the bots do

        /// <summary>Runs the sim by hand (GameRoot is held still meanwhile, so nothing ticks twice).</summary>
        static bool SimUntil(Func<bool> cond, float maxSeconds, string what)
        {
            G.enabled = false;
            float t = 0f;
            while (!cond())
            {
                S.Paused = false;
                S.Tick(0.05f);
                t += 0.05f;
                if (S.Printer.Jammed) S.ClearPrinterJam();
                if (t > maxSeconds)
                {
                    Check(false, $"sim timed out after {maxSeconds}s waiting for {what} (phase {S.Phase}, {S.Now})");
                    return false;
                }
            }
            return true;
        }

        static void SimFor(float seconds) => SimUntil(Timer(seconds), seconds + 1f, "time");

        static Func<bool> Timer(float seconds)
        {
            float left = seconds;
            return () => (left -= 0.05f) <= 0f;
        }

        /// <summary>Waits until this visitor offers the choice. Anyone else at the counter (Samir on Day 1) is turned away.</summary>
        static bool WaitForChoice(Visit target, string id, float max)
        {
            return SimUntil(() =>
            {
                DeclineOthers(target);
                return target.Phase == VisitPhase.Choosing && target.Choices.Exists(c => c.Id == id && c.Enabled);
            }, max, "the choice '" + id + "'");
        }

        static void DeclineOthers(Visit target)
        {
            foreach (var w in S.Visits.ToArray())
            {
                // Only new askers (no order yet): a customer of ours is never turned away.
                if (w == target || w.Order != null || w.Phase != VisitPhase.Choosing) continue;
                if (w.Choices.Exists(c => c.Id == C.Decline && c.Enabled)) S.Choose(w.Id, C.Decline);
            }
        }

        /// <summary>A careful photo under the order's true rules (the bots' TakeGoodPhoto, without its asserts).</summary>
        static PhotoCapture TakeGoodPhoto(Visit v)
        {
            var session = S.BeginPhotoSession(v.Id);
            Check(session != null, "the photo session starts");
            if (session == null) return null;
            var rules = S.PhotoRulesFor(v.Order);
            var subj = session.Subject;
            int guard = 0;
            while (subj.HasGlasses && (!rules.GlassesAllowed || subj.WearingSunglasses) && guard++ < 4) subj.Command(PhotoCommand.RemoveGlasses);
            if (subj.HatOn && !rules.HeadwearAllowed) subj.Command(PhotoCommand.RemoveHat);
            session.PullBackdrop(rules.Backdrop);
            SimUntil(() => !session.Rig.SwappingBackdrop, 10f, "the backdrop swap");
            while (session.Rig.Zoom < S.Camera.MaxZoom) session.ZoomBy(0.25f);
            PhotoCapture shot = null;
            for (int attempt = 0; attempt < 40; attempt++)
            {
                if (!rules.ExpressionOk(subj.Expression)) subj.Command(PhotoCommand.NeutralFace);
                subj.Command(PhotoCommand.HoldStill);
                subj.BeginDrag();
                subj.DragTo(0, 0);
                SimUntil(() => subj.Pose == HeadPose.Center, 3f, "a centred pose");
                subj.EndDrag();
                SimFor(0.3f);
                if (Math.Abs(subj.GazeX) > 0.2f || Math.Abs(subj.GazeY) > 0.2f)
                {
                    subj.Command(PhotoCommand.LookAtCamera);
                    SimFor(0.4f);
                }
                var head = PortraitGeometry.HeadWorld(subj.Customer.Look, subj.Pose, subj.SeatOffset, subj.Slouch, subj.HatOn);
                session.Rig.PanX = head.CenterX;
                session.Rig.PanY = head.CenterY + 0.25f;
                session.Rig.ClampTo(S.Camera);
                if (subj.Customer.Behavior.LidDroop > 0f || subj.Expression == Expression.Tired) subj.Command(PhotoCommand.OpenEyes);
                SimUntil(() => subj.Lid < 0.2f && !subj.InMotion, 10f, "open eyes");
                session.PressShutter();
                SimUntil(() => session.JustCaptured != null, 2f, "the capture");
                shot = session.TakeJustCaptured();
                bool good = !shot.EyesClosed && !shot.EyesHalfClosed && shot.Pose == HeadPose.Center && !shot.Blurred
                    && rules.ExpressionOk(shot.Expression) && Math.Abs(shot.GazeX) < 0.3f;
                if (good) break;
            }
            var h = shot.HeadInFrame;
            float target = (rules.CoverageMin + rules.CoverageMax) * 0.5f;
            float cropH = h.H / target;
            float top = h.Y - 0.1f * cropH;
            shot.Crop = PortraitGeometry.MakeCrop(h.CenterX, top + cropH * 0.5f, cropH);
            S.KeepPhoto(shot);
            return shot;
        }

        // ------------------------------------------------------------------ the script

        static IEnumerator Script()
        {
            foreach (var x in Until(() => G != null && G.Session != null && G.Top is TitleView, "the title")) yield return x;
            _rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            _rt.Create();
            Doc.panelSettings.targetTexture = _rt;
            foreach (var x in Pause(0.5)) yield return x;

            // ---- 0. the sandbox, as the harnesses make it
            G.NewGame(Seed);
            foreach (var x in Until(() => G.Top is DayStartView, "the Day 1 morning card")) yield return x;
            Check(!S.IsDemo && S.Rules.Visas, "the full game with visas on");
            Check(!S.IsCampaign, "NewGame(seed) is the sandbox, not a campaign");
            Check(!S.VisaLicensed, "no license at the start");
            Submit("daycard-start");
            foreach (var x in Pause(0.3)) yield return x;
            S.OpenShop();
            // Day 1 belongs to Samir: let the shop be (no customers matter for this run).

            // ---- 1. DebugGrant(5000, 120), the SHOP's LICENSES row
            S.DebugGrant(5000, 120f);
            Check(S.VisaLicenseAvailable, "the license is for sale at reputation 120");
            G.OpenComputer();
            var pc = G.Find<ComputerView>();
            pc.OpenApp("shop");
            foreach (var x in Pause(0.4)) yield return x;
            ScrollToBottom("le-os-form--full");
            foreach (var x in Pause(0.3)) yield return x;
            Check(G.Stage.Q("shop-buy-VISA") is Button, "the LICENSES row has a BUY button (shop-buy-VISA)");
            Check(HasText(G.Stage, "VISA LICENSE"), "the row says VISA LICENSE");
            Shot("shop_license_for_sale");

            // ---- 2. buy it
            int cash = S.Ledger.Cash;
            Submit("shop-buy-VISA");
            foreach (var x in Pause(0.4)) yield return x;
            Check(S.VisaLicensed, "the license is owned");
            Check(S.Ledger.Cash == cash - Balance.VisaLicensePrice, $"$1,200 paid ({cash} -> {S.Ledger.Cash})");
            ScrollToBottom("le-os-form--full");
            foreach (var x in Pause(0.3)) yield return x;
            Check(G.Stage.Q("shop-buy-VISA") == null && HasText(G.Stage, "Licensed."), "the row says Licensed, with no button");
            Shot("shop_license_owned");
            pc.OpenApp("messages");
            foreach (var x in Pause(0.4)) yield return x;
            Check(HasText(G.Stage, "visa work"), "R.'s visa intro mail is in");
            Shot("messages_visa_intro");
            foreach (var x in Legible1280("messages_legible")) yield return x;
            pc.Close();
            foreach (var x in Pause(0.2)) yield return x;

            // ---- 3. a visa walk-in
            int before = S.Orders.All.Count;
            Visit v = null;
            S.DebugSpawnWalkIn(visa: true);
            SimUntil(() =>
            {
                v = S.Visits.Find(x => x.Phase == VisitPhase.Choosing && x.Request != null && x.Request.DocType == DocType.Visa);
                if (v == null) DeclineOthers(null);
                return v != null;
            }, 300f, "a visitor asking for a visa");
            if (v == null) yield break;
            string cid = v.Request.CountryId;
            Note($"visa asker #{v.Id}: {cid}, purpose {v.Request.Purpose}, host {v.Request.Host}");
            Check(v.Request.Host != null, "the visa request carries their passport");
            Check(S.Country(cid).Spec.Visa != null, cid + " issues visas");
            if (!S.Country(cid).Owned)
            {
                // Their destination's section isn't owned: buy it while they wait (the job is offered again).
                Check(S.BuyHandbook(cid), "bought the " + cid + " section while they wait");
            }
            if (!WaitForChoice(v, C.Accept, 60f)) yield break;
            G.enabled = true;
            foreach (var x in Pause(0.4)) yield return x;
            Shot("counter_visa_request");
            S.Choose(v.Id, C.Accept);
            var order = v.Order;
            Check(order != null && order.DocType == DocType.Visa, "an order for a visa");
            if (order == null) yield break;
            Check(order.Host != null && order.Trip != null && order.Trip.Count > 0, "the order has their passport and the TRIP lines");
            Check(order.Draft.DocType == DocType.Visa, "the draft starts as a visa");

            // ---- 4. the photo (their visa photo rules), the client sheet with their passport
            WaitForChoice(v, C.TakePhoto, 60f);
            S.Choose(v.Id, C.TakePhoto);
            SimUntil(() => v.Phase == VisitPhase.PhotoSitting && !v.Moving, 30f, "seated");
            var photo = TakeGoodPhoto(v);
            S.FinishPhotoSitting(v.Id);
            SimFor(2f);
            G.enabled = true;
            G.Open(new SlipView(G, order.Id));
            foreach (var x in Pause(0.5)) yield return x;
            Check(HasText(G.Stage, "TRIP") && HasText(G.Stage, "THEIR PASSPORT"), "the sheet has TRIP and THEIR PASSPORT");
            Check(G.Stage.Q(className: "le-hostpass") != null, "their passport lies beside the sheet");
            Shot("client_sheet_with_passport");
            G.Find<SlipView>()?.Close();

            // ---- 5. the editor's visa form
            G.OpenComputer(order.Id);
            pc = G.Find<ComputerView>();
            foreach (var x in Pause(0.5)) yield return x;
            Check(G.Stage.Q("editor-type-visa") is Button && G.Stage.Q("editor-type-passport") is Button, "PASSPORT / VISA in the type row");
            Submit("editor-type-visa");
            foreach (var x in Pause(0.2)) yield return x;
            Submit("tpl-" + cid);
            foreach (var x in Pause(0.3)) yield return x;
            var spec = S.Country(cid).Spec;
            string code = VisaEvaluator.Expected(DocField.VisaClass, order, spec);
            string entries = VisaEvaluator.Expected(DocField.Entries, order, spec);
            Submit("visa-class-" + code);
            foreach (var x in Pause(0.2)) yield return x;
            Submit("visa-entries-" + entries.ToLowerInvariant());
            foreach (var x in Pause(0.2)) yield return x;
            Check(order.Draft.Get(DocField.VisaClass) == code, "class " + code + " picked");
            Check(order.Draft.Get(DocField.Entries) == entries, "entries " + entries + " picked");
            foreach (var f in spec.Visa.AllFields())
                if (f != DocField.DocumentNumber && f != DocField.VisaClass && f != DocField.Entries)
                    order.Draft.Set(f, VisaEvaluator.Expected(f, order, spec));
            order.Draft.PhotoId = photo?.Id;
            pc.OpenEditor(order.Id); // re-render with the typed values
            foreach (var x in Pause(0.3)) yield return x;
            Submit("editor-docnumber");
            foreach (var x in Pause(0.3)) yield return x;
            Check(order.Draft.Get(DocField.DocumentNumber).Length > 0, "GENERATE filled the VISA NO.: " + order.Draft.Get(DocField.DocumentNumber));
            Check(G.Stage.Q(className: "le-visapage") != null, "the preview is a visa sticker");
            Check(G.Stage.Q("editor-print") is Button b && b.text.StartsWith("PRINT STICKER"), "PRINT STICKER");
            Shot("editor_visa_form");
            ScrollEditor(10000f);
            foreach (var x in Pause(0.3)) yield return x;
            Shot("editor_visa_form_scrolled");
            ScrollEditor(0f);
            foreach (var x in Legible1280("editor_visa_legible")) yield return x;

            // ---- 6. print the sticker, the tray, AFFIX
            int pagesBefore = S.Printer.Tray.Count;
            Submit("editor-print");
            pc.Close();
            SimUntil(() => S.Printer.Tray.Count > pagesBefore, 120f, "the sticker in the tray");
            G.enabled = true;
            foreach (var x in Pause(0.6)) yield return x;
            Shot("shop_tray_sticker");
            var page = S.Printer.Tray[S.Printer.Tray.Count - 1];
            Check(page.Data.DocType == DocType.Visa, "the tray page is a visa sticker");
            G.Open(new PrintMenu(G, page.Id));
            foreach (var x in Pause(0.4)) yield return x;
            var affix = G.Stage.Q<Button>("print-affix");
            Check(affix != null && affix.text.StartsWith("AFFIX INTO"), "AFFIX INTO {SURNAME}'S PASSPORT: " + affix?.text);
            Shot("printmenu_affix");
            int cashAffix = S.Ledger.Cash;
            Submit("print-affix");
            foreach (var x in Pause(0.4)) yield return x;
            Check(S.Ledger.Cash == cashAffix - Balance.VisaStickerCost, $"the sticker cost {Balance.VisaStickerCost}");
            var doc = S.DeskDocuments.Find(d => d.OrderId == order.Id);
            Check(doc != null && doc.Host != null, "the sticker is in their passport (doc.Host)");
            if (doc == null) yield break;
            Shot("shop_desk_passport_with_visa");

            // ---- 7. their passport with our sticker
            G.Open(new PassportView(G, doc));
            foreach (var x in Pause(0.5)) yield return x;
            Check(G.Stage.Q(className: "le-visapage--book") != null && G.Stage.Q(className: "le-hostpass") != null, "PassportView: their data page and our sticker");
            Shot("passport_with_visa");
            // R16: our sticker's small labels at 24px under LARGER TEXT (Deck size).
            foreach (var x in Legible1280("passport_with_visa_legible")) yield return x;
            G.Find<PassportView>()?.Close();

            // ---- 8. hand over and get paid
            bool given = false;
            float waited = 0f;
            int ticks = 0;
            G.enabled = false;
            while (!given && waited < 900f)
            {
                DeclineOthers(null);
                var at = S.Visits.Find(x => x.Order == order && x.Phase != VisitPhase.Gone);
                if (at != null && S.GiveDocument(at.Id, doc.Id))
                {
                    given = true;
                    break;
                }
                S.Paused = false;
                S.Tick(0.05f);
                waited += 0.05f;
                // A pickup: nobody's waiting, so move the clock on to when they come back.
                if (at == null && ++ticks % 40 == 0) S.DebugAdvanceMinutes(10f);
            }
            Check(given, "handed over");
            SimUntil(() => S.CounterCash.Count > 0, 120f, "cash on the counter");
            int paid = 0;
            foreach (var pile in S.CounterCash.ToArray()) paid += S.CollectCash(pile.Id);
            Check(order.Quality != null && order.Quality.Final >= 90f, $"quality {order.Quality?.Final:0.0} >= 90 [{(order.Quality != null ? string.Join("; ", order.Quality.Findings) : "")}]");
            Check(paid > 0 && S.VisasDelivered == 1, $"paid {paid}, visas delivered {S.VisasDelivered}");
            SimFor(3f);
            G.enabled = true;
            foreach (var x in Pause(0.5)) yield return x;
            Shot("paid");

            // ---- 9. the handbook: VISAS tab, a country's VISA page
            G.ToggleHandbook("BASICS");
            foreach (var x in Pause(0.4)) yield return x;
            Check(G.Stage.Q("handbook-tab-VISAS") != null, "the handbook has a VISAS tab");
            Click("handbook-tab-VISAS");
            foreach (var x in Pause(0.4)) yield return x;
            Check(HasText(G.Stage, "VISA WORK") || HasText(G.Stage, "WHO ISSUES VISAS"), "the VISAS tab shows the visa basics");
            Shot("handbook_visas_tab");
            foreach (var x in Legible1280("handbook_tabs_legible")) yield return x;
            Click("handbook-tab-" + cid);
            foreach (var x in Pause(0.3)) yield return x;
            Check(G.Stage.Q("handbook-doc-visa") is Button, "the country page has PASSPORT / VISA");
            Submit("handbook-doc-visa");
            foreach (var x in Pause(0.4)) yield return x;
            Shot("handbook_country_visa_page");
            Submit("handbook-doc-passport");
            foreach (var x in Pause(0.3)) yield return x;
            Shot("handbook_country_passport_page");
            G.Find<HandbookView>()?.Close();
            foreach (var x in Pause(0.2)) yield return x;

            // ---- 10. the settings card's new rows
            G.Open(new SettingsView(G));
            foreach (var x in Pause(0.4)) yield return x;
            foreach (var name in new[] { "settings-volume-up", "settings-music-up", "settings-sfx-down", "settings-sfx-up", "settings-sfx-1", "settings-sfx-10",
                "settings-fullscreen", "settings-hints", "settings-fastwait", "settings-fps", "settings-largetext", "settings-logs", "settings-back" })
                Check(G.Stage.Q(name) != null, "settings: '" + name + "' exists");
            Submit("settings-sfx-5");
            foreach (var x in Pause(0.2)) yield return x;
            Check(GameSettings.SfxVolume == 5 && Mathf.Abs(GameSettings.SfxGain - Mathf.Pow(0.5f, 1.5f)) < 1e-4f, "SFX 5: gain " + GameSettings.SfxGain);
            Submit("settings-fps");
            foreach (var x in Pause(0.2)) yield return x;
            Check(GameSettings.FrameCap == 30, "FRAME RATE 30");
            Check(Application.targetFrameRate == 60, "batch runs keep the plain 60 cap");
            Submit("settings-fps");
            Submit("settings-fastwait");
            foreach (var x in Pause(0.2)) yield return x;
            Check(GameSettings.FastWait, "FAST WAIT on");
            Shot("settings_card");
            CheckSettingsFits("settings 1920x1080");
            // Switched on with the card's own button, so the picture shows LARGER TEXT as ON.
            Submit("settings-largetext");
            foreach (var x in Pause(0.2)) yield return x;
            Check(GameSettings.LargerText, "LARGER TEXT on from the settings card");
            foreach (var x in Legible1280("settings_legible")) yield return x;
            Submit("settings-largetext");
            foreach (var x in Pause(0.2)) yield return x;
            Check(!GameSettings.LargerText, "and off again");
            Submit("settings-back");
            foreach (var x in Pause(0.3)) yield return x;

            // ---- 11. FAST WAIT: the empty open shop runs 2x; a screen or a visitor brings it back to 1x
            // Whoever is still in (Samir on Day 1) is turned away first, so the shop is really empty.
            SimUntil(() =>
            {
                DeclineOthers(null);
                return !S.Visits.Exists(w => w.Phase != VisitPhase.Gone);
            }, 240f, "an empty shop");
            if (S.Phase == DayPhase.Open || S.Phase == DayPhase.AfterHours)
            {
                G.enabled = false;
                foreach (var w in S.Visits) if (w.Phase != VisitPhase.Gone) Note("still inside: #" + w.Id + " " + w.Phase);
                bool empty = !S.Visits.Exists(w => w.Phase != VisitPhase.Gone);
                G.enabled = true;
                foreach (var x in Pause(0.3)) yield return x;
                if (empty && G.Top == null)
                {
                    float m0 = S.Clock.Minute;
                    double t0 = EditorApplication.timeSinceStartup;
                    foreach (var x in Pause(1.0)) yield return x;
                    Check(G.SimSpeedActive, "FAST WAIT is running the empty shop at 2x");
                    Note($"FAST WAIT: {S.Clock.Minute - m0:0.0} game minutes in {EditorApplication.timeSinceStartup - t0:0.00} s");
                    G.ToggleHandbook();
                    foreach (var x in Pause(0.3)) yield return x;
                    Check(!G.SimSpeedActive, "an open screen stops FAST WAIT");
                    G.Find<HandbookView>()?.Close();
                }
                else Note("FAST WAIT check skipped: the shop isn't empty");
            }
            GameSettings.SetFastWait(false);
            GameSettings.SetSfxVolume(10);

            // ---- 12. LARGER TEXT toggles the root class
            GameSettings.SetLargerText(G, true);
            Check(Doc.rootVisualElement.ClassListContains("le-root--legible"), "LARGER TEXT sets le-root--legible");
            GameSettings.SetLargerText(G, false);
            Check(!Doc.rootVisualElement.ClassListContains("le-root--legible"), "and clears it");
            Note("small text left under LARGER TEXT (source px): " + (Small.Count == 0 ? "none" : string.Join(" | ", Small)));
        }

        // ------------------------------------------------------------------ LARGER TEXT at 1280x800

        /// <summary>
        /// The same moment at 1280x800 (Steam Deck) with le-root--legible on: the game held still, a picture,
        /// a check that the listed small labels are 24px, then back to 1920x1080 without the class.
        /// </summary>
        static IEnumerable Legible1280(string name)
        {
            bool was = GameSettings.LargerText;
            bool running = G.enabled;
            G.enabled = false;
            GameSettings.SetLargerText(G, true);
            if (_deck == null)
            {
                _deck = new RenderTexture(1280, 800, 24, RenderTextureFormat.ARGB32);
                _deck.Create();
            }
            Doc.panelSettings.targetTexture = _deck;
            var target = _deck;
            int frame = Time.frameCount;
            double start = EditorApplication.timeSinceStartup;
            while (Time.frameCount - frame < 4 || EditorApplication.timeSinceStartup - start < 0.5) yield return null;
            Shot(name + "_1280x800", target);
            foreach (var cls in new[] { "le-tab__state", "le-os-msg__time", "le-visapage__label", "le-set__label", "le-hb__value" })
            {
                G.Stage.Query<Label>(className: cls).ForEach(l =>
                {
                    if (!Shown(l) || string.IsNullOrEmpty(l.text)) return;
                    float fs = l.resolvedStyle.fontSize;
                    Check(fs >= 23.5f, $"{name}: .{cls} \"{Trim(l.text)}\" is {fs:0}px under LARGER TEXT");
                });
            }
            // Anything else still under 24px on this surface: noted for the review, not an error.
            G.Stage.Query<Label>().ForEach(l =>
            {
                if (!Shown(l) || string.IsNullOrEmpty(l.text) || l.resolvedStyle.fontSize >= 23.5f) return;
                string entry = $"{name}: .{string.Join(".", l.GetClasses())} {l.resolvedStyle.fontSize:0}px";
                if (!Small.Contains(entry)) Small.Add(entry);
            });
            // Nothing overflows the stage on these surfaces.
            var sb = G.Stage.worldBound;
            int outside = 0;
            G.Stage.Query<Button>().ForEach(btn =>
            {
                // Inside a scrolling list a button may sit below the fold: that's the list, not an overflow.
                if (!Shown(btn) || btn.GetFirstAncestorOfType<ScrollView>() != null) return;
                var wb = btn.worldBound;
                if (wb.width < 1f) return;
                if (wb.xMax > sb.xMax + 1f || wb.yMax > sb.yMax + 1f) outside++;
            });
            Check(outside == 0, $"{name}: no button off the stage at 1280x800 ({outside})");
            GameSettings.SetLargerText(G, was);
            Doc.panelSettings.targetTexture = _rt;
            frame = Time.frameCount;
            while (Time.frameCount - frame < 3) yield return null;
            G.enabled = running;
        }

        static void CheckSettingsFits(string at)
        {
            var card = G.Stage.Q(className: "le-settings");
            if (card == null) return;
            var sb = G.Stage.worldBound;
            var wb = card.worldBound;
            Note($"{at}: settings card {wb.width:0}x{wb.height:0} at ({wb.x - sb.x:0},{wb.y - sb.y:0})");
            Check(wb.yMin >= sb.yMin - 0.5f && wb.yMax <= sb.yMax + 0.5f, $"{at}: the settings card fits the stage (height {wb.height:0})");
        }

        static string Trim(string s) => s.Length > 24 ? s.Substring(0, 24) + "..." : s;

        static bool Shown(VisualElement e)
        {
            for (var p = e; p != null; p = p.parent)
                if (p.resolvedStyle.display == DisplayStyle.None || p.resolvedStyle.visibility == Visibility.Hidden) return false;
            return e.worldBound.width > 0f;
        }

        // ------------------------------------------------------------------ helpers

        static void Finish()
        {
            EditorApplication.update -= Drive;
            Note($"DONE: {Errors.Count} errors, {_shots} pictures");
            File.WriteAllText(Path.Combine(_out, "errors.txt"), string.Join("\n-----\n", Errors));
            EditorApplication.Exit(Errors.Count == 0 ? 0 : 1);
        }

        static void Shot(string name) => Shot(name, _rt);

        static void Shot(string name, RenderTexture rt)
        {
            if (rt == null) return;
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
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

        /// <summary>A real click (for elements with a ClickEvent callback, like handbook tabs).</summary>
        static void Click(string name)
        {
            var el = G.Stage.Q(name);
            Check(el != null, "element '" + name + "' exists");
            if (el == null) return;
            using (var e = ClickEvent.GetPooled())
            {
                e.target = el;
                el.SendEvent(e);
            }
        }

        static void ScrollToBottom(string cls)
        {
            var sv = G.Stage.Q<ScrollView>(className: cls);
            if (sv != null) sv.scrollOffset = new Vector2(0f, 100000f);
        }

        static void ScrollEditor(float y)
        {
            var sv = G.Stage.Q<ScrollView>(className: "le-os-form");
            if (sv != null) sv.scrollOffset = new Vector2(0f, y);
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
