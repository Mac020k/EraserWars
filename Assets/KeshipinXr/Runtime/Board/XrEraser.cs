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

        Renderer visualRenderer;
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

            var visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visual.name = "Visual";
            visual.transform.SetParent(transform, false);
            visual.transform.localScale = new Vector3(Length, Height, Width);
            Destroy(visual.GetComponent<Collider>());
            Visual = visual.transform;
            visualRestScale = Visual.localScale;
            visualRenderer = visual.GetComponent<Renderer>();
            visualRenderer.sharedMaterial = XrMaterials.CreateLit(color);
            block = new MaterialPropertyBlock();

            Trail = gameObject.AddComponent<TrailRenderer>();
            Trail.time = 0.16f;
            Trail.minVertexDistance = 0.004f;
            Trail.widthMultiplier = 0.012f;
            Trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
            Trail.emitting = false;
            Trail.sharedMaterial = XrMaterials.CreateUnlit(color);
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

        public void Flash(float strength, bool reduceFlash, Color color)
        {
            flashUntil = Time.unscaledTime + 0.08f;
            var flashColor = reduceFlash ? Color.Lerp(BaseColor, color, 0.45f) : Color.Lerp(BaseColor, Color.white, strength);
            visualRenderer.GetPropertyBlock(block);
            block.SetColor("_BaseColor", flashColor);
            block.SetColor("_Color", flashColor);
            visualRenderer.SetPropertyBlock(block);
        }

        public void Squash(Vector3 worldNormal, float amount)
        {
            squashUntil = Time.unscaledTime + 0.12f;
            squashAxis = transform.InverseTransformDirection(worldNormal).normalized;
        }

        public void ApplySurface()
        {
            box.sharedMaterial = OnIce ? iceMaterial : deskMaterial;
            Trail.startColor = OnIce ? new Color(0.7f, 0.9f, 1f, 0.8f) : BaseColor;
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
                visualRenderer.GetPropertyBlock(block);
                block.SetColor("_BaseColor", BaseColor);
                block.SetColor("_Color", BaseColor);
                visualRenderer.SetPropertyBlock(block);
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
            Trail.emitting = speed > 0.18f;
            if (OnIce && speed > 0.05f)
            {
                Visual.localPosition = Vector3.Lerp(Visual.localPosition, Body.linearVelocity.normalized * 0.004f * iceBoost, 0.35f);
            }
            else
            {
                Visual.localPosition = Vector3.Lerp(Visual.localPosition, Vector3.zero, 0.4f);
            }
        }
    }

    public static class XrMaterials
    {
        public static Material CreateLit(Color color)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }

            if (shader == null)
            {
                shader = Shader.Find("Unlit/Color");
            }

            var material = new Material(shader);
            material.color = color;
            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
            }

            return material;
        }

        public static Material CreateUnlit(Color color)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Unlit/Color");
            }

            var material = new Material(shader);
            material.color = color;
            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
            }

            return material;
        }

        public static Material CreateOcclusion()
        {
            var material = CreateUnlit(new Color(0f, 0f, 0f, 0.02f));
            material.SetInt("_ZWrite", 1);
            return material;
        }
    }
}
