using System.Collections.Generic;
using UnityEngine;

namespace AccessMaze
{
    public struct VisionQueryConfig
    {
        public Vector2 Origin;
        public Vector2 GroundFacing;
        public float ViewDistance;
        public float ViewAngle;
        public float IsometricYScale;
        public LayerMask OcclusionMask;
        public int BaseRayCount;
        public int EdgeResolveIterations;
        public float EdgeDistanceThreshold;
    }

    public struct VisionRaySample
    {
        public float GroundAngle;
        public Vector2 WorldOffset;
        public float WorldDistance;
        public float NormalizedRadius;
        public bool Hit;
        public Collider2D Collider;
    }

    /// <summary>
    /// 零 GC 2D/2.5D 实时可见多边形与视线遮挡求解器。
    /// 视觉网格与发现玩家判定共用同一套射线与遮挡规则，确保“躲进阴影即不被发现”。
    /// </summary>
    public sealed class VisionConeSolver
    {
        private const int DefaultHitBufferSize = 32;
        private readonly RaycastHit2D[] hitBuffer;

        public VisionConeSolver(int hitBufferSize = DefaultHitBufferSize)
        {
            hitBuffer = new RaycastHit2D[Mathf.Max(8, hitBufferSize)];
        }

        public void Solve(
            in VisionQueryConfig config,
            Collider2D[] ignoredColliders,
            List<VisionRaySample> outputSamples)
        {
            outputSamples.Clear();
            if (config.ViewDistance <= 0.001f || config.ViewAngle <= 0.01f) return;

            int steps = Mathf.Clamp(config.BaseRayCount, 8, 360);
            float clampedAngle = Mathf.Clamp(config.ViewAngle, 1f, 360f);
            float halfAngleRad = clampedAngle * 0.5f * Mathf.Deg2Rad;
            Vector2 facing = config.GroundFacing.sqrMagnitude > 1e-8f ? config.GroundFacing.normalized : Vector2.right;
            float centerRad = Mathf.Atan2(facing.y, facing.x);
            float startRad = centerRad - halfAngleRad;
            float angleStep = (halfAngleRad * 2f) / steps;
            int resolveIterations = Mathf.Clamp(config.EdgeResolveIterations, 0, 10);
            float edgeThreshold = Mathf.Max(0.01f, config.EdgeDistanceThreshold);

            ContactFilter2D filter = BuildFilter(config.OcclusionMask);

            VisionRaySample previous = default;
            for (int i = 0; i <= steps; i++)
            {
                float angle = startRad + angleStep * i;
                VisionRaySample current = CastSample(in config, angle, filter, ignoredColliders);

                if (i > 0 && resolveIterations > 0 && IsEdgeTransition(in previous, in current, edgeThreshold))
                {
                    ResolveEdge(
                        in config,
                        previous,
                        current,
                        filter,
                        ignoredColliders,
                        resolveIterations,
                        edgeThreshold,
                        out VisionRaySample edgeMin,
                        out VisionRaySample edgeMax);

                    if (edgeMin.GroundAngle > previous.GroundAngle + 1e-5f
                        && edgeMin.GroundAngle < current.GroundAngle - 1e-5f)
                    {
                        outputSamples.Add(edgeMin);
                    }

                    if (edgeMax.GroundAngle > edgeMin.GroundAngle + 1e-5f
                        && edgeMax.GroundAngle < current.GroundAngle - 1e-5f)
                    {
                        outputSamples.Add(edgeMax);
                    }
                }

                outputSamples.Add(current);
                previous = current;
            }
        }

        /// <summary>
        /// 判断某个世界坐标点是否在监控照射范围内且未被任何障碍物遮挡。
        /// 当 targetColliders 不为空且 requireTargetOverlap 为 false 时，首个命中为目标碰撞体即判定可见；
        /// 当 requireTargetOverlap 为 true 时，只有目标点本身位于该目标碰撞体内才判定可见（目标背后阴影仍为不可见）。
        /// </summary>
        public bool CanSeePoint(
            in VisionQueryConfig config,
            Vector2 targetPoint,
            Collider2D[] ignoredColliders,
            Collider2D[] targetColliders = null,
            bool requireTargetOverlap = true)
        {
            Vector2 facing = config.GroundFacing.sqrMagnitude > 1e-8f ? config.GroundFacing.normalized : Vector2.right;
            Vector2 offset = targetPoint - config.Origin;
            if (!VisionConeMath.IsInSector(offset, facing, config.ViewDistance, config.ViewAngle, config.IsometricYScale))
                return false;

            float worldDistance = offset.magnitude;
            if (worldDistance <= 0.0001f) return true;

            ContactFilter2D filter = BuildFilter(config.OcclusionMask);
            int count = Physics2D.Raycast(config.Origin, offset / worldDistance, filter, hitBuffer, worldDistance);
            for (int i = 0; i < count; i++)
            {
                Collider2D col = hitBuffer[i].collider;
                if (col == null || IsInArray(col, ignoredColliders)) continue;

                if (IsInArray(col, targetColliders))
                {
                    // 射线先打到目标自身：若是在检测该目标本身或点位于目标碰撞体内，则可见；
                    // 否则说明 targetPoint 在目标背后的阴影里，被目标自身挡住了。
                    if (!requireTargetOverlap || col.OverlapPoint(targetPoint)) return true;
                    return false;
                }

                return false;
            }

            return true;
        }

