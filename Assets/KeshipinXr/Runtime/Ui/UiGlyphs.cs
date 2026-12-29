using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace KeshipinXr
{
    public enum UiGlyph
    {
        Home = 0,
        LockBody = 1,
        LockShackle = 2,
        Close = 3,
        Gear = 4,
        Rotate = 5,
        Kind = 6,
        Trash = 7,
        Snowflake = 8,
        BouncePad = 9,
        BigEraser = 10,
        SecondWind = 11
    }

    /// <summary>One icon path in a 24-unit SVG view box. A stroke of 0 fills the path with the even-odd rule.</summary>
    public readonly struct UiDrawing
    {
        public readonly string File;
        public readonly float Stroke;
        public readonly string Path;

        public UiDrawing(string file, float stroke, string path)
        {
            File = file;
            Stroke = stroke;
            Path = path;
        }
    }

    /// <summary>Rasterizes the icons whose sources are the SVG files in Resources/KeshipinXr/Icons. Unity cannot read those files as text at runtime, so the paths are repeated here and the verification probe compares the two.</summary>
    public static class UiGlyphs
    {
        public const float ViewBox = 24f;
        const int Pixels = 128;

        static readonly Dictionary<UiGlyph, Texture2D> textures = new Dictionary<UiGlyph, Texture2D>();

        public static Texture2D Texture(UiGlyph glyph)
        {
            if (!textures.TryGetValue(glyph, out var texture) || texture == null)
            {
                texture = Rasterize(Drawing(glyph));
                texture.name = glyph.ToString();
                textures[glyph] = texture;
            }

            return texture;
        }

        public static UiDrawing Drawing(UiGlyph glyph)
        {
            switch (glyph)
            {
                case UiGlyph.Home:
                    return new UiDrawing("home", 2f, "M3.5 11.5 L12 4 L20.5 11.5 M6 9.4 L6 19.5 L18 19.5 L18 9.4 M10 19.5 L10 14.5 L14 14.5 L14 19.5");
                case UiGlyph.LockBody:
                    return new UiDrawing("lock-body", 0f, "M5 13.1 C5 11.367 5.867 10.5 7.6 10.5 L16.4 10.5 C18.133 10.5 19 11.367 19 13.1 L19 17.9 C19 19.633 18.133 20.5 16.4 20.5 L7.6 20.5 C5.867 20.5 5 19.633 5 17.9 Z M11 14.6 C11 13.933 11.333 13.6 12 13.6 L12 13.6 C12.667 13.6 13 13.933 13 14.6 L13 16.4 C13 17.067 12.667 17.4 12 17.4 L12 17.4 C11.333 17.4 11 17.067 11 16.4 Z");
                case UiGlyph.LockShackle:
                    return new UiDrawing("lock-shackle", 2f, "M8 12 L8 7.5 C8 5.291 9.791 3.5 12 3.5 C14.209 3.5 16 5.291 16 7.5 L16 12");
                case UiGlyph.Close:
                    return new UiDrawing("close", 2.2f, "M6.5 6.5 L17.5 17.5 M17.5 6.5 L6.5 17.5");
                case UiGlyph.Gear:
                    return new UiDrawing("gear", 0f, "M9.464 5.246 C10.019 5.017 10.316 4.602 10.355 4.004 L10.433 2.81 C10.473 2.211 10.792 1.912 11.392 1.912 L12.608 1.912 C13.208 1.912 13.527 2.211 13.567 2.81 L13.645 4.004 C13.684 4.602 13.981 5.017 14.536 5.246 L14.983 5.431 C15.537 5.661 16.04 5.578 16.491 5.182 L17.39 4.394 C17.842 3.998 18.279 4.013 18.704 4.437 L19.563 5.296 C19.987 5.721 20.002 6.158 19.606 6.61 L18.818 7.509 C18.422 7.96 18.339 8.463 18.569 9.017 L18.754 9.464 C18.983 10.019 19.398 10.316 19.996 10.355 L21.19 10.433 C21.789 10.473 22.088 10.792 22.088 11.392 L22.088 12.608 C22.088 13.208 21.789 13.527 21.19 13.567 L19.996 13.645 C19.398 13.684 18.983 13.981 18.754 14.536 L18.569 14.983 C18.339 15.537 18.422 16.04 18.818 16.491 L19.606 17.39 C20.002 17.842 19.987 18.279 19.563 18.704 L18.704 19.563 C18.279 19.987 17.842 20.002 17.39 19.606 L16.491 18.818 C16.04 18.422 15.537 18.339 14.983 18.569 L14.536 18.754 C13.981 18.983 13.684 19.398 13.645 19.996 L13.567 21.19 C13.527 21.789 13.208 22.088 12.608 22.088 L11.392 22.088 C10.792 22.088 10.473 21.789 10.433 21.19 L10.355 19.996 C10.316 19.398 10.019 18.983 9.464 18.754 L9.017 18.569 C8.463 18.339 7.96 18.422 7.509 18.818 L6.61 19.606 C6.158 20.002 5.721 19.987 5.296 19.563 L4.437 18.704 C4.013 18.279 3.998 17.842 4.394 17.39 L5.182 16.491 C5.578 16.04 5.661 15.537 5.431 14.983 L5.246 14.536 C5.017 13.981 4.602 13.684 4.004 13.645 L2.81 13.567 C2.211 13.527 1.912 13.208 1.912 12.608 L1.912 11.392 C1.912 10.792 2.211 10.473 2.81 10.433 L4.004 10.355 C4.602 10.316 5.017 10.019 5.246 9.464 L5.431 9.017 C5.661 8.463 5.578 7.96 5.182 7.509 L4.394 6.61 C3.998 6.158 4.013 5.721 4.437 5.296 L5.296 4.437 C5.721 4.013 6.158 3.998 6.61 4.394 L7.509 5.182 C7.96 5.578 8.463 5.661 9.017 5.431 Z M12 8.8 C13.767 8.8 15.2 10.233 15.2 12 C15.2 13.767 13.767 15.2 12 15.2 C10.233 15.2 8.8 13.767 8.8 12 C8.8 10.233 10.233 8.8 12 8.8 Z");
                case UiGlyph.Rotate:
                    return new UiDrawing("rotate", 2f, "M19.148 14.515 C18.327 17.577 15.647 19.777 12.484 19.984 C9.321 20.191 6.376 18.361 5.163 15.432 C3.95 12.503 4.737 9.127 7.121 7.036 C9.504 4.946 12.955 4.606 15.7 6.191 M11.3 6.191 L15.7 6.191 L15.24 1.816");
                case UiGlyph.Kind:
                    return new UiDrawing("kind", 1.8f, "M12 3.2 L15.7 9.4 L8.3 9.4 Z M3.8 13.6 L10 13.6 L10 19.8 L3.8 19.8 Z M17 13.4 C18.823 13.4 20.3 14.877 20.3 16.7 C20.3 18.523 18.823 20 17 20 C15.177 20 13.7 18.523 13.7 16.7 C13.7 14.877 15.177 13.4 17 13.4 Z");
                case UiGlyph.Trash:
                    return new UiDrawing("trash", 1.8f, "M4.5 6.5 L19.5 6.5 M9 6.5 L9 4 L15 4 L15 6.5 M6.5 6.5 L7.4 20 L16.6 20 L17.5 6.5 M10.2 10.5 L10.2 16 M13.8 10.5 L13.8 16");
                case UiGlyph.Snowflake:
                    return new UiDrawing("snowflake", 1.5f, "M12 12 L12 2.4 M9.321 4.507 L12 6.6 L14.679 4.507 M12 12 L20.314 7.2 M17.15 5.933 L16.677 9.3 L19.829 10.574 M12 12 L20.314 16.8 M19.829 13.426 L16.677 14.7 L17.15 18.067 M12 12 L12 21.6 M14.679 19.493 L12 17.4 L9.321 19.493 M12 12 L3.686 16.8 M6.85 18.067 L7.323 14.7 L4.171 13.426 M12 12 L3.686 7.2 M4.171 10.574 L7.323 9.3 L6.85 5.933");
                case UiGlyph.BouncePad:
                    return new UiDrawing("bounce-pad", 1.6f, "M18 14.2 C18 17.514 15.314 20.2 12 20.2 C8.686 20.2 6 17.514 6 14.2 C6 10.886 8.686 8.2 12 8.2 C15.314 8.2 18 10.886 18 14.2 Z M14.4 14.2 C14.4 15.525 13.325 16.6 12 16.6 C10.675 16.6 9.6 15.525 9.6 14.2 C9.6 12.875 10.675 11.8 12 11.8 C13.325 11.8 14.4 12.875 14.4 14.2 Z M5.2 8.4 C8.1 4.8 15.9 4.8 18.8 8.4 M7.4 6.1 C9.4 3.8 14.6 3.8 16.6 6.1");
                case UiGlyph.BigEraser:
                    return new UiDrawing("big-eraser", 1.6f, "M8.2 9.2 L15.8 9.2 L15.8 14.8 L8.2 14.8 Z M5.4 6.6 L18.6 6.6 L18.6 17.4 L5.4 17.4 Z M3.6 4.6 L7.2 4.6 M3.6 4.6 L3.6 8.2 M20.4 4.6 L16.8 4.6 M20.4 4.6 L20.4 8.2 M3.6 19.4 L7.2 19.4 M3.6 19.4 L3.6 15.8 M20.4 19.4 L16.8 19.4 M20.4 19.4 L20.4 15.8");
                case UiGlyph.SecondWind:
                    return new UiDrawing("second-wind", 1.6f, "M8.2 4.4 L10.2 4.4 L10.2 11.2 L8.2 11.2 Z M13.8 4.4 L15.8 4.4 L15.8 11.2 L13.8 11.2 Z M6.4 14.2 L12 18.1 L17.6 14.2 M6.4 17.4 L12 21.3 L17.6 17.4");
                default:
                    throw new ArgumentOutOfRangeException(nameof(glyph), glyph, null);
            }
        }

        static Texture2D Rasterize(UiDrawing drawing)
        {
            var contours = Flatten(drawing.Path);
            var pixels = new Color32[Pixels * Pixels];
            const float unit = ViewBox / Pixels;
            for (var y = 0; y < Pixels; y++)
            {
                for (var x = 0; x < Pixels; x++)
                {
                    var point = new Vector2((x + 0.5f) * unit, ViewBox - (y + 0.5f) * unit);
                    var distance = Distance(contours, point, out var inside);
                    var depth = drawing.Stroke > 0f ? drawing.Stroke * 0.5f - distance : inside ? distance : -distance;
                    pixels[y * Pixels + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(depth / unit + 0.5f) * 255f));
                }
            }

            var texture = new Texture2D(Pixels, Pixels, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        static float Distance(List<List<Vector2>> contours, Vector2 point, out bool inside)
        {
            var best = float.MaxValue;
            inside = false;
            foreach (var contour in contours)
            {
                for (var i = 1; i < contour.Count; i++)
                {
                    var a = contour[i - 1];
                    var b = contour[i];
                    var along = b - a;
                    var t = Mathf.Clamp01(Vector2.Dot(point - a, along) / Mathf.Max(along.sqrMagnitude, 1e-6f));
                    best = Mathf.Min(best, (point - a - along * t).sqrMagnitude);
                    if (a.y > point.y != b.y > point.y && point.x < a.x + (point.y - a.y) / (b.y - a.y) * along.x)
                    {
                        inside = !inside;
                    }
                }
            }

            return Mathf.Sqrt(best);
        }

        /// <summary>Reads the absolute M, L, C, and Z commands, which are all the icons use.</summary>
        static List<List<Vector2>> Flatten(string path)
        {
            var contours = new List<List<Vector2>>();
            var tokens = path.Replace("M", " M ").Replace("L", " L ").Replace("C", " C ").Replace("Z", " Z ").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var at = 0;
            Vector2 Next()
            {
                var x = float.Parse(tokens[at++], CultureInfo.InvariantCulture);
                return new Vector2(x, float.Parse(tokens[at++], CultureInfo.InvariantCulture));
            }

            while (at < tokens.Length)
            {
                var command = tokens[at++];
                switch (command)
                {
                    case "M":
                        contours.Add(new List<Vector2> { Next() });
                        break;
                    case "L":
                        contours[contours.Count - 1].Add(Next());
                        break;
                    case "C":
                        AddCurve(contours[contours.Count - 1], Next(), Next(), Next());
                        break;
                    case "Z":
                        contours[contours.Count - 1].Add(contours[contours.Count - 1][0]);
                        break;
                    default:
                        throw new FormatException("Unsupported icon path command " + command);
                }
            }

            return contours;
        }

        static void AddCurve(List<Vector2> contour, Vector2 b, Vector2 c, Vector2 d)
        {
            var a = contour[contour.Count - 1];
            var steps = Mathf.Clamp(Mathf.CeilToInt(((b - a).magnitude + (c - b).magnitude + (d - c).magnitude) * 2f), 3, 16);
            for (var i = 1; i <= steps; i++)
            {
                var t = i / (float)steps;
                var s = 1f - t;
                contour.Add(a * (s * s * s) + b * (3f * s * s * t) + c * (3f * s * t * t) + d * (t * t * t));
            }
        }
    }
}
