using UnityEngine;

namespace KeshipinXr
{
    [CreateAssetMenu(menuName = "KeshipinXr/Hit Profile", fileName = "HitProfile")]
    public sealed class HitProfile : ScriptableObject
    {
        public FeedbackTier Tier = FeedbackTier.Medium;
        public float FlashSeconds = 0.08f;
        public float FlashStrength = 0.7f;
        public int ParticleCount = 12;
        public float HitstopSeconds = 0.06f;
        public float Volume = 0.7f;
        public float PitchJitter = 0.08f;
        public float Squash = 0.22f;
        public float ContactDiskSeconds = 0.16f;

        public static HitProfile Create(FeedbackTier tier)
        {
            var profile = CreateInstance<HitProfile>();
            profile.Tier = tier;
            switch (tier)
            {
                case FeedbackTier.Small:
                    profile.FlashSeconds = 0.04f;
                    profile.FlashStrength = 0.25f;
                    profile.ParticleCount = 3;
                    profile.HitstopSeconds = 0f;
                    profile.Volume = 0.35f;
                    profile.Squash = 0.08f;
                    profile.ContactDiskSeconds = 0.08f;
                    break;
                case FeedbackTier.Medium:
                    profile.FlashSeconds = 0.08f;
                    profile.FlashStrength = 0.7f;
                    profile.ParticleCount = 12;
                    profile.HitstopSeconds = 0.06f;
                    profile.Volume = 0.7f;
                    profile.Squash = 0.22f;
                    profile.ContactDiskSeconds = 0.16f;
                    break;
                case FeedbackTier.Large:
                    profile.FlashSeconds = 0.1f;
                    profile.FlashStrength = 1f;
                    profile.ParticleCount = 22;
                    profile.HitstopSeconds = 0.13f;
                    profile.Volume = 1f;
                    profile.Squash = 0.32f;
                    profile.ContactDiskSeconds = 0.2f;
                    break;
                default:
                    throw new System.ArgumentOutOfRangeException(nameof(tier), tier, null);
            }

            return profile;
        }
    }
}
