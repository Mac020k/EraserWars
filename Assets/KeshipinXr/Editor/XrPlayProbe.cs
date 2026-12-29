using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace KeshipinXr.Editor
{
    [InitializeOnLoad]
    public static class XrPlayProbe
    {
        const string ReportPath = "Logs/keshipin-play-probe.txt";
        const string RunningKey = "KeshipinXr.PlayProbe.Running";
        const string StageKey = "KeshipinXr.PlayProbe.Stage";
        const string SceneKey = "KeshipinXr.PlayProbe.Scene";
        static double startedAt;
        static bool ticking;

        static XrPlayProbe()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(RunningKey, false) && EditorApplication.isPlaying)
            {
                BeginTick();
            }
        }

        public static void Run()
        {
            StartScene("Assets/KeshipinXr/Scenes/KeshipinXr.unity", "match");
        }

        public static void RunVerification()
        {
            StartScene("Assets/KeshipinXr/Scenes/KeshipinXr.unity", "verify");
        }

        public static void RunGameplay()
        {
            StartScene("Assets/KeshipinXr/Scenes/KeshipinXr.unity", "gameplay");
        }

        public static void RunMeter()
        {
            StartScene("Assets/KeshipinXr/Scenes/FlickMeter.unity", "meter");
        }

        static void StartScene(string scenePath, string kind)
        {
            Directory.CreateDirectory("Logs");
            File.WriteAllText(ReportPath, "probe start " + kind + "\n");
            SessionState.SetBool(RunningKey, true);
            SessionState.SetInt(StageKey, 0);
            SessionState.SetString(SceneKey, kind);
            EditorSceneManager.OpenScene(scenePath);
            EditorApplication.EnterPlaymode();
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (!SessionState.GetBool(RunningKey, false))
            {
                return;
            }

            if (change == PlayModeStateChange.EnteredPlayMode)
            {
                BeginTick();
            }
        }

        static void BeginTick()
        {
            if (ticking)
            {
                return;
            }

            ticking = true;
            startedAt = EditorApplication.timeSinceStartup;
            EditorApplication.update += Tick;
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying)
            {
                return;
            }

            if (SessionState.GetString(SceneKey, "match") == "meter")
            {
                TickMeter();
                return;
            }

            var kind = SessionState.GetString(SceneKey, "match");
            if (kind == "verify" || kind == "gameplay")
            {
                var elapsed = EditorApplication.timeSinceStartup - startedAt;
                var app = Object.FindAnyObjectByType<KeshipinXrApp>();
                if (elapsed > 180.0)
                {
                    Finish(false, "verification timed out");
                }
                else if (app != null && elapsed > 1.0 && SessionState.GetInt(StageKey, 0) == 0)
                {
                    SessionState.SetInt(StageKey, 1);
                    if (kind == "gameplay")
                    {
                        app.EditorRunGameplay(ok => Finish(ok, kind));
                    }
                    else
                    {
                        app.EditorRunVerification(ok => Finish(ok, "verification"));
                    }
                }

                return;
            }

            TickMatch();
        }

        static void TickMeter()
        {
            var meter = Object.FindAnyObjectByType<FlickMeterBootstrap>();
            var elapsed = EditorApplication.timeSinceStartup - startedAt;
            if (meter == null)
            {
                if (elapsed > 10.0)
                {
                    Finish(false, "FlickMeterBootstrap was not created.");
                }

                return;
            }

            if (elapsed > 1.5)
            {
                Finish(true, "meter scene running");
            }
        }

        static void TickMatch()
        {
            var app = Object.FindAnyObjectByType<KeshipinXrApp>();
            var elapsed = EditorApplication.timeSinceStartup - startedAt;
            var stage = SessionState.GetInt(StageKey, 0);
            if (app == null)
            {
                if (elapsed > 10.0)
                {
                    Finish(false, "KeshipinXrApp was not created.");
                }

                return;
            }

            if (stage == 0 && elapsed > 1.0)
            {
                if (app.EditorScreen != AppScreen.MainMenu)
                {
                    Finish(false, "Boot screen was " + app.EditorScreen);
                    return;
                }

                File.AppendAllText(ReportPath, "main menu ready\n");
                app.EditorBeginMatch();
                SessionState.SetInt(StageKey, 1);
            }
            else if (stage == 1 && elapsed > 2.0)
            {
                app.EditorPlaceBook();
                app.EditorAddIce();
                File.AppendAllText(ReportPath, "book and ice placed\n");
                SessionState.SetInt(StageKey, 2);
            }
            else if (stage == 2 && elapsed > 2.6)
            {
                File.AppendAllText(ReportPath, "before shot " + app.EditorPoseSample() + "\n");
                var fired = app.EditorFireProbeShot();
                File.AppendAllText(ReportPath, "shot fired=" + fired + "\n");
                SessionState.SetInt(StageKey, 3);
            }
            else if (stage == 3 && elapsed > 6.5)
            {
                File.AppendAllText(ReportPath, "after shot " + app.EditorPoseSample() + "\n");
                app.EditorKnockCpuOff();
                File.AppendAllText(ReportPath, "cpu knock attempted\n");
                SessionState.SetInt(StageKey, 4);
            }
            else if (stage == 4 && elapsed > 9.0)
            {
                var report = app.EditorProbeReport();
                File.AppendAllText(ReportPath, report + "\n");
                Finish(report.Contains("ok"), report);
            }
        }

        static void Finish(bool ok, string message)
        {
            SessionState.SetBool(RunningKey, false);
            ticking = false;
            EditorApplication.update -= Tick;
            File.AppendAllText(ReportPath, (ok ? "PASS " : "FAIL ") + message + "\n");
            EditorApplication.Exit(ok ? 0 : 1);
        }
    }
}
