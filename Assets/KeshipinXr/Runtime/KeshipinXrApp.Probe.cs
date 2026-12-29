#if UNITY_EDITOR
using System;
using System.Collections;
using System.Globalization;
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

            Check("icons match their SVG sources", Enum.GetValues(typeof(UiGlyph)).Cast<UiGlyph>().All(MatchesSvg));

            yield return Settle();
            var menuPose = menuCanvas.transform.position;
            viewCamera.transform.position += Vector3.right * 0.05f;
            yield return null;
            Check("menu follows the head until it is pinned", Vector3.Distance(menuCanvas.transform.position, menuPose) > 0.02f);
            yield return Press(menuPin.Button);
            menuPose = menuCanvas.transform.position;
            viewCamera.transform.position += Vector3.right * 0.05f;
            yield return null;
            Check("pinned menu stays in space", menuPin.Visual == PinVisual.Pinned && menuCanvas.transform.position == menuPose);
            Capture("00-menu-pinned");
            viewCamera.transform.position -= Vector3.right * 0.1f;
            yield return Press(menuPin.Button);
            Check("one primary action", Primaries() == 1);
            Check("start screen has one house button opposite the lock", menuHome.gameObject.activeSelf && !menuButtons[3].gameObject.activeSelf && !menuButtons[4].gameObject.activeSelf && Opposite(menuHome, menuPin.Button));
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

            yield return Press(menuButtons[1]);
            Check("the menu opens settings", watch.State == WatchUiState.SettingsOpen && !menuCanvas.gameObject.activeSelf);
            yield return Press(watch.Find("close"));

            yield return VerifyFaceSlides();
            yield return VerifyHowTo();
            yield return VerifyWatchFinger(true);
            yield return VerifyWatchFinger(false);

            yield return Press(watch.Find("face"));
            Check("watch face opens settings", watch.State == WatchUiState.SettingsOpen && !menuCanvas.gameObject.activeSelf);
            Check("settings open in follow mode", !watch.OpenWindow.Pinned);
            Check("quit is hidden outside a match", !watch.Find("quit").gameObject.activeSelf);
            var settingsPose = watch.OpenWindow.Root.position;
            viewCamera.transform.position += Vector3.right * 0.05f;
            yield return null;
            Check("settings follow the head until pinned", Vector3.Distance(watch.OpenWindow.Root.position, settingsPose) > 0.02f);
            yield return Press(watch.Find("pin"));
            settingsPose = watch.OpenWindow.Root.position;
            viewCamera.transform.position += Vector3.right * 0.05f;
            yield return null;
            Check("pinned settings stay in space", watch.OpenWindow.Pinned && watch.OpenWindow.Root.position == settingsPose);
            viewCamera.transform.position -= Vector3.right * 0.1f;
            yield return Press(watch.Find("master"));
            Check("volume goes from 100% to silence", settings.MasterVolume == 0f);
            Check("volume is shown as a percent", watch.Find("master").Value == "0%");
            yield return Press(watch.Find("master"));
            Check("one press changes volume once", Mathf.Approximately(settings.MasterVolume, 0.2f) && watch.Find("master").Value == "20%");
            Check("shot power has no 0% step", Mathf.Approximately(NextShotStrength(1f), 0.2f));
            yield return Press(watch.Find("text"));
            Check("text size can change", settings.TextScale > 1.01f);
            yield return Press(watch.Find("view"));
            Check("view mode can leave passthrough", settings.View == ViewMode.DeskTexture);
            settings.View = ViewMode.Passthrough;
            settings.TextScale = 1f;
            UiTokens.TextScale = 1f;
            var lockSpot = watch.Find("pin").Rect.anchoredPosition;
            var closeSpot = watch.Find("close").Rect.anchoredPosition;
            Check("settings have a house, and a close button right of the lock", Opposite(watch.Find("home"), watch.Find("close")) && watch.Find("exit") == null && closeSpot.y == lockSpot.y && Mathf.Approximately(closeSpot.x - lockSpot.x, UiTokens.Hit + UiTokens.Space8));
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
            yield return VerifyBoardBeforeMatch();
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

            settings.View = ViewMode.DeskTexture;
            ApplyObstacleLooks();
            yield return null;
            var desk = viewStage.Desk;
            var deskMesh = desk.GetComponent<MeshFilter>().sharedMesh;
            var top = boardLock.Frame.ToLocal(desk.position).y + deskMesh.bounds.max.y;
            Check("textured desk covers the board " + deskMesh.bounds.size.ToString("F2"), desk.gameObject.activeSelf && deskMesh.bounds.size.x > BoardFrame.WidthMeters && deskMesh.bounds.size.z > BoardFrame.DepthMeters && Mathf.Abs(top) < 0.0001f);
            var sharpCorner = new Vector3(RoundedDesk.TopWidth * 0.5f, RoundedDesk.Thickness * 0.5f, RoundedDesk.TopDepth * 0.5f);
            Check("desk corners are rounded", deskMesh.vertices.Min(vertex => Vector3.Distance(vertex, sharpCorner)) > 0.005f);
            var boardCorner = boardLock.Frame.ToWorld(new Vector3(BoardFrame.WidthMeters * 0.5f, 0f, BoardFrame.DepthMeters * 0.5f));
            var deskLocal = desk.InverseTransformPoint(boardCorner);
            Check("the board corners stay on the rounded desk", Mathf.Abs(deskLocal.x) <= RoundedDesk.TopWidth * 0.5f - RoundedDesk.CornerRadius + 0.001f || Mathf.Abs(deskLocal.z) <= RoundedDesk.TopDepth * 0.5f - RoundedDesk.CornerRadius + 0.001f || new Vector2(Mathf.Abs(deskLocal.x) - (RoundedDesk.TopWidth * 0.5f - RoundedDesk.CornerRadius), Mathf.Abs(deskLocal.z) - (RoundedDesk.TopDepth * 0.5f - RoundedDesk.CornerRadius)).magnitude <= RoundedDesk.CornerRadius + 0.001f);
            Check("desk texture hides the classroom and the legs", !viewStage.Classroom.gameObject.activeSelf && !viewStage.Legs.gameObject.activeSelf);
            Check("solid obstacles are textured", obstacles.All(o => o.GetComponentsInChildren<Renderer>().Any(r => r.enabled && r.sharedMaterial.mainTexture != null)));
            Capture("05b-desk");
            settings.View = ViewMode.FullVr;
            yield return null;
            Check("full VR shows the classroom and the desk legs", viewStage.Classroom.gameObject.activeSelf && viewStage.Legs.gameObject.activeSelf && viewStage.Classroom.Find("Chalkboard") != null && viewStage.Legs.Find("Leg") != null);
            Capture("05c-vr");
            var cameraPose = viewCamera.transform.position;
            var cameraTurn = viewCamera.transform.rotation;
            viewCamera.transform.position = boardLock.Frame.ToWorld(new Vector3(0.2f, 0.85f, -1.7f));
            viewCamera.transform.LookAt(boardLock.Frame.ToWorld(new Vector3(0f, 0.35f, 1.4f)));
            Capture("05d-classroom");
            viewCamera.transform.SetPositionAndRotation(cameraPose, cameraTurn);
            settings.View = ViewMode.Passthrough;
            ApplyObstacleLooks();

            yield return Press(menuButtons[3]);
            Check("match starts after toggling effect settings", screen == AppScreen.Play);
            turnTimer = 120f;
            yield return Settle();
            Capture("06-card");
            yield return VerifyBoardInMatch();
            PointAt(watch.Find("card"));
            WristWatchController.ProbePress = true;
            hands.Probe.Held = true;
            yield return new WaitForSecondsRealtime(0.8f);
            Check("a long press explains the card", watch.CardView == CardInspect.Inspecting && watch.InspectingKind == MagicCardKind.IceField && watch.CardUse == CardTurnUse.Available);
            Capture("06a-card-inspect");
            hands.Probe.Held = false;
            yield return Settle();
            Check("letting go closes the explanation without selecting", watch.CardView == CardInspect.Idle && watch.CardUse == CardTurnUse.Available && phase == MatchPhase.PlayerTurn);
            yield return Press(watch.Find("card"));
            Check("card selection waits for a target", watch.CardSelected && phase == MatchPhase.CardTargeting && ice.Patches.Count == 0);
            yield return VerifyCardWaitsForWindow();
            hands.Probe.Point = boardLock.Frame.ToWorld(new Vector3(-0.02f, 0f, 0.01f));
            yield return null;
            Capture("06-card-selected");
            WristWatchController.ProbePress = true;
            yield return Settle();
            Check("ice placed", ice.Patches.Count == 1 && phase == MatchPhase.PlayerTurn);
            yield return VerifyBoardIce();
            viewCamera.backgroundColor = new Color(0.55f, 0.40f, 0.26f);
            Capture("06b-ice");
            viewCamera.backgroundColor = Color.black;
            yield return Press(watch.Find("card"));
            Check("the card is spent for the rest of the turn", watch.CardUse == CardTurnUse.Spent && phase == MatchPhase.PlayerTurn);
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
            yield return VerifyBoardOnCpuTurn();

            yield return VerifyFeedback();

            if (screen != AppScreen.Play)
            {
                phase = MatchPhase.PlaceBoard;
                EditorBeginMatch();
            }

            BeginPlayer();
            Check("the next player turn readies the card", watch.CardUse == CardTurnUse.Available);
            yield return VerifyFourCards();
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

        static bool MatchesSvg(UiGlyph glyph)
        {
            var drawing = UiGlyphs.Drawing(glyph);
            var svg = File.ReadAllText(Application.dataPath + "/KeshipinXr/Resources/KeshipinXr/Icons/" + drawing.File + ".svg");
            var stroke = drawing.Stroke > 0f ? "stroke-width=\"" + drawing.Stroke.ToString(CultureInfo.InvariantCulture) + "\"" : "fill-rule=\"evenodd\"";
            return svg.Contains(" d=\"" + drawing.Path + "\"") && svg.Contains(stroke);
        }

        static bool Opposite(WorldButton left, WorldButton right)
        {
            var a = left.Rect.anchoredPosition;
            var b = right.Rect.anchoredPosition;
            return left.gameObject.activeSelf && right.gameObject.activeSelf && a.x < 0f && Mathf.Approximately(a.x, -b.x) && a.y == b.y;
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

        IEnumerator VerifyFourCards()
        {
            turnTimer = 120f;
            yield return Settle();
            Check("the hand has four cards", watch.CardCount == 4
                && watch.CardKindAt(0) == MagicCardKind.IceField
                && watch.CardKindAt(1) == MagicCardKind.BouncePad
                && watch.CardKindAt(2) == MagicCardKind.BigEraser
                && watch.CardKindAt(3) == MagicCardKind.SecondWind);
            Check("the four card buttons exist", watch.Find("card") != null && watch.Find("bounce") != null && watch.Find("grow") != null && watch.Find("wind") != null);
            Capture("06d-hand");

            yield return Press(watch.Find("bounce"));
            Check("bounce selection waits for a target", watch.CardSelected && phase == MatchPhase.CardTargeting && bounce.Pads.Count == 0);
            hands.Probe.Point = boardLock.Frame.ToWorld(new Vector3(0.04f, 0f, 0.02f));
            WristWatchController.ProbePress = true;
            yield return Settle();
            Check("bounce pad placed", bounce.Pads.Count == 1 && watch.CardUse == CardTurnUse.Spent);
            yield return OpenBoardForCards();
            Check("the board status shows the bounce pad: " + BoardText(), watch.BoardValue(3).StartsWith("1 か所、あと "));
            yield return Press(watch.Find("boardClose"));
            yield return Press(watch.Find("grow"));
            Check("a second card cannot be used this turn", !grown && watch.CardUse == CardTurnUse.Spent);

            var plain = 0f;
            var boosted = 0f;
            yield return HitTravel(false, value => plain = value);
            yield return HitTravel(true, value => boosted = value);
            Check("a hit on the bounce pad travels farther " + plain.ToString("F3") + " vs " + boosted.ToString("F3"), boosted > plain + 0.01f && !erasers[0].Fallen && !erasers[1].Fallen);

            BeginPlayer();
            turnTimer = 120f;
            yield return Press(watch.Find("grow"));
            yield return null;
            var grownFoot = erasers[0].FootprintOn(boardLock.Frame);
            Check("big eraser grows the footprint", grown && Mathf.Abs(grownFoot.HalfSize.x - XrEraser.Length * MagicCard.GrowScale * 0.5f) < 0.0001f && Mathf.Abs(grownFoot.HalfSize.y - XrEraser.Width * MagicCard.GrowScale * 0.5f) < 0.0001f);
            Check("big eraser grows the look", Mathf.Abs(erasers[0].SizeScale - MagicCard.GrowScale) < 0.0001f);
            Check("the grow mark is on", erasers[0].transform.Find("GrowRing") != null && erasers[0].transform.Find("GrowRing").GetComponent<LineRenderer>().enabled);
            Capture("06e-grow");
            BeginPlayer();
            yield return null;
            Check("big eraser ends when the next player turn starts", !grown && Mathf.Abs(erasers[0].SizeScale - 1f) < 0.0001f && !erasers[0].transform.Find("GrowRing").GetComponent<LineRenderer>().enabled);

            turnTimer = 120f;
            yield return Press(watch.Find("wind"));
            Check("second wind rests and shows on the HUD: " + hudText.text, resting && phase == MatchPhase.PlayerTurn && hudText.text.Contains("ひとやすみ"));
            Check("the heavy mark is on", erasers[0].transform.Find("HeavyRing") != null && erasers[0].transform.Find("HeavyRing").GetComponent<LineRenderer>().enabled);
            var restLimit = Time.time + 2f;
            while (phase != MatchPhase.CpuTurn && Time.time < restLimit)
            {
                yield return null;
            }

            Check("second wind goes to the CPU turn", phase == MatchPhase.CpuTurn && heavy);
            var light = 0f;
            var weighed = 0f;
            yield return ReceiveTravel(false, value => light = value);
            yield return ReceiveTravel(true, value => weighed = value);
            Check("a heavy eraser slides less after the same hit " + weighed.ToString("F3") + " vs " + light.ToString("F3"), weighed < light * 0.75f);
            erasers[0].SetHeavy(false);
            cpu.Cancel();
            PlaceErasers();
            BeginPlayer();
            turnTimer = 120f;
            yield return null;
            Check("the next turn starts the first weak shot: " + hudText.text, weakShot && shotsLeft == 2 && hudText.text.Contains("1 / 2"));
            Check("the weak mark is on", erasers[0].transform.Find("ShotPip0").gameObject.activeSelf && erasers[0].transform.Find("ShotPip1").gameObject.activeSelf);
            hands.Probe.Point = erasers[0].transform.position + boardLock.Frame.Forward * 0.03f;
            hands.Probe.Held = true;
            yield return null;
            hands.Probe.Point -= boardLock.Frame.Forward * 0.12f;
            yield return Settle();
            Check("weak shots use 70 percent power", pinch.Busy && Mathf.Abs(pinch.Power01 - 0.7f * settings.ShotStrength) < 0.02f);
            pinch.Cancel(audio);
            hands.Probe.Held = false;
            yield return Settle();
            PlaceErasers();
            Fire(new ShotCommand { LocalDirection = Vector3.right, Power01 = 0.2f, Kind = ShotKind.Flick, EraserIndex = 0 });
            var limit = Time.time + 6f;
            while (phase == MatchPhase.Simulating && Time.time < limit)
            {
                yield return null;
            }

            Check("the first weak shot stays on the player turn", phase == MatchPhase.PlayerTurn && shotsLeft == 1 && hudText.text.Contains("2 / 2"));
            Check("one shot pip remains", erasers[0].transform.Find("ShotPip0").gameObject.activeSelf && !erasers[0].transform.Find("ShotPip1").gameObject.activeSelf);

            ClearMatchEffects();
            bounce.Clear();
            PlaceErasers();
            phase = MatchPhase.PlayerTurn;
            watch.ReadyCard();
            turnTimer = 120f;
        }

        IEnumerator OpenBoardForCards()
        {
            yield return HoldFace(WatchSlide.CommitMetres + 0.001f);
            yield return Release();
        }

        IEnumerator HitTravel(bool onPad, System.Action<float> done)
        {
            var toCpu = (CpuStart - PlayerStart).normalized;
            PlaceClose(toCpu);
            bounce.Clear();
            if (onPad)
            {
                bounce.AddPad(boardLock.Frame.ToLocal(erasers[1].Body.position));
            }

            var before = boardLock.Frame.ToLocal(erasers[1].Body.position);
            erasers[0].Launch(new ShotCommand { LocalDirection = toCpu, Power01 = 0.36f }, boardLock.Frame);
            yield return WaitSettled();
            var after = boardLock.Frame.ToLocal(erasers[1].Body.position);
            done(Vector2.Distance(new Vector2(before.x, before.z), new Vector2(after.x, after.z)));
        }

        IEnumerator ReceiveTravel(bool weighed, System.Action<float> done)
        {
            var toCpu = (CpuStart - PlayerStart).normalized;
            PlaceClose(toCpu);
            erasers[0].SetHeavy(weighed);
            var before = boardLock.Frame.ToLocal(erasers[0].Body.position);
            erasers[1].Launch(new ShotCommand { LocalDirection = -toCpu, Power01 = 0.36f }, boardLock.Frame);
            yield return WaitSettled();
            var after = boardLock.Frame.ToLocal(erasers[0].Body.position);
            done(Vector2.Distance(new Vector2(before.x, before.z), new Vector2(after.x, after.z)));
        }

        void PlaceClose(Vector3 toCpu)
        {
            PlaceErasers();
            PoseEraser(1, PlayerStart + toCpu * 0.10f, StartYaw);
            Physics.SyncTransforms();
        }

        IEnumerator WaitSettled()
        {
            var limit = Time.time + 2.5f;
            yield return new WaitForSeconds(0.2f);
            while (Time.time < limit && (!erasers[0].Resting(boardLock.Frame) || !erasers[1].Resting(boardLock.Frame)))
            {
                yield return null;
            }
        }

        void PointAt(WorldButton button)
        {
            WorldCanvasFactory.ProbePointer = viewCamera.WorldToScreenPoint(button.transform.position);
        }

        IEnumerator Press(WorldButton button)
        {
            PointAt(button);
            yield return Hold();
            yield return Release();
        }

        IEnumerator Hold()
        {
            WristWatchController.ProbePress = true;
            hands.Probe.Held = true;
            yield return null;
            yield return null;
        }

        /// <summary>Lets go while the pointer is still on its target, as a real click does, and only then moves it away.</summary>
        IEnumerator Release()
        {
            hands.Probe.Held = false;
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
