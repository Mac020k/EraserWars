using System;
using UnityEngine;

namespace KeshipinXr
{
    public sealed class ViewStage : MonoBehaviour
    {
        public Transform Desk => desk.transform;
        public Transform Classroom => classroom.transform;
        public Transform Legs => legs.transform;

        GameObject desk;
        GameObject legs;
        GameObject classroom;
        Camera viewCamera;
        ClassroomLook look;

        public void Bind(Camera camera)
        {
            viewCamera = camera;
            look = new ClassroomLook();
            desk = RoundedDesk.CreateTop(transform, look.Desk);
            legs = RoundedDesk.CreateLegs(transform, look);
            classroom = ClassroomRoom.Build(transform, look);
            Apply(ViewMode.Passthrough, false);
        }

        public void Follow(BoardFrame board, ViewMode mode)
        {
            Apply(mode, board != null && board.Locked);
            if (board == null)
            {
                return;
            }

            if (board.Locked)
            {
                desk.transform.SetPositionAndRotation(board.ToWorld(new Vector3(0f, -RoundedDesk.Thickness * 0.5f, 0f)), board.Rotation);
                legs.transform.SetPositionAndRotation(board.Origin, board.Rotation);
                classroom.transform.SetPositionAndRotation(board.ToWorld(new Vector3(0f, -RoundedDesk.TopAboveFloor, 0f)), board.Rotation);
            }
            else
            {
                classroom.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            }
        }

        public void Apply(ViewMode mode, bool boardLocked)
        {
            desk.SetActive(mode != ViewMode.Passthrough && boardLocked);
            legs.SetActive(mode == ViewMode.FullVr && boardLocked);
            classroom.SetActive(mode == ViewMode.FullVr);
            if (viewCamera == null)
            {
                return;
            }

            viewCamera.clearFlags = CameraClearFlags.SolidColor;
            switch (mode)
            {
                case ViewMode.Passthrough:
                case ViewMode.DeskTexture:
                    viewCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);
                    break;
                case ViewMode.FullVr:
                    viewCamera.backgroundColor = new Color(0.55f, 0.70f, 0.88f, 1f);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(mode), mode, null);
            }
        }
    }
}
