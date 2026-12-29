using UnityEngine;

namespace KeshipinXr
{
    public sealed class KeshipinXrBootstrap : MonoBehaviour
    {
        void Awake()
        {
            if (FindAnyObjectByType<KeshipinXrApp>() == null)
            {
                var app = gameObject.AddComponent<KeshipinXrApp>();
                app.Boot();
            }
        }
    }
}
