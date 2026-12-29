using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

namespace KeshipinXr
{
    public sealed class FeedbackDirector : MonoBehaviour
    {
        readonly Dictionary<FeedbackTier, HitProfile> profiles = new Dictionary<FeedbackTier, HitProfile>();
        readonly List<ParticleSystem> sparks = new List<ParticleSystem>();
        ObjectPool<GameObject> diskPool;
        ObjectPool<ParticleSystem> sparkPool;
        XrAudio audio;
        XrSettings settings;
        float lastFlashAt = -10f;

        public bool DisableFlash;
        public bool DisableParticles;
        public bool DisableHitstop;
        public bool DisableAudio;

        public void Bind(XrAudio xrAudio, XrSettings xrSettings)
        {
            audio = xrAudio;
            settings = xrSettings;
            profiles[FeedbackTier.Small] = HitProfile.Create(FeedbackTier.Small);
            profiles[FeedbackTier.Medium] = HitProfile.Create(FeedbackTier.Medium);
            profiles[FeedbackTier.Large] = HitProfile.Create(FeedbackTier.Large);
            diskPool = new ObjectPool<GameObject>(CreateDisk, go => go.SetActive(true), go => go.SetActive(false), Destroy, false, 8, 24);
            sparkPool = new ObjectPool<ParticleSystem>(CreateSparks, ps => ps.gameObject.SetActive(true), ps => ps.gameObject.SetActive(false), ps => Destroy(ps.gameObject), false, 8, 24);
        }

        public static FeedbackTier TierFor(FeedbackKind kind, float strength01)
        {
            switch (kind)
            {
                case FeedbackKind.Grab:
                case FeedbackKind.Pull:
                case FeedbackKind.Charge:
                case FeedbackKind.Slide:
                case FeedbackKind.UiPress:
                case FeedbackKind.Place:
                    return FeedbackTier.Small;
                case FeedbackKind.IceEnter:
                case FeedbackKind.Bounce:
                case FeedbackKind.Hit:
                    return strength01 > 0.72f ? FeedbackTier.Large : FeedbackTier.Medium;
                case FeedbackKind.Release:
                    return strength01 > 0.7f ? FeedbackTier.Large : FeedbackTier.Medium;
                case FeedbackKind.Fall:
                    return FeedbackTier.Large;
                default:
                    throw new System.ArgumentOutOfRangeException(nameof(kind), kind, null);
            }
        }

        public void Play(FeedbackEvent evt)
        {
            var profile = profiles[evt.Tier];
            if (!DisableAudio && audio != null)
            {
                PlayAudio(evt);
            }

            if (settings != null && settings.ReduceEffects && evt.Tier == FeedbackTier.Small)
            {
                return;
            }

            if (!DisableFlash && evt.Target != null && Time.unscaledTime - lastFlashAt > 0.05f)
            {
                var eraser = evt.Target.GetComponent<XrEraser>();
                if (eraser != null)
                {
                    eraser.Flash(profile.FlashStrength, settings != null && settings.ReduceFlash, evt.OnIce ? new Color(0.7f, 0.9f, 1f) : Color.white);
                    lastFlashAt = Time.unscaledTime;
                }
            }

            if (!DisableParticles && (settings == null || !settings.ReduceEffects) && evt.Tier != FeedbackTier.Small)
            {
                SpawnDisk(evt, profile);
                SpawnSparks(evt, profile);
            }

            if (!DisableHitstop && profile.HitstopSeconds > 0f && evt.Target != null)
            {
                var eraser = evt.Target.GetComponent<XrEraser>();
                eraser?.BeginHitstop(profile.HitstopSeconds);
                eraser?.Squash(evt.WorldNormal, profile.Squash);
            }
        }

        void PlayAudio(FeedbackEvent evt)
        {
            switch (evt.Kind)
            {
                case FeedbackKind.Grab:
                    audio.PlayGrab(evt.WorldPoint);
                    break;
                case FeedbackKind.Pull:
                case FeedbackKind.Charge:
                case FeedbackKind.Slide:
                    break;
                case FeedbackKind.Release:
                    audio.PlayRelease(evt.WorldPoint, evt.Strength01);
                    break;
                case FeedbackKind.Hit:
                case FeedbackKind.Bounce:
                    audio.PlayHit(evt.Material, evt.Strength01, evt.WorldPoint, evt.OnIce);
                    break;
                case FeedbackKind.Fall:
                    audio.PlayFall(evt.WorldPoint);
                    break;
                case FeedbackKind.IceEnter:
                    audio.PlayIce(evt.WorldPoint);
                    break;
                case FeedbackKind.Place:
                    audio.PlayPlace(evt.WorldPoint);
                    break;
                case FeedbackKind.UiPress:
                    audio.PlayUi(true);
                    break;
                default:
                    throw new System.ArgumentOutOfRangeException(nameof(evt.Kind), evt.Kind, null);
            }
        }

        void SpawnDisk(FeedbackEvent evt, HitProfile profile)
        {
            var disk = diskPool.Get();
            disk.transform.position = evt.WorldPoint + evt.WorldNormal * 0.002f;
            disk.transform.rotation = Quaternion.LookRotation(evt.WorldNormal.sqrMagnitude > 0.01f ? evt.WorldNormal : Vector3.up);
            disk.transform.localScale = Vector3.one * (evt.Tier == FeedbackTier.Large ? 0.035f : 0.022f);
            var renderer = disk.GetComponent<Renderer>();
            renderer.sharedMaterial = XrMaterials.CreateUnlit(evt.OnIce ? new Color(0.7f, 0.9f, 1f) : new Color(1f, 0.92f, 0.55f));
            StartCoroutine(ReleaseDisk(disk, profile.ContactDiskSeconds));
        }

        System.Collections.IEnumerator ReleaseDisk(GameObject disk, float seconds)
        {
            var end = Time.unscaledTime + seconds;
            while (Time.unscaledTime < end)
            {
                yield return null;
            }

            diskPool.Release(disk);
        }

        void SpawnSparks(FeedbackEvent evt, HitProfile profile)
        {
            var sparksPs = sparkPool.Get();
            sparksPs.transform.position = evt.WorldPoint;
            var main = sparksPs.main;
            main.startColor = evt.OnIce ? new Color(0.7f, 0.9f, 1f) : new Color(1f, 0.85f, 0.4f);
            sparksPs.Emit(profile.ParticleCount);
            StartCoroutine(ReleaseSparks(sparksPs));
        }

        System.Collections.IEnumerator ReleaseSparks(ParticleSystem system)
        {
            yield return new WaitForSecondsRealtime(0.45f);
            sparkPool.Release(system);
        }

        GameObject CreateDisk()
        {
            var disk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disk.name = "ContactDisk";
            disk.transform.SetParent(transform, false);
            disk.transform.localScale = new Vector3(0.02f, 0.001f, 0.02f);
            Destroy(disk.GetComponent<Collider>());
            disk.SetActive(false);
            return disk;
        }

        ParticleSystem CreateSparks()
        {
            var go = new GameObject("HitSparks");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = 0.28f;
            main.startSpeed = 0.35f;
            main.startSize = 0.006f;
            main.maxParticles = 32;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.004f;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.sharedMaterial = XrMaterials.CreateUnlit(Color.white);
            go.SetActive(false);
            sparks.Add(ps);
            return ps;
        }
    }
}
