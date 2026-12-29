using UnityEngine;

namespace KeshipinXr
{
    public sealed class BoardFrame
    {
        public const float WidthMeters = 0.60f;
        public const float DepthMeters = 0.40f;

        public Vector3 Origin { get; private set; }
        public Quaternion Rotation { get; private set; }
        public bool Locked { get; private set; }

        public Vector3 Right => Rotation * Vector3.right;
        public Vector3 Up => Rotation * Vector3.up;
        public Vector3 Forward => Rotation * Vector3.forward;

        public void Lock(Vector3 origin, Quaternion rotation)
        {
            Origin = origin;
            Rotation = rotation;
            Locked = true;
        }

        public void Unlock()
        {
            Locked = false;
        }

        public Vector3 ToWorld(Vector3 local)
        {
            return Origin + Rotation * local;
        }

        public Vector3 ToLocal(Vector3 world)
        {
            return Quaternion.Inverse(Rotation) * (world - Origin);
        }

        public Vector3 DirectionToWorld(Vector3 localDirection)
        {
            return Rotation * localDirection;
        }

        public Vector3 DirectionToLocal(Vector3 worldDirection)
        {
            return Quaternion.Inverse(Rotation) * worldDirection;
        }

        public bool ContainsLocal(Vector3 local, float margin = 0f)
        {
            return Mathf.Abs(local.x) <= WidthMeters * 0.5f + margin
                && Mathf.Abs(local.z) <= DepthMeters * 0.5f + margin;
        }

        /// <summary>Distance from a point on the board to the edge along a unit direction.</summary>
        public static float RoomAlong(Vector2 from, Vector2 direction)
        {
            var x = Mathf.Abs(direction.x) < 0.0001f ? float.MaxValue : (WidthMeters * 0.5f - from.x * Mathf.Sign(direction.x)) / Mathf.Abs(direction.x);
            var z = Mathf.Abs(direction.y) < 0.0001f ? float.MaxValue : (DepthMeters * 0.5f - from.y * Mathf.Sign(direction.y)) / Mathf.Abs(direction.y);
            return Mathf.Max(0f, Mathf.Min(x, z));
        }

        public static Quaternion RotationFromCorners(Vector3 first, Vector3 second, Vector3 planeUp)
        {
            var along = second - first;
            along = Vector3.ProjectOnPlane(along, planeUp);
            if (along.sqrMagnitude < 0.0001f)
            {
                along = Vector3.ProjectOnPlane(Vector3.right, planeUp);
            }

            along.Normalize();
            var forward = Vector3.Cross(planeUp, along).normalized;
            if (forward.sqrMagnitude < 0.0001f)
            {
                forward = Vector3.forward;
            }

            return Quaternion.LookRotation(forward, planeUp);
        }
    }
}
