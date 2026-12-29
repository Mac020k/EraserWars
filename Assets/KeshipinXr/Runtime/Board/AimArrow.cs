using UnityEngine;

namespace KeshipinXr
{
    /// <summary>Shows where a shot goes. The arrow is as long as the predicted travel, cut off just past the board edge.</summary>
    public sealed class AimArrow : MonoBehaviour
    {
        const float ModelTip = 0.05f;
        const float FullHeadTravel = 0.05f;

        Mesh mesh;
        Material material;
        Vector3[] modelVertices;
        Vector3[] vertices;

        public float Travel { get; private set; }
        public bool Visible => gameObject.activeSelf;

        public void Build()
        {
            var model = XrVisuals.Instantiate(XrVisuals.CpuArrow, transform);
            material = XrMaterials.CreateUnlit(Color.white);
            XrMaterials.PaintAll(model, material);
            mesh = model.GetComponentInChildren<MeshFilter>().mesh;
            modelVertices = mesh.vertices;
            vertices = new Vector3[modelVertices.Length];
            Hide();
        }

        public void Show(Vector3 front, Quaternion rotation, float travel, Color color)
        {
            gameObject.SetActive(true);
            transform.SetPositionAndRotation(front, rotation);
            material.SetColor("_BaseColor", color);
            Travel = travel;
            var head = Mathf.Min(1f, travel / FullHeadTravel);
            for (var i = 0; i < vertices.Length; i++)
            {
                var point = modelVertices[i];
                vertices[i] = new Vector3(point.x * head, point.y, point.z > 0f ? travel - (ModelTip - point.z) * head : 0f);
            }

            mesh.vertices = vertices;
            mesh.RecalculateBounds();
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }
    }
}
