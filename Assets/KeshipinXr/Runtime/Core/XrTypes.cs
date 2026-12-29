using UnityEngine;

namespace KeshipinXr
{
    public enum ShotKind
    {
        Flick = 0,
        PinchPull = 1
    }

    public enum FlickPoseState
    {
        Idle = 0,
        Armed = 1,
        Charging = 2,
        Released = 3,
        Cooldown = 4,
        TrackingLost = 5
    }

    public enum AppScreen
    {
        MainMenu = 0,
        PrePlay = 1,
        Play = 2,
        Result = 3
    }

    public enum MatchPhase
    {
        PlaceBoard = 0,
        PlaceObstacles = 1,
        PlayerTurn = 2,
        Simulating = 3,
        CpuTurn = 4,
        CardTargeting = 5,
        GameOver = 6
    }

    public enum WatchUiState
    {
        Hidden = 0,
        FaceVisible = 1,
        CardPresented = 2,
        SettingsOpen = 3
    }

    public enum ObstacleKind
    {
        Book = 0,
        PencilCase = 1,
        Ruler = 2,
        Cup = 3
    }

    public enum FeedbackKind
    {
        Grab = 0,
        Pull = 1,
        Charge = 2,
        Release = 3,
        Slide = 4,
        Hit = 5,
        Bounce = 6,
        Fall = 7,
        IceEnter = 8,
        Place = 9,
        UiPress = 10
    }

    public enum FeedbackTier
    {
        Small = 0,
        Medium = 1,
        Large = 2
    }

    public enum ViewMode
    {
        Passthrough = 0,
        DeskTexture = 1,
        FullVr = 2
    }

    public enum HitMaterial
    {
        Eraser = 0,
        Book = 1,
        PencilCase = 2,
        Desk = 3,
        Ice = 4
    }

    public struct ShotCommand
    {
        public Vector3 LocalDirection;
        public float Power01;
        public ShotKind Kind;
        public int EraserIndex;
    }

    public struct DeskObstacle
    {
        public ObstacleKind Kind;
        public Vector3 LocalPosition;
        public float YawDegrees;
    }

    public struct IcePatch
    {
        public Vector3 LocalCenter;
        public Vector2 LocalSize;
        public float RemainingSeconds;
    }

    public struct FeedbackEvent
    {
        public FeedbackKind Kind;
        public FeedbackTier Tier;
        public float Strength01;
        public Vector3 WorldPoint;
        public Vector3 WorldNormal;
        public HitMaterial Material;
        public bool OnIce;
        public Transform Target;
    }

    public static class XrEnums
    {
        public static string Name(AppScreen screen)
        {
            switch (screen)
            {
                case AppScreen.MainMenu:
                    return "MainMenu";
                case AppScreen.PrePlay:
                    return "PrePlay";
                case AppScreen.Play:
                    return "Play";
                case AppScreen.Result:
                    return "Result";
                default:
                    throw new System.ArgumentOutOfRangeException(nameof(screen), screen, null);
            }
        }
    }
}
