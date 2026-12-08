using System;

namespace AccessMaze
{
    public enum DoorState
    {
        Closed,
        Opening,
        Open,
        WaitingToClose,
        Closing
    }

    public sealed class DoorMechanism
    {
        private readonly float _duration;
        private float _elapsed;
        private float _startFraction;
        private bool _occupied;
        private bool _releasePending;

        public DoorMechanism(float duration = 0.3f)
        {
            if (duration <= 0f || float.IsNaN(duration) || float.IsInfinity(duration))
                throw new ArgumentOutOfRangeException(nameof(duration));

            _duration = duration;
        }

        public DoorState State { get; private set; } = DoorState.Closed;
        public bool IsPassable => State != DoorState.Closed && State != DoorState.Opening;
        public float OpenFraction { get; private set; }

        public event Action Released;

        public void Grant()
        {
            if (State == DoorState.Open || State == DoorState.Opening)
                return;

            _releasePending = false;
            _elapsed = 0f;
            _startFraction = OpenFraction;
            State = DoorState.Opening;
        }

        public void Revoke()
        {
            if (State == DoorState.Closed || _releasePending)
                return;

            _releasePending = true;
            _elapsed = 0f;
            if (_occupied)
            {
                WaitForClearance();
                return;
            }

            _startFraction = OpenFraction;
            State = DoorState.Closing;
        }

        public void Tick(float deltaTime, bool occupied)
        {
            if (deltaTime <= 0f || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime))
                return;

            _occupied = occupied;
            if (_releasePending && occupied)
            {
                // 有人进入门口时恢复通行，下一次关闭必须重新经过完整时长。
                WaitForClearance();
                return;
            }

            if (State == DoorState.WaitingToClose)
            {
                State = DoorState.Closing;
                _startFraction = OpenFraction;
            }

            if (State == DoorState.Opening)
            {
                AdvanceTimer(deltaTime);
                OpenFraction = _startFraction + (1f - _startFraction) * (_elapsed / _duration);
                if (_elapsed >= _duration)
                {
                    OpenFraction = 1f;
                    State = DoorState.Open;
                }
            }
            else if (State == DoorState.Closing)
            {
                AdvanceTimer(deltaTime);
                OpenFraction = _startFraction * (1f - _elapsed / _duration);
                if (_elapsed >= _duration)
                {
                    OpenFraction = 0f;
                    State = DoorState.Closed;
                    _releasePending = false;
                    Released?.Invoke();
                }
            }
        }

        private void WaitForClearance()
        {
            State = DoorState.WaitingToClose;
            _elapsed = 0f;
            OpenFraction = 1f;
        }

        private void AdvanceTimer(float deltaTime)
        {
            _elapsed = Math.Min(_duration, _elapsed + deltaTime);
        }
    }
}
