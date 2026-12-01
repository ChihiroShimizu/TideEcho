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
