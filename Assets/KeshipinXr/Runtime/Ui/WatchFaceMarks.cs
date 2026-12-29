using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace KeshipinXr
{
    /// <summary>The icons on the watch face. At rest there is only a small gear. During a press, the large white icon is the window that a release opens.</summary>
    public sealed class WatchFaceMarks
    {
        const float DrawingBox = 96f;
        const float EaseRate = 14f;

        static readonly Color Faint = new Color(0.46f, 0.50f, 0.55f, 1f);
        static readonly Color Gap = new Color(0.10f, 0.12f, 0.15f, 1f);
        static readonly Color DimClock = new Color(1f, 1f, 1f, 0.06f);

        readonly Text clock;
        readonly Mark gear;
        readonly Mark howTo;
        readonly Mark board;

        public WatchFaceMarks(Transform face, Text clockText)
        {
            clock = clockText;
            var gearIcon = WorldCanvasFactory.AddIcon(face, UiGlyph.Gear, 36f, Vector2.zero, UiTokens.SecondaryLabel);
            gearIcon.name = "GearMark";
            gear = new Mark(gearIcon.rectTransform, gearIcon);
            howTo = DrawBook(face);
            board = DrawBoard(face);
            Tick(null, false, true);
        }

        public void Tick(WatchSlide? slide, bool hovered, bool reduceEffects)
        {
            var step = reduceEffects ? 1f : 1f - Mathf.Exp(-EaseRate * Time.unscaledDeltaTime);
            clock.color = Color.Lerp(clock.color, slide.HasValue ? DimClock : UiTokens.Label, step);
            howTo.SetVisible(slide.HasValue);
            board.SetVisible(slide.HasValue);
            if (!slide.HasValue)
            {
                gear.MoveTo(new Look(new Vector2(0f, -48f), hovered ? 48f : 25f, UiTokens.SecondaryLabel), step);
                howTo.MoveTo(SideLook(-1f, false, 0f), 1f);
                board.MoveTo(SideLook(1f, false, 0f), 1f);
                return;
            }

            var target = slide.Value.Target;
            var chosen = target == WatchSlideTarget.Settings;
            gear.MoveTo(new Look(Vector2.zero, chosen ? 76f : 26f, chosen ? Color.white : Faint), step);
            howTo.MoveTo(SideLook(-1f, target == WatchSlideTarget.HowTo, -slide.Value.Lean), step);
            board.MoveTo(SideLook(1f, target == WatchSlideTarget.Board, slide.Value.Lean), step);
        }

        static Look SideLook(float side, bool chosen, float lean)
        {
            return chosen
                ? new Look(new Vector2(side * 46f, 0f), 64f, Color.white)
                : new Look(new Vector2(side * 60f, 0f), 30f, Color.Lerp(Faint, UiTokens.SecondaryLabel, lean));
        }

        static Mark DrawBook(Transform face)
        {
            var root = AddDrawing(face, "HowToMark");
            var ink = new List<Graphic>();
            foreach (var side in new[] { -1f, 1f })
            {
                var page = AddShape(root, "Page", new Vector2(43f, 62f), new Vector2(side * 23f, 0f), side * 8f, 9f, Faint);
                ink.Add(page);
                for (var line = -1; line <= 1; line++)
                {
                    AddShape(page.transform, "TextLine", new Vector2(27f, 7f), new Vector2(0f, line * 15f), 0f, 3f, Gap);
                }
            }

            return new Mark(root, ink.ToArray());
        }

        static Mark DrawBoard(Transform face)
        {
            var root = AddDrawing(face, "BoardMark");
            var ink = new List<Graphic> { AddShape(root, "Edge", new Vector2(96f, 70f), Vector2.zero, 0f, 16f, Faint) };
            AddShape(root, "Desk", new Vector2(80f, 54f), Vector2.zero, 0f, 9f, Gap);
            foreach (var side in new[] { -1f, 1f })
            {
                var eraser = AddShape(root, "Eraser", new Vector2(31f, 18f), new Vector2(side * 20f, side * 11f), -24f, 5f, Faint);
                ink.Add(eraser);
                AddShape(eraser.transform, "Sleeve", new Vector2(6f, 20f), new Vector2(-4f, 0f), 0f, 1f, Gap);
            }

            return new Mark(root, ink.ToArray());
        }

        static RectTransform AddDrawing(Transform face, string name)
        {
            var root = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            root.SetParent(face, false);
            root.sizeDelta = Vector2.one * DrawingBox;
            return root;
        }

        static UiGlassGraphic AddShape(Transform parent, string name, Vector2 size, Vector2 position, float degrees, float corner, Color fill)
        {
            var shape = WorldCanvasFactory.AddSurface(parent, name, size, position, UiGlassKind.Plain, UiShape.Squircle, fill, corner);
            shape.transform.localRotation = Quaternion.Euler(0f, 0f, degrees);
            return shape;
        }

        readonly struct Look
        {
            public readonly Vector2 Position;
            public readonly float Size;
            public readonly Color Ink;

            public Look(Vector2 position, float size, Color ink)
            {
                Position = position;
                Size = size;
                Ink = ink;
            }
        }

        sealed class Mark
        {
            readonly RectTransform root;
            readonly Graphic[] ink;

            public Mark(RectTransform markRoot, params Graphic[] inkParts)
            {
                root = markRoot;
                ink = inkParts;
            }

            public void SetVisible(bool visible)
            {
                root.gameObject.SetActive(visible);
            }

            public void MoveTo(Look look, float step)
            {
                root.anchoredPosition = Vector2.Lerp(root.anchoredPosition, look.Position, step);
                root.localScale = Vector3.one * Mathf.Lerp(root.localScale.x, look.Size / root.sizeDelta.x, step);
                foreach (var part in ink)
                {
                    part.color = Color.Lerp(part.color, look.Ink, step);
                }
            }
        }
    }
}
