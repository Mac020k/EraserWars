using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace KeshipinXr
{
    public sealed class PinchPullController : MonoBehaviour
    {
        const float MinPull = 0.08f;

        public bool Busy { get; private set; }
        public Vector3 LocalAim { get; private set; } = Vector3.forward;
        public float Power01 { get; private set; }

        XrEraser held;
        Vector3 grabPoint;
        float pull01;
        bool openedSinceLast;
        LineRenderer band;
        float bandHideAt;

        public void TickVisual()
        {
            TickBandLinger();
        }

        public void BuildBand()
        {
            var go = new GameObject("PullBand");
            go.transform.SetParent(transform, false);
            band = go.AddComponent<LineRenderer>();
            band.positionCount = 2;
            band.startWidth = 0.02f;
            band.endWidth = 0.014f;
            band.sharedMaterial = XrMaterials.CreateStripedBand();
            band.textureMode = LineTextureMode.Tile;
            band.textureScale = new Vector2(12f, 1f);
            band.enabled = false;
        }

        public bool Tick(
            HandPoseReader hands,
            BoardFrame board,
            IReadOnlyList<XrEraser> erasers,
            int playerIndex,
            XrAudio audio,
            FeedbackDirector feedback,
            float strength,
            out ShotCommand shot)
        {
            shot = default;
            TickBandLinger();
            if (!board.Locked)
            {
                Cancel(audio);
                return false;
            }

            var pinchPoint = ResolvePinch(hands, out var pinching, out var tracked);
            if (!tracked)
            {
                if (Busy)
                {
                    Cancel(audio);
                }

                return false;
            }

            if (!pinching)
            {
                openedSinceLast = true;
            }

            if (!Busy && pinching && openedSinceLast)
            {
                held = FindNear(erasers, playerIndex, pinchPoint);
                if (held != null)
                {
                    Busy = true;
                    openedSinceLast = false;
                    grabPoint = pinchPoint;
                    pull01 = 0f;
                    Power01 = 0f;
                    feedback.Play(new FeedbackEvent
                    {
                        Kind = FeedbackKind.Grab,
                        Tier = FeedbackTier.Small,
                        Strength01 = 0.2f,
                        WorldPoint = held.transform.position,
                        WorldNormal = Vector3.up,
                        Material = HitMaterial.Eraser,
                        Target = held.transform
                    });
                }
            }

            if (!Busy || held == null)
            {
                return false;
            }

            if (!pinching)
            {
                shot = new ShotCommand
                {
                    LocalDirection = LocalAim,
                    Power01 = Power01,
                    Kind = ShotKind.PinchPull,
                    EraserIndex = held.Index
                };
                held.SetCharge(0f);
                bandHideAt = Time.unscaledTime + 0.12f;
                Busy = false;
                held = null;
                audio.StopLoop();
                return pull01 > MinPull;
            }

            var pull = board.DirectionToLocal(pinchPoint - grabPoint);
            pull.y = 0f;
            pull01 = Mathf.Clamp01(pull.magnitude / 0.12f);
            Power01 = pull01 > MinPull ? pull01 * strength : 0f;
            if (pull01 > MinPull)
            {
                LocalAim = -pull.normalized;
            }

            held.SetCharge(pull01);
            DrawBand(pinchPoint, held.transform.position, pull01);
            audio.SetPull(pull01, held.transform.position, false);
            return false;
        }

        public void Cancel(XrAudio audio)
        {
            if (held != null)
            {
                held.SetCharge(0f);
            }

            held = null;
            Busy = false;
            openedSinceLast = false;
            ClearBand();
            audio?.StopLoop();
        }

        Vector3 ResolvePinch(HandPoseReader hands, out bool pinching, out bool tracked)
        {
            if (!hands.UsingDesktopFallback)
            {
                var hand = hands.Right.Tracked ? hands.Right : hands.Left;
                tracked = hand.Tracked;
                pinching = hand.Pinching;
                return (hand.ThumbTip.position + hand.IndexTip.position) * 0.5f;
            }

            tracked = true;
            pinching = hands.DesktopHeld;
            return hands.DesktopPoint;
        }

        static XrEraser FindNear(IReadOnlyList<XrEraser> erasers, int playerIndex, Vector3 point)
        {
            XrEraser best = null;
            var bestDistance = 0.07f;
            for (var i = 0; i < erasers.Count; i++)
            {
                var eraser = erasers[i];
                if (eraser == null || eraser.Fallen || eraser.Index != playerIndex)
                {
                    continue;
                }

                var distance = Vector3.Distance(eraser.transform.position, point);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = eraser;
                }
            }

            return best;
        }

        void DrawBand(Vector3 from, Vector3 to, float amount)
        {
            band.enabled = true;
            band.SetPosition(0, from);
            band.SetPosition(1, to);
            var stripe = 0.010f + amount * 0.006f;
            band.startWidth = stripe;
            band.endWidth = stripe * 0.75f;
            bandHideAt = 0f;
        }

        void TickBandLinger()
        {
            if (bandHideAt > 0f && Time.unscaledTime >= bandHideAt)
            {
                ClearBand();
            }
        }

        void ClearBand()
        {
            bandHideAt = 0f;
            if (band != null)
            {
                band.enabled = false;
            }
        }
    }

    public sealed class FingerFlickController : MonoBehaviour
    {
        public FlickPoseState State { get; private set; } = FlickPoseState.Idle;
        public float Charge01 { get; private set; }
        public Vector3 LastDirection { get; private set; } = Vector3.forward;
        public int ShotCount { get; private set; }

        float chargeStarted;
        float cooldownUntil;
        XrEraser target;
        bool desktopArmed;

        public bool Tick(
            HandPoseReader hands,
            BoardFrame board,
            IReadOnlyList<XrEraser> erasers,
            int playerIndex,
            XrAudio audio,
            float strength,
            out ShotCommand shot)
        {
            shot = default;
            if (!board.Locked)
            {
                ResetState(FlickPoseState.Idle, audio);
                return false;
            }

            if (Time.unscaledTime < cooldownUntil)
            {
                State = FlickPoseState.Cooldown;
                return false;
            }

            var sample = hands.UsingDesktopFallback ? default : (hands.Right.Tracked ? hands.Right : hands.Left);
            var tracked = hands.UsingDesktopFallback || sample.Tracked;
            if (!tracked)
            {
                ResetState(FlickPoseState.TrackingLost, audio);
                return false;
            }

            var keyboard = Keyboard.current;
            var armed = hands.UsingDesktopFallback
                ? keyboard != null && keyboard.fKey.isPressed && hands.DesktopEraser != null && hands.DesktopEraser.Index == playerIndex
                : IsArmed(sample);
            var indexPoint = hands.UsingDesktopFallback ? hands.DesktopPoint : sample.IndexTip.position;

            switch (State)
            {
                case FlickPoseState.Idle:
                case FlickPoseState.TrackingLost:
                case FlickPoseState.Released:
                case FlickPoseState.Cooldown:
                    if (armed)
                    {
                        target = FindNear(erasers, playerIndex, indexPoint);
                        if (target != null)
                        {
                            State = FlickPoseState.Armed;
                            chargeStarted = Time.unscaledTime;
                            Charge01 = 0f;
                            desktopArmed = hands.UsingDesktopFallback;
                        }
                    }

                    break;
                case FlickPoseState.Armed:
                case FlickPoseState.Charging:
                    if (!armed)
                    {
                        if (target != null && Charge01 > 0.12f)
                        {
                            shot = new ShotCommand
                            {
                                LocalDirection = board.DirectionToLocal(LastDirection),
                                Power01 = Charge01 * strength,
                                Kind = ShotKind.Flick,
                                EraserIndex = target.Index
                            };
                            target.SetCharge(0f);
                            ShotCount++;
                            State = FlickPoseState.Released;
                            cooldownUntil = Time.unscaledTime + 0.35f;
                            audio.StopLoop();
                            target = null;
                            Charge01 = 0f;
                            return true;
                        }

                        ResetState(FlickPoseState.Idle, audio);
                        break;
                    }

                    State = FlickPoseState.Charging;
                    Charge01 = Mathf.Clamp01((Time.unscaledTime - chargeStarted) / 1.1f);
                    LastDirection = ResolveDirection(hands, sample, board);
                    target?.SetCharge(Charge01);
                    audio.SetPull(Charge01, target != null ? target.transform.position : indexPoint, true);
                    break;
                default:
                    throw new System.ArgumentOutOfRangeException(nameof(State), State, null);
            }

            return false;
        }

        public void ResetMeter()
        {
            ShotCount = 0;
            State = FlickPoseState.Idle;
            Charge01 = 0f;
        }

        static bool IsArmed(HandSample sample)
        {
            var thumbToIndex = Vector3.Distance(sample.ThumbTip.position, sample.IndexTip.position);
            return thumbToIndex < 0.026f && !sample.Pinching ? thumbToIndex < 0.022f : thumbToIndex < 0.024f;
        }

        Vector3 ResolveDirection(HandPoseReader hands, HandSample sample, BoardFrame board)
        {
            Vector3 direction;
            if (hands.UsingDesktopFallback)
            {
                direction = board.Forward;
                var mouse = Mouse.current;
                if (mouse != null)
                {
                    var delta = mouse.delta.ReadValue();
                    direction = (board.Right * delta.x + board.Forward * delta.y);
                    if (direction.sqrMagnitude < 0.0001f)
                    {
                        direction = LastDirection.sqrMagnitude > 0.0001f ? LastDirection : board.Forward;
                    }
                }
            }
            else
            {
                direction = sample.IndexProximal.position - sample.Wrist.position;
            }

            direction = Vector3.ProjectOnPlane(direction, board.Up);
            if (direction.sqrMagnitude < 0.0001f)
            {
                direction = board.Forward;
            }

            return direction.normalized;
        }

        static XrEraser FindNear(IReadOnlyList<XrEraser> erasers, int playerIndex, Vector3 point)
        {
            XrEraser best = null;
            var bestDistance = 0.08f;
            for (var i = 0; i < erasers.Count; i++)
            {
                var eraser = erasers[i];
                if (eraser == null || eraser.Fallen || eraser.Index != playerIndex)
                {
                    continue;
                }

                var distance = Vector3.Distance(eraser.transform.position, point);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = eraser;
                }
            }

            return best;
        }

        public void Cancel(XrAudio audio)
        {
            ResetState(FlickPoseState.Idle, audio);
        }

        void ResetState(FlickPoseState state, XrAudio audio)
        {
            if (target != null)
            {
                target.SetCharge(0f);
                audio.StopLoop();
            }

            target = null;
            Charge01 = 0f;
            State = state;
        }
    }
}
