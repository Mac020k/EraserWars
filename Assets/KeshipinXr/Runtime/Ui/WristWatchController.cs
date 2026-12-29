using UnityEngine;

namespace KeshipinXr
{
    public sealed class WristWatchController : MonoBehaviour
    {
        public WatchUiState State { get; private set; } = WatchUiState.Hidden;
        public bool CardSelected { get; set; }
        public Transform SettingsRoot => settingsCanvas.transform;

        XrSettings settings;
        Camera viewCamera;
        Canvas watchCanvas;
        Canvas cardCanvas;
        Canvas settingsCanvas;
        WorldButton faceButton;
        WorldButton cardButton;
        WorldButton[] settingButtons;
        Transform watchVisual;
        bool settingsLocked;
        Pose lockedSettingsPose;
        float cardAppear;
        bool pokeHeld;

        public void Bind(XrSettings xrSettings, Camera camera)
        {
            settings = xrSettings;
            viewCamera = camera;
            BuildWatch();
            BuildCard();
            BuildSettings();
        }

        public void Tick(HandPoseReader hands, bool shotBusy, bool cardAllowed)
        {
            var watchHand = hands.WatchHand(settings.WatchOnLeft);
            var other = hands.Dominant(settings.WatchOnLeft);
            var hasWatch = watchHand.Tracked || hands.UsingDesktopFallback;
            if (!hasWatch)
            {
                State = WatchUiState.Hidden;
                SetVisible(false);
                return;
            }

            Pose watchPose;
            if (hands.UsingDesktopFallback)
            {
                watchPose = new Pose(
                    viewCamera.transform.position + viewCamera.transform.right * (settings.WatchOnLeft ? -0.18f : 0.18f) + viewCamera.transform.forward * 0.28f + Vector3.down * 0.18f,
                    Quaternion.LookRotation(viewCamera.transform.forward, Vector3.up));
            }
            else
            {
                watchPose = watchHand.Wrist;
            }

            transform.SetPositionAndRotation(watchPose.position, watchPose.rotation * Quaternion.Euler(90f, 0f, 0f));
            var faceVisible = IsFaceVisible();
            if (!faceVisible && State != WatchUiState.SettingsOpen)
            {
                State = WatchUiState.Hidden;
                cardCanvas.gameObject.SetActive(false);
                CardSelected = false;
                return;
            }

            watchCanvas.gameObject.SetActive(true);
            var pokePoint = hands.UsingDesktopFallback ? DesktopPokePoint() : other.IndexTip.position;
            var poking = hands.UsingDesktopFallback ? hands.DesktopHeld : other.Tracked;
            var pokePressed = poking && !pokeHeld;
            pokeHeld = poking;

            if (State != WatchUiState.SettingsOpen)
            {
                faceButton.Poke(pokePoint, pokePressed && !shotBusy);
                if (faceButton.ConsumePress() && !shotBusy)
                {
                    OpenSettings();
                }
            }

            if (State == WatchUiState.SettingsOpen)
            {
                TickSettings(pokePoint, pokePressed);
                return;
            }

            if (faceVisible)
            {
                State = cardAllowed ? WatchUiState.CardPresented : WatchUiState.FaceVisible;
                cardCanvas.gameObject.SetActive(cardAllowed);
                if (cardAllowed)
                {
                    cardAppear = Mathf.MoveTowards(cardAppear, 1f, Time.unscaledDeltaTime * 4f);
                    var up = viewCamera.transform.up * 0.07f + viewCamera.transform.forward * 0.02f;
                    cardCanvas.transform.position = transform.position + up;
                    cardCanvas.transform.rotation = Quaternion.LookRotation(cardCanvas.transform.position - viewCamera.transform.position, Vector3.up);
                    var ease = 1f - Mathf.Pow(1f - cardAppear, 3f);
                    cardCanvas.transform.localScale = Vector3.one * 0.001f * Mathf.LerpUnclamped(0.6f, CardSelected ? 1.08f : 1f, ease);
                    cardButton.Poke(pokePoint, pokePressed && !shotBusy);
                    if (cardButton.ConsumePress())
                    {
                        CardSelected = !CardSelected;
                    }
                }
            }
            else
            {
                cardAppear = 0f;
                cardCanvas.gameObject.SetActive(false);
            }

            if (settingsLocked)
            {
                settingsCanvas.transform.SetPositionAndRotation(lockedSettingsPose.position, lockedSettingsPose.rotation);
            }
        }

        public bool ConsumeSetting(string id)
        {
            if (settingButtons == null)
            {
                return false;
            }

            for (var i = 0; i < settingButtons.Length; i++)
            {
                if (settingButtons[i].Id == id && settingButtons[i].ConsumePress())
                {
                    return true;
                }
            }

            return false;
        }

        public void CloseSettings()
        {
            State = WatchUiState.FaceVisible;
            settingsCanvas.gameObject.SetActive(false);
            settingsLocked = false;
        }

        public void OpenSettingsFromMenu()
        {
            OpenSettings();
        }

