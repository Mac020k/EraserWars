using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace KeshipinXr
{
    public sealed class WorldButton : MonoBehaviour
    {
        public const float PokeDepthMeters = 0.04f;

        public string Id;
        public bool Hovered { get; private set; }
        public UiButtonRole Role { get; private set; }
        public bool ReducedMotion => reduceMotion;
        public UiGlassGraphic Glass => glass;
        public string Text => label.text;

        Text label;
        Text valueLabel;
        float labelBase = UiTokens.ButtonText;
        float valueBase = UiTokens.BodySize;
        UiGlassGraphic glass;
        UiGlassGraphic toggleTrack;
        UiGlassGraphic toggleKnob;
        float pressUntil;
        bool reduceMotion;
        bool pressed;
        bool interactable = true;
        Color restFill;

        public static WorldButton Create(Transform parent, string id)
        {
            var go = new GameObject(id, typeof(RectTransform), typeof(CanvasRenderer));
            go.transform.SetParent(parent, false);
            var button = go.AddComponent<WorldButton>();
            button.Id = id;
            button.glass = go.AddComponent<UiGlassGraphic>();
            button.label = WorldCanvasFactory.AddLabel(go.transform, "Label", Vector2.zero, Vector2.zero, UiTokens.ButtonText, TextAnchor.MiddleCenter, UiTokens.Label);
            Stretch(button.label.rectTransform, 0f, 1f, UiTokens.Space8, UiTokens.Space8);
            return button;
        }

        /// <summary>A round glass button that shows only an icon.</summary>
        public static WorldButton CreateIcon(Transform parent, string id, UiGlyph glyph)
        {
            var button = CreateRound(parent, id);
            WorldCanvasFactory.AddIcon(button.transform, glyph, UiTokens.IconSize, Vector2.zero, UiTokens.Label);
            return button;
        }

        public static WorldButton CreateRound(Transform parent, string id)
        {
            var button = Create(parent, id);
            button.Build("", Vector2.one * UiTokens.Hit, UiButtonRole.Secondary, UiShape.Circle, UiGlassKind.Clear);
            return button;
        }

        public RectTransform Rect => (RectTransform)transform;

        public void Build(string text, Vector2 size, UiButtonRole role, UiShape shape, UiGlassKind kind)
        {
            Role = role;
            Rect.sizeDelta = new Vector2(Mathf.Max(size.x, UiTokens.Hit), Mathf.Max(size.y, UiTokens.Hit));
            SetFill(kind, shape, FillFor(role, kind));
            label.text = text;
            label.font = WorldCanvasFactory.UiFont(role == UiButtonRole.Primary);
            SetInteractable(true);
            if (role == UiButtonRole.Destructive)
            {
                label.color = UiTokens.DestructiveLabel;
            }
        }

        /// <summary>Puts an icon in the upper part of the button and shrinks the label to a caption below it.</summary>
        public void AddIconAboveLabel(UiGlyph glyph)
        {
            var height = Rect.sizeDelta.y;
            WorldCanvasFactory.AddIcon(transform, glyph, UiTokens.IconSize, new Vector2(0f, height * 0.5f - UiTokens.Space8 - UiTokens.IconSize * 0.5f), label.color);
            label.rectTransform.offsetMin = new Vector2(UiTokens.Space4, UiTokens.Space8);
            label.rectTransform.offsetMax = new Vector2(-UiTokens.Space4, -UiTokens.Space8 - UiTokens.IconSize);
            SetFontSize(Mathf.RoundToInt(UiTokens.CaptionSize));
        }

        public void BuildRow(Vector2 size, UiButtonRole role)
        {
            Role = role;
            Rect.sizeDelta = size;
            SetFill(UiGlassKind.Plain, UiShape.Squircle, Color.clear);
            label.alignment = TextAnchor.MiddleLeft;
            labelBase = UiTokens.BodySize;
            label.fontSize = UiTokens.Size(UiTokens.BodySize);
            label.color = role == UiButtonRole.Destructive ? UiTokens.DestructiveLabel : UiTokens.Label;
            Stretch(label.rectTransform, 0f, 1f, UiTokens.Space16, UiTokens.Space16);
            valueLabel = WorldCanvasFactory.AddLabel(transform, "Value", Vector2.zero, Vector2.zero, UiTokens.BodySize, TextAnchor.MiddleRight, UiTokens.SecondaryLabel);
            Stretch(valueLabel.rectTransform, 0.5f, 1f, 0f, UiTokens.Space16);
        }

        public void AddToggle()
        {
            toggleTrack = WorldCanvasFactory.AddSurface(transform, "Toggle", new Vector2(68f, 38f), new Vector2(Rect.sizeDelta.x * 0.5f - UiTokens.Space16 - 34f, 0f), UiGlassKind.Plain, UiShape.Capsule, Color.white);
            toggleKnob = WorldCanvasFactory.AddSurface(toggleTrack.transform, "Knob", new Vector2(30f, 30f), Vector2.zero, UiGlassKind.Plain, UiShape.Circle, Color.white);
            Stretch(valueLabel.rectTransform, 0.3f, 1f, 0f, UiTokens.Space24 + 68f);
            valueBase = UiTokens.CaptionSize;
            valueLabel.fontSize = UiTokens.Size(UiTokens.CaptionSize);
        }

        public void SetToggle(bool on)
        {
            valueLabel.text = on ? "ON" : "OFF";
            toggleTrack.color = on ? new Color(0.20f, 0.72f, 0.45f, 1f) : new Color(1f, 1f, 1f, 0.28f);
            toggleKnob.rectTransform.anchoredPosition = new Vector2(on ? 15f : -15f, 0f);
        }

        public void SetFill(UiGlassKind kind, UiShape shape, Color fill, float corner = UiTokens.InnerCorner)
        {
            restFill = fill;
            glass.Configure(kind, shape, fill, corner);
        }

        public void SetInteractable(bool value)
        {
            interactable = value;
            var fill = restFill;
            fill.a *= value ? 1f : 0.4f;
            glass.color = fill;
            var ink = UiTokens.Label;
            ink.a = value ? 1f : 0.5f;
            label.color = ink;
        }

        public void SetReduceMotion(bool value)
        {
            reduceMotion = value;
        }

        public void SetText(string text)
        {
            label.text = text;
        }

        public void SetFontSize(int size)
        {
            labelBase = size;
            label.fontSize = UiTokens.Size(size);
        }

        public void ApplyTextScale()
        {
            label.fontSize = UiTokens.Size(labelBase);
            if (valueLabel != null)
            {
                valueLabel.fontSize = UiTokens.Size(valueBase);
            }
        }

        public string Value => valueLabel != null ? valueLabel.text : "";

        public void SetValue(string value)
        {
            valueLabel.text = value;
        }

        public bool ConsumePress()
        {
            var result = pressed;
            pressed = false;
            return result;
        }

        public void Poke(Vector3 worldPoint, bool activate)
        {
            var local = transform.InverseTransformPoint(worldPoint);
            var depth = Mathf.Abs(local.z) * Mathf.Max(0.0001f, transform.lossyScale.z);
            Hovered = interactable && Mathf.Abs(local.x) <= Rect.sizeDelta.x * 0.5f
                && Mathf.Abs(local.y) <= Rect.sizeDelta.y * 0.5f && depth < PokeDepthMeters;
            if (Hovered && activate)
            {
                pressed = true;
                pressUntil = Time.unscaledTime + 0.12f;
                glass.SetPress(1f);
            }
        }

        void Update()
        {
            var down = Time.unscaledTime < pressUntil;
            glass.SetPress(down ? 1f : Hovered ? 0.25f : 0f);
            if (reduceMotion)
            {
                transform.localScale = Vector3.one;
                return;
            }

            var target = Vector3.one * (down ? UiTokens.PressScale : 1f);
            transform.localScale = down ? target : Vector3.Lerp(transform.localScale, target, 1f - Mathf.Exp(-UiTokens.EaseRate * Time.unscaledDeltaTime));
        }

        void OnDisable()
        {
            Hovered = false;
        }

        static void Stretch(RectTransform rect, float left, float right, float insetLeft, float insetRight)
        {
            rect.anchorMin = new Vector2(left, 0f);
            rect.anchorMax = new Vector2(right, 1f);
            rect.offsetMin = new Vector2(insetLeft, 0f);
            rect.offsetMax = new Vector2(-insetRight, 0f);
        }

        static Color FillFor(UiButtonRole role, UiGlassKind kind)
        {
            switch (role)
            {
                case UiButtonRole.Primary:
                    return UiTokens.TintedFill;
                case UiButtonRole.Secondary:
                    return kind == UiGlassKind.Regular ? UiTokens.RegularFill : UiTokens.ClearFill;
                case UiButtonRole.Destructive:
                    return UiTokens.DestructiveFill;
                case UiButtonRole.Cancel:
                    return new Color(1f, 1f, 1f, 0.04f);
                default:
                    throw new System.ArgumentOutOfRangeException(nameof(role), role, null);
            }
        }
    }

    public static class WorldCanvasFactory
    {
        static Font regular;
        static Font bold;

        public static Vector2? ProbePointer;

        public static Canvas Create(string name, Transform parent, Vector2 size, int order = 0)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = Camera.main;
            canvas.sortingOrder = order;
            go.GetComponent<RectTransform>().sizeDelta = size;
            go.transform.localScale = Vector3.one * UiTokens.MetresPerUnit;
            go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;
            go.AddComponent<CanvasGroup>();
            return canvas;
        }

        public static UiGlassGraphic AddSurface(Transform parent, string name, Vector2 size, Vector2 position, UiGlassKind kind, UiShape shape, Color fill, float corner = UiTokens.Corner)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
            go.transform.SetParent(parent, false);
            var glass = go.AddComponent<UiGlassGraphic>();
            glass.rectTransform.sizeDelta = size;
            glass.rectTransform.anchoredPosition = position;
            glass.Configure(kind, shape, fill, corner);
            glass.raycastTarget = false;
            return glass;
        }

        public static UiGlassGraphic AddPanel(Transform parent, Vector2 size)
        {
            return AddSurface(parent, "Panel", size, Vector2.zero, UiGlassKind.Regular, UiShape.Squircle, UiTokens.RegularFill);
        }

        public static Text AddLabel(Transform parent, string name, Vector2 size, Vector2 position, float fontSize, TextAnchor align, Color color, bool heavy = false)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            var text = go.AddComponent<Text>();
            text.font = UiFont(heavy);
            text.alignment = align;
            text.fontSize = UiTokens.Size(fontSize);
            text.color = color;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        public static RawImage AddIcon(Transform parent, UiGlyph glyph, float size, Vector2 position, Color ink)
        {
            return AddImage(parent, glyph.ToString(), UiGlyphs.Texture(glyph), Vector2.one * size, position, ink);
        }

        public static RawImage AddImage(Transform parent, string name, Texture texture, Vector2 size, Vector2 position, Color ink)
        {
            var image = new GameObject(name, typeof(RectTransform)).AddComponent<RawImage>();
            image.transform.SetParent(parent, false);
            image.rectTransform.sizeDelta = size;
            image.rectTransform.anchoredPosition = position;
            image.texture = texture;
            image.color = ink;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>Centre of a round button in a panel's top row, counted inward from the left (-1) or right (1) corner.</summary>
        public static Vector2 HeaderSlot(Vector2 panel, int side, int index = 0)
        {
            const float inset = UiTokens.Space16 + UiTokens.Hit * 0.5f;
            return new Vector2(side * (panel.x * 0.5f - inset - index * (UiTokens.Hit + UiTokens.Space8)), panel.y * 0.5f - inset);
        }

        /// <summary>A title that fits between the header buttons.</summary>
        public static Text AddTitle(Transform parent, float width)
        {
            return AddLabel(parent, "Title", new Vector2(width, UiTokens.Hit), Vector2.zero, UiTokens.TitleSize, TextAnchor.MiddleCenter, UiTokens.Label, true);
        }

        /// <summary>Applies the text scale, then shrinks the text until its lines fit the box. Unity's best fit treats a Japanese sentence as one word, so it shrinks too far.</summary>
        public static void FitText(Text text, float size)
        {
            text.fontSize = UiTokens.Size(size);
            while (text.fontSize > 12 && text.preferredHeight > text.rectTransform.rect.height)
            {
                text.fontSize--;
            }
        }

        public static Font UiFont(bool heavy)
        {
            if (regular == null)
            {
                regular = Resources.Load<Font>("KeshipinXr/Fonts/ZenKakuGothicNew-Medium");
                bold = Resources.Load<Font>("KeshipinXr/Fonts/ZenKakuGothicNew-Bold");
                if (regular == null)
                {
                    regular = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                }

                if (bold == null)
                {
                    bold = regular;
                }
            }

            return heavy ? bold : regular;
        }

        public static Pose InFrontOf(Transform head, float distance)
        {
            return new Pose(head.position + head.forward * distance, Quaternion.LookRotation(head.forward, Vector3.up));
        }

        public static Vector3 DesktopPoke(Camera camera, Transform plane)
        {
            var mouse = Mouse.current;
            if (mouse == null && !ProbePointer.HasValue)
            {
                return camera.transform.position - camera.transform.forward;
            }

            var ray = camera.ScreenPointToRay(ProbePointer ?? mouse.position.ReadValue());
            return new Plane(plane.forward, plane.position).Raycast(ray, out var enter)
                ? ray.GetPoint(enter)
                : camera.transform.position - camera.transform.forward;
        }
    }
}
