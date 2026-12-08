using System;
using UnityEngine;

namespace AccessMaze
{
    public abstract class AuthorizableDevice : MonoBehaviour, IAuthorizableDevice
    {
        [SerializeField] private string deviceId;
        [SerializeField] private string displayName;
        public string DeviceId => deviceId;
        public string DisplayName => displayName;
        public AuthorizationState AuthorizationState { get; protected set; }
        public abstract bool CanAuthorize { get; }
        public abstract string StatusText { get; }
        public event Action<IAuthorizableDevice> ReleaseCompleted;
        public event Action StateChanged;

        public void Configure(string id, string title)
        {
            deviceId = id;
            displayName = title;
        }

        public abstract void GrantAuthorization();
        public abstract void BeginRelease();
        protected void NotifyStateChanged() => StateChanged?.Invoke();

        protected void CompleteRelease()
        {
            AuthorizationState = AuthorizationState.Default;
            NotifyStateChanged();
            ReleaseCompleted?.Invoke(this);
        }
    }
}
