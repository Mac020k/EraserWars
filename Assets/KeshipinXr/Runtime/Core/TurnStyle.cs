using UnityEngine;

namespace KeshipinXr
{
    /// <summary>One accent per side (0 player, 1 CPU), shared by the sleeve, HUD, arrow, and turn marker.</summary>
    public static class TurnStyle
    {
        static readonly Color[] accents =
        {
            new Color(1f, 0.40f, 0.33f),
            new Color(0.38f, 0.78f, 1f)
        };

        public static Color Accent(int side)
        {
            return accents[side];
        }
    }
}
