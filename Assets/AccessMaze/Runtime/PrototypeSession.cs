using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AccessMaze
{
    [DefaultExecutionOrder(-100)]
    public sealed class PrototypeSession : MonoBehaviour
    {
        public PrototypeSettings Settings;
        public DoorDevice Door;
        public SecurityCamera SecurityCamera;
        public TacticalPause Pause;
        public Transform Player;
        public Transform Exit;
        public PrototypeHud Hud;
        public IsolationNetwork Network;
        public string NextSceneName;
        public AuthorizationService Authorization { get; private set; }
        public bool DataRead { get; private set; }
        public bool Completed { get; private set; }
        public bool Failed { get; private set; }
        public bool Ended => Completed || Failed;
        public float ReadProgress { get; private set; }
        public float ElapsedTime { get; private set; }
        public float PausedThinkingTime { get; private set; }
        public int LocalExposureCount => SecurityCamera != null ? SecurityCamera.AlarmCount : 0;
        public int CentralAlarmCount => Network != null ? Network.CentralAlarmCount : directCentralAlarmCount;
        public int RetryCount => GetRetryCount(SceneManager.GetActiveScene().path);
        public bool HasNextLevel => !string.IsNullOrEmpty(NextSceneName) && Application.CanStreamedLevelBeLoaded(NextSceneName);
        public event Action Changed;
        public event Action<Vector2> CentralAlarmRaised;
        public string Notice { get; private set; } = "先到维护终端旁按 E 接入";
        private float noticeTime;
        private int directCentralAlarmCount;
        private bool restarting;
        private Collider2D exitBarrier;
        private Collider2D playerCollider;
        private static readonly System.Collections.Generic.Dictionary<string, int> RetryCounts =
            new System.Collections.Generic.Dictionary<string, int>(StringComparer.Ordinal);
        public bool CanReadData => !Ended && (Network == null || (Authorization != null && Authorization.Connected && Network.IsIsolated));

        private void Awake()
        {
            Time.timeScale = 1f;
            exitBarrier = Exit != null ? Exit.GetComponent<Collider2D>() : null;
            playerCollider = Player != null ? Player.GetComponent<Collider2D>() : null;
            Authorization = new AuthorizationService(Network != null ? Network.Settings.TokenCapacity : 1);
            if (Network != null) Network.BindAuthorization(Authorization);
            Authorization.Changed += OnChanged;
        }

        private void Start()
        {
            SecurityCamera.AlarmRaised += OnAlarm;
            Door.StateChanged += OnChanged;
            SecurityCamera.StateChanged += OnChanged;
            if (Network != null) Network.Changed += OnNetworkChanged;
            Hud.Refresh();
        }

        private void Update()
        {
            if (!Ended)
            {
                float dt = Time.unscaledDeltaTime;
                ElapsedTime += dt;
                if (Pause != null && Pause.IsPaused) PausedThinkingTime += dt;
            }
            if (noticeTime > 0f)
            {
                noticeTime -= Time.unscaledDeltaTime;
                if (noticeTime <= 0f) { Notice = ""; OnChanged(); }
            }
            if (!Ended && DataRead && ReachedExit())
            {
                Completed = true;
                Pause.Finish();
                Notify(Network == null ? "通关完成：你已完成单令牌授权调度" : "隔离作业完成 · 审计数据已安全取得");
            }
        }

        private bool ReachedExit()
        {
            // 实体出口按边缘接触判定，玩家无需穿进设备中心。
            if (exitBarrier != null && exitBarrier.enabled && !exitBarrier.isTrigger && playerCollider != null)
                return exitBarrier.Distance(playerCollider).distance <= 0.05f;
            return Vector2.Distance(Player.position, Exit.position) < 0.85f;
        }

        public void Connect()
        {
            if (Ended) return;
            Authorization.Connect();
            Notify(Network == null ? "维护网络已接入 · 按 Tab 暂停并分配唯一令牌" : "维护网络已接入 · 按 Tab 授权门禁，再到中继旁切断网络");
        }

        public AuthorizationResult Request(AuthorizableDevice device)
        {
            if (Ended) return AuthorizationResult.SessionEnded;
            AuthorizationResult result = Authorization.Request(device);
            Notify(result == AuthorizationResult.Success
                ? "已授权：" + device.DisplayName + (Pause.IsPaused ? " · 按 Tab 或点击「恢复时间并执行」继续" : "")
                : ResultText(result));
            return result;
        }

        public AuthorizationResult Revoke(AuthorizableDevice device)
        {
            if (Ended) return AuthorizationResult.SessionEnded;
            AuthorizationResult result = Authorization.Revoke(device);
            Notify(result == AuthorizationResult.Success
                ? "已撤销：" + device.DisplayName + (Pause.IsPaused ? " · 按 Tab 或点击「恢复时间并执行」继续" : "")
                : ResultText(result));
            return result;
        }

        public void AdvanceRead(bool held, float deltaTime)
        {
            if (DataRead || Ended || Pause.IsPaused) return;
            if (!CanReadData) { CancelRead(); return; }
            bool started = ReadProgress <= 0f;
            float next = held ? Mathf.Min(Settings.ReadDuration, ReadProgress + deltaTime) : 0f;
            if (Mathf.Approximately(next, ReadProgress)) return;
            ReadProgress = next;
            if (ReadProgress >= Settings.ReadDuration)
            {
                DataRead = true;
                Notify("数据读取完成 · 前往绿色出口");
            }
            else if (started && ReadProgress > 0f) OnChanged();
        }

        public void CancelRead()
        {
            if (!DataRead && ReadProgress > 0f) { ReadProgress = 0f; OnChanged(); }
        }

        public void Restart()
        {
            if (restarting) return;
            restarting = true;
            Scene current = SceneManager.GetActiveScene();
            RetryCounts[current.path] = GetRetryCount(current.path) + 1;
            Time.timeScale = 1f;
            SceneManager.LoadScene(current.buildIndex);
        }

        public void LoadNextLevel()
        {
            if (restarting || !HasNextLevel) return;
            restarting = true;
            RetryCounts.Remove(SceneManager.GetActiveScene().path);
            Time.timeScale = 1f;
            SceneManager.LoadScene(NextSceneName);
        }

        public static void ResetRetryCounts() => RetryCounts.Clear();

        private static int GetRetryCount(string scenePath)
        {
            return !string.IsNullOrEmpty(scenePath) && RetryCounts.TryGetValue(scenePath, out int count) ? count : 0;
        }

        private void OnAlarm()
        {
            if (Ended) return;
            if (Network != null) { Network.RaiseLocalAlarm(); return; }
            directCentralAlarmCount++;
            bool locked = Door.ReceiveAlarm();
            ReceiveCentralAlarm(SecurityCamera.LastDetectedPosition);
            Notify(locked ? "中央警报已送达 · 门禁封锁 8 秒，安保前往调查" : "中央警报已送达 · 安保正在前往发现位置调查");
        }

        public void ReceiveCentralAlarm(Vector2 reportedPosition)
        {
            if (!Ended) CentralAlarmRaised?.Invoke(reportedPosition);
        }

        public void Fail()
        {
            if (Ended) return;
            Failed = true;
            CancelRead();
            if (playerCollider != null && playerCollider.attachedRigidbody != null)
                playerCollider.attachedRigidbody.linearVelocity = Vector2.zero;
            Pause.Finish();
            Notify("行动失败 · 已被安保机器人捕获");
        }

        public void Notify(string message)
        {
            Notice = message;
            noticeTime = 6f;
            OnChanged();
        }

        private void OnChanged() => Changed?.Invoke();

        private void OnNetworkChanged()
        {
            if (!CanReadData) CancelRead();
            OnChanged();
        }

        private static string ResultText(AuthorizationResult result)
        {
            switch (result)
            {
                case AuthorizationResult.AlreadyAuthorized: return "该设备已经获得授权";
                case AuthorizationResult.NotConnected: return "请先接入维护网络";
                case AuthorizationResult.Busy: return "令牌已占用 · 请先撤销其他设备";
                case AuthorizationResult.Releasing: return "设备正在释放 · 令牌暂未返还";
                case AuthorizationResult.Locked: return "门禁临时封锁 · 请等待倒计时结束";
                case AuthorizationResult.Offline: return "设备已离线 · 请在中继旁恢复网络连接";
                case AuthorizationResult.ReadOnly: return "只读设备无法接管 · 可通过隔离阻止警报上传";
                case AuthorizationResult.SessionEnded: return "本局已结束 · 请重新开始";
                default: return "当前设备没有可撤销的授权";
            }
        }

        private void OnDestroy()
        {
            if (Authorization != null)
            {
                Authorization.Changed -= OnChanged;
                Authorization.Dispose();
            }
            if (SecurityCamera != null) { SecurityCamera.AlarmRaised -= OnAlarm; SecurityCamera.StateChanged -= OnChanged; }
            if (Door != null) Door.StateChanged -= OnChanged;
            if (Network != null) Network.Changed -= OnNetworkChanged;
            Time.timeScale = 1f;
        }
    }
}
