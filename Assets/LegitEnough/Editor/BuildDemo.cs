using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace LegitEnough.EditorTools
{
    /// <summary>
    /// The player build of either edition: Windows x64 (default) or macOS (Universal: Apple silicon + Intel),
    /// the one scene (GameBootstrap builds everything else at runtime).
    ///   DEMO (the default; app 5493490): the scripts compile as they are, so GameRoot.DemoBuild is true. It refuses
    ///     when GameRoot.DemoBuild is false in source or the project's own Standalone defines hold LE_FULL.
    ///   FULL (app 5394180): the player scripts get the LE_FULL define (BuildPlayerOptions.extraScriptingDefines),
    ///     which makes GameRoot.DemoBuild false in the player only. The Editor, the demo build and every harness
    ///     keep compiling without it.
    /// Next to the exe (or next to the .app, never inside it) it writes edition.json, the marker the upload
    /// tooling checks so a build can't land on the other edition's app:
    ///   {"edition":"full"|"demo","appId":5394180|5493490,"platform":"windows"|"macos","version":"...","buildNumber":N,"unity":"...","builtAt":"UTC"}
    /// It never puts steam_appid.txt into the output (one found there is deleted).
    /// The exe gets the store's app icon: the hand-drawn sizes in Steam/store/client_icon.ico are
    /// imported for the build (point filtered, uncompressed) and set as the Standalone icons, then
    /// the project's own icon settings are put back.
    /// Batch use (Tools/Build/build-demo.ps1, build-full.ps1 and build-full-mac.ps1 run it on a throwaway copy):
    ///   Unity -batchmode -projectPath COPY -executeMethod LegitEnough.EditorTools.BuildDemo.Run
    /// LE_BUILD_EDITION=full builds the full game; anything else, the demo.
    /// The output path comes from LE_BUILD_OUT (the .exe path, or the .app path for macOS); without it,
    /// Builds/LegitEnoughDemo, Builds/LegitEnoughDemoMac, Builds/LegitEnough or Builds/LegitEnoughMac under the project.
    /// A full build refuses an output folder with "Demo" in its name, a demo build refuses Builds/LegitEnough(Mac),
    /// and either refuses a folder whose edition.json names the other edition.
    /// LE_BUILD_TARGET=mac builds the macOS player; anything else, Windows (the path must end in .app / .exe to match).
    /// The icon file comes from LE_BUILD_ICON; without it, Steam/store/client_icon.ico under the project.
    /// Also on the menu: Legit Enough / Build Demo (Windows x64 | macOS) and Build Full Game (Windows x64 | macOS).
    /// </summary>
    public static class BuildDemo
    {
        public enum Edition { Demo, Full }

        // Listed explicitly: the build never depends on what EditorBuildSettings happens to hold.
        static readonly string[] Scenes = { "Assets/Scenes/SampleScene.unity" };
        const string ExeName = "Legit Enough.exe";
        const string AppName = "Legit Enough.app";
        /// <summary>The bundle id (ProjectSettings holds it too; set again here so an older settings file can't change it).</summary>
        const string MacBundleId = "com.mchunterstudio.legitenough";
        /// <summary>Where the icon sizes are imported for the build (removed again afterwards).</summary>
        const string IconDir = "Assets/LegitEnoughBuildIcons";
        /// <summary>The scripting define that makes GameRoot.DemoBuild false (GameRoot.cs).</summary>
        public const string FullDefine = "LE_FULL";
        public const uint FullAppId = 5394180;
        public const uint DemoAppId = 5493490;
        /// <summary>The edition marker's file name, at the root of each platform's output folder.</summary>
        public const string MarkerName = "edition.json";

        [MenuItem("Legit Enough/Build Demo (Windows x64)")]
        static void BuildFromMenu() => BuildFromMenu(false, Edition.Demo);

        [MenuItem("Legit Enough/Build Demo (macOS)")]
        static void BuildMacFromMenu() => BuildFromMenu(true, Edition.Demo);

        [MenuItem("Legit Enough/Build Full Game (Windows x64)")]
        static void BuildFullFromMenu() => BuildFromMenu(false, Edition.Full);

        [MenuItem("Legit Enough/Build Full Game (macOS)")]
        static void BuildFullMacFromMenu() => BuildFromMenu(true, Edition.Full);

        static void BuildFromMenu(bool mac, Edition edition)
        {
            string text;
            try
            {
                text = Summary(Build(DefaultPath(mac, edition), mac, edition));
            }
            catch (Exception e)
            {
                text = "Not built: " + e.Message;
                Debug.LogError("LEGIT ENOUGH BUILD: " + e);
            }
            EditorUtility.DisplayDialog(edition == Edition.Full ? "Build Full Game" : "Build Demo", text, "OK");
        }

        /// <summary>Batch entry point: builds, logs a summary line and exits (0 = built).</summary>
        public static void Run()
        {
            int code = 1;
            try
            {
                bool mac = string.Equals(Environment.GetEnvironmentVariable("LE_BUILD_TARGET"), "mac", StringComparison.OrdinalIgnoreCase);
                var edition = string.Equals(Environment.GetEnvironmentVariable("LE_BUILD_EDITION"), "full", StringComparison.OrdinalIgnoreCase)
                    ? Edition.Full : Edition.Demo;
                string path = Environment.GetEnvironmentVariable("LE_BUILD_OUT");
                if (string.IsNullOrEmpty(path)) path = DefaultPath(mac, edition);
                var report = Build(path, mac, edition);
                Debug.Log("LEGIT ENOUGH BUILD: " + Summary(report));
                if (report.summary.result == BuildResult.Succeeded) code = 0;
            }
            catch (Exception e)
            {
                Debug.LogError("LEGIT ENOUGH BUILD: refused or failed: " + e.Message + "\n" + e);
            }
            EditorApplication.Exit(code);
        }

        static string ProjectRoot => Path.GetDirectoryName(Application.dataPath) ?? ".";

        static string DefaultPath(bool mac, Edition edition)
        {
            string folder = (edition == Edition.Full ? "LegitEnough" : "LegitEnoughDemo") + (mac ? "Mac" : "");
            return Path.Combine(ProjectRoot, "Builds", folder, mac ? AppName : ExeName);
        }

        static string EditionName(Edition e) => e == Edition.Full ? "full" : "demo";

        /// <summary>
        /// Anything that would put one edition where the other belongs is refused before Unity builds:
        /// the wrong define state, a path that doesn't match the platform, a folder named for (or marked as) the other edition.
        /// </summary>
        static void CheckEdition(string exePath, bool mac, Edition edition)
        {
            if (mac != exePath.EndsWith(".app", StringComparison.OrdinalIgnoreCase))
                throw new BuildFailedException($"The output path doesn't match the platform ({(mac ? "macOS needs a .app path" : "Windows needs an .exe path")}): {exePath}");
            string projectDefines = PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Standalone) ?? "";
            bool definedInProject = Array.Exists(projectDefines.Split(';', ','), d => d.Trim() == FullDefine);
            string dir = Path.GetDirectoryName(Path.GetFullPath(exePath)) ?? ".";
            string folder = Path.GetFileName(dir);
            if (edition == Edition.Demo)
            {
                // A DemoBuild left false in source, or LE_FULL in the project's own defines, would ship the
                // full game under the demo's name, so stop here instead.
                if (!LegitEnough.Game.GameRoot.DemoBuild)
                    throw new BuildFailedException(
                        "GameRoot.DemoBuild is false in source (Assets/LegitEnough/Scripts/Game/Boot/GameRoot.cs). " +
                        "Set it back to true: the full game comes only from the LE_FULL define (Tools/Build/build-full.ps1). " +
                        "To play the full game, use Legit Enough > Play Full Game in Editor instead.");
                if (definedInProject)
                    throw new BuildFailedException($"The project's Standalone scripting defines hold {FullDefine} ({projectDefines}): a demo build would be the full game. Remove it in Player Settings.");
                if (string.Equals(folder, "LegitEnough", StringComparison.OrdinalIgnoreCase) || string.Equals(folder, "LegitEnoughMac", StringComparison.OrdinalIgnoreCase))
                    throw new BuildFailedException($"Refusing to build the DEMO into the full game's folder {dir}.");
            }
            else if (folder.IndexOf("Demo", StringComparison.OrdinalIgnoreCase) >= 0)
                throw new BuildFailedException($"Refusing to build the FULL game into a demo folder ({dir}).");

            string marker = Path.Combine(dir, MarkerName);
            if (File.Exists(marker))
            {
                var m = Regex.Match(File.ReadAllText(marker), "\"edition\"\\s*:\\s*\"(\\w+)\"");
                if (m.Success && m.Groups[1].Value != EditionName(edition))
                    throw new BuildFailedException($"{marker} says this folder holds the {m.Groups[1].Value} edition; not building the {EditionName(edition)} edition over it.");
            }
        }

        /// <summary>Writes the edition marker next to the exe / .app (LF, UTF-8 without BOM) and returns its path.</summary>
        static string WriteMarker(string exePath, bool mac, Edition edition)
        {
            string dir = Path.GetDirectoryName(Path.GetFullPath(exePath)) ?? ".";
            string json = "{\n" +
                $"  \"edition\": \"{EditionName(edition)}\",\n" +
                $"  \"appId\": {(edition == Edition.Full ? FullAppId : DemoAppId)},\n" +
                $"  \"platform\": \"{(mac ? "macos" : "windows")}\",\n" +
                $"  \"version\": \"{PlayerSettings.bundleVersion}\",\n" +
                $"  \"buildNumber\": {BuildNumber()},\n" +
                $"  \"unity\": \"{Application.unityVersion}\",\n" +
                $"  \"builtAt\": \"{DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture)}\"\n" +
                "}\n";
            string path = Path.Combine(dir, MarkerName);
            File.WriteAllText(path, json, new UTF8Encoding(false));
            // Never in an output: next to the exe it makes the player skip Steam's launch check.
            string appIdFile = Path.Combine(dir, "steam_appid.txt");
            if (File.Exists(appIdFile)) File.Delete(appIdFile);
            return path;
        }

        /// <summary>ProjectSettings' Standalone build number (CFBundleVersion on macOS); the build scripts raise it per build.</summary>
        static int BuildNumber() =>
            int.TryParse(PlayerSettings.macOS.buildNumber, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? n : 0;

        static BuildReport Build(string exePath, bool mac, Edition edition)
        {
            CheckEdition(exePath, mac, edition);

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(exePath)) ?? ".");
            foreach (var scene in Scenes)
                if (!File.Exists(scene)) throw new FileNotFoundException("Build scene missing: " + scene);
            var target = mac ? BuildTarget.StandaloneOSX : BuildTarget.StandaloneWindows64;
            if (mac && !BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, target))
                throw new BuildFailedException("macOS Build Support (Mono) isn't installed for this Unity version (Unity Hub > Installs > Add modules).");
            if (EditorUserBuildSettings.activeBuildTarget != target)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, target);
            if (mac) SetMacUniversal();

            var keepIcons = StandaloneIcons.Get();
            var keepDefault = PlayerSettings.GetIcons(NamedBuildTarget.Unknown, IconKind.Any);
            var keepBundleId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Standalone);
            try
            {
                SetAppIcons(ImportIcons());
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, MacBundleId);
                var options = new BuildPlayerOptions
                {
                    scenes = Scenes,
                    locationPathName = exePath,
                    target = target,
                    targetGroup = BuildTargetGroup.Standalone,
                    options = BuildOptions.None,
                    // Only the player's scripts see LE_FULL; the Editor's own compile (and so this class) never does.
                    extraScriptingDefines = edition == Edition.Full ? new[] { FullDefine } : new string[0],
                };
                Debug.Log($"LEGIT ENOUGH BUILD: {PlayerSettings.productName} {PlayerSettings.bundleVersion} build {BuildNumber()} " +
                          $"({PlayerSettings.companyName}), {EditionName(edition)}, {target} -> {exePath}");
                var report = BuildPipeline.BuildPlayer(options);
                if (report.summary.result == BuildResult.Succeeded)
                    Debug.Log("LEGIT ENOUGH BUILD: edition marker " + WriteMarker(exePath, mac, edition));
                return report;
            }
            finally
            {
                // The icons and bundle id belong to this build only: the project's settings and Assets stay as they were.
                if (keepIcons != null) StandaloneIcons.Set(keepIcons);
                PlayerSettings.SetIcons(NamedBuildTarget.Unknown, keepDefault, IconKind.Any);
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, keepBundleId);
                if (AssetDatabase.IsValidFolder(IconDir)) AssetDatabase.DeleteAsset(IconDir);
            }
        }

        /// <summary>
        /// One app for both kinds of Mac (Apple silicon and Intel). The setting lives in
        /// UnityEditor.OSXStandalone.UserBuildSettings, which only exists when the macOS module is
        /// installed, so it's reached by reflection and this file still compiles without it.
        /// </summary>
        static void SetMacUniversal()
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                var type = asm.GetType("UnityEditor.OSXStandalone.UserBuildSettings");
                var prop = type?.GetProperty("architecture", BindingFlags.Static | BindingFlags.Public);
                if (prop == null) continue;
                prop.SetValue(null, Enum.Parse(prop.PropertyType, "x64ARM64"));
                Debug.Log("LEGIT ENOUGH BUILD: macOS architecture " + prop.GetValue(null));
                return;
            }
            Debug.LogWarning("LEGIT ENOUGH BUILD: couldn't set the macOS architecture; Unity's default is used.");
        }

        // ------------------------------------------------------------------ app icon

        /// <summary>
        /// Pulls every size out of the store's .ico (each entry is a PNG) into IconDir and imports
        /// them as pixel art. Returns the textures by pixel size.
        /// </summary>
        static SortedDictionary<int, Texture2D> ImportIcons()
        {
            string ico = Environment.GetEnvironmentVariable("LE_BUILD_ICON");
            if (string.IsNullOrEmpty(ico)) ico = Path.Combine(ProjectRoot, "Steam", "store", "client_icon.ico");
            if (!File.Exists(ico)) throw new FileNotFoundException("App icon missing (set LE_BUILD_ICON): " + ico);

            byte[] b = File.ReadAllBytes(ico);
            int count = b.Length >= 6 ? BitConverter.ToUInt16(b, 4) : 0;
            if (b.Length < 6 || BitConverter.ToUInt16(b, 2) != 1 || count == 0) throw new InvalidDataException("Not an .ico file: " + ico);
            if (!AssetDatabase.IsValidFolder(IconDir)) AssetDatabase.CreateFolder("Assets", Path.GetFileName(IconDir));

            var paths = new SortedDictionary<int, string>();
            for (int i = 0; i < count; i++)
            {
                int entry = 6 + 16 * i;
                int size = b[entry] == 0 ? 256 : b[entry];
                int length = BitConverter.ToInt32(b, entry + 8);
                int offset = BitConverter.ToInt32(b, entry + 12);
                // Only PNG-encoded entries (the store art is all PNG); the signature starts 0x89 'P' 'N' 'G'.
                if (offset + length > b.Length || length < 8 || b[offset] != 0x89 || b[offset + 1] != 0x50) continue;
                var png = new byte[length];
                Array.Copy(b, offset, png, 0, length);
                string path = $"{IconDir}/AppIcon_{size}.png";
                File.WriteAllBytes(path, png);
                paths[size] = path;
            }
            if (paths.Count == 0) throw new InvalidDataException("No PNG icon sizes in " + ico);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var textures = new SortedDictionary<int, Texture2D>();
            foreach (var kv in paths)
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(kv.Value);
                importer.textureType = TextureImporterType.Default;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.filterMode = FilterMode.Point;
                importer.mipmapEnabled = false;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.alphaIsTransparency = true;
                importer.isReadable = true;
                importer.SaveAndReimport();
                textures[kv.Key] = AssetDatabase.LoadAssetAtPath<Texture2D>(kv.Value);
            }
            Debug.Log("LEGIT ENOUGH BUILD: app icon sizes " + string.Join(", ", textures.Keys) + " from " + ico);
            return textures;
        }

        /// <summary>
        /// Every slot Unity asks for gets the hand-drawn size that matches it, or the next larger
        /// one (never an upscaled small one), so the "LE" mark stays crisp in the taskbar and Alt-Tab.
        /// </summary>
        static void SetAppIcons(SortedDictionary<int, Texture2D> bySize)
        {
            Texture2D Pick(int want)
            {
                Texture2D best = null;
                foreach (var kv in bySize)
                {
                    best = kv.Value; // ascending: ends on the largest when none is big enough
                    if (kv.Key >= want) return kv.Value;
                }
                return best;
            }

            // The Default Icon (Player Settings > Icon): the largest size, for anything that reads that one.
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { Pick(1024) }, IconKind.Any);

            // The per-size Standalone override (what the exe's icon resource is made from).
            int[] sizes = StandaloneIcons.Sizes();
            if (sizes.Length == 0)
            {
                Debug.LogWarning("LEGIT ENOUGH BUILD: no Standalone icon slots found; the exe uses the default icon, scaled by Unity.");
                return;
            }
            var icons = new Texture2D[sizes.Length];
            for (int i = 0; i < sizes.Length; i++) icons[i] = Pick(sizes[i]);
            StandaloneIcons.Set(icons);
            var set = StandaloneIcons.Get() ?? new Texture2D[0];
            var used = new List<string>();
            for (int i = 0; i < sizes.Length; i++)
                used.Add(sizes[i] + "<-" + (i < set.Length && set[i] != null ? set[i].width.ToString() : "none"));
            Debug.Log("LEGIT ENOUGH BUILD: Standalone icon slots: " + string.Join(", ", used));
        }

        /// <summary>
        /// The Standalone icon slots. In 6000.0 the public PlayerSettings.GetIconSizes(NamedBuildTarget.Standalone, ...)
        /// reports no slots in batch mode (so SetIcons stores nothing), while the platform-name
        /// methods it wraps list 1024 down to 16. Those are internal, so they're reached by reflection
        /// (public API first, in case a later Unity fixes it).
        /// </summary>
        static class StandaloneIcons
        {
            const string Platform = "Standalone";
            const BindingFlags Any = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

            static MethodInfo Method(string name, params Type[] args) => typeof(PlayerSettings).GetMethod(name, Any, null, args, null);

            static bool UsePublic => PlayerSettings.GetIconSizes(NamedBuildTarget.Standalone, IconKind.Any).Length > 0;

            public static int[] Sizes()
            {
                if (UsePublic) return PlayerSettings.GetIconSizes(NamedBuildTarget.Standalone, IconKind.Any);
                var m = Method("GetIconWidthsForPlatform", typeof(string), typeof(IconKind));
                return m?.Invoke(null, new object[] { Platform, IconKind.Any }) as int[] ?? new int[0];
            }

            public static Texture2D[] Get()
            {
                if (UsePublic) return PlayerSettings.GetIcons(NamedBuildTarget.Standalone, IconKind.Any);
                var m = Method("GetIconsForPlatform", typeof(string), typeof(IconKind));
                return m?.Invoke(null, new object[] { Platform, IconKind.Any }) as Texture2D[];
            }

            public static void Set(Texture2D[] icons)
            {
                if (UsePublic)
                {
                    PlayerSettings.SetIcons(NamedBuildTarget.Standalone, icons, IconKind.Any);
                    return;
                }
                var m = Method("SetIconsForPlatform", typeof(string), typeof(Texture2D[]), typeof(IconKind));
                if (m == null) throw new MissingMethodException("PlayerSettings.SetIconsForPlatform (Standalone icons)");
                m.Invoke(null, new object[] { Platform, icons, IconKind.Any });
            }
        }

        static string Summary(BuildReport report)
        {
            var s = report.summary;
            return $"{s.result}, {s.totalErrors} errors, {s.totalWarnings} warnings, {s.totalSize / (1024f * 1024f):0.0} MB, " +
                   $"{s.totalTime.TotalSeconds:0} s -> {s.outputPath}";
        }
    }
}
