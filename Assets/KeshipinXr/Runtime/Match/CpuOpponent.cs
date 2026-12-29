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
            BeginTurn(cpu, player, obstacles, ice, null, board);
        }

        public void BeginTurn(XrEraser cpu, XrEraser player, IReadOnlyList<DeskObstacleActor> obstacles, IceFieldController ice, BouncePadController bounce, BoardFrame board)
        {
            var blocks = new List<Footprint>(obstacles.Count);
            for (var i = 0; i < obstacles.Count; i++)
            {
                blocks.Add(obstacles[i].FootprintOn(board));
            }

            var plan = CpuShotPlan.Choose(cpu.FootprintOn(board), player.FootprintOn(board), blocks, ice, bounce, cpu.Heavy, player.Heavy);
            var shot = plan.Draw(Random.value, Random.value);
            shot.EraserIndex = cpu.Index;
            Shot = shot;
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
