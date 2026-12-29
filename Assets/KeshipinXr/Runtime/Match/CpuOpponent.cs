using UnityEngine;

namespace KeshipinXr
{
    public sealed class CpuOpponent : MonoBehaviour
    {
        public bool Telegraphing { get; private set; }
        public ShotCommand Shot { get; private set; }

        float fireAt;

        public void BeginTurn(XrEraser cpu, XrEraser player, BoardFrame board)
        {
            Shot = Plan(cpu, player, board);
            Telegraphing = true;
            fireAt = Time.unscaledTime + 0.85f;
        }

        public bool TryFire(out ShotCommand shot)
        {
            shot = Shot;
            if (!Telegraphing || Time.unscaledTime < fireAt)
            {
                return false;
            }

            Telegraphing = false;
            return true;
        }

        public void Cancel()
        {
            Telegraphing = false;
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
