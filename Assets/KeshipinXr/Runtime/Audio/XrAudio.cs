using UnityEngine;

namespace KeshipinXr
{
    public sealed class XrAudio : MonoBehaviour
    {
        XrSettings settings;
        AudioSource uiSource;
        AudioSource bgmSource;
        AudioSource slideSource;
        AudioSource[] shotSources;
        int shotIndex;
        float duckUntil;
        AudioClip grab;
        AudioClip pullLoop;
        AudioClip chargeLoop;
        AudioClip release;
        AudioClip slideLoop;
        AudioClip iceSlideLoop;
        AudioClip hitEraser;
        AudioClip hitBook;
        AudioClip hitCase;
        AudioClip fall;
        AudioClip place;
        AudioClip iceCard;
        AudioClip watchTouch;
        AudioClip menuConfirm;
        AudioClip win;
        AudioClip lose;
        AudioClip uiConfirm;
        AudioClip bgmMenu;
        AudioClip bgmMatch;

        public void Bind(XrSettings xrSettings)
        {
            settings = xrSettings;
            uiSource = CreateSource("UiAudio", false);
            bgmSource = CreateSource("BgmAudio", false);
            bgmSource.loop = true;
            slideSource = CreateSource("SlideAudio", true);
            slideSource.loop = true;
            shotSources = new AudioSource[4];
            for (var i = 0; i < shotSources.Length; i++)
            {
                shotSources[i] = CreateSource("ShotAudio" + i, true);
            }

            grab = Load("grab");
            pullLoop = Load("pull_loop");
            chargeLoop = Load("charge_loop");
            release = Load("release");
            slideLoop = Load("slide_loop");
            iceSlideLoop = Load("ice_slide_loop");
            hitEraser = Load("hit_eraser");
            hitBook = Load("hit_book");
            hitCase = Load("hit_case");
            fall = Load("fall");
            place = Load("place");
            iceCard = Load("ice_card");
            watchTouch = Load("watch_touch");
            menuConfirm = Load("menu_confirm");
            win = Load("win");
            lose = Load("lose");
            uiConfirm = Load("ui_confirm");
            bgmMenu = Load("bgm_menu");
            bgmMatch = Load("bgm_match");
        }

        public void ApplyVolumes()
        {
            if (settings == null)
            {
                return;
            }

            AudioListener.volume = settings.MasterVolume;
            bgmSource.volume = settings.BgmVolume * (Time.unscaledTime < duckUntil ? 0.35f : 1f);
            uiSource.volume = settings.UiVolume;
        }

        public void PlayMenuBgm()
        {
            PlayBgm(bgmMenu);
        }

        public void PlayMatchBgm()
        {
            PlayBgm(bgmMatch);
        }

        public void StopBgm()
        {
            bgmSource.Stop();
        }

        public void PlayUi(bool watch)
        {
            PlayOne(uiSource, watch ? watchTouch : uiConfirm, 1f, 0f, Vector3.zero, false);
        }

        public void PlayMenuConfirm()
        {
            PlayOne(uiSource, menuConfirm, 1f, 0f, Vector3.zero, false);
        }

        public void PlayGrab(Vector3 point)
        {
            PlayWorld(grab, 0.55f, point, 1f);
        }

        public void PlayRelease(Vector3 point, float power01)
        {
            PlayWorld(release, 0.45f + power01 * 0.5f, point, 1.08f - power01 * 0.2f);
        }

        public void PlayPlace(Vector3 point)
        {
            PlayWorld(place, 0.6f, point, 1f);
        }

        public void PlayIce(Vector3 point)
        {
            PlayWorld(iceCard, 0.75f, point, 1f);
        }

        public void PlayFall(Vector3 point)
        {
            PlayWorld(fall, 0.9f, point, 0.92f);
            Duck();
        }

        public void PlayWin()
        {
            PlayOne(uiSource, win, 1f, 0f, Vector3.zero, false);
            Duck();
        }

