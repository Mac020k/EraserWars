using UnityEngine;
using UnityEngine.UI;

namespace KeshipinXr
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class UiGlassGraphic : MaskableGraphic
    {
        Material instanceMaterial;
        UiShape shape = UiShape.Squircle;
        float press;
        float corner = UiTokens.Corner;
        float rim;
        float lens = 1f;

        public void Configure(UiGlassKind kind, UiShape nextShape, Color fill, float nextCorner = UiTokens.Corner)
        {
            shape = nextShape;
            color = fill;
            corner = nextCorner;
            rim = UiTokens.Rim(kind);
            EnsureMaterial();
            material = instanceMaterial;
            ApplyShape();
            raycastTarget = true;
            SetVerticesDirty();
            SetMaterialDirty();
        }

        public float Press => press;
        public UiShape Shape => shape;

        public void SetLens(float value)
        {
            if (Mathf.Approximately(lens, value))
            {
                return;
            }

            lens = value;
            ApplyShape();
        }

        public void SetPress(float value)
        {
            if (Mathf.Approximately(press, value))
            {
                return;
            }

            press = value;
            if (instanceMaterial != null)
            {
                instanceMaterial.SetFloat("_Press", press);
            }
        }

        protected override void OnDestroy()
        {
            if (instanceMaterial != null)
            {
                Destroy(instanceMaterial);
                instanceMaterial = null;
            }

            base.OnDestroy();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var rect = GetPixelAdjustedRect();
            var vertex = UIVertex.simpleVert;
            vertex.color = color;
            vertex.position = new Vector3(rect.xMin, rect.yMin);
            vertex.uv0 = new Vector2(0f, 0f);
            vh.AddVert(vertex);
            vertex.position = new Vector3(rect.xMin, rect.yMax);
            vertex.uv0 = new Vector2(0f, 1f);
            vh.AddVert(vertex);
            vertex.position = new Vector3(rect.xMax, rect.yMax);
            vertex.uv0 = new Vector2(1f, 1f);
            vh.AddVert(vertex);
            vertex.position = new Vector3(rect.xMax, rect.yMin);
            vertex.uv0 = new Vector2(1f, 0f);
            vh.AddVert(vertex);
            vh.AddTriangle(0, 1, 2);
            vh.AddTriangle(2, 3, 0);
        }

        void EnsureMaterial()
        {
            if (instanceMaterial != null)
            {
                return;
            }

            var shader = Resources.Load<Shader>("KeshipinXr/UiGlass");
            if (shader == null)
            {
                shader = Shader.Find("UI/Default");
            }

            instanceMaterial = new Material(shader);
        }

        void ApplyShape()
        {
            if (instanceMaterial == null)
            {
                return;
            }

            var rect = rectTransform.rect;
            instanceMaterial.SetFloat("_Shape", (float)shape);
            instanceMaterial.SetFloat("_Corner", corner);
            instanceMaterial.SetFloat("_Exponent", 4.6f);
            instanceMaterial.SetFloat("_Rim", rim * lens);
            instanceMaterial.SetFloat("_Press", press);
            instanceMaterial.SetVector("_Size", new Vector4(Mathf.Max(rect.width, 1f), Mathf.Max(rect.height, 1f), 0f, 0f));
        }

        protected override void OnRectTransformDimensionsChange()
        {
            base.OnRectTransformDimensionsChange();
            ApplyShape();
        }
    }
}
