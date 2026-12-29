using System;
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
        SettingsOpen = 3,
        HowToOpen = 4,
        BoardOpen = 5
    }

    /// <summary>The window that opens when a press on the watch face ends.</summary>
    public enum WatchSlideTarget
    {
        Settings = 0,
        HowTo = 1,
        Board = 2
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

    /// <summary>What the board status window shows.</summary>
    public readonly struct WatchBoardGlance
    {
        public readonly bool BoardPlaced;
        public readonly int Obstacles;
        public readonly int IcePatches;

        /// <summary>Seconds left on each ice patch, in the same order as IceFieldController.Patches.</summary>
        public readonly float[] IceRemaining;

        /// <summary>Seconds left on each bounce pad.</summary>
        public readonly float[] BounceRemaining;

        public readonly int BouncePads;

        /// <summary>One line of card effects during a match, or empty.</summary>
        public readonly string Effects;

        /// <summary>Null outside a match.</summary>
        public readonly WatchTurnGlance? Turn;

        public WatchBoardGlance(bool boardPlaced, int obstacles, float[] iceRemaining, WatchTurnGlance? turn)
            : this(boardPlaced, obstacles, iceRemaining, Array.Empty<float>(), "", turn)
        {
        }

        public WatchBoardGlance(bool boardPlaced, int obstacles, float[] iceRemaining, float[] bounceRemaining, string effects, WatchTurnGlance? turn)
        {
            BoardPlaced = boardPlaced;
            Obstacles = obstacles;
            IceRemaining = iceRemaining ?? Array.Empty<float>();
            IcePatches = IceRemaining.Length;
            BounceRemaining = bounceRemaining ?? Array.Empty<float>();
            BouncePads = BounceRemaining.Length;
            Effects = effects ?? "";
            Turn = turn;
        }
    }

    public readonly struct WatchTurnGlance
    {
        public readonly int Side;

        /// <summary>Null while the erasers are still moving, when no clock runs.</summary>
        public readonly float? SecondsLeft;

        public WatchTurnGlance(int side, float? secondsLeft)
        {
            Side = side;
            SecondsLeft = secondsLeft;
        }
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
