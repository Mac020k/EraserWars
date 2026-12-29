using System.Collections.Generic;
using UnityEngine;

namespace KeshipinXr
{
    public sealed class IceFieldController : MonoBehaviour
    {
        readonly List<PatchView> patches = new List<PatchView>();
        BoardFrame board;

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
                LocalSize = new Vector2(0.12f, 0.10f),
                RemainingSeconds = 18f,
                FrictionScale = 0.15f
            };
            var visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visual.name = "IcePatch";
            visual.transform.SetParent(transform, false);
            Destroy(visual.GetComponent<Collider>());
            visual.GetComponent<Renderer>().sharedMaterial = XrMaterials.CreateUnlit(new Color(0.65f, 0.85f, 1f, 0.45f));
            patches.Add(new PatchView { Data = patch, Visual = visual });
            RefreshVisuals();
        }

        public bool Contains(Vector3 world)
        {
            if (board == null || !board.Locked)
            {
                return false;
            }

            var local = board.ToLocal(world);
            for (var i = 0; i < patches.Count; i++)
            {
                var data = patches[i].Data;
                if (Mathf.Abs(local.x - data.LocalCenter.x) <= data.LocalSize.x * 0.5f
                    && Mathf.Abs(local.z - data.LocalCenter.z) <= data.LocalSize.y * 0.5f)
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

                view.Visual.transform.position = board.ToWorld(view.Data.LocalCenter);
                view.Visual.transform.rotation = board.Rotation;
                view.Visual.transform.localScale = new Vector3(view.Data.LocalSize.x, 0.002f, view.Data.LocalSize.y);
            }
        }

        public struct PatchView
        {
            public IcePatch Data;
            public GameObject Visual;
        }
    }
}
