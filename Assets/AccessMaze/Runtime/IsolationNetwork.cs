using System;
using UnityEngine;

namespace AccessMaze
{
    [Serializable]
    public sealed class NetworkNodeDefinition
    {
        public string Id;
        public string Title;
        public Transform Anchor;
        public AuthorizableDevice Device;
        public bool ReadOnly;
    }

    [Serializable]
    public struct NetworkConnectionDefinition
    {
        public int From;
        public int To;
        public bool Enabled;

        public NetworkConnectionDefinition(int from, int to, bool enabled = true)
        {
            From = from;
            To = to;
            Enabled = enabled;
        }
    }

    [DefaultExecutionOrder(-200)]
    public sealed class IsolationNetwork : MonoBehaviour
    {
        public IsolationSettings Settings;
        public PrototypeSession Session;
        public NetworkNodeDefinition[] Nodes = Array.Empty<NetworkNodeDefinition>();
        public NetworkConnectionDefinition[] Connections = Array.Empty<NetworkConnectionDefinition>();
        public int GatewayNodeIndex;
        public int CameraNodeIndex = 3;
        public int ControllerNodeIndex = 4;
        public int RelayLinkIndex = 1;
        public NetworkTopology Topology { get; private set; }
        public AlarmPropagationService Alarms { get; private set; }
        public int CentralAlarmCount { get; private set; }
        public bool IsIsolated => Topology != null && !Topology.AreConnected(CameraNodeIndex, ControllerNodeIndex);
        public bool RelayConnected => Topology != null && Topology.IsLinkEnabled(RelayLinkIndex);
        public bool LocalAlarmFlashing => localFlash > 0f;
        public bool ControllerAlert => controllerAlert > 0f;
        public bool ControllerReceiving
        {
            get
            {
                if (Alarms == null) return false;
                for (int i = 0; i < Alarms.ActiveHopCount; i++)
                    if (Alarms.GetActiveHop(i).To == ControllerNodeIndex) return true;
                return false;
            }
        }
        public event Action Changed;
        private AuthorizationService authorization;
        private Func<IAuthorizableDevice, bool> reachable;
        private float localFlash;
        private float controllerAlert;
        private readonly System.Collections.Generic.Dictionary<long, Vector2> reports = new System.Collections.Generic.Dictionary<long, Vector2>(8);
        private readonly System.Collections.Generic.Queue<AlarmReport> reportExpiry = new System.Collections.Generic.Queue<AlarmReport>(8);

        private readonly struct AlarmReport
        {
            public AlarmReport(long id, float expiresAt) { Id = id; ExpiresAt = expiresAt; }
            public long Id { get; }
            public float ExpiresAt { get; }
        }

        private void Awake()
        {
            if (Settings == null || Session == null || Nodes.Length == 0)
                throw new InvalidOperationException("隔离网络缺少参数、会话或节点配置。");
            var ids = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < Nodes.Length; i++)
                if (Nodes[i] == null || string.IsNullOrWhiteSpace(Nodes[i].Id)
                    || !ids.Add(Nodes[i].Id) || Nodes[i].Anchor == null)
                    throw new InvalidOperationException("网络节点必须具备唯一标识和场景锚点。");
            var links = new NetworkLink[Connections.Length];
            for (int i = 0; i < links.Length; i++)
                links[i] = new NetworkLink(Connections[i].From, Connections[i].To, Connections[i].Enabled);
            Topology = new NetworkTopology(Nodes.Length, GatewayNodeIndex, links);
            Alarms = new AlarmPropagationService(Topology, ControllerNodeIndex, Settings.HopDuration, Settings.AlarmLifetime);
            reachable = IsDeviceReachable;
            Topology.Changed += OnTopologyChanged;
            Alarms.Delivered += OnDelivered;
            Alarms.HopStarted += OnHopChanged;
            Alarms.HopCancelled += OnHopChanged;
        }

        public void BindAuthorization(AuthorizationService service)
        {
            authorization = service;
            authorization.Eligibility = EvaluateAuthorization;
        }

