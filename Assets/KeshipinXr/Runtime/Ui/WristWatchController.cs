using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace KeshipinXr
{
    public sealed class WristWatchController : MonoBehaviour
    {
        const float CardScale = 0.0006f;
        const float ColumnWidth = 400f;
        const float RowHeight = UiTokens.Hit;

        public WatchUiState State { get; private set; } = WatchUiState.Hidden;
        public bool CardSelected { get; set; }
        public bool ConsumedPress { get; private set; }
        public Transform SettingsRoot => settingsCanvas.transform;

        XrSettings settings;
        Camera viewCamera;
        Canvas watchCanvas;
        GameObject watchBody;
        Canvas cardCanvas;
        Canvas settingsCanvas;
        WorldButton faceButton;
        WorldButton cardButton;
        WorldButton[] settingButtons;
        CanvasGroup cardGroup;
        CanvasGroup settingsGroup;
        UiGlassGraphic settingsPanel;
        Text settingsTitle;
        Text cardState;
        Text[] groupTitles;
        float cardAppear;
        float settingsAppear;
        bool wasTouching;
        bool inMatch;
        bool settingsJustOpened;

        public void Bind(XrSettings xrSettings, Camera camera)
        {
            settings = xrSettings;
            viewCamera = camera;
            BuildWatch();
            BuildCard();
            BuildSettings();
            RefreshLabels();
        }

        public void SetInMatch(bool value)
        {
            inMatch = value;
        }

        public void Tick(HandPoseReader hands, bool shotBusy, bool cardAllowed)
        {
            ConsumedPress = false;
            var desktop = hands.UsingDesktopFallback;
            var watchHand = hands.WatchHand(settings.WatchOnLeft);
            var other = hands.Dominant(settings.WatchOnLeft);
            var head = viewCamera.transform;

            if (desktop)
            {
                var side = settings.WatchOnLeft ? -1f : 1f;
                var offset = head.right * Mathf.Clamp(viewCamera.aspect * 0.288f - 0.17f, 0.22f, 0.4f) * side - head.up * 0.15f;
                transform.SetPositionAndRotation(head.position + head.forward * 0.5f + offset, Quaternion.LookRotation(head.forward + offset, head.up));
            }
            else if (watchHand.Tracked)
            {
                var wrist = watchHand.Wrist;
                var back = wrist.rotation * Vector3.up;
                transform.SetPositionAndRotation(wrist.position + back * 0.03f, Quaternion.LookRotation(-back, wrist.rotation * Vector3.forward));
            }

            var faceVisible = desktop || (watchHand.Tracked && IsFaceVisible());
            var showFace = faceVisible && !(desktop && State == WatchUiState.SettingsOpen);
            watchCanvas.gameObject.SetActive(showFace);
            if (watchBody != null)
            {
                watchBody.SetActive(showFace);
            }
            faceButton.SetText(DateTime.Now.ToString("HH:mm"));
            faceButton.SetReduceMotion(settings.ReduceEffects);
            cardButton.SetReduceMotion(settings.ReduceEffects);

            var press = desktop ? DesktopPressed() : other.Tracked && !wasTouching;
            var finger = other.Tracked ? other.IndexTip.position : head.position - head.forward;

            if (State == WatchUiState.SettingsOpen)
            {
                var point = desktop ? WorldCanvasFactory.DesktopPoke(viewCamera, settingsCanvas.transform) : finger;
                var touching = false;
                foreach (var button in settingButtons)
                {
                    if (!button.gameObject.activeSelf)
                    {
                        continue;
                    }

                    button.Poke(point, press && !settingsJustOpened);
                    touching |= button.Hovered;
                }

                settingsJustOpened = false;
                ConsumedPress = desktop && press;
                TickSettingsAppear();
                wasTouching = touching;
                return;
            }

            if (!faceVisible)
            {
                State = WatchUiState.Hidden;
                HideCard();
                wasTouching = false;
                return;
            }

            var touched = false;
            if (cardAllowed)
            {
                State = WatchUiState.CardPresented;
                TickCard(desktop);
                cardButton.Poke(desktop ? WorldCanvasFactory.DesktopPoke(viewCamera, cardCanvas.transform) : finger, press && !shotBusy);
                touched = cardButton.Hovered;
                if (cardButton.ConsumePress())
                {
                    CardSelected = !CardSelected;
                    ConsumedPress = true;
                    RefreshLabels();
                }
            }
            else
            {
                State = WatchUiState.FaceVisible;
                HideCard();
            }

            faceButton.Poke(desktop ? WorldCanvasFactory.DesktopPoke(viewCamera, watchCanvas.transform) : finger, press && !shotBusy && !ConsumedPress);
            wasTouching = touched || faceButton.Hovered;
            if (faceButton.ConsumePress())
            {
                OpenSettings();
                ConsumedPress = true;
            }
        }

        public static bool ProbePress;

        public static bool DesktopPressed()
        {
            return ProbePress || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);
        }

        public WorldButton Find(string id)
        {
            if (id == faceButton.Id)
            {
                return faceButton;
            }

            if (id == cardButton.Id)
            {
                return cardButton;
            }

            return Array.Find(settingButtons, b => b.Id == id);
        }

        public bool ConsumeSetting(string id)
        {
            var button = Array.Find(settingButtons, b => b.Id == id);
            return button != null && button.ConsumePress();
        }

        public void CloseSettings()
        {
            State = WatchUiState.FaceVisible;
            settingsCanvas.gameObject.SetActive(false);
        }

        void TickCard(bool desktop)
        {
            cardCanvas.gameObject.SetActive(true);
            cardAppear = Mathf.MoveTowards(cardAppear, 1f, Time.unscaledDeltaTime * 4f);
            var ease = 1f - Mathf.Pow(1f - cardAppear, 3f);
            var head = viewCamera.transform;
            var inward = settings.WatchOnLeft ? 1f : -1f;
            var rest = desktop
                ? transform.position + head.up * 0.13f
                : transform.position + head.up * 0.11f + head.right * 0.06f * inward;
            var position = settings.ReduceEffects ? rest : Vector3.Lerp(transform.position, rest, ease);
            if (CardSelected && !settings.ReduceEffects)
            {
                position += (head.position - position).normalized * 0.02f;
            }

            cardCanvas.transform.SetPositionAndRotation(position, Quaternion.LookRotation(position - head.position, head.up));
            if (settings.ReduceEffects)
            {
                cardCanvas.transform.localScale = Vector3.one * CardScale;
                cardGroup.alpha = cardAppear;
                cardButton.Glass.SetLens(1f);
            }
            else
            {
                cardCanvas.transform.localScale = Vector3.one * CardScale * Mathf.Lerp(0.6f, 1f, ease);
                cardGroup.alpha = Mathf.Min(1f, cardAppear * 2f);
                cardButton.Glass.SetLens(Mathf.Lerp(2.5f, 1f, ease));
            }
        }

        void HideCard()
        {
            cardAppear = 0f;
            cardCanvas.gameObject.SetActive(false);
        }

        void TickSettingsAppear()
        {
            settingsAppear = Mathf.MoveTowards(settingsAppear, 1f, Time.unscaledDeltaTime / 0.18f);
            var ease = 1f - Mathf.Pow(1f - settingsAppear, 3f);
            settingsGroup.alpha = ease;
            var motion = !settings.ReduceEffects;
            settingsCanvas.transform.localScale = Vector3.one * UiTokens.MetresPerUnit * (0.4f / 0.72f) * (motion ? Mathf.Lerp(0.96f, 1f, ease) : 1f);
            settingsPanel.SetLens(motion ? Mathf.Lerp(2f, 1f, ease) : 1f);
        }

        public void RefreshLabels()
        {
            settingsTitle.text = settings.T("設定", "Settings");
            groupTitles[0].text = settings.T("サウンド", "Sound");
            groupTitles[1].text = settings.T("アクセシビリティ", "Accessibility");
            groupTitles[2].text = settings.T("操作と表示", "Controls & display");
            groupTitles[3].text = settings.T("盤面", "Board");

            SetRow("master", settings.T("全体の音量", "Master"), Level(settings.MasterVolume));
            SetRow("bgm", "BGM", Level(settings.BgmVolume));
            SetRow("se", settings.T("効果音", "Effects"), Level(settings.SeVolume));
            SetRow("ui", settings.T("UI 音", "Interface"), Level(settings.UiVolume));
            SetRow("power", settings.T("弾く強さ", "Shot power"), Level(settings.ShotStrength));
            SetRow("turn", settings.T("持ち時間", "Turn time"), settings.TurnSeconds.ToString("0") + settings.T(" 秒", " s"));
            SetRow("lang", settings.T("言語", "Language"), settings.Japanese ? "日本語" : "English");
            SetRow("watch", settings.T("時計をつける手", "Watch wrist"), settings.WatchOnLeft ? settings.T("左", "Left") : settings.T("右", "Right"));
            SetRow("board", settings.T("盤面を置き直す", "Move board"), "");
            SetToggle("fx", settings.T("演出を減らす", "Reduce effects"), settings.ReduceEffects);
            SetToggle("flash", settings.T("光を弱める", "Reduce flash"), settings.ReduceFlash);
            var quit = Find("quit");
            quit.SetText(settings.T("試合をやめる", "Quit match"));
            quit.SetReduceMotion(settings.ReduceEffects);
            quit.gameObject.SetActive(inMatch);
            var closePos = Find("close").Rect.anchoredPosition;
            closePos.x = inMatch ? 140f : 0f;
            Find("close").Rect.anchoredPosition = closePos;
            Find("close").SetText(settings.T("閉じる", "Close"));
            Find("close").SetReduceMotion(settings.ReduceEffects);

            cardButton.SetText("Ice Field");
            cardState.text = CardSelected ? settings.T("選択中", "Selected") : settings.T("机を凍らせる", "Freeze the desk");
            cardButton.SetFill(CardSelected ? UiGlassKind.Tinted : UiGlassKind.Regular, UiShape.Squircle, CardSelected ? UiTokens.IceSelectedFill : UiTokens.IceFill, UiTokens.Space32 + UiTokens.Space8);
        }

        static string Level(float value)
        {
            return Mathf.RoundToInt(value * 100f) + "%";
        }

        void SetRow(string id, string label, string value)
        {
            var row = Find(id);
            row.SetText(label);
            row.SetValue(value);
            row.SetReduceMotion(settings.ReduceEffects);
        }

        void SetToggle(string id, string label, bool on)
        {
            SetRow(id, label, "");
            Find(id).SetToggle(on);
        }

        public void OpenSettings()
        {
            State = WatchUiState.SettingsOpen;
            settingsCanvas.gameObject.SetActive(true);
            var pose = WorldCanvasFactory.InFrontOf(viewCamera.transform, 0.4f);
            settingsCanvas.transform.SetPositionAndRotation(pose.position, pose.rotation);
            settingsAppear = 0f;
            settingsJustOpened = true;
            TickSettingsAppear();
            HideCard();
            RefreshLabels();
        }

        bool IsFaceVisible()
        {
            var toWatch = (transform.position - viewCamera.transform.position).normalized;
            return Vector3.Dot(viewCamera.transform.forward, toWatch) > 0.6f && Vector3.Dot(transform.forward, toWatch) > 0.5f;
        }

        void BuildWatch()
        {
            var body = watchBody = XrVisuals.Instantiate(XrVisuals.WatchBody, transform);
            if (body != null)
            {
                body.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                body.transform.localPosition = new Vector3(0f, 0f, 0.012f);
                body.transform.localScale = Vector3.one * 1.85f;
                XrMaterials.PaintAll(body, XrMaterials.CreateLit(new Color(0.42f, 0.45f, 0.5f)));
            }

            watchCanvas = WorldCanvasFactory.Create("WatchFace", transform, new Vector2(180f, 180f), 1);
            watchCanvas.transform.localScale = Vector3.one * 0.00045f;
            faceButton = WorldButton.Create(watchCanvas.transform, "face");
            faceButton.Build("", new Vector2(180f, 180f), UiButtonRole.Secondary, UiShape.Circle, UiGlassKind.Regular);
            faceButton.SetFontSize(52);
        }

        void BuildCard()
        {
            cardCanvas = WorldCanvasFactory.Create("IceCard", transform, new Vector2(150f, 200f), 1);
            cardCanvas.transform.localScale = Vector3.one * CardScale;
            cardGroup = cardCanvas.GetComponent<CanvasGroup>();
            cardButton = WorldButton.Create(cardCanvas.transform, "card");
            cardButton.Build("Ice Field", new Vector2(150f, 200f), UiButtonRole.Secondary, UiShape.Squircle, UiGlassKind.Regular);
            cardButton.SetFontSize(Mathf.RoundToInt(UiTokens.ButtonText));
            var label = cardButton.transform.Find("Label").GetComponent<Text>();
            label.font = WorldCanvasFactory.UiFont(true);
            label.rectTransform.offsetMax = new Vector2(-UiTokens.Space8, -UiTokens.Space32 * 2f);
            cardState = WorldCanvasFactory.AddLabel(cardButton.transform, "State", new Vector2(140f, 28f), new Vector2(0f, -68f), UiTokens.CaptionSize, TextAnchor.MiddleCenter, UiTokens.Label);

            var mesh = XrVisuals.Instantiate(XrVisuals.IceCard, cardButton.transform);
            if (mesh != null)
            {
                mesh.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                mesh.transform.localPosition = new Vector3(0f, 40f, -12f);
                mesh.transform.localScale = Vector3.one * 1200f;
                XrMaterials.PaintAll(mesh, XrMaterials.CreateUnlit(new Color(0.75f, 0.95f, 1f)));
            }

            cardCanvas.gameObject.SetActive(false);
        }

        void BuildSettings()
        {
            var size = new Vector2(ColumnWidth * 2f + UiTokens.Space24 + UiTokens.Space32 * 2f, 660f);
            settingsCanvas = WorldCanvasFactory.Create("SettingsMenu", null, size, 2);
            settingsGroup = settingsCanvas.GetComponent<CanvasGroup>();
            settingsPanel = WorldCanvasFactory.AddPanel(settingsCanvas.transform, size);
            var top = size.y * 0.5f - UiTokens.Space32;
            settingsTitle = WorldCanvasFactory.AddLabel(settingsCanvas.transform, "Title", new Vector2(600f, 48f), new Vector2(0f, top - 20f), UiTokens.TitleSize, TextAnchor.MiddleCenter, UiTokens.Label, true);

            var list = new List<WorldButton>();
            groupTitles = new Text[4];
            var dx = (ColumnWidth + UiTokens.Space24) * 0.5f;
            var start = top - 60f;
            var left = AddGroup(list, 0, -dx, start, "master", "bgm", "se", "ui");
            AddGroup(list, 1, -dx, left, "fx", "flash");
            var right = AddGroup(list, 2, dx, start, "power", "turn", "lang", "watch");
            AddGroup(list, 3, dx, right, "board");
            var quit = WorldButton.Create(settingsCanvas.transform, "quit");
            quit.Build("", new Vector2(240f, UiTokens.Hit), UiButtonRole.Destructive, UiShape.Squircle, UiGlassKind.Plain);
            quit.Rect.anchoredPosition = new Vector2(-140f, -size.y * 0.5f + UiTokens.Space32 + UiTokens.Hit * 0.5f);
            list.Add(quit);

            var close = WorldButton.Create(settingsCanvas.transform, "close");
            close.Build("", new Vector2(240f, UiTokens.Hit), UiButtonRole.Cancel, UiShape.Squircle, UiGlassKind.Clear);
            close.Rect.anchoredPosition = new Vector2(0f, -size.y * 0.5f + UiTokens.Space32 + UiTokens.Hit * 0.5f);
            list.Add(close);
            settingButtons = list.ToArray();
            settingsCanvas.gameObject.SetActive(false);
        }

        float AddGroup(List<WorldButton> list, int index, float x, float top, params string[] ids)
        {
            groupTitles[index] = WorldCanvasFactory.AddLabel(settingsCanvas.transform, "Group" + index, new Vector2(ColumnWidth - UiTokens.Space32, 28f), new Vector2(x, top - 14f), UiTokens.CaptionSize, TextAnchor.MiddleLeft, UiTokens.SecondaryLabel);
            var y = top - 32f;
            var height = RowHeight * ids.Length;
            WorldCanvasFactory.AddSurface(settingsCanvas.transform, "GroupSurface" + index, new Vector2(ColumnWidth, height), new Vector2(x, y - height * 0.5f), UiGlassKind.Plain, UiShape.Squircle, UiTokens.PlainFill, UiTokens.InnerCorner);
            foreach (var id in ids)
            {
                var row = WorldButton.Create(settingsCanvas.transform, id);
                row.BuildRow(new Vector2(ColumnWidth, RowHeight), id == "quit" ? UiButtonRole.Destructive : UiButtonRole.Secondary);
                row.Rect.anchoredPosition = new Vector2(x, y - RowHeight * 0.5f);
                if (id == "fx" || id == "flash")
                {
                    row.AddToggle();
                }

                list.Add(row);
                y -= RowHeight;
            }

            return y - UiTokens.Space16;
        }
    }
}
