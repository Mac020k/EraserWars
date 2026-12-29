using System;
using UnityEngine;
using UnityEngine.UI;

namespace KeshipinXr
{
    /// <summary>Whether the magic card can still be used in the current player turn.</summary>
    public enum CardTurnUse
    {
        Available = 0,
        Selected = 1,
        Spent = 2
    }

    public enum CardInspect
    {
        Idle = 0,
        Inspecting = 1
    }

    /// <summary>The drawing of one magic card. Each face has a themed edge texture and a central emblem.</summary>
    public sealed class IceCardFace : MonoBehaviour
    {
        public MagicCardKind Kind { get; private set; }
        public static readonly Vector2 Size = new Vector2(150f, 200f);

        const float Corner = 40f;
        const float DetailScale = 0.5f;
        const float DetailSize = 21f;
        const float HintSize = 14f;

        /// <summary>IceCard.fbx is 38 x 54 mm. The slab stays inside the rounded glass corners.</summary>
        static readonly Vector2 SlabMetres = new Vector2(0.038f, 0.054f);
        const float SlabInset = 8f;

        public WorldButton Button { get; private set; }

        RawImage frost;
        RawImage flake;
        Text title;
        Text state;
        Text hint;
        Text detail;

        public static IceCardFace Create(Transform parent, string id)
        {
            return Create(parent, id, MagicCardKind.IceField);
        }

        public static IceCardFace Create(Transform parent, string id, MagicCardKind kind)
        {
            var button = WorldButton.Create(parent, id);
            button.Build("", Size, UiButtonRole.Secondary, UiShape.Squircle, UiGlassKind.Regular);
            var face = button.gameObject.AddComponent<IceCardFace>();
            face.Button = button;
            face.Kind = kind;
            if (kind == MagicCardKind.IceField)
            {
                face.BuildSlab();
            }

            face.frost = WorldCanvasFactory.AddImage(button.transform, "Frost", FaceTexture(kind), Size, Vector2.zero, Color.white);
            face.flake = WorldCanvasFactory.AddIcon(button.transform, Emblem(kind), 1f, Vector2.zero, Color.white);
            face.title = WorldCanvasFactory.AddLabel(button.transform, "Name", new Vector2(130f, 42f), Vector2.zero, UiTokens.ButtonText, TextAnchor.MiddleCenter, UiTokens.Label, true);
            face.state = WorldCanvasFactory.AddLabel(button.transform, "State", new Vector2(126f, 30f), new Vector2(0f, -44f), UiTokens.CaptionSize, TextAnchor.MiddleCenter, UiTokens.Label);
            face.hint = WorldCanvasFactory.AddLabel(button.transform, "Hint", new Vector2(126f, 22f), new Vector2(0f, -70f), HintSize, TextAnchor.MiddleCenter, UiTokens.SecondaryLabel);
            face.detail = WorldCanvasFactory.AddLabel(button.transform, "Detail", new Vector2(122f, 122f) / DetailScale, new Vector2(0f, -28f), DetailSize, TextAnchor.UpperLeft, UiTokens.Label);
            face.detail.transform.localScale = Vector3.one * DetailScale;
            face.SetInspect(0f);
            return face;
        }

        public void Refresh(CardTurnUse use, XrSettings settings)
        {
            title.text = MagicCard.Title(Kind);
            hint.text = settings.T("長押しで説明", "Hold for details");
            detail.text = Describe(settings);
            Button.SetReduceMotion(settings.ReduceEffects);
            switch (use)
            {
                case CardTurnUse.Available:
                    state.text = ReadyLine(settings);
                    Paint(UiGlassKind.Regular, Fill(0), 0.9f);
                    break;
                case CardTurnUse.Selected:
                    state.text = settings.T("選択中", "Selected");
                    Paint(UiGlassKind.Tinted, Fill(1), 1f);
                    break;
                case CardTurnUse.Spent:
                    state.text = settings.T("使用済み", "Used this turn");
                    Paint(UiGlassKind.Plain, Fill(2), 0.35f);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(use), use, null);
            }

            WorldCanvasFactory.FitText(title, UiTokens.ButtonText);
            WorldCanvasFactory.FitText(state, UiTokens.CaptionSize);
            WorldCanvasFactory.FitText(hint, HintSize);
            WorldCanvasFactory.FitText(detail, DetailSize);
        }

