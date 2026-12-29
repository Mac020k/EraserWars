using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using Unity.XR.CoreUtils;

namespace KeshipinXr
{
    public sealed partial class KeshipinXrApp : MonoBehaviour
    {
        const float HardHitSpeed = 1.5f;
        const float ArrowPastEdge = 0.04f;
        const float StartYaw = 58.6f;

        /// <summary>The player shoots first, which pins the other eraser near an edge. The CPU starts with more room behind it to make up for that.</summary>
        static readonly Vector3 PlayerStart = new Vector3(-0.149f, 0f, -0.091f);
        static readonly Vector3 CpuStart = new Vector3(0.030f, 0f, 0.018f);

        readonly BoardFrame board = new BoardFrame();
        readonly List<XrEraser> erasers = new List<XrEraser>();
        readonly List<DeskObstacleActor> obstacles = new List<DeskObstacleActor>();

        XrSettings settings;
        Camera viewCamera;
        HandPoseReader hands;
        BoardLockController boardLock;
        PinchPullController pinch;
        FingerFlickController flick;
        CpuOpponent cpu;
        AimArrow aimArrow;
        TurnMarker turnMarker;
        IceFieldController ice;
        BouncePadController bounce;
        FeedbackDirector feedback;
        XrAudio audio;
        WristWatchController watch;
        ViewStage viewStage;
        ARPlaneManager planeManager;
        Canvas menuCanvas;
        Canvas hudCanvas;
        Text hudText;
        UiGlassGraphic hudPanel;
        WorldButton[] menuButtons;
        AppScreen screen = AppScreen.MainMenu;
        MatchPhase phase = MatchPhase.PlaceBoard;
        ObstacleKind nextObstacle = ObstacleKind.Book;
        DeskObstacleActor heldObstacle;
        DeskObstacleActor selectedObstacle;
        bool grown;
        bool heavy;
        bool resting;
        float restUntil;
        bool weakShot;
        bool weakPending;
        int shotsLeft = 1;
        Canvas obstacleEditCanvas;
        WorldButton[] obstacleEditButtons;
        float settleTimer;
        float turnTimer;
        int lastShotIndex;
        bool playerWon;
        float menuScale;
        bool menuPinned;
        PinLock menuPin;
        WorldButton menuHome;
        bool creditsOpen;
        Text creditsBody;
        UiGlassGraphic creditsSurface;
        Text menuStatus;
        Text menuTitle;
        UiGlassGraphic menuPanel;
        CanvasGroup menuGroup;
        float menuAppear;
        bool uiConsumed;
        bool pinchHeld;
        bool pinchEdge;
        public void Boot()
        {
            settings = XrSettings.Load();
            UiTokens.TextScale = settings.TextScale;
            ShotPhysics.Configure();
            XrAndroidPermissions.RequestIfNeeded();
            BuildRig();
            BuildSystems();
            ShowScreen(AppScreen.MainMenu);
        }

        void Update()
        {
            TickDesktopCamera();
            hands.Tick(boardLock.Frame, erasers);
            ice.Tick(Time.deltaTime);
            bounce.Tick(Time.deltaTime);
            viewStage.Follow(boardLock.Frame, settings.View);
            var held = !hands.UsingDesktopFallback && (hands.Right.Tracked ? hands.Right.Pinching : hands.Left.Pinching);
            pinchEdge = held && !pinchHeld;
            pinchHeld = held;
            TickWatch();
            TickScreen();
            TickAim();
            TickIcePreview();
            TickTurnMarker();
            TickHud();
            TickMarksNow();
            WristWatchController.ProbePress = false;
        }

        void FixedUpdate()
        {
            if (boardLock.Frame.Locked && Physics.simulationMode == SimulationMode.FixedUpdate)
            {
                StepErasers(Time.fixedDeltaTime);
            }
        }

        void StepErasers(float dt)
        {
            for (var i = 0; i < erasers.Count; i++)
            {
                TickIce(erasers[i]);
            }

            if (ShotPhysics.Step(erasers, boardLock.Frame, dt, bounce, out var hit))
            {
                OnErasersCollided(hit);
            }
        }

        void BuildRig()
        {
            var originGo = new GameObject("XR Origin");
            originGo.SetActive(false);
            var origin = originGo.AddComponent<XROrigin>();
            var offset = new GameObject("Camera Offset");
            offset.transform.SetParent(originGo.transform, false);
            var cameraGo = new GameObject("Main Camera");
            cameraGo.tag = "MainCamera";
            viewCamera = cameraGo.AddComponent<Camera>();
            cameraGo.AddComponent<AudioListener>();
            var poseDriver = cameraGo.AddComponent<TrackedPoseDriver>();
            poseDriver.trackingType = TrackedPoseDriver.TrackingType.RotationAndPosition;
            poseDriver.updateType = TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;
            poseDriver.positionInput = new InputActionProperty(new InputAction("Position", InputActionType.Value, "<XRHMD>/centerEyePosition"));
            poseDriver.rotationInput = new InputActionProperty(new InputAction("Rotation", InputActionType.Value, "<XRHMD>/centerEyeRotation"));
            poseDriver.trackingStateInput = new InputActionProperty(new InputAction("Tracking State", InputActionType.Value, "<XRHMD>/trackingState"));
            cameraGo.transform.SetParent(offset.transform, false);
            origin.CameraFloorOffsetObject = offset;
            origin.Camera = viewCamera;
            originGo.SetActive(true);
            var session = new GameObject("AR Session");
            session.AddComponent<ARSession>();
            planeManager = originGo.AddComponent<ARPlaneManager>();
            planeManager.enabled = false;
            var anchors = originGo.AddComponent<ARAnchorManager>();
            boardLock = originGo.AddComponent<BoardLockController>();
            boardLock.Bind(planeManager, anchors);

            viewCamera.transform.position = new Vector3(0f, 1.35f, -0.55f);
            viewCamera.transform.LookAt(new Vector3(0f, 0.75f, 0.1f));
            viewCamera.clearFlags = CameraClearFlags.SolidColor;
            viewCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);
        }

        void BuildSystems()
        {
            hands = gameObject.AddComponent<HandPoseReader>();
            hands.Bind(viewCamera);
            pinch = gameObject.AddComponent<PinchPullController>();
            pinch.BuildBand();
            flick = gameObject.AddComponent<FingerFlickController>();
            cpu = gameObject.AddComponent<CpuOpponent>();
            aimArrow = new GameObject("AimArrow").AddComponent<AimArrow>();
            aimArrow.Build();
            turnMarker = new GameObject("TurnMarker").AddComponent<TurnMarker>();
            turnMarker.Build();
            ice = gameObject.AddComponent<IceFieldController>();
            ice.Bind(boardLock.Frame);
            bounce = gameObject.AddComponent<BouncePadController>();
            bounce.Bind(boardLock.Frame);
            audio = gameObject.AddComponent<XrAudio>();
            audio.Bind(settings);
            feedback = gameObject.AddComponent<FeedbackDirector>();
            feedback.Bind(audio, settings);
            var watchGo = new GameObject("WristWatch");
            watch = watchGo.AddComponent<WristWatchController>();
            watch.Bind(settings, viewCamera);
            viewStage = new GameObject("ViewStage").AddComponent<ViewStage>();
            viewStage.Bind(viewCamera);
            BuildMenus();
            BuildObstacleEdit();
            SpawnErasers();
        }

        void SpawnErasers()
        {
            erasers.Clear();
            erasers.Add(CreateEraser(0));
            erasers.Add(CreateEraser(1));
        }

        XrEraser CreateEraser(int index)
        {
            var go = new GameObject(index == 0 ? "PlayerEraser" : "CpuEraser");
            var eraser = go.AddComponent<XrEraser>();
            eraser.Build(index, TurnStyle.Accent(index));
            go.AddComponent<EraserCollisionRelay>().Bind(this, eraser);
            go.SetActive(false);
            return eraser;
        }

