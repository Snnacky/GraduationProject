using UnityEngine;

namespace AccessMaze
{
    [CreateAssetMenu(menuName = "权限迷城/安保机器人参数", fileName = "GuardSettings")]
    public sealed class GuardSettings : ScriptableObject
    {
        [Min(0.1f)] public float PatrolSpeed = 1.6f;
        [Min(0.1f)] public float ChaseSpeed = 3.4f;
        [Min(0.1f)] public float ViewDistance = 4f;
        [Range(1f, 360f)] public float ViewAngle = 100f;
        [Min(0.01f)] public float ConfirmDuration = 0.3f;
        [Min(0.01f)] public float CaptureDuration = 0.25f;
        [Min(0.1f)] public float CaptureDistance = 0.65f;
        [Min(0.1f)] public float SearchDuration = 6f;
        [Min(0.01f)] public float SenseInterval = 0.05f;
        [Min(0.01f)] public float RepathInterval = 0.3f;
        [Min(0.05f)] public float Radius = 0.22f;
        [Min(0.1f)] public float CellSize = 0.5f;
        public Rect Bounds = new Rect(-11.5f, -6.5f, 23f, 13f);
        public LayerMask ObstacleMask = (1 << 9) | 1;
    }
}
