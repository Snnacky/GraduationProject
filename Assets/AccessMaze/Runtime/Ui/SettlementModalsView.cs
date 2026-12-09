using UnityEngine;
using UnityEngine.UI;

namespace AccessMaze
{
    public sealed class SettlementModalsView : MonoBehaviour
    {
        [Header("通关结算弹窗")]
        public GameObject CompletedPanel;
        public Text SuccessTitleText;
        public Text SuccessBodyText;
        public Text SuccessStatsText;
        public Button NextLevelButton;
        public Button ReplayButton;

        [Header("行动失败弹窗")]
        public GameObject FailedPanel;
        public Text FailedTitleText;
        public Text FailedBodyText;
        public Text FailedTipTitleText;
        public Text FailedTipBodyText;
        public Button CheckpointButton;
        public Button RetryButton;
    }
}