        public AuthorizationResult EvaluateAuthorization(IAuthorizableDevice device)
        {
            int index = FindNode(device);
            if (index < 0) return AuthorizationResult.InvalidDevice;
            if (Nodes[index].ReadOnly) return AuthorizationResult.ReadOnly;
            return Topology.IsReachable(index) ? AuthorizationResult.Success : AuthorizationResult.Offline;
        }

        private int FindNode(IAuthorizableDevice device)
        {
            for (int i = 0; i < Nodes.Length; i++)
                if (Nodes[i].Device != null && ReferenceEquals(Nodes[i].Device, device)) return i;
            return -1;
        }

        private bool IsDeviceReachable(IAuthorizableDevice device)
        {
            int index = FindNode(device);
            return index >= 0 && Topology.IsReachable(index);
        }

        public bool ToggleRelay()
        {
            if (authorization == null || !authorization.Connected || !Session.Pause.IsRunning || Session.Ended)
                return false;
            Topology.SetLinkEnabled(RelayLinkIndex, !RelayConnected);
            Session.Notify(RelayConnected ? "中继已接通 · 设备恢复联网，需要重新申请授权" : "网络已隔离 · 门禁释放授权，摄像头仍会本地监视");
            return true;
        }

        public void RaiseLocalAlarm()
        {
            if (Session.Ended) return;
            localFlash = Settings.AlarmFlashDuration;
            Vector2 reportedPosition = Session.SecurityCamera.LastDetectedPosition;
            long id = Alarms.Raise(CameraNodeIndex);
            reports[id] = reportedPosition;
            reportExpiry.Enqueue(new AlarmReport(id, Time.time + Settings.AlarmLifetime));
            Session.Notify(IsIsolated ? "本地发现 · 网络隔离已阻止中央上传" : "本地发现 · 警报正在沿网络传播");
            Changed?.Invoke();
        }

        private void Update()
        {
            if (!Session.Pause.IsRunning) return;
            Alarms.Tick(Time.deltaTime);
            while (reportExpiry.Count > 0 && reportExpiry.Peek().ExpiresAt <= Time.time)
                reports.Remove(reportExpiry.Dequeue().Id);
            bool flashEnded = localFlash > 0f && localFlash <= Time.deltaTime;
            bool alertEnded = controllerAlert > 0f && controllerAlert <= Time.deltaTime;
            localFlash = Mathf.Max(0f, localFlash - Time.deltaTime);
            controllerAlert = Mathf.Max(0f, controllerAlert - Time.deltaTime);
            if (flashEnded || alertEnded) Changed?.Invoke();
        }

        private void OnTopologyChanged()
        {
            authorization?.ReconcileConnectivity(reachable);
            Changed?.Invoke();
        }

        private void OnHopChanged(long eventId, int from, int to) => Changed?.Invoke();

        private void OnDelivered(long eventId)
        {
            CentralAlarmCount++;
            controllerAlert = Session.Settings.LockDuration;
            for (int i = 0; i < Nodes.Length; i++)
                if (Nodes[i].Device is DoorDevice door && Topology.AreConnected(ControllerNodeIndex, i))
                    door.ReceiveAlarm();
            // 传播期间不跟踪玩家，调查只使用发现当时的坐标快照。
            if (reports.TryGetValue(eventId, out Vector2 position))
            {
                reports.Remove(eventId);
                Session.ReceiveCentralAlarm(position);
            }
            Session.Notify("中央警报已送达 · 门禁临时封锁，安保前往报告位置调查");
            Changed?.Invoke();
        }

        private void OnDestroy()
        {
            if (Topology != null) Topology.Changed -= OnTopologyChanged;
            if (Alarms != null)
            {
                Alarms.Delivered -= OnDelivered;
                Alarms.HopStarted -= OnHopChanged;
                Alarms.HopCancelled -= OnHopChanged;
                Alarms.Dispose();
            }
            Changed = null;
            authorization = null;
        }
    }
}
