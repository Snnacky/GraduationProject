using System;
using System.Collections.Generic;
using UnityEngine;

namespace AccessMaze
{
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class SecurityCamera : AuthorizableDevice
    {
        public PrototypeSettings Settings;
        public Transform Player;
        public SpriteRenderer Visual;
        public LineRenderer VisionOutline;
        public MeshFilter VisionFill;
        public Vector2 Facing = Vector2.left;

        [Header("实时遮挡与等距配置")]
        public Transform VisionOrigin;
        public Vector2 OriginOffset;
        public LayerMask OcclusionMask = ~0;
        [Range(0.1f, 1f)] public float IsometricYScale = 1f;
        [Range(16, 240)] public int BaseRayCount = 96;
        [Range(0, 10)] public int EdgeResolveIterations = 6;
        [Min(0.01f)] public float EdgeDistanceThreshold = 0.08f;

        [Header("动态扫视（可选）")]
        public bool EnableSweep;
        [Range(0f, 180f)] public float SweepAngle = 35f;
        [Min(0f)] public float SweepSpeed = 24f;

        [Header("镜头投射光束")]
        [Tooltip("镜头透镜中心，仅用于光束显示，独立于地面检测起点。")]
        public Transform BeamOrigin;
        [Tooltip("复用同批地面遮挡采样的透镜光束视图。")]
        public VisionBeamView BeamView;
        [Tooltip("从独立镜头锚点向地面可见边界投射光束，默认开启，可按需显式关闭。")]
        public bool EnableBeam = true;
        [Range(0f, 1f), Tooltip("镜头光束透明度，独立于地面填充透明度。")]
        public float BeamOpacity = 0.24f;

        [Header("视野颜色")]
        public Color FillColor = new Color(1f, 0.57f, 0.16f, 0.22f);
        public Color AlertFillColor = new Color(1f, 0.20f, 0.16f, 0.34f);
        public Color OutlineColor = new Color(1f, 0.66f, 0.22f, 0.75f);
        public Color AlertOutlineColor = new Color(1f, 0.28f, 0.22f, 0.92f);

        public float Detection { get; private set; }
        public bool PlayerVisible { get; private set; }
        public int AlarmCount { get; private set; }
        public Vector2 LastDetectedPosition { get; private set; }
        /// <summary>
        /// 最近一次求解生成的地面遮挡采样，供地面视图与透镜光束共用。
        /// </summary>
        public IReadOnlyList<VisionRaySample> LastSamples => samples;
        public event Action AlarmRaised;
        public override bool CanAuthorize => true;
        public override string StatusText => AuthorizationState == AuthorizationState.Authorized ? "已授权 · 监视暂停" : "本地监视中";

        private readonly VisionConeSolver solver = new VisionConeSolver();
        private readonly VisionConeView view = new VisionConeView();
        private readonly List<VisionRaySample> samples = new List<VisionRaySample>(256);

        private float senseTimer;
        private float alarmCooldown;
        private float sweepPhase;
        private Vector2 baseFacing;
        private MeshRenderer visionRenderer;
        private Collider2D[] selfColliders = Array.Empty<Collider2D>();
        private Collider2D[] playerColliders = Array.Empty<Collider2D>();
        private Transform cachedPlayer;

        public Vector2 WorldOrigin =>
            (VisionOrigin != null ? (Vector2)VisionOrigin.position : (Vector2)transform.position) + OriginOffset;

        /// <summary>
        /// 绑定或更新独立的透镜显示锚点与光束视图，不改变地面检测原点。
        /// </summary>
        public void ConfigureBeam(Transform lensOrigin, VisionBeamView beam)
        {
            if (BeamView != null && BeamView != beam) BeamView.Release();
            BeamOrigin = lensOrigin;
            BeamView = beam;
            if (AuthorizationState == AuthorizationState.Authorized || !isActiveAndEnabled)
            {
                if (BeamView != null) BeamView.Hide();
                return;
            }

            UpdateVision();
        }

        private void Awake()
        {
            baseFacing = Facing;
            RefreshColliderCaches();
        }

        private void OnEnable()
        {
            if (baseFacing.sqrMagnitude <= 1e-6f) baseFacing = Facing;
            RefreshColliderCaches();
            EnsureViewResources();

            if (AuthorizationState == AuthorizationState.Authorized)
            {
                if (VisionOutline != null) VisionOutline.enabled = false;
                if (visionRenderer != null) visionRenderer.enabled = false;
                if (BeamView != null) BeamView.Hide();
                return;
            }

            if (VisionOutline != null) VisionOutline.enabled = true;
            if (VisionFill != null && !VisionFill.gameObject.activeSelf)
                VisionFill.gameObject.SetActive(true);
            if (visionRenderer != null) visionRenderer.enabled = true;
            UpdateVision();
        }

        private void OnDisable()
        {
            if (VisionOutline != null) VisionOutline.enabled = false;
            if (visionRenderer != null) visionRenderer.enabled = false;
            if (BeamView != null) BeamView.Release();
            view.Release(VisionFill);
        }

        private void Update()
        {
            if (!Application.isPlaying || Time.deltaTime <= 0f) return;
            alarmCooldown = Mathf.Max(0f, alarmCooldown - Time.deltaTime);
            if (AuthorizationState == AuthorizationState.Authorized) return;

            if (EnableSweep && SweepAngle > 0.01f && SweepSpeed > 0.01f)
            {
                Vector2 anchor = VisionConeMath.NormalizeGroundFacing(
                    baseFacing.sqrMagnitude > 1e-6f ? baseFacing : Vector2.left,
                    IsometricYScale,
                    facingIsGroundSpace: false);
                float halfSweep = SweepAngle * 0.5f;
                sweepPhase += Time.deltaTime * (SweepSpeed / Mathf.Max(1f, halfSweep));
                Vector2 sweptGround = VisionConeMath.RotateGroundVector(anchor, Mathf.Sin(sweepPhase) * halfSweep);
                Facing = VisionConeMath.ToWorldSpace(sweptGround, IsometricYScale).normalized;
            }

            if (Settings == null || Player == null) return;
            senseTimer += Time.deltaTime;
            if (senseTimer < Settings.SenseInterval) return;
            float elapsed = senseTimer;
            senseTimer = 0f;

            PlayerVisible = CanSeePlayer();
            Detection = Mathf.Clamp01(Detection + (PlayerVisible ? elapsed : -elapsed) / Settings.DetectionDuration);
            if (Detection >= 1f && alarmCooldown <= 0f)
            {
                alarmCooldown = Settings.AlarmInterval;
                AlarmCount++;
                LastDetectedPosition = Player.position;
                AlarmRaised?.Invoke();
            }
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying || AuthorizationState == AuthorizationState.Authorized) return;
            UpdateVision();
        }