        void ShowScreen(AppScreen next)
        {
            screen = next;
            menuCanvas.gameObject.SetActive(next != AppScreen.Play);
            hudCanvas.gameObject.SetActive(next == AppScreen.Play);
            creditsOpen = false;
            menuStatus.gameObject.SetActive(false);
            watch.SetInMatch(next == AppScreen.Play);
            if (next != AppScreen.Play)
            {
                menuPinned = false;
                menuAppear = 0f;
            }

            if (next != AppScreen.PrePlay)
            {
                ClearObstacleSelection();
            }

            CancelAim();
            switch (next)
            {
                case AppScreen.MainMenu:
                    audio.PlayMenuBgm();
                    SetMenu(
                        settings.T("KESHIPIN XR", "KESHIPIN XR"),
                        settings.T("CPU 対戦を始める", "Start CPU match"),
                        settings.T("設定を開く", "Open settings"),
                        settings.T("クレジットを見る", "View credits"),
                        "",
                        "");
                    HideMatch();
                    break;
                case AppScreen.PrePlay:
                    audio.PlayMenuBgm();
                    boardLock.SetVisible(true);
                    phase = MatchPhase.PlaceBoard;
                    boardLock.SetDetecting(true);
                    boardLock.BeginManual();
                    SetMenuStatus(settings.T("机上の 2 つの角を指しても置けます。", "You can also point at two desk corners."));
                    SetMenu(
                        settings.T("プレイ前設定", "Pre-play"),
                        settings.T("机を検出して置く", "Detect desk"),
                        settings.T("既定の位置に置く", "Use default position"),
                        settings.T("障害物を置く", "Place obstacles"),
                        settings.T("試合開始", "Start match"),
                        settings.T("メインメニューへ戻る", "Back to menu"));
                    RefreshPrePlay();
                    break;
                case AppScreen.Play:
                    audio.PlayMatchBgm();
                    StartMatch();
                    break;
                case AppScreen.Result:
                    audio.PlayMatchBgm();
                    SetMenu(
                        playerWon ? settings.T("勝ち", "You win") : settings.T("負け", "You lose"),
                        settings.T("もう一度遊ぶ", "Play again"),
                        settings.T("メインメニューへ戻る", "Back to menu"),
                        "",
                        "",
                        "");
                    break;
                default:
                    throw new System.ArgumentOutOfRangeException(nameof(next), next, null);
            }
        }

        void TickScreen()
        {
            PlaceMenuInFront();
            TickMenuButtons();
            switch (screen)
            {
                case AppScreen.MainMenu:
                    break;
                case AppScreen.PrePlay:
                    TickPrePlay();
                    break;
                case AppScreen.Play:
                    TickPlay();
                    break;
                case AppScreen.Result:
                    break;
                default:
                    throw new System.ArgumentOutOfRangeException(nameof(screen), screen, null);
            }
        }

        void TickMenuButtons()
        {
            if (screen == AppScreen.Play || !menuCanvas.gameObject.activeSelf || uiConsumed)
            {
                return;
            }

            var poke = hands.UsingDesktopFallback
                ? WorldCanvasFactory.DesktopPoke(viewCamera, menuCanvas.transform)
                : (hands.Right.Tracked ? hands.Right.IndexTip.position : hands.Left.IndexTip.position);
            var pressed = PointerPressed();
            var local = menuPanel.transform.InverseTransformPoint(poke);
            var panel = menuPanel.rectTransform.sizeDelta;
            if (hands.UsingDesktopFallback && pressed && Mathf.Abs(local.x) < panel.x * 0.5f && Mathf.Abs(local.y) < panel.y * 0.5f)
            {
                uiConsumed = true;
            }

            menuPin.Button.Poke(poke, pressed);
            if (menuPin.Button.ConsumePress())
            {
                uiConsumed = true;
                audio.PlayMenuConfirm();
                menuPinned = !menuPinned;
                return;
            }

            if (menuHome.gameObject.activeSelf)
            {
                menuHome.Poke(poke, pressed);
                if (menuHome.ConsumePress())
                {
                    uiConsumed = true;
                    audio.PlayMenuConfirm();
                    AppExit.GoHome();
                    return;
                }
            }

            for (var i = 0; i < menuButtons.Length; i++)
            {
                if (!menuButtons[i].gameObject.activeSelf)
                {
                    continue;
                }

                menuButtons[i].Poke(poke, pressed);
                if (!menuButtons[i].ConsumePress())
                {
                    continue;
                }

                uiConsumed = true;
                audio.PlayMenuConfirm();
                HandleMenu(i);
                return;
            }
        }

        void HandleMenu(int index)
        {
            if (creditsOpen)
            {
                ShowScreen(AppScreen.MainMenu);
                return;
            }

            switch (screen)
            {
                case AppScreen.MainMenu:
                    if (index == 0)
                    {
                        ShowScreen(AppScreen.PrePlay);
                    }
                    else if (index == 1)
                    {
                        watch.OpenSettings();
                        menuCanvas.gameObject.SetActive(false);
                    }
                    else if (index == 2)
                    {
                        ShowCredits();
                    }

                    break;
                case AppScreen.PrePlay:
                    if (index == 0)
                    {
                        boardLock.SetDetecting(true);
                        if (boardLock.TryLockFromPlanes(viewCamera))
                        {
                            OnBoardPlaced();
                        }
                        else
                        {
                            SetMenuStatus(settings.T("机が見つかりません。2 つの角を指すか、既定の位置を使います。", "No desk found. Point at two corners or use the default position."));
                        }
                    }
                    else if (index == 1)
                    {
                        boardLock.LockDefault(viewCamera);
                        OnBoardPlaced();
                    }
                    else if (index == 2)
                    {
                        if (phase == MatchPhase.PlaceObstacles)
                        {
                            phase = MatchPhase.PlaceBoard;
                            heldObstacle?.EndHold();
                            heldObstacle = null;
                            menuButtons[2].SetText(settings.T("障害物を置く", "Place obstacles"));
                            SetMenuStatus(settings.T("障害物 " + obstacles.Count + " 個", obstacles.Count + " obstacles"));
                        }
                        else
                        {
                            phase = MatchPhase.PlaceObstacles;
                            menuButtons[2].SetText(settings.T("配置を終える", "Finish placing"));
                            ShowNextObstacle();
                        }
                    }
                    else if (index == 3)
                    {
                        ShowScreen(AppScreen.Play);
                    }
                    else if (index == 4)
                    {
                        ShowScreen(AppScreen.MainMenu);
                    }

                    break;
                case AppScreen.Result:
                    ShowScreen(index == 0 ? AppScreen.PrePlay : AppScreen.MainMenu);
                    break;
                case AppScreen.Play:
                    break;
                default:
                    throw new System.ArgumentOutOfRangeException(nameof(screen), screen, null);
            }
        }

        void OnBoardPlaced()
        {
            phase = MatchPhase.PlaceBoard;
            menuPinned = false;
            menuAppear = 0f;
            ClearObstacles();
            SetMenuStatus(settings.T("盤面を置きました。", "Board placed."));
            RefreshPrePlay();
        }

        void RefreshPrePlay()
        {
            var locked = boardLock.Frame.Locked;
            menuButtons[2].SetText(settings.T("障害物を置く", "Place obstacles"));
            menuButtons[2].SetInteractable(locked);
            menuButtons[3].SetInteractable(locked);
        }

        void ShowNextObstacle()
        {
            string name;
            switch (nextObstacle)
            {
                case ObstacleKind.Book:
                    name = settings.T("本", "book");
                    break;
                case ObstacleKind.PencilCase:
                    name = settings.T("筆箱", "pencil case");
                    break;
                case ObstacleKind.Ruler:
                    name = settings.T("定規", "ruler");
                    break;
                case ObstacleKind.Cup:
                    name = settings.T("コップ", "cup");
                    break;
                default:
                    throw new System.ArgumentOutOfRangeException(nameof(nextObstacle), nextObstacle, null);
            }

            SetMenuStatus(settings.T("盤面を選んで" + name + "を置きます。", "Choose a spot on the board for a " + name + "."));
        }

        void TickPrePlay()
        {
            if (uiConsumed || watch.OverlayOpen)
            {
                return;
            }

            if (phase == MatchPhase.PlaceBoard && !boardLock.Frame.Locked && PointerPressed())
            {
                if (boardLock.TryAddCorner(PointerOnDesk()))
                {
                    OnBoardPlaced();
                }
                else
                {
                    SetMenuStatus(settings.T("対角のもう 1 つの角を指してください。", "Now point at the opposite corner."));
                }
            }

            if (boardLock.Frame.Locked)
            {
                PlaceErasers();
            }

            if (boardLock.Frame.Locked)
            {
                TickObstacleEdit();
            }
        }

