using System;

namespace AccessMaze
{
    public readonly struct NetworkLink
    {
        public NetworkLink(int from, int to, bool enabled = true)
        {
            From = from;
            To = to;
            Enabled = enabled;
        }

        public int From { get; }
        public int To { get; }
        public bool Enabled { get; }
    }

    public sealed class NetworkTopology
    {
        private readonly NetworkLink[] _links;
        private readonly bool[] _enabled;
        private readonly int[] _offsets;
        private readonly int[] _adjacentLinks;
        private readonly int[] _components;
        private readonly int[] _queue;

        public NetworkTopology(int nodeCount, int gatewayNode, NetworkLink[] links)
        {
            if (nodeCount <= 0)
                throw new ArgumentOutOfRangeException(nameof(nodeCount));
            if (gatewayNode < 0 || gatewayNode >= nodeCount)
                throw new ArgumentOutOfRangeException(nameof(gatewayNode));
            if (links == null)
                throw new ArgumentNullException(nameof(links));

            NodeCount = nodeCount;
            GatewayNode = gatewayNode;
            _links = (NetworkLink[])links.Clone();
            _enabled = new bool[links.Length];
            _offsets = new int[nodeCount + 1];
            _adjacentLinks = new int[checked(links.Length * 2)];
            _components = new int[nodeCount];
            _queue = new int[nodeCount];

            for (var i = 0; i < links.Length; i++)
            {
                var link = links[i];
                if (link.From < 0 || link.From >= nodeCount || link.To < 0 || link.To >= nodeCount)
                    throw new ArgumentException("链路端点超出节点范围。", nameof(links));
                if (link.From == link.To)
                    throw new ArgumentException("链路不允许自环。", nameof(links));
                for (var j = 0; j < i; j++)
                {
                    var previous = links[j];
                    if ((previous.From == link.From && previous.To == link.To) ||
                        (previous.From == link.To && previous.To == link.From))
                        throw new ArgumentException("无向链路不能重复。", nameof(links));
                }

                _enabled[i] = link.Enabled;
                _offsets[link.From + 1]++;
                _offsets[link.To + 1]++;
            }

            for (var i = 1; i < _offsets.Length; i++)
                _offsets[i] += _offsets[i - 1];

            // 初始化时借用队列作为邻接表写游标，运行期继续复用同一缓存。
            Array.Copy(_offsets, _queue, nodeCount);
            for (var i = 0; i < links.Length; i++)
            {
                _adjacentLinks[_queue[links[i].From]++] = i;
                _adjacentLinks[_queue[links[i].To]++] = i;
            }
            RebuildComponents();
        }

        public int NodeCount { get; }
        public int LinkCount => _links.Length;
        public int GatewayNode { get; }
        public event Action Changed;

        public NetworkLink GetLink(int linkIndex)
        {
            ValidateLink(linkIndex);
            return _links[linkIndex];
        }

        public bool IsLinkEnabled(int linkIndex)
        {
            ValidateLink(linkIndex);
            return _enabled[linkIndex];
        }

        public void SetLinkEnabled(int linkIndex, bool enabled)
        {
            ValidateLink(linkIndex);
            if (_enabled[linkIndex] == enabled)
                return;

            _enabled[linkIndex] = enabled;
            RebuildComponents();
            Changed?.Invoke();
        }

        public bool IsReachable(int node)
        {
            ValidateNode(node);
            return _components[node] == _components[GatewayNode];
        }

        public bool AreConnected(int from, int to)
        {
            ValidateNode(from);
            ValidateNode(to);
            return _components[from] == _components[to];
        }

        internal int GetAdjacencyStart(int node) => _offsets[node];
        internal int GetAdjacencyEnd(int node) => _offsets[node + 1];
        internal int GetAdjacentLink(int index) => _adjacentLinks[index];

        private void RebuildComponents()
        {
            for (var i = 0; i < NodeCount; i++)
                _components[i] = -1;

            for (var root = 0; root < NodeCount; root++)
            {
                if (_components[root] >= 0)
                    continue;

                var head = 0;
                var tail = 0;
                _components[root] = root;
                _queue[tail++] = root;
                while (head < tail)
                {
                    var node = _queue[head++];
                    for (var i = _offsets[node]; i < _offsets[node + 1]; i++)
                    {
                        var linkIndex = _adjacentLinks[i];
                        if (!_enabled[linkIndex])
                            continue;
                        var link = _links[linkIndex];
                        var next = link.From == node ? link.To : link.From;
                        if (_components[next] >= 0)
                            continue;
                        _components[next] = root;
                        _queue[tail++] = next;
                    }
                }
            }
        }

        private void ValidateLink(int index)
        {
            if (index < 0 || index >= LinkCount)
                throw new ArgumentOutOfRangeException(nameof(index));
        }

        private void ValidateNode(int node)
        {
            if (node < 0 || node >= NodeCount)
                throw new ArgumentOutOfRangeException(nameof(node));
        }
    }
}
