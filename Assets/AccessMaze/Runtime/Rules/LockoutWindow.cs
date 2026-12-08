using System;

namespace AccessMaze
{
    public sealed class LockoutWindow
    {
        private readonly float _lockSeconds;
        private readonly float _graceSeconds;
        private double _lockRemaining;
        private double _graceRemaining;

        public LockoutWindow(float lockSeconds = 8f, float graceSeconds = 4f)
        {
            if (lockSeconds <= 0f || float.IsNaN(lockSeconds) || float.IsInfinity(lockSeconds))
                throw new ArgumentOutOfRangeException(nameof(lockSeconds));
            if (graceSeconds < 0f || float.IsNaN(graceSeconds) || float.IsInfinity(graceSeconds))
                throw new ArgumentOutOfRangeException(nameof(graceSeconds));

            _lockSeconds = lockSeconds;
            _graceSeconds = graceSeconds;
        }

        public bool IsLocked => _lockRemaining > 0d;
        public float Remaining => (float)_lockRemaining;

        public bool TryTrigger(bool currentlyAuthorized)
        {
            if (currentlyAuthorized || IsLocked || _graceRemaining > 0d)
                return false;

            _lockRemaining = _lockSeconds;
            return true;
        }

        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime))
                return;

            // 使用双精度累计，避免逐帧减法使零点残留为正数。
            var remainingDelta = (double)deltaTime;
            if (IsLocked)
            {
                var consumed = Math.Min(_lockRemaining, remainingDelta);
                _lockRemaining -= consumed;
                remainingDelta -= consumed;
                if (IsLocked)
                    return;

                _graceRemaining = _graceSeconds;
            }

            // 同一帧跨越封锁结束时，剩余时间继续扣减宽限窗口。
            _graceRemaining = Math.Max(0d, _graceRemaining - remainingDelta);
        }
    }
}
