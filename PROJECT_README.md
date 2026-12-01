# LEGIT ENOUGH

Single-player underground document-shop simulator (Unity 6000.0.85f1). The full core loop and
business simulation, presented as lit pixel art following the visual-direction canvas: a dim,
grimy shop on a 480x270 grid, pixel customers, a late-90s shop computer and a stamp logo.

## Run it

1. Open the project in Unity 6000.0.85f1.
2. Open any scene (the default `SampleScene` is fine) and press **Play**.
   `GameBootstrap` creates everything at runtime, so nothing needs to be placed in the scene.
3. The title menu is the empty shop at night. **PLAY DEMO** starts Day 1 (the demo never saves; the
   full game's title has CONTINUE, see "Save and load" below).
   To play the full game in the Editor, tick **Legit Enough > Play Full Game in Editor** (see below).

Set the Game view to 16:9 (1920x1080 or *Full HD*) to see it as most players will.

**Screen sizes.** The game is one 1920x1080 stage, always shown whole: the panel scales it by the
smaller of width/1920 and height/1080 (`PanelScreenMatchMode.Expand`, set in
`GameRoot.CreateDocument`) and `GameRoot.LayoutStage` centres it on a whole screen pixel. Any
other aspect ratio gets plain near-black bars, rgb(6, 5, 4) like the day card and the splash
(the `.le-root` background and the panel's clear colour); the stage clips its own content, so
nothing draws into them and clicks there hit nothing. 21:9 (3440x1440: the stage at 2560x1440,
1.333x) has bars at the sides; 16:10 (1920x1200, 2560x1600), 4:3 and the Steam Deck (1280x800:
the stage at 1280x720, 0.667x, 40 px bars) have them above and below. 1440p and 21:9 run at a
non-whole scale (art pixels 1 or 2 screen pixels wide); 1080p and 4K are exact. Settings'
FULLSCREEN fills the monitor the window is on (FullScreenWindow, bars as needed); windowed
picks a 16:9 window (a whole multiple of 1920x1080 when it fits), and the window can't be
resized by dragging.

## Demo and full game

The same code is both games. `GameRoot.DemoBuild` (a static) decides which session
`GameRoot.NewGame` makes: `new GameSession(seed, GameRules.Demo())` or the plain
`new GameSession(seed)`, the full game. Its starting value is fixed at compile time:

```
#if LE_FULL
        public static bool DemoBuild = false;
#else
        public static bool DemoBuild = true;
#endif
```

Only the full game's player build adds the `LE_FULL` define (see "Build the full game"), so the
Editor, the demo build and every harness compile the demo default. Everything demo-only checks
`GameSession.IsDemo` (`Sim/Core/GameRules.cs`); the demo also keeps its own frozen balance values
(`Balance.Demo*`), so demo changes only ship with a demo update. The trailer rig, the store-shot
harness and `unity-save.ps1` set `DemoBuild = false` before their session is made; the smoke test
plays the demo, or the full game with `-Edition full`.

**Running the full game.** Never edit `DemoBuild` in source. In the Editor, tick
**Legit Enough > Play Full Game in Editor** (`Assets/LegitEnough/Editor/FullGameToggle.cs`): it sets
the EditorPrefs switch `LegitEnough.PlayFullGameInEditor`, which `GameRoot.Awake` reads in the Editor
only (not in batch mode, never in a player), so the next Play starts the full game. Untick it to get
the demo back. The batch harnesses (trailer, store shots, smoke test) set `DemoBuild` themselves.

**Building the full game.** Never by editing `DemoBuild`: `Tools/Build/build-full.ps1` and
`build-full-mac.ps1` build it with the `LE_FULL` define into its own folders (`Builds/LegitEnough`,
`Builds/LegitEnoughMac`), and every build writes an `edition.json` marker that the build and upload
checks compare with the built game assembly. See "Build the full game" below.

The demo (about 15 minutes, McHunter Studio ident, then the title with a DEMO stamp):
- **Day 1, coached.** R.'s sticky notes and a pointer (`Game/Tutorial/TutorialCoach.cs`) walk
  through Samir's France passport: read the mail, open the sign, haggle once, the photo (handbook
  photo page, backdrop, glasses, zoom, shutter, crop, keep), the editor, print, the scripted
  jam (hit the printer), bind, check, hand over, take the cash, close early. R.'s closing note
  says tomorrow's tools are in the computer's SHOP. SKIP TUTORIAL or hints off (F1, Settings)
  hands over to the hint line (skipping on Day 1 skips Day 2's notes too).
- **Day 2, scripted** (`Sim/Content/DemoCast.cs`, `Sim/GameSession.Demo.cs`): Turkey is a gift,
  R.'s note, fixed news (France changes its photo rules, so the handbook is OUTDATED; an
  equipment sale), Samir's outcome, then four visitors, timed from when the sign flips (these
  times assume 09:00): Elif (Turkey, 09:05), Kenji (Japan, 09:45: the FULL GAME teaser), Viktor
  (an urgent France job, 10:20, due four hours later) and Anja (Germany, 11:30: only if you own
  the Germany section; buying it while she waits gets you the job). R. says close up when they're done.
- **Day 2, guided to the SHOP.** A short, skippable tour on the same sticky note (THE MAIL / THE
  SHOP / OPEN UP): computer, MESSAGES, R.'s "day two" note, SHOP, the France UPDATE ($80), then a
  quiet ring on Germany's BUY ($250) and the half-off gear ("Your call"), then flip the sign. It
  never blocks play and ends once the shop is open and up to date (or a visitor walks in). A
  visitor you can't serve yet (no section, or an outdated one) gets a one-off note: "Click the
  COMPUTER, then SHOP", following through to the right button. SHOP buttons are named
  `shop-update-<ID>`, `shop-buy-<ID>`, `shop-equip-<slot>`.
