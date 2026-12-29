using System;
using System.Collections.Generic;
using UnityEngine;

namespace KeshipinXr
{
    /// <summary>
    /// Paints one texture per obstacle at runtime. Each texture is a 2 x 2 sheet with a tile per box side,
    /// and BoardSurface.shader picks the tile from the surface normal. All drawing is in millimetres from the centre of the side.
    /// </summary>
    public static class ObstacleLook
    {
        enum Face
        {
            Front = 0,
            Back = 1,
            Top = 2,
            Side = 3
        }

        /// <summary>Digits 0 to 9 as 3 x 5 dots, top row in the highest bits.</summary>
        static readonly int[] Digits =
        {
            0b111101101101111, 0b010110010010111, 0b111001111100111, 0b111001111001111, 0b101101111001001,
            0b111100111001111, 0b111100111101111, 0b111001001001001, 0b111101111101111, 0b111101111001111
        };

        static readonly Color Gold = new Color(0.86f, 0.68f, 0.34f);
        static readonly Color Ink = new Color(0.16f, 0.12f, 0.09f);

        static readonly Dictionary<ObstacleKind, Texture2D> textures = new Dictionary<ObstacleKind, Texture2D>();

        public static Texture2D Texture(ObstacleKind kind)
        {
            if (!textures.TryGetValue(kind, out var texture) || texture == null)
            {
                texture = Paint(kind);
                textures[kind] = texture;
            }

            return texture;
        }

