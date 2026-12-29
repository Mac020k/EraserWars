using System.Collections.Generic;
using UnityEngine;

namespace KeshipinXr
{
    public sealed class XrEraser : MonoBehaviour
    {
        public const float Length = 0.043f;
        public const float Height = 0.011f;
        public const float Width = 0.017f;
        const int Layer = 8;
        const RigidbodyConstraints Flat = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;

        public Rigidbody Body { get; private set; }
        public Transform Visual { get; private set; }
        public TrailRenderer Trail { get; private set; }
        public int Index { get; set; }
        public bool Fallen { get; private set; }
        public bool OnIce { get; private set; }
        public bool OverBoard { get; private set; }
        public Color BaseColor { get; private set; }
        public float SizeScale { get; private set; } = 1f;
        public bool Heavy { get; private set; }
        public bool OnBounce { get; private set; }
        public float LengthNow => Length * SizeScale;
        public float WidthNow => Width * SizeScale;
        public EraserMarks Marks { get; private set; }
        bool weakLook;
        bool cubeVisual;
        Vector3 builtVisualScale;
        BoxCollider box;

        Renderer[] visualRenderers;
        Color[] restColors;
        MaterialPropertyBlock block;
        Vector3 visualRestScale;
        float charge01;
        float flashUntil;
        float hitstopUntil;
        Pulse squash;
        Pulse launch;
        Pulse hop;

        /// <summary>A short Visual-only animation along one body axis.</summary>
        struct Pulse
        {
            public Vector3 Axis;
            public float Amount;
            float start;
            float seconds;

            public Pulse(Vector3 axis, float amount, float start, float seconds)
            {
                Axis = axis;
                Amount = amount;
                this.start = start;
                this.seconds = seconds;
            }

            public float Progress => seconds <= 0f ? 1f : Mathf.Clamp01((Time.unscaledTime - start) / seconds);
        }

        public void Build(int index, Color color)
        {
            Index = index;
            BaseColor = color;
            Body = gameObject.AddComponent<Rigidbody>();
            Body.mass = 0.02f;
            Body.linearDamping = 0f;
            Body.angularDamping = 0f;
            Body.maxAngularVelocity = 100f;
            Body.maxDepenetrationVelocity = 0.3f;
            Body.interpolation = RigidbodyInterpolation.Interpolate;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            gameObject.layer = Layer;
            box = gameObject.AddComponent<BoxCollider>();
            box.size = new Vector3(Length, Height, Width);
            box.contactOffset = 0.001f;
            box.sharedMaterial = ShotPhysics.SlideMaterial;
            box.excludeLayers = 1 << Layer;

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
                cubeVisual = true;
            }

            builtVisualScale = Visual.localScale;
            visualRestScale = builtVisualScale;
            visualRenderers = Visual.GetComponentsInChildren<Renderer>(true);
            restColors = new Color[visualRenderers.Length];
            for (var i = 0; i < visualRenderers.Length; i++)
            {
                restColors[i] = ReadColor(visualRenderers[i]);
            }

            block = new MaterialPropertyBlock();
            Marks = gameObject.AddComponent<EraserMarks>();
            Marks.Bind(this);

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
            OverBoard = true;
            gameObject.SetActive(true);
            Body.isKinematic = false;
            Body.constraints = Flat;
            Body.linearVelocity = Vector3.zero;
            Body.angularVelocity = Vector3.zero;
            transform.SetPositionAndRotation(world, rotation);
            Body.position = world;
            Body.rotation = rotation;
            charge01 = 0f;
            squash = launch = hop = default;
            PoseVisual();
            Trail.Clear();
            Trail.emitting = false;
            SetOnIce(false);
            SetOnBounce(false);
            SetSizeScale(1f);
            SetHeavy(false);
            SetWeakLook(false);
            Marks.HideAll();
        }

        public void SetSizeScale(float scale)
        {
            SizeScale = scale;
            if (box != null)
            {
                box.size = new Vector3(LengthNow, Height, WidthNow);
            }

            if (Visual != null)
            {
                Visual.localScale = cubeVisual
                    ? new Vector3(LengthNow, Height, WidthNow)
                    : new Vector3(builtVisualScale.x * scale, builtVisualScale.y, builtVisualScale.z * scale);
                visualRestScale = Visual.localScale;
            }
        }

        public void SetHeavy(bool value)
        {
            Heavy = value;
        }

        public void SetOnBounce(bool value)
        {
            OnBounce = value;
        }

        public void SetWeakLook(bool value)
        {
            weakLook = value;
        }