        void TickPlay()
        {
            if (phase == MatchPhase.GameOver)
            {
                return;
            }

            CheckFalls();
            TickSlideAudio();
            pinch.TickVisual();

            if (uiConsumed)
            {
                return;
            }

            if (watch.ConsumeSelfUse(out var selfCard) && phase == MatchPhase.PlayerTurn)
            {
                UseSelfCard(selfCard);
            }

            if (watch.CardSelected && phase == MatchPhase.PlayerTurn)
            {
                phase = MatchPhase.CardTargeting;
            }

            switch (phase)
            {
                case MatchPhase.PlayerTurn:
                    if (resting)
                    {
                        if (Time.time >= restUntil)
                        {
                            resting = false;
                            BeginCpu();
                        }

                        break;
                    }

                    turnTimer -= Time.deltaTime;
                    TickPlayerShot();
                    if (turnTimer <= 0f)
                    {
                        weakShot = false;
                        shotsLeft = 1;
                        BeginCpu();
                    }

                    break;
                case MatchPhase.CardTargeting:
                    if (!watch.CardSelected)
                    {
                        phase = MatchPhase.PlayerTurn;
                        break;
                    }

                    var local = boardLock.Frame.ToLocal(PointerOnDesk());
                    if (PointerPressed() && boardLock.Frame.ContainsLocal(local))
                    {
                        PlaceSelectedCard(local);
                    }

                    break;
                case MatchPhase.Simulating:
                    if (AllSettled())
                    {
                        settleTimer += Time.deltaTime;
                        if (settleTimer > 0.45f && phase != MatchPhase.GameOver)
                        {
                            if (lastShotIndex == 0)
                            {
                                if (weakShot && shotsLeft > 1 && !erasers[1].Fallen)
                                {
                                    shotsLeft--;
                                    phase = MatchPhase.PlayerTurn;
                                }
                                else
                                {
                                    weakShot = false;
                                    shotsLeft = 1;
                                    BeginCpu();
                                }
                            }
                            else
                            {
                                BeginPlayer();
                            }
                        }
                    }
                    else
                    {
                        settleTimer = 0f;
                    }

                    break;
                case MatchPhase.CpuTurn:
                    if (cpu.Tick(Time.deltaTime, out var shot) && !erasers[1].Fallen)
                    {
                        Fire(shot);
                    }

                    break;
                case MatchPhase.PlaceBoard:
                case MatchPhase.PlaceObstacles:
                case MatchPhase.GameOver:
                    break;
                default:
                    throw new System.ArgumentOutOfRangeException(nameof(phase), phase, null);
            }
        }

        void TickPlayerShot()
        {
            var strength = settings.ShotStrength * (weakShot ? MagicCard.WeakShot : 1f);
            if (flick.Tick(hands, boardLock.Frame, erasers, 0, audio, strength, out var flickShot))
            {
                Fire(flickShot);
                return;
            }

            if (flick.State == FlickPoseState.Charging || flick.State == FlickPoseState.Armed)
            {
                return;
            }

            if (pinch.Tick(hands, boardLock.Frame, erasers, 0, audio, feedback, strength, out var pinchShot))
            {
                Fire(pinchShot);
            }
        }

        void TickAim()
        {
            if (screen == AppScreen.Play && phase == MatchPhase.PlayerTurn && pinch.Busy)
            {
                ShowAim(0, pinch.LocalAim, pinch.Power01);
            }
            else if (screen == AppScreen.Play && phase == MatchPhase.PlayerTurn && flick.State == FlickPoseState.Charging)
            {
                ShowAim(0, boardLock.Frame.DirectionToLocal(flick.LastDirection), flick.Power01);
            }
            else if (screen == AppScreen.Play && phase == MatchPhase.CpuTurn && cpu.Telegraphing)
            {
                ShowAim(1, cpu.Shot.LocalDirection, cpu.Shot.Power01);
            }
            else
            {
                aimArrow.Hide();
            }
        }

        void TickIcePreview()
        {
            if (screen == AppScreen.Play && phase == MatchPhase.CardTargeting && !uiConsumed)
            {
                var local = boardLock.Frame.ToLocal(PointerOnDesk());
                if (boardLock.Frame.ContainsLocal(local))
                {
                    if (watch.SelectedKind == MagicCardKind.BouncePad)
                    {
                        bounce.ShowPreview(local);
                        ice.HidePreview();
                    }
                    else
                    {
                        ice.ShowPreview(local);
                        bounce.HidePreview();
                    }

                    return;
                }
            }

            ice.HidePreview();
            bounce.HidePreview();
        }

        /// <summary>The side the board and HUD are colored for: whoever aims, or whoever shot last while things still move.</summary>
        int TurnSide => phase == MatchPhase.CpuTurn ? 1 : phase == MatchPhase.Simulating ? lastShotIndex : 0;

        void TickTurnMarker()
        {
            if (screen != AppScreen.Play || phase == MatchPhase.Simulating || phase == MatchPhase.GameOver)
            {
                turnMarker.Hide();
                return;
            }

            var frame = boardLock.Frame;
            var centre = erasers[TurnSide].FootprintOn(frame).Centre;
            turnMarker.Show(frame.ToWorld(new Vector3(centre.x, 0.003f, centre.y)), frame.Up, TurnStyle.Accent(TurnSide), !settings.ReduceEffects);
        }

        void ShowAim(int side, Vector3 localDirection, float power01)
        {
            if (power01 <= 0f)
            {
                aimArrow.Hide();
                return;
            }

            var frame = boardLock.Frame;
            var shooter = erasers[side].FootprintOn(frame);
            var direction = new Vector2(localDirection.x, localDirection.z).normalized;
            var front = shooter.Centre + direction * shooter.Reach(direction);
            var travel = ice.TravelFor(ShotPhysics.DistanceForPower(power01), shooter.Centre, direction);
            aimArrow.Show(
                frame.ToWorld(new Vector3(front.x, 0f, front.y)),
                Quaternion.LookRotation(frame.DirectionToWorld(new Vector3(direction.x, 0f, direction.y)), frame.Up),
                Mathf.Min(travel, BoardFrame.RoomAlong(front, direction) + ArrowPastEdge),
                TurnStyle.Accent(side));
        }

        void CancelAim()
        {
            if (pinch.Busy)
            {
                pinch.Cancel(audio);
            }

            flick.Cancel(audio);
        }

        void Fire(ShotCommand shot)
        {
            if (phase == MatchPhase.GameOver || shot.EraserIndex < 0 || shot.EraserIndex >= erasers.Count)
            {
                return;
            }

            var eraser = erasers[shot.EraserIndex];
            eraser.Launch(shot, boardLock.Frame);
            if (!settings.ReduceEffects)
            {
                eraser.StretchLaunch(shot.Power01);
            }

            feedback.Play(new FeedbackEvent
            {
                Kind = FeedbackKind.Release,
                Tier = FeedbackDirector.TierFor(FeedbackKind.Release, shot.Power01),
                Strength01 = shot.Power01,
                WorldPoint = eraser.transform.position,
                WorldNormal = boardLock.Frame.Up,
                Material = HitMaterial.Eraser,
                OnIce = eraser.OnIce,
                Target = eraser.transform
            });
            phase = MatchPhase.Simulating;
            settleTimer = 0f;
            lastShotIndex = shot.EraserIndex;
            cpu.Cancel();
        }

        void BeginCpu()
        {
            if (erasers[0].Fallen || erasers[1].Fallen)
            {
                return;
            }

            CancelAim();
            phase = MatchPhase.CpuTurn;
            cpu.BeginTurn(erasers[1], erasers[0], obstacles, ice, bounce, boardLock.Frame);
        }

        void BeginPlayer()
        {
            if (erasers[0].Fallen || erasers[1].Fallen)
            {
                return;
            }

            ClearTurnEffects();
            watch.ReadyCard();
            phase = MatchPhase.PlayerTurn;
            turnTimer = settings.TurnSeconds;
            if (weakPending)
            {
                weakShot = true;
                shotsLeft = 2;
                weakPending = false;
            }
            else
            {
                weakShot = false;
                shotsLeft = 1;
            }
        }

