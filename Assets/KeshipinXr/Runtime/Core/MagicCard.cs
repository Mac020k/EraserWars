using System;

namespace KeshipinXr
{
    /// <summary>The four cards in the hand, left to right.</summary>
    public enum MagicCardKind
    {
        IceField = 0,
        BouncePad = 1,
        BigEraser = 2,
        SecondWind = 3
    }

    public static class MagicCard
    {
        public const int Count = 4;
        public const float GrowScale = 1.4f;
        public const float HeavySpeed = 0.7f;
        public const float WeakShot = 0.7f;

        public static readonly MagicCardKind[] Order =
        {
            MagicCardKind.IceField,
            MagicCardKind.BouncePad,
            MagicCardKind.BigEraser,
            MagicCardKind.SecondWind
        };

        public static string Id(MagicCardKind kind)
        {
            switch (kind)
            {
                case MagicCardKind.IceField:
                    return "card";
                case MagicCardKind.BouncePad:
                    return "bounce";
                case MagicCardKind.BigEraser:
                    return "grow";
                case MagicCardKind.SecondWind:
                    return "wind";
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
            }
        }

        public static bool PlacesOnDesk(MagicCardKind kind)
        {
            switch (kind)
            {
                case MagicCardKind.IceField:
                case MagicCardKind.BouncePad:
                    return true;
                case MagicCardKind.BigEraser:
                case MagicCardKind.SecondWind:
                    return false;
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
            }
        }

        public static string Title(MagicCardKind kind)
        {
            switch (kind)
            {
                case MagicCardKind.IceField:
                    return "Ice Field";
                case MagicCardKind.BouncePad:
                    return "Bounce Pad";
                case MagicCardKind.BigEraser:
                    return "Big Eraser";
                case MagicCardKind.SecondWind:
                    return "Second Wind";
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
            }
        }
    }
}
