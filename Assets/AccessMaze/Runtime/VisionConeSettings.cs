using UnityEngine;

namespace AccessMaze
{
    [CreateAssetMenu(menuName = "权限迷城/监控范围配置")]
    public sealed class VisionConeSettings : ScriptableObject
    {
        [Header("范围与等距投影")]
        [Min(0.1f), Tooltip("等距地面投影前的监控距离。")]
        public float ViewDistance = 4.6f;

        [Range(1f, 360f)] public float ViewAngle = 70f;
        [Range(0.1f, 1f), Tooltip("等距地面 Y 轴压缩比例：普通 2D 为 1.0，2:1 等距为 0.5。")]
        public float GroundScaleY = 0.5f;

        [Tooltip("地面射线起点相对当前锚点的世界坐标微调。")]
        public Vector2 OriginOffset = Vector2.zero;

        [Header("镜头投射光束")]
        [Tooltip("从独立镜头锚点向地面可见边界投射光束，不改变地面检测起点；项目监控默认开启，可按需显式关闭。")]
        public bool EnableBeam = true;
        [Range(0f, 1f), Tooltip("镜头光束透明度，独立于地面填充透明度。")]
        public float BeamOpacity = 0.08f;

        [Header("实时遮挡与边缘精度")]
        [Tooltip("遮挡监控视线的物理层掩码（默认涵盖所有非 Trigger 实体碰撞体，含障碍物与玩家）。")]
        public LayerMask OcclusionMask = ~0;

        [Range(16, 240), Tooltip("基础均匀射线数量，越高越不易漏掉细小物体。")]
        public int BaseRayCount = 96;

        [Range(0, 10), Tooltip("障碍物轮廓边缘二分精化次数，消除阴影边缘抖动与锯齿。")]
        public int EdgeResolveIterations = 6;

        [Min(0.01f), Tooltip("同碰撞体相邻射线深度跳变阈值，用于捕捉内墙拐角与门洞。")]
        public float EdgeDistanceThreshold = 0.08f;

        [Header("动态扫视（可选）")]
        public bool EnableSweep;
        [Range(0f, 180f)] public float SweepAngle = 35f;
        [Min(0f)] public float SweepSpeed = 24f;

        [Header("警戒与视觉外观")]
        [Min(0.05f)] public float DetectionDuration = 1.2f;
        [Min(0.02f), Tooltip("仅用于编辑模式下的预览刷新节流，游玩中每帧实时更新。")]
        public float RefreshInterval = 0.05f;
        [Min(0.001f)] public float OutlineWidth = 0.016f;
        public Color FillColor = new Color(1f, 0.57f, 0.16f, 0.24f);
        public Color AlertFillColor = new Color(1f, 0.20f, 0.16f, 0.34f);
        public Color OutlineColor = new Color(1f, 0.68f, 0.24f, 0.72f);
        public Color AlertOutlineColor = new Color(1f, 0.28f, 0.22f, 0.9f);
    }
}
