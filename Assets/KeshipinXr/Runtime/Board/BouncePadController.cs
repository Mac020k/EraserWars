using System.Collections.Generic;
using UnityEngine;

namespace KeshipinXr
{
    /// <summary>Rubber circles on the desk. A hit whose contact point lies inside one uses the higher bounce.</summary>
    public sealed class BouncePadController : MonoBehaviour
    {
        public const float Radius = 0.05f;
        public const float Seconds = 18f;
        public const float Restitution = 1.15f;

        readonly List<PadView> pads = new List<PadView>();
        BoardFrame board;
        GameObject preview;

        public IReadOnlyList<PadView> Pads => pads;

        public void Bind(BoardFrame frame)
        {
            board = frame;
        }

        public void Clear()
        {
            for (var i = 0; i < pads.Count; i++)
            {
                if (pads[i].Visual != null)
                {
                    Destroy(pads[i].Visual);
                }
            }

            pads.Clear();
            HidePreview();
        }

        public void AddPad(Vector3 localCenter)
        {
            var pad = new BouncePad
            {
                LocalCenter = new Vector3(localCenter.x, 0.002f, localCenter.z),
                RemainingSeconds = Seconds
            };
            pads.Add(new PadView { Data = pad, Visual = CreateDisc("BouncePad", new Color(1f, 0.55f, 0.48f, 0.72f)) });
            RefreshVisuals();
        }

        public void ShowPreview(Vector3 localCenter)
        {
            if (preview == null)
            {
                preview = CreateDisc("BouncePreview", new Color(1f, 0.55f, 0.48f, 0.28f));
            }

            preview.SetActive(true);
            Pose(preview.transform, new Vector3(localCenter.x, 0.002f, localCenter.z));
        }

        public void HidePreview()
        {
            if (preview != null)
            {
                preview.SetActive(false);
            }
        }

        public bool Contains(Vector3 world)
        {
            if (board == null || !board.Locked)
            {
                return false;
            }

            var local = board.ToLocal(world);
            return ContainsLocal(new Vector2(local.x, local.z));
        }

        public bool ContainsLocal(Vector2 local)
        {
            for (var i = 0; i < pads.Count; i++)
            {
                var center = pads[i].Data.LocalCenter;
                if ((local - new Vector2(center.x, center.z)).sqrMagnitude <= Radius * Radius)
                {
                    return true;
                }
            }

            return false;
        }

        public float RestitutionAt(Vector2 local)
        {
            return ContainsLocal(local) ? Restitution : ShotPhysics.EraserRestitution;
        }

        public void Tick(float dt)
        {
            for (var i = pads.Count - 1; i >= 0; i--)
            {
                var view = pads[i];
                view.Data.RemainingSeconds -= dt;
                pads[i] = view;
                if (view.Data.RemainingSeconds <= 0f)
                {
                    if (view.Visual != null)
                    {
                        Destroy(view.Visual);
                    }

                    pads.RemoveAt(i);
                }
            }

            RefreshVisuals();
        }

        void RefreshVisuals()
        {
            if (board == null || !board.Locked)
            {
                return;
            }

            for (var i = 0; i < pads.Count; i++)
            {
                if (pads[i].Visual != null)
                {
                    Pose(pads[i].Visual.transform, pads[i].Data.LocalCenter);
                }
            }
        }

        GameObject CreateDisc(string name, Color color)
        {
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = name;
            disc.transform.SetParent(transform, false);
            Destroy(disc.GetComponent<Collider>());
            disc.GetComponent<Renderer>().sharedMaterial = XrMaterials.CreateGhost(color);
            return disc;
        }

        void Pose(Transform visual, Vector3 localCenter)
        {
            visual.SetPositionAndRotation(board.ToWorld(localCenter), board.Rotation * Quaternion.Euler(90f, 0f, 0f));
            visual.localScale = new Vector3(Radius * 2f, 0.0015f, Radius * 2f);
        }

        public struct BouncePad
        {
            public Vector3 LocalCenter;
            public float RemainingSeconds;
        }

        public struct PadView
        {
            public BouncePad Data;
            public GameObject Visual;
        }
    }
}
