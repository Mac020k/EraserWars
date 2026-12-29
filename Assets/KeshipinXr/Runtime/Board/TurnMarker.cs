using UnityEngine;

namespace KeshipinXr
{
    /// <summary>A colored ring on the board around the eraser whose turn it is.</summary>
    public sealed class TurnMarker : MonoBehaviour
    {
        const int Points = 48;
        const float Radius = 0.034f;

        LineRenderer ring;

        public void Build()
        {
            ring = gameObject.AddComponent<LineRenderer>();
            ring.useWorldSpace = false;
            ring.alignment = LineAlignment.TransformZ;
            ring.loop = true;
            ring.positionCount = Points;
            ring.widthMultiplier = 0.005f;
            ring.sharedMaterial = XrMaterials.CreateUnlit(Color.white);
            ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            for (var i = 0; i < Points; i++)
            {
                var angle = i * Mathf.PI * 2f / Points;
                ring.SetPosition(i, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * Radius);
            }

            Hide();
        }

        public void Show(Vector3 centre, Vector3 up, Color color, bool pulse)
        {
            gameObject.SetActive(true);
            transform.SetPositionAndRotation(centre, Quaternion.FromToRotation(Vector3.back, up));
            transform.localScale = Vector3.one * (pulse ? 1f + 0.07f * Mathf.Sin(Time.unscaledTime * 5f) : 1f);
            ring.sharedMaterial.SetColor("_BaseColor", color);
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }
    }
}
