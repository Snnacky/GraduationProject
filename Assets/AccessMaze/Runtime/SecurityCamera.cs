using System;
using System.Collections.Generic;
using UnityEngine;

namespace AccessMaze
{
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

        [Header("视野颜色")]
        public Color FillColor = new Color(1f, 0.57f, 0.16f, 0.22f);
        public Color AlertFillColor = new Color(1f, 0.20f, 0.16f, 0.34f);
        public Color OutlineColor = new Color(1f, 0.66f, 0.22f, 0.75f);
        public Color AlertOutlineColor = new Color(1f, 0.28f, 0.22f, 0.92f);

        public float Detection { get; private set; }
        public bool PlayerVisible { get; private set; }
        public int AlarmCount { get; private set; }
        public Vector2 LastDetectedPosition { get; private set; }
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

        private void Awake()
        {
            baseFacing = Facing;
            RefreshColliderCaches();
            EnsureViewResources();
            UpdateVision();
        }

        private void Update()
        {
            if (Time.deltaTime <= 0f) return;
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
            if (AuthorizationState == AuthorizationState.Authorized) return;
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
            NotifyStateChanged();
        }

        public override void BeginRelease()
        {
            if (VisionOutline != null) VisionOutline.enabled = true;
            if (VisionFill != null) VisionFill.gameObject.SetActive(true);
            if (Visual != null) Visual.color = new Color(1f, 0.6f, 0.22f);
            UpdateVision();
            CompleteRelease();
        }

        public void UpdateVision()
        {
            if (Settings == null || VisionFill == null) return;
            EnsureViewResources();

            Vector2 origin = WorldOrigin;
            if (VisionFill.transform != transform)
                VisionFill.transform.position = new Vector3(origin.x, origin.y, VisionFill.transform.position.z);

            VisionQueryConfig query = BuildQueryConfig();
            solver.Solve(in query, selfColliders, samples);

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
                outlineWidth);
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
            selfColliders = GetComponentsInChildren<Collider2D>(true);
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
            view.Release(VisionFill);
        }
    }
}
