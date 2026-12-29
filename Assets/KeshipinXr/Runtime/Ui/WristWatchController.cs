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
        const float FanSpacing = 0.068f;
        const float ColumnWidth = 400f;
        const float RowHeight = UiTokens.Hit;
        const float InspectSeconds = 0.45f;
        const float InspectScale = 2f;
        const float FooterHeight = UiTokens.Space16 + UiTokens.Hit;
        static readonly Vector2 SettingsSize = new Vector2(ColumnWidth * 2f + UiTokens.Space24 + UiTokens.Space32 * 2f, 624f);

        public WatchUiState State { get; private set; } = WatchUiState.Hidden;
        public CardTurnUse CardUse { get; private set; } = CardTurnUse.Available;
        public CardInspect CardView { get; private set; } = CardInspect.Idle;
        public bool CardSelected => CardUse == CardTurnUse.Selected && selectedKind.HasValue && MagicCard.PlacesOnDesk(selectedKind.Value);
        public MagicCardKind? SelectedKind => selectedKind;
        public MagicCardKind? InspectingKind => CardView == CardInspect.Inspecting && pressedCard >= 0 ? cards[pressedCard].Kind : null;
        public int CardCount => cards.Length;

        public MagicCardKind CardKindAt(int index)
        {
            return cards[index].Kind;
        }

        public bool ConsumeSelfUse(out MagicCardKind kind)
        {
            if (!pendingSelfUse.HasValue)
            {
                kind = MagicCardKind.IceField;
                return false;
            }

            kind = pendingSelfUse.Value;
            pendingSelfUse = null;
            return true;
        }

        /// <summary>The pointer belongs to the watch, the card, or an open window this frame.</summary>
        public bool ConsumedPress { get; private set; }

        /// <summary>The watch or the card did something this frame that deserves a click sound.</summary>
        public bool Clicked { get; private set; }

        /// <summary>The held press on the watch face, or null.</summary>
        public WatchSlide? Slide { get; private set; }

        public bool OverlayOpen => OpenWindow != null;

        public WatchWindow OpenWindow
        {
            get
            {
                switch (State)
                {
                    case WatchUiState.Hidden:
                    case WatchUiState.FaceVisible:
                    case WatchUiState.CardPresented:
                        return null;
                    case WatchUiState.SettingsOpen:
                        return settingsWindow;
                    case WatchUiState.HowToOpen:
                        return howTo.Window;
                    case WatchUiState.BoardOpen:
                        return board.Window;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(State), State, null);
                }
            }
        }

        XrSettings settings;
        Camera viewCamera;
        Canvas watchCanvas;
        GameObject watchBody;
        WorldButton faceButton;
        WatchFaceMarks marks;
        readonly IceCardFace[] cards = new IceCardFace[MagicCard.Count];
        readonly Canvas[] cardCanvases = new Canvas[MagicCard.Count];
        readonly CanvasGroup[] cardGroups = new CanvasGroup[MagicCard.Count];
        WatchWindow settingsWindow;
        HowToWindow howTo;
        BoardStatusWindow board;
        Text[] groupTitles;
        float cardAppear;
        float cardOpen;
        float? cardPressedAt;
        int pressedCard = -1;
        MagicCardKind? selectedKind;
        MagicCardKind? pendingSelfUse;
        bool slideOnDesktop;
        bool wasTouching;
        bool inMatch;

        public void Bind(XrSettings xrSettings, Camera camera)
        {
            settings = xrSettings;
            viewCamera = camera;
            BuildWatch();
            BuildCard();
            BuildSettings();
            howTo = new HowToWindow();
            board = new BoardStatusWindow();
            RefreshLabels();
        }

        public void SetInMatch(bool value)
        {
            inMatch = value;
        }

        public void Tick(HandPoseReader hands, bool shotBusy, bool cardAllowed)
        {
            ConsumedPress = false;
            Clicked = false;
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
            var showFace = faceVisible && !(desktop && OverlayOpen);
            watchCanvas.gameObject.SetActive(showFace);
            if (watchBody != null)
            {
                watchBody.SetActive(showFace);
            }

            faceButton.SetText(DateTime.Now.ToString("HH:mm"));
            faceButton.SetReduceMotion(settings.ReduceEffects);

            var press = desktop ? DesktopPressed() : other.Tracked && !wasTouching;
            var finger = other.Tracked ? other.IndexTip.position : head.position - head.forward;

            var window = OpenWindow;
            if (window != null)
            {
                window.Follow(head, settings.ReduceEffects);
                wasTouching = window.Poke(desktop ? WorldCanvasFactory.DesktopPoke(viewCamera, window.Root) : finger, press);
                ConsumedPress = desktop && press;
                marks.Tick(null, false, settings.ReduceEffects);
                return;
            }

            if (!faceVisible)
            {
                State = WatchUiState.Hidden;
                Slide = null;
                HideCard();
                marks.Tick(null, false, settings.ReduceEffects);
                return;
            }

            var facePoint = desktop ? WorldCanvasFactory.DesktopPoke(viewCamera, watchCanvas.transform) : finger;
            faceButton.Poke(facePoint, press && !shotBusy);
            var local = transform.InverseTransformPoint(facePoint);
            var held = desktop ? hands.DesktopHeld : Mathf.Abs(local.z) < WorldButton.PokeDepthMeters;
            var interrupted = shotBusy || !(desktop || other.Tracked);
            var ended = TickSlide(local, held, desktop, interrupted);
            if (ended.HasValue)
            {
                Open(StateFor(ended.Value));
                ConsumedPress = true;
                Clicked = true;
                marks.Tick(null, false, settings.ReduceEffects);
                return;
            }

            ConsumedPress = Slide.HasValue;
            var touched = false;
            if (cardAllowed && !Slide.HasValue && (cardPressedAt.HasValue || !faceButton.Hovered))
            {
                State = WatchUiState.CardPresented;
                TickCard(desktop);
                touched = PokeFrontCard(desktop, finger, press && !shotBusy);
                if (pressedCard >= 0)
                {
                    var heldCard = desktop ? hands.DesktopHeld : cards[pressedCard].Button.Hovered;
                    TickCardPress(heldCard, cards[pressedCard].Button.Hovered);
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

            // A finger that was lost while touching must lift off before it can press again.
            if (desktop || other.Tracked)
            {
                wasTouching = touched || faceButton.Hovered || Slide.HasValue;
            }

            marks.Tick(Slide, faceButton.Hovered, settings.ReduceEffects);
        }

        /// <summary>Starts, moves, or ends the press on the face. Returns the window to open on the frame the press ends.</summary>
        WatchSlideTarget? TickSlide(Vector2 local, bool held, bool desktop, bool interrupted)
        {
            if (faceButton.ConsumePress())
            {
                Slide = WatchSlide.Begin(local);
                slideOnDesktop = desktop;
                return null;
            }

            if (!Slide.HasValue)
            {
                return null;
            }

            // Losing both hands in the Editor switches to the mouse, which must not count as a release.
            if (interrupted || desktop != slideOnDesktop)
            {
                Slide = null;
                return null;
            }

            if (held)
            {
                Slide = Slide.Value.MoveTo(local);
                if (!Slide.Value.LeftFace)
                {
                    return null;
                }
            }

            var target = Slide.Value.Target;
            Slide = null;
            return target;
        }

        static WatchUiState StateFor(WatchSlideTarget target)
        {
            switch (target)
            {
                case WatchSlideTarget.Settings:
                    return WatchUiState.SettingsOpen;
                case WatchSlideTarget.HowTo:
                    return WatchUiState.HowToOpen;
                case WatchSlideTarget.Board:
                    return WatchUiState.BoardOpen;
                default:
                    throw new ArgumentOutOfRangeException(nameof(target), target, null);
            }
        }

        /// <summary>Pokes only the card nearest the camera, so an overlapped card does not steal the press.</summary>
        bool PokeFrontCard(bool desktop, Vector3 finger, bool activate)
        {
            var away = viewCamera.transform.position - viewCamera.transform.forward;
            var front = -1;
            var nearest = float.PositiveInfinity;
            var points = new Vector3[cards.Length];
            for (var i = 0; i < cards.Length; i++)
            {
                points[i] = desktop ? WorldCanvasFactory.DesktopPoke(viewCamera, cardCanvases[i].transform) : finger;
                cards[i].Button.Poke(points[i], false);
                if (!cards[i].Button.Hovered)
                {
                    continue;
                }

                var distance = (points[i] - viewCamera.transform.position).sqrMagnitude;
                if (distance < nearest)
                {
                    nearest = distance;
                    front = i;
                }
            }

            for (var i = 0; i < cards.Length; i++)
            {
                if (i != front)
                {
                    cards[i].Button.Poke(away, false);
                }
            }

            if (pressedCard >= 0 && pressedCard != front)
            {
                cards[pressedCard].Button.Poke(points[pressedCard], false);
            }

            if (front < 0)
            {
                return false;
            }

            cards[front].Button.Poke(points[front], activate);
            if (cards[front].Button.ConsumePress())
            {
                pressedCard = front;
                cardPressedAt = Time.unscaledTime;
            }

            return true;
        }

        /// <summary>A short press toggles the card when it ends. A press held past InspectSeconds explains the card instead, for as long as it lasts.</summary>
        void TickCardPress(bool held, bool endsOnCard)
        {
            if (!cardPressedAt.HasValue)
            {
                return;
            }

            ConsumedPress = true;
            if (held)
            {
                if (CardView == CardInspect.Idle && endsOnCard && Time.unscaledTime - cardPressedAt.Value >= InspectSeconds)
                {
                    CardView = CardInspect.Inspecting;
                    Clicked = true;
                }

                return;
            }

            var tapped = CardView == CardInspect.Idle && endsOnCard;
            cardPressedAt = null;
            CardView = CardInspect.Idle;
            var index = pressedCard;
            pressedCard = -1;
            if (tapped && index >= 0)
            {
                ToggleCard(cards[index].Kind);
            }
        }

        void ToggleCard(MagicCardKind kind)
        {
            switch (CardUse)
            {
                case CardTurnUse.Available:
                    selectedKind = kind;
                    if (MagicCard.PlacesOnDesk(kind))
                    {
                        CardUse = CardTurnUse.Selected;
                    }
                    else
                    {
                        pendingSelfUse = kind;
                        CardUse = CardTurnUse.Spent;
                        selectedKind = null;
                    }

                    break;
                case CardTurnUse.Selected:
                    if (selectedKind == kind)
                    {
                        selectedKind = null;
                        CardUse = CardTurnUse.Available;
                    }
                    else
                    {
                        selectedKind = kind;
                        if (!MagicCard.PlacesOnDesk(kind))
                        {
                            pendingSelfUse = kind;
                            CardUse = CardTurnUse.Spent;
                            selectedKind = null;
                        }
                    }

                    break;
                case CardTurnUse.Spent:
                    return;
                default:
                    throw new ArgumentOutOfRangeException(nameof(CardUse), CardUse, null);
            }

            Clicked = true;
            RefreshCards();
        }

        public void SpendCard()
        {
            CardUse = CardTurnUse.Spent;
            selectedKind = null;
            RefreshCards();
        }

        /// <summary>Makes the card usable again at the start of a player turn.</summary>
        public void ReadyCard()
        {
            CardUse = CardTurnUse.Available;
            selectedKind = null;
            pendingSelfUse = null;
            RefreshCards();
        }

        void RefreshCards()
        {
            for (var i = 0; i < cards.Length; i++)
            {
                var use = CardUse;
                if (CardUse == CardTurnUse.Selected && selectedKind != cards[i].Kind)
                {
                    use = CardTurnUse.Available;
                }

                cards[i].Refresh(use, settings);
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

            for (var i = 0; i < cards.Length; i++)
            {
                if (cards[i] != null && id == cards[i].Button.Id)
                {
                    return cards[i].Button;
                }
            }

            return settingsWindow.Find(id) ?? howTo.Window.Find(id) ?? board.Window.Find(id);
        }

        public bool ConsumeSetting(string id)
        {
            var button = settingsWindow.Find(id);
            return button != null && button.ConsumePress();
        }

        /// <summary>Runs the lock and close buttons, which are all that the how-to and board windows have.</summary>
        public bool ConsumeLockOrClose()
        {
            var window = OpenWindow;
            if (window.Pin.ConsumePress())
            {
                window.TogglePin();
                return true;
            }

            if (window.Close.ConsumePress())
            {
                CloseWindow();
                return true;
            }

            return false;
        }

        public void CloseWindow()
        {
            OpenWindow.Hide();
            State = WatchUiState.FaceVisible;
        }

        public void ShowBoard(WatchBoardGlance glance)
        {
            board.Refresh(glance, settings);
        }

        public string BoardValue(int row)
        {
            return board.Value(row);
        }

        void TickCard(bool desktop)
        {
            cardAppear = Mathf.MoveTowards(cardAppear, 1f, Time.unscaledDeltaTime * 4f);
            var ease = 1f - Mathf.Pow(1f - cardAppear, 3f);
            var target = CardView == CardInspect.Inspecting ? 1f : 0f;
            cardOpen = settings.ReduceEffects ? target : Mathf.MoveTowards(cardOpen, target, Time.unscaledDeltaTime / 0.18f);
            var open = 1f - Mathf.Pow(1f - cardOpen, 3f);
            var head = viewCamera.transform;
            var inward = settings.WatchOnLeft ? 1f : -1f;
            var rest = desktop
                ? transform.position + head.up * 0.13f + head.right * 0.08f
                : transform.position + head.up * 0.11f + head.right * 0.06f * inward;
            var origin = settings.ReduceEffects ? rest : Vector3.Lerp(transform.position, rest, ease);
            var facing = Quaternion.LookRotation(origin - head.position, head.up);
            for (var i = 0; i < cards.Length; i++)
            {
                cardCanvases[i].gameObject.SetActive(true);
                var inspecting = CardView == CardInspect.Inspecting && pressedCard == i;
                var scale = CardScale * Mathf.Lerp(1f, inspecting ? InspectScale : 1f, inspecting ? open : 0f);
                cards[i].SetInspect(inspecting ? open : 0f);
                var slot = i - 1.5f;
                var tilt = slot * 14f;
                var position = origin + facing * Vector3.right * (slot * FanSpacing) + facing * Vector3.up * (0.012f - Mathf.Abs(slot) * 0.01f);
                if (selectedKind == cards[i].Kind && !settings.ReduceEffects)
                {
                    position += (head.position - position).normalized * 0.02f;
                }

                if (inspecting)
                {
                    var readable = head.position + head.forward * 0.38f + head.right * -0.06f + head.up * 0.02f;
                    position = Vector3.Lerp(position, readable, inspecting ? open : 0f);
                }

                position += head.up * (IceCardFace.Size.y * (scale - CardScale) * 0.5f);
                cardCanvases[i].transform.SetPositionAndRotation(position, facing * Quaternion.Euler(0f, 0f, inspecting ? 0f : -tilt));
                var shown = settings.ReduceEffects ? scale : scale * Mathf.Lerp(0.6f, 1f, ease);
                cardCanvases[i].transform.localScale = Vector3.one * shown;
                var alpha = settings.ReduceEffects ? cardAppear : Mathf.Min(1f, cardAppear * 2f);
                if (CardView == CardInspect.Inspecting && !inspecting)
                {
                    alpha *= 0.22f;
                }

                cardGroups[i].alpha = alpha;
                cardCanvases[i].overrideSorting = true;
                cardCanvases[i].sortingOrder = inspecting ? 30 : i;
                cards[i].Button.Glass.SetLens(settings.ReduceEffects ? 1f : Mathf.Lerp(2.5f, 1f, ease));
            }
        }

        void HideCard()
        {
            cardAppear = 0f;
            cardOpen = 0f;
            cardPressedAt = null;
            pressedCard = -1;
            CardView = CardInspect.Idle;
            for (var i = 0; i < cardCanvases.Length; i++)
            {
                if (cardCanvases[i] != null)
                {
                    cardCanvases[i].gameObject.SetActive(false);
                }
            }
        }

        public void RefreshLabels()
        {
            settingsWindow.SetTitle(settings.T("設定", "Settings"));
            howTo.Refresh(settings);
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
            Find("home").SetReduceMotion(settings.ReduceEffects);
            LayoutFooter();

            RefreshCards();
            faceButton.ApplyTextScale();
            foreach (var button in settingsWindow.Buttons)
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

        /// <summary>Quitting is offered only in a match, so the panel grows downward to make room for it.</summary>
        void LayoutFooter()
        {
            settingsWindow.GrowDown(inMatch ? FooterHeight : 0f);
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
            Open(WatchUiState.SettingsOpen);
        }

        void Open(WatchUiState next)
        {
            OpenWindow?.Hide();
            State = next;
            Slide = null;
            HideCard();
            RefreshLabels();
            OpenWindow.Show(viewCamera.transform, settings.ReduceEffects);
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
            marks = new WatchFaceMarks(faceButton.transform, digits.GetComponent<Text>());
        }

        void BuildCard()
        {
            for (var i = 0; i < MagicCard.Order.Length; i++)
            {
                var kind = MagicCard.Order[i];
                cardCanvases[i] = WorldCanvasFactory.Create(MagicCard.Title(kind), transform, IceCardFace.Size, 1);
                cardCanvases[i].transform.localScale = Vector3.one * CardScale;
                cardGroups[i] = cardCanvases[i].GetComponent<CanvasGroup>();
                cards[i] = IceCardFace.Create(cardCanvases[i].transform, MagicCard.Id(kind), kind);
                cardCanvases[i].gameObject.SetActive(false);
            }
        }

        void BuildSettings()
        {
            var size = SettingsSize;
            settingsWindow = new WatchWindow("SettingsMenu", size, "pin", "close");
            var list = settingsWindow.Buttons;
            groupTitles = new Text[4];
            var dx = (ColumnWidth + UiTokens.Space24) * 0.5f;
            var start = size.y * 0.5f - UiTokens.HeaderHeight - UiTokens.Space16;
            var left = AddGroup(list, 0, -dx, start, "master", "bgm", "se", "ui");
            AddGroup(list, 1, -dx, left, "fx", "flash");
            var right = AddGroup(list, 2, dx, start, "power", "turn", "lang", "watch", "text", "view");
            AddGroup(list, 3, dx, right, "board");
            var quit = WorldButton.Create(settingsWindow.Root, "quit");
            quit.Build("", new Vector2(240f, UiTokens.Hit), UiButtonRole.Destructive, UiShape.Squircle, UiGlassKind.Plain);
            quit.Rect.anchoredPosition = new Vector2(0f, -size.y * 0.5f + UiTokens.Space32 + UiTokens.Hit * 0.5f - FooterHeight);
            list.Add(quit);
            var home = WorldButton.CreateIcon(settingsWindow.Root, "home", UiGlyph.Home);
            home.Rect.anchoredPosition = WorldCanvasFactory.HeaderSlot(size, -1);
            list.Add(home);
        }

        float AddGroup(List<WorldButton> list, int index, float x, float top, params string[] ids)
        {
            groupTitles[index] = WorldCanvasFactory.AddLabel(settingsWindow.Root, "Group" + index, new Vector2(ColumnWidth - UiTokens.Space32, 28f), new Vector2(x, top - 14f), UiTokens.CaptionSize, TextAnchor.MiddleLeft, UiTokens.SecondaryLabel);
            var y = top - 32f;
            var height = RowHeight * ids.Length;
            WorldCanvasFactory.AddSurface(settingsWindow.Root, "GroupSurface" + index, new Vector2(ColumnWidth, height), new Vector2(x, y - height * 0.5f), UiGlassKind.Plain, UiShape.Squircle, UiTokens.PlainFill, UiTokens.InnerCorner);
            foreach (var id in ids)
            {
                var row = WorldButton.Create(settingsWindow.Root, id);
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
