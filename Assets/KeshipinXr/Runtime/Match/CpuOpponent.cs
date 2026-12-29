using UnityEngine;

namespace KeshipinXr
{
    public sealed class CpuOpponent : MonoBehaviour
    {
        public bool Telegraphing { get; private set; }
        public Vector3 AimDirection { get; private set; } = Vector3.forward;

        Transform arrow;
        float fireAt;
        ShotCommand pending;

        public void Build()
        {
            var model = XrVisuals.Instantiate(XrVisuals.CpuArrow, transform);
            if (model != null)
            {
                XrMaterials.PaintAll(model, XrMaterials.CreateUnlit(XrPalette.ArrowPink));
                arrow = model.transform;
            }
            else
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = "CpuArrow";
                go.transform.SetParent(transform, false);
                go.transform.localScale = new Vector3(0.012f, 0.004f, 0.08f);
                Destroy(go.GetComponent<Collider>());
                go.GetComponent<Renderer>().sharedMaterial = XrMaterials.CreateUnlit(XrPalette.ArrowPink);
                arrow = go.transform;
            }

            arrow.gameObject.SetActive(false);
        }

        public void BeginTurn(XrEraser cpu, XrEraser player, BoardFrame board)
        {
            pending = Plan(cpu, player, board);
            AimDirection = board.DirectionToWorld(pending.LocalDirection);
            Telegraphing = true;
            fireAt = Time.unscaledTime + 0.85f;
            if (arrow != null)
            {
                arrow.gameObject.SetActive(true);
            }

            PlaceArrow(cpu, board);
        }

        public void Follow(XrEraser cpu, BoardFrame board)
        {
            if (!Telegraphing || cpu == null)
            {
                return;
            }

            PlaceArrow(cpu, board);
        }

        public bool TryFire(out ShotCommand shot)
        {
            shot = pending;
            if (!Telegraphing || Time.unscaledTime < fireAt)
            {
                return false;
            }

            Telegraphing = false;
            arrow.gameObject.SetActive(false);
            return true;
        }

        public void Cancel()
        {
            Telegraphing = false;
            if (arrow != null)
            {
                arrow.gameObject.SetActive(false);
            }
        }

        void PlaceArrow(XrEraser cpu, BoardFrame board)
        {
            if (arrow == null)
            {
                return;
            }

            var aim = AimDirection.sqrMagnitude > 0.0001f ? AimDirection : board.Forward;
            arrow.position = cpu.transform.position + board.Up * 0.01f + aim.normalized * 0.055f;
            arrow.rotation = Quaternion.LookRotation(aim, board.Up);
        }

        static ShotCommand Plan(XrEraser cpu, XrEraser player, BoardFrame board)
        {
            var cpuLocal = board.ToLocal(cpu.transform.position);
            var playerLocal = board.ToLocal(player.transform.position);
            var toPlayer = playerLocal - cpuLocal;
            toPlayer.y = 0f;
            if (toPlayer.sqrMagnitude < 0.0001f)
            {
                toPlayer = Vector3.forward;
            }

            toPlayer.Normalize();
            var playerEdge = EdgeDistance(playerLocal);
            var cpuEdge = EdgeDistance(cpuLocal);
            var power = 0.42f + Mathf.Clamp01(1f - playerEdge / 0.2f) * 0.35f;
            if (cpuEdge < 0.06f)
            {
                power *= 0.7f;
                var inward = -new Vector3(Mathf.Sign(cpuLocal.x) * 0.35f, 0f, Mathf.Sign(cpuLocal.z) * 0.35f);
                toPlayer = (toPlayer + inward).normalized;
            }

            return new ShotCommand
            {
                LocalDirection = toPlayer,
                Power01 = Mathf.Clamp01(power),
                LocalContact = cpuLocal,
                Kind = ShotKind.Flick,
                EraserIndex = cpu.Index
            };
        }

        static float EdgeDistance(Vector3 local)
        {
            var dx = BoardFrame.WidthMeters * 0.5f - Mathf.Abs(local.x);
            var dz = BoardFrame.DepthMeters * 0.5f - Mathf.Abs(local.z);
            return Mathf.Min(dx, dz);
        }
    }
}
