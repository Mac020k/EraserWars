using UnityEngine;
using UnityEngine.UI;

namespace KeshipinXr
{
    /// <summary>Four short lines that explain how to play.</summary>
    public sealed class HowToWindow
    {
        const float Width = 640f;
        const float LineHeight = 64f;
        const int LineCount = 4;

        public readonly WatchWindow Window;

        readonly Text[] lines = new Text[LineCount];

        public HowToWindow()
        {
            var size = new Vector2(Width, UiTokens.HeaderHeight + UiTokens.Space16 + LineHeight * LineCount + UiTokens.Space32);
            Window = new WatchWindow("HowToWindow", size, "howToPin", "howToClose");
            var top = size.y * 0.5f - UiTokens.HeaderHeight - UiTokens.Space16;
            var inner = Width - UiTokens.Space32 * 2f;
            WorldCanvasFactory.AddSurface(Window.Root, "Lines", new Vector2(inner, LineHeight * LineCount), new Vector2(0f, top - LineHeight * LineCount * 0.5f), UiGlassKind.Plain, UiShape.Squircle, UiTokens.PlainFill, UiTokens.InnerCorner);
            for (var i = 0; i < LineCount; i++)
            {
                lines[i] = WorldCanvasFactory.AddLabel(Window.Root, "Line" + i, new Vector2(inner - UiTokens.Space24 * 2f, LineHeight), new Vector2(0f, top - LineHeight * (i + 0.5f)), UiTokens.BodySize, TextAnchor.MiddleLeft, UiTokens.Label);
            }
        }

        public void Refresh(XrSettings settings)
        {
            Window.SetTitle(settings.T("遊び方", "How to play"));
            lines[0].text = settings.T("近くの消しゴムは、指で弾く。", "Flick an eraser that is close to you.");
            lines[1].text = settings.T("遠くの消しゴムは、つまんで引いて離す。", "Pinch, pull, and release an eraser that is far away.");
            lines[2].text = settings.T("自分の番にカードを 1 枚使える。長押しで説明を読む。", "On your turn, use one card. Hold a card to read it.");
            lines[3].text = settings.T("相手の消しゴムが落ちたら勝ち。", "You win when the opponent's eraser falls off.");
            foreach (var line in lines)
            {
                WorldCanvasFactory.FitText(line, UiTokens.BodySize);
            }
        }
    }
}
