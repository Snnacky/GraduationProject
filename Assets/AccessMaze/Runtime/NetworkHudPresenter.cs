using UnityEngine;
using UnityEngine.UI;

namespace AccessMaze
{
    public sealed class NetworkHudPresenter : MonoBehaviour
    {
        public NetworkTopologyView TopologyView;
        public UiSkinSet Skin;

        private PrototypeSession session;
        private IsolationArtSet art;
        private Font font;
        private RectTransform panel;
        private Text summary;
        private Text metaText;
        private Text[] statuses;
        private Image[] links;
        private Image[] pulses;
        private int visiblePulseCount;
        private bool relayPreviewHovered;
        private bool relayPreviewPinned;
        private bool subscribed;

        public static readonly Vector2[] DefaultNodePositions =
        {
            new Vector2(145f, -245f), // 0: 运维网关 G
            new Vector2(450f, -285f), // 1: 网络中继 J
            new Vector2(450f, -475f), // 2: 门禁 D1
            new Vector2(760f, -285f), // 3: 只读摄像头 C1
            new Vector2(145f, -460f)  // 4: 安防控制器 A
        };

        private static readonly int[] DeviceIconIndices = { 4, 5, 0, 1, 6 };

        public void Configure(PrototypeSession owner, IsolationArtSet sprites, Font labelFont)
            => Configure(owner, sprites, labelFont, Skin);

        public void Configure(PrototypeSession owner, IsolationArtSet sprites, Font labelFont, UiSkinSet uiSkin)
        {
            Unsubscribe();
            session = owner;
            art = sprites;
            font = labelFont;
            if (uiSkin != null) Skin = uiSkin;
            if (TopologyView == null) TopologyView = GetComponentInChildren<NetworkTopologyView>(true);

            if (TopologyView != null && TopologyView.RootPanel != null)
                BindPrefabView();
            else
                BuildFallbackView();

            Subscribe();
            OnPause(session.Pause.IsPaused);
            Refresh();
        }

        private void BindPrefabView()
        {
            panel = (RectTransform)TopologyView.RootPanel.transform;
            summary = TopologyView.SummaryText;
            metaText = TopologyView.MetaText;
            links = TopologyView.LinkImages;

            if (font != null)
            {
                foreach (Text text in panel.GetComponentsInChildren<Text>(true))
                    if (text.font == null) text.font = font;
            }

            if (TopologyView.NodeViews != null)
            {
                int count = Mathf.Min(TopologyView.NodeViews.Length, session.Network.Nodes.Length);
                for (int i = 0; i < count; i++)
                {
                    int index = i;
                    TopologyNodeView view = TopologyView.NodeViews[i];
                    if (view.IconImage != null && art != null && i < DeviceIconIndices.Length && DeviceIconIndices[i] < art.DeviceIcons.Length)
                        view.IconImage.sprite = art.DeviceIcons[DeviceIconIndices[i]];
                    if (view.Button != null)
                    {
                        view.Button.onClick.RemoveAllListeners();
                        view.Button.onClick.AddListener(() => OnNodeClicked(index));
                    }
                    if (view.PointerHandler != null)
                    {
                        view.PointerHandler.NodeIndex = index;
                        view.PointerHandler.Entered -= OnNodePointerEntered;
                        view.PointerHandler.Exited -= OnNodePointerExited;
                        view.PointerHandler.Entered += OnNodePointerEntered;
                        view.PointerHandler.Exited += OnNodePointerExited;
                    }
                }
            }

            EnsurePulsePool(TopologyView.PulsesContainer != null ? TopologyView.PulsesContainer : panel);
            if (TopologyView.PulseRateBadge != null) TopologyView.PulseRateBadge.gameObject.SetActive(false);
            if (TopologyView.RelayPreviewCard != null) TopologyView.RelayPreviewCard.SetActive(false);
        }

