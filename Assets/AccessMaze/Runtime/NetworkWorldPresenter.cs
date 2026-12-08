using System;
using UnityEngine;

namespace AccessMaze
{
    public sealed class NetworkWorldPresenter : MonoBehaviour
    {
        private const int PulseCapacity = 128;
        public IsolationNetwork Network;
        public IsolationArtSet Art;
        public Material Material;
        public NetworkCableRoute[] Routes = Array.Empty<NetworkCableRoute>();
        private LineRenderer[] lines;
        private SpriteRenderer[] pulses;
        private SpriteRenderer[][] conduits;
        private NetworkCablePath[] paths;
        private int visiblePulseCount;

        private void Start()
        {
            lines = new LineRenderer[Network.Topology.LinkCount];
            conduits = new SpriteRenderer[lines.Length][];
            paths = new NetworkCablePath[lines.Length];
            for (int i = 0; i < lines.Length; i++)
            {
                NetworkLink link = Network.Topology.GetLink(i);
                NetworkCableRoute route = FindRoute(link);
                NetworkCablePath path = new NetworkCablePath(Network.Nodes[link.From].Anchor.position,
                    Network.Nodes[link.To].Anchor.position, route.WallPoints, route.From != link.From);
                paths[i] = path;
                var line = new GameObject("网络连接 " + i).AddComponent<LineRenderer>();
                line.transform.SetParent(transform, false);
                line.sharedMaterial = Material;
                line.useWorldSpace = true;
                line.positionCount = path.PointCount;
                for (int point = 0; point < path.PointCount; point++) line.SetPosition(point, path.GetPoint(point));
                line.numCornerVertices = 4;
                line.numCapVertices = 4;
                line.startWidth = line.endWidth = 0.04f;
                line.sortingOrder = -5;
                lines[i] = line;
                conduits[i] = new SpriteRenderer[path.PointCount - 1];
                for (int segment = 0; segment < conduits[i].Length; segment++)
                {
                    Vector3 from = path.GetPoint(segment);
                    Vector3 to = path.GetPoint(segment + 1);
                    Vector3 direction = to - from;
                    SpriteRenderer conduit = new GameObject("设施导线 " + i + " 段 " + segment).AddComponent<SpriteRenderer>();
                    conduit.transform.SetParent(transform, false);
                    conduit.sprite = Art.Conduits[0];
                    conduit.sharedMaterial = Material;
                    conduit.drawMode = SpriteDrawMode.Tiled;
                    conduit.sortingOrder = -7;
                    conduit.transform.position = (from + to) * 0.5f;
                    conduit.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
                    float spriteHeight = conduit.sprite.bounds.size.y;
                    conduit.transform.localScale = new Vector3(1, 0.17f / spriteHeight, 1);
                    conduit.size = new Vector2(direction.magnitude, spriteHeight);
                    conduit.enabled = direction.sqrMagnitude > Mathf.Epsilon;
                    conduits[i][segment] = conduit;
                }
            }
            pulses = new SpriteRenderer[PulseCapacity];
            for (int i = 0; i < pulses.Length; i++)
            {
                var pulse = new GameObject("警报脉冲 " + i).AddComponent<SpriteRenderer>();
                pulse.transform.SetParent(transform, false);
                pulse.sharedMaterial = Material;
                pulse.sortingOrder = 24;
                pulse.enabled = false;
                pulses[i] = pulse;
            }
            Network.Changed += RefreshLines;
            Network.Session.Pause.Changed += OnPause;
            RefreshLines();
        }

        private void OnPause(bool paused) => RefreshLines();

        private NetworkCableRoute FindRoute(NetworkLink link)
        {
            for (int i = 0; i < Routes.Length; i++)
            {
                NetworkCableRoute route = Routes[i];
                if (route != null && ((route.From == link.From && route.To == link.To)
                    || (route.From == link.To && route.To == link.From))) return route;
            }
            throw new InvalidOperationException("网络链路缺少沿墙路径，请接入隔离关沿墙布线配置。");
        }

        public Vector3 GetLinkPosition(int from, int to, float progress)
        {
            for (int i = 0; i < paths.Length; i++)
            {
                NetworkLink link = Network.Topology.GetLink(i);
                if (link.From == from && link.To == to) return paths[i].Sample(progress);
                if (link.From == to && link.To == from) return paths[i].Sample(1f - progress);
            }
            throw new ArgumentException("警报传播的节点之间没有物理导线。");
        }

        private void RefreshLines()
        {
            if (lines == null) return;
            for (int i = 0; i < lines.Length; i++)
            {
                bool enabled = Network.Topology.IsLinkEnabled(i);
                Color color = enabled ? new Color(0.12f, 0.75f, 0.85f, Network.Session.Pause.IsPaused ? 0.8f : 0.18f)
                    : new Color(0.5f, 0.53f, 0.58f, 0.28f);
                lines[i].startColor = lines[i].endColor = color;
                Color conduitColor = enabled ? new Color(0.75f, 0.85f, 0.9f, 0.4f) : new Color(0.45f, 0.48f, 0.5f, 0.25f);
                for (int segment = 0; segment < conduits[i].Length; segment++) conduits[i][segment].color = conduitColor;
            }
        }

        private void LateUpdate()
        {
            if (pulses == null) return;
            int count = Mathf.Min(pulses.Length, Network.Alarms.ActiveHopCount);
            for (int i = 0; i < count; i++)
            {
                SpriteRenderer pulse = pulses[i];
                if (i >= visiblePulseCount) pulse.enabled = true;
                AlarmHop hop = Network.Alarms.GetActiveHop(i);
                pulse.transform.position = GetLinkPosition(hop.From, hop.To, hop.Progress);
                pulse.sprite = Art.Pulse[Mathf.Min(3, (int)(hop.Progress * 4f))];
                Vector2 size = pulse.sprite.bounds.size;
                pulse.transform.localScale = Vector3.one * (0.45f / Mathf.Max(size.x, size.y));
            }
            for (int i = count; i < visiblePulseCount; i++) pulses[i].enabled = false;
            visiblePulseCount = count;
        }

        private void OnDestroy()
        {
            if (Network == null) return;
            Network.Changed -= RefreshLines;
            if (Network.Session != null && Network.Session.Pause != null) Network.Session.Pause.Changed -= OnPause;
        }
    }
}
