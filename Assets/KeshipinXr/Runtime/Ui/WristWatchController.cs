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
        public bool SettingsPinned => settingsAnchor.Pinned;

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
        Transform gear;
        readonly WindowAnchor settingsAnchor = new WindowAnchor();
        float cardAppear;
        float settingsAppear;
        float gearScale = 0.7f;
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
                settingsAnchor.Tick(settingsCanvas.transform, head, 0.4f);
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
                TickGear(false);
                return;
            }

            if (!faceVisible)
            {
                State = WatchUiState.Hidden;
                HideCard();
                wasTouching = false;
                TickGear(false);
                return;
            }

            faceButton.Poke(desktop ? WorldCanvasFactory.DesktopPoke(viewCamera, watchCanvas.transform) : finger, press && !shotBusy);
            var touched = false;
            if (cardAllowed && !faceButton.Hovered)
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
                if (!cardAllowed)
                {
                    HideCard();
                }
                else
                {
                    TickCard(desktop);
                }
            }

            wasTouching = touched || faceButton.Hovered;
            TickGear(faceButton.Hovered);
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

        public void TogglePin()
        {
            if (settingsAnchor.Pinned)
            {
                settingsAnchor.Follow();
            }
            else
            {
                settingsAnchor.Pin();
            }

            RefreshLabels();
        }

        public void CloseSettings()
        {
            State = WatchUiState.FaceVisible;
            settingsCanvas.gameObject.SetActive(false);
            settingsAnchor.Follow();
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

        void TickGear(bool hovered)
        {
            if (gear == null)
            {
                return;
            }

            var target = hovered ? 1.35f : 0.7f;
            gearScale = settings.ReduceEffects ? target : Mathf.Lerp(gearScale, target, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
            gear.localScale = Vector3.one * gearScale;
        }

        public void RefreshLabels()
        {
            settingsTitle.fontSize = UiTokens.Size(UiTokens.TitleSize);
            settingsTitle.text = settings.T("設定", "Settings");
            for (var i = 0; i < groupTitles.Length; i++)
            {
                groupTitles[i].fontSize = UiTokens.Size(UiTokens.CaptionSize);
            }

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
            SetRow("text", settings.T("文字サイズ", "Text size"), Level(settings.TextScale));
            SetRow("view", settings.T("表示", "View"), ViewLabel());
            SetRow("board", settings.T("盤面を置き直す", "Move board"), "");
            SetToggle("fx", settings.T("演出を減らす", "Reduce effects"), settings.ReduceEffects);
            SetToggle("flash", settings.T("光を弱める", "Reduce flash"), settings.ReduceFlash);
            var quit = Find("quit");
            quit.SetText(settings.T("試合をやめる", "Quit match"));
            quit.SetReduceMotion(settings.ReduceEffects);
            quit.gameObject.SetActive(inMatch);
            Find("close").SetText(settings.T("閉じる", "Close"));
            Find("close").SetReduceMotion(settings.ReduceEffects);
            Find("exit").SetText(settings.T("アプリを閉じる", "Close app"));
            Find("exit").SetReduceMotion(settings.ReduceEffects);
            Find("home").SetText(settings.T("ホームへ戻る", "Home"));
            Find("home").SetReduceMotion(settings.ReduceEffects);
            Find("pin").SetText(settingsAnchor.Pinned ? settings.T("追従", "Follow") : settings.T("固定", "Pin"));
            Find("pin").SetReduceMotion(settings.ReduceEffects);
            LayoutFooter();

            cardButton.SetText("Ice Field");
            cardButton.ApplyTextScale();
            cardState.fontSize = UiTokens.Size(UiTokens.CaptionSize);
            cardState.text = CardSelected ? settings.T("選択中", "Selected") : settings.T("机を凍らせる", "Freeze the desk");
            cardButton.SetFill(CardSelected ? UiGlassKind.Tinted : UiGlassKind.Regular, UiShape.Squircle, CardSelected ? UiTokens.IceSelectedFill : UiTokens.IceFill, UiTokens.Space32 + UiTokens.Space8);
            faceButton.ApplyTextScale();
            foreach (var button in settingButtons)
            {
                button.ApplyTextScale();
            }
        }

        string ViewLabel()
        {
            switch (settings.View)
            {
                case ViewMode.Passthrough:
                    return settings.T("現実", "Real");
                case ViewMode.DeskTexture:
                    return settings.T("机", "Desk");
                case ViewMode.FullVr:
                    return "VR";
                default:
                    throw new ArgumentOutOfRangeException(nameof(settings.View), settings.View, null);
            }
        }

        void LayoutFooter()
        {
            var lower = Find("exit").Rect.anchoredPosition.y;
            var upper = lower + UiTokens.Hit + UiTokens.Space8;
            Find("exit").Rect.sizeDelta = new Vector2(240f, UiTokens.Hit);
            Find("home").Rect.sizeDelta = new Vector2(240f, UiTokens.Hit);
            Find("exit").Rect.anchoredPosition = new Vector2(-130f, lower);
            Find("home").Rect.anchoredPosition = new Vector2(130f, lower);
            if (inMatch)
            {
                Find("quit").Rect.sizeDelta = new Vector2(240f, UiTokens.Hit);
                Find("close").Rect.sizeDelta = new Vector2(240f, UiTokens.Hit);
                Find("quit").Rect.anchoredPosition = new Vector2(-130f, upper);
                Find("close").Rect.anchoredPosition = new Vector2(130f, upper);
            }
            else
            {
                Find("close").Rect.sizeDelta = new Vector2(240f, UiTokens.Hit);
                Find("close").Rect.anchoredPosition = new Vector2(0f, upper);
            }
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
            settingsAnchor.Follow();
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
                XrMaterials.PaintWatch(body);
            }

            watchCanvas = WorldCanvasFactory.Create("WatchFace", transform, new Vector2(180f, 180f), 1);
            watchCanvas.transform.localScale = Vector3.one * 0.00045f;
            faceButton = WorldButton.Create(watchCanvas.transform, "face");
            faceButton.Build("", new Vector2(180f, 180f), UiButtonRole.Secondary, UiShape.Circle, UiGlassKind.Regular);
            faceButton.SetFontSize(52);
            var digits = faceButton.transform.Find("Label") as RectTransform;
            digits.offsetMin = new Vector2(8f, 36f);
            digits.offsetMax = new Vector2(-8f, -8f);
            BuildGear(faceButton.transform);
        }

        void BuildGear(Transform parent)
        {
            var root = new GameObject("GearMark", typeof(RectTransform));
            root.transform.SetParent(parent, false);
            gear = root.transform;
            var rect = (RectTransform)gear;
            rect.sizeDelta = new Vector2(36f, 36f);
            rect.anchoredPosition = new Vector2(0f, -48f);
            WorldCanvasFactory.AddSurface(gear, "Hub", new Vector2(14f, 14f), Vector2.zero, UiGlassKind.Plain, UiShape.Circle, UiTokens.SecondaryLabel);
            for (var i = 0; i < 8; i++)
            {
                var angle = i * 45f * Mathf.Deg2Rad;
                var tooth = WorldCanvasFactory.AddSurface(gear, "Tooth" + i, new Vector2(8f, 10f), new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 12f, UiGlassKind.Plain, UiShape.Squircle, UiTokens.SecondaryLabel, 3f);
                tooth.rectTransform.localRotation = Quaternion.Euler(0f, 0f, i * 45f);
            }

            gear.localScale = Vector3.one * gearScale;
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
            var size = new Vector2(ColumnWidth * 2f + UiTokens.Space24 + UiTokens.Space32 * 2f, 860f);
            settingsCanvas = WorldCanvasFactory.Create("SettingsMenu", null, size, 2);
            settingsGroup = settingsCanvas.GetComponent<CanvasGroup>();
            settingsPanel = WorldCanvasFactory.AddPanel(settingsCanvas.transform, size);
            var top = size.y * 0.5f - UiTokens.Space32;
            settingsTitle = WorldCanvasFactory.AddLabel(settingsCanvas.transform, "Title", new Vector2(420f, 48f), new Vector2(-24f, top - 20f), UiTokens.TitleSize, TextAnchor.MiddleCenter, UiTokens.Label, true);

            var list = new List<WorldButton>();
            groupTitles = new Text[4];
            var dx = (ColumnWidth + UiTokens.Space24) * 0.5f;
            var start = top - 60f;
            var left = AddGroup(list, 0, -dx, start, "master", "bgm", "se", "ui");
            AddGroup(list, 1, -dx, left, "fx", "flash");
            var right = AddGroup(list, 2, dx, start, "power", "turn", "lang", "watch", "text", "view");
            AddGroup(list, 3, dx, right, "board");
            var footerY = -size.y * 0.5f + UiTokens.Space32 + UiTokens.Hit * 0.5f;
            var footerTop = footerY + UiTokens.Hit + UiTokens.Space8;
            list.Add(MakeFooter(settingsCanvas.transform, "quit", UiButtonRole.Destructive, UiGlassKind.Plain, footerTop));
            list.Add(MakeFooter(settingsCanvas.transform, "close", UiButtonRole.Cancel, UiGlassKind.Clear, footerTop));
            list.Add(MakeFooter(settingsCanvas.transform, "exit", UiButtonRole.Destructive, UiGlassKind.Plain, footerY));
            list.Add(MakeFooter(settingsCanvas.transform, "home", UiButtonRole.Secondary, UiGlassKind.Clear, footerY));
            var pin = WorldButton.Create(settingsCanvas.transform, "pin");
            pin.Build("", new Vector2(72f, 56f), UiButtonRole.Secondary, UiShape.Squircle, UiGlassKind.Clear);
            pin.Rect.anchoredPosition = new Vector2(size.x * 0.5f - 56f, size.y * 0.5f - 36f);
            list.Add(pin);
            settingButtons = list.ToArray();
            settingsCanvas.gameObject.SetActive(false);
        }

        static WorldButton MakeFooter(Transform parent, string id, UiButtonRole role, UiGlassKind kind, float y)
        {
            var button = WorldButton.Create(parent, id);
            button.Build("", new Vector2(240f, UiTokens.Hit), role, UiShape.Squircle, kind);
            button.Rect.anchoredPosition = new Vector2(0f, y);
            return button;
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
