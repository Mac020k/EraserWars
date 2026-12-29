using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using UnityEngine.XR.Hands;

namespace KeshipinXr
{
    public struct HandSample
    {
        public bool Tracked;
        public Pose Wrist;
        public Pose Palm;
        public Pose ThumbTip;
        public Pose IndexTip;
        public Pose IndexProximal;
        public float PinchDistance;
        public bool Pinching;
    }

    public sealed class HandPoseReader : MonoBehaviour
    {
        readonly List<XRHandSubsystem> subsystems = new List<XRHandSubsystem>();
        XRHandSubsystem subsystem;
        Camera viewCamera;
        bool desktopHeld;
        Vector3 desktopPoint;
        XrEraser desktopEraser;
        Transform leftOcclusion;
        Transform rightOcclusion;

        public HandSample Left { get; private set; }
        public HandSample Right { get; private set; }
        public bool UsingDesktopFallback { get; private set; }
        public Vector3 DesktopPoint => desktopPoint;
        public bool DesktopHeld => desktopHeld;
        public XrEraser DesktopEraser => desktopEraser;

#if UNITY_EDITOR
        public sealed class ProbeInput
        {
            public Vector3 Point;
            public bool Held;
            public HandSample Left;
            public HandSample Right;
        }

        public ProbeInput Probe;
#endif

        public void Bind(Camera camera)
        {
            viewCamera = camera;
        }

        public void Tick(BoardFrame board, IReadOnlyList<XrEraser> erasers)
        {
            RefreshSubsystem();
            Left = ReadHand(true);
            Right = ReadHand(false);
            UsingDesktopFallback = Application.platform != RuntimePlatform.Android && !Left.Tracked && !Right.Tracked;
            if (UsingDesktopFallback)
            {
#if UNITY_EDITOR
                if (Probe != null)
                {
                    desktopPoint = Probe.Point;
                    desktopHeld = Probe.Held;
                }
                else
#endif
                TickDesktop(board, erasers);
            }

            TickOcclusion(Left, ref leftOcclusion, "LeftHandOcclusion");
            TickOcclusion(Right, ref rightOcclusion, "RightHandOcclusion");
        }

        public HandSample Dominant(bool watchOnLeft)
        {
            return watchOnLeft ? Right : Left;
        }

        public HandSample WatchHand(bool watchOnLeft)
        {
            return watchOnLeft ? Left : Right;
        }

        void RefreshSubsystem()
        {
            if (subsystem != null && subsystem.running)
            {
                return;
            }

            subsystems.Clear();
            SubsystemManager.GetSubsystems(subsystems);
            subsystem = null;
            for (var i = 0; i < subsystems.Count; i++)
            {
                if (subsystems[i] != null && subsystems[i].running)
                {
                    subsystem = subsystems[i];
                    return;
                }
            }
        }

        HandSample ReadHand(bool left)
        {
            var sample = new HandSample();
#if UNITY_EDITOR
            if (Probe != null)
            {
                return left ? Probe.Left : Probe.Right;
            }
#endif
            if (subsystem == null)
            {
                return sample;
            }

            var hand = left ? subsystem.leftHand : subsystem.rightHand;
            if (!hand.isTracked)
            {
                return sample;
            }

            sample.Tracked = TryPose(hand, XRHandJointID.Wrist, out sample.Wrist)
                && TryPose(hand, XRHandJointID.ThumbTip, out sample.ThumbTip)
                && TryPose(hand, XRHandJointID.IndexTip, out sample.IndexTip);
            TryPose(hand, XRHandJointID.Palm, out sample.Palm);
            TryPose(hand, XRHandJointID.IndexProximal, out sample.IndexProximal);
            if (sample.Tracked)
            {
                sample.PinchDistance = Vector3.Distance(sample.ThumbTip.position, sample.IndexTip.position);
                sample.Pinching = sample.PinchDistance < 0.028f;
            }

            return sample;
        }

        bool TryPose(XRHand hand, XRHandJointID id, out Pose pose)
        {
            if (!hand.GetJoint(id).TryGetPose(out pose))
            {
                return false;
            }

            var space = viewCamera.transform.parent;
            if (space != null)
            {
                pose = new Pose(space.TransformPoint(pose.position), space.rotation * pose.rotation);
            }
            return true;
        }

        void TickDesktop(BoardFrame board, IReadOnlyList<XrEraser> erasers)
        {
            var mouse = Mouse.current;
            var keyboard = Keyboard.current;
            if (mouse == null || viewCamera == null)
            {
                return;
            }

            var ray = viewCamera.ScreenPointToRay(mouse.position.ReadValue());
            if (!board.Locked && Physics.Raycast(ray, out var hit, 8f))
            {
                desktopPoint = hit.point;
            }
            else
            {
                var plane = board.Locked ? new Plane(board.Up, board.Origin) : new Plane(Vector3.up, new Vector3(0f, 0.75f, 0f));
                if (plane.Raycast(ray, out var enter))
                {
                    desktopPoint = ray.GetPoint(enter);
                }
            }

            desktopHeld = mouse.leftButton.isPressed;
            desktopEraser = null;
            if (erasers == null)
            {
                return;
            }

            var best = 0.08f;
            for (var i = 0; i < erasers.Count; i++)
            {
                var eraser = erasers[i];
                if (eraser == null || eraser.Fallen)
                {
                    continue;
                }

                var distance = Vector3.Distance(eraser.transform.position, desktopPoint);
                if (distance < best)
                {
                    best = distance;
                    desktopEraser = eraser;
                }
            }

            if (keyboard != null && keyboard.fKey.isPressed && desktopEraser != null)
            {
                desktopHeld = true;
            }
        }

        void TickOcclusion(HandSample sample, ref Transform visual, string name)
        {
            if (!sample.Tracked)
            {
                if (visual != null)
                {
                    visual.gameObject.SetActive(false);
                }

                return;
            }

            if (visual == null)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                go.name = name;
                Destroy(go.GetComponent<Collider>());
                go.GetComponent<Renderer>().sharedMaterial = XrMaterials.CreateOcclusion();
                visual = go.transform;
            }

            visual.gameObject.SetActive(true);
            visual.position = sample.Palm.position;
            visual.rotation = sample.Palm.rotation;
            visual.localScale = new Vector3(0.08f, 0.03f, 0.10f);
        }
    }
}
