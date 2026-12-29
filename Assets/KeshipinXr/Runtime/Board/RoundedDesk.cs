using System.Collections.Generic;
using UnityEngine;

namespace KeshipinXr
{
    /// <summary>A 60 x 40 cm school desk. The top keeps the battle rectangle and rounds the corners.</summary>
    public static class RoundedDesk
    {
        public const float Thickness = 0.04f;
        public const float CornerRadius = 0.02f;
        public const float EdgeMargin = 0.02f;
        public const float TopAboveFloor = 0.73f;
        public const float TopWidth = BoardFrame.WidthMeters + EdgeMargin * 2f;
        public const float TopDepth = BoardFrame.DepthMeters + EdgeMargin * 2f;
        const int CornerSegments = 6;

        public static GameObject CreateTop(Transform parent, Material material)
        {
            var go = new GameObject("DeskStage");
            go.transform.SetParent(parent, false);
            var filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = TopMesh();
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            return go;
        }

        public static GameObject CreateLegs(Transform parent, ClassroomLook look)
        {
            var root = new GameObject("DeskLegs");
            root.transform.SetParent(parent, false);
            var apronY = -Thickness - 0.018f;
            Box(root.transform, "Apron", new Vector3(0f, apronY, 0f), new Vector3(TopWidth - 0.04f, 0.03f, TopDepth - 0.04f), look.Leg);
            Box(root.transform, "Tray", new Vector3(0f, -0.11f, 0.01f), new Vector3(TopWidth - 0.1f, 0.02f, TopDepth - 0.08f), look.Leg);
            Box(root.transform, "TrayFront", new Vector3(0f, -0.07f, TopDepth * 0.5f - 0.06f), new Vector3(TopWidth - 0.1f, 0.08f, 0.012f), look.Leg);

            var legX = TopWidth * 0.5f - 0.04f;
            var legZ = TopDepth * 0.5f - 0.04f;
            var legBottom = -TopAboveFloor;
            var legTop = -Thickness;
            var legHeight = legTop - legBottom;
            var legCenterY = (legTop + legBottom) * 0.5f;
            foreach (var sx in new[] { -1f, 1f })
            {
                foreach (var sz in new[] { -1f, 1f })
                {
                    Box(root.transform, "Leg", new Vector3(sx * legX, legCenterY, sz * legZ), new Vector3(0.035f, legHeight, 0.035f), look.Leg);
                    Box(root.transform, "Foot", new Vector3(sx * legX, legBottom + 0.01f, sz * legZ), new Vector3(0.06f, 0.02f, 0.06f), look.Foot);
                }
            }

            return root;
        }

        public static Mesh TopMesh()
        {
            var outline = Outline(TopWidth * 0.5f, TopDepth * 0.5f, CornerRadius, CornerSegments);
            var mesh = new Mesh { name = "RoundedDeskTop" };
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            var half = Thickness * 0.5f;

            AddCap(vertices, uvs, triangles, outline, half, true);
            AddCap(vertices, uvs, triangles, outline, -half, false);
            AddSides(vertices, uvs, triangles, outline, half);

            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static List<Vector2> Outline(float halfWidth, float halfDepth, float radius, int segments)
        {
            var points = new List<Vector2>();
            AddCorner(points, new Vector2(halfWidth - radius, halfDepth - radius), radius, 0f, segments);
            AddCorner(points, new Vector2(-halfWidth + radius, halfDepth - radius), radius, 90f, segments);
            AddCorner(points, new Vector2(-halfWidth + radius, -halfDepth + radius), radius, 180f, segments);
            AddCorner(points, new Vector2(halfWidth - radius, -halfDepth + radius), radius, 270f, segments);
            return points;
        }

        static void AddCorner(List<Vector2> points, Vector2 center, float radius, float startDegrees, int segments)
        {
            for (var i = 0; i <= segments; i++)
            {
                var angle = (startDegrees + 90f * i / segments) * Mathf.Deg2Rad;
                points.Add(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius);
            }
        }

        static void AddCap(List<Vector3> vertices, List<Vector2> uvs, List<int> triangles, List<Vector2> outline, float y, bool top)
        {
            var start = vertices.Count;
            vertices.Add(new Vector3(0f, y, 0f));
            uvs.Add(new Vector2(0.5f, 0.5f));
            foreach (var point in outline)
            {
                vertices.Add(new Vector3(point.x, y, point.y));
                uvs.Add(new Vector2(point.x / TopWidth + 0.5f, point.y / TopDepth + 0.5f));
            }

            for (var i = 0; i < outline.Count; i++)
            {
                var a = start + 1 + i;
                var b = start + 1 + (i + 1) % outline.Count;
                if (top)
                {
                    triangles.Add(start);
                    triangles.Add(b);
                    triangles.Add(a);
                }
                else
                {
                    triangles.Add(start);
                    triangles.Add(a);
                    triangles.Add(b);
                }
            }
        }

        static void AddSides(List<Vector3> vertices, List<Vector2> uvs, List<int> triangles, List<Vector2> outline, float half)
        {
            for (var i = 0; i < outline.Count; i++)
            {
                var a = outline[i];
                var b = outline[(i + 1) % outline.Count];
                var start = vertices.Count;
                vertices.Add(new Vector3(a.x, half, a.y));
                vertices.Add(new Vector3(b.x, half, b.y));
                vertices.Add(new Vector3(b.x, -half, b.y));
                vertices.Add(new Vector3(a.x, -half, a.y));
                uvs.Add(new Vector2(0f, 1f));
                uvs.Add(new Vector2(1f, 1f));
                uvs.Add(new Vector2(1f, 0f));
                uvs.Add(new Vector2(0f, 0f));
                triangles.Add(start);
                triangles.Add(start + 1);
                triangles.Add(start + 2);
                triangles.Add(start);
                triangles.Add(start + 2);
                triangles.Add(start + 3);
            }
        }

        static void Box(Transform parent, string name, Vector3 localPosition, Vector3 size, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = size;
            Object.Destroy(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = material;
        }
    }
}