        /// <summary>Moves between the small card (0) and the explanation (1).</summary>
        public void SetInspect(float open01)
        {
            flake.rectTransform.sizeDelta = Vector2.one * Mathf.Lerp(78f, 32f, open01);
            flake.rectTransform.anchoredPosition = new Vector2(0f, Mathf.Lerp(40f, 70f, open01));
            title.alignment = open01 > 0.5f ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
            title.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-10f, 0f, open01), Mathf.Lerp(-18f, 45f, open01));
            title.transform.localScale = Vector3.one * Mathf.Lerp(0.82f, 0.75f, open01);
            state.canvasRenderer.SetAlpha(1f - open01);
            hint.canvasRenderer.SetAlpha(1f - open01);
            detail.canvasRenderer.SetAlpha(open01);
        }

        string ReadyLine(XrSettings settings)
        {
            switch (Kind)
            {
                case MagicCardKind.IceField:
                    return settings.T("机を凍らせる", "Freeze the desk");
                case MagicCardKind.BouncePad:
                    return settings.T("よく弾む面を置く", "Place a bouncy pad");
                case MagicCardKind.BigEraser:
                    return settings.T("消しゴムを大きくする", "Grow your eraser");
                case MagicCardKind.SecondWind:
                    return settings.T("休んで、次に弱く 2 回", "Rest, then two weak shots");
                default:
                    throw new ArgumentOutOfRangeException(nameof(Kind), Kind, null);
            }
        }

        Color Fill(int state)
        {
            switch (Kind)
            {
                case MagicCardKind.IceField:
                    return state == 0 ? UiTokens.IceFill : state == 1 ? UiTokens.IceSelectedFill : UiTokens.IceSpentFill;
                case MagicCardKind.BouncePad:
                    return state == 0 ? new Color(0.46f, 0.18f, 0.16f, 0.84f) : state == 1 ? new Color(0.62f, 0.24f, 0.20f, 0.96f) : new Color(0.22f, 0.14f, 0.14f, 0.9f);
                case MagicCardKind.BigEraser:
                    return state == 0 ? new Color(0.40f, 0.30f, 0.12f, 0.84f) : state == 1 ? new Color(0.56f, 0.42f, 0.14f, 0.96f) : new Color(0.20f, 0.17f, 0.12f, 0.9f);
                case MagicCardKind.SecondWind:
                    return state == 0 ? new Color(0.10f, 0.28f, 0.42f, 0.84f) : state == 1 ? new Color(0.12f, 0.40f, 0.58f, 0.96f) : new Color(0.12f, 0.16f, 0.22f, 0.9f);
                default:
                    throw new ArgumentOutOfRangeException(nameof(Kind), Kind, null);
            }
        }

        string Describe(XrSettings settings)
        {
            switch (Kind)
            {
                case MagicCardKind.IceField:
                    var width = Mathf.RoundToInt(IceFieldController.PatchSize.x * 100f);
                    var depth = Mathf.RoundToInt(IceFieldController.PatchSize.y * 100f);
                    var ease = Mathf.RoundToInt(ShotPhysics.DeskDeceleration / ShotPhysics.IceDeceleration);
                    var seconds = Mathf.RoundToInt(IceFieldController.PatchSeconds);
                    return settings.T(
                        "机の " + width + " × " + depth + " cm を凍らせます。\n氷の上では、滑る抵抗が約 1/" + ease + " になります。\n選ぶと、指した場所に範囲が出ます。\n" + seconds + " 秒で溶けます。番ごとに 1 回使えます。",
                        "Freezes a " + width + " × " + depth + " cm patch of the desk.\nErasers on the ice slide with about 1/" + ease + " of the resistance.\nSelect the card to preview the patch where you point.\nThe ice melts after " + seconds + " s. One use per turn.");
                case MagicCardKind.BouncePad:
                    return settings.T(
                        "直径 10 cm のゴム面を机に置きます。\nその上で消しゴム同士が当たると、よく弾みます。\n選ぶと、指した場所に範囲が出ます。\n18 秒で消えます。番ごとに 1 枚使えます。",
                        "Places a 10 cm rubber pad on the desk.\nErasers that hit on the pad bounce harder.\nSelect the card to preview the pad where you point.\nThe pad fades after 18 s. One card per turn.");
                case MagicCardKind.BigEraser:
                    return settings.T(
                        "自分の消しゴムの縦横を 1.4 倍にします。\n見た目と当たり判定が同じ大きさになります。\nこの番と、直後の CPU の番まで残ります。\n番ごとに 1 枚使えます。",
                        "Grows your eraser to 1.4 times its length and width.\nThe look and the hit box grow together.\nIt lasts through this turn and the next CPU turn.\nOne card per turn.");
                case MagicCardKind.SecondWind:
                    return settings.T(
                        "このターンは休み、次の番で弱い弾きを 2 回できる。\n休むあいだ、自分の消しゴムは重くなります。\n次の番の弾く力は 70% です。\n番ごとに 1 枚使えます。",
                        "This turn you rest. On your next turn you can make two weak flicks.\nWhile you rest, your eraser is heavier.\nThe next turn's shot power is 70%.\nOne card per turn.");
                default:
                    throw new ArgumentOutOfRangeException(nameof(Kind), Kind, null);
            }
        }

        void Paint(UiGlassKind kind, Color fill, float ink)
        {
            Button.SetFill(kind, UiShape.Squircle, fill, Corner);
            frost.color = new Color(1f, 1f, 1f, ink);
            flake.color = EmblemInk(ink);
            title.color = new Color(1f, 1f, 1f, Mathf.Max(0.6f, ink));
        }

        Color EmblemInk(float ink)
        {
            switch (Kind)
            {
                case MagicCardKind.IceField:
                    return new Color(0.9f, 0.98f, 1f, ink);
                case MagicCardKind.BouncePad:
                    return new Color(1f, 0.86f, 0.80f, ink);
                case MagicCardKind.BigEraser:
                    return new Color(1f, 0.93f, 0.72f, ink);
                case MagicCardKind.SecondWind:
                    return new Color(0.82f, 0.94f, 1f, ink);
                default:
                    throw new ArgumentOutOfRangeException(nameof(Kind), Kind, null);
            }
        }

        static UiGlyph Emblem(MagicCardKind kind)
        {
            switch (kind)
            {
                case MagicCardKind.IceField:
                    return UiGlyph.Snowflake;
                case MagicCardKind.BouncePad:
                    return UiGlyph.BouncePad;
                case MagicCardKind.BigEraser:
                    return UiGlyph.BigEraser;
                case MagicCardKind.SecondWind:
                    return UiGlyph.SecondWind;
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
            }
        }

        static Texture2D FaceTexture(MagicCardKind kind)
        {
            switch (kind)
            {
                case MagicCardKind.IceField:
                    return FrostTexture();
                case MagicCardKind.BouncePad:
                    return PaintTexture("CardRubber", Rubber);
                case MagicCardKind.BigEraser:
                    return PaintTexture("CardScale", ScaleMarks);
                case MagicCardKind.SecondWind:
                    return PaintTexture("CardRest", RestMarks);
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
            }
        }

        void BuildSlab()
        {
            var slab = XrVisuals.Instantiate(XrVisuals.IceCard, transform);
            if (slab == null)
            {
                return;
            }

            slab.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            slab.transform.localPosition = new Vector3(0f, 0f, 5f);
            slab.transform.localScale = new Vector3((Size.x - SlabInset * 2f) / SlabMetres.x, 4000f, (Size.y - SlabInset * 2f) / SlabMetres.y);
            XrMaterials.PaintAll(slab, XrMaterials.CreateLit(new Color(0.20f, 0.46f, 0.58f)));
        }

        /// <summary>Two ice lines along the edge, with frost that creeps in from the border and the corners.</summary>
        static Texture2D FrostTexture()
        {
            return PaintTexture("CardFrost", Frost);
        }

        static Texture2D PaintTexture(string name, Func<Vector2, Vector2, Color> paint)
        {
            const int scale = 2;
            var width = Mathf.RoundToInt(Size.x) * scale;
            var height = Mathf.RoundToInt(Size.y) * scale;
            var pixels = new Color32[width * height];
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var at = new Vector2(x + 0.5f, y + 0.5f) / scale;
                    pixels[y * width + x] = paint(at - Size * 0.5f, at);
                }
            }

            var texture = new Texture2D(width, height, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        static Color Rubber(Vector2 fromCentre, Vector2 at)
        {
            var inset = EdgeInset(fromCentre);
            if (inset <= 0f)
            {
                return Color.clear;
            }

            var grain = Mathf.PerlinNoise(at.x * 0.38f, at.y * 0.38f + 4f);
            var stitch = Mathf.Abs(Mathf.Sin((at.x + at.y) * 0.55f));
            var edge = Mathf.Clamp01(1f - inset / 16f) * (0.35f + 0.4f * grain);
            var line = Mathf.Max(Line(inset, 5f, 1.1f), Line(inset, 10f, 0.45f) * 0.75f);
            var ring = Ring(fromCentre - new Vector2(0f, 40f), 30f, 1.3f) * 0.55f;
            var alpha = Mathf.Clamp01(Mathf.Max(edge * 0.7f, line) + ring + stitch * edge * 0.15f) * Mathf.Clamp01(inset);
            var color = Color.Lerp(new Color(1f, 0.62f, 0.54f), new Color(1f, 0.9f, 0.84f), Mathf.Max(line, ring));
            color.a = alpha;
            return color;
        }

        static Color ScaleMarks(Vector2 fromCentre, Vector2 at)
        {
            var inset = EdgeInset(fromCentre);
            if (inset <= 0f)
            {
                return Color.clear;
            }

            var paper = Mathf.PerlinNoise(at.x * 0.22f + 2f, at.y * 0.22f);
            var edge = Mathf.Clamp01(1f - inset / 18f) * (0.28f + 0.35f * paper);
            var line = Mathf.Max(Line(inset, 4.5f, 1f), Line(inset, 9.5f, 0.4f) * 0.7f);
            var tick = Tick(fromCentre, inset);
            var alpha = Mathf.Clamp01(Mathf.Max(edge * 0.65f, line) + tick) * Mathf.Clamp01(inset);
            var color = Color.Lerp(new Color(1f, 0.84f, 0.42f), new Color(1f, 0.96f, 0.82f), Mathf.Max(line, tick));
            color.a = alpha;
            return color;
        }

        static Color RestMarks(Vector2 fromCentre, Vector2 at)
        {
            var inset = EdgeInset(fromCentre);
            if (inset <= 0f)
            {
                return Color.clear;
            }

            var drift = 0.5f + 0.5f * Mathf.Sin(at.x * 0.11f + Mathf.Sin(at.y * 0.07f) * 1.6f);
            var edge = Mathf.Clamp01(1f - inset / 17f) * (0.22f + 0.4f * drift);
            var line = Mathf.Max(Line(inset, 5f, 1f), Line(inset, 10f, 0.4f) * 0.7f);
            var wave = Wave(fromCentre);
            var alpha = Mathf.Clamp01(Mathf.Max(edge * 0.7f, line) + wave) * Mathf.Clamp01(inset);
            var color = Color.Lerp(new Color(0.55f, 0.82f, 1f), Color.white, Mathf.Max(line, wave));
            color.a = alpha;
            return color;
        }

        static float Ring(Vector2 fromCentre, float radius, float halfWidth)
        {
            return Mathf.Clamp01(halfWidth - Mathf.Abs(fromCentre.magnitude - radius) + 0.5f);
        }

        static float Tick(Vector2 fromCentre, float inset)
        {
            var alongX = Mathf.Abs(fromCentre.x) > 48f && Mathf.Abs(Mathf.Repeat(fromCentre.y + 100f, 12f) - 6f) < 0.7f;
            var alongY = Mathf.Abs(fromCentre.y) > 72f && Mathf.Abs(Mathf.Repeat(fromCentre.x + 80f, 12f) - 6f) < 0.7f;
            return (alongX || alongY) && inset < 14f ? 0.7f : 0f;
        }

        static float Wave(Vector2 fromCentre)
        {
            var y = fromCentre.y - 8f * Mathf.Sin(fromCentre.x * 0.08f);
            var band = Mathf.Abs(y + 58f) < 1.1f || Mathf.Abs(y + 68f) < 0.8f;
            return band && Mathf.Abs(fromCentre.x) < 52f ? 0.45f : 0f;
        }

        static Color Frost(Vector2 fromCentre, Vector2 at)
        {
            var inset = EdgeInset(fromCentre);
            if (inset <= 0f)
            {
                return Color.clear;
            }

            var needles = 1f - Mathf.Abs(Mathf.PerlinNoise(at.x * 0.16f + 3f, at.y * 0.16f) * 2f - 1f);
            var grain = Mathf.PerlinNoise(at.x * 0.45f, at.y * 0.45f + 9f);
            var corner = Mathf.Abs(fromCentre.x) / (Size.x * 0.5f) * Mathf.Abs(fromCentre.y) / (Size.y * 0.5f);
            var reach = 8f + 20f * needles * needles + 26f * corner * corner;
            var frost = Mathf.Clamp01(1f - inset / reach);
            frost = frost * frost * (0.55f + 0.45f * grain);
            var line = Mathf.Max(Line(inset, 4.5f, 1.1f), Line(inset, 9f, 0.4f) * 0.7f);
            var glow = 0.22f * Mathf.Exp(-(fromCentre - new Vector2(0f, 40f)).sqrMagnitude / 1300f);
            var alpha = Mathf.Clamp01(Mathf.Max(frost * 0.85f, line) + glow) * Mathf.Clamp01(inset);
            var color = Color.Lerp(new Color(0.52f, 0.86f, 1f), Color.white, Mathf.Max(frost, line));
            color.a = alpha;
            return color;
        }

        static float Line(float value, float centre, float halfWidth)
        {
            return Mathf.Clamp01(halfWidth - Mathf.Abs(value - centre) + 0.5f);
        }

        /// <summary>Distance inward from the same squircle edge that UiGlass.shader draws.</summary>
        static float EdgeInset(Vector2 fromCentre)
        {
            const float exponent = 4.6f;
            var qx = Mathf.Abs(fromCentre.x) - (Size.x * 0.5f - 1f - Corner);
            var qy = Mathf.Abs(fromCentre.y) - (Size.y * 0.5f - 1f - Corner);
            var outside = Mathf.Pow(Mathf.Pow(Mathf.Max(qx, 0f), exponent) + Mathf.Pow(Mathf.Max(qy, 0f), exponent), 1f / exponent);
            return Corner - outside - Mathf.Min(Mathf.Max(qx, qy), 0f);
        }
    }
}
