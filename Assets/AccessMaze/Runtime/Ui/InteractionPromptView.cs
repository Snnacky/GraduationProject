using UnityEngine;
using UnityEngine.UI;

namespace AccessMaze
{
    public sealed class InteractionPromptView : MonoBehaviour
    {
        public RectTransform RootPanel;
        public Image CapsuleImage;
        public RectTransform KeyCapRect;
        public Image KeyCapImage;
        public Text KeyLabel;
        public Text ActionText;
        public RectTransform ProgressTrack;
        public RectTransform ProgressFill;
        public Image ProgressFillImage;
    }
}
