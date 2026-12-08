using UnityEngine;

namespace AccessMaze
{
    public static class UiV2Palette
    {
        public static readonly Color PanelBase = new Color32(11, 19, 28, 255);
        public static readonly Color PanelSecondary = new Color32(16, 27, 39, 255);
        public static readonly Color PanelSubCard = new Color32(18, 32, 46, 255);
        public static readonly Color ModalAlertBase = new Color32(25, 11, 14, 255);
        public static readonly Color SteelBorder = new Color32(84, 110, 125, 255);
        public static readonly Color InnerLine = new Color32(43, 61, 74, 255);
        public static readonly Color Ink = new Color32(216, 236, 245, 255);
        public static readonly Color Muted = new Color32(136, 163, 179, 255);
        public static readonly Color Cyan = new Color32(38, 230, 242, 255);
        public static readonly Color AuthorizedBlue = new Color32(43, 140, 255, 255);
        public static readonly Color ReleasingAmber = new Color32(245, 184, 46, 255);
        public static readonly Color OfflineGray = new Color32(90, 102, 115, 255);
        public static readonly Color AlertRed = new Color32(255, 77, 79, 255);
    }

    [CreateAssetMenu(menuName = "权限迷城/UI V2 皮肤资产", fileName = "UiSkinV2")]
    public sealed class UiSkinSet : ScriptableObject
    {
        [Header("面板与弹窗 (ui_panels)")]
        public Sprite PanelHudBar;
        public Sprite PanelEventBar;
        public Sprite PanelTacticalMain;
        public Sprite PanelHeaderDivider;
        public Sprite PanelRelayPreview;
        public Sprite PanelModalSuccess;
        public Sprite PanelModalAlert;
        public Sprite PanelSubCard;

        [Header("按钮 6 态 (ui_buttons)")]
        public Sprite ButtonNormal;
        public Sprite ButtonHover;
        public Sprite ButtonPressed;
        public Sprite ButtonDisabled;
        public Sprite ButtonPrimaryCyan;
        public Sprite ButtonDangerRed;

        [Header("HUD 令牌与进度条 (ui_hud)")]
        public Sprite TokenEmpty;
        public Sprite TokenOccupied;
        public Sprite TokenReleasing;
        public Sprite ProgressTrack;
        public Sprite ProgressFillCyan;
        public Sprite ProgressFillAmber;
        public Sprite ProgressFillRed;

        [Header("近身 E 键交互提示 (ui_prompt)")]
        public Sprite PromptCapsule;
        public Sprite PromptKeyIdle;
        public Sprite PromptKeyPressed;
        public Sprite PromptHoldTrack;
        public Sprite PromptHoldFill;

        [Header("拓扑节点 6 态底座 (ui_nodes)")]
        public Sprite NodeAvailable;
        public Sprite NodeAuthorized;
        public Sprite NodeReleasing;
        public Sprite NodeOffline;
        public Sprite NodeReadOnly;
        public Sprite NodeAlert;

        [Header("平铺微纹理 (ui_patterns)")]
        public Sprite PatternScanlines;
        public Sprite PatternTopoGrid;

        public Sprite[] AllSprites()
        {
            return new[]
            {
                PanelHudBar, PanelEventBar, PanelTacticalMain, PanelHeaderDivider,
                PanelRelayPreview, PanelModalSuccess, PanelModalAlert, PanelSubCard,
                ButtonNormal, ButtonHover, ButtonPressed, ButtonDisabled, ButtonPrimaryCyan, ButtonDangerRed,
                TokenEmpty, TokenOccupied, TokenReleasing, ProgressTrack,
                ProgressFillCyan, ProgressFillAmber, ProgressFillRed,
                PromptCapsule, PromptKeyIdle, PromptKeyPressed, PromptHoldTrack, PromptHoldFill,
                NodeAvailable, NodeAuthorized, NodeReleasing, NodeOffline, NodeReadOnly, NodeAlert,
                PatternScanlines, PatternTopoGrid
            };
        }
    }
}
