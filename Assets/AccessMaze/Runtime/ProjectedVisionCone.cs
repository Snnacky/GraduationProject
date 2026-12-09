using System;
using System.Collections.Generic;
using UnityEngine;

namespace AccessMaze
{
    /// <summary>
    /// 实时 2D/2.5D 监控贴地视野组件：每帧基于物理遮挡求解真实可见多边形，
    /// 保证“显示范围”与“发现玩家判定”完全一致（物体与玩家均投下真实阴影，躲入阴影即不被发现）。
    /// </summary>
    [ExecuteAlways, DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(LineRenderer))]
    public sealed class ProjectedVisionCone : MonoBehaviour
    {
        [SerializeField] private VisionConeSettings settings;
        [SerializeField] private Transform visionOrigin;
        [SerializeField, Tooltip("镜头透镜中心，仅用于光束显示。")]
        private Transform beamOrigin;
        [SerializeField] private VisionBeamView beamView;
        [SerializeField] private Transform target;
        [SerializeField] private Vector2 facing = new Vector2(1f, -1f);
        [SerializeField] private Material outlineMaterial;

        private readonly VisionConeSolver solver = new VisionConeSolver();
        private readonly VisionConeView view = new VisionConeView();
        private readonly List<VisionRaySample> samples = new List<VisionRaySample>(256);

        private MeshFilter meshFilter;
        private MeshRenderer fill;
        private LineRenderer outline;
        private Material fallbackOutlineMaterial;
        private Collider2D[] selfColliders = Array.Empty<Collider2D>();
        private Collider2D[] targetColliders = Array.Empty<Collider2D>();
        private Transform cachedTarget;
        private Vector2 baseFacing;
        private float sweepPhase;
        private float nextEditorRefresh;

        public VisionConeSettings Settings => settings;
        public Transform Target => target;
        public Transform BeamOrigin => beamOrigin;
        public bool TargetVisible { get; private set; }
        public float Detection { get; private set; }
        public IReadOnlyList<VisionRaySample> LastSamples => samples;

        public Vector2 Facing
        {
            get => facing;
            set
            {
                facing = value;
                baseFacing = value;
            }
        }

        public Vector2 WorldOrigin
        {
            get
            {
                Vector2 anchor = visionOrigin != null ? (Vector2)visionOrigin.position : (Vector2)transform.position;
                Vector2 offset = settings != null ? settings.OriginOffset : Vector2.zero;
                return anchor + offset;
            }
        }

        public event Action<bool> TargetVisibilityChanged;

        public void Configure(VisionConeSettings configuration, Material fillMaterial, Collider2D legacyWallOccluder = null)
        {
            Configure(configuration, fillMaterial, null, target);
        }

        public void Configure(
            VisionConeSettings configuration,
            Material fillMaterial,
            Material lineMaterial,
            Transform trackedTarget,
            Transform customOrigin = null)
        {
            if (configuration == null) throw new ArgumentNullException(nameof(configuration));
            if (fillMaterial == null) throw new ArgumentNullException(nameof(fillMaterial));
            settings = configuration;
            outlineMaterial = lineMaterial;
            target = trackedTarget;
            if (customOrigin != null) visionOrigin = customOrigin;

            RefreshColliderCaches();
            EnsureResources();
            fill.sharedMaterial = fillMaterial;
            ApplyOutlineMaterial(fillMaterial);
            baseFacing = facing;
            Rebuild();
        }

        public void SetTarget(Transform trackedTarget)
        {
            target = trackedTarget;
            RefreshTargetColliders();
        }

        public void ConfigureBeam(Transform lensOrigin, VisionBeamView beam)
        {
            if (beamView != null && beamView != beam) beamView.Release();
            beamOrigin = lensOrigin;
            beamView = beam;
            Rebuild();
        }

        private void Awake()
        {
            baseFacing = facing;
            RefreshColliderCaches();
        }

        private void OnEnable()
        {
            baseFacing = facing;
            RefreshColliderCaches();
            EnsureResources();
            if (fill != null && fill.sharedMaterial != null)
                ApplyOutlineMaterial(fill.sharedMaterial);
            Rebuild();
        }

        private void OnValidate()
        {
            baseFacing = facing;
            nextEditorRefresh = 0f;
            if (isActiveAndEnabled) RefreshColliderCaches();
        }

        private void Update()
        {
            if (!Application.isPlaying)
            {
                float now = Time.realtimeSinceStartup;
                if (settings == null || now < nextEditorRefresh) return;
                nextEditorRefresh = now + Mathf.Max(0.02f, settings.RefreshInterval);
                Rebuild();
                return;
            }

            if (settings == null || Time.deltaTime <= 0f) return;

            if (settings.EnableSweep && settings.SweepAngle > 0.01f && settings.SweepSpeed > 0.01f)
            {
                Vector2 anchorFacing = baseFacing.sqrMagnitude > 1e-6f ? baseFacing : new Vector2(1f, -1f);
                float halfSweep = settings.SweepAngle * 0.5f;
                float angularFreq = (settings.SweepSpeed / Mathf.Max(1f, halfSweep));
                sweepPhase += Time.deltaTime * angularFreq;
                float offsetDegrees = Mathf.Sin(sweepPhase) * halfSweep;
                facing = VisionConeMath.RotateGroundVector(anchorFacing.normalized, offsetDegrees);
            }

            if (target != cachedTarget) RefreshTargetColliders();

            bool previousVisible = TargetVisible;
            TargetVisible = target != null && CanSeeTarget(target);
            float duration = Mathf.Max(0.05f, settings.DetectionDuration);
            Detection = Mathf.Clamp01(Detection + (TargetVisible ? Time.deltaTime : -Time.deltaTime) / duration);
            if (TargetVisible != previousVisible)
                TargetVisibilityChanged?.Invoke(TargetVisible);
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying || settings == null) return;
            // 在所有角色移动、门禁开关、障碍物位移完成后每帧实时重建视野与阴影。
            Rebuild();
        }

        public bool CanSee(Vector2 worldPoint)
        {
            if (settings == null || !isActiveAndEnabled) return false;
            if (target != cachedTarget) RefreshTargetColliders();
            VisionQueryConfig query = BuildQueryConfig();
            return solver.CanSeePoint(in query, worldPoint, selfColliders, targetColliders, requireTargetOverlap: true);
        }

        public bool CanSeeTarget(Transform candidate)
        {
            if (settings == null || !isActiveAndEnabled || candidate == null) return false;
            Collider2D[] candidateColliders;
            if (candidate == target)
            {
                if (target != cachedTarget) RefreshTargetColliders();
                candidateColliders = targetColliders;
            }
            else
            {
                candidateColliders = candidate.GetComponentsInChildren<Collider2D>(false);
            }

            VisionQueryConfig query = BuildQueryConfig();
            return solver.CanSeeTarget(in query, candidate, selfColliders, candidateColliders);
        }

        public void Rebuild()
        {
            EnsureResources();
            bool visible = settings != null && isActiveAndEnabled;
            if (!visible)
            {
                fill.enabled = false;
                outline.enabled = false;
                if (beamView != null) beamView.Hide();
                return;
            }

            VisionQueryConfig query = BuildQueryConfig();
            solver.Solve(in query, selfColliders, samples);

            bool useBeamVisual = settings.EnableBeam
                && beamOrigin != null
                && beamView != null
                && beamView.isActiveAndEnabled
                && fill.sharedMaterial != null;

            // 启用透镜光束时，由光束作为唯一填充主体，轮廓线改为“蓝色透镜 → 地面外沿与遮挡边 → 蓝色透镜”，
            // 避免立管脚底出现视差尖角与交叉边线；显式关闭光束或缺失锚点时安全回退到原有地面扇形视图。
            fill.enabled = !useBeamVisual;
            outline.enabled = true;

            view.ApplySamples(
                samples,
                query.Origin,
                query.ViewAngle,
                meshFilter,
                fill,
                outline,
                settings.FillColor,
                settings.AlertFillColor,
                settings.OutlineColor,
                settings.AlertOutlineColor,
                Detection,
                settings.OutlineWidth,
                useBeamVisual ? (Vector3?)beamOrigin.position : null);

            if (beamView != null)
            {
                if (useBeamVisual)
                    beamView.ApplySamples(samples, query.Origin, beamOrigin.position, settings, fill.sharedMaterial, Detection);
                else
                    beamView.Hide();
            }
        }

        private VisionQueryConfig BuildQueryConfig()
        {
            float scaleY = VisionConeMath.ClampScaleY(settings.GroundScaleY);
            Vector2 normalizedFacing = VisionConeMath.NormalizeGroundFacing(
                facing.sqrMagnitude > 1e-6f ? facing : new Vector2(1f, -1f),
                scaleY,
                facingIsGroundSpace: true);

            return new VisionQueryConfig
            {
                Origin = WorldOrigin,
                GroundFacing = normalizedFacing,
                ViewDistance = Mathf.Max(0.1f, settings.ViewDistance),
                ViewAngle = Mathf.Clamp(settings.ViewAngle, 1f, 360f),
                IsometricYScale = scaleY,
                OcclusionMask = settings.OcclusionMask,
                BaseRayCount = settings.BaseRayCount,
                EdgeResolveIterations = settings.EdgeResolveIterations,
                EdgeDistanceThreshold = settings.EdgeDistanceThreshold
            };
        }

        private void RefreshColliderCaches()
        {
            var selfList = new List<Collider2D>(4);
            GetComponents(selfList);
            if (transform.parent != null)
            {
                // 仅忽略自身与直属监控设备节点上的碰撞体，避免误跳过场景父节点下的其他障碍物。
                Collider2D[] parentOwned = transform.parent.GetComponents<Collider2D>();
                for (int i = 0; i < parentOwned.Length; i++)
                    if (parentOwned[i] != null && !selfList.Contains(parentOwned[i]))
                        selfList.Add(parentOwned[i]);
            }

            selfColliders = selfList.Count > 0 ? selfList.ToArray() : Array.Empty<Collider2D>();
            RefreshTargetColliders();
        }

        private void RefreshTargetColliders()
        {
            cachedTarget = target;
            targetColliders = target != null
                ? target.GetComponentsInChildren<Collider2D>(true)
                : Array.Empty<Collider2D>();
        }

        private void EnsureResources()
        {
            if (meshFilter == null) meshFilter = GetComponent<MeshFilter>();
            if (fill == null) fill = GetComponent<MeshRenderer>();
            if (outline == null) outline = GetComponent<LineRenderer>();

            bool newlyCreated = view.Mesh == null;
            view.EnsureMesh(meshFilter, fill, outline, "实时监控可见范围");
            if (!newlyCreated) return;

            fill.sortingOrder = -5;
            outline.sortingOrder = -4;
            outline.useWorldSpace = false;
        }

        private void ApplyOutlineMaterial(Material fillMaterial)
        {
            if (outline == null) return;
            if (outlineMaterial != null)
            {
                outline.sharedMaterial = outlineMaterial;
                return;
            }

            // 轮廓线使用纯色非光照材质，避免被填充着色器的径向衰减公式过度压暗。
            if (fillMaterial != null && fillMaterial.shader != null && fillMaterial.shader.name == "AccessMaze/VisionCone")
            {
                if (fallbackOutlineMaterial == null)
                {
                    Shader lineShader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                    if (lineShader != null)
                    {
                        fallbackOutlineMaterial = new Material(lineShader)
                        {
                            name = "VisionOutlineFallback",
                            hideFlags = HideFlags.HideAndDontSave
                        };
                    }
                }

                outline.sharedMaterial = fallbackOutlineMaterial != null ? fallbackOutlineMaterial : fillMaterial;
            }
            else if (fillMaterial != null)
            {
                outline.sharedMaterial = fillMaterial;
            }
        }

        private void OnDisable()
        {
            TargetVisible = false;
            Detection = 0f;
            if (fill != null) fill.enabled = false;
            if (outline != null) outline.enabled = false;
            if (beamView != null) beamView.Release();
            view.Release(meshFilter);
            if (fallbackOutlineMaterial != null)
            {
                if (Application.isPlaying) Destroy(fallbackOutlineMaterial);
                else DestroyImmediate(fallbackOutlineMaterial);
                fallbackOutlineMaterial = null;
            }
        }
    }
}
