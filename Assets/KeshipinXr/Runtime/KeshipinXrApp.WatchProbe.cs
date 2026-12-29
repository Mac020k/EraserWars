#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace KeshipinXr
{
    public sealed partial class KeshipinXrApp
    {
        const float Millimetre = 0.001f;
        const float Chosen = WatchSlide.CommitMetres + Millimetre;

        IEnumerator VerifyFaceSlides()
        {
            yield return HoldFace();
            yield return Settle();
            Check("holding the watch face opens nothing and shows a large gear", !watch.OverlayOpen && !watch.Clicked && LargestMark() == "GearMark" && menuCanvas.gameObject.activeSelf);
            CaptureWatch("04a-press-settings");
            hands.Probe.Held = false;
            yield return null;
            Check("letting go opens settings and clicks on that frame", watch.State == WatchUiState.SettingsOpen && watch.Clicked);
            yield return Release();
            yield return Press(watch.Find("close"));

            yield return HoldFace((WatchSlide.StartMetres + WatchSlide.CommitMetres) * 0.5f);
            yield return Settle();
            Check("a slide short of the commit distance still shows the gear", LargestMark() == "GearMark" && !watch.OverlayOpen);
            yield return Release();
            Check("a slide short of the commit distance opens settings", watch.State == WatchUiState.SettingsOpen);
            yield return Press(watch.Find("close"));

            yield return HoldFace(-Chosen);
            yield return Settle();
            Check("a held left slide shows how-to and opens nothing", LargestMark() == "HowToMark" && !watch.OverlayOpen);
            CaptureWatch("04b-press-howto");
            yield return Release();
            Check("a left slide opens how-to, not settings", watch.State == WatchUiState.HowToOpen);
            yield return Press(watch.Find("howToClose"));

            yield return HoldFace(Chosen);
            yield return Settle();
            Check("a held right slide shows the board and opens nothing", LargestMark() == "BoardMark" && !watch.OverlayOpen);
            CaptureWatch("04c-press-board");
            yield return Release();
            Check("a right slide opens the board status, not settings", watch.State == WatchUiState.BoardOpen);
            Check("the board status says the board is not placed: " + BoardText(), watch.BoardValue(0) == "まだ置いていない" && watch.BoardValue(4) == "" && watch.BoardValue(5) == "");
            Capture("04f-board-empty");
            yield return Press(watch.Find("boardClose"));
            Check("closing the board status returns to the menu", !watch.OverlayOpen && menuCanvas.gameObject.activeSelf);

            const float keep = WatchSlide.CommitMetres - WatchSlide.ReturnMetres;
            yield return HoldFace(Chosen, keep + Millimetre);
            yield return Settle();
            Check("a chosen side survives a small step back", LargestMark() == "BoardMark");
            PointAtFace(keep - Millimetre);
            yield return Settle();
            Check("coming back 4 mm inside the commit distance returns to the gear", LargestMark() == "GearMark" && !watch.OverlayOpen);
            yield return Release();
            Check("letting go after coming back opens settings", watch.State == WatchUiState.SettingsOpen);
            yield return Press(watch.Find("close"));

            yield return HoldFace(-(WatchSlide.LeaveMetres - Millimetre));
            Check("the press is followed outside the round face", watch.Slide.HasValue && !watch.OverlayOpen);
            PointAtFace(-(WatchSlide.LeaveMetres + Millimetre));
            yield return null;
            Check("leaving the face by 6 cm ends the press", hands.Probe.Held && watch.State == WatchUiState.HowToOpen);
            yield return Release();
            yield return Press(watch.Find("howToClose"));

            yield return HoldFace(Chosen);
            watch.Tick(hands, true, false);
            var cancelled = !watch.Slide.HasValue;
            yield return Release();
            Check("a shot cancels the held press", cancelled && !watch.OverlayOpen);

            settings.ReduceEffects = true;
            PointAtFace(0f);
            WristWatchController.ProbePress = true;
            hands.Probe.Held = true;
            yield return null;
            var first = MarkWidth("GearMark");
            yield return Settle();
            Check("reduce effects shows the large gear without growing it", first > 60f && Mathf.Approximately(first, MarkWidth("GearMark")));
            yield return Release();
            yield return Press(watch.Find("close"));
            settings.ReduceEffects = false;
        }

        IEnumerator VerifyHowTo()
        {
            yield return OpenFromFace(-Chosen);
            Check("how-to hides the menu and opens in follow mode", watch.State == WatchUiState.HowToOpen && !menuCanvas.gameObject.activeSelf && !watch.OpenWindow.Pinned);
            Capture("04d-howto");
            yield return VerifyPin("howToPin", "how-to");
            settings.Japanese = false;
            watch.RefreshLabels();
            yield return null;
            Capture("04e-howto-en");
            Check("how-to follows the language", watch.OpenWindow.Root.GetComponentsInChildren<Text>().Any(t => t.text == "How to play"));
            settings.Japanese = true;
            watch.RefreshLabels();
            yield return Press(watch.Find("howToClose"));
            Check("closing how-to returns to the menu", !watch.OverlayOpen && screen == AppScreen.MainMenu && menuCanvas.gameObject.activeSelf);
            yield return OpenFromFace(-Chosen);
            Check("how-to follows again the next time it opens", !watch.OpenWindow.Pinned);
            yield return Press(watch.Find("howToClose"));

            yield return OpenFromFace(Chosen);
            yield return VerifyPin("boardPin", "the board status");
            settings.Japanese = false;
            watch.RefreshLabels();
            yield return null;
            Check("the board status follows the language", watch.BoardValue(0) == "Not placed yet");
            settings.Japanese = true;
            watch.RefreshLabels();
            yield return Press(watch.Find("boardClose"));
        }

        IEnumerator VerifyPin(string pinId, string name)
        {
            var root = watch.OpenWindow.Root;
            var pose = root.position;
            viewCamera.transform.position += Vector3.right * 0.05f;
            yield return null;
            var followed = Vector3.Distance(root.position, pose) > 0.02f;
            yield return Press(watch.Find(pinId));
            pose = root.position;
            viewCamera.transform.position += Vector3.right * 0.05f;
            yield return null;
            Check(name + " follows the head, then stays where it is pinned", followed && watch.OpenWindow.Pinned && root.position == pose);
            viewCamera.transform.position -= Vector3.right * 0.1f;
        }

        /// <summary>Drives the watch with tracked hands from code: the watch faces the head, and the other index finger touches it.</summary>
        IEnumerator VerifyWatchFinger(bool watchOnLeft)
        {
            var wrist = watchOnLeft ? "left" : "right";
            var head = viewCamera.transform;
            var watchHand = TrackedHand(new Pose(head.position + head.forward * 0.43f, Quaternion.LookRotation(head.up, -head.forward)), head.position - head.forward);
            settings.WatchOnLeft = watchOnLeft;

            void Finger(Vector3? tip)
            {
                var finger = tip.HasValue ? TrackedHand(new Pose(tip.Value, Quaternion.identity), tip.Value) : default;
                hands.Probe.Left = watchOnLeft ? watchHand : finger;
                hands.Probe.Right = watchOnLeft ? finger : watchHand;
            }

            Vector3 OnFace(float x, float lift = 0f)
            {
                return watch.transform.TransformPoint(new Vector3(x, 0f, -lift));
            }

            const float lifted = WorldButton.PokeDepthMeters + 0.01f;
            foreach (var side in new[] { -1f, 1f })
            {
                Finger(null);
                yield return null;
                Finger(OnFace(0f, lifted));
                yield return null;
                Finger(OnFace(0f));
                yield return null;
                Finger(OnFace(side * Chosen));
                yield return null;
                var held = watch.Slide.HasValue && !watch.OverlayOpen;
                Finger(OnFace(side * Chosen, lifted));
                yield return null;
                var wanted = side < 0f ? WatchUiState.HowToOpen : WatchUiState.BoardOpen;
                Check("a finger on the " + wrist + " wrist slides " + (side < 0f ? "left to how-to" : "right to the board status"), held && watch.State == wanted);
                yield return Settle();
                Finger(watch.OpenWindow.Close.transform.position);
                yield return null;
                Check("the finger closes the window", !watch.OverlayOpen);
            }

            Finger(OnFace(0f, lifted));
            yield return null;
            Finger(OnFace(0f));
            yield return null;
            Finger(OnFace(Chosen));
            yield return null;
            var before = watch.Slide.HasValue;
            Finger(null);
            yield return null;
            var lost = !watch.Slide.HasValue && !watch.OverlayOpen;
            Finger(OnFace(0f));
            yield return null;
            Finger(OnFace(0f, lifted));
            yield return null;
            Check("losing the finger on the " + wrist + " wrist opens nothing", before && lost && !watch.OverlayOpen);

            Finger(OnFace(0f));
            yield return null;
            before = watch.Slide.HasValue;
            hands.Probe.Left = default;
            hands.Probe.Right = default;
            yield return Settle();
            Check("losing both hands opens nothing", before && !watch.Slide.HasValue && !watch.OverlayOpen);
            settings.WatchOnLeft = true;
            yield return null;
        }

        static HandSample TrackedHand(Pose wrist, Vector3 indexTip)
        {
            return new HandSample
            {
                Tracked = true,
                Wrist = wrist,
                Palm = wrist,
                ThumbTip = new Pose(indexTip + Vector3.down * 0.1f, Quaternion.identity),
                IndexTip = new Pose(indexTip, Quaternion.identity),
                IndexProximal = wrist,
                PinchDistance = 0.1f
            };
        }

        IEnumerator VerifyBoardBeforeMatch()
        {
            yield return OpenFromFace(Chosen);
            Check("the board status counts obstacles and leaves out the turn: " + BoardText(), watch.BoardValue(0) == "置いてある" && watch.BoardValue(1) == "4 個" && watch.BoardValue(2) == "なし" && watch.BoardValue(3) == "なし" && watch.BoardValue(4) == "");
            hands.Probe.Point = boardLock.Frame.ToWorld(new Vector3(0f, 0f, 0.15f));
            WristWatchController.ProbePress = true;
            yield return Settle();
            Check("an open window blocks placing obstacles", obstacles.Count == 4 && watch.State == WatchUiState.BoardOpen);
            yield return Press(watch.Find("boardClose"));
            Check("closing the board status returns to pre-play", screen == AppScreen.PrePlay && menuCanvas.gameObject.activeSelf);
        }

        IEnumerator VerifyBoardInMatch()
        {
            yield return OpenFromFace(Chosen);
            Check("in a match the board status shows the turn and the time: " + BoardText(), watch.BoardValue(4) == "あなた" && watch.BoardValue(5) == settings.Seconds(turnTimer) && !hudCanvas.gameObject.activeSelf);
            hands.Probe.Point = erasers[0].transform.position;
            yield return Hold();
            Check("an open window blocks shots", !pinch.Busy && phase == MatchPhase.PlayerTurn);
            yield return Release();
            hands.Probe.Point = boardLock.Frame.ToWorld(new Vector3(0f, 0f, 0.15f));
            yield return Press(watch.Find("boardClose"));
            Check("closing the board status returns to the match", screen == AppScreen.Play && hudCanvas.gameObject.activeSelf && phase == MatchPhase.PlayerTurn);
        }

        IEnumerator VerifyCardWaitsForWindow()
        {
            yield return OpenFromFace(-Chosen);
            hands.Probe.Point = boardLock.Frame.ToWorld(new Vector3(-0.02f, 0f, 0.01f));
            WristWatchController.ProbePress = true;
            yield return Settle();
            Check("an open window blocks card targeting", watch.State == WatchUiState.HowToOpen && ice.Patches.Count == 0);
            yield return Press(watch.Find("howToClose"));
            Check("closing how-to returns to card targeting", watch.CardSelected && phase == MatchPhase.CardTargeting && ice.Patches.Count == 0 && hudCanvas.gameObject.activeSelf);
        }

        IEnumerator VerifyBoardIce()
        {
            yield return OpenFromFace(Chosen);
            if (ice.Patches.Count == 0)
            {
                Check("the board status shows the ice and its time: " + BoardText(), false);
                yield return Press(watch.Find("boardClose"));
                yield break;
            }

            Check("the board status shows the ice and its time: " + BoardText(), watch.BoardValue(2) == "1 か所、あと " + settings.Seconds(ice.Patches[0].Data.RemainingSeconds));
            Capture("06c-board-match");
            ice.AddPatch(new Vector3(0.08f, 0f, -0.04f));
            yield return null;
            var first = settings.Seconds(ice.Patches[0].Data.RemainingSeconds);
            var second = settings.Seconds(ice.Patches[1].Data.RemainingSeconds);
            Check("the board status shows each ice time: " + BoardText(), ice.Patches.Count == 2 && watch.BoardValue(2) == "2 か所、あと " + first + "、" + second);
            yield return Press(watch.Find("boardClose"));
        }

        IEnumerator VerifyBoardOnCpuTurn()
        {
            yield return OpenFromFace(Chosen);
            Check("the board status shows the CPU's turn: " + BoardText(), phase == MatchPhase.CpuTurn && watch.BoardValue(4) == "CPU" && watch.BoardValue(5) == settings.Seconds(cpu.SecondsLeft));
            yield return Press(watch.Find("boardClose"));
        }

        IEnumerator OpenFromFace(float slide)
        {
            yield return HoldFace(slide);
            yield return Release();
        }

        /// <summary>Presses the centre of the face, then slides to each stop in metres and keeps holding.</summary>
        IEnumerator HoldFace(params float[] stops)
        {
            PointAtFace(0f);
            yield return Hold();
            foreach (var stop in stops)
            {
                PointAtFace(stop);
                yield return null;
                yield return null;
            }
        }

        void PointAtFace(float x)
        {
            WorldCanvasFactory.ProbePointer = viewCamera.WorldToScreenPoint(watch.transform.TransformPoint(new Vector3(x, 0f, 0f)));
        }

        string LargestMark()
        {
            return new[] { "GearMark", "HowToMark", "BoardMark" }.OrderByDescending(MarkWidth).First();
        }

        float MarkWidth(string mark)
        {
            var rect = (RectTransform)watch.Find("face").transform.Find(mark);
            return rect.gameObject.activeInHierarchy ? rect.sizeDelta.x * rect.localScale.x : 0f;
        }

        string BoardText()
        {
            return string.Join(" / ", Enumerable.Range(0, 5).Select(watch.BoardValue).Where(v => v != ""));
        }

        void CaptureWatch(string name)
        {
            var rotation = viewCamera.transform.rotation;
            var fieldOfView = viewCamera.fieldOfView;
            viewCamera.transform.LookAt(watch.transform.position, watch.transform.up);
            viewCamera.fieldOfView = 14f;
            Capture(name);
            viewCamera.fieldOfView = fieldOfView;
            viewCamera.transform.rotation = rotation;
        }
    }
}
#endif
