using UnityEngine;
using UnityEngine.UI;

namespace KeshipinXr
{
    /// <summary>A read-only list of what is on the board, plus the turn during a match.</summary>
    public sealed class BoardStatusWindow
    {
        const float Width = 600f;
        const int BoardRows = 4;
        const int MatchRows = 3;

        public readonly WatchWindow Window;

        readonly UiGlassGraphic surface;
        readonly float top;
        readonly Text[] labels = new Text[BoardRows + MatchRows];
        readonly Text[] values = new Text[BoardRows + MatchRows];

        public BoardStatusWindow()
        {
            var size = new Vector2(Width, UiTokens.HeaderHeight + UiTokens.Space16 + UiTokens.Hit * BoardRows + UiTokens.Space32);
            Window = new WatchWindow("BoardStatusWindow", size, "boardPin", "boardClose");
            top = size.y * 0.5f - UiTokens.HeaderHeight - UiTokens.Space16;
            var inner = Width - UiTokens.Space32 * 2f;
            surface = WorldCanvasFactory.AddSurface(Window.Root, "Rows", new Vector2(inner, UiTokens.Hit), Vector2.zero, UiGlassKind.Plain, UiShape.Squircle, UiTokens.PlainFill, UiTokens.InnerCorner);
            var column = (inner - UiTokens.Space24 * 2f) * 0.5f;
            for (var i = 0; i < labels.Length; i++)
            {
                var y = top - UiTokens.Hit * (i + 0.5f);
                labels[i] = WorldCanvasFactory.AddLabel(Window.Root, "Label" + i, new Vector2(column, UiTokens.Hit), new Vector2(-column * 0.5f, y), UiTokens.BodySize, TextAnchor.MiddleLeft, UiTokens.SecondaryLabel);
                values[i] = WorldCanvasFactory.AddLabel(Window.Root, "Value" + i, new Vector2(column, UiTokens.Hit), new Vector2(column * 0.5f, y), UiTokens.BodySize, TextAnchor.MiddleRight, UiTokens.Label);
            }
        }

        public string Value(int row)
        {
            return values[row].gameObject.activeSelf ? values[row].text : "";
        }

        public void Refresh(WatchBoardGlance glance, XrSettings settings)
        {
            Window.SetTitle(settings.T("盤面", "Board"));
            SetRow(0, settings.T("机の上の盤面", "Board on the desk"), glance.BoardPlaced ? settings.T("置いてある", "Placed") : settings.T("まだ置いていない", "Not placed yet"));
            SetRow(1, settings.T("障害物", "Obstacles"), glance.Obstacles + settings.T(" 個", ""));
            SetRow(2, settings.T("氷", "Ice"), PatchText(glance.IcePatches, glance.IceRemaining, settings));
            SetRow(3, settings.T("ゴム面", "Bounce pad"), PatchText(glance.BouncePads, glance.BounceRemaining, settings));
            if (glance.Turn is WatchTurnGlance turn)
            {
                SetRow(4, settings.T("今の番", "Turn"), turn.Side == 0 ? settings.T("あなた", "You") : "CPU");
                SetRow(5, settings.T("残り時間", "Time left"), turn.SecondsLeft is float left ? settings.Seconds(left) : settings.T("止まるまで待つ", "Wait for it to stop"));
                SetRow(6, settings.T("効果", "Effects"), string.IsNullOrEmpty(glance.Effects) ? settings.T("なし", "None") : glance.Effects);
            }

            Layout(glance.Turn.HasValue ? BoardRows + MatchRows : BoardRows);
        }

        static string PatchText(int count, float[] remaining, XrSettings settings)
        {
            if (count == 0)
            {
                return settings.T("なし", "None");
            }

            var times = settings.Seconds(remaining[0]);
            for (var i = 1; i < remaining.Length; i++)
            {
                times += settings.T("、", ", ") + settings.Seconds(remaining[i]);
            }

            return settings.T(count + " か所、あと " + times, count + " (" + times + " left)");
        }

        void SetRow(int row, string label, string value)
        {
            labels[row].text = label;
            values[row].text = value;
            WorldCanvasFactory.FitText(labels[row], UiTokens.BodySize);
            WorldCanvasFactory.FitText(values[row], UiTokens.BodySize);
        }

        void Layout(int rows)
        {
            for (var i = 0; i < labels.Length; i++)
            {
                labels[i].gameObject.SetActive(i < rows);
                values[i].gameObject.SetActive(i < rows);
            }

            var height = UiTokens.Hit * rows;
            surface.rectTransform.sizeDelta = new Vector2(surface.rectTransform.sizeDelta.x, height);
            surface.rectTransform.anchoredPosition = new Vector2(0f, top - height * 0.5f);
            Window.GrowDown(UiTokens.Hit * (rows - BoardRows));
        }
    }
}
