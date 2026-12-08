using UnityEngine;

namespace AccessMaze
{
    /// <summary>
    /// 2D 平面与 2:1 等距地面投影之间的线性换算工具。
    /// 由于 (x, y) -> (x, y * scaleY) 是仿射线性变换，地面直线与世界空间直线严格一一对应。
    /// </summary>
    public static class VisionConeMath
    {
        public const float MinScaleY = 0.1f;
        public const float MaxScaleY = 1f;

        public static float ClampScaleY(float yScale) => Mathf.Clamp(yScale, MinScaleY, MaxScaleY);

        public static Vector2 ToGroundSpace(Vector2 worldOffset, float yScale)
        {
            return new Vector2(worldOffset.x, worldOffset.y / ClampScaleY(yScale));
        }

        public static Vector2 ToWorldSpace(Vector2 groundOffset, float yScale)
        {
            return new Vector2(groundOffset.x, groundOffset.y * ClampScaleY(yScale));
        }

        public static Vector2 NormalizeGroundFacing(Vector2 facing, float yScale, bool facingIsGroundSpace)
        {
            if (facing.sqrMagnitude <= 1e-8f) return Vector2.right;
            Vector2 ground = facingIsGroundSpace ? facing : ToGroundSpace(facing, yScale);
            return ground.sqrMagnitude > 1e-8f ? ground.normalized : Vector2.right;
        }

        public static Vector2 RotateGroundVector(Vector2 groundDirection, float angleDegrees)
        {
            float rad = angleDegrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad);
            float sin = Mathf.Sin(rad);
            return new Vector2(
                groundDirection.x * cos - groundDirection.y * sin,
                groundDirection.x * sin + groundDirection.y * cos);
        }

        public static void GetWorldRay(
            float groundAngleRad,
            float groundRange,
            float yScale,
            out Vector2 worldDirection,
            out float worldMaxDistance)
        {
            float clampedScale = ClampScaleY(yScale);
            float clampedRange = Mathf.Max(0.001f, groundRange);
            Vector2 worldMaxOffset = new Vector2(
                Mathf.Cos(groundAngleRad) * clampedRange,
                Mathf.Sin(groundAngleRad) * clampedRange * clampedScale);
            worldMaxDistance = worldMaxOffset.magnitude;
            worldDirection = worldMaxDistance > 1e-6f ? worldMaxOffset / worldMaxDistance : Vector2.right;
        }

        public static bool IsInSector(
            Vector2 worldOffset,
            Vector2 normalizedGroundFacing,
            float viewDistance,
            float viewAngleDegrees,
            float yScale)
        {
            if (viewDistance <= 0f) return false;
            Vector2 groundOffset = ToGroundSpace(worldOffset, yScale);
            float distSq = groundOffset.sqrMagnitude;
            if (distSq < 1e-8f || distSq > viewDistance * viewDistance) return false;
            if (viewAngleDegrees >= 359.99f) return true;

            float dist = Mathf.Sqrt(distSq);
            float cosHalf = Mathf.Cos(Mathf.Clamp(viewAngleDegrees, 1f, 360f) * 0.5f * Mathf.Deg2Rad);
            return Vector2.Dot(groundOffset / dist, normalizedGroundFacing) >= cosHalf - 1e-5f;
        }
    }
}