        public void PlayLose()
        {
            PlayOne(uiSource, lose, 1f, 0f, Vector3.zero, false);
            Duck();
        }

        public void PlayHit(HitMaterial material, float strength01, Vector3 point, bool onIce)
        {
            AudioClip clip;
            switch (material)
            {
                case HitMaterial.Book:
                    clip = hitBook;
                    break;
                case HitMaterial.PencilCase:
                    clip = hitCase;
                    break;
                case HitMaterial.Ice:
                    clip = hitEraser;
                    break;
                case HitMaterial.Desk:
                case HitMaterial.Eraser:
                    clip = hitEraser;
                    break;
                default:
                    throw new System.ArgumentOutOfRangeException(nameof(material), material, null);
            }

            var pitch = (onIce ? 1.12f : 1f) * (1.08f - strength01 * 0.18f);
            PlayWorld(clip, 0.4f + strength01 * 0.6f, point, pitch);
            if (strength01 > 0.7f)
            {
                Duck();
            }
        }

        public void SetPull(float amount01, Vector3 point, bool charging)
        {
            var clip = charging ? chargeLoop : pullLoop;
            if (clip == null)
            {
                return;
            }

            slideSource.transform.position = point;
            if (slideSource.clip != clip)
            {
                slideSource.clip = clip;
                slideSource.Play();
            }
            else if (!slideSource.isPlaying)
            {
                slideSource.Play();
            }

            slideSource.volume = settings.SeVolume * (0.15f + amount01 * 0.55f);
            slideSource.pitch = 0.9f + amount01 * 0.35f;
        }

        public void SetSlide(float speed01, Vector3 point, bool onIce)
        {
            var clip = onIce ? iceSlideLoop : slideLoop;
            if (speed01 < 0.08f || clip == null)
            {
                StopLoop();
                return;
            }

            slideSource.transform.position = point;
            if (slideSource.clip != clip)
            {
                slideSource.clip = clip;
                slideSource.Play();
            }
            else if (!slideSource.isPlaying)
            {
                slideSource.Play();
            }

            slideSource.volume = settings.SeVolume * Mathf.Clamp01(speed01) * 0.55f;
            slideSource.pitch = onIce ? 1.18f : 1f;
        }

        public void StopLoop()
        {
            if (slideSource.isPlaying && (slideSource.clip == pullLoop || slideSource.clip == chargeLoop || slideSource.clip == slideLoop || slideSource.clip == iceSlideLoop))
            {
                slideSource.Stop();
            }
        }

        void Duck()
        {
            duckUntil = Time.unscaledTime + 0.45f;
        }

        void PlayBgm(AudioClip clip)
        {
            if (clip == null)
            {
                return;
            }

            if (bgmSource.clip == clip && bgmSource.isPlaying)
            {
                return;
            }

            bgmSource.clip = clip;
            bgmSource.Play();
        }

        void PlayWorld(AudioClip clip, float volume, Vector3 point, float pitch)
        {
            var source = shotSources[shotIndex];
            shotIndex = (shotIndex + 1) % shotSources.Length;
            PlayOne(source, clip, volume * settings.SeVolume, pitch, point, true);
        }

        void PlayOne(AudioSource source, AudioClip clip, float volume, float pitch, Vector3 point, bool spatial)
        {
            if (clip == null || settings == null)
            {
                return;
            }

            source.transform.position = point;
            source.spatialBlend = spatial ? 1f : 0f;
            source.pitch = pitch <= 0f ? 1f : pitch * Random.Range(0.95f, 1.05f);
            source.PlayOneShot(clip, volume);
        }

        AudioSource CreateSource(string name, bool spatial)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = spatial ? 1f : 0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 0.2f;
            source.maxDistance = 4f;
            return source;
        }

        static AudioClip Load(string name)
        {
            return Resources.Load<AudioClip>("KeshipinXr/" + name);
        }

        void Update()
        {
            ApplyVolumes();
        }
    }
}
