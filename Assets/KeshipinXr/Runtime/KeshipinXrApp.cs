using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.InputSystem.XR;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using Unity.XR.CoreUtils;

namespace KeshipinXr
{
    public sealed class KeshipinXrApp : MonoBehaviour
    {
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
        IceFieldController ice;
        FeedbackDirector feedback;
        XrAudio audio;
        WristWatchController watch;
        ARPlaneManager planeManager;
        Canvas menuCanvas;
        Canvas hudCanvas;
        Text hudText;
        WorldButton[] menuButtons;
        AppScreen screen = AppScreen.MainMenu;
        MatchPhase phase = MatchPhase.PlaceBoard;
        ObstacleKind nextObstacle = ObstacleKind.Book;
        DeskObstacleActor heldObstacle;
        float settleTimer;
        float turnTimer;
        bool playerWon;
        PhysicsMaterial deskMaterial;
        PhysicsMaterial iceMaterial;
        GameObject confetti;

        public void Boot()
        {
            settings = XrSettings.Load();
            BuildRig();
            BuildSystems();
            ShowScreen(AppScreen.MainMenu);
        }

        void Update()
        {
            TickDesktopCamera();
            hands.Tick(boardLock.Frame, erasers);
            ice.Tick(Time.deltaTime);
            TickWatch();
            TickScreen();
            TickHud();
        }

        void BuildRig()
        {
            var session = new GameObject("AR Session");
            session.AddComponent<ARSession>();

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
            planeManager = originGo.AddComponent<ARPlaneManager>();
            planeManager.enabled = false;
            var anchors = originGo.AddComponent<ARAnchorManager>();
            boardLock = originGo.AddComponent<BoardLockController>();
            boardLock.Bind(planeManager, anchors);
            deskMaterial = boardLock.CreateDeskMaterial();
            iceMaterial = boardLock.CreateIceMaterial();

            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var eventGo = new GameObject("EventSystem");
                eventGo.AddComponent<EventSystem>();
                eventGo.AddComponent<InputSystemUIInputModule>();
                TryAddXrUiModule(eventGo);
            }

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
            cpu.Build();
            ice = gameObject.AddComponent<IceFieldController>();
            ice.Bind(boardLock.Frame);
            audio = gameObject.AddComponent<XrAudio>();
            audio.Bind(settings);
            feedback = gameObject.AddComponent<FeedbackDirector>();
            feedback.Bind(audio, settings);
            var watchGo = new GameObject("WristWatch");
            watch = watchGo.AddComponent<WristWatchController>();
            watch.Bind(settings, viewCamera);
            BuildMenus();
            SpawnErasers();
        }

        void SpawnErasers()
        {
            erasers.Clear();
            erasers.Add(CreateEraser(0, new Color(0.92f, 0.55f, 0.62f)));
            erasers.Add(CreateEraser(1, new Color(0.45f, 0.72f, 0.95f)));
        }

        XrEraser CreateEraser(int index, Color color)
        {
            var go = new GameObject(index == 0 ? "PlayerEraser" : "CpuEraser");
            var eraser = go.AddComponent<XrEraser>();
            eraser.Build(index, color, deskMaterial, iceMaterial);
            go.AddComponent<EraserCollisionRelay>().Bind(this, eraser);
            go.SetActive(false);
            return eraser;
        }

