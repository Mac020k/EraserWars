using UnityEngine;

namespace KeshipinXr
{
    public static class XrVisuals
    {
        public const string Eraser = "Eraser";
        public const string Book = "Book";
        public const string PencilCase = "PencilCase";
        public const string Ruler = "Ruler";
        public const string Cup = "Cup";
        public const string IcePatch = "IcePatch";
        public const string BoardFrame = "BoardFrame";
        public const string CpuArrow = "CpuArrow";
        public const string WatchBody = "WatchBody";
        public const string IceCard = "IceCard";
        public const string Starburst = "Starburst";

        public static GameObject Instantiate(string modelName, Transform parent)
        {
            var prefab = Resources.Load<GameObject>("KeshipinXr/Models/" + modelName);
            if (prefab == null)
            {
                return null;
            }

            var instance = Object.Instantiate(prefab, parent, false);
            instance.name = modelName;
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;
            StripColliders(instance);
            return instance;
        }

        public static Renderer[] Renderers(GameObject root)
        {
            return root == null ? System.Array.Empty<Renderer>() : root.GetComponentsInChildren<Renderer>(true);
        }

        public static Transform FindChild(GameObject root, string childName)
        {
            if (root == null)
            {
                return null;
            }

            var transforms = root.GetComponentsInChildren<Transform>(true);
            for (var i = 0; i < transforms.Length; i++)
            {
                if (transforms[i].name == childName)
                {
                    return transforms[i];
                }
            }

            return null;
        }

        static void StripColliders(GameObject root)
        {
            var colliders = root.GetComponentsInChildren<Collider>(true);
            for (var i = 0; i < colliders.Length; i++)
            {
                Object.Destroy(colliders[i]);
            }
        }
    }
}
