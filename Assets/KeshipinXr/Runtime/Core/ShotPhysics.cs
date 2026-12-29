using System.Collections.Generic;
using UnityEngine;

namespace KeshipinXr
{
    /// <summary>An eraser or obstacle seen from above, in board-local metres (x right, y forward) and radians of yaw.</summary>
    public struct Footprint
    {
        public Vector2 HalfSize;
        public Vector2 Centre;
        public float Yaw;

        public Vector2 LongAxis => new Vector2(Mathf.Cos(Yaw), -Mathf.Sin(Yaw));
        public Vector2 ShortAxis => new Vector2(Mathf.Sin(Yaw), Mathf.Cos(Yaw));

        public float Reach(Vector2 direction)
        {
            return Mathf.Abs(Vector2.Dot(direction, LongAxis)) * HalfSize.x + Mathf.Abs(Vector2.Dot(direction, ShortAxis)) * HalfSize.y;
        }

        public Footprint After(PlanarMotion motion, float seconds)
        {
            return new Footprint { HalfSize = HalfSize, Centre = Centre + motion.Velocity * seconds, Yaw = Yaw + motion.Spin * seconds };
        }
    }

    public struct PlanarMotion
    {
        public Vector2 Velocity;
        public float Spin;

        public Vector2 At(Vector2 arm)
        {
            return Velocity + new Vector2(arm.y, -arm.x) * Spin;
        }
    }

    public struct FootprintContact
    {
        public Vector2 Point;
        public Vector2 Normal;
        public float Depth;
    }

    /// <summary>What a straight shot does to its target, per unit of striker speed at contact.</summary>
    public struct HitForecast
    {
        public float Travel;
        public Footprint Target;
        public Vector2 TargetVelocity;
        public Vector2 StrikerVelocity;
        public Vector2 StrikerCentre;
        public Vector2 Contact;

        /// <summary>Share of the striker's remaining slide that the target receives.</summary>
        public float Transfer => TargetVelocity.sqrMagnitude;
    }

    public struct EraserHit
    {
        public XrEraser Striker;
        public XrEraser Target;
        public Vector3 WorldPoint;
        public Vector3 WorldNormal;
        public float TargetSpeed;
    }

    /// <summary>
    /// Shot power is measured in metres of free slide on the desk, so the aim preview, the CPU, and the bodies agree.
    /// </summary>
    public static class ShotPhysics
    {
        public const float MaxSlide = 0.50f;
        public const float DeskDeceleration = 4f;
        public const float IceDeceleration = 0.6f;
        public const float FixedStep = 0.005f;
        public const float EraserRestitution = 0.85f;

        const float Restitution = EraserRestitution;
        const float FaceGrip = 0.35f;
        const float RoundedEdges = 0.35f;
        const float ImpactGyration = 0.02f;
        const float SpinRadius = 0.013f;
        const float LaunchSpinPerMetre = 2f;
        const float EdgeTumble = 5f;
        const float ContactSoftness = 0.0015f;
        const float SweepStep = 0.001f;
        const float ObstacleRestitution = 0.5f;

        static PhysicsMaterial slick;
        static PhysicsMaterial bouncy;

        /// <summary>Frictionless and dead, because Step applies all braking and eraser hits itself.</summary>
        public static PhysicsMaterial SlideMaterial => slick != null ? slick : slick = CreateMaterial("KeshipinSlide", 0f, PhysicsMaterialCombine.Average);
        public static PhysicsMaterial ObstacleMaterial => bouncy != null ? bouncy : bouncy = CreateMaterial("KeshipinObstacle", ObstacleRestitution, PhysicsMaterialCombine.Maximum);

        public static void Configure()
        {
            Time.fixedDeltaTime = FixedStep;
            Physics.bounceThreshold = 0.1f;
        }

        public static float SpeedFor(float distance)
        {
            return Mathf.Sqrt(2f * DeskDeceleration * Mathf.Max(0f, distance));
        }

        public static float DistanceFor(float speed)
        {
            return speed * speed / (2f * DeskDeceleration);
        }

        public static float DistanceForPower(float power01)
        {
            return Mathf.Clamp01(power01) * MaxSlide;
        }

        public static float PowerForDistance(float distance)
        {
            return Mathf.Clamp01(distance / MaxSlide);
        }

        public static float LaunchSpin(Footprint shooter, Vector2 direction)
        {
            return LaunchSpinPerMetre * 2f * Vector2.Dot(direction, shooter.LongAxis) * Vector2.Dot(direction, shooter.ShortAxis);
        }

