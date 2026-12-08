using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace AccessMaze
{
    public sealed class PrototypeHud : MonoBehaviour
    {
        public PrototypeSession Session;
        public PlayerInteractor Interactor;
        public Sprite UiSprite;
        public InteractionPromptSettings InteractionSettings;
        public IsolationArtSet Art;
        public UiSkinSet Skin;

        [Header("模块化 UI Prefab 视图引用")]
        public HudOverlayView HudView;
        public TacticalOverlayView TacticalView;
        public NetworkTopologyView TopologyView;
        public InteractionPromptView PromptView;
        public SettlementModalsView ModalsView;

        private Text objective;
        private Text tokenHeader;
        private Text tokenDetail;
        private Text prompt;
        private Text notice;
        private Text detail;
        private Text detailWarning;
        private Text cameraStatus;
        private Text doorStatus;
        private Text mode;
        private Text detectionText;
        private Text detectionPercent;
        private Text readText;
        private Text readPercent;
        private Image detectionFill;
        private Image readFill;
        private RectTransform detectionRow;
        private RectTransform readRow;
        private RectTransform hintPanel;
        private GameObject tacticalPanel;
        private GameObject completedPanel;
        private GameObject failedPanel;
        private Button grant;
        private Button revoke;
        private AuthorizableDevice selected;
        private Font font;
        private int previousDetection = -1;
        private int previousRead = -1;
        private int previousLock = -1;
        private string previousPrompt;
        private Image[] tokenSlots;
        private bool usingPrefabViews;

        private Color CompactPanelColor => Art != null ? new Color(1f, 1f, 1f, 0.78f)
            : new Color(0.035f, 0.065f, 0.09f, 0.78f);

        public bool TacticalVisible => tacticalPanel != null && tacticalPanel.activeSelf;

        private void Awake()
        {
            font = ProjectTypography.LoadPrimaryFont();
            ResolveModularViews();
            if (HudView != null && TacticalView != null && ModalsView != null)
            {
                usingPrefabViews = true;
                BindPrefabViews();
            }
            else
            {
                BuildLegacyFallback();
            }

            if (Session != null && Session.Network != null && (Art != null || TopologyView != null))
            {
                var networkPresenter = GetComponent<NetworkHudPresenter>();
                if (networkPresenter == null) networkPresenter = gameObject.AddComponent<NetworkHudPresenter>();
                if (TopologyView != null) networkPresenter.TopologyView = TopologyView;
                if (Skin != null) networkPresenter.Skin = Skin;
                networkPresenter.Configure(Session, Art, font, Skin);
            }
            else if (TopologyView != null && TopologyView.RootPanel != null)
            {
                TopologyView.RootPanel.SetActive(false);
            }

            if (InteractionSettings != null)
            {
                var presenter = GetComponent<InteractionPromptPresenter>();
                if (presenter == null) presenter = gameObject.AddComponent<InteractionPromptPresenter>();
                if (PromptView != null) presenter.PromptView = PromptView;
                if (Skin != null) presenter.Skin = Skin;
                presenter.Configure(Interactor, InteractionSettings, font, Camera.main, Skin);
            }
            else if (PromptView != null && PromptView.RootPanel != null)
            {
                PromptView.RootPanel.gameObject.SetActive(false);
            }
        }

        private void ResolveModularViews()
        {
            if (HudView == null) HudView = GetComponentInChildren<HudOverlayView>(true);
            if (TacticalView == null) TacticalView = GetComponentInChildren<TacticalOverlayView>(true);
            if (TopologyView == null) TopologyView = GetComponentInChildren<NetworkTopologyView>(true);
            if (PromptView == null) PromptView = GetComponentInChildren<InteractionPromptView>(true);
            if (ModalsView == null) ModalsView = GetComponentInChildren<SettlementModalsView>(true);
        }

        private void OnEnable()
        {
            if (Session == null) return;
            Session.Changed += Refresh;
            Session.Pause.Changed += OnPause;
        }

        private void OnDisable()
        {
            if (Session == null) return;
            Session.Changed -= Refresh;
            Session.Pause.Changed -= OnPause;
        }

        private void Update()
        {
            if (Session == null || Interactor == null) return;
            string nextPrompt = Session.Pause.IsPaused
                ? "时间已暂停 · 可观察拓扑连线并调整设备授权"
                : Interactor.Prompt;
            if (previousPrompt != nextPrompt)
            {
                previousPrompt = nextPrompt;
                if (prompt != null) prompt.text = nextPrompt;
            }

            int detection = Mathf.RoundToInt(Session.SecurityCamera.Detection * 100f);
            if (detection != previousDetection)
            {
                previousDetection = detection;
                if (detectionFill != null) detectionFill.fillAmount = detection / 100f;
                if (detectionPercent != null)
                {
                    detectionPercent.text = detection + "%";
                    if (detectionText != null) detectionText.text = "监视发现度";
                }
                else if (detectionText != null)
                {
                    detectionText.text = detection == 0 ? "监视发现度  0%" : "监视发现度  " + detection + "%";
                }
            }

            int read = Mathf.RoundToInt(Session.ReadProgress / Session.Settings.ReadDuration * 100f);
            if (read != previousRead)
            {
                previousRead = read;
                if (readFill != null) readFill.fillAmount = read / 100f;
                if (readPercent != null)
                {
                    readPercent.text = Session.DataRead ? "100%" : read + "%";
                    if (readText != null) readText.text = Session.DataRead ? "数据读取完成" : "数据读取";
                }
                else if (readText != null)
                {
                    readText.text = Session.DataRead ? "数据读取完成" : "数据读取  " + read + "%";
                }
            }

            int seconds = Mathf.CeilToInt(Session.Door.LockRemaining);
            if (previousLock != seconds)
            {
                previousLock = seconds;
                Refresh();
            }
            RefreshVisibility();
        }

        private void RefreshVisibility()
        {
            if (detectionRow == null || readRow == null || hintPanel == null) return;
            bool playing = !Session.Pause.IsPaused && !Session.Ended;
            bool showDetection = playing && Session.SecurityCamera.Detection > 0f;
            bool showRead = playing && !Session.DataRead && (Session.ReadProgress > 0f
                || (Interactor.CurrentTarget != null && Interactor.CurrentTarget.Mode == InteractionMode.Hold));
            SetVisible(detectionRow.gameObject, showDetection);
            SetVisible(readRow.gameObject, showRead);
            float rowSpacing = usingPrefabViews ? -60f : -54f;
            readRow.anchoredPosition = new Vector2(0f, showDetection ? rowSpacing : 0f);

            bool hasPrompt = !Session.Ended && prompt != null && !string.IsNullOrEmpty(prompt.text);
            bool hasNotice = !Session.Ended && notice != null && !string.IsNullOrEmpty(notice.text);
            if (prompt != null) SetVisible(prompt.gameObject, hasPrompt);
            if (notice != null) SetVisible(notice.gameObject, hasNotice);
            SetVisible(hintPanel.gameObject, hasPrompt || hasNotice);
            if (usingPrefabViews)
            {
                if (notice != null) notice.rectTransform.anchoredPosition = new Vector2(22f, hasPrompt ? -42f : -14f);
                hintPanel.sizeDelta = new Vector2(hintPanel.sizeDelta.x, hasPrompt && hasNotice ? 78f : 48f);
            }
            else
            {
                if (notice != null) notice.rectTransform.anchoredPosition = new Vector2(12f, hasPrompt ? -34f : -8f);
                hintPanel.sizeDelta = new Vector2(850f, hasPrompt && hasNotice ? 68f : 40f);
            }
        }

        private static void SetVisible(GameObject view, bool visible)
        {
            if (view != null && view.activeSelf != visible) view.SetActive(visible);
        }

        private void BindPrefabViews()
        {
            if (GetComponentInChildren<EventSystem>(true) == null && EventSystem.current == null)
            {
                var events = new GameObject("界面输入", typeof(EventSystem), typeof(InputSystemUIInputModule));
                events.transform.SetParent(transform, false);
            }

            foreach (Text text in GetComponentsInChildren<Text>(true))
                if (text.font == null) text.font = font;

            objective = HudView.ObjectiveText;
            tokenSlots = HudView.TokenSlots;
            tokenHeader = HudView.TokenHeaderText;
            tokenDetail = HudView.TokenDetailText;
            detectionRow = HudView.DetectionRow;
            detectionText = HudView.DetectionLabelText;
            detectionPercent = HudView.DetectionPercentText;
            detectionFill = HudView.DetectionFill;
            readRow = HudView.ReadRow;
            readText = HudView.ReadLabelText;
            readPercent = HudView.ReadPercentText;
            readFill = HudView.ReadFill;
            hintPanel = HudView.EventBarPanel;
            prompt = HudView.PromptText;
            notice = HudView.NoticeText;

            if (HudView.ControlsHintText != null)
            {
                HudView.ControlsHintText.text = Session != null && Session.Network != null
                    ? "WASD 移动    Shift 潜行    E 交互 / 按住读取    Tab 战术暂停 / 网络视图    鼠标左键 选择设备"
                    : "WASD 移动    Shift 潜行    E 交互 / 按住读取    Tab 战术暂停";
            }

            tacticalPanel = TacticalView.RootPanel;
            mode = TacticalView.GatewayBadgeText;
            cameraStatus = TacticalView.CameraCard != null ? TacticalView.CameraCard.StatusText : null;
            doorStatus = TacticalView.DoorCard != null ? TacticalView.DoorCard.StatusText : null;
            detail = TacticalView.DetailPrimaryText;
            detailWarning = TacticalView.DetailWarningText;
            grant = TacticalView.GrantButton;
            revoke = TacticalView.RevokeButton;

            if (TacticalView.CameraCard != null && TacticalView.CameraCard.Button != null)
            {
                TacticalView.CameraCard.Button.onClick.RemoveAllListeners();
                TacticalView.CameraCard.Button.onClick.AddListener(() => SelectDevice(Session.SecurityCamera));
            }
            if (TacticalView.DoorCard != null && TacticalView.DoorCard.Button != null)
            {
                TacticalView.DoorCard.Button.onClick.RemoveAllListeners();
                TacticalView.DoorCard.Button.onClick.AddListener(() => SelectDevice(Session.Door));
            }
            if (grant != null)
            {
                grant.onClick.RemoveAllListeners();
                grant.onClick.AddListener(() => Session.Request(selected));
            }
            if (revoke != null)
            {
                revoke.onClick.RemoveAllListeners();
                revoke.onClick.AddListener(() => Session.Revoke(selected));
            }
            if (TacticalView.ResumeButton != null)
            {
                TacticalView.ResumeButton.onClick.RemoveAllListeners();
                TacticalView.ResumeButton.onClick.AddListener(() => Session.Pause.SetPaused(false));
            }
            if (TacticalView.RestartButton != null)
            {
                TacticalView.RestartButton.onClick.RemoveAllListeners();
                TacticalView.RestartButton.onClick.AddListener(() => Session.Restart());
            }
            if (TacticalView.ResumeHintText != null)
            {
                TacticalView.ResumeHintText.text = Session != null && Session.Network != null
                    ? "设备动作与警报传播将在恢复时间后继续执行"
                    : "开关门会在恢复时间后执行";
            }

            completedPanel = ModalsView.CompletedPanel;
            failedPanel = ModalsView.FailedPanel;
            if (ModalsView.NextLevelButton != null)
            {
                ModalsView.NextLevelButton.onClick.RemoveAllListeners();
                ModalsView.NextLevelButton.onClick.AddListener(() => Session.LoadNextLevel());
            }
            if (ModalsView.ReplayButton != null)
            {
                ModalsView.ReplayButton.onClick.RemoveAllListeners();
                ModalsView.ReplayButton.onClick.AddListener(() => Session.Restart());
            }
            if (ModalsView.RetryButton != null)
            {
                ModalsView.RetryButton.onClick.RemoveAllListeners();
                ModalsView.RetryButton.onClick.AddListener(() => Session.Restart());
            }
            if (ModalsView.CheckpointButton != null)
            {
                ModalsView.CheckpointButton.gameObject.SetActive(false);
            }

            selected = Session != null ? Session.SecurityCamera : null;
            if (tacticalPanel != null) tacticalPanel.SetActive(false);
            if (completedPanel != null) completedPanel.SetActive(false);
            if (failedPanel != null) failedPanel.SetActive(false);
        }

        public void SelectDevice(AuthorizableDevice device)
        {
            selected = device;
            Refresh();
        }

        private void OnPause(bool paused)
        {
            if (tacticalPanel != null) tacticalPanel.SetActive(paused && !Session.Ended);
            Refresh();
        }

        public void Refresh()
        {
            if (objective == null || Session == null || Session.Authorization == null) return;

            objective.text = Session.Failed ? "行动失败 / 被安保捕获"
                : Session.Completed ? "任务完成 / 抵达出口"
                : !Session.Authorization.Connected ? "当前目标 / 接入维护终端"
                : Session.DataRead ? "当前目标 / 前往出口"
                : Session.Network == null ? "当前目标 / 穿过门禁，读取审计数据"
                : Session.Network.IsIsolated ? "当前目标 / 保持网络隔离，按住 E 读取审计数据"
                : "当前目标 / 开门通过，在中继旁切断网络";

            RefreshTokens();
            RefreshTacticalPanel();
            RefreshModals();

            if (notice != null) notice.text = Session.Notice;
            RefreshVisibility();
        }

        private void RefreshTokens()
        {
            int capacity = Session.Authorization.Capacity;
            int occupied = Session.Authorization.OccupiedCount;
            int free = Mathf.Max(0, capacity - occupied);
            bool anyReleasing = false;

            if (tokenSlots != null)
            {
                for (int i = 0; i < tokenSlots.Length; i++)
                {
                    if (tokenSlots[i] == null) continue;
                    bool show = i < capacity;
                    SetVisible(tokenSlots[i].gameObject, show);
                    if (!show) continue;

                    if (i < occupied)
                    {
                        IAuthorizableDevice owner = Session.Authorization.GetOwner(i);
                        bool releasing = owner.AuthorizationState == AuthorizationState.Releasing;
                        anyReleasing |= releasing;
                        if (Skin != null)
                            tokenSlots[i].sprite = releasing ? Skin.TokenReleasing : Skin.TokenOccupied;
                        else if (Art != null && Art.Hud.Length > 2)
                            tokenSlots[i].sprite = Art.Hud[2];
                    }
                    else
                    {
                        if (Skin != null) tokenSlots[i].sprite = Skin.TokenEmpty;
                        else if (Art != null && Art.Hud.Length > 1) tokenSlots[i].sprite = Art.Hud[1];
                    }
                }
            }

            if (tokenHeader != null)
            {
                tokenHeader.text = usingPrefabViews
                    ? $"授权令牌  {free} / {capacity} 空闲"
                    : $"令牌  {free} / {capacity} 空闲";
                tokenHeader.color = anyReleasing || free == 0 ? UiV2Palette.ReleasingAmber : UiV2Palette.Cyan;
            }

            if (tokenDetail != null)
            {
                if (occupied == 0)
                {
                    tokenDetail.text = Session.Authorization.Connected ? "所有通道就绪" : "待接入维护网络";
                    tokenDetail.color = UiV2Palette.Muted;
                }
                else
                {
                    var sb = new StringBuilder();
                    for (int i = 0; i < occupied; i++)
                    {
                        if (i > 0) sb.Append(" · ");
                        IAuthorizableDevice owner = Session.Authorization.GetOwner(i);
                        bool releasing = owner.AuthorizationState == AuthorizationState.Releasing;
                        sb.Append(releasing ? $"{owner.DisplayName} 释放中" : $"已占用：{owner.DisplayName}");
                    }
                    tokenDetail.text = sb.ToString();
                    tokenDetail.color = anyReleasing ? UiV2Palette.ReleasingAmber : UiV2Palette.Ink;
                }
            }
        }

        private void RefreshTacticalPanel()
        {
            if (selected == null) selected = Session.SecurityCamera;

            if (usingPrefabViews && TacticalView != null)
            {
                if (TacticalView.TitleText != null)
                    TacticalView.TitleText.text = Session.Network != null ? "维护网络 / 设备授权" : "权限迷城 / 设备授权";
                if (mode != null)
                {
                    mode.text = Session.Authorization.Connected ? "网关在线" : "尚未接入";
                    mode.color = Session.Authorization.Connected ? UiV2Palette.Cyan : UiV2Palette.ReleasingAmber;
                }

                RefreshDeviceCard(TacticalView.CameraCard, Session.SecurityCamera, selected == Session.SecurityCamera);
                RefreshDeviceCard(TacticalView.DoorCard, Session.Door, selected == Session.Door);

                if (TacticalView.DetailTitleText != null)
                    TacticalView.DetailTitleText.text = "当前选择：" + selected.DisplayName;
                if (detail != null)
                    detail.text = BuildPrimaryDetailLine(selected);
                if (detailWarning != null)
                {
                    string warning = BuildContextWarningLine(selected);
                    detailWarning.text = warning;
                    SetVisible(detailWarning.gameObject, !string.IsNullOrEmpty(warning));
                }
            }
            else
            {
                if (cameraStatus != null) cameraStatus.text = DeviceStatus(Session.SecurityCamera);
                if (doorStatus != null)
                    doorStatus.text = DeviceStatus(Session.Door) + (Session.Door.LockRemaining > 0f ? "  " + Mathf.CeilToInt(Session.Door.LockRemaining) + " 秒" : "");
                if (mode != null)
                    mode.text = Session.Authorization.Connected ? "网关在线 · 世界已暂停" : "维护网络尚未接入 · 世界已暂停";
                if (detail != null)
                    detail.text = "当前选择：" + selected.DisplayName + "\n" + DeviceStatus(selected);
            }

            bool canGrant = !Session.Ended;
            bool canRevoke = !Session.Ended;
            if (Session.Network != null)
            {
                canGrant &= Session.Authorization.Connected
                    && Session.Network.EvaluateAuthorization(selected) == AuthorizationResult.Success
                    && selected.CanAuthorize
                    && !Session.Authorization.Owns(selected)
                    && Session.Authorization.OccupiedCount < Session.Authorization.Capacity;
                canRevoke &= Session.Authorization.Owns(selected)
                    && selected.AuthorizationState == AuthorizationState.Authorized;
            }
            if (grant != null) grant.interactable = canGrant;
            if (revoke != null) revoke.interactable = canRevoke;

            if (usingPrefabViews && TacticalView != null)
            {
                if (TacticalView.GrantLabel != null)
                    TacticalView.GrantLabel.color = canGrant ? UiV2Palette.Ink : UiV2Palette.OfflineGray;
                if (TacticalView.RevokeLabel != null)
                    TacticalView.RevokeLabel.color = canRevoke ? UiV2Palette.Ink : UiV2Palette.OfflineGray;
            }
        }

        private void RefreshDeviceCard(TacticalDeviceCardView card, AuthorizableDevice device, bool isSelected)
        {
            if (card == null || device == null) return;
            bool readOnly = Session.Network != null && Session.Network.EvaluateAuthorization(device) == AuthorizationResult.ReadOnly;
            bool offline = Session.Network != null && Session.Network.EvaluateAuthorization(device) == AuthorizationResult.Offline;
            bool owned = Session.Authorization.Owns(device);
            bool releasing = device.AuthorizationState == AuthorizationState.Releasing;

            if (card.TitleText != null)
                card.TitleText.text = readOnly ? $"{device.DisplayName}（只读设备）" : $"{device.DisplayName}（可授权设备）";

            if (card.StatusText != null)
            {
                string lockSuffix = device == Session.Door && Session.Door.LockRemaining > 0f
                    ? $"  封锁 {Mathf.CeilToInt(Session.Door.LockRemaining)} 秒"
                    : "";
                card.StatusText.text = "状态：" + DeviceStatus(device) + lockSuffix;
                card.StatusText.color = offline ? UiV2Palette.OfflineGray
                    : releasing ? UiV2Palette.ReleasingAmber
                    : isSelected ? UiV2Palette.Ink : UiV2Palette.Muted;
            }

            if (card.BadgeText != null)
            {
                if (readOnly)
                {
                    card.BadgeText.text = "不可接管";
                    card.BadgeText.color = UiV2Palette.Muted;
                }
                else if (offline)
                {
                    card.BadgeText.text = "离线";
                    card.BadgeText.color = UiV2Palette.OfflineGray;
                }
                else if (releasing)
                {
                    card.BadgeText.text = "释放中";
                    card.BadgeText.color = UiV2Palette.ReleasingAmber;
                }
                else if (owned)
                {
                    int ch = FindChannelNumber(device);
                    card.BadgeText.text = ch > 0 ? $"通道 #{ch}" : "已授权";
                    card.BadgeText.color = UiV2Palette.Cyan;
                }
                else
                {
                    card.BadgeText.text = "待命";
                    card.BadgeText.color = UiV2Palette.Muted;
                }
            }

            if (card.Background != null && Skin != null)
            {
                card.Background.sprite = isSelected
                    ? (readOnly || offline ? Skin.ButtonHover : Skin.ButtonPrimaryCyan)
                    : Skin.ButtonNormal;
                card.Background.color = Color.white;
            }
        }

        private string BuildPrimaryDetailLine(AuthorizableDevice device)
        {
            if (device == null) return "";
            int channel = FindChannelNumber(device);
            if (channel > 0)
            {
                string extra = device == Session.Door
                    ? $"（关门安全耗时 {Session.Settings.DoorDuration:0.##} 秒）"
                    : "";
                return $"• 占用授权通道 #{channel}{extra}\n• {DeviceStatus(device)}";
            }
            return "• " + DeviceStatus(device);
        }

        private string BuildContextWarningLine(AuthorizableDevice device)
        {
            if (Session.Network == null || device == null) return "";
            if (device == Session.Door)
            {
                return Session.Network.RelayConnected
                    ? "• 若断开中继 J1，本设备将立即失联并安全关闭"
                    : "• 中继 J1 已断开，需在中继旁重新接通后方可申请授权";
            }
            if (device == Session.SecurityCamera)
            {
                return Session.Network.RelayConnected
                    ? "• 只读设备无法接管，可断开中继 J1 阻断警报上传"
                    : "• 网络隔离已生效，摄像头仍会本地监视但无法上传警报";
            }
            return "";
        }

        private int FindChannelNumber(IAuthorizableDevice device)
        {
            if (Session == null || Session.Authorization == null || device == null) return 0;
            for (int i = 0; i < Session.Authorization.OccupiedCount; i++)
                if (ReferenceEquals(Session.Authorization.GetOwner(i), device)) return i + 1;
            return 0;
        }

        private void RefreshModals()
        {
            if (completedPanel != null) completedPanel.SetActive(Session.Completed);
            if (failedPanel != null) failedPanel.SetActive(Session.Failed);
            if (!usingPrefabViews || ModalsView == null) return;

            if (Session.Completed)
            {
                if (ModalsView.SuccessTitleText != null)
                    ModalsView.SuccessTitleText.text = "AUDIT COMPLETE / 审计数据已取得";
                if (ModalsView.SuccessBodyText != null)
                {
                    ModalsView.SuccessBodyText.text = Session.Network == null
                        ? "你已完成：摄像头 → 安全凹室 → 门禁\n同一枚令牌，分时控制不同设备。"
                        : "你已完成：接入 → 开门 → 隔离 → 读取 → 撤离\n切断警报通路，同时承担设备失联的代价。";
                }
                if (ModalsView.SuccessStatsText != null)
                {
                    ModalsView.SuccessStatsText.text =
                        $"完成用时：{FormatTime(Session.ElapsedTime)}（暂停思考 {FormatTime(Session.PausedThinkingTime)}）\n" +
                        $"本地暴露：{Session.LocalExposureCount} 次    中央警报：{Session.CentralAlarmCount} 次    重试次数：{Session.RetryCount} 次";
                }
                bool hasNext = Session.HasNextLevel;
                if (ModalsView.NextLevelButton != null)
                    ModalsView.NextLevelButton.gameObject.SetActive(hasNext);
                if (ModalsView.ReplayButton != null)
                {
                    var replayRect = (RectTransform)ModalsView.ReplayButton.transform;
                    replayRect.anchoredPosition = hasNext ? new Vector2(146f, 66f) : new Vector2(0f, 66f);
                }
            }

            if (Session.Failed)
            {
                if (ModalsView.FailedTitleText != null)
                    ModalsView.FailedTitleText.text = "ACTION FAILED / 行动失败 · 已被捕获";
                if (ModalsView.FailedBodyText != null)
                    ModalsView.FailedBodyText.text = "安保机器人已近身确认目标。\n利用墙体脱离视线；网络隔离不能阻止直接追捕。";
                if (ModalsView.FailedTipTitleText != null)
                    ModalsView.FailedTipTitleText.text = "建议排查方向：";
                if (ModalsView.FailedTipBodyText != null)
                {
                    ModalsView.FailedTipBodyText.text = Session.Network == null
                        ? "• 优先用令牌暂停摄像头或借安全凹室阻断视线，避开安保追捕"
                        : "• 利用中继安全区遮挡墙脱离安保视线；断网可阻断警报，但仍需避开机器人直接目击";
                }
                if (ModalsView.CheckpointButton != null)
                    ModalsView.CheckpointButton.gameObject.SetActive(false);
                if (ModalsView.RetryButton != null)
                {
                    var retryRect = (RectTransform)ModalsView.RetryButton.transform;
                    retryRect.anchoredPosition = new Vector2(0f, 66f);
                }
            }
        }

        private static string FormatTime(float seconds)
        {
            int total = Mathf.Max(0, Mathf.FloorToInt(seconds));
            return $"{total / 60:00}:{total % 60:00}";
        }

        private string DeviceStatus(AuthorizableDevice device)
        {
            if (Session.Network != null)
            {
                AuthorizationResult eligibility = Session.Network.EvaluateAuthorization(device);
                if (eligibility == AuthorizationResult.ReadOnly)
                    return Session.Network.IsIsolated ? "只读 · 本地监视，网络隔离" : "只读 · 监视运行，警报可上传";
                if (eligibility == AuthorizationResult.Offline) return "网络离线 · " + device.StatusText;
            }
            if (!Session.Pause.IsPaused || device != Session.Door) return device.StatusText;
            switch (Session.Door.Mechanism.State)
            {
                case DoorState.Opening: return "已授权 · 等待恢复后开启";
                case DoorState.Closing: return "等待恢复后关闭 · 令牌仍占用";
                case DoorState.WaitingToClose: return "门口有人 · 恢复并离开后关闭";
                default: return device.StatusText;
            }
        }

        private void BuildLegacyFallback()
        {
            var canvas = GetComponent<Canvas>();
            if (canvas == null) canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = GetComponent<CanvasScaler>();
            if (scaler == null) scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.matchWidthOrHeight = 0.5f;
            if (GetComponent<GraphicRaycaster>() == null) gameObject.AddComponent<GraphicRaycaster>();
            if (GetComponentInChildren<EventSystem>(true) == null && EventSystem.current == null)
            {
                var events = new GameObject("界面输入", typeof(EventSystem), typeof(InputSystemUIInputModule));
                events.transform.SetParent(transform, false);
            }

            RectTransform top = Panel(transform, "顶部信息", Vector2.up, Vector2.up, new Vector2(18f, -14f), new Vector2(700f, 44f));
            top.GetComponent<Image>().color = CompactPanelColor;
            objective = Label(top, "", new Vector2(12f, -8f), new Vector2(676f, 28f), 20, UiV2Palette.Ink);
            RectTransform tokens = Panel(transform, "令牌状态", Vector2.one, Vector2.one, new Vector2(-18f, -14f), new Vector2(276f, 44f));
            tokens.pivot = Vector2.one;
            tokens.GetComponent<Image>().color = CompactPanelColor;
            tokenHeader = Label(tokens, "", new Vector2(12f, -9f), new Vector2(252f, 26f), 18, UiV2Palette.Cyan);
            if (Art != null && Session.Network != null)
            {
                tokenHeader.rectTransform.anchoredPosition = new Vector2(76f, -9f);
                tokenHeader.rectTransform.sizeDelta = new Vector2(190f, 26f);
                tokenSlots = new Image[Session.Network.Settings.TokenCapacity];
                for (int i = 0; i < tokenSlots.Length; i++)
                {
                    var slot = Panel(tokens, "授权令牌 " + i, Vector2.up, Vector2.up,
                        new Vector2(12f + i * 28f, -10f), new Vector2(24f, 24f));
                    tokenSlots[i] = slot.GetComponent<Image>();
                    tokenSlots[i].type = Image.Type.Simple;
                    tokenSlots[i].color = Color.white;
                    tokenSlots[i].raycastTarget = false;
                }
            }

            hintPanel = Panel(transform, "底部提示", Vector2.zero, Vector2.zero, new Vector2(18f, 42f), new Vector2(850f, 40f));
            hintPanel.pivot = Vector2.zero;
            hintPanel.GetComponent<Image>().color = CompactPanelColor;
            prompt = Label(hintPanel, "", new Vector2(12f, -8f), new Vector2(826f, 24f), 18, UiV2Palette.Cyan);
            notice = Label(hintPanel, "", new Vector2(12f, -34f), new Vector2(826f, 24f), 16, UiV2Palette.Ink);
            Text controls = Label(transform, "WASD 移动    Shift 潜行    E 交互 / 按住读取    Tab 战术暂停", Vector2.zero, new Vector2(740f, 22f), 14, UiV2Palette.Muted);
            controls.rectTransform.anchorMin = controls.rectTransform.anchorMax = Vector2.zero;
            controls.rectTransform.pivot = Vector2.zero;
            controls.rectTransform.anchoredPosition = new Vector2(24f, 10f);

            RectTransform meters = Panel(transform, "进度", Vector2.up, Vector2.up, new Vector2(18f, -70f), new Vector2(220f, 102f));
            meters.GetComponent<Image>().enabled = false;
            detectionRow = Panel(meters, "发现度", Vector2.up, Vector2.up, Vector2.zero, new Vector2(220f, 48f));
            detectionText = Label(detectionRow, "", new Vector2(12f, -5f), new Vector2(196f, 22f), 16, UiV2Palette.Ink);
            detectionFill = Progress(detectionRow, new Vector2(12f, -29f), UiV2Palette.AlertRed, 196f);
            readRow = Panel(meters, "读取进度", Vector2.up, Vector2.up, Vector2.zero, new Vector2(220f, 48f));
            readText = Label(readRow, "", new Vector2(12f, -5f), new Vector2(196f, 22f), 16, UiV2Palette.Ink);
            readFill = Progress(readRow, new Vector2(12f, -29f), UiV2Palette.Cyan, 196f);

            RectTransform tactical = Panel(transform, "战术设备面板", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -84f), new Vector2(350f, 604f));
            tactical.pivot = new Vector2(1f, 1f);
            tacticalPanel = tactical.gameObject;
            Label(tactical, "权限迷城 / 设备授权", new Vector2(22f, -18f), new Vector2(310f, 34f), 23, UiV2Palette.Cyan);
            mode = Label(tactical, "", new Vector2(22f, -62f), new Vector2(310f, 25f), 16, UiV2Palette.Muted);
            Button cameraButton = Button(tactical, "选择摄像头 C1", new Vector2(22f, -107f), new Vector2(306f, 44f));
            cameraButton.onClick.AddListener(() => SelectDevice(Session.SecurityCamera));
            cameraStatus = Label(tactical, "", new Vector2(26f, -156f), new Vector2(300f, 28f), 16, UiV2Palette.Ink);
            Button doorButton = Button(tactical, "选择门禁 D1", new Vector2(22f, -199f), new Vector2(306f, 44f));
            doorButton.onClick.AddListener(() => SelectDevice(Session.Door));
            doorStatus = Label(tactical, "", new Vector2(26f, -249f), new Vector2(300f, 48f), 16, UiV2Palette.Ink);
            detail = Label(tactical, "", new Vector2(22f, -310f), new Vector2(306f, 58f), 17, UiV2Palette.Cyan);
            grant = Button(tactical, "分配令牌", new Vector2(22f, -391f), new Vector2(145f, 44f));
            revoke = Button(tactical, "撤销授权", new Vector2(183f, -391f), new Vector2(145f, 44f));
            grant.onClick.AddListener(() => Session.Request(selected));
            revoke.onClick.AddListener(() => Session.Revoke(selected));
            Button resume = Button(tactical, "恢复时间并执行（Tab）", new Vector2(22f, -447f), new Vector2(306f, 48f));
            resume.onClick.AddListener(() => Session.Pause.SetPaused(false));
            Label(tactical, "开关门会在恢复时间后执行", new Vector2(22f, -512f), new Vector2(306f, 22f), 14, UiV2Palette.Muted);
            Button restart = Button(tactical, "重新开始", new Vector2(22f, -550f), new Vector2(306f, 36f));
            restart.onClick.AddListener(Session.Restart);
            selected = Session.SecurityCamera;
            tacticalPanel.SetActive(false);

            RectTransform complete = Panel(transform, "通关面板", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(620f, 290f));
            complete.pivot = new Vector2(0.5f, 0.5f);
            completedPanel = complete.gameObject;
            Label(complete, "审计数据已取得", new Vector2(38f, -30f), new Vector2(550f, 48f), 32, UiV2Palette.Cyan);
            Label(complete, Session.Network == null ? "你已完成：摄像头 → 安全凹室 → 门禁\n同一枚令牌，分时控制不同设备。" :
                "你已完成：接入 → 开门 → 隔离 → 读取 → 撤离\n切断警报通路，同时承担设备失联的代价。", new Vector2(38f, -103f), new Vector2(550f, 80f), 21, UiV2Palette.Ink);
            Button again = Button(complete, "重新试玩", new Vector2(38f, -216f), new Vector2(544f, 46f));
            again.onClick.AddListener(Session.Restart);
            completedPanel.SetActive(false);

            RectTransform failure = Panel(transform, "失败面板", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(620f, 290f));
            failure.pivot = new Vector2(0.5f, 0.5f);
            failedPanel = failure.gameObject;
            Label(failure, "行动失败 / 已被捕获", new Vector2(38f, -30f), new Vector2(550f, 48f), 32, UiV2Palette.AlertRed);
            Label(failure, "安保机器人已近身确认目标。\n利用墙体脱离视线；断网不能阻止直接追捕。", new Vector2(38f, -103f), new Vector2(550f, 80f), 21, UiV2Palette.Ink);
            Button retry = Button(failure, "重新开始本关", new Vector2(38f, -216f), new Vector2(544f, 46f));
            retry.onClick.AddListener(Session.Restart);
            failedPanel.SetActive(false);
        }

        private RectTransform Panel(Transform parent, string title, Vector2 min, Vector2 max, Vector2 position, Vector2 size)
        {
            var go = new GameObject(title, typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            go.GetComponent<Image>().color = new Color(0.035f, 0.065f, 0.09f, 0.96f);
            go.GetComponent<Image>().raycastTarget = false;
            return rect;
        }

        private Text Label(Transform parent, string value, Vector2 position, Vector2 size, int fontSize, Color color)
        {
            var go = new GameObject("文字", typeof(RectTransform), typeof(Text));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            Text text = go.GetComponent<Text>();
            text.font = font;
            text.fontSize = fontSize;
            text.color = color;
            text.text = value;
            text.raycastTarget = false;
            text.supportRichText = false;
            return text;
        }

        private Button Button(Transform parent, string title, Vector2 position, Vector2 size)
        {
            RectTransform rect = Panel(parent, title, Vector2.up, Vector2.up, position, size);
            rect.GetComponent<Image>().color = new Color(0.09f, 0.23f, 0.29f);
            rect.GetComponent<Image>().raycastTarget = true;
            Button button = rect.gameObject.AddComponent<Button>();
            Text caption = Label(rect, title, Vector2.zero, size, 18, UiV2Palette.Ink);
            caption.alignment = TextAnchor.MiddleCenter;
            return button;
        }

        private Image Progress(Transform parent, Vector2 position, Color color, float width)
        {
            RectTransform background = Panel(parent, "进度条", Vector2.up, Vector2.up, position, new Vector2(width, 7f));
            background.GetComponent<Image>().color = new Color(0.13f, 0.2f, 0.24f);
            RectTransform fill = Panel(background, "填充", Vector2.up, Vector2.up, Vector2.zero, new Vector2(width, 7f));
            Image image = fill.GetComponent<Image>();
            image.color = color;
            image.sprite = UiSprite;
            image.type = Image.Type.Filled;
            image.fillMethod = Image.FillMethod.Horizontal;
            image.fillAmount = 0f;
            image.raycastTarget = false;
            return image;
        }
    }
}
