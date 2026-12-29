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

    /// <summary>The drawing of the Ice Field card: an ice slab, a frosted border, a snowflake, and the text for its two sizes.</summary>
    public sealed class IceCardFace : MonoBehaviour
    {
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
            var button = WorldButton.Create(parent, id);
            button.Build("", Size, UiButtonRole.Secondary, UiShape.Squircle, UiGlassKind.Regular);
            var face = button.gameObject.AddComponent<IceCardFace>();
            face.Button = button;
            face.BuildSlab();
            face.frost = WorldCanvasFactory.AddImage(button.transform, "Frost", FrostTexture(), Size, Vector2.zero, Color.white);
            face.flake = WorldCanvasFactory.AddIcon(button.transform, UiGlyph.Snowflake, 1f, Vector2.zero, Color.white);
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
            title.text = "Ice Field";
            hint.text = settings.T("長押しで説明", "Hold for details");
            detail.text = Describe(settings);
            Button.SetReduceMotion(settings.ReduceEffects);
            switch (use)
            {
                case CardTurnUse.Available:
                    state.text = settings.T("机を凍らせる", "Freeze the desk");
                    Paint(UiGlassKind.Regular, UiTokens.IceFill, 0.9f);
                    break;
                case CardTurnUse.Selected:
                    state.text = settings.T("選択中", "Selected");
                    Paint(UiGlassKind.Tinted, UiTokens.IceSelectedFill, 1f);
                    break;
                case CardTurnUse.Spent:
                    state.text = settings.T("使用済み", "Used this turn");
                    Paint(UiGlassKind.Plain, UiTokens.IceSpentFill, 0.35f);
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
            title.rectTransform.anchoredPosition = new Vector2(0f, Mathf.Lerp(-16f, 45f, open01));
            title.transform.localScale = Vector3.one * Mathf.Lerp(1f, 0.75f, open01);
            state.canvasRenderer.SetAlpha(1f - open01);
            hint.canvasRenderer.SetAlpha(1f - open01);
            detail.canvasRenderer.SetAlpha(open01);
        }

        static string Describe(XrSettings settings)
        {
            var width = Mathf.RoundToInt(IceFieldController.PatchSize.x * 100f);
            var depth = Mathf.RoundToInt(IceFieldController.PatchSize.y * 100f);
            var ease = Mathf.RoundToInt(ShotPhysics.DeskDeceleration / ShotPhysics.IceDeceleration);
            var seconds = Mathf.RoundToInt(IceFieldController.PatchSeconds);
            return settings.T(
                "机の " + width + " × " + depth + " cm を凍らせます。\n氷の上では、滑る抵抗が約 1/" + ease + " になります。\n選ぶと、指した場所に範囲が出ます。\n" + seconds + " 秒で溶けます。番ごとに 1 回使えます。",
                "Freezes a " + width + " × " + depth + " cm patch of the desk.\nErasers on the ice slide with about 1/" + ease + " of the resistance.\nSelect the card to preview the patch where you point.\nThe ice melts after " + seconds + " s. One use per turn.");
        }

        void Paint(UiGlassKind kind, Color fill, float ink)
        {
            Button.SetFill(kind, UiShape.Squircle, fill, Corner);
            frost.color = new Color(1f, 1f, 1f, ink);
            flake.color = new Color(0.9f, 0.98f, 1f, ink);
            title.color = new Color(1f, 1f, 1f, Mathf.Max(0.6f, ink));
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
            const int scale = 2;
            var width = Mathf.RoundToInt(Size.x) * scale;
            var height = Mathf.RoundToInt(Size.y) * scale;
            var pixels = new Color32[width * height];
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var at = new Vector2(x + 0.5f, y + 0.5f) / scale;
                    pixels[y * width + x] = Frost(at - Size * 0.5f, at);
                }
            }

            var texture = new Texture2D(width, height, TextureFormat.RGBA32, true) { name = "CardFrost", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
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