- **Another photo (demo and full game).** Not happy with a photo you kept? While the client is
  on the bench (or at the counter waiting for the booklet) and nothing's handed over, click the
  photo corner: "Another photo?" calls them back to the stool (`GameSession.CallBackForPhoto`,
  costs 10% patience; below 25% they refuse, except the tutorial's Samir; draws no game dice).
  Kept photos stay; the editor lists them newest first (NEWEST / IN USE) and you pick one. A
  booklet already bound stays on the desk: print again, hand over the new one (desk names
  `booklet-<order>` and `booklet-<order>-<doc>` for a reprint), shred the old copy.
- **Music** (`Game/Audio/Music.cs`, files in `Resources/LegitEnough/Music`): four original
  pieces in the trailer's instruments, made in code by `Tools/Music/compose.py` (see
  `Tools/Music/README.md`). Title/splash: `title_night` (80 s loop); the shop: `shop_day` (4 min
  loop); a rush job open (or someone waiting after closing): `shop_busy`, the same performance
  with more drive, picked up at the same point in the song; the demo end: `demo_end` (once).
  1.5 s crossfades, a 4 dB duck under speech, half volume under pause/settings. Settings has a
  MUSIC row (default 60%, PlayerPrefs `le.music`) under VOLUME: up/down picks the row, left/right
  sets it. `Editor/MusicImport.cs` imports the files as streamed Vorbis (q 0.6, not preloaded).
  Batch runs (smoke test, store shots, trailer) track the cue but play nothing.
- After the Day-2 report, **FINISH DEMO** opens the thank-you screen (stats, what the full
  game adds, WISHLIST ON STEAM, PLAY AGAIN, QUIT). There is no Day 3.
- Five countries play (France, Turkey, Germany, Italy, United States). United Kingdom, Japan,
  South Korea, UAE, Iran, visas and tier-3 equipment are shown locked with a FULL GAME stamp;
  clicking one says so.
- Dev keys (F5, F6, F9) only exist in the Editor and development builds.

**Demo 1.0 launch flip.** Every store line in the demo goes through `Game/Boot/StoreLinks.cs`.
`StoreLinks.FullGameOut` (a plain static, `false` today) turns WISHLIST ON STEAM into GET THE FULL
GAME (same width), " Wishlist us on Steam!" into " Get it on Steam!" on the FULL GAME nudges, and the
credits and demo-end lines into "out now". The demo build and its upload stay as they are until the
demo's 1.0 update; flip it in source on launch day. The smoke test proves both states in one run.

## The full game: NEW BUSINESS and R.'s book

**NEW BUSINESS** (`Game/Day/NewBusinessView.cs`) is the one card between the title and a new game:
- **R.'S NOTES**: WITH NOTES (`newbiz-tutorial`, the default) guides Day 1 exactly like the demo's
  coached day (same `TutorialCoach`, same Samir job, the scripted jam, the sign won't close before he
  comes); JUST OPEN UP (`newbiz-quick`) leaves only the hint line (F1).
- **THE BOOK**: STANDARD (`newbiz-standard`) or EASY (`newbiz-easy`: half the book, no eviction,
  rarer raids).