        public bool CanSeePlayer()
        {
            if (Settings == null || Player == null) return false;
            if (Player != cachedPlayer) RefreshPlayerColliders();
            VisionQueryConfig query = BuildQueryConfig();
            return solver.CanSeeTarget(in query, Player, selfColliders, playerColliders);
        }

        public bool CanSee(Vector2 point)
        {
            if (Settings == null) return false;
            if (Player != cachedPlayer) RefreshPlayerColliders();
            VisionQueryConfig query = BuildQueryConfig();
            return solver.CanSeePoint(in query, point, selfColliders, playerColliders, requireTargetOverlap: true);
        }

        public override void GrantAuthorization()
        {
            AuthorizationState = AuthorizationState.Authorized;
            Detection = 0f;
            PlayerVisible = false;
            senseTimer = 0f;
            if (Visual != null) Visual.color = new Color(0.2f, 0.8f, 1f);
            if (VisionOutline != null) VisionOutline.enabled = false;
            if (VisionFill != null) VisionFill.gameObject.SetActive(false);
            if (BeamView != null) BeamView.Hide();
            NotifyStateChanged();
        }

        public override void BeginRelease()
        {
            if (VisionOutline != null) VisionOutline.enabled = true;
            if (VisionFill != null) VisionFill.gameObject.SetActive(true);
            if (Visual != null) Visual.color = new Color(1f, 0.6f, 0.22f);
            EnsureViewResources();
            if (visionRenderer != null) visionRenderer.enabled = true;
            UpdateVision();
            CompleteRelease();
        }