        private void BuildFallbackView()
        {
            panel = Rect("隔离网络拓扑", transform, new Vector2(24f, -104f), new Vector2(956f, 646f));
            Image background = panel.gameObject.AddComponent<Image>();
            background.sprite = art != null && art.Buttons.Length > 4 ? art.Buttons[4] : null;
            background.type = Image.Type.Sliced;
            background.pixelsPerUnitMultiplier = 4f;
            background.color = new Color(0.7f, 0.8f, 0.88f, 0.97f);
            Image backdrop = Rect("拓扑图底色", panel, new Vector2(14f, -14f), new Vector2(928f, 618f)).gameObject.AddComponent<Image>();
            backdrop.color = new Color(0.025f, 0.04f, 0.065f, 0.96f);
            backdrop.raycastTarget = false;
            Label(panel, "隔离作业 / 实时网络拓扑", new Vector2(32f, -24f), new Vector2(520f, 36f), 25);
            summary = Label(panel, "", new Vector2(32f, -72f), new Vector2(880f, 44f), 18);

            links = new Image[session.Network.Connections.Length];
            for (int i = 0; i < links.Length; i++)
            {
                var definition = session.Network.Connections[i];
                Vector2 from = GetNodePosition(definition.From);
                Vector2 to = GetNodePosition(definition.To);
                RectTransform rect = Rect("网络连线 " + i, panel, (from + to) * 0.5f, new Vector2(Vector2.Distance(from, to), 4f));
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(to.y - from.y, to.x - from.x) * Mathf.Rad2Deg);
                links[i] = rect.gameObject.AddComponent<Image>();
                links[i].raycastTarget = false;
            }

            statuses = new Text[session.Network.Nodes.Length];
            for (int i = 0; i < session.Network.Nodes.Length; i++)
            {
                int index = i;
                Vector2 pos = GetNodePosition(i);
                RectTransform iconRect = Rect("节点 " + session.Network.Nodes[i].Id, panel, pos, new Vector2(68f, 68f));
                iconRect.pivot = new Vector2(0.5f, 0.5f);
                Image icon = iconRect.gameObject.AddComponent<Image>();
                if (art != null && i < DeviceIconIndices.Length && DeviceIconIndices[i] < art.DeviceIcons.Length)
                    icon.sprite = art.DeviceIcons[DeviceIconIndices[i]];
                icon.preserveAspect = true;
                Button button = iconRect.gameObject.AddComponent<Button>();
                button.onClick.AddListener(() => OnNodeClicked(index));
                statuses[i] = Label(panel, "", pos + new Vector2(-100f, -44f), new Vector2(200f, 65f), 16);
                statuses[i].alignment = TextAnchor.UpperCenter;
            }

            EnsurePulsePool(panel);
            Label(panel, "青线：连通    虚/灰线：断开    红脉冲：警报传播（暂停时冻结）",
                new Vector2(32f, -604f), new Vector2(880f, 30f), 15);
        }

        private void EnsurePulsePool(Transform container)
        {
            if (pulses != null && pulses.Length > 0) return;
            pulses = new Image[64];
            for (int i = 0; i < pulses.Length; i++)
            {
                var rect = Rect("网络事件 " + i, container, Vector2.zero, new Vector2(26f, 26f));
                rect.pivot = new Vector2(0.5f, 0.5f);
                pulses[i] = rect.gameObject.AddComponent<Image>();
                pulses[i].raycastTarget = false;
                pulses[i].preserveAspect = true;
                pulses[i].enabled = false;
            }
        }