        void ShowScreen(AppScreen next)
        {
            screen = next;
            menuCanvas.gameObject.SetActive(next != AppScreen.Play);
            hudCanvas.gameObject.SetActive(next == AppScreen.Play || next == AppScreen.Result);
            switch (next)
            {
                case AppScreen.MainMenu:
                    audio.PlayMenuBgm();
                    SetMenu(
                        settings.T("KESHIPIN XR", "KESHIPIN XR"),
                        settings.T("CPU 対戦を始める", "Start CPU match"),
                        settings.T("設定", "Settings"),
                        settings.T("クレジット", "Credits"),
                        "",
                        "");
                    HideMatch();
                    break;
                case AppScreen.PrePlay:
                    audio.PlayMenuBgm();
                    phase = MatchPhase.PlaceBoard;
                    boardLock.SetDetecting(true);
                    boardLock.BeginManual();
                    SetMenu(
                        settings.T("プレイ前設定", "Pre-play"),
                        settings.T("机を検出して置く", "Detect desk"),
                        settings.T("机の2角を指す / 既定の机", "Point 2 corners / default desk"),
                        settings.T("障害物を置く", "Place obstacles"),
                        settings.T("試合開始", "Start match"),
                        settings.T("メインメニューへ戻る", "Back to menu"));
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
                        settings.T("メインメニューへ戻る", "Main menu"),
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
            if (menuButtons == null || screen == AppScreen.Play)
            {
                return;
            }

            var poke = hands.UsingDesktopFallback
                ? viewCamera.ScreenToWorldPoint(new Vector3(Mouse.current != null ? Mouse.current.position.ReadValue().x : 0f, Mouse.current != null ? Mouse.current.position.ReadValue().y : 0f, 0.44f))
                : (hands.Right.Tracked ? hands.Right.IndexTip.position : hands.Left.IndexTip.position);
            var pressed = hands.UsingDesktopFallback
                ? Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame
                : (hands.Right.Tracked ? hands.Right.Pinching : hands.Left.Pinching);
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

                audio.PlayMenuConfirm();
                HandleMenu(i);
            }
        }

        void HandleMenu(int index)
        {
            switch (screen)
            {
                case AppScreen.MainMenu:
                    if (index == 0)
                    {
                        ShowScreen(AppScreen.PrePlay);
                    }
                    else if (index == 1)
                    {
                        watch.OpenSettingsFromMenu();
                        watch.RefreshLabels();
                    }
                    else if (index == 2)
                    {
                        hudText.text = settings.T("効果音は自作合成。詳細は Docs/keshipin-xr/CREDITS.md", "SFX are original synthesis. See CREDITS.md");
                    }

                    break;
                case AppScreen.PrePlay:
                    if (index == 0)
                    {
                        if (!boardLock.TryLockFromPlanes(viewCamera))
                        {
                            hudText.text = settings.T("机を検出できません。2角を指すか、既定の机を使ってください。", "Desk not found. Point two corners or use the default desk.");
                        }
                    }
                    else if (index == 1)
                    {
                        boardLock.LockDefault(viewCamera);
                    }
                    else if (index == 2)
                    {
                        phase = MatchPhase.PlaceObstacles;
                    }
                    else if (index == 3)
                    {
                        if (boardLock.Frame.Locked)
                        {
                            ShowScreen(AppScreen.Play);
                        }
                    }
                    else if (index == 4)
                    {
                        ShowScreen(AppScreen.MainMenu);
                    }

                    break;
                case AppScreen.Result:
                    if (index == 0)
                    {
                        ShowScreen(AppScreen.PrePlay);
                    }
                    else if (index == 1)
                    {
                        ShowScreen(AppScreen.MainMenu);
                    }

                    break;
                case AppScreen.Play:
                    break;
                default:
                    throw new System.ArgumentOutOfRangeException(nameof(screen), screen, null);
            }
        }

        void TickPrePlay()
        {
            if (phase == MatchPhase.PlaceBoard && !boardLock.Frame.Locked)
            {
                var point = PointerOnDesk();
                var pressed = PointerPressed();
                if (pressed)
                {
                    boardLock.TryAddCorner(point);
                }
            }

            if (boardLock.Frame.Locked)
            {
                PlaceErasers();
            }

            if (phase == MatchPhase.PlaceObstacles && boardLock.Frame.Locked)
            {
                TickObstaclePlacement();
            }
        }

