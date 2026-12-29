using System;
using UnityEngine;
using UnityEngine.UI;

namespace KeshipinXr
{
    public enum PinVisual
    {
        Following = 0,
        Pinned = 1
    }

    /// <summary>The lock button on every window. An open light lock follows the head, and a closed red one stays in the room.</summary>
    public sealed class PinLock : MonoBehaviour
    {
        const float OpenAngle = -34f;

        /// <summary>Where the right leg of the shackle meets the body, in icon texture coordinates.</summary>
        static readonly Vector2 Hinge = new Vector2(16f, 12f) / UiGlyphs.ViewBox;

        public WorldButton Button { get; private set; }
        public PinVisual Visual { get; private set; }

        RawImage shackle;
        RawImage body;
        float closed01;
        bool reduceMotion;

        public static PinLock Create(Transform parent, string id)
        {
            var button = WorldButton.CreateRound(parent, id);
            var pin = button.gameObject.AddComponent<PinLock>();
            pin.Button = button;
            pin.shackle = WorldCanvasFactory.AddIcon(button.transform, UiGlyph.LockShackle, UiTokens.IconSize, (Hinge - Vector2.one * 0.5f) * UiTokens.IconSize, UiTokens.Label);
            pin.shackle.rectTransform.pivot = Hinge;
            pin.body = WorldCanvasFactory.AddIcon(button.transform, UiGlyph.LockBody, UiTokens.IconSize, Vector2.zero, UiTokens.Label);
            pin.Pose();
            return pin;
        }

        public void Show(PinVisual visual, bool reduceEffects)
        {
            Visual = visual;
            reduceMotion = reduceEffects;
            Button.SetReduceMotion(reduceEffects);
        }

        void Update()
        {
            var target = Closed(Visual);
            closed01 = reduceMotion ? target : Mathf.Lerp(closed01, target, 1f - Mathf.Exp(-UiTokens.EaseRate * Time.unscaledDeltaTime));
            Pose();
        }

        void Pose()
        {
            shackle.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(OpenAngle, 0f, closed01));
            shackle.color = body.color = Color.Lerp(UiTokens.Label, UiTokens.PinnedInk, closed01);
        }

        static float Closed(PinVisual visual)
        {
            switch (visual)
            {
                case PinVisual.Following:
                    return 0f;
                case PinVisual.Pinned:
                    return 1f;
                default:
                    throw new ArgumentOutOfRangeException(nameof(visual), visual, null);
            }
        }
    }
}
