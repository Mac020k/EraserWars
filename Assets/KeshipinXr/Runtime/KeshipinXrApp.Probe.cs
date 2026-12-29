#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace KeshipinXr
{
    public sealed partial class KeshipinXrApp
    {
        const string ProbeFolder = "Logs/keshipin-verify";
        int probeFailures;
        RenderTexture probeTarget;

        public void EditorRunVerification(Action<bool> done)
        {
            StartCoroutine(Verify(done));
        }

        IEnumerator Verify(Action<bool> done)
        {
            Directory.CreateDirectory(ProbeFolder);
            File.WriteAllText(ProbeFolder + "/report.txt", "");
            probeTarget = new RenderTexture(1280, 720, 24);
            viewCamera.targetTexture = probeTarget;
            var poseDriver = viewCamera.GetComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>();
            if (poseDriver != null)
            {
                poseDriver.enabled = false;
            }

            hands.Probe = new HandPoseReader.ProbeInput();
            settings.MasterVolume = 1f;
            settings.ReduceEffects = false;
            settings.ReduceFlash = false;
            settings.Japanese = true;
            settings.WatchOnLeft = true;
            settings.Save();

            var models = new[] { XrVisuals.Eraser, XrVisuals.Book, XrVisuals.PencilCase, XrVisuals.Ruler, XrVisuals.Cup, XrVisuals.IcePatch, XrVisuals.BoardFrame, XrVisuals.CpuArrow, XrVisuals.WatchBody, XrVisuals.IceCard, XrVisuals.Starburst };
            Check("11 Blender models load", models.All(m => Resources.Load<GameObject>("KeshipinXr/Models/" + m) != null));
            Check("shaders supported", Resources.Load<Shader>("KeshipinXr/BoardSurface").isSupported && Resources.Load<Shader>("KeshipinXr/UiGlass").isSupported);
            var arrow = Resources.Load<GameObject>("KeshipinXr/Models/CpuArrow");
            var verts = arrow.GetComponentInChildren<MeshFilter>().sharedMesh.vertices;
            var tip = verts.OrderByDescending(v => Mathf.Abs(v.z)).First();
            Check("CPU arrow tip points forward z=" + tip.z.ToString("F3"), tip.z > 0f && Mathf.Abs(tip.x) < 0.001f);

            yield return Settle();
            var menuPose = menuCanvas.transform.position;
            viewCamera.transform.position += Vector3.right * 0.05f;
            yield return null;
            Check("menu follows the head until it is pinned", Vector3.Distance(menuCanvas.transform.position, menuPose) > 0.02f);
            yield return Press(menuPin);
            menuPose = menuCanvas.transform.position;
            viewCamera.transform.position += Vector3.right * 0.05f;
            yield return null;
            Check("pinned menu stays in space", menuCanvas.transform.position == menuPose);
            viewCamera.transform.position -= Vector3.right * 0.1f;
            yield return Press(menuPin);
            Check("one primary action", Primaries() == 1);
            Check("start screen can close the app and return home", menuButtons[3].gameObject.activeSelf && menuButtons[4].gameObject.activeSelf);
            Check("watch face is circular", watch.Find("face").Glass.Shape == UiShape.Circle);
            Check("watch has a strap", watch.transform.Find("WatchBody") != null && HasNamedChild(watch.transform, "StrapA0"));
            Check("watch face shows a settings gear", watch.Find("face").transform.Find("GearMark") != null);
            Capture("01-menu");
            viewCamera.backgroundColor = new Color(0.86f, 0.74f, 0.58f);
            Capture("02-menu-bright");
            viewCamera.backgroundColor = Color.black;

            yield return Press(menuButtons[2]);
            Check("credits open without a primary action", creditsOpen && Primaries() == 0);
            Capture("03-credits");
            yield return Press(menuButtons[0]);

            yield return Press(watch.Find("face"));
            Check("watch face opens settings", watch.State == WatchUiState.SettingsOpen && !menuCanvas.gameObject.activeSelf);
            Check("settings open in follow mode", !watch.SettingsPinned);
            var settingsPose = watch.SettingsRoot.position;
            viewCamera.transform.position += Vector3.right * 0.05f;
            yield return null;
            Check("settings follow the head until pinned", Vector3.Distance(watch.SettingsRoot.position, settingsPose) > 0.02f);
            yield return Press(watch.Find("pin"));
            settingsPose = watch.SettingsRoot.position;
            viewCamera.transform.position += Vector3.right * 0.05f;
            yield return null;
            Check("pinned settings stay in space", watch.SettingsPinned && watch.SettingsRoot.position == settingsPose);
            viewCamera.transform.position -= Vector3.right * 0.1f;
            yield return Press(watch.Find("master"));
            Check("one press changes volume once", Mathf.Approximately(settings.MasterVolume, 0.2f));
            Check("volume is shown as a percent", watch.Find("master").Value == "20%");
            yield return Press(watch.Find("text"));
            Check("text size can change", settings.TextScale > 1.01f);
            yield return Press(watch.Find("view"));
            Check("view mode can leave passthrough", settings.View == ViewMode.DeskTexture);
            settings.View = ViewMode.Passthrough;
            settings.TextScale = 1f;
            UiTokens.TextScale = 1f;
            Check("settings can close the app and return home", watch.Find("exit").gameObject.activeSelf && watch.Find("home").gameObject.activeSelf);
            yield return Press(watch.Find("fx"));
            yield return Press(watch.Find("flash"));
            Capture("04-settings");
            yield return Press(watch.Find("close"));
            Check("closing settings returns to the menu", screen == AppScreen.MainMenu && menuCanvas.gameObject.activeSelf);
            menuAppear = 0.3f;
            PlaceMenuInFront();
            Check("reduce effects keeps menu scale fixed", Mathf.Approximately(menuCanvas.transform.localScale.x, menuScale));

            yield return Press(menuButtons[0]);
            yield return Press(menuButtons[3]);
            Check("start is disabled before the board is placed", screen == AppScreen.PrePlay);
            yield return Press(menuButtons[1]);
            Check("default desk places the board", boardLock.Frame.Locked && obstacles.Count == 0);
            yield return Press(watch.Find("face"));
            yield return Press(watch.Find("fx"));
            yield return Press(watch.Find("flash"));
            settings.MasterVolume = 1f;
            yield return Press(watch.Find("close"));
            yield return Press(menuButtons[2]);
            var spots = new[] { new Vector3(-0.18f, 0f, 0.06f), new Vector3(0.17f, 0f, 0.08f), new Vector3(0.17f, 0f, -0.08f), new Vector3(-0.2f, 0f, -0.1f) };
            foreach (var spot in spots)
            {
                hands.Probe.Point = boardLock.Frame.ToWorld(spot);
                WristWatchController.ProbePress = true;
                yield return Settle();
            }

            Check("four obstacles placed", obstacles.Count == 4 && phase == MatchPhase.PlaceObstacles);
            var edited = obstacles[0];
            var yaw = edited.transform.rotation;
            hands.Probe.Point = edited.transform.position;
            WristWatchController.ProbePress = true;
            yield return Settle();
            Check("an obstacle can be selected before the match", selectedObstacle == edited && obstacleEditCanvas.gameObject.activeSelf);
            Capture("05-preplay");
            yield return Press(obstacleEditButtons[0]);
            Check("a selected obstacle can rotate", Quaternion.Angle(yaw, obstacles[0].transform.rotation) > 10f);
            var kind = selectedObstacle.Kind;
            yield return Press(obstacleEditButtons[1]);
            Check("a selected obstacle can change type", selectedObstacle != null && selectedObstacle.Kind != kind);
            yield return Press(obstacleEditButtons[2]);
            Check("a selected obstacle can be deleted", obstacles.Count == 3);

            yield return Press(menuButtons[3]);
            Check("match starts after toggling effect settings", screen == AppScreen.Play);
            turnTimer = 120f;
            yield return Press(watch.Find("card"));
            Check("card selection waits for a target", watch.CardSelected && phase == MatchPhase.CardTargeting && ice.Patches.Count == 0);
            yield return Settle();
            Capture("06-card-selected");
            hands.Probe.Point = boardLock.Frame.ToWorld(new Vector3(-0.02f, 0f, 0.01f));
            WristWatchController.ProbePress = true;
            yield return Settle();
            Check("ice placed", ice.Patches.Count == 1 && phase == MatchPhase.PlayerTurn);
            viewCamera.backgroundColor = new Color(0.55f, 0.40f, 0.26f);
            Capture("06b-ice");
            viewCamera.backgroundColor = Color.black;
            ice.Clear();

            hands.Probe.Point = erasers[0].transform.position + boardLock.Frame.Forward * 0.03f;
            hands.Probe.Held = true;
            yield return null;
            hands.Probe.Point -= boardLock.Frame.Forward * 0.07f;
            yield return Settle();
            Check("pinch pull holds", pinch.Busy);
            Capture("07-pull");

            pinch.Cancel(audio);
            hands.Probe.Held = false;
            PlaceErasers();
            var toCpu = (CpuStart - PlayerStart).normalized;
            erasers[0].Launch(new ShotCommand { LocalDirection = toCpu, Power01 = 0.6f }, boardLock.Frame);
            phase = MatchPhase.Simulating;
            yield return new WaitForSeconds(0.12f);
            Capture("08-trail");
            Check("trail emits points=" + erasers[0].Trail.positionCount, erasers[0].Trail.positionCount > 1);
            PlaceErasers();
            PoseEraser(1, PlayerStart + toCpu * 0.09f, StartYaw);
            Physics.SyncTransforms();
            Fire(new ShotCommand { LocalDirection = toCpu, Power01 = 0.5f, Kind = ShotKind.PinchPull });
            probeTargetHit = null;
            var limit = Time.time + 3f;
            while (!probeTargetHit.HasValue && Time.time < limit)
            {
                yield return null;
            }

            if (probeTargetHit.HasValue)
            {
                Capture("09-hit");
                var hit = boardLock.Frame.ToLocal(probeTargetHit.Value);
                var a = boardLock.Frame.ToLocal(erasers[0].transform.position).z;
                var b = boardLock.Frame.ToLocal(erasers[1].transform.position).z;
                Check("contact effect between erasers z=" + hit.z.ToString("F3") + " [" + a.ToString("F3") + "," + b.ToString("F3") + "]", hit.z > Mathf.Min(a, b) - 0.004f && hit.z < Mathf.Max(a, b) + 0.004f);
            }
            else
            {
                Check("erasers collided", false);
            }

            limit = Time.time + 6f;
            while (phase != MatchPhase.CpuTurn && screen == AppScreen.Play && Time.time < limit)
            {
                yield return null;
            }

            Check("the CPU turn follows the hit", phase == MatchPhase.CpuTurn);
            yield return null;
            Capture("10-cpu");

            yield return VerifyFeedback();

            if (screen != AppScreen.Play)
            {
                phase = MatchPhase.PlaceBoard;
                EditorBeginMatch();
            }

            BeginPlayer();
            PlaceErasers();
            yield return Press(watch.Find("face"));
            Check("quit is offered in a match", watch.State == WatchUiState.SettingsOpen && watch.Find("quit").gameObject.activeSelf);
            Capture("11-settings-match");
            yield return Press(watch.Find("close"));
            EditorKnockCpuOff();
            limit = Time.time + 5f;
            while (screen != AppScreen.Result && Time.time < limit)
            {
                yield return null;
            }

            yield return Settle();
            Check("result screen has one primary action", screen == AppScreen.Result && Primaries() == 1);
            Capture("12-result");
            settings.Save();
            File.AppendAllText(ProbeFolder + "/report.txt", "failures=" + probeFailures + "\n");
            done(probeFailures == 0);
        }

        Vector3? probeTargetHit;

        IEnumerator VerifyFeedback()
        {
            yield return new WaitForSeconds(0.6f);
            var target = new GameObject("ProbeEraser").AddComponent<XrEraser>();
            target.Build(0, TurnStyle.Accent(0));
            target.ResetPose(new Vector3(5f, 5f, 5f), Quaternion.identity);
            target.Body.useGravity = false;
            var evt = new FeedbackEvent { Kind = FeedbackKind.Hit, Tier = FeedbackTier.Medium, Strength01 = 0.5f, WorldPoint = target.transform.position, WorldNormal = Vector3.forward, Target = target.transform };
            turnTimer = 120f;

            for (var i = 0; i < 4; i++)
            {
                yield return new WaitForSeconds(0.6f);
                PlaceErasers();
                feedback.DisableFlash = i == 0;
                feedback.DisableParticles = i == 1;
                feedback.DisableHitstop = i == 2;
                feedback.DisableAudio = i == 3;
                var sounds = feedback.SoundsPlayed;
                var effects = feedback.ActiveEffects;
                feedback.Play(evt);
                var on = new[] { target.Flashing, feedback.ActiveEffects > effects, target.InHitstop, feedback.SoundsPlayed > sounds };
                Check("removal " + i + ": " + string.Join(",", on), on.Select((v, k) => v == (k != i)).All(v => v));
            }

            yield return new WaitForSeconds(0.6f);
            evt.Strength01 = 0.3f;
            evt.Tier = FeedbackDirector.TierFor(evt.Kind, evt.Strength01);
            feedback.Play(evt);
            var weak = feedback.LastParticleCount;
            evt.Strength01 = 0.95f;
            evt.Tier = FeedbackDirector.TierFor(evt.Kind, evt.Strength01);
            feedback.Play(evt);
            Check("muted weak/strong particles " + weak + "/" + feedback.LastParticleCount, feedback.LastParticleCount > weak);

            var end = Time.time + 10f;
            var rnd = new System.Random(1);
            while (Time.time < end)
            {
                if (screen == AppScreen.Play)
                {
                    cpu.Cancel();
                    PlaceErasers();
                    BeginPlayer();
                }

                feedback.DisableAudio = false;
                evt.Tier = (FeedbackTier)rnd.Next(0, 3);
                feedback.Play(evt);
                yield return new WaitForSeconds(0.1f);
            }

            yield return new WaitForSeconds(1f);
            Check("10 s of repeated hits settle", target.Visual.localScale == Vector3.one && !target.Flashing && !target.InHitstop && feedback.ActiveEffects == 0);
            Destroy(target.gameObject);
        }

        static bool HasNamedChild(Transform root, string name)
        {
            var children = root.GetComponentsInChildren<Transform>(true);
            for (var i = 0; i < children.Length; i++)
            {
                if (children[i].name == name)
                {
                    return true;
                }
            }

            return false;
        }

        int Primaries()
        {
            return menuButtons.Count(b => b.gameObject.activeSelf && b.Role == UiButtonRole.Primary);
        }

        IEnumerator Press(WorldButton button)
        {
            WorldCanvasFactory.ProbePointer = viewCamera.WorldToScreenPoint(button.transform.position);
            WristWatchController.ProbePress = true;
            yield return null;
            yield return null;
            WorldCanvasFactory.ProbePointer = new Vector2(-5000f, -5000f);
            yield return Settle();
        }

        static IEnumerator Settle()
        {
            yield return new WaitForSecondsRealtime(0.35f);
        }

        void Check(string name, bool ok)
        {
            if (!ok)
            {
                probeFailures++;
            }

            File.AppendAllText(ProbeFolder + "/report.txt", (ok ? "ok   " : "FAIL ") + name + "\n");
        }

        void Capture(string name)
        {
            Canvas.ForceUpdateCanvases();
            viewCamera.Render();
            RenderTexture.active = probeTarget;
            var image = new Texture2D(probeTarget.width, probeTarget.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, image.width, image.height), 0, 0);
            image.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(ProbeFolder + "/" + name + ".png", image.EncodeToPNG());
            Destroy(image);
        }
    }
}
#endif