        public void Launch(ShotCommand command, BoardFrame board)
        {
            var direction = new Vector2(command.LocalDirection.x, command.LocalDirection.z).normalized;
            var speed = ShotPhysics.SpeedFor(ShotPhysics.DistanceForPower(command.Power01));
            SetMotion(new PlanarMotion { Velocity = direction * speed, Spin = ShotPhysics.LaunchSpin(FootprintOn(board), direction) * speed }, board);
            Trail.Clear();
        }

        public Footprint FootprintOn(BoardFrame board)
        {
            var local = board.ToLocal(Body.position);
            var axis = board.DirectionToLocal(Body.rotation * Vector3.right);
            return new Footprint { HalfSize = new Vector2(LengthNow, WidthNow) * 0.5f, Centre = new Vector2(local.x, local.z), Yaw = Mathf.Atan2(-axis.z, axis.x) };
        }

        public PlanarMotion MotionOn(BoardFrame board)
        {
            var velocity = board.DirectionToLocal(Body.linearVelocity);
            return new PlanarMotion { Velocity = new Vector2(velocity.x, velocity.z), Spin = Vector3.Dot(Body.angularVelocity, board.Up) };
        }

        public void SetMotion(PlanarMotion motion, BoardFrame board)
        {
            var lift = board.DirectionToLocal(Body.linearVelocity).y;
            Body.linearVelocity = board.DirectionToWorld(new Vector3(motion.Velocity.x, lift, motion.Velocity.y));
            Body.angularVelocity = board.Up * motion.Spin;
        }

        public void MoveTo(Vector2 centre, BoardFrame board)
        {
            Body.position = board.ToWorld(new Vector3(centre.x, board.ToLocal(Body.position).y, centre.y));
        }

        /// <summary>Keeps the eraser flat while its centre is over the board, then lets it tip and tumble off the edge.</summary>
        public bool TickSupport(BoardFrame board, float tumblePerMetre)
        {
            if (Fallen || !OverBoard || !gameObject.activeSelf)
            {
                return false;
            }

            OverBoard = board.ContainsLocal(board.ToLocal(Body.position));
            if (!OverBoard)
            {
                Body.constraints = RigidbodyConstraints.None;
                Body.angularVelocity += Vector3.Cross(board.Up, Body.linearVelocity) * tumblePerMetre;
            }

            return OverBoard;
        }

        public bool Resting(BoardFrame board)
        {
            var motion = MotionOn(board);
            return OverBoard && motion.Velocity.sqrMagnitude < 0.0001f && Mathf.Abs(motion.Spin) < 0.05f;
        }

        public void MarkFallen()
        {
            Fallen = true;
            Trail.emitting = false;
        }

        /// <summary>Presses the Visual down in place while a shot is being charged. The body never moves.</summary>
        public void SetCharge(float amount01)
        {
            charge01 = amount01;
        }

        public void BeginHitstop(float seconds)
        {
            hitstopUntil = Mathf.Max(hitstopUntil, Time.unscaledTime + Mathf.Min(0.15f, seconds));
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

        /// <summary>Holds the squash at its peak for the hitstop, then springs back.</summary>
        public void Squash(Vector3 worldNormal, float amount)
        {
            squash = new Pulse(transform.InverseTransformDirection(worldNormal).normalized, amount, Mathf.Max(Time.unscaledTime, hitstopUntil - 0.06f), 0.12f);
        }

        public void StretchLaunch(float strength01)
        {
            launch = new Pulse(transform.InverseTransformDirection(Body.linearVelocity).normalized, 0.12f + 0.16f * strength01, Time.unscaledTime, 0.22f);
        }

        /// <summary>Lifts and rocks the Visual about an axis across the hit, while the body stays on the desk.</summary>
        public void Hop(Vector3 worldNormal, float strength01)
        {
            hop = new Pulse(transform.InverseTransformDirection(Vector3.Cross(Vector3.up, worldNormal)).normalized, strength01, Time.unscaledTime, 0.4f);
        }

        public void SetOnIce(bool value)
        {
            OnIce = value;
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
                    var color = restColors[i];
                    if (weakLook)
                    {
                        color = Color.Lerp(color, Color.white, 0.35f);
                    }

                    block.SetColor("_BaseColor", color);
                    visualRenderers[i].SetPropertyBlock(block);
                }
            }

