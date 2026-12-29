using System.Collections.Generic;
using UnityEngine;

namespace KeshipinXr
{
    /// <summary>
    /// The power range the CPU draws from. Distances are metres of free desk slide, the same unit as shot power.
    /// </summary>
    public struct CpuShotPlan
    {
        const float SafetyMargin = 0.01f;
        const float SafetyShare = 0.1f;
        const float EasyChance = 0.8f;
        const float HardChance = 0.5f;
        const float SofterPush = 0.9f;
        const float AimErrorDegrees = 2f;
        const float EdgeKeepOut = 0.03f;
        const float SweepLimit = 0.75f;
        const int CentredAim = 12;
        const int WidestAim = 88;
        const int AimStep = 4;

        /// <summary>Slide spent before touching the opponent.</summary>
        public float Gap;

        /// <summary>Slide the opponent needs to leave the board in the direction it gets pushed.</summary>
        public float EdgeRoom;

        /// <summary>Whether one shot can reliably knock the opponent off.</summary>
        public bool CanKnockOff;

        /// <summary>Predicted power that just knocks the opponent off.</summary>
        public float KnockOffDistance;
        public float MinDistance;
        public float MaxDistance;
        public Vector2 Direction;

        /// <summary>Builds the range from the gap, the room behind the opponent, and whether the knock-off is in reach.</summary>
        /// <param name="transfer">Share of the remaining slide the hit hands over.</param>
        /// <param name="safeDistance">Strongest shot that keeps the CPU on the board.</param>
        public static CpuShotPlan For(float gap, float edgeRoom, float transfer, float safeDistance)
        {
            var strongest = Mathf.Min(ShotPhysics.MaxSlide, safeDistance);
            var plan = new CpuShotPlan { Gap = gap, EdgeRoom = edgeRoom, KnockOffDistance = gap + edgeRoom / transfer };
            var reliable = gap + (edgeRoom * (1f + SafetyShare) + SafetyMargin) / transfer;
            plan.CanKnockOff = reliable <= strongest;
            if (!plan.CanKnockOff)
            {
                plan.MaxDistance = strongest;
                plan.MinDistance = strongest * SofterPush;
                return plan;
            }

            var chance = Mathf.Lerp(EasyChance, HardChance, reliable / ShotPhysics.MaxSlide);
            var softestHit = Mathf.Lerp(gap, plan.KnockOffDistance, 0.25f);
            plan.MaxDistance = reliable;
            plan.MinDistance = Mathf.Max(softestHit, reliable - (reliable - plan.KnockOffDistance) / chance);
            return plan;
        }

        /// <summary>Picks one shot from the plan. Both inputs are 0 to 1: where it falls in the power range, and in the aim error.</summary>
        public ShotCommand Draw(float power, float aim)
        {
            var direction = Turn(Direction, Mathf.Lerp(-AimErrorDegrees, AimErrorDegrees, aim) * Mathf.Deg2Rad);
            return new ShotCommand
            {
                LocalDirection = new Vector3(direction.x, 0f, direction.y),
                Power01 = ShotPhysics.PowerForDistance(Mathf.Lerp(MinDistance, MaxDistance, power)),
                Kind = ShotKind.Flick
            };
        }

        /// <summary>
        /// Takes the easiest knock-off near the opponent's centre, or pushes it. Aims wider only when obstacles hide the opponent, and moves closer when nothing hits.
        /// </summary>
        public static CpuShotPlan Choose(Footprint cpu, Footprint player, IReadOnlyList<Footprint> obstacles, IceFieldController ice)
        {
            return Choose(cpu, player, obstacles, ice, null, false, false);
        }