        public bool CanSeeTarget(
            in VisionQueryConfig config,
            Transform target,
            Collider2D[] ignoredColliders,
            Collider2D[] targetColliders)
        {
            if (target == null) return false;
            Vector2 probePoint = GetTargetProbePoint(target, targetColliders);
            return CanSeePoint(in config, probePoint, ignoredColliders, targetColliders, requireTargetOverlap: false);
        }

        public static Vector2 GetTargetProbePoint(Transform target, Collider2D[] targetColliders)
        {
            if (targetColliders != null)
            {
                for (int i = 0; i < targetColliders.Length; i++)
                {
                    Collider2D col = targetColliders[i];
                    if (col != null && col.enabled && !col.isTrigger && col.gameObject.activeInHierarchy)
                        return col.bounds.center;
                }
            }

            return target != null ? (Vector2)target.position : Vector2.zero;
        }

        private VisionRaySample CastSample(
            in VisionQueryConfig config,
            float groundAngleRad,
            ContactFilter2D filter,
            Collider2D[] ignoredColliders)
        {
            VisionConeMath.GetWorldRay(
                groundAngleRad,
                config.ViewDistance,
                config.IsometricYScale,
                out Vector2 worldDir,
                out float worldMaxDistance);

            float hitDistance = worldMaxDistance;
            bool didHit = false;
            Collider2D hitCollider = null;

            int count = Physics2D.Raycast(config.Origin, worldDir, filter, hitBuffer, worldMaxDistance);
            for (int i = 0; i < count; i++)
            {
                Collider2D col = hitBuffer[i].collider;
                if (col == null || IsInArray(col, ignoredColliders)) continue;
                hitDistance = hitBuffer[i].distance;
                hitCollider = col;
                didHit = true;
                break;
            }

            return new VisionRaySample
            {
                GroundAngle = groundAngleRad,
                WorldOffset = worldDir * hitDistance,
                WorldDistance = hitDistance,
                NormalizedRadius = worldMaxDistance > 1e-6f ? Mathf.Clamp01(hitDistance / worldMaxDistance) : 0f,
                Hit = didHit,
                Collider = hitCollider
            };
        }

        private void ResolveEdge(
            in VisionQueryConfig config,
            VisionRaySample minRay,
            VisionRaySample maxRay,
            ContactFilter2D filter,
            Collider2D[] ignoredColliders,
            int iterations,
            float edgeThreshold,
            out VisionRaySample edgeMin,
            out VisionRaySample edgeMax)
        {
            edgeMin = minRay;
            edgeMax = maxRay;
            for (int i = 0; i < iterations; i++)
            {
                float midAngle = (edgeMin.GroundAngle + edgeMax.GroundAngle) * 0.5f;
                VisionRaySample midRay = CastSample(in config, midAngle, filter, ignoredColliders);
                if (!IsEdgeTransition(in edgeMin, in midRay, edgeThreshold))
                    edgeMin = midRay;
                else
                    edgeMax = midRay;
            }
        }

        private static bool IsEdgeTransition(in VisionRaySample a, in VisionRaySample b, float distanceThreshold)
        {
            if (a.Hit != b.Hit) return true;
            if (a.Collider != b.Collider) return true;
            return Mathf.Abs(a.WorldDistance - b.WorldDistance) > distanceThreshold;
        }

        private static ContactFilter2D BuildFilter(LayerMask occlusionMask)
        {
            return new ContactFilter2D
            {
                useLayerMask = true,
                layerMask = occlusionMask,
                useTriggers = false
            };
        }

        private static bool IsInArray(Collider2D candidate, Collider2D[] array)
        {
            if (candidate == null || array == null) return false;
            for (int i = 0; i < array.Length; i++)
                if (array[i] == candidate) return true;
            return false;
        }
    }
}
