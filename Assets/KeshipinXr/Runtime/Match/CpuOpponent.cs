using System.Collections.Generic;
using UnityEngine;

namespace KeshipinXr
{
    public sealed class CpuOpponent : MonoBehaviour
    {
        const float TelegraphSeconds = 2.5f;

        public bool Telegraphing { get; private set; }
        public float SecondsLeft { get; private set; }
        public ShotCommand Shot { get; private set; }

        public void BeginTurn(XrEraser cpu, XrEraser player, IReadOnlyList<DeskObstacleActor> obstacles, IceFieldController ice, BoardFrame board)
        {
            var blocks = new List<Footprint>(obstacles.Count);
            for (var i = 0; i < obstacles.Count; i++)
            {
                blocks.Add(obstacles[i].FootprintOn(board));
            }

            var plan = CpuShotPlan.Choose(cpu.FootprintOn(board), player.FootprintOn(board), blocks, ice);
            Shot = new ShotCommand
            {
                LocalDirection = new Vector3(plan.Direction.x, 0f, plan.Direction.y),
                Power01 = ShotPhysics.PowerForDistance(Random.Range(plan.MinDistance, plan.MaxDistance)),
                Kind = ShotKind.Flick,
                EraserIndex = cpu.Index
            };
            Telegraphing = true;
            SecondsLeft = TelegraphSeconds;
        }

        public bool Tick(float dt, out ShotCommand shot)
        {
            shot = Shot;
            SecondsLeft -= dt;
            if (!Telegraphing || SecondsLeft > 0f)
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
    }
}