        /// <summary>Slides the shooter along a direction, turning as a real launch does, until it touches something.</summary>
        public static float TravelToContact(Footprint shooter, Footprint other, Vector2 direction, float limit)
        {
            const float coarse = 0.004f;
            const float fine = 0.0005f;
            var offset = other.Centre - shooter.Centre;
            var ahead = Vector2.Dot(offset, direction);
            var reach = shooter.HalfSize.magnitude + other.HalfSize.magnitude;
            var chord = reach * reach - (offset.sqrMagnitude - ahead * ahead);
            if (chord <= 0f)
            {
                return float.PositiveInfinity;
            }

            // Bounding circles only overlap on this stretch, so the sweep skips the rest.
            var half = Mathf.Sqrt(chord);
            var end = Mathf.Min(limit, ahead + half);
            var perMetre = new PlanarMotion { Velocity = direction, Spin = LaunchSpin(shooter, direction) };
            for (var travel = Mathf.Max(0f, ahead - half); travel <= end; travel += coarse)
            {
                if (!TryContact(shooter.After(perMetre, travel), other, out _))
                {
                    continue;
                }

                while (travel > 0f && TryContact(shooter.After(perMetre, travel - fine), other, out _))
                {
                    travel -= fine;
                }

                return Mathf.Max(0f, travel);
            }

            return float.PositiveInfinity;
        }

        public static bool TryForecast(Footprint shooter, Footprint target, Vector2 direction, float limit, out HitForecast forecast)
        {
            return TryForecast(shooter, target, direction, limit, EraserRestitution, 1f, 1f, out forecast);
        }

        public static bool TryForecast(Footprint shooter, Footprint target, Vector2 direction, float limit, float restitution, float strikerSpeedScale, float targetSpeedScale, out HitForecast forecast)
        {
            forecast = new HitForecast { Travel = TravelToContact(shooter, target, direction, limit), Target = target };
            if (float.IsPositiveInfinity(forecast.Travel))
            {
                return false;
            }

            var striking = new PlanarMotion { Velocity = direction, Spin = LaunchSpin(shooter, direction) };
            var struck = new PlanarMotion();
            var striker = shooter.After(striking, forecast.Travel);
            if (!TryContact(striker, target, out var contact) || Resolve(contact, striker, target, ref striking, ref struck, restitution) <= 0f)
            {
                return false;
            }

            striking.Velocity *= strikerSpeedScale;
            struck.Velocity *= targetSpeedScale;
            forecast.TargetVelocity = struck.Velocity;
            forecast.StrikerVelocity = striking.Velocity;
            forecast.StrikerCentre = striker.Centre;
            forecast.Contact = contact.Point;
            return true;
        }

        public static bool TryContact(Footprint a, Footprint b, out FootprintContact contact)
        {
            contact = new FootprintContact { Depth = float.MaxValue };
            var offset = b.Centre - a.Centre;
            var faceOnA = true;
            for (var i = 0; i < 4; i++)
            {
                var owner = i < 2 ? a : b;
                var axis = i % 2 == 0 ? owner.LongAxis : owner.ShortAxis;
                var along = Vector2.Dot(offset, axis);
                var depth = a.Reach(axis) + b.Reach(axis) - Mathf.Abs(along);
                if (depth <= 0f)
                {
                    return false;
                }

                if (depth < contact.Depth)
                {
                    contact.Depth = depth;
                    contact.Normal = along < 0f ? -axis : axis;
                    faceOnA = i < 2;
                }
            }

            contact.Point = faceOnA
                ? ContactPoint(a, b, contact.Normal, contact.Depth)
                : ContactPoint(b, a, -contact.Normal, contact.Depth);
            return true;
        }

        /// <summary>Resolves one planar impulse from the current motion. Returns the closing speed, or 0 when the pair already separates.</summary>
        public static float Resolve(FootprintContact contact, Footprint striker, Footprint target, ref PlanarMotion striking, ref PlanarMotion struck)
        {
            return Resolve(contact, striker, target, ref striking, ref struck, Restitution);
        }

        public static float Resolve(FootprintContact contact, Footprint striker, Footprint target, ref PlanarMotion striking, ref PlanarMotion struck, float restitution)
        {
            var strikerArm = contact.Point - striker.Centre;
            var targetArm = contact.Point - target.Centre;
            var relative = striking.At(strikerArm) - struck.At(targetArm);
            var closing = Vector2.Dot(relative, contact.Normal);
            if (closing <= 0.001f)
            {
                return 0f;
            }

            var line = (contact.Normal * (1f - FaceGrip - RoundedEdges)
                + relative.normalized * FaceGrip
                + (target.Centre - striker.Centre).normalized * RoundedEdges).normalized;
            var strikerLever = Lever(strikerArm, line);
            var targetLever = Lever(targetArm, line);
            const float inertia = ImpactGyration * ImpactGyration;
            var impulse = (1f + restitution) * Vector2.Dot(relative, line) / (2f + (strikerLever * strikerLever + targetLever * targetLever) / inertia);
            striking.Velocity -= line * impulse;
            striking.Spin -= strikerLever * impulse / inertia;
            struck.Velocity += line * impulse;
            struck.Spin += targetLever * impulse / inertia;
            return closing;
        }

        /// <summary>Runs before each physics step, both in play and under Physics.Simulate.</summary>
        public static bool Step(IReadOnlyList<XrEraser> erasers, BoardFrame board, float dt, out EraserHit hit)
        {
            return Step(erasers, board, dt, null, out hit);
        }

