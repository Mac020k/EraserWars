using System;
using UnityEngine;

namespace KeshipinXr
{
    /// <summary>A press that began on the watch face and is still held, in metres on the watch plane. The watch holds no WatchSlide while idle.</summary>
    public readonly struct WatchSlide
    {
        /// <summary>From here to CommitMetres the icon on that side brightens, but the target is still the settings.</summary>
        public const float StartMetres = 0.012f;
        public const float CommitMetres = 0.020f;

        /// <summary>How far back inside CommitMetres the pointer must come before a chosen side is dropped.</summary>
        public const float ReturnMetres = 0.004f;

        /// <summary>Distance from the centre of the face at which the press ends by itself.</summary>
        public const float LeaveMetres = 0.060f;

        public readonly Vector2 StartLocal;
        public readonly Vector2 CurrentLocal;
        public readonly WatchSlideTarget Target;

        WatchSlide(Vector2 startLocal, Vector2 currentLocal, WatchSlideTarget target)
        {
            StartLocal = startLocal;
            CurrentLocal = currentLocal;
            Target = target;
        }

        public bool LeftFace => CurrentLocal.magnitude > LeaveMetres;

        /// <summary>-1 to 1. Zero until StartMetres, and full at CommitMetres.</summary>
        public float Lean => Mathf.Sign(Offset) * Mathf.InverseLerp(StartMetres, CommitMetres, Mathf.Abs(Offset));

        float Offset => CurrentLocal.x - StartLocal.x;

        public static WatchSlide Begin(Vector2 local)
        {
            return new WatchSlide(local, local, WatchSlideTarget.Settings);
        }

        public WatchSlide MoveTo(Vector2 local)
        {
            return new WatchSlide(StartLocal, local, TargetAt(local.x - StartLocal.x));
        }

        WatchSlideTarget TargetAt(float offset)
        {
            if (offset <= -CommitMetres)
            {
                return WatchSlideTarget.HowTo;
            }

            if (offset >= CommitMetres)
            {
                return WatchSlideTarget.Board;
            }

            const float keep = CommitMetres - ReturnMetres;
            switch (Target)
            {
                case WatchSlideTarget.Settings:
                    return WatchSlideTarget.Settings;
                case WatchSlideTarget.HowTo:
                    return offset <= -keep ? WatchSlideTarget.HowTo : WatchSlideTarget.Settings;
                case WatchSlideTarget.Board:
                    return offset >= keep ? WatchSlideTarget.Board : WatchSlideTarget.Settings;
                default:
                    throw new ArgumentOutOfRangeException(nameof(Target), Target, null);
            }
        }
    }
}
