using UnityEngine;

namespace KeshipinXr
{
    public enum UiGlassKind
    {
        Regular = 0,
        Clear = 1,
        Tinted = 2,
        Plain = 3
    }

    public enum UiShape
    {
        Squircle = 0,
        Circle = 1,
        Capsule = 2
    }

    public enum UiButtonRole
    {
        Primary = 0,
        Secondary = 1,
        Destructive = 2,
        Cancel = 3
    }

    public static class UiTokens
    {
        public const float Space4 = 4f;
        public const float Space8 = 8f;
        public const float Space16 = 16f;
        public const float Space24 = 24f;
        public const float Space32 = 32f;
        public const float Hit = 60f;
        public const float IconSize = 30f;
        public const float HeaderHeight = Space16 + Hit;
        public const float ButtonHeight = 64f;
        public const float TitleSize = 36f;
        public const float HudSize = 46f;
        public const float BodySize = 22f;
        public const float ButtonText = 24f;
        public const float PressScale = 0.97f;
        public const float EaseRate = 18f;
        public const float Corner = 72f;
        public const float InnerCorner = Corner - Space32;
        public const float CaptionSize = 18f;
        public const float MetresPerUnit = 0.0008f;

        public static Color RegularFill => new Color(0.10f, 0.12f, 0.15f, 0.95f);
        public static Color ClearFill => new Color(0.75f, 0.82f, 0.9f, 0.10f);
        public static Color TintedFill => new Color(0.05f, 0.40f, 0.78f, 0.96f);
        public static Color IceFill => new Color(0.10f, 0.36f, 0.46f, 0.78f);
        public static Color IceSelectedFill => new Color(0.02f, 0.47f, 0.66f, 0.96f);
        public static Color IceSpentFill => new Color(0.13f, 0.18f, 0.22f, 0.9f);
        public static Color DestructiveFill => new Color(0.75f, 0.15f, 0.15f, 0.35f);
        public static Color DestructiveLabel => new Color(1f, 0.62f, 0.60f, 1f);
        public static Color PinnedInk => new Color(1f, 0.27f, 0.23f, 1f);
        public static Color PlainFill => new Color(0.75f, 0.82f, 0.9f, 0.08f);
        public static Color Label => new Color(1f, 1f, 1f, 1f);
        public static Color SecondaryLabel => new Color(0.82f, 0.86f, 0.90f, 1f);

        public static float TextScale = 1f;

        public static int Size(float size)
        {
            return Mathf.Max(12, Mathf.RoundToInt(size * TextScale));
        }

        public static float Rim(UiGlassKind kind)
        {
            switch (kind)
            {
                case UiGlassKind.Regular:
                    return 0.2f;
                case UiGlassKind.Clear:
                    return 0.16f;
                case UiGlassKind.Tinted:
                    return 0.24f;
                case UiGlassKind.Plain:
                    return 0f;
                default:
                    throw new System.ArgumentOutOfRangeException(nameof(kind), kind, null);
            }
        }
    }
}