        private void Subscribe()
        {
            if (subscribed || session == null) return;
            session.Network.Changed += Refresh;
            session.Changed += Refresh;
            session.Pause.Changed += OnPause;
            subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!subscribed || session == null) return;
            if (session.Network != null) session.Network.Changed -= Refresh;
            session.Changed -= Refresh;
            if (session.Pause != null) session.Pause.Changed -= OnPause;
            subscribed = false;
        }

        private void OnNodeClicked(int index)
        {
            if (session == null || session.Network == null || index < 0 || index >= session.Network.Nodes.Length) return;
            if (index == 1)
            {
                relayPreviewPinned = !relayPreviewPinned;
                RefreshRelayPreview();
                return;
            }
            AuthorizableDevice device = session.Network.Nodes[index].Device;
            if (device != null && session.Hud != null) session.Hud.SelectDevice(device);
        }

        private void OnNodePointerEntered(int index)
        {
            if (index != 1) return;
            relayPreviewHovered = true;
            RefreshRelayPreview();
        }

        private void OnNodePointerExited(int index)
        {
            if (index != 1) return;
            relayPreviewHovered = false;
            RefreshRelayPreview();
        }

        private void OnPause(bool paused)
        {
            if (!paused)
            {
                relayPreviewHovered = false;
                relayPreviewPinned = false;
            }
            if (panel != null) panel.gameObject.SetActive(paused && !session.Ended);
            if (paused) Refresh();
        }

        public void Refresh()
        {
            if (session == null || session.Network == null) return;
            IsolationNetwork network = session.Network;
            if (metaText != null)
                metaText.text = $"拓扑节点 {network.Nodes.Length}  |  连接 {network.Connections.Length}  |  世界已暂停";

            if (summary != null)
            {
                string stateLine = network.IsIsolated
                    ? "监控区已隔离 · 本地监视仍在运行，警报无法上传"
                    : "监控区已联网 · 警报可上传中央控制器";
                summary.text = $"{stateLine}（本地报警 {session.SecurityCamera.AlarmCount}   中央警报 {network.CentralAlarmCount}）";
            }

            if (links != null)
            {
                int linkCount = Mathf.Min(links.Length, network.Connections.Length);
                for (int i = 0; i < linkCount; i++)
                {
                    if (links[i] == null) continue;
                    bool enabledLink = network.Topology.IsLinkEnabled(i);
                    links[i].color = enabledLink ? UiV2Palette.Cyan : UiV2Palette.OfflineGray;
                }
            }

            if (TopologyView != null && TopologyView.NodeViews != null)
                RefreshPrefabNodes(network);
            else if (statuses != null)
                RefreshFallbackNodes(network);

            RefreshRelayPreview();
        }

        private void RefreshPrefabNodes(IsolationNetwork network)
        {
            int count = Mathf.Min(TopologyView.NodeViews.Length, network.Nodes.Length);
            for (int i = 0; i < count; i++)
            {
                TopologyNodeView view = TopologyView.NodeViews[i];
                NetworkNodeDefinition node = network.Nodes[i];
                bool reachable = network.Topology.IsReachable(i);

                string state;
                Color stateColor;
                Sprite frameSprite;

                if (i == network.ControllerNodeIndex)
                {
                    bool alert = network.ControllerAlert || network.ControllerReceiving;
                    state = alert ? "中央警戒中" : "警戒接收待命";
                    stateColor = UiV2Palette.AlertRed;
                    frameSprite = Skin != null ? Skin.NodeAlert : null;
                }
                else if (i == 1)
                {
                    state = network.RelayConnected ? "接通 · 近身按 E 切换" : "断开 · 近身按 E 切换";
                    stateColor = network.RelayConnected ? UiV2Palette.ReleasingAmber : UiV2Palette.OfflineGray;
                    frameSprite = Skin != null ? (network.RelayConnected ? Skin.NodeReleasing : Skin.NodeOffline) : null;
                }
                else if (i == network.GatewayNodeIndex)
                {
                    state = session.Authorization.Connected ? "在线 · 根路由" : "待接入 · 根路由";
                    stateColor = session.Authorization.Connected ? UiV2Palette.Cyan : UiV2Palette.Muted;
                    frameSprite = Skin != null ? Skin.NodeAvailable : null;
                }
                else if (!reachable)
                {
                    state = node.ReadOnly ? "离线 · 本地监视" : "网络离线";
                    stateColor = UiV2Palette.OfflineGray;
                    frameSprite = Skin != null ? Skin.NodeOffline : null;
                }
                else if (node.ReadOnly)
                {
                    state = "只读 · 警报可上传";
                    stateColor = UiV2Palette.Muted;
                    frameSprite = Skin != null ? Skin.NodeReadOnly : null;
                }
                else if (node.Device != null && node.Device.AuthorizationState == AuthorizationState.Releasing)
                {
                    state = "释放中 · 令牌占留";
                    stateColor = UiV2Palette.ReleasingAmber;
                    frameSprite = Skin != null ? Skin.NodeReleasing : null;
                }
                else if (node.Device != null && session.Authorization.Owns(node.Device))
                {
                    int channel = FindChannelNumber(node.Device);
                    state = channel > 0 ? $"已授权 · 通道 #{channel}" : "已授权占用";
                    stateColor = UiV2Palette.AuthorizedBlue;
                    frameSprite = Skin != null ? Skin.NodeAuthorized : null;
                }
                else
                {
                    state = "在线 · 可申请授权";
                    stateColor = UiV2Palette.Cyan;
                    frameSprite = Skin != null ? Skin.NodeAvailable : null;
                }

                if (view.FrameImage != null && frameSprite != null) view.FrameImage.sprite = frameSprite;
                if (view.TitleText != null) view.TitleText.text = node.Title;
                if (view.StateText != null)
                {
                    view.StateText.text = state;
                    view.StateText.color = stateColor;
                }
            }
        }

        private void RefreshFallbackNodes(IsolationNetwork network)
        {
            for (int i = 0; i < statuses.Length; i++)
            {
                var node = network.Nodes[i];
                string state = network.Topology.IsReachable(i) ? "在线" : "离线";
                if (node.ReadOnly) state += " · 只读";
                if (i == 1) state = network.RelayConnected ? "接通 · 近身切换" : "断开 · 近身切换";
                if (i == 4 && network.ControllerAlert) state = "中央警戒中";
                statuses[i].text = node.Title + "\n" + state;
            }
        }

        private void RefreshRelayPreview()
        {
            if (TopologyView == null || TopologyView.RelayPreviewCard == null || session == null || session.Network == null) return;
            bool show = relayPreviewHovered || relayPreviewPinned;
            TopologyView.RelayPreviewCard.SetActive(show);
            if (!show) return;

            bool connected = session.Network.RelayConnected;
            if (TopologyView.RelayPreviewTitle != null)
                TopologyView.RelayPreviewTitle.text = connected ? "中继影响预览（断开 J1 后）" : "中继影响预览（接通 J1 后）";

            if (TopologyView.RelayPreviewBody != null)
            {
                TopologyView.RelayPreviewBody.text = connected
                    ? "• 门禁 D1：失联，授权结束并安全关闭\n• 摄像头 C1：本地监视，无法上传警报"
                    : "• 门禁 D1：恢复联网，需重新申请授权\n• 摄像头 C1：恢复警报上传中央通路";
            }

            if (TopologyView.RelayPreviewFooter != null)
                TopologyView.RelayPreviewFooter.text = "需实际走到中继开关旁按 E 确认切换";
        }

        private int FindChannelNumber(IAuthorizableDevice device)
        {
            if (session == null || session.Authorization == null || device == null) return 0;
            for (int i = 0; i < session.Authorization.OccupiedCount; i++)
                if (ReferenceEquals(session.Authorization.GetOwner(i), device)) return i + 1;
            return 0;
        }

        private Vector2 GetNodePosition(int index)
        {
            if (TopologyView != null && TopologyView.NodeViews != null && index >= 0 && index < TopologyView.NodeViews.Length
                && TopologyView.NodeViews[index].Root != null)
                return TopologyView.NodeViews[index].Root.anchoredPosition;
            return index >= 0 && index < DefaultNodePositions.Length ? DefaultNodePositions[index] : Vector2.zero;
        }

        private void Update()
        {
            if (panel == null || !panel.gameObject.activeSelf || session == null || session.Network == null) return;
            int count = Mathf.Min(pulses.Length, session.Network.Alarms.ActiveHopCount);
            for (int i = 0; i < count; i++)
            {
                if (i >= visiblePulseCount) pulses[i].enabled = true;
                AlarmHop hop = session.Network.Alarms.GetActiveHop(i);
                pulses[i].rectTransform.anchoredPosition = Vector2.Lerp(GetNodePosition(hop.From), GetNodePosition(hop.To), hop.Progress);
                if (art != null && art.Pulse != null && art.Pulse.Length > 0)
                    pulses[i].sprite = art.Pulse[Mathf.Min(art.Pulse.Length - 1, (int)(hop.Progress * art.Pulse.Length))];
            }
            for (int i = count; i < visiblePulseCount; i++) pulses[i].enabled = false;
            visiblePulseCount = count;

            if (TopologyView != null && TopologyView.PulseRateBadge != null)
            {
                bool hasHop = count > 0;
                if (TopologyView.PulseRateBadge.gameObject.activeSelf != hasHop)
                    TopologyView.PulseRateBadge.gameObject.SetActive(hasHop);
                if (hasHop)
                {
                    TopologyView.PulseRateBadge.anchoredPosition = pulses[0].rectTransform.anchoredPosition + new Vector2(0f, 26f);
                    if (TopologyView.PulseRateText != null)
                        TopologyView.PulseRateText.text = $"警报脉冲 {session.Network.Settings.HopDuration:0.##}s/跳";
                }
            }
        }

        private static RectTransform Rect(string title, Transform parent, Vector2 position, Vector2 size)
        {
            var rect = new GameObject(title, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private Text Label(Transform parent, string value, Vector2 position, Vector2 size, int fontSize)
        {
            var text = Rect("说明", parent, position, size).gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = fontSize;
            text.text = value;
            text.color = UiV2Palette.Ink;
            text.raycastTarget = false;
            text.supportRichText = false;
            return text;
        }

        private void OnDestroy()
        {
            Unsubscribe();
            if (TopologyView != null && TopologyView.NodeViews != null)
            {
                for (int i = 0; i < TopologyView.NodeViews.Length; i++)
                {
                    var handler = TopologyView.NodeViews[i].PointerHandler;
                    if (handler == null) continue;
                    handler.Entered -= OnNodePointerEntered;
                    handler.Exited -= OnNodePointerExited;
                }
            }
        }
    }
}
