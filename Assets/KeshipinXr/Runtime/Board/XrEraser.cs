using UnityEngine;

namespace KeshipinXr
{
    public sealed class XrEraser : MonoBehaviour
    {
        public const float Length = 0.043f;
        public const float Height = 0.011f;
        public const float Width = 0.017f;

        public Rigidbody Body { get; private set; }
        public Transform Visual { get; private set; }
        public TrailRenderer Trail { get; private set; }
        public int Index { get; set; }
        public bool Fallen { get; private set; }
        public bool OnIce { get; set; }
        public Color BaseColor { get; private set; }

        Renderer[] visualRenderers;
        Color[] restColors;
        MaterialPropertyBlock block;
        Vector3 visualRestScale;
        float flashUntil;
        float squashUntil;
        float hitstopUntil;
        Vector3 squashAxis = Vector3.forward;
        PhysicsMaterial deskMaterial;
        PhysicsMaterial iceMaterial;
        BoxCollider box;

        public void Build(int index, Color color, PhysicsMaterial desk, PhysicsMaterial ice)
        {
            Index = index;
            BaseColor = color;
            deskMaterial = desk;
            iceMaterial = ice;
            Body = gameObject.AddComponent<Rigidbody>();
            Body.mass = 0.02f;
            Body.linearDamping = 0.85f;
            Body.angularDamping = 0.8f;
            Body.interpolation = RigidbodyInterpolation.Interpolate;
            Body.collisionDetectionMode = CollisionDetectionMode.Continuous;
            box = gameObject.AddComponent<BoxCollider>();
            box.size = new Vector3(Length, Height, Width);
            box.sharedMaterial = deskMaterial;

            var model = XrVisuals.Instantiate(XrVisuals.Eraser, transform);
            if (model != null)
            {
                Visual = model.transform;
                XrMaterials.PaintEraser(model, color);
            }
            else
            {
                var visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
                visual.name = "Visual";
                visual.transform.SetParent(transform, false);
                visual.transform.localScale = new Vector3(Length, Height, Width);
                Destroy(visual.GetComponent<Collider>());
                visual.GetComponent<Renderer>().sharedMaterial = XrMaterials.CreateLit(color);
                Visual = visual.transform;
            }

            visualRestScale = Visual.localScale;
            visualRenderers = Visual.GetComponentsInChildren<Renderer>(true);
            restColors = new Color[visualRenderers.Length];
            for (var i = 0; i < visualRenderers.Length; i++)
            {
                restColors[i] = ReadColor(visualRenderers[i]);
            }

            block = new MaterialPropertyBlock();

            var trailGo = new GameObject("Trail");
            trailGo.transform.SetParent(transform, false);
            trailGo.transform.localPosition = new Vector3(0f, -Height * 0.3f, 0f);
            Trail = trailGo.AddComponent<TrailRenderer>();
            Trail.time = 0.5f;
            Trail.minVertexDistance = 0.004f;
            Trail.widthMultiplier = 0.02f;
            Trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0.2f);
            Trail.emitting = false;
            Trail.sharedMaterial = XrMaterials.CreateEffect(Color.white);
            Trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        public void ResetPose(Vector3 world, Quaternion rotation)
        {
            Fallen = false;
            OnIce = false;
            gameObject.SetActive(true);
            Body.isKinematic = false;
            Body.linearVelocity = Vector3.zero;
            Body.angularVelocity = Vector3.zero;
            transform.SetPositionAndRotation(world, rotation);
            Visual.localScale = visualRestScale;
            Visual.localPosition = Vector3.zero;
            Trail.Clear();
            Trail.emitting = false;
            ApplySurface();
        }

        public void ApplyShot(ShotCommand command, BoardFrame board, float strength)
        {
            var direction = board.DirectionToWorld(command.LocalDirection);
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f)
            {
                direction = board.Forward;
            }

            direction.Normalize();
            var impulse = direction * Mathf.Lerp(0.006f, 0.026f, Mathf.Clamp01(command.Power01 * strength));
            var contact = board.ToWorld(command.LocalContact);
            Body.AddForceAtPosition(impulse, contact, ForceMode.Impulse);
            Trail.Clear();
        }

        public void MarkFallen()
        {
            Fallen = true;
            Trail.emitting = false;
        }

