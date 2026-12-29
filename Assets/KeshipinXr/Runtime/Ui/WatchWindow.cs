using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace KeshipinXr
{
    /// <summary>A window that the watch opens. It follows the head until its lock is closed, and starts following again each time it opens.</summary>
    public sealed class WatchWindow
    {
        const float Distance = 0.4f;
        const float Scale = UiTokens.MetresPerUnit * (Distance / 0.72f);

        public readonly List<WorldButton> Buttons = new List<WorldButton>();
        public readonly WorldButton Close;
        public Transform Root => canvas.transform;
        public bool Pinned => anchor.Pinned;

        readonly WindowAnchor anchor = new WindowAnchor();
        readonly Vector2 size;
        readonly Canvas canvas;
        readonly CanvasGroup group;
        readonly UiGlassGraphic panel;
        readonly Text title;
        readonly PinLock pin;
        float appear;
        bool justOpened;

        public WatchWindow(string name, Vector2 windowSize, string pinId, string closeId)
        {
            size = windowSize;
            canvas = WorldCanvasFactory.Create(name, null, size, 2);
            group = canvas.GetComponent<CanvasGroup>();
            panel = WorldCanvasFactory.AddPanel(Root, size);
            title = WorldCanvasFactory.AddTitle(Root, size.x - (UiTokens.Space16 + (UiTokens.Hit + UiTokens.Space8) * 2f) * 2f);
            title.rectTransform.anchoredPosition = new Vector2(0f, WorldCanvasFactory.HeaderSlot(size, 1).y);
            Close = WorldButton.CreateIcon(Root, closeId, UiGlyph.Close);
            Close.Rect.anchoredPosition = WorldCanvasFactory.HeaderSlot(size, 1);
            pin = PinLock.Create(Root, pinId);
            pin.Button.Rect.anchoredPosition = WorldCanvasFactory.HeaderSlot(size, 1, 1);
            Buttons.Add(Close);
            Buttons.Add(pin.Button);
            canvas.gameObject.SetActive(false);
        }

        public WorldButton Pin => pin.Button;

        public WorldButton Find(string id)
        {
            return Buttons.Find(b => b.Id == id);
        }

        public void SetTitle(string text)
        {
            title.text = text;
            WorldCanvasFactory.FitText(title, UiTokens.TitleSize);
        }

        /// <summary>Makes the panel taller while its header stays where it is.</summary>
        public void GrowDown(float extra)
        {
            panel.rectTransform.sizeDelta = size + Vector2.up * extra;
            panel.rectTransform.anchoredPosition = Vector2.down * extra * 0.5f;
        }

        public void Show(Transform head, bool reduceEffects)
        {
            canvas.gameObject.SetActive(true);
            anchor.Follow();
            appear = 0f;
            justOpened = true;
            Follow(head, reduceEffects);
        }

        public void Hide()
        {
            canvas.gameObject.SetActive(false);
        }

        public void TogglePin()
        {
            if (anchor.Pinned)
            {
                anchor.Follow();
            }
            else
            {
                anchor.Pin();
            }
        }

        public void Follow(Transform head, bool reduceEffects)
        {
            anchor.Tick(Root, head, Distance);
            pin.Show(anchor.Pinned ? PinVisual.Pinned : PinVisual.Following, reduceEffects);
            Close.SetReduceMotion(reduceEffects);
            appear = Mathf.MoveTowards(appear, 1f, Time.unscaledDeltaTime / 0.18f);
            var ease = 1f - Mathf.Pow(1f - appear, 3f);
            group.alpha = ease;
            Root.localScale = Vector3.one * Scale * (reduceEffects ? 1f : Mathf.Lerp(0.96f, 1f, ease));
            panel.SetLens(reduceEffects ? 1f : Mathf.Lerp(2f, 1f, ease));
        }

        /// <summary>Returns whether the pointer is on a button. The press that opened the window never reaches its buttons.</summary>
        public bool Poke(Vector3 point, bool press)
        {
            var touching = false;
            foreach (var button in Buttons)
            {
                if (!button.gameObject.activeSelf)
                {
                    continue;
                }

                button.Poke(point, press && !justOpened);
                touching |= button.Hovered;
            }

            justOpened = false;
            return touching;
        }
    }
}
