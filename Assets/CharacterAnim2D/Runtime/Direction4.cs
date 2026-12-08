using UnityEngine;

namespace CharacterAnim2D
{
    /// <summary>俯视角四方向。行走、朝向和动画目录名（down / left / right / up）都用它。</summary>
    public enum Direction4
    {
        Down,
        Left,
        Right,
        Up
    }

    public static class Direction4Util
    {
        /// <summary>按向量的主轴取方向；向量太短时返回 fallback。</summary>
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

        /// <summary>方向的小写名，与动画目录名一致。</summary>
        public static string ToKey(Direction4 direction)
        {
            switch (direction)
            {
                case Direction4.Left: return "left";
                case Direction4.Right: return "right";
                case Direction4.Up: return "up";
                default: return "down";
            }
        }

        /// <summary>解析 "down/left/right/up"（也接受 front/back、south/west/east/north）。名字里包含方向词也算。</summary>
        public static bool TryParse(string value, out Direction4 direction)
        {
            direction = Direction4.Down;
            if (string.IsNullOrEmpty(value)) return false;
            string v = value.Trim().ToLowerInvariant();
            if (v == "back" || v == "north" || v.Contains("up")) { direction = Direction4.Up; return true; }
            if (v == "front" || v == "south" || v.Contains("down")) { direction = Direction4.Down; return true; }
            if (v == "west" || v.Contains("left")) { direction = Direction4.Left; return true; }
            if (v == "east" || v.Contains("right")) { direction = Direction4.Right; return true; }
            return false;
        }
    }
}