        public void UpdateVision()
        {
            if (!isActiveAndEnabled || Settings == null || VisionFill == null || !VisionFill.gameObject.activeInHierarchy)
            {
                if (BeamView != null) BeamView.Hide();
                return;
            }

            EnsureViewResources();

            Vector2 origin = WorldOrigin;
            if (VisionFill.transform != transform)
                VisionFill.transform.position = new Vector3(origin.x, origin.y, VisionFill.transform.position.z);

            VisionQueryConfig query = BuildQueryConfig();
            solver.Solve(in query, selfColliders, samples);

            Material beamMaterial = visionRenderer != null ? visionRenderer.sharedMaterial : null;
            bool useBeamVisual = EnableBeam
                && BeamOrigin != null
                && BeamView != null
                && BeamView.isActiveAndEnabled
                && beamMaterial != null;

            // 启用透镜光束时以光束作为唯一填充主体，轮廓线从蓝色透镜出发包住地面外沿；
            // 显式关闭光束或缺失锚点时安全回退显示地面填充与脚底轮廓。
            if (visionRenderer != null) visionRenderer.enabled = !useBeamVisual;

            float outlineWidth = VisionOutline != null ? Mathf.Max(0.001f, VisionOutline.widthMultiplier) : 0.025f;
            view.ApplySamples(
                samples,
                origin,
                query.ViewAngle,
                VisionFill,
                visionRenderer,
                VisionOutline,
                FillColor,
                AlertFillColor,
                OutlineColor,
                AlertOutlineColor,
                Detection,
                outlineWidth,
                useBeamVisual ? (Vector3?)BeamOrigin.position : null);

            if (BeamView != null)
            {
                if (useBeamVisual)
                {
                    var appearance = new VisionBeamAppearance
                    {
                        EnableBeam = EnableBeam,
                        BeamOpacity = BeamOpacity,
                        ViewAngle = query.ViewAngle,
                        BaseRayCount = query.BaseRayCount,
                        EdgeResolveIterations = query.EdgeResolveIterations,
                        EdgeDistanceThreshold = query.EdgeDistanceThreshold,
                        FillColor = FillColor,
                        AlertFillColor = AlertFillColor
                    };
                    BeamView.ApplySamples(samples, origin, BeamOrigin.position, in appearance, beamMaterial, Detection);
                }
                else
                {
                    BeamView.Hide();
                }
            }
        }

        private VisionQueryConfig BuildQueryConfig()
        {
            float scaleY = VisionConeMath.ClampScaleY(IsometricYScale);
            return new VisionQueryConfig
            {
                Origin = WorldOrigin,
                GroundFacing = VisionConeMath.NormalizeGroundFacing(Facing, scaleY, facingIsGroundSpace: false),
                ViewDistance = Mathf.Max(0.1f, Settings.ViewDistance),
                ViewAngle = Mathf.Clamp(Settings.ViewAngle, 1f, 360f),
                IsometricYScale = scaleY,
                OcclusionMask = OcclusionMask,
                BaseRayCount = BaseRayCount,
                EdgeResolveIterations = EdgeResolveIterations,
                EdgeDistanceThreshold = EdgeDistanceThreshold
            };
        }

        private void EnsureViewResources()
        {
            if (VisionFill == null) return;
            if (visionRenderer == null) visionRenderer = VisionFill.GetComponent<MeshRenderer>();
            view.EnsureMesh(VisionFill, visionRenderer, VisionOutline, "摄像头可见范围");
        }

        private void RefreshColliderCaches()
        {
            // 仅忽略监控自身节点上的碰撞体，避免误跳过共享父节点或子层级中的其他障碍物。
            selfColliders = GetComponents<Collider2D>();
            RefreshPlayerColliders();
        }

        private void RefreshPlayerColliders()
        {
            cachedPlayer = Player;
            playerColliders = Player != null
                ? Player.GetComponentsInChildren<Collider2D>(true)
                : Array.Empty<Collider2D>();
        }

        private void OnDestroy()
        {
            if (BeamView != null) BeamView.Release();
            view.Release(VisionFill);
        }
    }
}