        public void SetHeldPreview(Vector3 world, float pull01, Vector3 pullDir)
        {
            Body.isKinematic = true;
            transform.position = world;
            var stretch = 1f + pull01 * 0.28f;
            var squash = 1f / Mathf.Sqrt(stretch);
            Visual.localScale = new Vector3(visualRestScale.x * squash, visualRestScale.y * squash, visualRestScale.z * stretch);
            if (pullDir.sqrMagnitude > 0.0001f)
            {
                Visual.rotation = Quaternion.LookRotation(pullDir.normalized, Vector3.up);
            }
        }

        public void ReleaseHold()
        {
            Body.isKinematic = false;
            Visual.localScale = visualRestScale;
            Visual.localRotation = Quaternion.identity;
        }

        public void SetChargePreview(float charge01)
        {
            var scale = 1f - charge01 * 0.08f;
            Visual.localScale = visualRestScale * scale;
        }

        public void BeginHitstop(float seconds)
        {
            hitstopUntil = Mathf.Max(hitstopUntil, Time.unscaledTime + Mathf.Min(0.15f, seconds));
            Trail.emitting = false;
        }

        public bool InHitstop => Time.unscaledTime < hitstopUntil;
        public bool Flashing => Time.unscaledTime < flashUntil;

        public void Flash(float strength, bool reduceFlash, Color color)
        {
            flashUntil = Time.unscaledTime + 0.08f;
            for (var i = 0; i < visualRenderers.Length; i++)
            {
                var flashColor = reduceFlash ? Color.Lerp(restColors[i], color, 0.45f) : Color.Lerp(restColors[i], Color.white, strength);
                visualRenderers[i].GetPropertyBlock(block);
                block.SetColor("_BaseColor", flashColor);
                visualRenderers[i].SetPropertyBlock(block);
            }
        }

        public void Squash(Vector3 worldNormal, float amount)
        {
            squashUntil = Time.unscaledTime + 0.12f;
            squashAxis = transform.InverseTransformDirection(worldNormal).normalized;
        }

        public void ApplySurface()
        {
            box.sharedMaterial = OnIce ? iceMaterial : deskMaterial;
            Trail.startColor = OnIce ? new Color(0.7f, 0.9f, 1f, 0.8f) : XrPalette.TrailPink;
            Trail.endColor = new Color(Trail.startColor.r, Trail.startColor.g, Trail.startColor.b, 0f);
        }

        void Update()
        {
            if (Fallen)
            {
                return;
            }

            var now = Time.unscaledTime;
            if (now >= flashUntil)
            {
                for (var i = 0; i < visualRenderers.Length; i++)
                {
                    visualRenderers[i].GetPropertyBlock(block);
                    block.SetColor("_BaseColor", restColors[i]);
                    visualRenderers[i].SetPropertyBlock(block);
                }
            }

            if (now < hitstopUntil)
            {
                return;
            }

            if (now < squashUntil)
            {
                var t = 1f - (squashUntil - now) / 0.12f;
                var amount = Mathf.Sin(t * Mathf.PI) * 0.22f;
                var axis = squashAxis.sqrMagnitude > 0.01f ? squashAxis : Vector3.forward;
                var scale = visualRestScale;
                scale += Vector3.Scale(visualRestScale, axis) * -amount;
                var ortho = 1f / Mathf.Sqrt(Mathf.Max(0.2f, 1f - amount));
                if (Mathf.Abs(axis.x) < 0.7f)
                {
                    scale.x *= ortho;
                }

                if (Mathf.Abs(axis.y) < 0.7f)
                {
                    scale.y *= ortho;
                }

                if (Mathf.Abs(axis.z) < 0.7f)
                {
                    scale.z *= ortho;
                }

                Visual.localScale = scale;
            }
            else if (!Body.isKinematic)
            {
                Visual.localScale = visualRestScale;
                Visual.localRotation = Quaternion.identity;
            }

            var speed = Body.linearVelocity.magnitude;
            var iceBoost = OnIce ? 1.12f : 1f;
            Trail.emitting = speed > 0.08f;
            if (OnIce && speed > 0.05f)
            {
                Visual.localPosition = Vector3.Lerp(Visual.localPosition, Body.linearVelocity.normalized * 0.004f * iceBoost, 0.35f);
            }
            else
            {
                Visual.localPosition = Vector3.Lerp(Visual.localPosition, Vector3.zero, 0.4f);
            }
        }

