using UnityEngine;

namespace AccessMaze
{
    [CreateAssetMenu(menuName = "权限迷城/交互提示参数", fileName = "InteractionPromptSettings")]
    public sealed class InteractionPromptSettings : ScriptableObject
    {
        [Header("定位与尺寸")]
        public Vector3 WorldOffset = new Vector3(0f, 0.9f, 0f);
        public Vector2 ScreenOffset = new Vector2(24f, 8f);
        public Vector2 Size = new Vector2(238f, 52f);
        [Min(1f)] public float KeySize = 36f;
        [Min(0f)] public float EdgePadding = 12f;
        [Min(1)] public int FontSize = 19;
        [Header("按压动画")]
        [Min(0.1f)] public float FramesPerSecond = 8f;
        [Min(0f)] public float PressDepth = 3f;
        [Header("长按进度条")]
        [Min(1f)] public float ProgressBarHeight = 5f;
        public Color ProgressBackground = new Color(0.09f, 0.23f, 0.29f);
        [Header("配色")]
        public Color Background = new Color(0.035f, 0.065f, 0.09f, 0.96f);
        public Color Accent = new Color(0.22f, 0.85f, 0.91f);
        public Color KeyBackground = new Color(0.09f, 0.23f, 0.29f);
        public Color TextColor = new Color(0.83f, 0.91f, 0.94f);
    }
}