        static Texture2D Paint(ObstacleKind kind)
        {
            var tile = TilePixels(kind);
            var width = tile.x * 2;
            var pixels = new Color32[width * tile.y * 2];
            var size = DeskObstacleActor.SizeOf(kind) * 1000f;
            foreach (Face face in Enum.GetValues(typeof(Face)))
            {
                var half = HalfSize(face, size);
                var left = (int)face % 2 * tile.x;
                var bottom = (int)face / 2 * tile.y;
                for (var y = 0; y < tile.y; y++)
                {
                    for (var x = 0; x < tile.x; x++)
                    {
                        var at = new Vector2(((x + 0.5f) / tile.x * 2f - 1f) * half.x, ((y + 0.5f) / tile.y * 2f - 1f) * half.y);
                        pixels[(bottom + y) * width + left + x] = Shade(kind, face, at, half);
                    }
                }
            }

            var texture = new Texture2D(width, tile.y * 2, TextureFormat.RGBA32, true) { name = kind + "Look", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        static Vector2Int TilePixels(ObstacleKind kind)
        {
            switch (kind)
            {
                case ObstacleKind.Book:
                case ObstacleKind.PencilCase:
                    return new Vector2Int(256, 256);
                case ObstacleKind.Ruler:
                    return new Vector2Int(512, 128);
                case ObstacleKind.Cup:
                    return new Vector2Int(128, 128);
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
            }
        }

        static Vector2 HalfSize(Face face, Vector3 size)
        {
            switch (face)
            {
                case Face.Front:
                case Face.Back:
                    return new Vector2(size.x, size.y) * 0.5f;
                case Face.Top:
                    return new Vector2(size.x, size.z) * 0.5f;
                case Face.Side:
                    return new Vector2(size.z, size.y) * 0.5f;
                default:
                    throw new ArgumentOutOfRangeException(nameof(face), face, null);
            }
        }

        static Color Shade(ObstacleKind kind, Face face, Vector2 at, Vector2 half)
        {
            switch (kind)
            {
                case ObstacleKind.Book:
                    return Book(face, at, half);
                case ObstacleKind.PencilCase:
                    return PencilCase(face, at, half);
                case ObstacleKind.Ruler:
                    return Ruler(face, at, half);
                case ObstacleKind.Cup:
                    return Cup(face, at, half);
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
            }
        }

        static Color Book(Face face, Vector2 at, Vector2 half)
        {
            const float board = 2.6f;
            var cloth = Tone(new Color(0.46f, 0.13f, 0.15f), 0.86f + 0.28f * Noise(at, 1.1f));
            var pages = Tone(new Color(0.95f, 0.90f, 0.78f), 0.72f + 0.42f * Noise(new Vector2(at.x * 0.04f, at.y), 2.4f));
            var onBoard = Mathf.Abs(at.y) > half.y - board;
            switch (face)
            {
                case Face.Front:
                    return onBoard ? cloth : pages;
                case Face.Side:
                    return onBoard || at.x > half.x - 3f ? cloth : pages;
                case Face.Back:
                    cloth = Color.Lerp(cloth, Gold, Mathf.Max(Line(Mathf.Abs(at.x), 46f, 0.9f), Line(Mathf.Abs(at.x), 42f, 0.4f)));
                    return Color.Lerp(cloth, Gold, Box(at, new Vector2(24f, 1.7f)));
                case Face.Top:
                    cloth = Tone(cloth, 1f - 0.35f * Line(at.y, half.y - 7f, 0.8f));
                    var art = at + new Vector2(0f, 3f);
                    var frame = new Vector2(half.x - 5f, half.y - 8f);
                    var inset = Mathf.Min(frame.x - Mathf.Abs(art.x), frame.y - Mathf.Abs(art.y));
                    cloth = Color.Lerp(cloth, Gold, Mathf.Max(Line(inset, 1f, 0.55f), Line(inset, 3f, 0.3f)));
                    cloth = Color.Lerp(cloth, Gold, Box(art, new Vector2(29f, 13f)));
                    cloth = Color.Lerp(cloth, new Color(0.96f, 0.91f, 0.79f), Box(art, new Vector2(28f, 12f)));
                    cloth = Color.Lerp(cloth, Ink, Box(art - new Vector2(0f, 4f), new Vector2(20f, 2f)));
                    return Color.Lerp(cloth, Ink, Box(art + new Vector2(0f, 4f), new Vector2(12f, 0.9f)));
                default:
                    throw new ArgumentOutOfRangeException(nameof(face), face, null);
            }
        }

        static Color PencilCase(Face face, Vector2 at, Vector2 half)
        {
            var twill = 0.5f + 0.5f * Mathf.Sin((at.x + at.y) * Mathf.PI);
            var fabric = Tone(new Color(0.20f, 0.36f, 0.62f), 0.78f + 0.16f * twill + 0.22f * Noise(at, 0.7f));
            var thread = new Color(0.95f, 0.70f, 0.34f);
            switch (face)
            {
                case Face.Front:
                case Face.Back:
                    fabric = Color.Lerp(fabric, thread, Stitch(at.x, Mathf.Abs(at.y), half.y - 5f));
                    var patch = at - new Vector2(26f, 0f);
                    fabric = Color.Lerp(fabric, Tone(new Color(0.55f, 0.34f, 0.19f), 0.85f + 0.3f * Noise(at, 0.9f)), Box(patch, new Vector2(10f, 6f)));
                    var edge = Mathf.Max(Mathf.Abs(patch.x) - 8.6f, Mathf.Abs(patch.y) - 4.6f);
                    return Color.Lerp(fabric, thread, Line(edge, 0f, 0.25f) * Dash(patch.x + patch.y));
                case Face.Side:
                    return Color.Lerp(fabric, thread, Stitch(at.x, Mathf.Abs(at.y), half.y - 5f));
                case Face.Top:
                    var end = half.x - 7f;
                    fabric = Color.Lerp(fabric, thread, Stitch(at.x, Mathf.Abs(at.y), 7f));
                    fabric = Color.Lerp(fabric, Tone(new Color(0.10f, 0.13f, 0.22f), 0.9f + 0.2f * Noise(at, 1.5f)), Box(at, new Vector2(end + 2f, 5f)));
                    var tooth = Mathf.Repeat(at.x / 2.4f + (at.y > 0f ? 0f : 0.5f), 1f) < 0.5f ? new Color(0.86f, 0.87f, 0.88f) : new Color(0.34f, 0.35f, 0.38f);
                    fabric = Color.Lerp(fabric, tooth, Box(at, new Vector2(end, 1.7f)));
                    fabric = Color.Lerp(fabric, Tone(Gold, 0.65f), Box(at - new Vector2(end - 8f, 0f), new Vector2(8f, 3f)));
                    return Color.Lerp(fabric, Gold, Box(at - new Vector2(end - 8f, 0f), new Vector2(7.3f, 2.3f)));
                default:
                    throw new ArgumentOutOfRangeException(nameof(face), face, null);
            }
        }

        static Color Ruler(Face face, Vector2 at, Vector2 half)
        {
            var wood = Tone(new Color(0.93f, 0.76f, 0.44f), 0.82f + 0.32f * Noise(new Vector2(at.x * 0.05f, at.y), 1.2f));
            switch (face)
            {
                case Face.Front:
                case Face.Back:
                case Face.Side:
                    return wood;
                case Face.Top:
                    // Ruler.fbx carries a raised tick every 9.5 mm, starting 4 mm from the end. The printed scale divides each gap by five.
                    const float unit = 9.5f;
                    const float division = unit / 5f;
                    var along = at.x + half.x - 4f;
                    var fromEdge = at.y + half.y;
                    var index = Mathf.RoundToInt(along / division);
                    if (index < 0 || index > 80)
                    {
                        return wood;
                    }

                    var length = index % 10 == 0 ? 5.6f : index % 5 == 0 ? 4.4f : 2.8f;
                    var tick = Line(along, index * division, 0.22f) * Mathf.Clamp01(length - fromEdge + 0.5f);
                    var label = Mathf.RoundToInt(along / (unit * 2f)) * 2;
                    tick = Mathf.Max(tick, Number(label, new Vector2(along - label * unit, fromEdge - 9f), 0.8f));
                    return Color.Lerp(wood, Ink, tick);
                default:
                    throw new ArgumentOutOfRangeException(nameof(face), face, null);
            }
        }

        static Color Cup(Face face, Vector2 at, Vector2 half)
        {
            var glaze = Tone(new Color(0.96f, 0.95f, 0.91f), 0.95f + 0.08f * Noise(at, 0.25f));
            glaze = Color.Lerp(glaze, new Color(0.62f, 0.52f, 0.42f), Mathf.Clamp01((Noise(at, 1.9f) - 0.78f) * 6f) * 0.5f);
            switch (face)
            {
                case Face.Front:
                case Face.Back:
                case Face.Side:
                    var cobalt = Tone(new Color(0.16f, 0.33f, 0.62f), 0.85f + 0.3f * Noise(at, 0.4f));
                    glaze = Color.Lerp(glaze, cobalt, Mathf.Max(Line(at.y, 12f, 3f), Line(at.y, 6.5f, 0.6f)));
                    var clay = Tone(new Color(0.74f, 0.58f, 0.42f), 0.9f + 0.2f * Noise(at, 1.4f));
                    return Color.Lerp(glaze, clay, Mathf.Clamp01(-half.y + 3.5f - at.y + 0.5f));
                case Face.Top:
                    var radius = at.magnitude;
                    var tea = Color.Lerp(new Color(0.60f, 0.31f, 0.10f), new Color(0.36f, 0.16f, 0.05f), radius / half.x);
                    tea = Color.Lerp(tea, new Color(0.93f, 0.76f, 0.52f), 0.6f * Mathf.Clamp01(2.6f - (at - new Vector2(-5f, 6f)).magnitude));
                    var inner = Tone(glaze, 0.72f);
                    return Color.Lerp(Color.Lerp(tea, inner, Mathf.Clamp01((radius - 15.5f) * 2f)), glaze, Mathf.Clamp01((radius - 17.2f) * 2f));
                default:
                    throw new ArgumentOutOfRangeException(nameof(face), face, null);
            }
        }

        static float Number(int value, Vector2 at, float dot)
        {
            var count = value < 10 ? 1 : 2;
            var column = Mathf.FloorToInt(at.x / dot + (count * 4 - 1) * 0.5f);
            var row = Mathf.FloorToInt(at.y / dot + 2.5f);
            if (column < 0 || column >= count * 4 - 1 || column % 4 == 3 || row < 0 || row > 4)
            {
                return 0f;
            }

            var digit = count == 2 && column < 4 ? value / 10 : value % 10;
            return (Digits[digit] >> (row * 3 + 2 - column % 4)) & 1;
        }

        static float Stitch(float along, float across, float row)
        {
            return Line(across, row, 0.4f) * Dash(along);
        }

        static float Dash(float along)
        {
            return Mathf.Repeat(along / 3f, 1f) < 0.62f ? 1f : 0f;
        }

        static float Line(float value, float centre, float halfWidth)
        {
            return Mathf.Clamp01((halfWidth - Mathf.Abs(value - centre)) * 3f + 0.5f);
        }

        static float Box(Vector2 at, Vector2 half)
        {
            return Mathf.Clamp01(Mathf.Min(half.x - Mathf.Abs(at.x), half.y - Mathf.Abs(at.y)) * 3f + 0.5f);
        }

        static float Noise(Vector2 at, float frequency)
        {
            return Mathf.PerlinNoise(at.x * frequency + 100f, at.y * frequency + 100f);
        }

        static Color Tone(Color color, float amount)
        {
            return new Color(color.r * amount, color.g * amount, color.b * amount);
        }
    }
}