        void StartMatch()
        {
            ClearMatchEffects();
            ice.Clear();
            bounce.Clear();
            PlaceErasers();
            lastShotIndex = 1;
            watch.ReadyCard();
            phase = MatchPhase.PlayerTurn;
            turnTimer = settings.TurnSeconds;
            boardLock.SetDetecting(false);
        }

        void PlaceErasers()
        {
            if (!boardLock.Frame.Locked)
            {
                return;
            }

            erasers[0].gameObject.SetActive(true);
            erasers[1].gameObject.SetActive(true);
            erasers[0].transform.SetParent(boardLock.Root, true);
            erasers[1].transform.SetParent(boardLock.Root, true);
            PoseEraser(0, PlayerStart, StartYaw);
            PoseEraser(1, CpuStart, StartYaw);
            Physics.SyncTransforms();
        }

        void PoseEraser(int index, Vector3 local, float yaw = 0f)
        {
            var frame = boardLock.Frame;
            erasers[index].ResetPose(frame.ToWorld(new Vector3(local.x, XrEraser.Height * 0.5f, local.z)), frame.Rotation * Quaternion.Euler(0f, yaw, 0f));
        }

        void HideMatch()
        {
            cpu.Cancel();
            ClearObstacles();
            ClearMatchEffects();
            ice.Clear();
            bounce.Clear();
            boardLock.RelockClear();
            boardLock.SetVisible(false);
            for (var i = 0; i < erasers.Count; i++)
            {
                erasers[i].gameObject.SetActive(false);
            }
        }

        DeskObstacleActor AddObstacle(ObstacleKind kind, Vector3 local)
        {
            var actor = new GameObject(kind.ToString()).AddComponent<DeskObstacleActor>();
            actor.Build(kind);
            actor.transform.SetParent(boardLock.Root, true);
            actor.Place(boardLock.Frame.ToWorld(new Vector3(local.x, ObstacleHeight(kind), local.z)), boardLock.Frame.Rotation);
            actor.ApplyLook(settings.View);
            obstacles.Add(actor);
            return actor;
        }

        void ClearObstacles()
        {
            foreach (var obstacle in obstacles)
            {
                Destroy(obstacle.gameObject);
            }

            obstacles.Clear();
            heldObstacle = null;
            ClearObstacleSelection();
            nextObstacle = ObstacleKind.Book;
        }

        void TickObstacleEdit()
        {
            TickObstacleEditButtons();
            if (uiConsumed)
            {
                return;
            }

            var point = PointerOnDesk();
            var local = boardLock.Frame.ToLocal(point);
            var onBoard = boardLock.Frame.ContainsLocal(local, 0.02f);
            if (PointerPressed() && onBoard)
            {
                var found = FindObstacle(point);
                if (found != null)
                {
                    selectedObstacle = found;
                    heldObstacle = found;
                    found.BeginHold();
                    RefreshObstacleEdit();
                }
                else if (phase == MatchPhase.PlaceObstacles)
                {
                    var actor = AddObstacle(nextObstacle, local);
                    selectedObstacle = actor;
                    RefreshObstacleEdit();
                    feedback.Play(new FeedbackEvent
                    {
                        Kind = FeedbackKind.Place,
                        Tier = FeedbackTier.Small,
                        Strength01 = 0.2f,
                        WorldPoint = actor.transform.position,
                        WorldNormal = Vector3.up,
                        Material = HitMaterial.Book,
                        Target = actor.transform
                    });
                    nextObstacle = NextObstacle(nextObstacle);
                    ShowNextObstacle();
                }
                else
                {
                    ClearObstacleSelection();
                }
            }

            if (heldObstacle != null && PointerHeld() && onBoard)
            {
                heldObstacle.HoldAt(boardLock.Frame.ToWorld(new Vector3(local.x, ObstacleHeight(heldObstacle.Kind), local.z)));
            }
            else if (heldObstacle != null && !PointerHeld())
            {
                heldObstacle.EndHold();
                heldObstacle = null;
            }

            RefreshObstacleEdit();
        }

        void TickObstacleEditButtons()
        {
            if (selectedObstacle == null || obstacleEditCanvas == null || !obstacleEditCanvas.gameObject.activeSelf)
            {
                return;
            }

            var poke = hands.UsingDesktopFallback
                ? WorldCanvasFactory.DesktopPoke(viewCamera, obstacleEditCanvas.transform)
                : (hands.Right.Tracked ? hands.Right.IndexTip.position : hands.Left.IndexTip.position);
            var pressed = PointerPressed();
            foreach (var button in obstacleEditButtons)
            {
                button.Poke(poke, pressed);
                if (!button.ConsumePress())
                {
                    continue;
                }

                uiConsumed = true;
                audio.PlayMenuConfirm();
                HandleObstacleEdit(button.Id);
                return;
            }
        }