        public static bool Step(IReadOnlyList<XrEraser> erasers, BoardFrame board, float dt, BouncePadController bounce, out EraserHit hit)
        {
            hit = default;
            for (var i = 0; i < erasers.Count; i++)
            {
                if (erasers[i].TickSupport(board, EdgeTumble))
                {
                    Brake(erasers[i], board, dt);
                }
            }

            return erasers.Count == 2 && erasers[0].OverBoard && erasers[1].OverBoard
                && Collide(erasers[0], erasers[1], board, dt, bounce, out hit);
        }

        static void Brake(XrEraser eraser, BoardFrame board, float dt)
        {
            var motion = eraser.MotionOn(board);
            var speed = motion.Velocity.magnitude;
            var slip = Mathf.Abs(motion.Spin) * SpinRadius;
            var total = Mathf.Sqrt(speed * speed + slip * slip);
            if (total <= 0f)
            {
                return;
            }

            var deceleration = eraser.OnIce ? IceDeceleration : DeskDeceleration;
            motion.Velocity = Vector2.MoveTowards(motion.Velocity, Vector2.zero, deceleration * dt);
            motion.Spin = Mathf.MoveTowards(motion.Spin, 0f, deceleration / SpinRadius * slip / total * dt);
            eraser.SetMotion(motion, board);
        }

        static bool Collide(XrEraser striker, XrEraser target, BoardFrame board, float dt, BouncePadController bounce, out EraserHit hit)
        {
            hit = default;
            var toTarget = target.FootprintOn(board).Centre - striker.FootprintOn(board).Centre;
            if (Vector2.Dot(striker.MotionOn(board).Velocity + target.MotionOn(board).Velocity, toTarget) < 0f)
            {
                (striker, target) = (target, striker);
            }

            var striking = striker.MotionOn(board);
            var struck = target.MotionOn(board);
            var steps = Mathf.Max(1, Mathf.CeilToInt((striking.Velocity - struck.Velocity).magnitude * dt / SweepStep));
            for (var i = 0; i <= steps; i++)
            {
                var from = striker.FootprintOn(board).After(striking, dt * i / steps);
                var to = target.FootprintOn(board).After(struck, dt * i / steps);
                if (!TryContact(from, to, out var contact))
                {
                    continue;
                }

                var restitution = bounce != null ? bounce.RestitutionAt(contact.Point) : Restitution;
                var closing = Resolve(contact, from, to, ref striking, ref struck, restitution);
                if (closing > 0f)
                {
                    if (striker.Heavy)
                    {
                        striking.Velocity *= MagicCard.HeavySpeed;
                    }

                    if (target.Heavy)
                    {
                        struck.Velocity *= MagicCard.HeavySpeed;
                    }

                    striker.SetMotion(striking, board);
                    target.SetMotion(struck, board);
                }

                var apart = contact.Normal * (contact.Depth * 0.5f);
                striker.MoveTo(from.Centre - apart, board);
                target.MoveTo(to.Centre + apart, board);
                hit = new EraserHit
                {
                    Striker = striker,
                    Target = target,
                    WorldPoint = board.ToWorld(new Vector3(contact.Point.x, XrEraser.Height * 0.5f, contact.Point.y)),
                    WorldNormal = board.DirectionToWorld(new Vector3(contact.Normal.x, 0f, contact.Normal.y)),
                    TargetSpeed = struck.Velocity.magnitude
                };
                return closing > 0.05f;
            }

            return false;
        }

        static float Lever(Vector2 arm, Vector2 line)
        {
            return arm.y * line.x - arm.x * line.y;
        }

        /// <summary>Centroid of the corners pressed into the face, blended so nearly flat hits count as flat.</summary>
        static Vector2 ContactPoint(Footprint face, Footprint corner, Vector2 normal, float deepest)
        {
            var tangent = new Vector2(-normal.y, normal.x);
            var halfWidth = face.Reach(tangent);
            var plane = face.Reach(normal);
            var weights = 0f;
            var along = 0f;
            for (var i = 0; i < 4; i++)
            {
                var point = corner.Centre - face.Centre
                    + corner.LongAxis * (i < 2 ? corner.HalfSize.x : -corner.HalfSize.x)
                    + corner.ShortAxis * (i % 2 == 0 ? corner.HalfSize.y : -corner.HalfSize.y);
                var weight = Mathf.Max(0f, plane - Vector2.Dot(point, normal) - deepest + ContactSoftness);
                weights += weight;
                along += weight * Mathf.Clamp(Vector2.Dot(point, tangent), -halfWidth, halfWidth);
            }

            return face.Centre + normal * plane + tangent * (along / weights);
        }

        static PhysicsMaterial CreateMaterial(string name, float bounciness, PhysicsMaterialCombine bounce)
        {
            return new PhysicsMaterial(name)
            {
                dynamicFriction = 0f,
                staticFriction = 0f,
                bounciness = bounciness,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounceCombine = bounce
            };
        }
    }
}
