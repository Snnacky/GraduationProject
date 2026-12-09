using System;
using UnityEngine;
using UnityEngine.UI;

namespace AccessMaze
{
    [Serializable]
    public sealed class TopologyNodeView
    {
        public RectTransform Root;
        public Button Button;
        public Image FrameImage;
        public Image IconImage;
        public Text TitleText;
        public Text StateText;
        public TopologyNodePointerHandler PointerHandler;
    }

    public sealed class NetworkTopologyView : MonoBehaviour
    {
        public GameObject RootPanel;
        public Text TitleText;
        public Text MetaText;
        public Text SummaryText;
        public RectTransform LinksContainer;
        public RectTransform NodesContainer;
        public RectTransform PulsesContainer;
        public Image[] LinkImages;
        public TopologyNodeView[] NodeViews;
        public RectTransform PulseRateBadge;
        public Text PulseRateText;
        public GameObject RelayPreviewCard;
        public Text RelayPreviewTitle;
        public Text RelayPreviewBody;
        public Text RelayPreviewFooter;
        public Text LegendText;
    }
}
