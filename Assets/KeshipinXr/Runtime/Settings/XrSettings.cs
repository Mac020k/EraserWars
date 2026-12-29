using UnityEngine;

namespace KeshipinXr
{
    public sealed class XrSettings
    {
        const string Prefix = "KeshipinXr.";

        public float MasterVolume = 1f;
        public float BgmVolume = 0.7f;
        public float SeVolume = 1f;
        public float UiVolume = 1f;
        public float ShotStrength = 1f;
        public float TurnSeconds = 20f;
        public bool Japanese = true;
        public bool ReduceEffects;
        public bool ReduceFlash;
        public bool WatchOnLeft = true;
        public float TextScale = 1f;
        public ViewMode View = ViewMode.Passthrough;

        public static XrSettings Load()
        {
            var view = (ViewMode)PlayerPrefs.GetInt(Prefix + "View", 0);
            switch (view)
            {
                case ViewMode.Passthrough:
                case ViewMode.DeskTexture:
                case ViewMode.FullVr:
                    break;
                default:
                    view = ViewMode.Passthrough;
                    break;
            }

            return new XrSettings
            {
                MasterVolume = PlayerPrefs.GetFloat(Prefix + "Master", 1f),
                BgmVolume = PlayerPrefs.GetFloat(Prefix + "Bgm", 0.7f),
                SeVolume = PlayerPrefs.GetFloat(Prefix + "Se", 1f),
                UiVolume = PlayerPrefs.GetFloat(Prefix + "Ui", 1f),
                ShotStrength = PlayerPrefs.GetFloat(Prefix + "Shot", 1f),
                TurnSeconds = PlayerPrefs.GetFloat(Prefix + "Turn", 20f),
                Japanese = PlayerPrefs.GetInt(Prefix + "Ja", 1) == 1,
                ReduceEffects = PlayerPrefs.GetInt(Prefix + "ReduceFx", 0) == 1,
                ReduceFlash = PlayerPrefs.GetInt(Prefix + "ReduceFlash", 0) == 1,
                WatchOnLeft = PlayerPrefs.GetInt(Prefix + "WatchLeft", 1) == 1,
                TextScale = Mathf.Clamp(PlayerPrefs.GetFloat(Prefix + "Text", 1f), 0.8f, 1.35f),
                View = view
            };
        }

        public void Save()
        {
            PlayerPrefs.SetFloat(Prefix + "Master", MasterVolume);
            PlayerPrefs.SetFloat(Prefix + "Bgm", BgmVolume);
            PlayerPrefs.SetFloat(Prefix + "Se", SeVolume);
            PlayerPrefs.SetFloat(Prefix + "Ui", UiVolume);
            PlayerPrefs.SetFloat(Prefix + "Shot", ShotStrength);
            PlayerPrefs.SetFloat(Prefix + "Turn", TurnSeconds);
            PlayerPrefs.SetInt(Prefix + "Ja", Japanese ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "ReduceFx", ReduceEffects ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "ReduceFlash", ReduceFlash ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "WatchLeft", WatchOnLeft ? 1 : 0);
            PlayerPrefs.SetFloat(Prefix + "Text", TextScale);
            PlayerPrefs.SetInt(Prefix + "View", (int)View);
            PlayerPrefs.Save();
        }

        public string T(string ja, string en)
        {
            return Japanese ? ja : en;
        }

        public string Seconds(float left)
        {
            return Mathf.CeilToInt(Mathf.Max(0f, left)) + T(" 秒", " s");
        }
    }
}
