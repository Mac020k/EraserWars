using UnityEngine;

namespace KeshipinXr
{
    public sealed class DeskObstacleActor : MonoBehaviour
    {
        const float MinWallHeight = 0.02f;

        public ObstacleKind Kind { get; private set; }
        public bool Held { get; private set; }

        Transform visual;
        GameObject model;
        PrimitiveType primitive;
        Vector3 restScale;
        Rigidbody body;
        float squashUntil;

        public void Build(ObstacleKind kind)
        {
            Kind = kind;
            body = gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            var collider = gameObject.AddComponent<BoxCollider>();
            Vector3 size;
            string modelName;
            PrimitiveType shape;
            switch (kind)
            {
                case ObstacleKind.Book:
                    size = new Vector3(0.12f, 0.025f, 0.085f);
                    modelName = XrVisuals.Book;
                    shape = PrimitiveType.Cube;
                    break;
                case ObstacleKind.PencilCase:
                    size = new Vector3(0.09f, 0.028f, 0.035f);
                    modelName = XrVisuals.PencilCase;
                    shape = PrimitiveType.Cube;
                    break;
                case ObstacleKind.Ruler:
                    size = new Vector3(0.16f, 0.006f, 0.022f);
                    modelName = XrVisuals.Ruler;
                    shape = PrimitiveType.Cube;
                    break;
                case ObstacleKind.Cup:
                    size = new Vector3(0.04f, 0.05f, 0.04f);
                    modelName = XrVisuals.Cup;
                    shape = PrimitiveType.Cylinder;
                    break;
                default:
                    throw new System.ArgumentOutOfRangeException(nameof(kind), kind, null);
            }

            var wall = Mathf.Max(size.y, MinWallHeight);
            collider.size = new Vector3(size.x, wall, size.z);
            collider.center = new Vector3(0f, (wall - size.y) * 0.5f, 0f);
            collider.contactOffset = 0.001f;
            collider.sharedMaterial = ShotPhysics.ObstacleMaterial;
            primitive = shape;
            model = XrVisuals.Instantiate(modelName, transform);
            if (model != null)
            {
                visual = model.transform;
            }
            else
            {
                var visualGo = GameObject.CreatePrimitive(primitive);
                visualGo.name = "Visual";
                visualGo.transform.SetParent(transform, false);
                visualGo.transform.localScale = kind == ObstacleKind.Cup
                    ? new Vector3(size.x, size.y * 0.5f, size.z)
                    : size;
                Destroy(visualGo.GetComponent<Collider>());
                visual = visualGo.transform;
            }

            restScale = visual.localScale;
            ApplyLook(ViewMode.Passthrough);
        }

        public void ApplyLook(ViewMode mode)
        {
            if (visual == null)
            {
                return;
            }

            if (model != null)
            {
                if (mode == ViewMode.Passthrough)
                {
                    XrMaterials.PaintHologram(model, XrPalette.GhostCyan);
                }
                else
                {
                    XrMaterials.PaintSolidObstacle(model, Kind);
                }

                return;
            }

            visual.GetComponent<Renderer>().sharedMaterial = mode == ViewMode.Passthrough
                ? XrMaterials.CreateGhost(XrPalette.GhostCyan)
                : XrMaterials.CreateLit(new Color(0.86f, 0.78f, 0.58f));
        }

        public void RotateOn(BoardFrame board, float degrees)
        {
            transform.rotation = Quaternion.AngleAxis(degrees, board.Up) * transform.rotation;
        }

        public void Place(Vector3 world, Quaternion rotation)
        {
            Held = false;
            transform.SetPositionAndRotation(world, rotation);
            PlayAppear();
        }

        public Footprint FootprintOn(BoardFrame board)
        {
            var local = board.ToLocal(transform.position);
            var axis = board.DirectionToLocal(transform.right);
            var size = GetComponent<BoxCollider>().size;
            return new Footprint { HalfSize = new Vector2(size.x, size.z) * 0.5f, Centre = new Vector2(local.x, local.z), Yaw = Mathf.Atan2(-axis.z, axis.x) };
        }

        public void BeginHold()
        {
            Held = true;
        }

        public void HoldAt(Vector3 world)
        {
            transform.position = world;
        }

        public void EndHold()
        {
            Held = false;
        }

        public void Bounce()
        {
            squashUntil = Time.unscaledTime + 0.1f;
        }

        void PlayAppear()
        {
            visual.localScale = restScale * 0.2f;
        }

        void Update()
        {
            if (visual == null)
            {
                return;
            }

            var target = restScale;
            if (Time.unscaledTime < squashUntil)
            {
                target = new Vector3(restScale.x * 1.08f, restScale.y * 0.82f, restScale.z * 1.08f);
            }

            visual.localScale = Vector3.LerpUnclamped(visual.localScale, target, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
        }
    }
}
