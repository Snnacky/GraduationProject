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
        private Text objective;
        private Text token;
        private Text prompt;
        private Text notice;
        private Text detail;
        private Text cameraStatus;
        private Text doorStatus;
        private Text mode;
        private Text detectionText;
        private Text readText;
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
        private readonly Color ink = new Color(0.83f, 0.91f, 0.94f);
        private readonly Color muted = new Color(0.53f, 0.66f, 0.72f);
        private readonly Color cyan = new Color(0.22f, 0.85f, 0.91f);
        private Image[] tokenSlots;
        private Color CompactPanelColor => Art != null ? new Color(1f, 1f, 1f, 0.78f)
            : new Color(0.035f, 0.065f, 0.09f, 0.78f);

        public bool TacticalVisible => tacticalPanel.activeSelf;

        private void Awake()
        {
            font = ProjectTypography.LoadPrimaryFont();
            Build();
            if (Session.Network != null && Art != null)
                gameObject.AddComponent<NetworkHudPresenter>().Configure(Session, Art, font);
            if (InteractionSettings != null)
            {
                var presenter = GetComponent<InteractionPromptPresenter>();
                if (presenter == null) presenter = gameObject.AddComponent<InteractionPromptPresenter>();
                presenter.Configure(Interactor, InteractionSettings, font, Camera.main);
            }
        }

        private void OnEnable()
        {
            Session.Changed += Refresh;
            Session.Pause.Changed += OnPause;
        }

        private void OnDisable()
        {
            Session.Changed -= Refresh;
            Session.Pause.Changed -= OnPause;
        }

        private void Update()
        {
            string nextPrompt = Session.Pause.IsPaused ? "时间已暂停 · 可分配授权，设备动作将在恢复后执行" : Interactor.Prompt;
            if (previousPrompt != nextPrompt) { previousPrompt = nextPrompt; prompt.text = nextPrompt; }
            int detection = Mathf.RoundToInt(Session.SecurityCamera.Detection * 100f);
            if (detection != previousDetection)
            {
                previousDetection = detection;
                detectionFill.fillAmount = detection / 100f;
                detectionText.text = detection == 0 ? "监视发现度  0%" : "监视发现度  " + detection + "%";
            }
            int read = Mathf.RoundToInt(Session.ReadProgress / Session.Settings.ReadDuration * 100f);
            if (read != previousRead)
            {
                previousRead = read;
                readFill.fillAmount = read / 100f;
                readText.text = Session.DataRead ? "数据读取完成" : "数据读取  " + read + "%";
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
            bool playing = !Session.Pause.IsPaused && !Session.Ended;
            bool showDetection = playing && Session.SecurityCamera.Detection > 0f;
            bool showRead = playing && !Session.DataRead && (Session.ReadProgress > 0f
                || (Interactor.CurrentTarget != null && Interactor.CurrentTarget.Mode == InteractionMode.Hold));
            SetVisible(detectionRow.gameObject, showDetection);
            SetVisible(readRow.gameObject, showRead);
            readRow.anchoredPosition = new Vector2(0f, showDetection ? -54f : 0f);

            bool hasPrompt = !Session.Ended && !string.IsNullOrEmpty(prompt.text);
            bool hasNotice = !Session.Ended && !string.IsNullOrEmpty(notice.text);
            SetVisible(prompt.gameObject, hasPrompt);
            SetVisible(notice.gameObject, hasNotice);
            SetVisible(hintPanel.gameObject, hasPrompt || hasNotice);
            notice.rectTransform.anchoredPosition = new Vector2(12f, hasPrompt ? -34f : -8f);
            hintPanel.sizeDelta = new Vector2(850f, hasPrompt && hasNotice ? 68f : 40f);
        }

        private static void SetVisible(GameObject view, bool visible)
        {
            if (view.activeSelf != visible) view.SetActive(visible);
        }

        private void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();
            var events = new GameObject("界面输入", typeof(EventSystem), typeof(InputSystemUIInputModule));
            events.transform.SetParent(transform, false);

            RectTransform top = Panel(transform, "顶部信息", Vector2.up, Vector2.up, new Vector2(18f, -14f), new Vector2(700f, 44f));
            top.GetComponent<Image>().color = CompactPanelColor;
            objective = Label(top, "", new Vector2(12f, -8f), new Vector2(676f, 28f), 20, ink);
            RectTransform tokens = Panel(transform, "令牌状态", Vector2.one, Vector2.one, new Vector2(-18f, -14f), new Vector2(276f, 44f));
            tokens.pivot = Vector2.one;
            tokens.GetComponent<Image>().color = CompactPanelColor;
            token = Label(tokens, "", new Vector2(12f, -9f), new Vector2(252f, 26f), 18, cyan);
            if (Art != null && Session.Network != null)
            {
                token.rectTransform.anchoredPosition = new Vector2(76f, -9f);
                token.rectTransform.sizeDelta = new Vector2(190f, 26f);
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
            prompt = Label(hintPanel, "", new Vector2(12f, -8f), new Vector2(826f, 24f), 18, cyan);
            notice = Label(hintPanel, "", new Vector2(12f, -34f), new Vector2(826f, 24f), 16, ink);
            Text controls = Label(transform, "WASD 移动    Shift 潜行    E 交互 / 按住读取    Tab 战术暂停", Vector2.zero, new Vector2(740f, 22f), 14, muted);
            controls.rectTransform.anchorMin = controls.rectTransform.anchorMax = Vector2.zero;
            controls.rectTransform.pivot = Vector2.zero;
            controls.rectTransform.anchoredPosition = new Vector2(24f, 10f);

            RectTransform meters = Panel(transform, "进度", Vector2.up, Vector2.up, new Vector2(18f, -70f), new Vector2(220f, 102f));
            meters.GetComponent<Image>().enabled = false;
            detectionRow = Panel(meters, "发现度", Vector2.up, Vector2.up, Vector2.zero, new Vector2(220f, 48f));
            detectionText = Label(detectionRow, "", new Vector2(12f, -5f), new Vector2(196f, 22f), 16, ink);
            detectionFill = Progress(detectionRow, new Vector2(12f, -29f), new Color(1f, 0.38f, 0.26f), 196f);
            readRow = Panel(meters, "读取进度", Vector2.up, Vector2.up, Vector2.zero, new Vector2(220f, 48f));
            readText = Label(readRow, "", new Vector2(12f, -5f), new Vector2(196f, 22f), 16, ink);
            readFill = Progress(readRow, new Vector2(12f, -29f), cyan, 196f);

            RectTransform tactical = Panel(transform, "战术设备面板", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -84f), new Vector2(350f, 604f));
            tactical.pivot = new Vector2(1f, 1f);
            tacticalPanel = tactical.gameObject;
            Label(tactical, "权限迷城 / 设备授权", new Vector2(22f, -18f), new Vector2(310f, 34f), 23, cyan);
            mode = Label(tactical, "", new Vector2(22f, -62f), new Vector2(310f, 25f), 16, muted);
            Button cameraButton = Button(tactical, "选择摄像头 C1", new Vector2(22f, -107f), new Vector2(306f, 44f));
            cameraButton.onClick.AddListener(() => SelectDevice(Session.SecurityCamera));
            cameraStatus = Label(tactical, "", new Vector2(26f, -156f), new Vector2(300f, 28f), 16, ink);
            Button doorButton = Button(tactical, "选择门禁 D1", new Vector2(22f, -199f), new Vector2(306f, 44f));
            doorButton.onClick.AddListener(() => SelectDevice(Session.Door));
            doorStatus = Label(tactical, "", new Vector2(26f, -249f), new Vector2(300f, 48f), 16, ink);
            detail = Label(tactical, "", new Vector2(22f, -310f), new Vector2(306f, 58f), 17, cyan);
            grant = Button(tactical, "分配令牌", new Vector2(22f, -391f), new Vector2(145f, 44f));
            revoke = Button(tactical, "撤销授权", new Vector2(183f, -391f), new Vector2(145f, 44f));
            grant.onClick.AddListener(() => Session.Request(selected));
            revoke.onClick.AddListener(() => Session.Revoke(selected));
            Button resume = Button(tactical, "恢复时间并执行（Tab）", new Vector2(22f, -447f), new Vector2(306f, 48f));
            resume.GetComponent<Image>().color = Art != null ? Color.white : new Color(0.08f, 0.46f, 0.53f);
            resume.onClick.AddListener(() => Session.Pause.SetPaused(false));
            Label(tactical, "开关门会在恢复时间后执行", new Vector2(22f, -512f), new Vector2(306f, 22f), 14, muted);
            Button restart = Button(tactical, "重新开始", new Vector2(22f, -550f), new Vector2(306f, 36f));
            restart.onClick.AddListener(Session.Restart);
            selected = Session.SecurityCamera;
            tacticalPanel.SetActive(false);

            RectTransform complete = Panel(transform, "通关面板", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(620f, 290f));
            complete.pivot = new Vector2(0.5f, 0.5f);
            completedPanel = complete.gameObject;
            Label(complete, "审计数据已取得", new Vector2(38f, -30f), new Vector2(550f, 48f), 32, cyan);
            Label(complete, Session.Network == null ? "你已完成：摄像头 → 安全凹室 → 门禁\n同一枚令牌，分时控制不同设备。" :
                "你已完成：接入 → 开门 → 隔离 → 读取 → 撤离\n切断警报通路，同时承担设备失联的代价。", new Vector2(38f, -103f), new Vector2(550f, 80f), 21, ink);
            Button again = Button(complete, "重新试玩", new Vector2(38f, -216f), new Vector2(544f, 46f));
            again.onClick.AddListener(Session.Restart);
            completedPanel.SetActive(false);

            RectTransform failure = Panel(transform, "失败面板", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(620f, 290f));
            failure.pivot = new Vector2(0.5f, 0.5f);
            failedPanel = failure.gameObject;
            Label(failure, "行动失败 / 已被捕获", new Vector2(38f, -30f), new Vector2(550f, 48f), 32, new Color(1f, 0.4f, 0.3f));
            Label(failure, "安保机器人已近身确认目标。\n利用墙体脱离视线；断网不能阻止直接追捕。", new Vector2(38f, -103f), new Vector2(550f, 80f), 21, ink);
            Button retry = Button(failure, "重新开始本关", new Vector2(38f, -216f), new Vector2(544f, 46f));
            retry.onClick.AddListener(Session.Restart);
            failedPanel.SetActive(false);
        }

        public void SelectDevice(AuthorizableDevice device)
        {
            selected = device;
            Refresh();
        }

        private void OnPause(bool paused)
        {
            tacticalPanel.SetActive(paused);
            Refresh();
        }

        public void Refresh()
        {
            if (objective == null || Session.Authorization == null) return;
            objective.text = Session.Failed ? "行动失败 / 被安保捕获" : Session.Completed ? "任务完成 / 抵达出口" : !Session.Authorization.Connected ? "当前目标 / 接入维护终端" : Session.DataRead ? "当前目标 / 前往出口" :
                Session.Network == null ? "当前目标 / 穿过门禁，读取审计数据" : Session.Network.IsIsolated ? "当前目标 / 保持隔离，按住 E 读取数据" : "当前目标 / 开门通过，在中继旁切断网络";
            IAuthorizableDevice owner = Session.Authorization.Owner;
            token.text = owner == null ? "令牌  1 / 1 空闲" : "令牌  0 / 1 空闲";
            if (Session.Network != null)
            {
                token.text = "令牌  " + (Session.Authorization.Capacity - Session.Authorization.OccupiedCount) + " / " + Session.Authorization.Capacity + " 空闲";
                if (tokenSlots != null)
                    for (int i = 0; i < tokenSlots.Length; i++) tokenSlots[i].sprite = Art.Hud[i < Session.Authorization.OccupiedCount ? 2 : 1];
            }
            cameraStatus.text = DeviceStatus(Session.SecurityCamera);
            doorStatus.text = DeviceStatus(Session.Door) + (Session.Door.LockRemaining > 0f ? "  " + Mathf.CeilToInt(Session.Door.LockRemaining) + " 秒" : "");
            mode.text = Session.Authorization.Connected ? "网关在线 · 世界已暂停" : "维护网络尚未接入 · 世界已暂停";
            detail.text = "当前选择：" + selected.DisplayName + "\n" + DeviceStatus(selected);
            notice.text = Session.Notice;
            grant.interactable = !Session.Ended;
            revoke.interactable = !Session.Ended;
            if (Session.Network != null)
            {
                grant.interactable &= Session.Authorization.Connected && Session.Network.EvaluateAuthorization(selected) == AuthorizationResult.Success
                    && selected.CanAuthorize && !Session.Authorization.Owns(selected) && Session.Authorization.OccupiedCount < Session.Authorization.Capacity;
                revoke.interactable &= Session.Authorization.Owns(selected) && selected.AuthorizationState == AuthorizationState.Authorized;
            }
            completedPanel.SetActive(Session.Completed);
            failedPanel.SetActive(Session.Failed);
            RefreshVisibility();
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
            if (Art != null)
            {
                Image image = go.GetComponent<Image>();
                image.sprite = Art.Buttons[4];
                image.type = Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = 4f;
                image.color = Color.white;
            }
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
            ColorBlock colors = button.colors;
            colors.highlightedColor = new Color(0.5f, 0.9f, 1f);
            colors.pressedColor = new Color(0.25f, 0.65f, 0.8f);
            button.colors = colors;
            if (Art != null)
            {
                rect.GetComponent<Image>().sprite = Art.Buttons[0];
                rect.GetComponent<Image>().color = Color.white;
                button.transition = Selectable.Transition.SpriteSwap;
                button.spriteState = new SpriteState { highlightedSprite = Art.Buttons[1], pressedSprite = Art.Buttons[2], disabledSprite = Art.Buttons[3], selectedSprite = Art.Buttons[1] };
            }
            Text caption = Label(rect, title, Vector2.zero, size, 18, ink);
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
            if (Art != null)
            {
                background.sizeDelta = new Vector2(width, 14);
                Image track = background.GetComponent<Image>();
                track.sprite = Art.HudTrack;
                track.type = Image.Type.Sliced;
                track.color = Color.white;
                fill.anchorMin = fill.anchorMax = new Vector2(0.5f, 0.554f);
                fill.pivot = new Vector2(0.5f, 0.5f);
                fill.anchoredPosition = Vector2.zero;
                fill.sizeDelta = new Vector2(width * 0.664f, 3.65f);
                image.sprite = Art.HudFills[color.r > 0.5f ? 2 : 0];
                image.color = Color.white;
            }
            return image;
        }

    }
}
