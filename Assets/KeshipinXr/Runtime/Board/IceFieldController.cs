using System.Collections.Generic;
using UnityEngine;

namespace KeshipinXr
{
    public sealed class IceFieldController : MonoBehaviour
    {
        public const float PatchSeconds = 18f;
        public static readonly Vector2 PatchSize = new Vector2(0.12f, 0.10f);

        readonly List<PatchView> patches = new List<PatchView>();
        BoardFrame board;
        GameObject preview;

        public IReadOnlyList<PatchView> Patches => patches;

        public void Bind(BoardFrame frame)
        {
            board = frame;
        }

        public void Clear()
        {
            for (var i = 0; i < patches.Count; i++)
            {
                if (patches[i].Visual != null)
                {
                    Destroy(patches[i].Visual);
                }
            }

            patches.Clear();
        }

        public void AddPatch(Vector3 localCenter)
        {
            var patch = new IcePatch
            {
                LocalCenter = new Vector3(localCenter.x, 0.002f, localCenter.z),
                LocalSize = PatchSize,
                RemainingSeconds = PatchSeconds
            };
            var visual = CreatePatchModel();
            XrMaterials.PaintIce(visual);

            patches.Add(new PatchView { Data = patch, Visual = visual });
            RefreshVisuals();
        }

        /// <summary>Shows where the ice would go while the player is still choosing.</summary>
        public void ShowPreview(Vector3 localCenter)
        {
            if (preview == null)
            {
                preview = CreatePatchModel();
                preview.name = "IcePreview";
                XrMaterials.PaintAll(preview, XrMaterials.CreateGhost(new Color(0.55f, 0.88f, 1f, 0.3f)));
            }

            preview.SetActive(true);
            PosePatch(preview.transform, new Vector3(localCenter.x, 0.002f, localCenter.z), PatchSize);
        }

        public void HidePreview()
        {
            if (preview != null)
            {
                preview.SetActive(false);
            }
        }

        GameObject CreatePatchModel()
        {
            var visual = XrVisuals.Instantiate(XrVisuals.IcePatch, transform);
            if (visual == null)
            {
                visual = new GameObject("IcePatch");
                visual.transform.SetParent(transform, false);
            }

            return visual;
        }

        void PosePatch(Transform visual, Vector3 localCenter, Vector2 size)
        {
            visual.SetPositionAndRotation(board.ToWorld(localCenter), board.Rotation);
            visual.localScale = new Vector3(size.x / 0.125f, 1f, size.y / 0.085f);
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

        /// <summary>How far a shot worth this much desk slide really travels, ice included.</summary>
        public float TravelFor(float deskSlide, Vector2 from, Vector2 direction)
        {
            const float step = 0.005f;
            var travel = 0f;
            while (deskSlide > 0f && travel < BoardFrame.WidthMeters)
            {
                var cost = ContainsLocal(from + direction * travel) ? step * ShotPhysics.IceDeceleration / ShotPhysics.DeskDeceleration : step;
                travel += step * Mathf.Min(1f, deskSlide / cost);
                deskSlide -= cost;
            }

            return travel;
        }

        /// <summary>Desk slide a shot spends to cover a real distance, ice included.</summary>
        public float SlideFor(float travel, Vector2 from, Vector2 direction)
        {
            const float step = 0.005f;
            var slide = 0f;
            for (var at = 0f; at < travel; at += step)
            {
                var length = Mathf.Min(step, travel - at);
                slide += ContainsLocal(from + direction * at) ? length * ShotPhysics.IceDeceleration / ShotPhysics.DeskDeceleration : length;
            }

            return slide;
        }

        bool ContainsLocal(Vector2 local)
        {
            for (var i = 0; i < patches.Count; i++)
            {
                var data = patches[i].Data;
                if (Mathf.Abs(local.x - data.LocalCenter.x) <= data.LocalSize.x * 0.5f
                    && Mathf.Abs(local.y - data.LocalCenter.z) <= data.LocalSize.y * 0.5f)
                {
                    return true;
                }
            }

            return false;
        }

        public void Tick(float dt)
        {
            for (var i = patches.Count - 1; i >= 0; i--)
            {
                var view = patches[i];
                view.Data.RemainingSeconds -= dt;
                patches[i] = view;
                if (view.Data.RemainingSeconds <= 0f)
                {
                    if (view.Visual != null)
                    {
                        Destroy(view.Visual);
                    }

                    patches.RemoveAt(i);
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

            for (var i = 0; i < patches.Count; i++)
            {
                var view = patches[i];
                if (view.Visual == null)
                {
                    continue;
                }

                PosePatch(view.Visual.transform, view.Data.LocalCenter, view.Data.LocalSize);
            }
        }

        public struct PatchView
        {
            public IcePatch Data;
            public GameObject Visual;
        }
    }
}