            Trail.emitting = OverBoard && Body.linearVelocity.sqrMagnitude > 0.0064f;
            PoseVisual();
        }

        void PoseVisual()
        {
            var scale = new Vector3(1f + charge01 * 0.03f, 1f - charge01 * 0.12f, 1f + charge01 * 0.03f);
            var press = InHitstop ? 0.5f : squash.Progress;
            scale = Vector3.Scale(scale, Stretch(squash.Axis, -squash.Amount * 4f * press * (1f - press)));
            var settle = 1f - launch.Progress;
            scale = Vector3.Scale(scale, Stretch(launch.Axis, launch.Amount * settle * Mathf.Cos(launch.Progress * Mathf.PI * 2f)));
            Visual.localScale = Vector3.Scale(visualRestScale, scale);

            var air = Mathf.Clamp01(hop.Progress * 2f);
            var lift = 0.012f * hop.Amount * 4f * air * (1f - air);
            var rock = 14f * hop.Amount * (1f - hop.Progress) * Mathf.Sin(hop.Progress * Mathf.PI * 4f);
            Visual.localRotation = Quaternion.AngleAxis(rock, hop.Axis);
            Visual.localPosition = Vector3.up * (lift + Mathf.Abs(Mathf.Sin(rock * Mathf.Deg2Rad)) * LengthNow * 0.5f);
        }

        /// <summary>Scale that lengthens the given axis by amount and thins the others to match.</summary>
        static Vector3 Stretch(Vector3 axis, float amount)
        {
            var along = Vector3.Scale(axis, axis);
            return Vector3.one + (along - (Vector3.one - along) * 0.5f) * amount;
        }

        static Color ReadColor(Renderer renderer)
        {
            return renderer.sharedMaterial.GetColor("_BaseColor");
        }
    }

    public static class XrPalette
    {
        public static readonly Color Rubber = new Color(0.95f, 0.95f, 0.93f);
        public static readonly Color GhostCyan = new Color(0.12f, 0.68f, 1f, 0.38f);
        public static readonly Color WireCyan = new Color(0.25f, 0.86f, 1f, 1f);
        public static readonly Color Ice = new Color(0.45f, 0.85f, 1f, 0.7f);
        public static readonly Color TrailPink = new Color(1f, 0.42f, 0.72f, 0.9f);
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
                renderer.enabled = true;
                renderer.sharedMaterial = IsWire(renderer) || IsTick(renderer) ? wireMaterial : bodyMaterial;
            }
        }

        public static void PaintWatch(GameObject model)
        {
            var metal = CreateLit(new Color(0.42f, 0.45f, 0.5f));
            var strap = CreateLit(new Color(0.28f, 0.2f, 0.14f));
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                var name = renderer.gameObject.name;
                var band = name.StartsWith("Strap") || name.StartsWith("Buckle");
                renderer.sharedMaterial = band ? strap : metal;
            }
        }

        /// <summary>Gives a model or a fallback primitive the look of the real object. The hologram's wire cage is hidden.</summary>
        public static void PaintSolidObstacle(GameObject model, ObstacleKind kind)
        {
            var ink = CreateLit(new Color(0.16f, 0.12f, 0.09f));
            var parts = new List<Renderer>();
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                if (IsWire(renderer))
                {
                    renderer.enabled = false;
                }
                else if (IsTick(renderer))
                {
                    renderer.sharedMaterial = ink;
                }
                else
                {
                    parts.Add(renderer);
                }
            }

            var root = model.transform.worldToLocalMatrix;
            var bounds = BoundsIn(root, parts);
            var toUnitBox = Matrix4x4.Scale(new Vector3(1f / bounds.size.x, 1f / bounds.size.y, 1f / bounds.size.z)) * Matrix4x4.Translate(-bounds.center) * root;
            foreach (var part in parts)
            {
                var material = CreateLit(Color.white);
                material.mainTexture = ObstacleLook.Texture(kind);
                material.SetFloat("_BoxMap", 1f);
                material.SetMatrix("_BoxMatrix", toUnitBox * part.transform.localToWorldMatrix);
                part.sharedMaterial = material;
            }
        }

        static Bounds BoundsIn(Matrix4x4 root, List<Renderer> parts)
        {
            var min = Vector3.positiveInfinity;
            var max = Vector3.negativeInfinity;
            foreach (var part in parts)
            {
                var toRoot = root * part.transform.localToWorldMatrix;
                var local = part.localBounds;
                for (var i = 0; i < 8; i++)
                {
                    var side = new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1);
                    var corner = toRoot.MultiplyPoint3x4(local.center + Vector3.Scale(local.extents, side));
                    min = Vector3.Min(min, corner);
                    max = Vector3.Max(max, corner);
                }
            }

            return new Bounds((min + max) * 0.5f, max - min);
        }

        static bool IsWire(Renderer renderer)
        {
            return renderer.gameObject.name.StartsWith("Wire") || (renderer.transform.parent != null && renderer.transform.parent.name == "Wire");
        }

        static bool IsTick(Renderer renderer)
        {
            return renderer.gameObject.name.StartsWith("Tick");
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
