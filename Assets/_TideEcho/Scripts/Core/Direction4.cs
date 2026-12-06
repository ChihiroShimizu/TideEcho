using UnityEngine;

namespace TideEcho
{
    public enum Direction4
    {
        Down,
        Left,
        Right,
        Up
    }

    public static class Direction4Util
    {
        public static Direction4 FromVector(Vector2 input, Direction4 fallback)
        {
            if (input.sqrMagnitude < 0.001f) return fallback;
            if (Mathf.Abs(input.x) > Mathf.Abs(input.y))
                return input.x >= 0 ? Direction4.Right : Direction4.Left;
            return input.y >= 0 ? Direction4.Up : Direction4.Down;
        }

        public static Vector2 ToVector(Direction4 direction)
        {
            switch (direction)
            {
                case Direction4.Left: return Vector2.left;
                case Direction4.Right: return Vector2.right;
                case Direction4.Up: return Vector2.up;
                default: return Vector2.down;
            }
        }

        /// <summary>朝向对应的 Z 旋转角（以 +X 为 0°）。</summary>
        public static float ToAngle(Direction4 direction)
        {
            switch (direction)
            {
                case Direction4.Left: return 180f;
                case Direction4.Up: return 90f;
                case Direction4.Down: return 270f;
                default: return 0f;
            }
        }

        public static string ToKey(Direction4 direction)
        {
            switch (direction)
            {
                case Direction4.Down: return "down";
                case Direction4.Left: return "left";
                case Direction4.Right: return "right";
                case Direction4.Up: return "up";
                default: return "down";
            }
        }
    }
}
