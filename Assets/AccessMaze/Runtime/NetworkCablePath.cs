using System;
using UnityEngine;

namespace AccessMaze
{
    [Serializable]
    public sealed class NetworkCableRoute
    {
        public int From;
        public int To;
        [Tooltip("从起点到终点依次填写墙边拐点，使用世界坐标；设备端点自动补齐。")]
        public Vector3[] WallPoints = Array.Empty<Vector3>();
    }

    public sealed class NetworkCablePath
    {
        private readonly Vector3[] points;
        private readonly float[] distances;

        public NetworkCablePath(Vector3 from, Vector3 to, Vector3[] wallPoints, bool reverse = false)
        {
            if (wallPoints == null || wallPoints.Length == 0)
                throw new ArgumentException("电线必须配置墙边拐点。", nameof(wallPoints));
            points = new Vector3[wallPoints.Length + 2];
            distances = new float[points.Length];
            points[0] = from;
            points[points.Length - 1] = to;
            for (int i = 0; i < wallPoints.Length; i++)
                points[i + 1] = wallPoints[reverse ? wallPoints.Length - 1 - i : i];
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 point = points[i];
                if (float.IsNaN(point.x) || float.IsInfinity(point.x)
                    || float.IsNaN(point.y) || float.IsInfinity(point.y)
                    || float.IsNaN(point.z) || float.IsInfinity(point.z))
                    throw new ArgumentException("电线路径坐标必须为有限数值。", nameof(wallPoints));
                if (i > 0) distances[i] = distances[i - 1] + Vector3.Distance(points[i - 1], point);
            }
        }

        public int PointCount => points.Length;
        public Vector3 GetPoint(int index) => points[index];

        public Vector3 Sample(float progress)
        {
            float distance = Mathf.Clamp01(progress) * distances[distances.Length - 1];
            for (int i = 1; i < points.Length; i++)
            {
                float length = distances[i] - distances[i - 1];
                if (length <= Mathf.Epsilon || distance > distances[i]) continue;
                return Vector3.LerpUnclamped(points[i - 1], points[i], (distance - distances[i - 1]) / length);
            }
            return points[points.Length - 1];
        }
    }
}
