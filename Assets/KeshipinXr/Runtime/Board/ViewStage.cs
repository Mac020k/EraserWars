using UnityEngine;

namespace KeshipinXr
{
    public sealed class ViewStage : MonoBehaviour
    {
        GameObject desk;
        GameObject room;
        Camera viewCamera;
        Material deskMaterial;
        Material roomMaterial;

        public void Bind(Camera camera)
        {
            viewCamera = camera;
            deskMaterial = Wood();
            roomMaterial = XrMaterials.CreateLit(new Color(0.55f, 0.72f, 0.48f));
            desk = Make("DeskStage", new Vector3(1.2f, 0.04f, 0.8f), deskMaterial);
            room = Make("VrRoom", new Vector3(8f, 0.04f, 8f), roomMaterial);
            Apply(ViewMode.Passthrough, false);
        }

        public void Follow(BoardFrame board, ViewMode mode)
        {
            Apply(mode, board != null && board.Locked);
            if (board == null)
            {
                return;
            }

            if (board.Locked)
            {
                desk.transform.SetPositionAndRotation(board.ToWorld(new Vector3(0f, -0.02f, 0f)), board.Rotation);
                room.transform.SetPositionAndRotation(board.ToWorld(new Vector3(0f, -0.06f, 0f)), board.Rotation);
            }
            else
            {
                room.transform.position = new Vector3(0f, 0f, 0f);
            }
        }

        public void Apply(ViewMode mode, bool boardLocked)
        {
            desk.SetActive(mode != ViewMode.Passthrough && boardLocked);
            room.SetActive(mode == ViewMode.FullVr);
            if (viewCamera == null)
            {
                return;
            }

            viewCamera.clearFlags = CameraClearFlags.SolidColor;
            viewCamera.backgroundColor = mode == ViewMode.FullVr
                ? new Color(0.62f, 0.78f, 0.86f, 1f)
                : new Color(0f, 0f, 0f, 0f);
        }

        GameObject Make(string name, Vector3 size, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(transform, false);
            go.transform.localScale = size;
            Destroy(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go;
        }

        static Material Wood()
        {
            var texture = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Repeat;
            for (var y = 0; y < 64; y++)
            {
                for (var x = 0; x < 64; x++)
                {
                    var grain = 0.55f + 0.12f * Mathf.Sin(x * 0.35f) + 0.06f * Mathf.Sin((x + y) * 0.11f);
                    texture.SetPixel(x, y, new Color(grain, grain * 0.72f, grain * 0.42f));
                }
            }

            texture.Apply();
            var material = XrMaterials.CreateLit(Color.white);
            material.mainTexture = texture;
            return material;
        }
    }
}
