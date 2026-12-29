using System.Collections.Generic;
using UnityEngine;
#if UNITY_ANDROID
using UnityEngine.Android;
#endif

namespace KeshipinXr
{
    public static class XrAndroidPermissions
    {
        public const string HandTracking = "android.permission.HAND_TRACKING";
        public const string SceneUnderstandingCoarse = "android.permission.SCENE_UNDERSTANDING_COARSE";

        public static void RequestIfNeeded()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            var missing = new List<string>();
            if (!Permission.HasUserAuthorizedPermission(HandTracking))
            {
                missing.Add(HandTracking);
            }

            if (!Permission.HasUserAuthorizedPermission(SceneUnderstandingCoarse))
            {
                missing.Add(SceneUnderstandingCoarse);
            }

            if (missing.Count > 0)
            {
                Permission.RequestUserPermissions(missing.ToArray());
            }
#endif
        }

        public static bool HasScenePermission()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            return Permission.HasUserAuthorizedPermission(SceneUnderstandingCoarse);
#else
            return true;
#endif
        }
    }
}