        public static CpuShotPlan Choose(Footprint cpu, Footprint player, IReadOnlyList<Footprint> obstacles, IceFieldController ice, BouncePadController bounce, bool cpuHeavy, bool playerHeavy)
        {
            var straight = (player.Centre - cpu.Centre).normalized;
            CpuShotPlan? knockOff = null;
            CpuShotPlan? push = null;
            CpuShotPlan? approach = null;
            var nearest = float.MaxValue;
            for (var i = 0; i <= WidestAim / AimStep * 2; i++)
            {
                var turn = (i + 1) / 2 * AimStep * (i % 2 == 0 ? 1 : -1);
                if (push.HasValue && Mathf.Abs(turn) > CentredAim)
                {
                    break;
                }

                var direction = Turn(straight, turn * Mathf.Deg2Rad);
                var clear = ClearTravel(cpu, obstacles, direction);
                var previewTravel = ShotPhysics.TravelToContact(cpu, player, direction, Mathf.Min(clear, SweepLimit));
                var contactGuess = cpu.Centre + direction * (float.IsPositiveInfinity(previewTravel) ? 0f : previewTravel);
                var restitution = bounce != null ? bounce.RestitutionAt(contactGuess) : ShotPhysics.EraserRestitution;
                if (ShotPhysics.TryForecast(cpu, player, direction, Mathf.Min(clear, SweepLimit), restitution, cpuHeavy ? MagicCard.HeavySpeed : 1f, playerHeavy ? MagicCard.HeavySpeed : 1f, out var hit))
                {
                    restitution = bounce != null ? bounce.RestitutionAt(hit.Contact) : ShotPhysics.EraserRestitution;
                    if (!Mathf.Approximately(restitution, bounce != null ? bounce.RestitutionAt(contactGuess) : ShotPhysics.EraserRestitution))
                    {
                        ShotPhysics.TryForecast(cpu, player, direction, Mathf.Min(clear, SweepLimit), restitution, cpuHeavy ? MagicCard.HeavySpeed : 1f, playerHeavy ? MagicCard.HeavySpeed : 1f, out hit);
                    }

                    var plan = ForHit(cpu, direction, hit, ice);
                    push ??= plan;
                    if (plan.CanKnockOff && (!knockOff.HasValue || plan.MaxDistance < knockOff.Value.MaxDistance))
                    {
                        knockOff = plan;
                    }

                    continue;
                }

                var travel = Mathf.Max(0.02f, Mathf.Min(clear, BoardFrame.RoomAlong(cpu.Centre, direction)) - EdgeKeepOut);
                var left = Vector2.Distance(cpu.Centre + direction * travel, player.Centre);
                if (left < nearest)
                {
                    nearest = left;
                    approach = Approach(ice.SlideFor(travel, cpu.Centre, direction), direction);
                }
            }

            return knockOff ?? push ?? approach.Value;
        }

        static CpuShotPlan Approach(float slide, Vector2 direction)
        {
            var distance = Mathf.Min(ShotPhysics.MaxSlide, slide);
            return new CpuShotPlan
            {
                Direction = direction,
                Gap = float.PositiveInfinity,
                KnockOffDistance = float.PositiveInfinity,
                MinDistance = distance * SofterPush,
                MaxDistance = distance
            };
        }

        static CpuShotPlan ForHit(Footprint cpu, Vector2 direction, HitForecast hit, IceFieldController ice)
        {
            var push = hit.TargetVelocity.normalized;
            var rebound = hit.StrikerVelocity.normalized;
            var gap = ice.SlideFor(hit.Travel, cpu.Centre, direction);
            var edgeRoom = ice.SlideFor(BoardFrame.RoomAlong(hit.Target.Centre, push), hit.Target.Centre, push);
            var reboundRoom = Mathf.Max(0f, BoardFrame.RoomAlong(hit.StrikerCentre, rebound) - EdgeKeepOut);
            var safe = gap + ice.SlideFor(reboundRoom, hit.StrikerCentre, rebound) / Mathf.Max(0.0001f, hit.StrikerVelocity.sqrMagnitude);
            var plan = For(gap, edgeRoom, hit.Transfer, safe);
            plan.Direction = direction;
            return plan;
        }

        static float ClearTravel(Footprint cpu, IReadOnlyList<Footprint> obstacles, Vector2 direction)
        {
            var clear = float.PositiveInfinity;
            for (var i = 0; i < obstacles.Count; i++)
            {
                clear = Mathf.Min(clear, ShotPhysics.TravelToContact(cpu, obstacles[i], direction, SweepLimit));
            }

            return clear;
        }

        static Vector2 Turn(Vector2 direction, float radians)
        {
            var cos = Mathf.Cos(radians);
            var sin = Mathf.Sin(radians);
            return new Vector2(direction.x * cos - direction.y * sin, direction.x * sin + direction.y * cos);
        }
    }
}