        void HandleObstacleEdit(string id)
        {
            if (selectedObstacle == null)
            {
                return;
            }

            switch (id)
            {
                case "rotate":
                    selectedObstacle.RotateOn(boardLock.Frame, 15f);
                    break;
                case "kind":
                    ReplaceSelected(NextObstacle(selectedObstacle.Kind));
                    break;
                case "delete":
                    obstacles.Remove(selectedObstacle);
                    Destroy(selectedObstacle.gameObject);
                    ClearObstacleSelection();
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(id), id, null);
            }
        }

        void ReplaceSelected(ObstacleKind kind)
        {
            var local = boardLock.Frame.ToLocal(selectedObstacle.transform.position);
            var rotation = selectedObstacle.transform.rotation;
            obstacles.Remove(selectedObstacle);
            Destroy(selectedObstacle.gameObject);
            var actor = AddObstacle(kind, local);
            actor.transform.rotation = rotation;
            selectedObstacle = actor;
        }

        void ClearObstacleSelection()
        {
            selectedObstacle = null;
            if (obstacleEditCanvas != null)
            {
                obstacleEditCanvas.gameObject.SetActive(false);
            }
        }

        void RefreshObstacleEdit()
        {
            if (obstacleEditCanvas == null)
            {
                return;
            }

            if (selectedObstacle == null || screen != AppScreen.PrePlay)
            {
                obstacleEditCanvas.gameObject.SetActive(false);
                return;
            }

            obstacleEditCanvas.gameObject.SetActive(true);
            var position = selectedObstacle.transform.position + boardLock.Frame.Up * 0.12f + (viewCamera.transform.position - selectedObstacle.transform.position).normalized * 0.04f;
            obstacleEditCanvas.transform.SetPositionAndRotation(position, Quaternion.LookRotation(position - viewCamera.transform.position, viewCamera.transform.up));
            obstacleEditButtons[0].SetText(settings.T("回転", "Rotate"));
            obstacleEditButtons[1].SetText(settings.T("種類", "Type"));
            obstacleEditButtons[2].SetText(settings.T("消す", "Delete"));
        }

        void CheckFalls()
        {
            for (var i = 0; i < erasers.Count; i++)
            {
                var eraser = erasers[i];
                if (eraser.Fallen || !eraser.gameObject.activeSelf)
                {
                    continue;
                }

                var local = boardLock.Frame.ToLocal(eraser.transform.position);
                if (local.y < -0.04f || !boardLock.Frame.ContainsLocal(local, 0.03f))
                {
                    eraser.MarkFallen();
                    feedback.Play(new FeedbackEvent
                    {
                        Kind = FeedbackKind.Fall,
                        Tier = FeedbackTier.Large,
                        Strength01 = 1f,
                        WorldPoint = eraser.transform.position,
                        WorldNormal = Vector3.up,
                        Material = HitMaterial.Desk,
                        Target = eraser.transform
                    });
                    playerWon = eraser.Index == 1;
                    phase = MatchPhase.GameOver;
                    if (playerWon)
                    {
                        audio.PlayWin();
                    }
                    else
                    {
                        audio.PlayLose();
                    }

                    cpu.Cancel();
                    ClearMatchEffects();
                    ShowScreen(AppScreen.Result);
                    return;
                }
            }
        }

        void TickIce(XrEraser eraser)
        {
            var onIce = ice.Contains(eraser.Body.position);
            eraser.SetOnBounce(bounce.Contains(eraser.Body.position));
            TickMarks(eraser);
            if (onIce == eraser.OnIce)
            {
                return;
            }

            eraser.SetOnIce(onIce);
            if (onIce)
            {
                feedback.Play(new FeedbackEvent
                {
                    Kind = FeedbackKind.IceEnter,
                    Tier = FeedbackTier.Medium,
                    Strength01 = 0.4f,
                    WorldPoint = eraser.transform.position,
                    WorldNormal = Vector3.up,
                    Material = HitMaterial.Ice,
                    OnIce = true,
                    Target = eraser.transform
                });
            }
        }

        void TickSlideAudio()
        {
            var fastest = 0f;
            XrEraser moving = null;
            for (var i = 0; i < erasers.Count; i++)
            {
                var speed = erasers[i].Body.linearVelocity.magnitude;
                if (speed > fastest)
                {
                    fastest = speed;
                    moving = erasers[i];
                }
            }

            if (moving != null && phase == MatchPhase.Simulating)
            {
                audio.SetSlide(Mathf.Clamp01(fastest / ShotPhysics.SpeedFor(ShotPhysics.MaxSlide)), moving.transform.position, moving.OnIce);
            }
            else if (!pinch.Busy && flick.State != FlickPoseState.Charging)
            {
                audio.StopLoop();
            }
        }

        bool AllSettled()
        {
            for (var i = 0; i < erasers.Count; i++)
            {
                if (erasers[i].Fallen)
                {
                    continue;
                }

                if (!erasers[i].Resting(boardLock.Frame))
                {
                    return false;
                }
            }

            return true;
        }

        void TickWatch()
        {
            var busy = pinch.Busy || flick.State == FlickPoseState.Charging || flick.State == FlickPoseState.Armed;
            var wasOpen = watch.OverlayOpen;
            watch.Tick(hands, busy, screen == AppScreen.Play && (phase == MatchPhase.PlayerTurn || phase == MatchPhase.CardTargeting));
            uiConsumed = watch.ConsumedPress || watch.OverlayOpen;
            if (!wasOpen && watch.Clicked)
            {
                audio.PlayUi(watch.OverlayOpen);
            }

            var menuVisible = screen != AppScreen.Play && !watch.OverlayOpen;
            if (menuVisible && !menuCanvas.gameObject.activeSelf)
            {
                menuPinned = false;
                menuAppear = 0f;
            }

            menuCanvas.gameObject.SetActive(menuVisible);
            hudCanvas.gameObject.SetActive(screen == AppScreen.Play && !watch.OverlayOpen);
            switch (watch.State)
            {
                case WatchUiState.Hidden:
                case WatchUiState.FaceVisible:
                case WatchUiState.CardPresented:
                    break;
                case WatchUiState.SettingsOpen:
                    TickSettings();
                    break;
                case WatchUiState.BoardOpen:
                    watch.ShowBoard(GlanceAtBoard());
                    TickLockAndClose();
                    break;
                case WatchUiState.HowToOpen:
                    TickLockAndClose();
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(watch.State), watch.State, null);
            }
        }

        void TickLockAndClose()
        {
            if (watch.ConsumeLockOrClose())
            {
                audio.PlayUi(false);
            }
        }

        WatchBoardGlance GlanceAtBoard()
        {
            var iceRemaining = new float[ice.Patches.Count];
            for (var i = 0; i < ice.Patches.Count; i++)
            {
                iceRemaining[i] = ice.Patches[i].Data.RemainingSeconds;
            }

            var bounceRemaining = new float[bounce.Pads.Count];
            for (var i = 0; i < bounce.Pads.Count; i++)
            {
                bounceRemaining[i] = bounce.Pads[i].Data.RemainingSeconds;
            }

            return new WatchBoardGlance(boardLock.Frame.Locked, obstacles.Count, iceRemaining, bounceRemaining, EffectLine(), screen == AppScreen.Play ? GlanceAtTurn() : null);
        }

        string EffectLine()
        {
            if (screen != AppScreen.Play)
            {
                return "";
            }

            var parts = new List<string>();
            if (grown)
            {
                parts.Add(settings.T("巨大化", "Grown"));
            }

            if (heavy)
            {
                parts.Add(settings.T("重い", "Heavy"));
            }

            if (weakShot)
            {
                parts.Add(settings.T("弱い弾き", "Weak flick"));
                parts.Add(settings.T("残り " + shotsLeft + " 回", shotsLeft + " left"));
            }

            return string.Join(settings.T("、", ", "), parts);
        }

        void PlaceSelectedCard(Vector3 local)
        {
            if (watch.SelectedKind == MagicCardKind.BouncePad)
            {
                bounce.AddPad(local);
            }
            else
            {
                ice.AddPatch(local);
                audio.PlayIce(PointerOnDesk());
            }

            watch.SpendCard();
            phase = MatchPhase.PlayerTurn;
        }

        void UseSelfCard(MagicCardKind kind)
        {
            switch (kind)
            {
                case MagicCardKind.BigEraser:
                    grown = true;
                    erasers[0].SetSizeScale(MagicCard.GrowScale);
                    break;
                case MagicCardKind.SecondWind:
                    heavy = true;
                    erasers[0].SetHeavy(true);
                    resting = true;
                    restUntil = Time.time + 0.9f;
                    weakPending = true;
                    CancelAim();
                    break;
                case MagicCardKind.IceField:
                case MagicCardKind.BouncePad:
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
            }
        }

        void ClearTurnEffects()
        {
            grown = false;
            heavy = false;
            resting = false;
            restUntil = 0f;
            if (erasers.Count > 0)
            {
                erasers[0].SetSizeScale(1f);
                erasers[0].SetHeavy(false);
            }
        }

        void ClearMatchEffects()
        {
            ClearTurnEffects();
            weakShot = false;
            weakPending = false;
            shotsLeft = 1;
        }

        void TickMarksNow()
        {
            for (var i = 0; i < erasers.Count; i++)
            {
                TickMarks(erasers[i]);
            }
        }

        void TickMarks(XrEraser eraser)
        {
            if (eraser.Marks == null)
            {
                return;
            }

            var player = eraser.Index == 0;
            eraser.Marks.Show(
                player && grown,
                player && heavy,
                player && weakShot,
                player && weakShot ? shotsLeft : 0,
                eraser.OnIce,
                eraser.OnBounce,
                settings.ReduceEffects,
                settings.ReduceFlash);
        }

        WatchTurnGlance? GlanceAtTurn()
        {
            switch (phase)
            {
                case MatchPhase.PlayerTurn:
                case MatchPhase.CardTargeting:
                    return new WatchTurnGlance(TurnSide, turnTimer);
                case MatchPhase.CpuTurn:
                    return new WatchTurnGlance(TurnSide, cpu.SecondsLeft);
                case MatchPhase.Simulating:
                    return new WatchTurnGlance(TurnSide, null);
                case MatchPhase.PlaceBoard:
                case MatchPhase.PlaceObstacles:
                case MatchPhase.GameOver:
                    return null;
                default:
                    throw new ArgumentOutOfRangeException(nameof(phase), phase, null);
            }
        }

        void TickSettings()
        {
            if (watch.ConsumeSetting("master"))
            {
                settings.MasterVolume = NextVolume(settings.MasterVolume);
            }
            else if (watch.ConsumeSetting("bgm"))
            {
                settings.BgmVolume = NextVolume(settings.BgmVolume);
            }
            else if (watch.ConsumeSetting("se"))
            {
                settings.SeVolume = NextVolume(settings.SeVolume);
            }
            else if (watch.ConsumeSetting("ui"))
            {
                settings.UiVolume = NextVolume(settings.UiVolume);
            }
            else if (watch.ConsumeSetting("power"))
            {
                settings.ShotStrength = NextShotStrength(settings.ShotStrength);
            }
            else if (watch.ConsumeSetting("turn"))
            {
                settings.TurnSeconds = settings.TurnSeconds >= 30f ? 10f : settings.TurnSeconds + 5f;
            }
            else if (watch.ConsumeSetting("lang"))
            {
                settings.Japanese = !settings.Japanese;
                var keepPhase = phase;
                var keepLock = boardLock.Frame.Locked;
                if (screen == AppScreen.PrePlay)
                {
                    menuTitle.text = settings.T("プレイ前設定", "Pre-play");
                    WorldCanvasFactory.FitText(menuTitle, UiTokens.TitleSize);
                    menuButtons[0].SetText(settings.T("机を検出して置く", "Detect desk"));
                    menuButtons[1].SetText(settings.T("既定の位置に置く", "Use default position"));
                    menuButtons[3].SetText(settings.T("試合開始", "Start match"));
                    menuButtons[4].SetText(settings.T("メインメニューへ戻る", "Back to menu"));
                    phase = keepLock ? MatchPhase.PlaceBoard : keepPhase;
                    RefreshPrePlay();
                    SetMenuStatus(keepLock ? settings.T("盤面を置きました。", "Board placed.") : settings.T("机上の 2 つの角を指しても置けます。", "You can also point at two desk corners."));
                }
                else if (screen != AppScreen.Play)
                {
                    ShowScreen(screen);
                }
            }
            else if (watch.ConsumeSetting("fx"))
            {
                settings.ReduceEffects = !settings.ReduceEffects;
            }
            else if (watch.ConsumeSetting("flash"))
            {
                settings.ReduceFlash = !settings.ReduceFlash;
            }
            else if (watch.ConsumeSetting("watch"))
            {
                settings.WatchOnLeft = !settings.WatchOnLeft;
            }
            else if (watch.ConsumeSetting("text"))
            {
                settings.TextScale = NextTextScale(settings.TextScale);
                UiTokens.TextScale = settings.TextScale;
                RefreshTextScale();
            }
            else if (watch.ConsumeSetting("view"))
            {
                settings.View = NextView(settings.View);
                ApplyObstacleLooks();
            }
            else if (watch.ConsumeSetting("pin"))
            {
                watch.OpenWindow.TogglePin();
                audio.PlayUi(false);
                return;
            }
            else if (watch.ConsumeSetting("board"))
            {
                boardLock.RelockClear();
                ShowScreen(AppScreen.PrePlay);
                watch.CloseWindow();
            }
            else if (watch.ConsumeSetting("quit"))
            {
                ShowScreen(AppScreen.MainMenu);
                watch.CloseWindow();
            }
            else if (watch.ConsumeSetting("close"))
            {
                watch.CloseWindow();
            }
            else if (watch.ConsumeSetting("home"))
            {
                AppExit.GoHome();
            }
            else
            {
                return;
            }

            audio.PlayUi(false);
            settings.Save();
            watch.RefreshLabels();
            foreach (var button in menuButtons)
            {
                button.SetReduceMotion(settings.ReduceEffects);
            }
        }

        void OnErasersCollided(EraserHit hit)
        {
#if UNITY_EDITOR
            probeTargetHit = hit.WorldPoint;
#endif
            hit.Striker.Squash(hit.WorldNormal, 0.22f);
            if (!settings.ReduceEffects)
            {
                hit.Target.Hop(hit.WorldNormal, Mathf.Clamp01(hit.TargetSpeed / HardHitSpeed));
            }

            PlayHit(FeedbackKind.Hit, hit.Target, hit.WorldPoint, hit.WorldNormal, HitMaterial.Eraser, hit.TargetSpeed);
        }

        public void OnObstacleHit(XrEraser eraser, DeskObstacleActor obstacle, Collision collision)
        {
            var contact = collision.GetContact(0);
            obstacle.Bounce();
            PlayHit(FeedbackKind.Bounce, eraser, contact.point, contact.normal, obstacle.Kind == ObstacleKind.PencilCase ? HitMaterial.PencilCase : HitMaterial.Book, collision.relativeVelocity.magnitude);
        }

        void PlayHit(FeedbackKind kind, XrEraser eraser, Vector3 point, Vector3 normal, HitMaterial material, float speed)
        {
            var strength = Mathf.Clamp01(speed / HardHitSpeed);
            feedback.Play(new FeedbackEvent
            {
                Kind = kind,
                Tier = FeedbackDirector.TierFor(kind, strength),
                Strength01 = strength,
                WorldPoint = point,
                WorldNormal = normal,
                Material = eraser.OnIce ? HitMaterial.Ice : material,
                OnIce = eraser.OnIce,
                Target = eraser.transform
            });
        }

        void TickHud()
        {
            if (screen != AppScreen.Play)
            {
                return;
            }

            var position = boardLock.Frame.ToWorld(new Vector3(0f, 0.07f, BoardFrame.DepthMeters * 0.5f + 0.05f));
            hudCanvas.transform.SetPositionAndRotation(position, Quaternion.LookRotation(position - viewCamera.transform.position, Vector3.up));
            var accent = TurnStyle.Accent(TurnSide);
            var tint = Color.Lerp(UiTokens.RegularFill, accent, 0.14f);
            tint.a = UiTokens.RegularFill.a;
            hudText.color = accent;
            hudPanel.color = tint;
            switch (phase)
            {
                case MatchPhase.PlayerTurn:
                    if (resting)
                    {
                        hudText.text = settings.T("ひとやすみ", "Second Wind");
                    }
                    else if (weakShot)
                    {
                        var shot = shotsLeft >= 2 ? "1 / 2" : "2 / 2";
                        hudText.text = settings.T("あなたの番  ", "Your turn  ") + shot;
                    }
                    else
                    {
                        hudText.text = settings.T("あなたの番  ", "Your turn  ") + settings.Seconds(turnTimer);
                    }

                    break;
                case MatchPhase.CardTargeting:
                    hudText.text = watch.SelectedKind == MagicCardKind.BouncePad
                        ? settings.T("置く場所を選ぶ", "Choose where to place")
                        : settings.T("凍らせる場所を選ぶ", "Choose where to freeze");
                    break;
                case MatchPhase.Simulating:
                    hudText.text = settings.T("止まるまで待つ", "Wait for it to stop");
                    break;
                case MatchPhase.CpuTurn:
                    hudText.text = settings.T("CPU の番  ", "CPU's turn  ") + settings.Seconds(cpu.SecondsLeft);
                    break;
                case MatchPhase.PlaceBoard:
                case MatchPhase.PlaceObstacles:
                case MatchPhase.GameOver:
                    break;
                default:
                    throw new System.ArgumentOutOfRangeException(nameof(phase), phase, null);
            }
        }


        void TickDesktopCamera()
        {
            if (!hands.UsingDesktopFallback)
            {
                return;
            }

            var keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            var move = Vector3.zero;
            if (keyboard.wKey.isPressed)
            {
                move += viewCamera.transform.forward;
            }

            if (keyboard.sKey.isPressed)
            {
                move -= viewCamera.transform.forward;
            }

            if (keyboard.aKey.isPressed)
            {
                move -= viewCamera.transform.right;
            }

            if (keyboard.dKey.isPressed)
            {
                move += viewCamera.transform.right;
            }

            viewCamera.transform.position += move * Time.deltaTime * 0.6f;
            if (Mouse.current != null && Mouse.current.rightButton.isPressed)
            {
                var delta = Mouse.current.delta.ReadValue();
                viewCamera.transform.Rotate(Vector3.up, delta.x * 0.08f, Space.World);
                viewCamera.transform.Rotate(viewCamera.transform.right, -delta.y * 0.08f, Space.World);
            }
        }

        Vector3 PointerOnDesk()
        {
            if (!hands.UsingDesktopFallback)
            {
                var hand = hands.Right.Tracked ? hands.Right : hands.Left;
                if (hand.Tracked)
                {
                    var point = hand.IndexTip.position;
                    if (boardLock.Frame.Locked)
                    {
                        var local = boardLock.Frame.ToLocal(point);
                        local.y = 0f;
                        return boardLock.Frame.ToWorld(local);
                    }

                    return point;
                }
            }

            return hands.DesktopPoint;
        }

        bool PointerPressed()
        {
            return hands.UsingDesktopFallback ? WristWatchController.DesktopPressed() : pinchEdge;
        }

        bool PointerHeld()
        {
            if (hands.UsingDesktopFallback)
            {
                return hands.DesktopHeld;
            }

            var hand = hands.Right.Tracked ? hands.Right : hands.Left;
            return hand.Pinching;
        }

        DeskObstacleActor FindObstacle(Vector3 point)
        {
            for (var i = 0; i < obstacles.Count; i++)
            {
                if (Vector3.Distance(obstacles[i].transform.position, point) < 0.06f)
                {
                    return obstacles[i];
                }
            }

            return null;
        }

        static readonly Vector2 HudSize = new Vector2(520f, 104f);
        const float MenuWidth = 440f;
        const float MenuButtonWidth = MenuWidth - UiTokens.Space32 * 2f;

        void BuildMenus()
        {
            menuCanvas = WorldCanvasFactory.Create("MenuCanvas", null, new Vector2(MenuWidth, 600f), 1);
            menuGroup = menuCanvas.GetComponent<CanvasGroup>();
            menuPanel = WorldCanvasFactory.AddPanel(menuCanvas.transform, new Vector2(MenuWidth, 600f));
            menuTitle = WorldCanvasFactory.AddTitle(menuCanvas.transform, MenuWidth - (UiTokens.HeaderHeight + UiTokens.Space8) * 2f);
            creditsSurface = WorldCanvasFactory.AddSurface(menuCanvas.transform, "CreditsSurface", new Vector2(MenuButtonWidth, 260f), Vector2.zero, UiGlassKind.Plain, UiShape.Squircle, new Color(0f, 0f, 0f, 0.45f), UiTokens.InnerCorner);
            creditsBody = WorldCanvasFactory.AddLabel(creditsSurface.transform, "CreditsBody", new Vector2(MenuButtonWidth - UiTokens.Space24 * 2f, 228f), Vector2.zero, UiTokens.BodySize, TextAnchor.MiddleLeft, UiTokens.Label);
            menuStatus = WorldCanvasFactory.AddLabel(menuCanvas.transform, "MenuStatus", new Vector2(MenuButtonWidth, 56f), Vector2.zero, UiTokens.CaptionSize + 2f, TextAnchor.MiddleCenter, UiTokens.SecondaryLabel);

            menuButtons = new WorldButton[5];
            for (var i = 0; i < menuButtons.Length; i++)
            {
                menuButtons[i] = WorldButton.Create(menuCanvas.transform, "m" + i);
            }

            hudCanvas = WorldCanvasFactory.Create("HudCanvas", null, HudSize);
            hudPanel = WorldCanvasFactory.AddPanel(hudCanvas.transform, HudSize);
            hudText = WorldCanvasFactory.AddLabel(hudCanvas.transform, "HudText", HudSize, Vector2.zero, UiTokens.HudSize, TextAnchor.MiddleCenter, UiTokens.Label, true);
            menuPin = PinLock.Create(menuCanvas.transform, "menuPin");
            menuHome = WorldButton.CreateIcon(menuCanvas.transform, "menuHome", UiGlyph.Home);
        }

        void BuildObstacleEdit()
        {
            obstacleEditCanvas = WorldCanvasFactory.Create("ObstacleEdit", null, new Vector2(360f, 96f), 3);
            obstacleEditCanvas.transform.localScale = Vector3.one * 0.00045f;
            obstacleEditButtons = new WorldButton[3];
            var ids = new[] { "rotate", "kind", "delete" };
            var glyphs = new[] { UiGlyph.Rotate, UiGlyph.Kind, UiGlyph.Trash };
            for (var i = 0; i < ids.Length; i++)
            {
                obstacleEditButtons[i] = WorldButton.Create(obstacleEditCanvas.transform, ids[i]);
                obstacleEditButtons[i].Build("", new Vector2(108f, 88f), i == 2 ? UiButtonRole.Destructive : UiButtonRole.Secondary, UiShape.Squircle, UiGlassKind.Regular);
                obstacleEditButtons[i].AddIconAboveLabel(glyphs[i]);
                obstacleEditButtons[i].Rect.anchoredPosition = new Vector2((i - 1) * 116f, 0f);
            }

            obstacleEditCanvas.gameObject.SetActive(false);
        }

        void SetMenu(string title, string a, string b, string c, string d, string e)
        {
            menuTitle.text = title;
            var labels = new[] { a, b, c, d, e };
            var count = Array.FindAll(labels, l => !string.IsNullOrEmpty(l)).Length;
            var primary = creditsOpen ? -1 : screen == AppScreen.PrePlay ? 3 : 0;
            var status = menuStatus.gameObject.activeSelf;
            var creditHeight = creditsSurface.rectTransform.sizeDelta.y + UiTokens.Space16;

            var height = UiTokens.HeaderHeight + UiTokens.Space16 + UiTokens.Space32
                + count * UiTokens.ButtonHeight + (count - 1) * UiTokens.Space16
                + (status ? 56f + UiTokens.Space8 : 0f) + (creditsOpen ? creditHeight : 0f);
            menuPanel.rectTransform.sizeDelta = new Vector2(MenuWidth, height);
            menuPin.Button.Rect.anchoredPosition = WorldCanvasFactory.HeaderSlot(menuPanel.rectTransform.sizeDelta, 1);
            menuHome.Rect.anchoredPosition = WorldCanvasFactory.HeaderSlot(menuPanel.rectTransform.sizeDelta, -1);
            menuHome.gameObject.SetActive(screen == AppScreen.MainMenu && !creditsOpen);
            menuHome.SetReduceMotion(settings.ReduceEffects);
            menuTitle.rectTransform.anchoredPosition = new Vector2(0f, menuPin.Button.Rect.anchoredPosition.y);
            var y = height * 0.5f - UiTokens.HeaderHeight - (status ? UiTokens.Space8 : UiTokens.Space16);
            if (status)
            {
                menuStatus.rectTransform.anchoredPosition = new Vector2(0f, y - 28f);
                y -= 56f + UiTokens.Space16;
            }

            creditsSurface.gameObject.SetActive(creditsOpen);
            if (creditsOpen)
            {
                creditsSurface.rectTransform.anchoredPosition = new Vector2(0f, y - 130f);
                y -= creditHeight;
            }

            for (var i = 0; i < menuButtons.Length; i++)
            {
                var show = !string.IsNullOrEmpty(labels[i]);
                menuButtons[i].gameObject.SetActive(show);
                if (!show)
                {
                    continue;
                }

                var role = i == primary ? UiButtonRole.Primary : (creditsOpen || (screen != AppScreen.MainMenu && i == count - 1) ? UiButtonRole.Cancel : UiButtonRole.Secondary);
                var kind = role == UiButtonRole.Primary ? UiGlassKind.Tinted : role == UiButtonRole.Cancel ? UiGlassKind.Plain : UiGlassKind.Clear;
                menuButtons[i].Build(labels[i], new Vector2(MenuButtonWidth, UiTokens.ButtonHeight), role, UiShape.Squircle, kind);
                menuButtons[i].Rect.anchoredPosition = new Vector2(0f, y - UiTokens.ButtonHeight * 0.5f);
                menuButtons[i].SetReduceMotion(settings.ReduceEffects);
                menuButtons[i].ApplyTextScale();
                y -= UiTokens.ButtonHeight + UiTokens.Space16;
            }

            WorldCanvasFactory.FitText(menuTitle, UiTokens.TitleSize);
            creditsBody.fontSize = UiTokens.Size(UiTokens.BodySize);
            menuStatus.fontSize = UiTokens.Size(UiTokens.CaptionSize + 2f);
        }

        void SetMenuStatus(string text)
        {
            menuStatus.gameObject.SetActive(!string.IsNullOrEmpty(text));
            menuStatus.text = text;
        }

        void ShowCredits()
        {
            creditsOpen = true;
            menuAppear = 0f;
            SetMenu(settings.T("クレジット", "Credits"), settings.T("メインメニューへ戻る", "Back to menu"), "", "", "", "");
            creditsBody.text = settings.T(
                "3D モデル: Blender 4.2 で自作\n\n効果音と BGM: 自作の合成音\n\nフォント: Zen Kaku Gothic New\nSIL Open Font License 1.1",
                "3D models: original, made in Blender 4.2\n\nSound and music: original synthesis\n\nFont: Zen Kaku Gothic New\nSIL Open Font License 1.1");
        }

        void PlaceMenuInFront()
        {
            if (!menuCanvas.gameObject.activeSelf)
            {
                return;
            }

            menuPin.Show(menuPinned ? PinVisual.Pinned : PinVisual.Following, settings.ReduceEffects);
            if (!menuPinned)
            {
                var head = viewCamera.transform;
                var pose = WorldCanvasFactory.InFrontOf(head, 0.4f);
                menuScale = UiTokens.MetresPerUnit * (0.4f / 0.65f);
                if (screen == AppScreen.PrePlay && boardLock.Frame.Locked)
                {
                    const float depth = 0.5f;
                    var side = settings.WatchOnLeft ? 1f : -1f;
                    var size = menuPanel.rectTransform.sizeDelta;
                    menuScale = UiTokens.MetresPerUnit * 0.6f;
                    var halfHeight = Mathf.Tan(viewCamera.fieldOfView * 0.5f * Mathf.Deg2Rad) * depth;
                    var x = Mathf.Max(0.1f, halfHeight * viewCamera.aspect - size.x * menuScale * 0.5f - 0.02f);
                    var y = halfHeight - size.y * menuScale * 0.5f - 0.02f;
                    var docked = head.TransformPoint(new Vector3(side * x, Mathf.Max(0f, y), depth));
                    pose = new Pose(docked, head.rotation);
                }

                menuCanvas.transform.SetPositionAndRotation(pose.position, pose.rotation);
            }

            menuAppear = Mathf.MoveTowards(menuAppear, 1f, Time.unscaledDeltaTime / 0.18f);
            var ease = 1f - Mathf.Pow(1f - menuAppear, 3f);
            var motion = !settings.ReduceEffects;
            menuGroup.alpha = ease;
            menuCanvas.transform.localScale = Vector3.one * menuScale * (motion ? Mathf.Lerp(0.96f, 1f, ease) : 1f);
            menuPanel.SetLens(motion ? Mathf.Lerp(2f, 1f, ease) : 1f);
        }

        void RefreshTextScale()
        {
            WorldCanvasFactory.FitText(menuTitle, UiTokens.TitleSize);
            creditsBody.fontSize = UiTokens.Size(UiTokens.BodySize);
            menuStatus.fontSize = UiTokens.Size(UiTokens.CaptionSize + 2f);
            hudText.fontSize = UiTokens.Size(UiTokens.HudSize);
            foreach (var button in menuButtons)
            {
                button.ApplyTextScale();
            }

            if (obstacleEditButtons != null)
            {
                foreach (var button in obstacleEditButtons)
                {
                    button.ApplyTextScale();
                }
            }
        }

        void ApplyObstacleLooks()
        {
            for (var i = 0; i < obstacles.Count; i++)
            {
                obstacles[i].ApplyLook(settings.View);
            }
        }

        static float NextTextScale(float value)
        {
            if (value < 0.9f)
            {
                return 1f;
            }

            if (value < 1.05f)
            {
                return 1.15f;
            }

            if (value < 1.25f)
            {
                return 1.3f;
            }

            return 0.85f;
        }

        static ViewMode NextView(ViewMode view)
        {
            switch (view)
            {
                case ViewMode.Passthrough:
                    return ViewMode.DeskTexture;
                case ViewMode.DeskTexture:
                    return ViewMode.FullVr;
                case ViewMode.FullVr:
                    return ViewMode.Passthrough;
                default:
                    throw new ArgumentOutOfRangeException(nameof(view), view, null);
            }
        }

        /// <summary>0% to 100% in steps of 20%, then back to silence.</summary>
        static float NextVolume(float value)
        {
            const int steps = 5;
            var step = Mathf.FloorToInt(value * steps + 0.01f);
            return (step + 1) % (steps + 1) / (float)steps;
        }

        /// <summary>20% to 100%. A shot always needs some strength, so there is no 0% step.</summary>
        static float NextShotStrength(float value)
        {
            var next = value + 0.2f;
            return next > 1.01f ? 0.2f : next;
        }

        static ObstacleKind NextObstacle(ObstacleKind kind)
        {
            switch (kind)
            {
                case ObstacleKind.Book:
                    return ObstacleKind.PencilCase;
                case ObstacleKind.PencilCase:
                    return ObstacleKind.Ruler;
                case ObstacleKind.Ruler:
                    return ObstacleKind.Cup;
                case ObstacleKind.Cup:
                    return ObstacleKind.Book;
                default:
                    throw new System.ArgumentOutOfRangeException(nameof(kind), kind, null);
            }
        }

        static float ObstacleHeight(ObstacleKind kind)
        {
            switch (kind)
            {
                case ObstacleKind.Book:
                    return 0.0125f;
                case ObstacleKind.PencilCase:
                    return 0.014f;
                case ObstacleKind.Ruler:
                    return 0.003f;
                case ObstacleKind.Cup:
                    return 0.025f;
                default:
                    throw new System.ArgumentOutOfRangeException(nameof(kind), kind, null);
            }
        }

        public AppScreen EditorScreen => screen;

        public void EditorBeginMatch()
        {
            boardLock.SetVisible(true);
            boardLock.LockDefault(viewCamera);
            ShowScreen(AppScreen.Play);
        }

        public bool EditorFireProbeShot()
        {
            if (erasers.Count < 2 || !boardLock.Frame.Locked)
            {
                return false;
            }

            Fire(new ShotCommand
            {
                LocalDirection = Vector3.forward,
                Power01 = 0.42f,
                Kind = ShotKind.PinchPull,
                EraserIndex = 0
            });
            return true;
        }

        public string EditorPoseSample()
        {
            return "player=" + boardLock.Frame.ToLocal(erasers[0].transform.position).ToString("F3")
                + " cpu=" + boardLock.Frame.ToLocal(erasers[1].transform.position).ToString("F3")
                + " board=" + boardLock.Root.position.ToString("F3");
        }

        public void EditorPlaceBook()
        {
            if (!boardLock.Frame.Locked)
            {
                return;
            }

            AddObstacle(ObstacleKind.Book, new Vector3(0.12f, 0f, 0f));
        }

        public void EditorAddIce()
        {
            ice.AddPatch(Vector3.zero);
        }

        public void EditorKnockCpuOff()
        {
            if (erasers.Count < 2 || erasers[1].Fallen || phase == MatchPhase.GameOver)
            {
                return;
            }

            erasers[1].ResetPose(boardLock.Frame.ToWorld(new Vector3(0f, XrEraser.Height * 0.5f, 0.18f)), boardLock.Frame.Rotation);
            Fire(new ShotCommand
            {
                LocalDirection = Vector3.forward,
                Power01 = 1f,
                Kind = ShotKind.Flick,
                EraserIndex = 1
            });
        }

        public string EditorProbeReport()
        {
            var origin = FindAnyObjectByType<XROrigin>();
            var moved = erasers.Count > 0 && boardLock.Frame.Locked
                && (erasers[0].Body.linearVelocity.sqrMagnitude > 0.0001f
                    || Vector3.Distance(erasers[0].transform.position, boardLock.Frame.ToWorld(PlayerStart + Vector3.up * XrEraser.Height * 0.5f)) > 0.01f
                    || erasers[0].Fallen
                    || erasers[1].Fallen);
            var cpuAlive = erasers.Count > 1 && !erasers[1].Fallen;
            var playerFallen = erasers.Count > 0 && erasers[0].Fallen;
            var iceReady = ice.Patches.Count > 0;
            var bookReady = obstacles.Count > 0;
            var watchReady = watch != null;
            var ok = origin != null && boardLock.Frame.Locked && moved && iceReady && bookReady && watchReady;
            return (ok ? "ok" : "fail")
                + " origin=" + (origin != null)
                + " locked=" + boardLock.Frame.Locked
                + " moved=" + moved
                + " cpuAlive=" + cpuAlive
                + " playerFallen=" + playerFallen
                + " playerLocal=" + (erasers.Count > 0 ? boardLock.Frame.ToLocal(erasers[0].transform.position).ToString("F3") : "-")
                + " cpuLocal=" + (erasers.Count > 1 ? boardLock.Frame.ToLocal(erasers[1].transform.position).ToString("F3") : "-")
                + " board=" + (boardLock.Root != null ? boardLock.Root.position.ToString("F3") : "-")
                + " collider=" + (boardLock.Root != null && boardLock.Root.Find("BoardCollider") != null)
                + " ice=" + iceReady
                + " book=" + bookReady
                + " watch=" + watchReady
                + " screen=" + screen
                + " phase=" + phase;
        }
    }

    public sealed class EraserCollisionRelay : MonoBehaviour
    {
        KeshipinXrApp app;
        XrEraser eraser;

        public void Bind(KeshipinXrApp owner, XrEraser ownerEraser)
        {
            app = owner;
            eraser = ownerEraser;
        }

        void OnCollisionEnter(Collision collision)
        {
            var obstacle = collision.collider.GetComponent<DeskObstacleActor>();
            if (obstacle != null && collision.contactCount > 0)
            {
                app.OnObstacleHit(eraser, obstacle, collision);
            }
        }
    }
}
