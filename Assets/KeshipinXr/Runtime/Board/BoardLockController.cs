using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace KeshipinXr
{
    public sealed class BoardLockController : MonoBehaviour
    {
        public BoardFrame Frame { get; } = new BoardFrame();
        public Transform Root { get; private set; }
        public bool WaitingForSecondCorner { get; private set; }

        ARPlaneManager planeManager;
        ARAnchorManager anchorManager;
        Transform visual;
        Vector3 firstCorner;
        bool hasFirstCorner;
        public void Bind(ARPlaneManager planesManager, ARAnchorManager anchors)
        {
            planeManager = planesManager;
            anchorManager = anchors;
            if (anchorManager != null)
            {
                anchorManager.enabled = XrAndroidPermissions.HasScenePermission();
            }
            Root = new GameObject("BoardRoot").transform;
            Root.SetParent(null, false);
            BuildVisual();
        }

        public void SetDetecting(bool detecting)
        {
            if (planeManager != null)
            {
                planeManager.enabled = detecting && XrAndroidPermissions.HasScenePermission();
            }

            if (anchorManager != null && !anchorManager.enabled && XrAndroidPermissions.HasScenePermission())
            {
                anchorManager.enabled = true;
            }
        }

        public bool TryLockFromPlanes(Camera camera)
        {
            if (planeManager == null)
            {
                return false;
            }

            ARPlane best = null;
            var bestScore = float.MaxValue;
            foreach (var plane in planeManager.trackables)
            {
                if (plane.alignment != PlaneAlignment.HorizontalUp && plane.alignment != PlaneAlignment.HorizontalDown)
                {
                    continue;
                }

                var size = plane.size;
                if (size.x < BoardFrame.WidthMeters * 0.8f || size.y < BoardFrame.DepthMeters * 0.8f)
                {
                    continue;
                }

                var toCamera = camera.transform.position - plane.transform.position;
                var score = toCamera.sqrMagnitude;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = plane;
                }
            }

            if (best == null)
            {
                return false;
            }

            var origin = best.transform.position;
            var rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(camera.transform.forward, best.normal).normalized, best.normal);
            LockAt(origin, rotation);
            return true;
        }

        public void BeginManual()
        {
            hasFirstCorner = false;
            WaitingForSecondCorner = false;
            Frame.Unlock();
            visual.gameObject.SetActive(true);
        }

        public bool TryAddCorner(Vector3 world)
        {
            if (!hasFirstCorner)
            {
                firstCorner = world;
                hasFirstCorner = true;
                WaitingForSecondCorner = true;
                return false;
            }

            var up = Vector3.up;
            var rotation = BoardFrame.RotationFromCorners(firstCorner, world, up);
            var mid = (firstCorner + world) * 0.5f;
            LockAt(mid, rotation);
            WaitingForSecondCorner = false;
            hasFirstCorner = false;
            return true;
        }

        public void LockDefault(Camera camera)
        {
            var origin = camera.transform.position + Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized * 0.45f;
            origin.y = camera.transform.position.y - 0.45f;
            var rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized, Vector3.up);
            LockAt(origin, rotation);
        }

        public void SetVisible(bool visible)
        {
            visual.gameObject.SetActive(visible);
        }

        public void RelockClear()
        {
            Frame.Unlock();
            visual.gameObject.SetActive(true);
        }

        void LockAt(Vector3 origin, Quaternion rotation)
        {
            Frame.Lock(origin, rotation);
            Root.SetPositionAndRotation(origin, rotation);
            visual.gameObject.SetActive(true);
            Physics.SyncTransforms();
            TryCreateAnchor(origin, rotation);
        }

        async void TryCreateAnchor(Vector3 origin, Quaternion rotation)
        {
            if (anchorManager == null || !anchorManager.enabled)
            {
                return;
            }

            try
            {
                var result = await anchorManager.TryAddAnchorAsync(new Pose(origin, rotation));
                if (result.status.IsSuccess() && result.value != null)
                {
                    result.value.transform.SetPositionAndRotation(origin, rotation);
                }
            }
            catch (System.Exception)
            {
                Root.SetParent(transform, true);
            }
        }

        void BuildVisual()
        {
            var frame = XrVisuals.Instantiate(XrVisuals.BoardFrame, Root);
            if (frame != null)
            {
                XrMaterials.PaintAll(frame, XrMaterials.CreateUnlit(XrPalette.WireCyan));
                visual = frame.transform;
            }
            else
            {
                var edge = GameObject.CreatePrimitive(PrimitiveType.Cube);
                edge.name = "BoardEdge";
                edge.transform.SetParent(Root, false);
                edge.transform.localScale = new Vector3(BoardFrame.WidthMeters + 0.01f, 0.001f, BoardFrame.DepthMeters + 0.01f);
                edge.transform.localPosition = new Vector3(0f, 0.0005f, 0f);
                Destroy(edge.GetComponent<Collider>());
                edge.GetComponent<Renderer>().sharedMaterial = XrMaterials.CreateUnlit(XrPalette.WireCyan);
                visual = edge.transform;
            }

            var hit = new GameObject("BoardCollider");
            hit.transform.SetParent(Root, false);
            hit.transform.localPosition = new Vector3(0f, -0.02f, 0f);
            var collider = hit.AddComponent<BoxCollider>();
            collider.size = new Vector3(BoardFrame.WidthMeters, 0.04f, BoardFrame.DepthMeters);
            collider.sharedMaterial = CreateDeskMaterial();
        }

        public PhysicsMaterial CreateDeskMaterial()
        {
            return new PhysicsMaterial("KeshipinDesk")
            {
                dynamicFriction = 0.42f,
                staticFriction = 0.48f,
                bounciness = 0.08f,
                frictionCombine = PhysicsMaterialCombine.Average,
                bounceCombine = PhysicsMaterialCombine.Average
            };
        }

        public PhysicsMaterial CreateIceMaterial()
        {
            return new PhysicsMaterial("KeshipinIce")
            {
                dynamicFriction = 0.04f,
                staticFriction = 0.04f,
                bounciness = 0.02f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounceCombine = PhysicsMaterialCombine.Average
            };
        }
    }
}
