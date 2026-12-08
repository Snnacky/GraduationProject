using UnityEngine;

namespace AccessMaze
{
    [CreateAssetMenu(menuName = "权限迷城/玩家镜头参数", fileName = "PlayerCameraSettings")]
    public sealed class PlayerCameraSettings : ScriptableObject
    {
        [Header("取景与跟随")]
        [Tooltip("可见区域的半高；数值越小，角色看起来越大。")]
        [Min(0.1f)] public float OrthographicSize = 4.5f;
        [Tooltip("相对当前二维平面的倾斜角，不改变玩家移动坐标。")]
        [Range(0f, 60f)] public float Tilt = 45f;
        [Min(1f)] public float Distance = 10f;
        [Min(0f)] public float SmoothTime = 0.12f;

        [Header("关卡边界")]
        public bool ClampToLevel = true;
        public Rect LevelBounds = new Rect(-12f, -7f, 24f, 14f);
    }
}
