using System;

namespace AccessMaze
{
    public sealed class AuthorizationService : IDisposable
    {
        private sealed class Lease
        {
            public IAuthorizableDevice Device;
            public Action<IAuthorizableDevice> Completed;
            public bool ReleasePending;
        }

        private readonly Lease[] _owners;
        private readonly Lease[] _reconcileSnapshot;
        private int _occupiedCount;
        private bool _reconciling;
        private bool _disposed;

        public AuthorizationService(int capacity = 1)
        {
            if (capacity <= 0)
                throw new ArgumentOutOfRangeException(nameof(capacity));
            _owners = new Lease[capacity];
            _reconcileSnapshot = new Lease[capacity];
        }

        public bool Connected { get; private set; }
        public IAuthorizableDevice Owner => _occupiedCount == 0 ? null : _owners[0].Device;
        public int Capacity => _owners.Length;
        public int OccupiedCount => _occupiedCount;
        public Func<IAuthorizableDevice, AuthorizationResult> Eligibility { get; set; }
        public event Action Changed;

        public IAuthorizableDevice GetOwner(int occupiedIndex)
        {
            if (occupiedIndex < 0 || occupiedIndex >= _occupiedCount)
                throw new ArgumentOutOfRangeException(nameof(occupiedIndex));
            return _owners[occupiedIndex].Device;
        }

        public bool Owns(IAuthorizableDevice device) => FindDevice(device) >= 0;

        public void Connect()
        {
            ThrowIfDisposed();
            if (Connected)
                return;

            Connected = true;
            Changed?.Invoke();
        }

        public AuthorizationResult Request(IAuthorizableDevice device)
        {
            ThrowIfDisposed();
            if (device == null)
                return AuthorizationResult.InvalidDevice;
            if (!Connected)
                return AuthorizationResult.NotConnected;

            var existing = FindDevice(device);
            if (existing >= 0)
                return ExistingRequest(_owners[existing]);
            if (device.AuthorizationState == AuthorizationState.Releasing)
                return AuthorizationResult.Releasing;

            var eligibility = Eligibility?.Invoke(device) ?? AuthorizationResult.Success;
            if (eligibility != AuthorizationResult.Success)
                return eligibility;

            // 自定义校验可能触发同步授权，返回后再次核对归属以防重复占用。
            ThrowIfDisposed();
            existing = FindDevice(device);
            if (existing >= 0)
                return ExistingRequest(_owners[existing]);
            if (device.AuthorizationState == AuthorizationState.Releasing)
                return AuthorizationResult.Releasing;
            if (!device.CanAuthorize)
                return AuthorizationResult.Locked;
            if (_occupiedCount == Capacity)
                return AuthorizationResult.Busy;

            var lease = new Lease { Device = device };
            // 每次占用单独绑定来源和租约，防止其他设备或历史回调伪造完成。
            lease.Completed = completed => OnReleaseCompleted(lease, completed);
            _owners[_occupiedCount++] = lease;
            device.ReleaseCompleted += lease.Completed;
            device.GrantAuthorization();
            if (FindLease(lease) >= 0)
                Changed?.Invoke();
            return AuthorizationResult.Success;
        }

        public AuthorizationResult Revoke(IAuthorizableDevice device)
        {
            ThrowIfDisposed();
            if (device == null)
                return AuthorizationResult.InvalidDevice;
            if (!Connected)
                return AuthorizationResult.NotConnected;
            var index = FindDevice(device);
            if (index < 0)
                return AuthorizationResult.InvalidDevice;
            var lease = _owners[index];
            if (lease.ReleasePending || device.AuthorizationState == AuthorizationState.Releasing)
                return AuthorizationResult.Releasing;

            BeginRelease(lease);
            return AuthorizationResult.Success;
        }

        public void ReconcileConnectivity(Func<IAuthorizableDevice, bool> reachable)
        {
            ThrowIfDisposed();
            if (reachable == null)
                throw new ArgumentNullException(nameof(reachable));
            if (_reconciling)
                throw new InvalidOperationException("连通性核对不能重入。");

            _reconciling = true;
            var count = _occupiedCount;
            Array.Copy(_owners, _reconcileSnapshot, count);
            try
            {
                // 固定本次核对的租约集合，同步归还令牌不会跳过后续占用者。
                for (var i = 0; i < count && !_disposed; i++)
                {
                    var lease = _reconcileSnapshot[i];
                    if (FindLease(lease) < 0 || reachable(lease.Device) || _disposed)
                        continue;
                    if (FindLease(lease) >= 0 && !lease.ReleasePending &&
                        lease.Device.AuthorizationState != AuthorizationState.Releasing)
                        BeginRelease(lease);
                }
            }
            finally
            {
                Array.Clear(_reconcileSnapshot, 0, count);
                _reconciling = false;
            }
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            for (var i = 0; i < _occupiedCount; i++)
            {
                var lease = _owners[i];
                lease.Device.ReleaseCompleted -= lease.Completed;
                _owners[i] = null;
            }
            _occupiedCount = 0;
            Connected = false;
            Eligibility = null;
            Changed = null;
        }

        private static AuthorizationResult ExistingRequest(Lease lease)
        {
            return lease.ReleasePending || lease.Device.AuthorizationState == AuthorizationState.Releasing
                ? AuthorizationResult.Releasing
                : AuthorizationResult.AlreadyAuthorized;
        }

        private void BeginRelease(Lease lease)
        {
            lease.ReleasePending = true;
            lease.Device.BeginRelease();
            if (FindLease(lease) >= 0)
                Changed?.Invoke();
        }

        private void OnReleaseCompleted(Lease lease, IAuthorizableDevice device)
        {
            if (_disposed || !ReferenceEquals(lease.Device, device))
                return;
            var index = FindLease(lease);
            if (index < 0)
                return;

            device.ReleaseCompleted -= lease.Completed;
            _occupiedCount--;
            for (var i = index; i < _occupiedCount; i++)
                _owners[i] = _owners[i + 1];
            _owners[_occupiedCount] = null;
            Changed?.Invoke();
        }

        private int FindDevice(IAuthorizableDevice device)
        {
            for (var i = 0; i < _occupiedCount; i++)
                if (ReferenceEquals(_owners[i].Device, device))
                    return i;
            return -1;
        }

        private int FindLease(Lease lease)
        {
            for (var i = 0; i < _occupiedCount; i++)
                if (ReferenceEquals(_owners[i], lease))
                    return i;
            return -1;
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(AuthorizationService));
        }
    }
}
