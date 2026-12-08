using System;

namespace AccessMaze
{
    public readonly struct AlarmHop
    {
        public AlarmHop(long eventId, int from, int to, float progress)
        {
            EventId = eventId;
            From = from;
            To = to;
            Progress = progress;
        }

        public long EventId { get; }
        public int From { get; }
        public int To { get; }
        public float Progress { get; }
    }

    public sealed class AlarmPropagationService : IDisposable
    {
        private struct HopState
        {
            public bool Active;
            public int From;
            public int To;
            public double StartedAt;
        }

        private sealed class EventState
        {
            public long Id;
            public double ExpiresAt;
            public bool[] Received;
            public HopState[] Hops;
            public int ActiveCount;
            public bool Expired;
            public EventState Next;
        }

        private readonly NetworkTopology _topology;
        private readonly int _controllerNode;
        private readonly double _hopDuration;
        private readonly double _eventLifetime;
        private readonly double _timeTolerance;
        private EventState _head;
        private EventState _tail;
        private long _lastEventId;
        private double _time;
        private int _activeHopCount;
        private int _operationDepth;
        private bool _ticking;
        private bool _disposed;

        public AlarmPropagationService(NetworkTopology topology, int controllerNode,
            float hopDuration = 0.75f, float eventLifetime = 6f)
        {
            _topology = topology ?? throw new ArgumentNullException(nameof(topology));
            if (controllerNode < 0 || controllerNode >= topology.NodeCount)
                throw new ArgumentOutOfRangeException(nameof(controllerNode));
            if (!IsFinite(hopDuration) || hopDuration <= 0f)
                throw new ArgumentOutOfRangeException(nameof(hopDuration));
            if (!IsFinite(eventLifetime) || eventLifetime <= 0f)
                throw new ArgumentOutOfRangeException(nameof(eventLifetime));

            _controllerNode = controllerNode;
            _hopDuration = hopDuration;
            _eventLifetime = eventLifetime;
            // 容差随最短时间尺度变化，吸收浮点拆帧误差而不吞掉极短跳转。
            _timeTolerance = Math.Min(_hopDuration, _eventLifetime) * 0.000001d;
            _topology.Changed += OnTopologyChanged;
        }

        public int ActiveHopCount => _activeHopCount;
        public event Action<long, int, int> HopStarted;
        public event Action<long, int, int> HopCancelled;
        public event Action<long> Delivered;

        public long Raise(int sourceNode)
        {
            ThrowIfDisposed();
            if (sourceNode < 0 || sourceNode >= _topology.NodeCount)
                throw new ArgumentOutOfRangeException(nameof(sourceNode));

            var id = checked(_lastEventId + 1);
            var state = new EventState
            {
                Id = id,
                ExpiresAt = _time + _eventLifetime,
                Received = new bool[_topology.NodeCount],
                Hops = new HopState[_topology.LinkCount]
            };
            _lastEventId = id;
            _operationDepth++;
            try
            {
                if (_tail == null)
                    _head = state;
                else
                    _tail.Next = state;
                _tail = state;
                Receive(state, sourceNode);
            }
            finally
            {
                EndOperation();
            }
            return id;
        }

        public void Tick(float deltaTime)
        {
            ThrowIfDisposed();
            if (!IsFinite(deltaTime) || deltaTime < 0f)
                throw new ArgumentOutOfRangeException(nameof(deltaTime));
            if (_ticking)
                throw new InvalidOperationException("报警时间推进不能重入。");

            _ticking = true;
            _operationDepth++;
            var targetTime = _time + deltaTime;
            try
            {
                // 在全局事件时间线上逐个推进，回调新建的报警也从准确时刻起算。
                while (!_disposed && FindNextTransition(targetTime, out var state,
                           out var linkIndex, out var transitionTime))
                {
                    _time = Math.Max(_time, transitionTime);
                    if (linkIndex < 0)
                        Expire(state);
                    else
                        CompleteHop(state, linkIndex);
                }
                if (!_disposed)
                    _time = Math.Max(_time, targetTime);
            }
            finally
            {
                _ticking = false;
                EndOperation();
            }
        }

        public AlarmHop GetActiveHop(int activeIndex)
        {
            if (activeIndex < 0 || activeIndex >= _activeHopCount)
                throw new ArgumentOutOfRangeException(nameof(activeIndex));

            for (var state = _head; state != null; state = state.Next)
            {
                for (var i = 0; i < state.Hops.Length; i++)
                {
                    var hop = state.Hops[i];
                    if (!hop.Active)
                        continue;
                    if (activeIndex-- != 0)
                        continue;
                    var progress = (float)((_time - hop.StartedAt) / _hopDuration);
                    progress = Math.Max(0f, Math.Min(1f, progress));
                    return new AlarmHop(state.Id, hop.From, hop.To, progress);
                }
            }
            throw new InvalidOperationException("在途报警计数与状态不一致。");
        }

        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;
            _topology.Changed -= OnTopologyChanged;
            _head = null;
            _tail = null;
            _activeHopCount = 0;
            HopStarted = null;
            HopCancelled = null;
            Delivered = null;
        }

