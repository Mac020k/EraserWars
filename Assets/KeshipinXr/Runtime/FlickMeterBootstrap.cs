using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace KeshipinXr
{
    public sealed class FlickMeterBootstrap : MonoBehaviour
    {
        readonly List<XrEraser> erasers = new List<XrEraser>();
        BoardLockController boardLock;
        HandPoseReader hands;
        FingerFlickController flick;
        XrAudio audio;
        Camera viewCamera;
        Text hud;
        int stableShots;

        void Awake()
        {
            ShotPhysics.Configure();
            var cameraGo = new GameObject("Main Camera");
            cameraGo.tag = "MainCamera";
            viewCamera = cameraGo.AddComponent<Camera>();
            cameraGo.AddComponent<AudioListener>();
            viewCamera.transform.position = new Vector3(0f, 1.35f, -0.55f);
            viewCamera.transform.LookAt(new Vector3(0f, 0.75f, 0.1f));

            boardLock = cameraGo.AddComponent<BoardLockController>();
            boardLock.Bind(null, null);
            boardLock.LockDefault(viewCamera);

            var settings = XrSettings.Load();
            audio = gameObject.AddComponent<XrAudio>();
            audio.Bind(settings);
            hands = gameObject.AddComponent<HandPoseReader>();
            hands.Bind(viewCamera);
            flick = gameObject.AddComponent<FingerFlickController>();

            var eraserGo = new GameObject("MeterEraser");
            var eraser = eraserGo.AddComponent<XrEraser>();
            eraser.Build(0, new Color(0.92f, 0.55f, 0.62f));
            eraser.ResetPose(boardLock.Frame.ToWorld(new Vector3(0f, XrEraser.Height * 0.5f, 0f)), boardLock.Frame.Rotation);
            erasers.Add(eraser);

            var canvasGo = new GameObject("MeterHud");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvasGo.transform.position = viewCamera.transform.position + viewCamera.transform.forward * 0.5f + Vector3.up * 0.12f;
            canvasGo.transform.localScale = Vector3.one * 0.001f;
            var textGo = new GameObject("Text");
            textGo.transform.SetParent(canvasGo.transform, false);
            hud = textGo.AddComponent<Text>();
            hud.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
            hud.fontSize = 28;
            hud.color = Color.white;
            hud.alignment = TextAnchor.MiddleCenter;
            textGo.GetComponent<RectTransform>().sizeDelta = new Vector2(640f, 200f);
        }

        void FixedUpdate()
        {
            ShotPhysics.Step(erasers, boardLock.Frame, Time.fixedDeltaTime, out _);
        }

        void Update()
        {
            hands.Tick(boardLock.Frame, erasers);
            if (flick.Tick(hands, boardLock.Frame, erasers, 0, audio, 1f, out var shot))
            {
                erasers[0].Launch(shot, boardLock.Frame);
                stableShots++;
            }

            hud.text = "Flick meter\nState: " + flick.State
                + "\nCharge: " + flick.Charge01.ToString("0.00")
                + "\nDir: " + flick.LastDirection.ToString("0.00")
                + "\nShots: " + flick.ShotCount
                + "\nEditor: F hold, mouse aim, release to fire";
        }
    }
}
