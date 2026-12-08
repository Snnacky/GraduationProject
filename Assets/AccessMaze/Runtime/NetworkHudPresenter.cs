using UnityEngine;
using UnityEngine.UI;

namespace AccessMaze
{
    public sealed class NetworkHudPresenter : MonoBehaviour
    {
        private PrototypeSession session;
        private IsolationArtSet art;
        private Font font;
        private RectTransform panel;
        private Text summary;
        private Text[] statuses;
        private Image[] links;
        private Image[] pulses;
        private int visiblePulseCount;
        private readonly Vector2[] positions = { new Vector2(130, -160), new Vector2(405, -230),
            new Vector2(405, -365), new Vector2(690, -330), new Vector2(130, -365) };

        public void Configure(PrototypeSession owner, IsolationArtSet sprites, Font labelFont)
        {
            session = owner;
            art = sprites;
            font = labelFont;
            panel = Rect("隔离网络拓扑", transform, new Vector2(24, -245), new Vector2(850, 520));
            Image background = panel.gameObject.AddComponent<Image>();
            background.sprite = art.Buttons[4];
            background.type = Image.Type.Sliced;
            background.pixelsPerUnitMultiplier = 4f;
            background.color = new Color(0.7f, 0.8f, 0.88f, 0.97f);
            Image backdrop = Rect("拓扑图底色", panel, new Vector2(14, -14), new Vector2(822, 492)).gameObject.AddComponent<Image>();
            backdrop.color = new Color(0.025f, 0.04f, 0.065f, 0.96f);
            backdrop.raycastTarget = false;
            Label(panel, "隔离作业 / 实时网络", new Vector2(32, -28), new Vector2(750, 36), 25);
            summary = Label(panel, "", new Vector2(32, -72), new Vector2(780, 50), 18);
            links = new Image[session.Network.Connections.Length];
            for (int i = 0; i < links.Length; i++)
            {
                var definition = session.Network.Connections[i];
                Vector2 from = positions[definition.From];
                Vector2 to = positions[definition.To];
                RectTransform rect = Rect("网络连线 " + i, panel, (from + to) * 0.5f, new Vector2(Vector2.Distance(from, to), 4));
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(to.y - from.y, to.x - from.x) * Mathf.Rad2Deg);
                links[i] = rect.gameObject.AddComponent<Image>();
                links[i].raycastTarget = false;
            }
            statuses = new Text[positions.Length];
            int[] iconIndices = { 4, 5, 0, 1, 6 };
            for (int i = 0; i < positions.Length; i++)
            {
                int index = i;
                RectTransform iconRect = Rect("节点 " + session.Network.Nodes[i].Id, panel, positions[i], new Vector2(62, 62));
                iconRect.pivot = new Vector2(0.5f, 0.5f);
                Image icon = iconRect.gameObject.AddComponent<Image>();
                icon.sprite = art.DeviceIcons[iconIndices[i]];
                icon.preserveAspect = true;
                Button button = iconRect.gameObject.AddComponent<Button>();
                button.onClick.AddListener(() => SelectNode(index));
                statuses[i] = Label(panel, "", positions[i] + new Vector2(-100, -38), new Vector2(200, 65), 16);
                statuses[i].alignment = TextAnchor.UpperCenter;
            }
            pulses = new Image[128];
            for (int i = 0; i < pulses.Length; i++)
            {
                var rect = Rect("网络事件 " + i, panel, Vector2.zero, new Vector2(25, 25));
                rect.pivot = new Vector2(0.5f, 0.5f);
                pulses[i] = rect.gameObject.AddComponent<Image>();
                pulses[i].raycastTarget = false;
                pulses[i].preserveAspect = true;
                pulses[i].enabled = false;
            }
            Label(panel, "青色：连接有效    灰色：中继断开    红色：警报传播\n中继只能近身按 E 切换；暂停时所有传播停止。",
                new Vector2(32, -465), new Vector2(790, 48), 16);
            session.Network.Changed += Refresh;
            session.Changed += Refresh;
            session.Pause.Changed += OnPause;
            OnPause(session.Pause.IsPaused);
            Refresh();
        }

        private void SelectNode(int index)
        {
            AuthorizableDevice device = session.Network.Nodes[index].Device;
            if (device != null) session.Hud.SelectDevice(device);
        }

        private void OnPause(bool paused) => panel.gameObject.SetActive(paused && !session.Completed);

        private void Refresh()
        {
            if (session == null) return;
            IsolationNetwork network = session.Network;
            summary.text = (network.IsIsolated ? "监控区已隔离 · 本地监视仍在运行" : "监控区已联网 · 警报可上传中央")
                + "\n本地报警 " + session.SecurityCamera.AlarmCount + "    中央警报 " + network.CentralAlarmCount;
            for (int i = 0; i < links.Length; i++)
                links[i].color = network.Topology.IsLinkEnabled(i) ? new Color(0.15f, 0.85f, 0.9f) : new Color(0.43f, 0.45f, 0.5f);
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

        private void Update()
        {
            if (panel == null || !panel.gameObject.activeSelf) return;
            int count = Mathf.Min(pulses.Length, session.Network.Alarms.ActiveHopCount);
            for (int i = 0; i < count; i++)
            {
                if (i >= visiblePulseCount) pulses[i].enabled = true;
                AlarmHop hop = session.Network.Alarms.GetActiveHop(i);
                pulses[i].rectTransform.anchoredPosition = Vector2.Lerp(positions[hop.From], positions[hop.To], hop.Progress);
                pulses[i].sprite = art.Pulse[Mathf.Min(3, (int)(hop.Progress * 4f))];
            }
            for (int i = count; i < visiblePulseCount; i++) pulses[i].enabled = false;
            visiblePulseCount = count;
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
            text.color = new Color(0.86f, 0.94f, 0.97f);
            text.raycastTarget = false;
            text.supportRichText = false;
            return text;
        }

        private void OnDestroy()
        {
            if (session == null) return;
            if (session.Network != null) session.Network.Changed -= Refresh;
            session.Changed -= Refresh;
            if (session.Pause != null) session.Pause.Changed -= OnPause;
        }
    }
}