        public void RefreshLabels()
        {
            if (settingButtons == null)
            {
                return;
            }

            settingButtons[0].SetText(settings.T("マスター ", "Master ") + settings.MasterVolume.ToString("0.0"));
            settingButtons[1].SetText(settings.T("BGM ", "BGM ") + settings.BgmVolume.ToString("0.0"));
            settingButtons[2].SetText(settings.T("SE ", "SE ") + settings.SeVolume.ToString("0.0"));
            settingButtons[3].SetText(settings.T("弾く強さ ", "Power ") + settings.ShotStrength.ToString("0.0"));
            settingButtons[4].SetText(settings.T("ターン ", "Turn ") + settings.TurnSeconds.ToString("0") + "s");
            settingButtons[5].SetText(settings.Japanese ? "日本語" : "English");
            settingButtons[6].SetText(settings.T("演出軽減 ", "Reduce FX ") + OnOff(settings.ReduceEffects));
            settingButtons[7].SetText(settings.T("フラッシュ軽減 ", "Reduce flash ") + OnOff(settings.ReduceFlash));
            settingButtons[8].SetText(settings.WatchOnLeft ? settings.T("時計: 左", "Watch: Left") : settings.T("時計: 右", "Watch: Right"));
            settingButtons[9].SetText(settings.T("盤面を置き直す", "Replace board"));
            settingButtons[10].SetText(settings.T("メインメニューへ", "Main menu"));
            settingButtons[11].SetText(settings.T("試合をやめる", "Quit match"));
            settingButtons[12].SetText(settings.T("閉じる", "Close"));
            cardButton.SetText(CardSelected ? settings.T("Ice Field 選択中", "Ice Field selected") : "Ice Field");
        }

        void OpenSettings()
        {
            State = WatchUiState.SettingsOpen;
            settingsCanvas.gameObject.SetActive(true);
            lockedSettingsPose = new Pose(
                viewCamera.transform.position + viewCamera.transform.forward * 0.44f,
                Quaternion.LookRotation(viewCamera.transform.forward, Vector3.up));
            settingsCanvas.transform.SetPositionAndRotation(lockedSettingsPose.position, lockedSettingsPose.rotation);
            settingsLocked = true;
            cardCanvas.gameObject.SetActive(false);
            RefreshLabels();
        }

        void TickSettings(Vector3 pokePoint, bool pokePressed)
        {
            settingsCanvas.gameObject.SetActive(true);
            for (var i = 0; i < settingButtons.Length; i++)
            {
                settingButtons[i].Poke(pokePoint, pokePressed);
            }
        }

        bool IsFaceVisible()
        {
            var toWatch = transform.position - viewCamera.transform.position;
            if (toWatch.sqrMagnitude < 0.0001f)
            {
                return false;
            }

            var facing = Vector3.Dot(viewCamera.transform.forward, toWatch.normalized) > 0.35f;
            var faceTowardCamera = Vector3.Dot(transform.forward, -toWatch.normalized) > 0.05f;
            return facing && faceTowardCamera;
        }

        Vector3 DesktopPokePoint()
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse == null)
            {
                return viewCamera.transform.position + viewCamera.transform.forward;
            }

            var ray = viewCamera.ScreenPointToRay(mouse.position.ReadValue());
            return ray.GetPoint(0.4f);
        }

        void SetVisible(bool visible)
        {
            watchCanvas.gameObject.SetActive(visible);
            cardCanvas.gameObject.SetActive(false);
            if (!visible)
            {
                settingsCanvas.gameObject.SetActive(false);
            }
        }

        void BuildWatch()
        {
            var body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            body.name = "WatchBody";
            body.transform.SetParent(transform, false);
            body.transform.localScale = new Vector3(0.042f, 0.006f, 0.042f);
            Destroy(body.GetComponent<Collider>());
            body.GetComponent<Renderer>().sharedMaterial = XrMaterials.CreateLit(new Color(0.15f, 0.16f, 0.18f));
            watchVisual = body.transform;

            watchCanvas = WorldCanvasFactory.Create("WatchFace", transform, new Vector2(180f, 180f));
            watchCanvas.transform.localPosition = new Vector3(0f, 0.008f, 0f);
            watchCanvas.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var face = new GameObject("FaceButton");
            face.transform.SetParent(watchCanvas.transform, false);
            faceButton = face.AddComponent<WorldButton>();
            faceButton.Build("watch", "12:00", new Vector2(180f, 180f), new Color(0.12f, 0.18f, 0.22f, 0.92f));
        }

        void BuildCard()
        {
            cardCanvas = WorldCanvasFactory.Create("IceCard", transform, new Vector2(140f, 200f));
            var card = new GameObject("CardButton");
            card.transform.SetParent(cardCanvas.transform, false);
            cardButton = card.AddComponent<WorldButton>();
            cardButton.Build("card", "Ice Field", new Vector2(140f, 200f), new Color(0.25f, 0.55f, 0.8f, 0.95f));
            cardCanvas.gameObject.SetActive(false);
        }

        void BuildSettings()
        {
            settingsCanvas = WorldCanvasFactory.Create("SettingsMenu", null, new Vector2(520f, 760f));
            settingButtons = new WorldButton[13];
            for (var i = 0; i < settingButtons.Length; i++)
            {
                var go = new GameObject("Setting" + i);
                go.transform.SetParent(settingsCanvas.transform, false);
                var button = go.AddComponent<WorldButton>();
                button.Build("s" + i, "item", new Vector2(460f, 52f), new Color(0.16f, 0.18f, 0.22f, 0.94f));
                var rect = go.GetComponent<RectTransform>();
                rect.anchoredPosition = new Vector2(0f, 340f - i * 54f);
                settingButtons[i] = button;
            }

            settingButtons[0].Id = "master";
            settingButtons[1].Id = "bgm";
            settingButtons[2].Id = "se";
            settingButtons[3].Id = "power";
            settingButtons[4].Id = "turn";
            settingButtons[5].Id = "lang";
            settingButtons[6].Id = "fx";
            settingButtons[7].Id = "flash";
            settingButtons[8].Id = "watch";
            settingButtons[9].Id = "board";
            settingButtons[10].Id = "menu";
            settingButtons[11].Id = "quit";
            settingButtons[12].Id = "close";
            settingsCanvas.gameObject.SetActive(false);
        }

        static string OnOff(bool value)
        {
            return value ? "ON" : "OFF";
        }
    }
}