        static Color ReadColor(Renderer renderer)
        {
            return renderer.sharedMaterial.GetColor("_BaseColor");
        }
    }

    public static class XrPalette
    {
        public static readonly Color Rubber = new Color(0.95f, 0.95f, 0.93f);
        public static readonly Color SleeveRed = new Color(0.95f, 0.07f, 0.16f);
        public static readonly Color SleeveBlue = new Color(0.03f, 0.22f, 0.95f);
        public static readonly Color GhostCyan = new Color(0.12f, 0.68f, 1f, 0.38f);
        public static readonly Color WireCyan = new Color(0.25f, 0.86f, 1f, 1f);
        public static readonly Color Ice = new Color(0.45f, 0.85f, 1f, 0.7f);
        public static readonly Color TrailPink = new Color(1f, 0.42f, 0.72f, 0.9f);
        public static readonly Color ArrowPink = new Color(1f, 0.38f, 0.68f, 1f);
        public static readonly Color SparkWhite = new Color(1f, 1f, 1f, 1f);
        public static readonly Color BandYellow = new Color(0.98f, 0.82f, 0.22f, 1f);
        public static readonly Color BandStripe = new Color(0.18f, 0.12f, 0.04f, 1f);
    }

    public static class XrMaterials
    {
        static Shader surface;

        public static Material CreateLit(Color color)
        {
            var material = Create(color, false);
            material.SetFloat("_Shade", 1f);
            return material;
        }

        public static Material CreateUnlit(Color color)
        {
            return Create(color, color.a < 0.99f);
        }

        public static Material CreateEffect(Color color)
        {
            var material = Create(color, true);
            material.SetFloat("_VertexColor", 1f);
            material.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
            return material;
        }

        public static Material CreateGhost(Color color)
        {
            var material = Create(color, true);
            material.SetFloat("_Fresnel", 0.6f);
            return material;
        }

        public static Material CreateOcclusion()
        {
            var material = Create(new Color(0f, 0f, 0f, 0f), false);
            material.SetInt("_ColorMask", 0);
            material.renderQueue = 1999;
            return material;
        }

        public static void PaintEraser(GameObject model, Color sleeve)
        {
            var core = CreateLit(XrPalette.Rubber);
            var cover = CreateLit(sleeve);
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                renderer.sharedMaterial = renderer.gameObject.name == "Sleeve" ? cover : core;
            }
        }

        public static void PaintHologram(GameObject model, Color body)
        {
            var wireMaterial = CreateUnlit(XrPalette.WireCyan);
            var bodyMaterial = CreateGhost(body);
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                var wire = renderer.gameObject.name.StartsWith("Wire") || renderer.gameObject.name.StartsWith("Tick")
                    || (renderer.transform.parent != null && renderer.transform.parent.name == "Wire");
                renderer.sharedMaterial = wire ? wireMaterial : bodyMaterial;
            }
        }

        public static void PaintAll(GameObject model, Material material)
        {
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                renderer.sharedMaterial = material;
            }
        }

        public static void PaintIce(GameObject model)
        {
            var sheet = Create(XrPalette.Ice, true);
            sheet.SetFloat("_Cracks", 1f);
            var shard = CreateGhost(new Color(0.7f, 0.93f, 1f, 0.75f));
            shard.SetFloat("_Shade", 1f);
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                renderer.sharedMaterial = renderer.gameObject.name.StartsWith("Shard") ? shard : sheet;
            }
        }

        public static Material CreateStripedBand()
        {
            var material = Create(Color.white, false);
            material.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
            var texture = new Texture2D(32, 4, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Repeat;
            texture.filterMode = FilterMode.Point;
            for (var x = 0; x < texture.width; x++)
            {
                var color = (x / 4) % 2 == 0 ? XrPalette.BandYellow : XrPalette.BandStripe;
                for (var y = 0; y < texture.height; y++)
                {
                    texture.SetPixel(x, y, color);
                }
            }

            texture.Apply();
            material.mainTexture = texture;
            return material;
        }

        static Material Create(Color color, bool transparent)
        {
            if (surface == null)
            {
                surface = Resources.Load<Shader>("KeshipinXr/BoardSurface");
            }

            var material = new Material(surface);
            material.SetColor("_BaseColor", color);
            if (transparent)
            {
                material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                material.SetInt("_ZWrite", 0);
                material.renderQueue = 3000;
            }

            return material;
        }
    }
}
