using System;

namespace AccessMaze
{
    public enum AuthorizationState
    {
        Default,
        Authorized,
        Releasing
    }

    public enum AuthorizationResult
    {
        Success,
        AlreadyAuthorized,
        NotConnected,
        Busy,
        Releasing,
        Locked,
        InvalidDevice,
        Offline,
        ReadOnly,
        SessionEnded
    }

    public interface IAuthorizableDevice
    {
        string DeviceId { get; }
        string DisplayName { get; }
        AuthorizationState AuthorizationState { get; }
        bool CanAuthorize { get; }
        event Action<IAuthorizableDevice> ReleaseCompleted;
        void GrantAuthorization();
        void BeginRelease();
    }
}
