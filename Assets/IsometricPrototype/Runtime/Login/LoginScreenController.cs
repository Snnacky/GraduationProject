using System;
using System.Collections;
using AccessMaze;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace IsometricPrototype.Login
{
    [Serializable]
    public sealed class LoginMenuButtonView
    {
        public UnityEngine.UI.Button Button;
        public UnityEngine.UI.Image Background;
        public UnityEngine.UI.Image FocusStripe;
        public UnityEngine.UI.Text IndexText;
        public UnityEngine.UI.Text TitleText;
        public UnityEngine.UI.Text TagText;
        public LoginPointerHoverNotifier HoverNotifier;
    }

    [Serializable]
    public sealed class LoginSectorCardView
    {
        public string SectorId;
        public UnityEngine.UI.Button Button;
        public UnityEngine.UI.Image Background;
        public UnityEngine.UI.Image BorderHighlight;
        public UnityEngine.UI.Text CodeText;
        public UnityEngine.UI.Text BadgeText;
        public UnityEngine.UI.Image BadgeBackground;
        public UnityEngine.UI.Text NameText;
        public UnityEngine.UI.Text MechanicsText;
    }

    [Serializable]
    public sealed class LoginSegmentedButtonView
    {
        public UnityEngine.UI.Button Button;
        public UnityEngine.UI.Image Background;
        public UnityEngine.UI.Text Label;
    }

    /// <summary>
    /// 《权限迷城》维护终端登录界面主控制器：
    /// 管理两段式入场流程、0.45s 握手校验、左栏 5 项主菜单、右侧 60% 半透明工作区面板、
    /// 全键鼠导航、PlayerPrefs 系统设置持久化、0.4s 异步切场与 UI 音效挂点。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LoginScreenController : MonoBehaviour
    {
        public const float HandshakeDurationSeconds = 0.45f;
        public const float EnterFacilityDurationSeconds = 0.40f;

        [Header("核心依赖与皮肤")]
        [SerializeField] private LoginBackdropDirector backdropDirector;
        [SerializeField] private UiSkinSet uiSkin;
        [SerializeField] private string settingsKeyPrefix = LoginSettingsStore.DefaultKeyPrefix;

        [Header("CCTV 顶栏与全局遮罩")]
        [SerializeField] private UnityEngine.UI.Image vignetteOverlay;
        [SerializeField] private UnityEngine.UI.Image hubScrimOverlay;
        [SerializeField] private UnityEngine.UI.Image recDotImage;
        [SerializeField] private UnityEngine.UI.Text camStatusText;
        [SerializeField] private UnityEngine.UI.Image netPillBackground;
        [SerializeField] private UnityEngine.UI.Text netPillText;
        [SerializeField] private UnityEngine.UI.Text clockText;

        [Header("阶段 1：封锁标题屏")]
        [SerializeField] private CanvasGroup splashGroup;
        [SerializeField] private RectTransform splashContentRect;
        [SerializeField] private UnityEngine.UI.Button splashHitButton;
        [SerializeField] private UnityEngine.UI.Image pressPromptFrame;
        [SerializeField] private UnityEngine.UI.Text pressPromptText;

        [Header("阶段过渡：0.45s 终端握手校验")]
        [SerializeField] private CanvasGroup handshakeGroup;
        [SerializeField] private UnityEngine.UI.Image handshakeProgressFill;
        [SerializeField] private UnityEngine.UI.Text handshakeStatusText;

        [Header("阶段 2：左侧终端主菜单栏")]
        [SerializeField] private CanvasGroup hubRailGroup;
        [SerializeField] private RectTransform hubRailRect;
        [SerializeField] private float hubRailShownX = 36f;
        [SerializeField] private float hubRailHiddenX = -560f;
        [SerializeField] private LoginMenuButtonView[] menuButtons;

        [Header("右侧实景状态小签")]
        [SerializeField] private CanvasGroup liveStatusChipGroup;

        [Header("阶段 2：右侧 60% 半透明工作区面板")]
        [SerializeField] private CanvasGroup workspaceGroup;
        [SerializeField] private RectTransform workspaceRect;
        [SerializeField] private float workspaceShownX = 0f;
        [SerializeField] private float workspaceHiddenOffsetX = 32f;
        [SerializeField] private UnityEngine.UI.Image workspaceFrameImage;
        [SerializeField] private UnityEngine.UI.Image workspaceBackingImage;
        [SerializeField] private UnityEngine.UI.Text workspaceTitleText;
        [SerializeField] private UnityEngine.UI.Text workspaceSubtitleText;
        [SerializeField] private UnityEngine.UI.Button workspaceCloseButton;
        [SerializeField] private GameObject sectorPanelRoot;
        [SerializeField] private GameObject briefingPanelRoot;
        [SerializeField] private GameObject settingsPanelRoot;
        [SerializeField] private GameObject exitPanelRoot;

        [Header("二级面板 02：区域选择")]
        [SerializeField] private LoginSectorCardView[] sectorCards;
        [SerializeField] private UnityEngine.UI.Text sectorDetailTitleText;
        [SerializeField] private UnityEngine.UI.Text sectorDetailDescText;
        [SerializeField] private UnityEngine.UI.Button sectorLaunchButton;
        [SerializeField] private UnityEngine.UI.Image sectorLaunchButtonImage;
        [SerializeField] private UnityEngine.UI.Text sectorLaunchButtonText;

        [Header("二级面板 04：系统设置")]
        [SerializeField] private UnityEngine.UI.Slider masterVolumeSlider;
        [SerializeField] private UnityEngine.UI.Text masterVolumeValueText;
        [SerializeField] private UnityEngine.UI.Slider bgmVolumeSlider;
        [SerializeField] private UnityEngine.UI.Text bgmVolumeValueText;
        [SerializeField] private UnityEngine.UI.Slider sfxVolumeSlider;
        [SerializeField] private UnityEngine.UI.Text sfxVolumeValueText;
        [SerializeField] private LoginSegmentedButtonView[] displayModeButtons;
        [SerializeField] private LoginSegmentedButtonView[] resolutionButtons;
        [SerializeField] private UnityEngine.UI.Button settingsApplyButton;
        [SerializeField] private UnityEngine.UI.Button settingsResetButton;
        [SerializeField] private UnityEngine.UI.Text settingsToastText;

        [Header("二级面板 05：断开连接确认")]
        [SerializeField] private UnityEngine.UI.Button exitCancelButton;
        [SerializeField] private UnityEngine.UI.Button exitConfirmButton;
        [SerializeField] private UnityEngine.UI.Text exitFeedbackText;

        [Header("0.4s 设施接入进度遮罩")]
        [SerializeField] private CanvasGroup enterOverlayGroup;
        [SerializeField] private UnityEngine.UI.Text enterTargetTitleText;
        [SerializeField] private UnityEngine.UI.Text enterLogText;
        [SerializeField] private UnityEngine.UI.Image enterProgressFill;

        [Header("UI 音效挂点（可直接在 Inspector 绑定 AudioClip）")]
        [SerializeField] private AudioSource uiAudioSource;
        [SerializeField] private AudioClip sfxHover;
        [SerializeField] private AudioClip sfxClick;
        [SerializeField] private AudioClip sfxHandshake;
        [SerializeField] private AudioClip sfxPanelOpen;
        [SerializeField] private AudioClip sfxPanelClose;
        [SerializeField] private AudioClip sfxConfirmEnter;
        [SerializeField] private AudioClip sfxWarning;

        private LoginScreenStage currentStage = LoginScreenStage.LockoutSplash;
        private LoginWorkspacePanel activePanel = LoginWorkspacePanel.None;
        private int focusedMenuIndex;
        private string selectedSectorId = LoginSectorCatalog.DefaultPlayableSectorId;
        private LoginSettingsData currentSettings;
        private bool suppressSettingCallbacks;
        private bool isWired;

        private float splashBlend = 1f;
        private float hubRailBlend;
        private float workspaceBlend;
        private float liveChipBlend;
        private float handshakeElapsed;
        private int lastClockSecond = -1;
        private Coroutine enterFacilityCoroutine;

        private static readonly Color SplashVignetteColor = new Color(1f, 1f, 1f, 1f);
        private static readonly Color HubVignetteColor = new Color(1f, 1f, 1f, 0f);

        public LoginScreenStage CurrentStage => currentStage;
        public LoginWorkspacePanel ActivePanel => activePanel;
        public int FocusedMenuIndex => focusedMenuIndex;
        public string SelectedSectorId => selectedSectorId;
        public LoginSettingsData CurrentSettings => currentSettings;

        public event Action<LoginScreenStage> StageChanged;
        public event Action<LoginWorkspacePanel> PanelChanged;

        private void Awake()
        {
            ApplyUnifiedTypography();
            LoadAndApplySettings();
            WireInteractions();
            InitializeVisualStates();
        }

        private void OnEnable()
        {
            UpdateClock(force: true);
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            UpdateClock(force: false);
            UpdateAmbientIndicators();
            UpdateHandshakeProgress(dt);
            UpdateAnimatedTransitions(dt);
            HandleKeyboardInput();
        }

        public void ShowSplash(bool instant = false)
        {
            if (currentStage == LoginScreenStage.EnteringFacility) return;

            activePanel = LoginWorkspacePanel.None;
            currentStage = LoginScreenStage.LockoutSplash;
            handshakeElapsed = 0f;

            if (backdropDirector != null)
                backdropDirector.SetHubFocus(false, instant);

            if (instant)
            {
                splashBlend = 1f;
                hubRailBlend = 0f;
                workspaceBlend = 0f;
                liveChipBlend = 0f;
                ApplyLayoutBlends();
            }

            RefreshTelemetryHeader();
            RefreshMenuButtons();
            RefreshWorkspaceVisibility();
            StageChanged?.Invoke(currentStage);
            PanelChanged?.Invoke(activePanel);
        }

        public void TriggerHandshake()
        {
            if (currentStage != LoginScreenStage.LockoutSplash) return;

            currentStage = LoginScreenStage.Handshake;
            handshakeElapsed = 0f;
            if (handshakeProgressFill != null) handshakeProgressFill.fillAmount = 0f;
            if (handshakeStatusText != null) handshakeStatusText.text = "HANDSHAKE // 正在校验维护终端密钥...";
            SetCanvasGroupState(handshakeGroup, 1f, interactable: false, blocksRaycasts: true);
            PlaySfx(sfxHandshake != null ? sfxHandshake : sfxClick);
            StageChanged?.Invoke(currentStage);
        }

        public void EnterHub(bool instant = false)
        {
            if (currentStage == LoginScreenStage.EnteringFacility) return;

            currentStage = LoginScreenStage.TerminalHub;
            handshakeElapsed = HandshakeDurationSeconds;
            SetCanvasGroupState(handshakeGroup, 0f, interactable: false, blocksRaycasts: false);

            if (backdropDirector != null)
                backdropDirector.SetHubFocus(true, instant);

            if (instant)
            {
                splashBlend = 0f;
                hubRailBlend = 1f;
                liveChipBlend = activePanel == LoginWorkspacePanel.None ? 1f : 0f;
                workspaceBlend = activePanel != LoginWorkspacePanel.None ? 1f : 0f;
                ApplyLayoutBlends();
            }

            RefreshTelemetryHeader();
            RefreshMenuButtons();
            RefreshWorkspaceVisibility();
            StageChanged?.Invoke(currentStage);
        }

        public void SetFocusedMenuIndex(int index, bool playHoverSfx = false)
        {
            if (menuButtons == null || menuButtons.Length == 0) return;
            int count = menuButtons.Length;
            int next = ((index % count) + count) % count;
            if (next == focusedMenuIndex && playHoverSfx) return;

            focusedMenuIndex = next;
            RefreshMenuButtons();
            if (playHoverSfx) PlaySfx(sfxHover);
        }

        public void ActivateMenuItem(int index)
        {
            SetFocusedMenuIndex(index, playHoverSfx: false);
            switch (index)
            {
                case 0:
                    LaunchDefaultOrLastSector();
                    break;
                case 1:
                    TogglePanel(LoginWorkspacePanel.SectorSelect);
                    break;
                case 2:
                    TogglePanel(LoginWorkspacePanel.OpsBriefing);
                    break;
                case 3:
                    TogglePanel(LoginWorkspacePanel.SystemSettings);
                    break;
                case 4:
                    TogglePanel(LoginWorkspacePanel.ExitConfirm);
                    break;
            }
        }

        public void TogglePanel(LoginWorkspacePanel panel)
        {
            if (panel == LoginWorkspacePanel.None)
            {
                CloseWorkspacePanel();
                return;
            }

            if (currentStage != LoginScreenStage.TerminalHub)
                EnterHub(instant: true);

            if (activePanel == panel)
            {
                CloseWorkspacePanel();
                return;
            }

            OpenPanel(panel);
        }

        public void OpenPanel(LoginWorkspacePanel panel)
        {
            if (currentStage == LoginScreenStage.EnteringFacility) return;
            if (panel == LoginWorkspacePanel.None)
            {
                CloseWorkspacePanel();
                return;
            }

            if (currentStage != LoginScreenStage.TerminalHub)
                EnterHub(instant: true);

            activePanel = panel;
            switch (panel)
            {
                case LoginWorkspacePanel.SectorSelect:
                    focusedMenuIndex = 1;
                    RefreshSectorPanel();
                    break;
                case LoginWorkspacePanel.OpsBriefing:
                    focusedMenuIndex = 2;
                    break;
                case LoginWorkspacePanel.SystemSettings:
                    focusedMenuIndex = 3;
                    SyncSettingsControls();
                    break;
                case LoginWorkspacePanel.ExitConfirm:
                    focusedMenuIndex = 4;
                    if (exitFeedbackText != null) exitFeedbackText.text = string.Empty;
                    break;
            }

            RefreshWorkspaceHeaderAndTheme();
            RefreshWorkspaceVisibility();
            RefreshMenuButtons();
            PlaySfx(panel == LoginWorkspacePanel.ExitConfirm
                ? (sfxWarning != null ? sfxWarning : sfxPanelOpen)
                : (sfxPanelOpen != null ? sfxPanelOpen : sfxClick));
            PanelChanged?.Invoke(activePanel);
        }

        public void CloseWorkspacePanel()
        {
            if (activePanel == LoginWorkspacePanel.None) return;

            activePanel = LoginWorkspacePanel.None;
            RefreshWorkspaceVisibility();
            RefreshMenuButtons();
            PlaySfx(sfxPanelClose != null ? sfxPanelClose : sfxClick);
            PanelChanged?.Invoke(activePanel);
        }

        public void SelectSector(string sectorId)
        {
            LoginSectorInfo sector = LoginSectorCatalog.FindSector(sectorId);
            selectedSectorId = sector.Id;
            RefreshSectorPanel();
            PlaySfx(sfxClick);
        }

        public void LaunchDefaultOrLastSector()
        {
            string targetId = currentSettings.HasSavedProgress
                ? currentSettings.LastSectorId
                : LoginSectorCatalog.DefaultPlayableSectorId;
            LoginSectorInfo sector = LoginSectorCatalog.FindSector(targetId);
            if (!sector.IsPlayable)
                sector = LoginSectorCatalog.FindSector(LoginSectorCatalog.DefaultPlayableSectorId);

            LaunchSector(sector);
        }

        public void LaunchSelectedSector()
        {
            LoginSectorInfo sector = LoginSectorCatalog.FindSector(selectedSectorId);
            if (!sector.IsPlayable)
            {
                PlaySfx(sfxWarning);
                return;
            }

            LaunchSector(sector);
        }

        public void ApplyCurrentSettings(bool showToast = true)
        {
            currentSettings = LoginSettingsStore.Save(currentSettings, settingsKeyPrefix);
            LoginSettingsStore.ApplyAll(currentSettings);
            SyncSettingsControls();
            if (showToast && settingsToastText != null)
            {
                LoginResolutionOption res = LoginSettingsStore.ResolutionOptions[currentSettings.ResolutionIndex];
                string disp = LoginSettingsStore.DisplayModeLabels[(int)currentSettings.DisplayMode];
                settingsToastText.text = $"已应用并保存：{res.Label} · {disp} · 主音量 {currentSettings.MasterVolume}%";
            }
            PlaySfx(sfxClick);
        }

        public void ResetSettingsToDefaults()
        {
            currentSettings = LoginSettingsStore.ResetToDefaults(settingsKeyPrefix, preserveProgress: true);
            LoginSettingsStore.ApplyAll(currentSettings);
            SyncSettingsControls();
            if (settingsToastText != null)
                settingsToastText.text = "已恢复默认配置并同步保存";
            PlaySfx(sfxClick);
        }

        public void ConfirmDisconnect()
        {
            PlaySfx(sfxWarning != null ? sfxWarning : sfxClick);
            LoginSettingsStore.Save(currentSettings, settingsKeyPrefix);
            if (exitFeedbackText != null)
                exitFeedbackText.text = "正在断开维护终端连接...";

#if UNITY_EDITOR
            if (UnityEditor.EditorApplication.isPlaying)
            {
                UnityEditor.EditorApplication.isPlaying = false;
            }
#else
            Application.Quit();
#endif
        }

        private void LaunchSector(LoginSectorInfo sector)
        {
            if (sector == null || !sector.IsPlayable || currentStage == LoginScreenStage.EnteringFacility)
                return;

            currentStage = LoginScreenStage.EnteringFacility;
            currentSettings.LastSectorId = sector.Id;
            LoginSettingsStore.SaveLastSector(sector.Id, settingsKeyPrefix);
            PlaySfx(sfxConfirmEnter != null ? sfxConfirmEnter : sfxClick);
            StageChanged?.Invoke(currentStage);

            if (Application.isPlaying)
            {
                if (enterFacilityCoroutine != null) StopCoroutine(enterFacilityCoroutine);
                enterFacilityCoroutine = StartCoroutine(EnterFacilityRoutine(sector));
            }
        }

        private IEnumerator EnterFacilityRoutine(LoginSectorInfo sector)
        {
            if (enterTargetTitleText != null)
                enterTargetTitleText.text = $"正在接入 {sector.Id} · {sector.Name}";
            if (enterProgressFill != null)
                enterProgressFill.fillAmount = 0f;
            SetCanvasGroupState(enterOverlayGroup, 1f, interactable: true, blocksRaycasts: true);

            string targetScene = string.IsNullOrEmpty(sector.TargetSceneName)
                ? LoginSectorCatalog.DemoSceneName
                : sector.TargetSceneName;

            float elapsed = 0f;
            while (elapsed < EnterFacilityDurationSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(elapsed / EnterFacilityDurationSeconds);
                if (enterProgressFill != null) enterProgressFill.fillAmount = p;
                if (enterLogText != null)
                {
                    if (p < 0.35f)
                        enterLogText.text = "[0.05s] 校验本地维护密钥 ... PASS";
                    else if (p < 0.72f)
                        enterLogText.text = "[0.05s] 校验本地维护密钥 ... PASS\n[0.20s] 建立运维网关通道 ... LINKED";
                    else
                        enterLogText.text = $"[0.05s] 校验本地维护密钥 ... PASS\n[0.20s] 建立运维网关通道 ... LINKED\n[0.40s] 异步载入 {targetScene}.unity ...";
                }
                yield return null;
            }

            if (enterProgressFill != null) enterProgressFill.fillAmount = 1f;

            if (!Application.CanStreamedLevelBeLoaded(targetScene))
            {
                if (enterLogText != null)
                    enterLogText.text = $"错误：Build Settings 中未注册场景 {targetScene}，请运行 Tools → Setup Login Scene。";
                currentStage = LoginScreenStage.TerminalHub;
                StageChanged?.Invoke(currentStage);
                yield break;
            }

            AsyncOperation loadOp = SceneManager.LoadSceneAsync(targetScene, LoadSceneMode.Single);
            if (loadOp != null)
            {
                while (!loadOp.isDone)
                {
                    yield return null;
                }
            }
        }

        private void ApplyUnifiedTypography()
        {
            Font primaryFont = ProjectTypography.LoadPrimaryFont();
            UnityEngine.UI.Text[] texts = GetComponentsInChildren<UnityEngine.UI.Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                UnityEngine.UI.Text t = texts[i];
                if (t == null) continue;
                t.font = primaryFont;
                t.fontStyle = FontStyle.Normal;
            }
        }

        private void LoadAndApplySettings()
        {
            currentSettings = LoginSettingsStore.Load(settingsKeyPrefix);
            LoginSettingsStore.ApplyAudio(currentSettings);
            if (currentSettings.HasSavedProgress)
            {
                LoginSectorInfo saved = LoginSectorCatalog.FindSector(currentSettings.LastSectorId);
                if (saved != null && saved.IsPlayable) selectedSectorId = saved.Id;
            }
        }

        private void WireInteractions()
        {
            if (isWired) return;
            isWired = true;

            if (splashHitButton != null)
            {
                splashHitButton.onClick.RemoveAllListeners();
                splashHitButton.onClick.AddListener(TriggerHandshake);
            }

            if (menuButtons != null)
            {
                for (int i = 0; i < menuButtons.Length; i++)
                {
                    int index = i;
                    LoginMenuButtonView item = menuButtons[i];
                    if (item == null) continue;
                    if (item.Button != null)
                    {
                        item.Button.onClick.RemoveAllListeners();
                        item.Button.onClick.AddListener(() => ActivateMenuItem(index));
                    }
                    if (item.HoverNotifier != null)
                    {
                        item.HoverNotifier.MenuIndex = index;
                        item.HoverNotifier.OnHovered = idx => SetFocusedMenuIndex(idx, playHoverSfx: true);
                    }
                }
            }

            if (workspaceCloseButton != null)
            {
                workspaceCloseButton.onClick.RemoveAllListeners();
                workspaceCloseButton.onClick.AddListener(CloseWorkspacePanel);
            }

            if (sectorCards != null)
            {
                for (int i = 0; i < sectorCards.Length; i++)
                {
                    LoginSectorCardView card = sectorCards[i];
                    if (card == null || card.Button == null) continue;
                    string sectorId = card.SectorId;
                    card.Button.onClick.RemoveAllListeners();
                    card.Button.onClick.AddListener(() => SelectSector(sectorId));
                }
            }

            if (sectorLaunchButton != null)
            {
                sectorLaunchButton.onClick.RemoveAllListeners();
                sectorLaunchButton.onClick.AddListener(LaunchSelectedSector);
            }

            if (masterVolumeSlider != null)
            {
                masterVolumeSlider.onValueChanged.RemoveAllListeners();
                masterVolumeSlider.onValueChanged.AddListener(OnMasterVolumeChanged);
            }
            if (bgmVolumeSlider != null)
            {
                bgmVolumeSlider.onValueChanged.RemoveAllListeners();
                bgmVolumeSlider.onValueChanged.AddListener(OnBgmVolumeChanged);
            }
            if (sfxVolumeSlider != null)
            {
                sfxVolumeSlider.onValueChanged.RemoveAllListeners();
                sfxVolumeSlider.onValueChanged.AddListener(OnSfxVolumeChanged);
            }

            if (displayModeButtons != null)
            {
                for (int i = 0; i < displayModeButtons.Length; i++)
                {
                    int modeIdx = i;
                    LoginSegmentedButtonView seg = displayModeButtons[i];
                    if (seg == null || seg.Button == null) continue;
                    seg.Button.onClick.RemoveAllListeners();
                    seg.Button.onClick.AddListener(() => OnDisplayModeSelected((LoginDisplayMode)modeIdx));
                }
            }

            if (resolutionButtons != null)
            {
                for (int i = 0; i < resolutionButtons.Length; i++)
                {
                    int resIdx = i;
                    LoginSegmentedButtonView seg = resolutionButtons[i];
                    if (seg == null || seg.Button == null) continue;
                    seg.Button.onClick.RemoveAllListeners();
                    seg.Button.onClick.AddListener(() => OnResolutionSelected(resIdx));
                }
            }

            if (settingsApplyButton != null)
            {
                settingsApplyButton.onClick.RemoveAllListeners();
                settingsApplyButton.onClick.AddListener(() => ApplyCurrentSettings(showToast: true));
            }
            if (settingsResetButton != null)
            {
                settingsResetButton.onClick.RemoveAllListeners();
                settingsResetButton.onClick.AddListener(ResetSettingsToDefaults);
            }

            if (exitCancelButton != null)
            {
                exitCancelButton.onClick.RemoveAllListeners();
                exitCancelButton.onClick.AddListener(CloseWorkspacePanel);
            }
            if (exitConfirmButton != null)
            {
                exitConfirmButton.onClick.RemoveAllListeners();
                exitConfirmButton.onClick.AddListener(ConfirmDisconnect);
            }
        }

        private void InitializeVisualStates()
        {
            SetCanvasGroupState(handshakeGroup, 0f, interactable: false, blocksRaycasts: false);
            SetCanvasGroupState(enterOverlayGroup, 0f, interactable: false, blocksRaycasts: false);
            SyncSettingsControls();
            RefreshSectorPanel();
            ShowSplash(instant: true);
        }

        private void UpdateClock(bool force)
        {
            if (clockText == null) return;
            DateTime now = DateTime.Now;
            if (!force && now.Second == lastClockSecond) return;
            lastClockSecond = now.Second;
            clockText.text = now.ToString("yyyy-MM-dd HH:mm:ss");
        }

        private void UpdateAmbientIndicators()
        {
            float t = Time.unscaledTime;
            if (recDotImage != null)
            {
                Color baseColor = currentStage == LoginScreenStage.TerminalHub
                    ? UiV2Palette.Cyan
                    : UiV2Palette.AlertRed;
                float alpha = 0.35f + 0.65f * (0.5f + 0.5f * Mathf.Sin(t * (Mathf.PI * 2f / 1.4f)));
                recDotImage.color = new Color(baseColor.r, baseColor.g, baseColor.b, alpha);
            }

            if (currentStage == LoginScreenStage.LockoutSplash && pressPromptFrame != null)
            {
                float breath = 0.48f + 0.52f * (0.5f + 0.5f * Mathf.Sin(t * (Mathf.PI * 2f / 2.1f)));
                pressPromptFrame.color = new Color(1f, 1f, 1f, 0.78f + 0.22f * breath);
                if (pressPromptText != null)
                {
                    pressPromptText.color = Color.Lerp(UiV2Palette.Muted, UiV2Palette.Ink, 0.45f + 0.55f * breath);
                }
            }
        }

        private void UpdateHandshakeProgress(float dt)
        {
            if (currentStage != LoginScreenStage.Handshake) return;

            handshakeElapsed += dt;
            float progress = Mathf.Clamp01(handshakeElapsed / HandshakeDurationSeconds);
            if (handshakeProgressFill != null) handshakeProgressFill.fillAmount = progress;
            if (handshakeStatusText != null)
            {
                handshakeStatusText.text = progress < 0.6f
                    ? "HANDSHAKE // 正在校验维护终端密钥..."
                    : "HANDSHAKE // 权限通道校验通过，展开维护终端";
            }

            if (progress >= 1f)
            {
                EnterHub(instant: false);
            }
        }

        private void UpdateAnimatedTransitions(float dt)
        {
            if (dt <= 0f) return;

            float targetSplash = currentStage == LoginScreenStage.LockoutSplash ? 1f : 0f;
            float targetHub = (currentStage == LoginScreenStage.TerminalHub || currentStage == LoginScreenStage.EnteringFacility) ? 1f : 0f;
            float targetWorkspace = (currentStage == LoginScreenStage.TerminalHub && activePanel != LoginWorkspacePanel.None) ? 1f : 0f;
            float targetLiveChip = (currentStage == LoginScreenStage.TerminalHub && activePanel == LoginWorkspacePanel.None) ? 1f : 0f;

            float blendStep = 1f - Mathf.Exp(-11f * dt);
            splashBlend = Mathf.MoveTowards(Mathf.Lerp(splashBlend, targetSplash, blendStep), targetSplash, dt * 0.5f);
            hubRailBlend = Mathf.MoveTowards(Mathf.Lerp(hubRailBlend, targetHub, blendStep), targetHub, dt * 0.5f);
            workspaceBlend = Mathf.MoveTowards(Mathf.Lerp(workspaceBlend, targetWorkspace, blendStep), targetWorkspace, dt * 0.5f);
            liveChipBlend = Mathf.MoveTowards(Mathf.Lerp(liveChipBlend, targetLiveChip, blendStep), targetLiveChip, dt * 0.5f);

            ApplyLayoutBlends();
        }

        private void ApplyLayoutBlends()
        {
            if (splashGroup != null)
            {
                bool splashInteractive = currentStage == LoginScreenStage.LockoutSplash;
                SetCanvasGroupState(splashGroup, splashBlend, splashInteractive, splashInteractive);
            }

            if (splashContentRect != null)
            {
                float inv = 1f - splashBlend;
                splashContentRect.anchoredPosition = new Vector2(-inv * 120f, -32f + inv * 64f);
                float scale = Mathf.Lerp(0.88f, 1f, splashBlend);
                splashContentRect.localScale = new Vector3(scale, scale, 1f);
            }

            if (hubRailGroup != null)
            {
                bool hubInteractive = currentStage == LoginScreenStage.TerminalHub;
                SetCanvasGroupState(hubRailGroup, hubRailBlend, hubInteractive, hubInteractive);
            }

            if (hubRailRect != null)
            {
                float eased = EaseOutCubic(hubRailBlend);
                Vector2 pos = hubRailRect.anchoredPosition;
                pos.x = Mathf.Lerp(hubRailHiddenX, hubRailShownX, eased);
                hubRailRect.anchoredPosition = pos;
            }

            if (workspaceGroup != null)
            {
                bool wsInteractive = currentStage == LoginScreenStage.TerminalHub && activePanel != LoginWorkspacePanel.None;
                SetCanvasGroupState(workspaceGroup, workspaceBlend, wsInteractive, wsInteractive);
            }

            if (workspaceRect != null)
            {
                float eased = EaseOutCubic(workspaceBlend);
                float slideX = Mathf.Lerp(workspaceShownX + workspaceHiddenOffsetX, workspaceShownX, eased);
                Vector2 pos = workspaceRect.anchoredPosition;
                pos.x = slideX;
                workspaceRect.anchoredPosition = pos;
            }

            if (liveStatusChipGroup != null)
            {
                SetCanvasGroupState(liveStatusChipGroup, liveChipBlend, interactable: false, blocksRaycasts: false);
            }

            if (vignetteOverlay != null)
            {
                float splashScrimAlpha = Mathf.Clamp01(1f - hubRailBlend);
                vignetteOverlay.color = new Color(1f, 1f, 1f, splashScrimAlpha);
            }

            if (hubScrimOverlay != null)
            {
                hubScrimOverlay.color = new Color(1f, 1f, 1f, Mathf.Clamp01(hubRailBlend));
            }
        }

        private void HandleKeyboardInput()
        {
            if (currentStage == LoginScreenStage.EnteringFacility) return;

            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;

            if (currentStage == LoginScreenStage.LockoutSplash)
            {
                bool anyKeyPressed = (kb != null && kb.anyKey.wasPressedThisFrame) || Input.anyKeyDown;
                if (anyKeyPressed)
                {
                    TriggerHandshake();
                }
                return;
            }

            if (currentStage == LoginScreenStage.Handshake)
            {
                bool skip = WasConfirmPressed(kb)
                    || WasEscapePressed(kb)
                    || (mouse != null && mouse.leftButton.wasPressedThisFrame);
                if (skip)
                {
                    EnterHub(instant: false);
                }
                return;
            }

            if (currentStage != LoginScreenStage.TerminalHub) return;

            if (WasEscapePressed(kb))
            {
                if (activePanel != LoginWorkspacePanel.None)
                    CloseWorkspacePanel();
                else
                    ShowSplash(instant: false);
                return;
            }

            if (WasDownPressed(kb))
            {
                SetFocusedMenuIndex(focusedMenuIndex + 1, playHoverSfx: true);
                return;
            }

            if (WasUpPressed(kb))
            {
                SetFocusedMenuIndex(focusedMenuIndex - 1, playHoverSfx: true);
                return;
            }

            if (WasConfirmPressed(kb))
            {
                ActivateMenuItem(focusedMenuIndex);
            }
        }

        private void RefreshTelemetryHeader()
        {
            bool inHub = currentStage == LoginScreenStage.TerminalHub || currentStage == LoginScreenStage.EnteringFacility;
            if (camStatusText != null)
                camStatusText.text = inHub ? "LIVE · CAM-00 // TERMINAL LINKED" : "REC · CAM-00 // SEC-LOCKOUT";
            if (netPillText != null)
            {
                netPillText.text = inHub ? "NET: STANDBY" : "NET: ISOLATED";
                netPillText.color = inHub ? UiV2Palette.Cyan : UiV2Palette.ReleasingAmber;
            }
            if (netPillBackground != null)
            {
                Color c = inHub ? UiV2Palette.Cyan : UiV2Palette.ReleasingAmber;
                netPillBackground.color = new Color(c.r, c.g, c.b, 0.16f);
            }
        }

        private void RefreshMenuButtons()
        {
            if (menuButtons == null) return;

            for (int i = 0; i < menuButtons.Length; i++)
            {
                LoginMenuButtonView item = menuButtons[i];
                if (item == null) continue;

                bool isPrimary = i == 0;
                bool isDanger = i == 4;
                bool isFocused = i == focusedMenuIndex;
                bool isActivePanel = (i == 1 && activePanel == LoginWorkspacePanel.SectorSelect)
                    || (i == 2 && activePanel == LoginWorkspacePanel.OpsBriefing)
                    || (i == 3 && activePanel == LoginWorkspacePanel.SystemSettings)
                    || (i == 4 && activePanel == LoginWorkspacePanel.ExitConfirm);

                if (isPrimary && item.TitleText != null)
                {
                    item.TitleText.text = currentSettings.HasSavedProgress ? "继续任务" : "接入设施";
                    if (item.TagText != null)
                    {
                        item.TagText.text = currentSettings.HasSavedProgress
                            ? currentSettings.LastSectorId + " RESUME"
                            : "SEC-03 DEMO";
                    }
                }

                if (item.Background != null)
                {
                    if (uiSkin != null)
                    {
                        if (isDanger && (isActivePanel || isFocused))
                            item.Background.sprite = uiSkin.ButtonDangerRed;
                        else if (isPrimary || isActivePanel)
                            item.Background.sprite = uiSkin.ButtonPrimaryCyan;
                        else if (isFocused)
                            item.Background.sprite = uiSkin.ButtonHover;
                        else
                            item.Background.sprite = uiSkin.ButtonNormal;

                        item.Background.color = isFocused || isActivePanel || isPrimary
                            ? Color.white
                            : new Color(0.92f, 0.96f, 1f, 0.90f);
                    }
                    else
                    {
                        item.Background.color = isDanger && isActivePanel
                            ? UiV2Palette.ModalAlertBase
                            : (isActivePanel || isFocused ? UiV2Palette.PanelSubCard : UiV2Palette.PanelSecondary);
                    }
                }

                if (item.FocusStripe != null)
                {
                    if (isDanger && (isActivePanel || isFocused))
                        item.FocusStripe.color = UiV2Palette.AlertRed;
                    else if (isActivePanel || isFocused)
                        item.FocusStripe.color = UiV2Palette.Cyan;
                    else if (isPrimary)
                        item.FocusStripe.color = new Color(UiV2Palette.Cyan.r, UiV2Palette.Cyan.g, UiV2Palette.Cyan.b, 0.45f);
                    else
                        item.FocusStripe.color = new Color(UiV2Palette.SteelBorder.r, UiV2Palette.SteelBorder.g, UiV2Palette.SteelBorder.b, 0.18f);
                }

                if (item.IndexText != null)
                {
                    item.IndexText.color = isDanger && (isActivePanel || isFocused)
                        ? UiV2Palette.AlertRed
                        : (isPrimary || isActivePanel || isFocused ? UiV2Palette.Cyan : UiV2Palette.Muted);
                }

                if (item.TitleText != null)
                {
                    item.TitleText.color = isDanger && isActivePanel ? new Color32(255, 198, 200, 255) : UiV2Palette.Ink;
                }

                if (item.TagText != null)
                {
                    item.TagText.color = isPrimary
                        ? UiV2Palette.Cyan
                        : (isDanger && (isActivePanel || isFocused) ? UiV2Palette.AlertRed : UiV2Palette.Muted);
                }
            }
        }

        private void RefreshWorkspaceHeaderAndTheme()
        {
            bool isAlert = activePanel == LoginWorkspacePanel.ExitConfirm;

            if (workspaceFrameImage != null && uiSkin != null)
            {
                workspaceFrameImage.sprite = isAlert ? uiSkin.PanelModalAlert : uiSkin.PanelTacticalMain;
                workspaceFrameImage.color = new Color(1f, 1f, 1f, 0.94f);
            }
            if (workspaceBackingImage != null)
            {
                Color baseCol = isAlert ? UiV2Palette.ModalAlertBase : UiV2Palette.PanelBase;
                workspaceBackingImage.color = new Color(baseCol.r, baseCol.g, baseCol.b, isAlert ? 0.92f : 0.88f);
            }

            if (workspaceTitleText != null && workspaceSubtitleText != null)
            {
                switch (activePanel)
                {
                    case LoginWorkspacePanel.SectorSelect:
                        workspaceTitleText.text = "区域选择";
                        workspaceSubtitleText.text = "// FACILITY SECTORS (6)";
                        workspaceSubtitleText.color = UiV2Palette.Cyan;
                        break;
                    case LoginWorkspacePanel.OpsBriefing:
                        workspaceTitleText.text = "操作与规则简报";
                        workspaceSubtitleText.text = "// OPERATOR MANUAL";
                        workspaceSubtitleText.color = UiV2Palette.Cyan;
                        break;
                    case LoginWorkspacePanel.SystemSettings:
                        workspaceTitleText.text = "系统设置";
                        workspaceSubtitleText.text = "// TERMINAL CONFIG";
                        workspaceSubtitleText.color = UiV2Palette.Cyan;
                        break;
                    case LoginWorkspacePanel.ExitConfirm:
                        workspaceTitleText.text = "断开终端连接";
                        workspaceSubtitleText.text = "// CONFIRM DISCONNECT";
                        workspaceSubtitleText.color = UiV2Palette.AlertRed;
                        break;
                }
            }
        }

        private void RefreshWorkspaceVisibility()
        {
            if (sectorPanelRoot != null) sectorPanelRoot.SetActive(activePanel == LoginWorkspacePanel.SectorSelect);
            if (briefingPanelRoot != null) briefingPanelRoot.SetActive(activePanel == LoginWorkspacePanel.OpsBriefing);
            if (settingsPanelRoot != null) settingsPanelRoot.SetActive(activePanel == LoginWorkspacePanel.SystemSettings);
            if (exitPanelRoot != null) exitPanelRoot.SetActive(activePanel == LoginWorkspacePanel.ExitConfirm);
        }

        private void RefreshSectorPanel()
        {
            LoginSectorInfo selected = LoginSectorCatalog.FindSector(selectedSectorId);

            if (sectorCards != null)
            {
                for (int i = 0; i < sectorCards.Length; i++)
                {
                    LoginSectorCardView card = sectorCards[i];
                    if (card == null) continue;
                    LoginSectorInfo info = LoginSectorCatalog.FindSector(card.SectorId);
                    bool isSelected = string.Equals(info.Id, selected.Id, StringComparison.OrdinalIgnoreCase);

                    if (card.Background != null)
                    {
                        if (uiSkin != null)
                        {
                            card.Background.sprite = isSelected
                                ? (info.IsPlayable ? uiSkin.ButtonPrimaryCyan : uiSkin.ButtonHover)
                                : uiSkin.PanelSubCard;
                            card.Background.color = info.IsPlayable || isSelected
                                ? new Color(1f, 1f, 1f, 0.96f)
                                : new Color(0.84f, 0.90f, 0.96f, 0.72f);
                        }
                        else
                        {
                            card.Background.color = isSelected ? UiV2Palette.PanelSubCard : UiV2Palette.PanelSecondary;
                        }
                    }

                    if (card.BorderHighlight != null)
                    {
                        card.BorderHighlight.color = isSelected
                            ? UiV2Palette.Cyan
                            : (info.IsPlayable ? UiV2Palette.AuthorizedBlue : UiV2Palette.InnerLine);
                    }

                    if (card.CodeText != null)
                        card.CodeText.color = isSelected || info.IsPlayable ? UiV2Palette.Cyan : UiV2Palette.Muted;
                    if (card.NameText != null)
                        card.NameText.color = info.IsPlayable || isSelected ? UiV2Palette.Ink : UiV2Palette.Muted;
                    if (card.BadgeText != null)
                        card.BadgeText.color = info.IsPlayable ? UiV2Palette.Cyan : UiV2Palette.Muted;
                    if (card.BadgeBackground != null)
                    {
                        card.BadgeBackground.color = info.IsPlayable
                            ? new Color(UiV2Palette.AuthorizedBlue.r, UiV2Palette.AuthorizedBlue.g, UiV2Palette.AuthorizedBlue.b, 0.24f)
                            : new Color(UiV2Palette.OfflineGray.r, UiV2Palette.OfflineGray.g, UiV2Palette.OfflineGray.b, 0.24f);
                    }
                }
            }

            if (sectorDetailTitleText != null)
                sectorDetailTitleText.text = $"{selected.Id} · {selected.Name}  （{selected.Mechanics}）";
            if (sectorDetailDescText != null)
            {
                sectorDetailDescText.text = selected.IsPlayable
                    ? selected.Description
                    : selected.Description + "  [当前构建版本暂未开放，请体验 SEC-03 2.5D 核心演示关]";
            }

            if (sectorLaunchButton != null)
                sectorLaunchButton.interactable = selected.IsPlayable;
            if (sectorLaunchButtonImage != null && uiSkin != null)
                sectorLaunchButtonImage.sprite = selected.IsPlayable ? uiSkin.ButtonPrimaryCyan : uiSkin.ButtonDisabled;
            if (sectorLaunchButtonText != null)
            {
                sectorLaunchButtonText.text = selected.IsPlayable ? "接入该区域" : "区域封锁中";
                sectorLaunchButtonText.color = selected.IsPlayable ? UiV2Palette.Ink : UiV2Palette.Muted;
            }
        }

        private void SyncSettingsControls()
        {
            suppressSettingCallbacks = true;
            try
            {
                if (masterVolumeSlider != null) masterVolumeSlider.value = currentSettings.MasterVolume;
                if (masterVolumeValueText != null) masterVolumeValueText.text = currentSettings.MasterVolume + "%";

                if (bgmVolumeSlider != null) bgmVolumeSlider.value = currentSettings.BgmVolume;
                if (bgmVolumeValueText != null) bgmVolumeValueText.text = currentSettings.BgmVolume + "%";

                if (sfxVolumeSlider != null) sfxVolumeSlider.value = currentSettings.SfxVolume;
                if (sfxVolumeValueText != null) sfxVolumeValueText.text = currentSettings.SfxVolume + "%";

                RefreshSegmentedButtons(displayModeButtons, (int)currentSettings.DisplayMode);
                RefreshSegmentedButtons(resolutionButtons, currentSettings.ResolutionIndex);
            }
            finally
            {
                suppressSettingCallbacks = false;
            }
        }

        private void RefreshSegmentedButtons(LoginSegmentedButtonView[] group, int activeIndex)
        {
            if (group == null) return;
            for (int i = 0; i < group.Length; i++)
            {
                LoginSegmentedButtonView item = group[i];
                if (item == null) continue;
                bool active = i == activeIndex;
                if (item.Background != null)
                {
                    if (uiSkin != null)
                    {
                        item.Background.sprite = active ? uiSkin.ButtonPrimaryCyan : uiSkin.ButtonNormal;
                        item.Background.color = active ? Color.white : new Color(0.86f, 0.92f, 0.98f, 0.85f);
                    }
                    else
                    {
                        item.Background.color = active ? UiV2Palette.AuthorizedBlue : UiV2Palette.PanelSecondary;
                    }
                }
                if (item.Label != null)
                    item.Label.color = active ? UiV2Palette.Cyan : UiV2Palette.Muted;
            }
        }

        private void OnMasterVolumeChanged(float value)
        {
            if (suppressSettingCallbacks) return;
            currentSettings.MasterVolume = Mathf.RoundToInt(value);
            if (masterVolumeValueText != null) masterVolumeValueText.text = currentSettings.MasterVolume + "%";
            LoginSettingsStore.ApplyAudio(currentSettings);
            LoginSettingsStore.Save(currentSettings, settingsKeyPrefix);
        }

        private void OnBgmVolumeChanged(float value)
        {
            if (suppressSettingCallbacks) return;
            currentSettings.BgmVolume = Mathf.RoundToInt(value);
            if (bgmVolumeValueText != null) bgmVolumeValueText.text = currentSettings.BgmVolume + "%";
            LoginSettingsStore.ApplyAudio(currentSettings);
            LoginSettingsStore.Save(currentSettings, settingsKeyPrefix);
        }

        private void OnSfxVolumeChanged(float value)
        {
            if (suppressSettingCallbacks) return;
            currentSettings.SfxVolume = Mathf.RoundToInt(value);
            if (sfxVolumeValueText != null) sfxVolumeValueText.text = currentSettings.SfxVolume + "%";
            LoginSettingsStore.ApplyAudio(currentSettings);
            LoginSettingsStore.Save(currentSettings, settingsKeyPrefix);
        }

        private void OnDisplayModeSelected(LoginDisplayMode mode)
        {
            currentSettings.DisplayMode = mode;
            ApplyCurrentSettings(showToast: true);
        }

        private void OnResolutionSelected(int index)
        {
            currentSettings.ResolutionIndex = Mathf.Clamp(index, 0, LoginSettingsStore.ResolutionOptions.Length - 1);
            ApplyCurrentSettings(showToast: true);
        }

        private void PlaySfx(AudioClip clip)
        {
            if (clip == null || uiAudioSource == null) return;
            float volume = LoginSettingsStore.GetEffectiveSfxVolume(currentSettings);
            if (volume <= 0.001f) return;
            uiAudioSource.PlayOneShot(clip, volume);
        }

        private static void SetCanvasGroupState(CanvasGroup group, float alpha, bool interactable, bool blocksRaycasts)
        {
            if (group == null) return;
            group.alpha = alpha;
            group.interactable = interactable;
            group.blocksRaycasts = blocksRaycasts;
        }

        private static float EaseOutCubic(float t)
        {
            float clamped = Mathf.Clamp01(t);
            float inv = 1f - clamped;
            return 1f - inv * inv * inv;
        }

        private static bool WasUpPressed(Keyboard kb)
        {
            return (kb != null && (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame))
                || Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow);
        }

        private static bool WasDownPressed(Keyboard kb)
        {
            return (kb != null && (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame))
                || Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow);
        }

        private static bool WasConfirmPressed(Keyboard kb)
        {
            return (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
                || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space);
        }

        private static bool WasEscapePressed(Keyboard kb)
        {
            return (kb != null && kb.escapeKey.wasPressedThisFrame) || Input.GetKeyDown(KeyCode.Escape);
        }
    }
}
