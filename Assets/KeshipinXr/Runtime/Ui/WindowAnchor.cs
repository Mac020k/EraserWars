using UnityEngine;

namespace KeshipinXr
{
    public sealed class WindowAnchor
    {
        public bool Pinned { get; private set; }

        public void Follow()
        {
            Pinned = false;
        }

        public void Pin()
        {
            Pinned = true;
        }

        public void Tick(Transform window, Transform head, float distance)
        {
            if (Pinned || window == null || head == null)
            {
                return;
            }

            var pose = WorldCanvasFactory.InFrontOf(head, distance);
            window.SetPositionAndRotation(pose.position, pose.rotation);
        }
    }
}
