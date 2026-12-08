using UnityEngine;
using UnityEngine.UI;

namespace AccessMaze
{
    public sealed class HudOverlayView : MonoBehaviour
    {
        [Header("顶部目标与令牌")]
        public Text ObjectiveText;
        public RectTransform TokenPanel;
        public Image[] TokenSlots;
        public Text TokenHeaderText;
        public Text TokenDetailText;

        [Header("左上角实时进度条")]
        public RectTransform DetectionRow;
        public Text DetectionLabelText;
        public Text DetectionPercentText;
        public Image DetectionFill;
        public RectTransform ReadRow;
        public Text ReadLabelText;
        public Text ReadPercentText;
        public Image ReadFill;

        [Header("底部事件提示与键位栏")]
        public RectTransform EventBarPanel;
        public Text PromptText;
        public Text NoticeText;
        public Text ControlsHintText;
    }
}