        private bool FindNextTransition(double targetTime, out EventState selected,
            out int linkIndex, out double transitionTime)
        {
            selected = null;
            linkIndex = -1;
            transitionTime = targetTime;
            for (var state = _head; state != null; state = state.Next)
            {
                if (state.Expired || state.ActiveCount == 0)
                    continue;

                // 恰好到达寿命边界时先过期，不能再递送该事件。
                if (state.ExpiresAt <= targetTime + _timeTolerance &&
                    (selected == null || state.ExpiresAt < transitionTime - _timeTolerance ||
                     (Math.Abs(state.ExpiresAt - transitionTime) <= _timeTolerance && linkIndex >= 0)))
                {
                    selected = state;
                    linkIndex = -1;
                    transitionTime = state.ExpiresAt;
                }
                for (var i = 0; i < state.Hops.Length; i++)
                {
                    var hop = state.Hops[i];
                    if (!hop.Active)
                        continue;
                    var completesAt = hop.StartedAt + _hopDuration;
                    if (completesAt <= targetTime + _timeTolerance &&
                        (selected == null || completesAt < transitionTime - _timeTolerance))
                    {
                        selected = state;
                        linkIndex = i;
                        transitionTime = completesAt;
                    }
                }
            }
            return selected != null;
        }

        private void Receive(EventState state, int node)
        {
            if (_disposed || state.Expired || state.Received[node])
                return;
            state.Received[node] = true;
            if (node == _controllerNode)
                Delivered?.Invoke(state.Id);
            if (_disposed)
                return;

            for (var i = _topology.GetAdjacencyStart(node); i < _topology.GetAdjacencyEnd(node); i++)
            {
                var linkIndex = _topology.GetAdjacentLink(i);
                if (!_topology.IsLinkEnabled(linkIndex))
                    continue;
                var link = _topology.GetLink(linkIndex);
                var next = link.From == node ? link.To : link.From;
                if (state.Received[next])
                    continue;

                // 先登记在途状态，再发出回调；回调断线或释放服务时可立即撤销。
                state.Hops[linkIndex] = new HopState
                {
                    Active = true,
                    From = node,
                    To = next,
                    StartedAt = _time
                };
                state.ActiveCount++;
                _activeHopCount++;
                HopStarted?.Invoke(state.Id, node, next);
                if (_disposed)
                    return;
            }
        }

        private void CompleteHop(EventState state, int linkIndex)
        {
            var hop = state.Hops[linkIndex];
            state.Hops[linkIndex].Active = false;
            state.ActiveCount--;
            _activeHopCount--;
            Receive(state, hop.To);
        }

        private void Expire(EventState state)
        {
            state.Expired = true;
            for (var i = 0; i < state.Hops.Length && !_disposed; i++)
                if (state.Hops[i].Active)
                    CancelHop(state, i);
        }

        private void OnTopologyChanged()
        {
            if (_disposed)
                return;
            _operationDepth++;
            try
            {
                for (var state = _head; state != null && !_disposed;)
                {
                    var next = state.Next;
                    for (var i = 0; i < state.Hops.Length && !_disposed; i++)
                        if (state.Hops[i].Active && !_topology.IsLinkEnabled(i))
                            CancelHop(state, i);
                    state = next;
                }
            }
            finally
            {
                EndOperation();
            }
        }

        private void CancelHop(EventState state, int linkIndex)
        {
            var hop = state.Hops[linkIndex];
            state.Hops[linkIndex].Active = false;
            state.ActiveCount--;
            _activeHopCount--;
            HopCancelled?.Invoke(state.Id, hop.From, hop.To);
        }

        private void EndOperation()
        {
            _operationDepth--;
            if (_operationDepth != 0 || _disposed)
                return;

            // 只在最外层操作结束后摘除事件，允许回调安全地新增事件或修改拓扑。
            EventState previous = null;
            for (var state = _head; state != null;)
            {
                var next = state.Next;
                if (state.ActiveCount == 0)
                {
                    if (previous == null)
                        _head = next;
                    else
                        previous.Next = next;
                }
                else
                {
                    previous = state;
                }
                state = next;
            }
            _tail = previous;
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        private void ThrowIfDisposed()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(AlarmPropagationService));
        }
    }
}
