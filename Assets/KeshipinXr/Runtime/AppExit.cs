using UnityEngine;

namespace KeshipinXr
{
    public static class AppExit
    {
        /// <summary>The one way out of the app: the OS home screen on Android, and quitting elsewhere.</summary>
        public static void GoHome()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var intentClass = new AndroidJavaClass("android.content.Intent"))
            using (var intent = new AndroidJavaObject("android.content.Intent"))
            {
                intent.Call<AndroidJavaObject>("setAction", intentClass.GetStatic<string>("ACTION_MAIN"));
                intent.Call<AndroidJavaObject>("addCategory", intentClass.GetStatic<string>("CATEGORY_HOME"));
                intent.Call<AndroidJavaObject>("addFlags", intentClass.GetStatic<int>("FLAG_ACTIVITY_NEW_TASK"));
                activity.Call("startActivity", intent);
            }
#else
            Application.Quit();
#endif
        }
    }
}
