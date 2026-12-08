using UnityEngine;

namespace AccessMaze
{
    public enum IsolationVisualKind { Gateway, Relay, Controller, Door, Camera, Maintenance, Data, Exit }

    public sealed class IsolationDevicePresenter : MonoBehaviour
    {
        public PrototypeSession Session;
        public IsolationNetwork Network;
        public IsolationArtSet Art;
        public SpriteRenderer Visual;
        public SpriteRenderer OfflineIcon;
        public SpriteRenderer ReadOnlyIcon;
        public IsolationVisualKind Kind;
        public int NodeIndex = -1;
        public Vector2 DisplaySize = Vector2.one;
        public DoorVisualPresenter DoorView;
        private Sprite appliedSprite;

        private void OnEnable()
        {
            if (Session == null || Network == null) return;
            Session.Changed += Refresh;
            Session.Door.StateChanged += Refresh;
            Session.SecurityCamera.StateChanged += Refresh;
            Network.Changed += Refresh;
        }

        private void Start() => Refresh();

        private void LateUpdate()
        {
            if (Kind != IsolationVisualKind.Door || DoorView != null || Session.Door.Mechanism == null) return;
            DoorState state = Session.Door.Mechanism.State;
            if (state == DoorState.Opening || state == DoorState.Closing) Refresh();
        }

        public void Refresh()
        {
            if (Art == null || Visual == null || Session == null) return;
            if (Kind == IsolationVisualKind.Door && DoorView != null)
            {
                DoorView.Refresh();
                RefreshStatusIcons();
                return;
            }
            Sprite next = null;
            switch (Kind)
            {
                case IsolationVisualKind.Gateway:
                    next = Art.Gateway[Network.ControllerAlert ? 3 : !Network.IsIsolated && Network.Alarms.ActiveHopCount > 0 ? 1 : 0];
                    break;
                case IsolationVisualKind.Relay: next = Art.Relay[Network.RelayConnected ? 0 : 1]; break;
                case IsolationVisualKind.Controller: next = Art.Controller[!Network.Topology.IsReachable(NodeIndex) ? 3 : Network.ControllerAlert ? 2 : Network.ControllerReceiving ? 1 : 0]; break;
                case IsolationVisualKind.Door:
                    if (Session.Door.Mechanism == null) return;
                    float fraction = Session.Door.Mechanism.OpenFraction;
                    next = Art.Door[Session.Door.LockRemaining > 0f ? 3 : fraction >= 0.75f ? 2 : fraction > 0.25f ? 1 : 0];
                    break;
                case IsolationVisualKind.Camera:
                    next = Art.Camera[Network.LocalAlarmFlashing ? 3 : Session.SecurityCamera.AuthorizationState == AuthorizationState.Authorized ? 1 : 2];
                    break;
                case IsolationVisualKind.Maintenance: next = Art.Maintenance[Session.Authorization.Connected ? 1 : 0]; break;
                case IsolationVisualKind.Data: next = Art.Data[Session.DataRead ? 2 : Session.ReadProgress > 0f ? 1 : 0]; break;
                case IsolationVisualKind.Exit: next = Art.Exit[Session.DataRead ? 1 : 0]; break;
            }
            if (next != null && (Visual.sprite != next || appliedSprite != next))
            {
                Visual.sprite = next;
                appliedSprite = next;
                Vector2 size = next.bounds.size;
                Visual.transform.localScale = Vector3.one * Mathf.Min(DisplaySize.x / size.x, DisplaySize.y / size.y);
            }
            Visual.color = Color.white;
            RefreshStatusIcons();
        }

        private void RefreshStatusIcons()
        {
            if (OfflineIcon != null && Network.Topology != null)
                OfflineIcon.enabled = NodeIndex >= 0 && !Network.Topology.IsReachable(NodeIndex);
            if (ReadOnlyIcon != null) ReadOnlyIcon.enabled = NodeIndex >= 0 && Network.Nodes[NodeIndex].ReadOnly;
        }

        private void OnDisable()
        {
            if (Session == null || Network == null) return;
            Session.Changed -= Refresh;
            if (Session.Door != null) Session.Door.StateChanged -= Refresh;
            if (Session.SecurityCamera != null) Session.SecurityCamera.StateChanged -= Refresh;
            Network.Changed -= Refresh;
        }
    }
}
