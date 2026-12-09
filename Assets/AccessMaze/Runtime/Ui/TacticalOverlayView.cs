using System;
using UnityEngine;
using UnityEngine.UI;

namespace AccessMaze
{
    [Serializable]
    public sealed class TacticalDeviceCardView
    {
        public Button Button;
        public Image Background;
        public Text TitleText;
        public Text StatusText;
        public Text BadgeText;
    }

    public sealed class TacticalOverlayView : MonoBehaviour
    {
        public GameObject RootPanel;
        public Text TitleText;
        public Text GatewayBadgeText;
        public TacticalDeviceCardView CameraCard;
        public TacticalDeviceCardView DoorCard;
        public Text DetailTitleText;
        public Text DetailPrimaryText;
        public Text DetailWarningText;
        public Button GrantButton;
        public Text GrantLabel;
        public Button RevokeButton;
        public Text RevokeLabel;
        public Button ResumeButton;
        public Text ResumeHintText;
        public Button RestartButton;
    }
}