        void TickPlay()
        {
            if (phase == MatchPhase.GameOver)
            {
                return;
            }

            UpdateIceFlags();
            CheckFalls();
            TickSlideAudio();

            if (watch.CardSelected && phase == MatchPhase.PlayerTurn)
            {
                phase = MatchPhase.CardTargeting;
            }

            switch (phase)
            {
                case MatchPhase.PlayerTurn:
                    turnTimer -= Time.deltaTime;
                    TickPlayerShot();
                    if (turnTimer <= 0f)
                    {
                        BeginCpu();
                    }

                    break;
                case MatchPhase.CardTargeting:
                    if (PointerPressed())
                    {
                        var local = boardLock.Frame.ToLocal(PointerOnDesk());
                        ice.AddPatch(local);
                        audio.PlayIce(PointerOnDesk());
                        watch.CardSelected = false;
                        phase = MatchPhase.PlayerTurn;
                    }

                    break;
                case MatchPhase.Simulating:
                    if (AllSettled())
                    {
                        settleTimer += Time.deltaTime;
                        if (settleTimer > 0.45f)
                        {
                            if (phase != MatchPhase.GameOver)
                            {
                                BeginCpu();
                            }
                        }
                    }
                    else
                    {
                        settleTimer = 0f;
                    }

                    break;
                case MatchPhase.CpuTurn:
                    if (cpu.TryFire(out var shot) && !erasers[1].Fallen)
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
            var busy = pinch.Busy || flick.State == FlickPoseState.Charging || flick.State == FlickPoseState.Armed;
            if (flick.Tick(hands, boardLock.Frame, erasers, 0, audio, out var flickShot))
            {
                Fire(flickShot);
                return;
            }

            if (!busy && pinch.Tick(hands, boardLock.Frame, erasers, 0, audio, feedback, out var pinchShot))
            {
                Fire(pinchShot);
            }
        }

        void Fire(ShotCommand shot)
        {
            if (phase == MatchPhase.GameOver || shot.EraserIndex < 0 || shot.EraserIndex >= erasers.Count)
            {
                return;
            }

            var eraser = erasers[shot.EraserIndex];
            eraser.ApplyShot(shot, boardLock.Frame, settings.ShotStrength);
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
            cpu.Cancel();
        }

        void BeginCpu()
        {
            if (erasers[0].Fallen || erasers[1].Fallen)
            {
                return;
            }

            phase = MatchPhase.CpuTurn;
            cpu.BeginTurn(erasers[1], erasers[0], boardLock.Frame);
        }

        void StartMatch()
        {
            ice.Clear();
            PlaceErasers();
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
            erasers[0].ResetPose(boardLock.Frame.ToWorld(new Vector3(0f, XrEraser.Height * 0.5f, -0.12f)), boardLock.Frame.Rotation);
            erasers[1].ResetPose(boardLock.Frame.ToWorld(new Vector3(0f, XrEraser.Height * 0.5f, 0.12f)), boardLock.Frame.Rotation);
            Physics.SyncTransforms();
        }

        void HideMatch()
        {
            for (var i = 0; i < erasers.Count; i++)
            {
                erasers[i].gameObject.SetActive(false);
            }
        }

        void TickObstaclePlacement()
        {
            var point = PointerOnDesk();
            var local = boardLock.Frame.ToLocal(point);
            if (!boardLock.Frame.ContainsLocal(local, 0.02f))
            {
                return;
            }

            if (PointerPressed())
            {
                heldObstacle = FindObstacle(point);
                if (heldObstacle != null)
                {
                    heldObstacle.BeginHold();
                }
                else
                {
                    var actor = new GameObject(nextObstacle.ToString()).AddComponent<DeskObstacleActor>();
                    actor.Build(nextObstacle);
                    var world = boardLock.Frame.ToWorld(new Vector3(local.x, ObstacleHeight(nextObstacle), local.z));
                    actor.Place(world, boardLock.Frame.Rotation);
                    obstacles.Add(actor);
                    feedback.Play(new FeedbackEvent
                    {
                        Kind = FeedbackKind.Place,
                        Tier = FeedbackTier.Small,
                        Strength01 = 0.2f,
                        WorldPoint = world,
                        WorldNormal = Vector3.up,
                        Material = HitMaterial.Book,
                        Target = actor.transform
                    });
                    nextObstacle = NextObstacle(nextObstacle);
                }
            }

            if (heldObstacle != null && PointerHeld())
            {
                heldObstacle.HoldAt(boardLock.Frame.ToWorld(new Vector3(local.x, ObstacleHeight(heldObstacle.Kind), local.z)));
            }
            else if (heldObstacle != null)
            {
                heldObstacle.EndHold();
                heldObstacle = null;
            }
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

                    ShowScreen(AppScreen.Result);
                    return;
                }
            }
        }

        void UpdateIceFlags()
        {
            for (var i = 0; i < erasers.Count; i++)
            {
                var onIce = ice.Contains(erasers[i].transform.position);
                if (onIce && !erasers[i].OnIce)
                {
                    feedback.Play(new FeedbackEvent
                    {
                        Kind = FeedbackKind.IceEnter,
                        Tier = FeedbackTier.Medium,
                        Strength01 = 0.4f,
                        WorldPoint = erasers[i].transform.position,
                        WorldNormal = Vector3.up,
                        Material = HitMaterial.Ice,
                        OnIce = true,
                        Target = erasers[i].transform
                    });
                }

                erasers[i].OnIce = onIce;
                erasers[i].ApplySurface();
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
                audio.SetSlide(Mathf.Clamp01(fastest / 1.4f), moving.transform.position, moving.OnIce);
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

                if (erasers[i].Body.linearVelocity.sqrMagnitude > 0.0025f)
                {
                    return false;
                }
            }

            return true;
        }

        void TickWatch()
        {
            var busy = pinch.Busy || flick.State == FlickPoseState.Charging || flick.State == FlickPoseState.Armed;
            watch.Tick(hands, busy, screen == AppScreen.Play && phase == MatchPhase.PlayerTurn);
            if (watch.State != WatchUiState.SettingsOpen)
            {
                return;
            }

            if (watch.ConsumeSetting("master"))
            {
                settings.MasterVolume = Cycle(settings.MasterVolume);
            }
            else if (watch.ConsumeSetting("bgm"))
            {
                settings.BgmVolume = Cycle(settings.BgmVolume);
            }
            else if (watch.ConsumeSetting("se"))
            {
                settings.SeVolume = Cycle(settings.SeVolume);
            }
            else if (watch.ConsumeSetting("power"))
            {
                settings.ShotStrength = Cycle(settings.ShotStrength);
            }
            else if (watch.ConsumeSetting("turn"))
            {
                settings.TurnSeconds = settings.TurnSeconds >= 30f ? 10f : settings.TurnSeconds + 5f;
            }
            else if (watch.ConsumeSetting("lang"))
            {
                settings.Japanese = !settings.Japanese;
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
            else if (watch.ConsumeSetting("board"))
            {
                boardLock.RelockClear();
                ShowScreen(AppScreen.PrePlay);
                watch.CloseSettings();
            }
            else if (watch.ConsumeSetting("menu") || watch.ConsumeSetting("quit"))
            {
                ShowScreen(AppScreen.MainMenu);
                watch.CloseSettings();
            }
            else if (watch.ConsumeSetting("close"))
            {
                watch.CloseSettings();
            }

            settings.Save();
            watch.RefreshLabels();
        }

        public void OnEraserHit(XrEraser eraser, Collision collision)
        {
            if (collision.contactCount <= 0)
            {
                return;
            }

            var contact = collision.GetContact(0);
            var otherEraser = collision.collider.GetComponent<XrEraser>();
            var obstacle = collision.collider.GetComponent<DeskObstacleActor>();
            var material = HitMaterial.Desk;
            if (otherEraser != null)
            {
                material = HitMaterial.Eraser;
            }
            else if (obstacle != null)
            {
                obstacle.Bounce();
                material = obstacle.Kind == ObstacleKind.PencilCase ? HitMaterial.PencilCase : HitMaterial.Book;
            }

            var strength = Mathf.Clamp01(collision.relativeVelocity.magnitude / 1.6f);
            var kind = obstacle != null ? FeedbackKind.Bounce : FeedbackKind.Hit;
            feedback.Play(new FeedbackEvent
            {
                Kind = kind,
                Tier = FeedbackDirector.TierFor(kind, strength),
                Strength01 = strength,
                WorldPoint = contact.point,
                WorldNormal = contact.normal,
                Material = eraser.OnIce ? HitMaterial.Ice : material,
                OnIce = eraser.OnIce,
                Target = eraser.transform
            });
        }

        void TickHud()
        {
            if (hudText == null)
            {
                return;
            }

            if (screen == AppScreen.Play)
            {
                hudCanvas.transform.position = boardLock.Frame.Locked
                    ? boardLock.Frame.ToWorld(new Vector3(0.34f, 0.08f, 0f))
                    : viewCamera.transform.position + viewCamera.transform.forward * 0.5f;
                hudCanvas.transform.rotation = Quaternion.LookRotation(hudCanvas.transform.position - viewCamera.transform.position, Vector3.up);
                hudText.text = settings.T("手番 ", "Turn ") + phase + "  " + turnTimer.ToString("0.0");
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
            if (hands.UsingDesktopFallback)
            {
                return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
            }

            var hand = hands.Right.Tracked ? hands.Right : hands.Left;
            return hand.Pinching;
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

        void BuildMenus()
        {
            menuCanvas = WorldCanvasFactory.Create("MenuCanvas", null, new Vector2(640f, 720f));
            menuButtons = new WorldButton[5];
            var title = new GameObject("Title");
            title.transform.SetParent(menuCanvas.transform, false);
            var titleText = title.AddComponent<Text>();
            titleText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
            titleText.alignment = TextAnchor.MiddleCenter;
            titleText.fontSize = 42;
            titleText.color = Color.white;
            titleText.raycastTarget = false;
            var titleRect = title.GetComponent<RectTransform>();
            titleRect.sizeDelta = new Vector2(600f, 80f);
            titleRect.anchoredPosition = new Vector2(0f, 280f);

            for (var i = 0; i < menuButtons.Length; i++)
            {
                var go = new GameObject("Menu" + i);
                go.transform.SetParent(menuCanvas.transform, false);
                var button = go.AddComponent<WorldButton>();
                button.Build("m" + i, "", new Vector2(520f, 70f), new Color(0.18f, 0.22f, 0.28f, 0.94f));
                go.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 160f - i * 90f);
                menuButtons[i] = button;
            }

            hudCanvas = WorldCanvasFactory.Create("HudCanvas", null, new Vector2(420f, 80f));
            var hudGo = new GameObject("HudText");
            hudGo.transform.SetParent(hudCanvas.transform, false);
            hudText = hudGo.AddComponent<Text>();
            hudText.font = titleText.font;
            hudText.fontSize = 28;
            hudText.alignment = TextAnchor.MiddleCenter;
            hudText.color = Color.white;
            hudText.raycastTarget = false;
            hudGo.GetComponent<RectTransform>().sizeDelta = new Vector2(420f, 80f);
        }

        void SetMenu(string title, string a, string b, string c, string d, string e)
        {
            var titleText = menuCanvas.transform.Find("Title").GetComponent<Text>();
            titleText.text = title;
            var labels = new[] { a, b, c, d, e };
            for (var i = 0; i < menuButtons.Length; i++)
            {
                var show = !string.IsNullOrEmpty(labels[i]);
                menuButtons[i].gameObject.SetActive(show);
                menuButtons[i].SetText(labels[i]);
            }
        }

        void PlaceMenuInFront()
        {
            if (!menuCanvas.gameObject.activeSelf)
            {
                return;
            }

            menuCanvas.transform.position = viewCamera.transform.position + viewCamera.transform.forward * 0.55f;
            menuCanvas.transform.rotation = Quaternion.LookRotation(viewCamera.transform.forward, Vector3.up);
        }

        static float Cycle(float value)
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

        static void TryAddXrUiModule(GameObject eventGo)
        {
            var type = System.Type.GetType("UnityEngine.XR.Interaction.Toolkit.UI.XRUIInputModule, Unity.XR.Interaction.Toolkit");
            if (type != null)
            {
                eventGo.AddComponent(type);
            }
        }

        public AppScreen EditorScreen => screen;

        public void EditorBeginMatch()
        {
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
                LocalContact = boardLock.Frame.ToLocal(erasers[0].transform.position),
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

            var actor = new GameObject("Book").AddComponent<DeskObstacleActor>();
            actor.Build(ObstacleKind.Book);
            var world = boardLock.Frame.ToWorld(new Vector3(0.12f, 0.016f, 0f));
            actor.transform.SetParent(boardLock.Root, true);
            actor.Place(world, boardLock.Frame.Rotation);
            obstacles.Add(actor);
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
                LocalContact = boardLock.Frame.ToLocal(erasers[1].transform.position),
                Kind = ShotKind.Flick,
                EraserIndex = 1
            });
        }

        public string EditorProbeReport()
        {
            var origin = FindAnyObjectByType<XROrigin>();
            var moved = erasers.Count > 0 && boardLock.Frame.Locked
                && (erasers[0].Body.linearVelocity.sqrMagnitude > 0.0001f
                    || Vector3.Distance(erasers[0].transform.position, boardLock.Frame.ToWorld(new Vector3(0f, XrEraser.Height * 0.5f, -0.12f))) > 0.01f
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
            app?.OnEraserHit(eraser, collision);
        }
    }
}
