using System.Threading;
using UnityEngine;

namespace LegitEnough.Game
{
    /// <summary>
    /// What a support request needs from Player.log: one boot line (edition, version, machine, paths)
    /// and one quit line (play time, day, error and warning counts). Players' logs stay short: plain
    /// log lines carry no stack traces in a player build (warnings and errors keep theirs).
    /// The demo and the full game share one Player.log (same company and product), so the boot line
    /// names the edition.
    /// </summary>
    public static class GameLog
    {
        static int _errors, _warnings;
        static float _startTime;
        static bool _hooked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            if (_hooked) Application.logMessageReceivedThreaded -= OnLog;
            _hooked = false;
            _errors = 0;
            _warnings = 0;
            _startTime = 0f;
        }

        /// <summary>First thing in GameRoot.Awake. Runtime-only: the Editor console keeps its traces, ProjectSettings stay as they are.</summary>
        public static void Init()
        {
            _startTime = Time.realtimeSinceStartup;
            if (!_hooked)
            {
                Application.logMessageReceivedThreaded += OnLog;
                _hooked = true;
            }
            if (!Application.isEditor && !Application.isBatchMode)
                Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
        }

        static void OnLog(string condition, string stackTrace, LogType type)
        {
            switch (type)
            {
                case LogType.Error:
                case LogType.Exception:
                case LogType.Assert:
                    Interlocked.Increment(ref _errors);
                    break;
                case LogType.Warning:
                    Interlocked.Increment(ref _warnings);
                    break;
            }
        }

        public static int Errors => Volatile.Read(ref _errors);
        public static int Warnings => Volatile.Read(ref _warnings);

        /// <summary>The boot line, after the platform layer is up.</summary>
        public static void BootLine(bool demo)
        {
            var p = GamePlatform.Current;
            string refresh = Screen.currentResolution.refreshRateRatio.value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            Debug.Log("LEGIT ENOUGH boot: edition=" + (demo ? "demo" : "full")
                + " version=" + Application.version
                + " build=" + Application.buildGUID
                + " unity=" + Application.unityVersion
                + " os=\"" + SystemInfo.operatingSystem + "\""
                + " gpu=\"" + SystemInfo.graphicsDeviceName + "\""
                + " api=" + SystemInfo.graphicsDeviceType
                + " vram=" + SystemInfo.graphicsMemorySize + "MB"
                + " ram=" + SystemInfo.systemMemorySize + "MB"
                + " screen=" + Screen.width + "x" + Screen.height + "@" + refresh + "Hz"
                + " platform=" + p.Name
                + " deck=" + (p.IsDeck ? "true" : "false")
                + " saves=\"" + SaveSystem.Directory + "\""
                + " log=\"" + Application.consoleLogPath + "\"");
        }

        /// <summary>At quit: how long, how far, how many errors.</summary>
        public static void QuitLine(int day)
        {
            int minutes = Mathf.RoundToInt((Time.realtimeSinceStartup - _startTime) / 60f);
            Debug.Log($"LEGIT ENOUGH session end: {minutes} min, day {day}, errors {Errors}, warnings {Warnings}");
        }
    }
}