- OPEN THE SHOP (`newbiz-open`) calls `GameRoot.NewGame(seed, GameRules.FullCampaign(tutorial, easy))`;
  BACK or ESC returns to the title. The choices are remembered (PlayerPrefs `le.tutorial`,
  `le.easybook`; never in batch runs). With a save on disk the title asks about overwriting it first.
  Choosing WITH NOTES switches hints back on. R.'s guided Day 1 saves only at that night's report (its
  notes aren't saved), so a quit mid-way through Day 1 starts it again.
- The title's NEW BUSINESS is the only way into a campaign; the pause menu's NEW GAME goes back to the
  title. `GameRoot.NewGame(seed)` (no rules) still makes the plain sandbox, which the tests, bots,
  trailer, store shots and the session behind the title use.

**The campaign** (`Sim/GameSession.Campaign.cs`, `Sim/Core/CampaignBalance.cs`, text in
`Sim/Content/CampaignText.cs`, cast in `Sim/Content/CampaignCast.cs`):
- **R.'s book**: $19,400 for the shop, collected from the cash box every Sunday night for six weeks
  ($400, 1,000, 2,000, 3,500, 5,000, 7,500). Each week R. also asks for one thing (deliver 5 jobs,
  own 3 sections, 250 reputation, two pieces of decent gear, heat under 60 on Sunday night); meet it
  and he takes money off next Sunday. While the book runs, rent is a flat $110 (tier rent comes back
  in endless mode).
- **Losing**: short on two Sundays in a row, or three nights in the red from day 8, is EVICTED. Heat
  has teeth: from heat 40 some customers are Varga's people (generous, agreeable, slightly wrong);
  taking one on reveals them and asks for a "consultancy fee". Three nights above 90, or Varga's file
  coming due while the shop is still hot, brings a raid (half the cash seized, open orders gone, the
  shop closed for a day: SIT IT OUT). The second raid is SHUT DOWN. EASY never evicts and needs a
  third raid.
- **Story**: Samir's arc now branches when he's caught (his brother comes back alone), Marek the
  accountant (day 3, a choice with consequences) and Mira the singer (day 8, a rush job), Varga in
  person, and R.'s visit on day 40.
- **The ending**: the day-42 Sunday (or 49, after one extra week when the last payment falls short)
  opens THE KEYS (`EndingView`): R.'s letter and the shop in numbers. KEEP THE SHOP OPEN goes on in
  endless mode (LONG GAME milestones, tier rent, five red nights to eviction); BACK TO TITLE keeps the
  save on that night. EVICTED / SHUT DOWN open `GameOverView`; the save is marked over, so the title
  says how it ended and offers no CONTINUE.
- **Where it shows**: the morning card (WEEK n OF 6, the book line, R.'s request with its progress,
  the warnings, the red raid block), the night report (R.'s book on its own row under the profit, the
  goal on Sundays, the campaign's warnings, SUNDAY NIGHT / THE END), the computer's **R.'S BOOK** app
  (`Game/Computer/BookApp.cs`: the installments, PAY THIS WEEK NOW / PAY OFF THE BOOK, and the heat
  box: level, raids, nights above 90, Varga's file), the title's two CONTINUE lines ("DAY 17 · WEEK 3
  OF 6" / "$4,210 · BOOK $3,400 LEFT", kept in the save's `.meta`). Styles: `UI/Campaign.uss`.
- **Hint line**: days 1-3 show the routine line; later days only what needs doing (an outdated
  section, a missing section you can buy while they wait, TRUST ME / FIX IT, the jam, the visa
  license). It reads only what the player can see, so it never gives away one of Varga's people.

**Visas** (`Sim/GameSession.Visas.cs`, `Sim/Content/Visas.cs`, `Sim/Documents/VisaEvaluator.cs`;
presentation in `Game/Paper/VisaPageView.cs`, `HostPassportView.cs`, `UI/Visas.uss`): from reputation
100 some customers want a visa for a trip, not a passport. The VISA LICENSE ($1,200, computer SHOP)
adds a visa page to the France, Germany, United Kingdom, United States, Japan and UAE sections. A visa
job brings the customer's own passport (clipped to their sheet); in the editor pick VISA, the
DESTINATION's template, the class that matches the "Why" on their sheet and SINGLE / MULTIPLE entries,
copy the identity from their passport, print the sticker and AFFIX it into their passport. Visas pay
less than passports and carry half the heat. They're in the sandbox too, from reputation 100.

**Settings** (both editions): VOLUME, MUSIC and SFX, FULLSCREEN, HINTS, FAST WAIT (the clock runs
at 2x while nobody is in the shop; a ">> 2x" tag hangs by the wall clock), FRAME RATE, LARGER TEXT
(the small labels go up to 24px; on by default on a Steam Deck) and OPEN LOG FOLDER (Player.log).

**Logs** (PLAT 3.3): Player.log is at `%USERPROFILE%\AppData\LocalLow\McHunter Studio\Legit Enough\Player.log`
on Windows and `~/Library/Logs/McHunter Studio/Legit Enough/Player.log` on macOS (the previous run is
kept next to it as `Player-prev.log`). Each boot writes a line starting `LEGIT ENOUGH boot: edition=...`
and each quit a line starting `LEGIT ENOUGH session end:`. The settings card shows the path, which
includes the Windows user name: keep settings screenshots from a real machine out of store and press material.

**Steam Deck** (target: "Playable", not "Verified"; the store keeps saying mouse and keyboard and
claims no controller support). The game has no gamepad navigation; on a Deck it relies on:
- the official Steam Input layout (mouse emulation: trackpad/stick pointer, A/R2 click, B/Menu ESC, X handbook,
  Y shutter, View F1, D-pad arrows, bumpers scroll), entered in Steamworks from `Tools/Release/deck/STEAM_INPUT.md`;
- Steam's floating keyboard over the editor's text fields (`ShowFloatingGamepadTextInput`, through
  `Game/Boot/GamePlatform.cs` and `Platform/Steam/SteamPlatform.cs`); the overlay notification it causes never pauses;
- `SteamDeck=1` (set by Steam on a Deck): LARGER TEXT on by default, OPEN LOG FOLDER hidden (the path still shows);
- the Steam button / Quick Access Menu pausing the shift like alt-tab; FRAME RATE 30 to save battery;
- the 1920x1080 stage letterboxed to 1280x800. The visa test shoots the 1280x800 LARGER TEXT screens and the
  full smoke the campaign screens at 1280x800; nothing is checked on real Deck hardware yet (the developer's M8 pass, Proton).

## Build the demo

```
powershell -ExecutionPolicy Bypass -File Tools/Build/build-demo.ps1
```

Copies the project to a throwaway folder (default `%TEMP%\LegitEnoughBuild`, reused so later
builds skip the full import), runs batch-mode Unity there with
`Assets/LegitEnough/Editor/BuildDemo.cs` (`BuildPipeline.BuildPlayer`, Windows x64, Mono,
scene list given explicitly: `Assets/Scenes/SampleScene.unity`) and writes the player to
`Builds/LegitEnoughDemo/Legit Enough.exe` under the project root (outside Assets). The same
build is on the Editor menu: **Legit Enough > Build Demo (Windows x64)**. Player settings:
company McHunter Studio, product Legit Enough, bundle id `com.mchunterstudio.legitenough`,
version 0.9.3 (RC0), no Unity splash (the game shows its own studio ident). Options: `-Out <folder>`,
`-Work <folder>`, `-TimeoutMinutes <n>`. Keep `-Work` short (for example
`$env:LOCALAPPDATA\Temp\le_demo`): long paths hit Windows' 260-character limit during the import.
`Tools/Build/build-demo-mac.ps1` is the macOS twin (`Builds/LegitEnoughDemoMac/Legit Enough.app`,
needs Mac Build Support).
The exe's icon is the store icon: BuildDemo pulls every hand-drawn size (16-256 px) out of
`Steam/store/client_icon.ico`, imports them into the build copy as point-filtered, uncompressed
textures and sets them as the Standalone icons (each slot gets the matching or next larger size),
then puts the project's icon settings back. The script exits 4 without building when
`GameRoot.DemoBuild`'s demo default (`public static bool DemoBuild = true;`) is missing from
source or the icon file is missing. `Builds/LegitEnoughDemo` and `Builds/LegitEnoughDemoMac` hold
the files of the live demo (app 5493490): build test demos with `-Out` into a scratch folder, and
only rebuild those folders for a demo update. For the demo 1.0 update,
`build-edition.ps1 -Edition demo [-Platform macos]` builds the same demo but also raises the build
number and runs `verify-edition.ps1`.

## Build the full game

```
powershell -ExecutionPolicy Bypass -File Tools/Build/build-full.ps1 -Work $env:LOCALAPPDATA\Temp\le_full         # Windows x64
powershell -ExecutionPolicy Bypass -File Tools/Build/build-full-mac.ps1 -Work $env:LOCALAPPDATA\Temp\le_fullmac  # macOS (Universal, unsigned)
powershell -ExecutionPolicy Bypass -File Tools/Build/verify-edition.ps1 -Path Builds/LegitEnough -Expect full    # before any upload (and Builds/LegitEnoughMac)
```

Both are thin wrappers around `Tools/Build/build-edition.ps1 -Edition full|demo -Platform windows|macos`:

1. It checks the source (the `#if LE_FULL` block in `GameRoot.cs`), Unity and, for macOS, Mac
   Build Support (falling back to the portable editor at `%LOCALAPPDATA%\UnityPortable\6000.0.85f1`),
   the output folder and its marker, before anything is emptied or written. It refuses (exit 4) a
   full build into a folder named like a demo one, a demo build into `Builds/LegitEnough(Mac)`, a
   folder whose `edition.json` names the other edition, or a folder holding the other platform's player.
2. It raises the Standalone `buildNumber` in `ProjectSettings/ProjectSettings.asset` by one
   (`-BuildNumber <n>` sets it instead; use the same number for the Windows and Mac builds of one
   release). That number is `CFBundleVersion` on macOS. `bundleVersion` (now 0.9.3, RC0) is the version
   the title shows; set it to 1.0.0 for the release build only.
3. It copies the project to `-Work` (kept between runs, so only the first build imports everything)
   and runs `BuildDemo.cs` in batch mode with `LE_BUILD_EDITION=full`, which passes
   `extraScriptingDefines = { "LE_FULL" }` to `BuildPlayer`. Output: `Builds/LegitEnough/Legit Enough.exe`
   or `Builds/LegitEnoughMac/Legit Enough.app`. The same builds are on the Editor menu
   (**Legit Enough > Build Full Game (Windows x64 | macOS)**), without the build-number raise.
4. It runs `verify-edition.ps1` on the result. Exit codes: 0 built and verified, 1 build failed,
   3 timed out, 4 refused, 5 built but the edition check failed.

**The edition marker.** Every build (demo and full, menu or script) writes `edition.json` at the
root of its output folder, next to the exe or .app (LF, UTF-8, no BOM), and deletes any
`steam_appid.txt` there:

```
{ "edition": "full", "appId": 5394180, "platform": "windows", "version": "0.9.3", "buildNumber": 3, "unity": "6000.0.85f1", "builtAt": "..." }
```

The demo's says `"edition": "demo", "appId": 5493490`. Both editions build the same
`Legit Enough.exe` / `Legit Enough.app`, so the marker is what tells them apart.
`verify-edition.ps1 -Path <folder> [-Expect full|demo]` reads the built `LegitEnough.Game.dll` with
the editor's Cecil (the value `GameRoot.DemoBuild` starts with in that player: true = demo, false = full)
and compares it with the marker, the platform layout and, on macOS, `Info.plist` (bundle id, version,
`CFBundleVersion` = buildNumber). It fails on any `steam_appid.txt` in the folder. Upload tooling should
run it and refuse on a nonzero exit.

**macOS: sign and notarize on a Mac.** Copy the whole `Builds/LegitEnoughMac` folder (it holds
`edition.json`) with `Tools/Build/mac/notarize-mac.sh` and `LegitEnough.entitlements` to the Mac and run
`./notarize-mac.sh "LegitEnoughMac/Legit Enough.app" "Developer ID Application: <Name> (<TEAMID>)" legitenough-notary full`.
It writes `LegitEnoughMac-notarized.zip`. Back on Windows:
`powershell -ExecutionPolicy Bypass -File Tools/Build/mac/import-notarized.ps1 -Edition full -Zip <path>\LegitEnoughMac-notarized.zip`
checks the notarized app with `verify-edition.ps1` and puts it in `Builds/LegitEnoughMac` (the unsigned
build is kept as `Builds/LegitEnoughMac-unsigned`).

**Starting the full player.** Outside the Editor, a full player started without Steam asks Steam to
relaunch it (`SteamAPI.RestartAppIfNecessary` in `Platform/Steam/SteamBoot.cs`) and quits, so
double-clicking `Builds/LegitEnough/Legit Enough.exe` only works through Steam. For a local test
without Steam, put a temporary `steam_appid.txt` (`5394180`) next to the exe (delete it before any
upload; `verify-edition.ps1` refuses it). Steam reads that file from the *working directory*: a double-click
works, but from a shell start the exe from its own folder (`Start-Process ... -WorkingDirectory`), or it still
relaunches through Steam and starts the Steam client. With Steam not running the game starts offline,
`[Steam] Not available (...)` goes to the log and achievements stay in PlayerPrefs (`le.ach.full.*`).

**Release candidate RC0 (0.9.3 build 3).** The playtest build, made with one build number for every folder
(`TEMP`/`TMP` pointed at a private folder first, see "Tests"):

```
powershell -ExecutionPolicy Bypass -File Tools/Build/build-full.ps1 -Work $env:LOCALAPPDATA\Temp\le_rc0 -BuildNumber 3
powershell -ExecutionPolicy Bypass -File Tools/Build/build-full-mac.ps1 -Work $env:LOCALAPPDATA\Temp\le_rc0m -BuildNumber 3
powershell -ExecutionPolicy Bypass -File Tools/Build/build-edition.ps1 -Edition demo -Work $env:LOCALAPPDATA\Temp\le_rc0 -Out Builds/LegitEnoughDemo-next -BuildNumber 3
powershell -ExecutionPolicy Bypass -File Tools/Build/build-edition.ps1 -Edition demo -Platform macos -Work $env:LOCALAPPDATA\Temp\le_rc0m -Out Builds/LegitEnoughDemoMac-next -BuildNumber 3
```

Outputs: `Builds/LegitEnough`, `Builds/LegitEnoughMac` (unsigned), and the demo 1.0 update candidates
`Builds/LegitEnoughDemo-next` and `Builds/LegitEnoughDemoMac-next` (the live demo folders stay untouched; the
candidates still have `StoreLinks.FullGameOut = false`, so the launch-day demo needs the flip and one more build).
Each one passes `verify-edition.ps1`. What to play and how to report: `Tools/Release/PLAYTEST_RC0.md`.
For the 1.0 upload: `bundleVersion` 1.0.0, the next build number, the same four commands into the real
folders, then the Mac notarize run.

### Controls

| Action | How |
|---|---|
| Open / close the shop | Click the sign on the door |
| Reply to a customer | Click a reply card (click a speech bubble to skip a line) |
| Photograph | Click the camera / photo corner while the customer sits on the stool |
| Another photo | Click the photo corner while they wait on the bench (before handing over), confirm "Another photo?" |
| Pose the customer | Drag their **head** (9 directions + in-between frames); drag their **shoulders** to slide them on the stool |
| Frame the shot | Drag the background (pan) · mouse wheel (zoom) · buttons |
| Remove glasses / hat | Click them on the face, or use the SAY buttons |
| Shutter | SHUTTER button or **SPACE** (the cheap camera has shutter lag) |
| Make the document | Computer, then **OFFICIAL-ISH 98** |
| Bind | Click the printed page in the printer tray |
| Hand over | Drag the booklet from the desk onto the customer |
| Get paid | Click the cash on the counter |
| Handbook | **H** |
| Hints | **F1** |
| Back / pause | **ESC** |
| Dev (Editor / development builds only) | **F5** spawn a walk-in, **F6** +30 game minutes, **F9** customer lineup |

## Achievements

36 achievements (15 progress, 10 skill, 4 story, 7 secret; 8 of them hidden), 12 of them in the
demo. One catalog drives everything: `Sim/Achievements/AchievementCatalog.cs` (API names, names,
descriptions, in-game teasers for hidden ones, the 6 progress stats). The 12 demo ones come first.

- **Sim** (`Scripts/Sim/Achievements`): `AchievementTracker` watches a session read-only (three
  hooks in `GameSession.cs`: the `Achievements` property, `Emit`, the end of `Tick`) and queues
  unlock / stat signals. It never draws a random number or adds an event, so a session plays
  exactly the same with or without it (`Ach_FullModeUnchanged`, `Ach_DemoUnchanged`).
  `AchievementBook` turns signals into unlocks on an `IAchievementStore`: stats unlock progress
  achievements, the demo **banks** full-game event achievements it earns early ("earned for the
  full game"), and `Import` carries the demo's unlocked and banked ones into the full game.
- **Game** (`Scripts/Game/Achievements`): `AchievementService` (owned by `GameRoot`) picks the
  store per edition: demo → PlayerPrefs `le.ach.demo.*` (never Steam), full →
  `AchievementPlatform.SteamFactory` when a Steam backend is installed, else PlayerPrefs
  `le.ach.full.*`; batch mode → memory only, so the smoke test, trailer and store shots never
  read or write a player's achievements. The full game imports the demo's achievements once on
  first boot; that needs the demo and full builds to keep the same company and product name.
  `AchievementToasts` is the unlock banner (top centre over the shop, compact at the bottom over
  the computer, held under any other screen, quiet on the coached Day 1, hidden in batch mode
  unless `AchievementToasts.ShowInBatch`). `AchievementsView` is the ACHIEVEMENTS screen (title
  and pause menu); the demo-end screen says how many of the 12 you unlocked.
- **Art**: `Game/Pixel/AchievementArt.cs` draws the 32x32 badges (a perforated stamp per
  category, a 20x20 glyph each) and the 256x256 Steam icons.
- **Dev**: in the Editor and development builds **F8** earns the next achievement this edition
  can still earn and **Shift+F8** resets this edition; **Legit Enough > Achievements > Reset
  Local (Demo + Full)** clears the Editor's PlayerPrefs for both.
- **Steam**: `Scripts/Platform/Steam` (Steamworks.NET, its own assembly). `SteamBoot` registers
  `AchievementPlatform.SteamFactory` at load; Steam starts (`SteamAPI.InitEx`) the first time the full
  edition asks for its achievement backend, and `SteamAchievementBackend` unlocks and stores there. If
  Steam isn't running or the app isn't owned, the factory returns null (`[Steam] Not available` in the
  log) and the full game keeps achievements in PlayerPrefs. A full player started outside Steam
  relaunches through it (`RestartAppIfNecessary`). The demo and batch runs never touch Steam; the demo
  app gets no Steam achievements (Valve's recommendation for demos).

## Steam achievements export

```
powershell -ExecutionPolicy Bypass -File Steam/achievements/tool/compile-check.ps1             # seconds: compiles the exporter against Sim+Game
powershell -ExecutionPolicy Bypass -File Steam/achievements/tool/export.ps1 -Out <folder>      # batch Unity on a copy, a few minutes
```

`export.ps1` copies the project to `<folder>/project` (`-Copy <folder>` reuses an imported copy;
`-Unity <Unity.exe>` picks another editor), runs `Steam/achievements/tool/AchievementExport.cs`
in batch mode and checks what it wrote (72 PNGs at 256x256, 36 definition rows, 72 localization
rows, a 36-row paste table, LF and no BOM) before copying it into `Steam/achievements/`:

- `icons/<API>_ACHIEVED.png` and `_UNACHIEVED.png`: the badge at 8x on the panel colour,
  colour and grayscale, named the way Steam's bulk upload assigns them.
- `5394180-achievements-definitions.csv` and `5394180-achievements-localization.csv`: the Bulk
  Import/Export columns (spoiler flags, progress stats and ranges; English names and
  descriptions, real text for spoilers).
- `contact_sheet.png`: every badge achieved / locked / full game / in-game secret at 4x.
- `STEAM_ACHIEVEMENTS.md`: the paste table, the 6 stats to create by hand, the upload steps,
  what was checked in the Steamworks docs and what is still uncertain, and the long-run
  achievements to confirm before publishing.

Never edit the generated files: change the catalog or the art and export again.

## Architecture

```
Assets/LegitEnough/
  Scripts/Sim/    LegitEnough.Sim   pure C#, noEngineReferences: ALL the rules
  Scripts/Game/   LegitEnough.Game  Unity UI Toolkit presentation
    Pixel/        software pixel renderer: room, props, lights, fonts, logo, flags, icons
  Resources/LegitEnough/UI/      Main.uss (every UI style) + theme; DemoBoot/DemoLocks/DemoTutorial.uss (demo screens)
  Resources/LegitEnough/Fonts/   LegitPixel.ttf (body) + LegitStamp.ttf (headings)
  Scripts/Platform/Steam/  LegitEnough.Steam  Steamworks.NET: Steam start-up and achievements (full game)
  Editor/         LegitEnough.Editor  the player build script (editor only)
Tools/SimTests/   offline test runner + compile checks + batch-mode Unity smoke and save tests
Tools/Build/      player builds on a throwaway copy: build-demo(-mac).ps1, build-full(-mac).ps1,
                  build-edition.ps1, verify-edition.ps1; mac/ (notarize on a Mac), steam/ (uploads)
Tools/Music/      Python: composes, renders and checks the background music (.ogg into Resources)
Tools/ArtGen/     Node: the pixel fonts (fonts.js) and the visual-direction concept art (build.js)
Tools/RoomPreview/ room-preview.ps1: renders the shop art at each tier, day and night, on a throwaway copy
```

**The simulation never touches Unity.** `GameSession` is the whole game state. The
presentation calls `Tick(dt)` each frame, reads state to draw it, issues player commands
(`Choose`, `BeginPhotoSession`, `PrintDraft`, `BindPage`, `GiveDocument`, ...) and drains
`SimEvent`s for sounds and toasts. A redesign or a full art pass can replace `Scripts/Game`
without changing any rule.

**The art is drawn in code, as pixel art.** `PixelBuffer` is a software canvas and
`PixelPainter` a hard-edged stand-in for Painter2D; results are shown through point-filtered
textures (`PixelImage`) at 4x on the 1920x1080 stage.
- `RoomArt` draws the shop at 480x270, laid out on the same spots as `RoomLayout`. Equipment
  tiers swap the physical objects (CRT → monitors, taped inkjet → laser, bedsheet → studio) and
  the overall kit level dresses the room (stains and plastic chairs on Day 1, a plant and a
  leather bench later). The counter is seen from the desk side, stocked (paper, card drawers,
  pigeonholes, the safe), and the desk has a cutting mat where the sheets and booklets go.
- `ShopRenderer` bakes the room behind the customers and the counter/desk in front of them, and
  animates small layers on top (rain in the window, the door and bell, the clock, the screen,
  the printer, the cash LCD). One banded `LightMap` lights everything, people included; it
  follows the clock (cool morning, warm evening, dark night), the day's weather (`ShopMood`,
  presentation only) and power cuts.
- `FigurePainter` keeps the old vector geometry (so photo scoring still matches what you see)
  but rasterizes it as pixels; heads under 24 art pixels use hand-placed pixel features.
  `PortraitView`'s resolution follows the camera: the cheap camera gives chunkier pixels.
- UI is UI Toolkit styled by `Main.uss` with the two pixel fonts. Font sizes in multiples of 12
  keep the pixels even. `Tools/ArtGen/fonts.js` regenerates the TTFs and `PixelGlyphs.cs`.

## What's in (systems)

| Doc § | System | Where |
|---|---|---|
| 3, 4 | Customer visit loop: door, counter, stool, bench, door, with patience and queueing | `GameSession.Visits.cs`, `Visit.cs` |
| 7, 9 | Modular, seeded, persistent customers; 14 traits; 6 hidden stats | `CustomerGenerator.cs`, `Personality.cs` |
| 8 | Recurring story: Samir (Day 1, France), and if it works, his brother ~20 days later | `StoryCast.cs` |
| 10 | 12 motivations, personality-driven dialogue | `Lines.cs` |
| 11-14 | 10 real countries with fictional rules, tier unlocks, handbook purchases | `Countries.cs`, `Handbook.cs` |
| 15-23 | Photography: 9 poses + transition frames, blinking, expressions + relapse, personality drift, accessories (incl. the backup-glasses joke), backdrops, zoom/pan, shutter lag, crop, review | `Photo/*` |
| 24-27 | Document editor: template, category, cover, pages, fields, dates, number, photo; print (jams, slow printer), bind, inspect, shred | `Documents/*`, `ComputerView.cs` |
| 28 | Hidden quality: photo / information / formatting with soft penalties and hard multipliers | `PhotoEvaluator.cs`, `DocumentEvaluator.cs`, `Quality.cs` |
| 29 | Negotiation with hidden reservation price and "final offer" | `Negotiation.cs`, `Pricing` |
| 30-32 | Orders, deadlines, urgent jobs, pickups / come-back-tomorrow, multiple open orders | `Order.cs`, `CustomerDirector.cs` |
| 33-37 | Money ledger, rent, supplies; reputation tiers; heat levels; per-country risk; "stop taking X jobs" toggle | `Ledger.cs`, `Standing.cs` |
| 38-40 | Inbox, delayed outcomes (days later, sometimes never), client database with statuses | `Inbox.cs`, `Outcomes.cs`, `ClientDatabase.cs` |
| 41, 43 | News: risk spikes, demand surges, traffic, rule changes that leave your handbook out of date, power cuts, internet outages, broken printer, sales | `News.cs`, `GameSession.World.cs` |
| 42 | Equipment tiers (camera, printer, computer, photo station) with real mechanical effects | `Equipment.cs` |
| 44 | Day structure: morning card, open/close sign, closing time, end-of-day ledger | `GameSession.cs`, `DayViews.cs` |

| - | R.'s book: six weekly payments, R.'s requests, eviction, Varga's people, raids, THE KEYS ending, endless mode; three more story arcs | `GameSession.Campaign.cs`, `CampaignViews.cs`, `BookApp.cs` |
| - | Visas: the license, visa requests, the sticker editor and affixing into the customer's passport | `GameSession.Visas.cs`, `VisaEvaluator.cs`, `VisaPageView.cs` |
| - | NEW BUSINESS: R.'s guided first day (or none) and the STANDARD / EASY book | `NewBusinessView.cs`, `TutorialCoach.cs` |

## Save and load (full game)

One campaign slot under `Application.persistentDataPath/Saves`: `slot1.sav` (the whole campaign,
JSON) and `slot1.meta` (the summary the title shows: day, cash, reputation, game version, real time).
Windows: `%USERPROFILE%\AppData\LocalLow\McHunter Studio\Legit Enough\Saves`; macOS:
`~/Library/Application Support/McHunter Studio/Legit Enough/Saves` (Steam Auto-Cloud: `*.sav`, `*.meta`).

- **Sim** (`Sim/Save`): `SaveCodec` writes and reads the text (a small hand-written JSON writer and
  parser, `SaveJson.cs`; the Sim has no engine references and JsonUtility can't do dictionaries).
  A save is a complete snapshot: the private RNG state, clock and phase, ledger, standing,
  countries (rules changed by the news and stale handbooks included), equipment, printer queue and
  jam, orders and their drafts, booklets, photos (subject and camera state, never pixels), mail
  (delivered and scheduled), client records, news and world effects, the director's schedule, the
  story queue, pending outcomes, day statistics, id counters and the achievement tracker's memory.
  Generated customers are a function of (id, world seed), so only their ids are saved. Enums are
  stored by name. `SaveCodec.Version` (now 2: the campaign and visa fields) goes up when the layout changes; a newer save is
  refused with a message, older ones read with defaults. Country economy (prices, unlocks, risk)
  follows the current content on load, so balance patches reach old saves; the rules are the saved ones.
- **When**: whenever nobody is in the shop and nobody is on the photo stool (`GameSession.CanSave`).
  Visits hold callbacks and a live sitting, so they never span a save. The game autosaves as the
  night report opens, as the morning card opens, and on quit when the shop is empty; SAVE & QUIT on
  the pause menu saves that moment (with customers inside, the last autosave stands and it says so).
  The demo never saves; batch runs never touch a player's saves.
- **Game** (`Game/Save/SaveSystem.cs`): atomic writes (`.tmp`, then `File.Replace`, the old file
  becomes `.bak`), a read-back check on every save, and a load that falls back to the `.bak` with a
  message. The title shows CONTINUE (and what's saved) when a save exists; NEW BUSINESS then asks
  before overwriting. Every save logs `LEGIT ENOUGH: saved Day N, ... to <path>` in Player.log.
- **Steam Cloud** (Auto-Cloud, once saves ship): root `WinAppDataLocalLow`, path
  `McHunter Studio/Legit Enough/Saves`, patterns `*.sav` and `*.meta` (the `.bak` and `.tmp` files stay
  local); the macOS root override follows the path a Mac Player.log prints. Never a root `*` (that
  would sync Player.log).
- **Editor**: "Play Full Game in Editor" uses the same Saves folder as an installed game, so Editor
  sessions overwrite your local `slot1`.

## Tuning

Every economy, timing and scoring number is in `Sim/Core/Balance.cs`; R.'s book, raids and Varga's
people are in `Sim/Core/CampaignBalance.cs` (tuned by the campaign sweep, see below). Country rules live in
`Sim/Content/Countries.cs`, equipment in `Equipment.cs`, dialogue in `Lines.cs` and
`MessageTemplates.cs`.

## Tests

```
powershell -ExecutionPolicy Bypass -File Tools/SimTests/run.ps1            # 78 sim tests: the full game (a 20-day bot, 90-day runs, the campaign, visas, save/load) and the demo (Demo_*)
powershell -ExecutionPolicy Bypass -File Tools/SimTests/compile-game.ps1   # compile-check Sim+Game offline, then SmokeTest, StoreShots, RoomPreview and the Editor scripts
powershell -ExecutionPolicy Bypass -File Tools/SimTests/unity-smoke.ps1 -Out <folder>   # batch Unity on a copy: plays the whole demo, saves screenshots
powershell -ExecutionPolicy Bypass -File Tools/SimTests/unity-smoke.ps1 -Out <folder> -Edition full   # the same for the FULL game: NEW BUSINESS, guided Day 1, saves, the campaign to THE KEYS, EVICTED
powershell -ExecutionPolicy Bypass -File Tools/SimTests/unity-visa.ps1 -Out <short folder>  # batch Unity on a copy: the visa license, a visa job to the affixed sticker, the new settings rows, LARGER TEXT at 1280x800
powershell -ExecutionPolicy Bypass -File Tools/SimTests/unity-save.ps1 -Out <short folder>  # batch Unity on a copy: the full game's save/load, CONTINUE, SAVE & QUIT, .bak fallback
```

All of them use Unity's bundled compiler and runtime. Nothing else needs installing. They write to
fixed folders under `%TEMP%`; when two runs (or two sessions) could overlap, point `TEMP` and `TMP`
at a private folder first. Keep the `-Out` folders of the batch-Unity runs short
(`$env:LOCALAPPDATA\Temp\le_smoke`).
`LongRun_NinetyDayCampaigns` plays 3 seeds x 2 bot styles (careful, mid) for 90 days of the full game
(about 3 s, in parallel) and checks the balance bands: no pickup bound in time counted late,
reputation, heat, jobs per day, cash and debt bands on days 40 and 90, every section and the full kit
by day 90, and the story (Samir always writes back; Youssef succeeds when his passport is good).
The balance harness behind it, with charts, is in `Tools/Release/audit/balance`.
`Campaign_Sweep` runs a quick 2-seed check by default; with `LE_SWEEP=1` it plays 8 seeds x 7 bot
styles of the campaign to day 60, checks the CAMP 11.2 targets and writes
`Tools/Release/audit/campaign/sweep.txt` and `sweep.csv`.
`Save_*` in run.ps1 prove deterministic resume: a bot campaign saved at night, in the morning and
in a quiet moment of the open day, loaded into a fresh session and played on in both, must match
field for field (a reflection digest of the whole session, private fields included, so a field the
save forgets fails the test) and draw the same random numbers. `unity-save.ps1` writes to the real
Saves folder under a slot of its own (`harness-<pid>`), deleted at the end.

The smoke test (`Tools/SimTests/UnitySmoke/SmokeTest.cs`, about 10 minutes) plays the DEMO
through public APIs and the named UI elements (buttons get a submit event, shop hit areas a
click): title, credits, settings, the studio splash (opened by hand; batch mode skips it), the
coached Day 1 with Samir (the sign refuses to close before he comes, haggle, photo, editor with
the locked templates and VISA, print, the scripted jam, bind, hand over, cash, close early), the
Day-2 card (Samir's verdict follows his passport's quality), R.'s Day-2 tour (the note's ring
and arrow checked on the computer, MESSAGES, his note, SHOP, the France UPDATE, the arrow-less
ring on Germany's BUY, the sign) and mail, Border Watch (FULL GAME
flags; Turkey switched off) and SHOP (50% sale, tier 3, locked handbooks, visa license), the
France update, the handbook's FULL GAME pages, VISAS tab and unowned sections, pause and
settings, then the Day-2 visitors with their times checked against the opening: Elif turned
away until Turkey is taken again, then her job with a voluntary retake (booklet bound, photo
corner, "Another photo?", the new photo picked in the editor, reprint, the new booklet handed
over, the old one shredded; pictures of that pass end in `_again`), Kenji's Japan teaser, Viktor's rush job (due four hours
after he walks in; shot on the old light-gray background first, so FIX IT sends him back to the
stool for a white one), the focus-loss pause, Anja turned away until Germany is bought while
she waits (R.'s note points at the computer, SHOP, then Germany's BUY), then the Day-2 report,
FINISH DEMO and the demo-end epilogue. Music: the four files are checked to import as streamed
Vorbis and load at the right length, the settings MUSIC row is pressed, and the cue MusicPlayer
picks is logged (`music:`) and checked: title, shop, busy during Viktor's job, shop again, the
demo end, title after PLAY AGAIN. While one job runs,
the next visitor due is moved back a little so the script can do one job at a time (logged as
`hold:`). At six points (the title, the Day-1 shop with R.'s note, a toast over Border Watch,
the computer SHOP with R.'s note, the open Day-2 shop with its hint line and a toast, the demo end) the game is held still and the same moment is
rendered again at 3440x1440 and 1280x800 (the panel takes the render texture's size as the
screen size), then 1920x1080 comes back: the whole stage must sit inside the panel, centred,
with bars of rgb(6, 5, 4) on one pair of sides only; R.'s note, the toasts and the hint line
must be inside the stage; a known button is clicked at its on-screen spot and a bar must hit
nothing (`aspect` lines in the log, pictures `NNN_name_3440x1440.png` / `_1280x800.png`). On the
Day-2 SHOP screens R.'s note must cover no visible, enabled button (`coach vs buttons` lines).
Achievements (memory store, banners switched on): ACHIEVEMENTS from the title ("DEMO 0 / 12",
12 demo cells and 24 FULL GAME ones, the secrets "???" with their teaser, WISHLIST on a FULL GAME
cell, BACK), then every banner is logged when it first shows (`achievement banner:`) and must
never show over any screen but the shop and the computer. FIRST_PHOTO waits for the camera to
close, then shows quiet and clear of R.'s note (`ach_toast_tutorial`); PERCUSSIVE_MAINTENANCE
after the scripted jam; FIRST_JOB (and QUALITY_90 when Samir's passport scores 90+) after his
cash; SAMIR_MADE_IT waits under the Day-2 card (`ach_toast_samir`); READ_THE_PAPER and RUSH_JOB
from Viktor's redo; then the photo station upgrade is bought on sale ($350) and FIRST_UPGRADE
shows compact over the computer, clear of the bezel (`ach_toast_computer`); JUST_IN_TIME from
Anja; the pause menu's ACHIEVEMENTS count matches the book (`achievements_pause`); and the demo
end says "You unlocked N of 12 demo achievements." with the same N.
Screenshots are numbered in
script order in `<folder>/shots`, with `log.txt` and `errors.txt`. Any error-level log, failed
check or timeout fails the run (exit 1, or 3 for a Unity timeout).

The demo run also proves the launch flip in one step: `StoreLinks.FullGameOut = true`, a fresh
title must say GET THE FULL GAME and a locked nudge must end with " Get it on Steam!", then it goes
back (no picture, so the demo's numbered screenshots don't move).

`-Edition full` (`LE_SMOKE_EDITION=full`, about 6 minutes) plays the FULL game the way the `LE_FULL`
player does (`DemoBuild = false`) and saves into `<folder>/shots/saves` (slot `smoke`; never the
player's Saves folder): the full title with no save (no CONTINUE or WISHLIST, the real version,
credits with the Steamworks.NET line, LICENSES), ACHIEVEMENTS (all 36, no FULL GAME locks), the NEW
BUSINESS card (defaults, EASY and JUST OPEN UP texts, BACK, then WITH NOTES + STANDARD and OPEN THE
SHOP), the Day-1 card (WEEK 1 OF 6, R.'s coached note first, the book line, R.'s request; no morning
save on a guided day), Day 1 with Samir's France job driven by R.'s notes through the demo's coached
job steps (camera, crop, editor, print, the jam, bind, hand over, cash), closing early, the night
autosave with the campaign's two `.meta` lines, then a quit: play mode ends (`OnApplicationQuit`
runs) and starts again like a relaunch. The fresh title shows CONTINUE and "DAY 1 · WEEK 1 OF 6" /
"$... · BOOK $... LEFT"; CONTINUE opens the Day-1 report with the same day, cash, reputation, heat and
orders and the same save text; NEXT DAY autosaves Day 2's morning; the pause menu has SAVE & QUIT and
the save line. Then the campaign (`DebugCampaignSkipTo` closes the days in between with no customers,
`DebugGrant` keeps the cash box able to pay): the day-7 card (due TONIGHT) and the Sunday report (R.'s
collection on its own row, the goal line, the Sunday autosave), week 2's card, R.'S BOOK on the
computer and PAY THIS WEEK NOW, one of Varga's people (`DebugForceUndercover`: no order on accept, the
reveal, PAY: the fee as a fine, heat -10), a raid (`DebugSetHeatNights(3)` and heat 95: the van
warning on the report, the red raid block, the shop won't open, SIT IT OUT), a skip to day 42, the last
payment and SUNDAY NIGHT, THE KEYS (letter and summary inside the screen) and KEEP THE SHOP OPEN (THE
SHOP IS YOURS, LONG GAME), and a second campaign started broke that ends EVICTED (THE END, the
game-over screen, the title without CONTINUE saying how it ended, NEW BUSINESS straight to the card).
The NEW BUSINESS card, the campaign morning cards, R.'S BOOK, the raid morning, THE KEYS and EVICTED
get aspect passes (3440x1440, 1280x800). A save warning (failed, not round-tripping, unreadable) fails
the run.

`unity-visa.ps1` (`Tools/SimTests/UnityVisa/VisaSmoke.cs`) plays a full-edition sandbox: reputation
and cash granted, the VISA LICENSE bought, a forced visa walk-in made in the editor (VISA, class,
entries, the fields), the sticker printed and affixed, handed over and paid, the passport with its
sticker, the handbook's VISAS pages, the settings card's new rows, and the LARGER TEXT shots at
1280x800. It also compiles the Steam assembly through the batch import.

## Fonts and concept art

```
node Tools/ArtGen/fonts.js   # rebuilds LegitPixel.ttf, LegitStamp.ttf and Scripts/Game/Pixel/PixelGlyphs.cs
node Tools/ArtGen/build.js   # renders the visual-direction concept images into Tools/ArtGen/out
```

Plain Node, no packages. `fonts.js` holds the glyph tables for both pixel fonts (5x7 body with
lowercase, descenders and Latin-1 accents; bold 8px capitals) and writes them as TrueType
outlines, one square per pixel, plus the same tables as C# for text painted into the room art.

`build.js` draws the concept art from code at native size (shop 400x225, customers 36x72, photo
portraits 80x80) and saves it pre-scaled with nearest-neighbour; the scale is in the file name
(`shop-night-x4.png`). `scene.js` draws the shop (tier 1 = Day 1, tier 3 = Day 100) and its
lights, `people.js` the customers and portraits, `cast.js` names the cast, `assets.js` draws
product art, icons, flags and the logo, and `lib.js` is the pixel buffer, 3x5 font, dithered
lighting and PNG writer. `out/` sits outside `Assets/`, so Unity imports nothing from it.
