using System.Collections.Generic;
using AccessMaze;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace IsometricPrototype.Login
{
    /// <summary>
    /// 驱动登录场景的实时 2.5D 机房实景演出：
    /// 1. 监控 C1 的 ProjectedVisionCone 在 [-26°, +26°] 区间平滑正弦扫视（不修改共享 CameraVisionSettings 资产）；
    /// 2. 阶段 1/2 正交相机平滑过渡偏移与微幅呼吸漂移；
    /// 3. 机房设备状态灯缓慢呼吸脉冲；
    /// 4. 提供机房地面菱形围合边界校验接口，验证视锥严格受限于地面与墙体边界内。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LoginBackdropDirector : MonoBehaviour
    {
        [Header("核心场景引用")]
        [SerializeField] private Camera backdropCamera;
        [SerializeField] private ProjectedVisionCone cameraVisionCone;
        [SerializeField] private Light2D globalLight;
        [SerializeField] private Volume postProcessVolume;

        [Header("阶段 1 / 2 背景淡化与回亮氛围")]
        [SerializeField, Range(0.1f, 1.5f)] private float splashLightIntensity = 0.62f;
        [SerializeField, Range(0.1f, 1.5f)] private float hubLightIntensity = 0.96f;
        [SerializeField] private Color splashLightColor = new Color(0.76f, 0.85f, 0.96f, 1f);
        [SerializeField] private Color hubLightColor = new Color(0.93f, 0.97f, 1f, 1f);
        [SerializeField, Range(-80f, 0f)] private float splashSaturation = -34f;
        [SerializeField, Range(-80f, 0f)] private float hubSaturation = -6f;
        [SerializeField, Range(-1.5f, 0.5f)] private float splashExposure = -0.22f;
        [SerializeField, Range(-1.5f, 0.5f)] private float hubExposure = 0f;
        [SerializeField, Range(0f, 0.6f)] private float splashVignetteIntensity = 0.34f;
        [SerializeField, Range(0f, 0.6f)] private float hubVignetteIntensity = 0.18f;
        [SerializeField, Min(1f)] private float atmosphereLerpSpeed = 6.5f;

        [Header("监控 C1 缓扫参数")]
        [SerializeField] private Vector2 baseGroundFacing = new Vector2(-0.88f, -0.47f);
        [SerializeField, Range(0f, 60f)] private float sweepHalfAngleDegrees = 26f;
        [SerializeField, Min(0.05f)] private float sweepFrequency = 0.65f;

        [Header("阶段 1 / 2 镜头编排")]
        [SerializeField] private Vector3 splashCameraPosition = new Vector3(0f, 2.35f, -10f);
        [SerializeField] private Vector3 hubCameraPosition = new Vector3(-1.05f, 2.30f, -10f);
        [SerializeField, Min(0.05f)] private float cameraSmoothTime = 0.35f;
        [SerializeField, Min(0f)] private float driftAmplitudeX = 0.08f;
        [SerializeField, Min(0f)] private float driftAmplitudeY = 0.045f;
        [SerializeField, Min(0f)] private float driftSpeedX = 0.38f;
        [SerializeField, Min(0f)] private float driftSpeedY = 0.31f;

        [Header("机房设备呼吸指示灯")]
        [SerializeField] private SpriteRenderer[] indicatorRenderers;
        [SerializeField] private Color[] indicatorColors;
        [SerializeField] private float[] indicatorPhaseOffsets;
        [SerializeField] private float indicatorPulseSpeed = 2.2f;

        [Header("机房地面菱形围合顶点（用于视锥限域校验）")]
        [SerializeField] private Vector2 roomFloorSouth;
        [SerializeField] private Vector2 roomFloorEast;
        [SerializeField] private Vector2 roomFloorNorth;
        [SerializeField] private Vector2 roomFloorWest;

        private Vector3 currentCameraAnchor;
        private Vector3 cameraVelocity;
        private Vector3[] indicatorBaseScales;
        private VolumeProfile runtimeVolumeProfile;
        private ColorAdjustments colorAdjustments;
        private Vignette vignetteEffect;
        private float atmosphereBlend;
        private bool inHubFocus;
        private float elapsed;

        public Camera BackdropCamera => backdropCamera;
        public ProjectedVisionCone VisionCone => cameraVisionCone;
        public Vector2 BaseGroundFacing => baseGroundFacing;
        public float SweepHalfAngleDegrees => sweepHalfAngleDegrees;
        public float CurrentSweepAngleDegrees { get; private set; }
        public bool IsHubFocused => inHubFocus;
        public Vector3 SplashCameraPosition => splashCameraPosition;
        public Vector3 HubCameraPosition => hubCameraPosition;

        private void Awake()
        {
            if (backdropCamera == null) backdropCamera = Camera.main;
            CacheIndicatorBaseScales();
            InitializeRuntimePostProcess();
            atmosphereBlend = inHubFocus ? 1f : 0f;
            ApplyAtmosphere(atmosphereBlend);
            currentCameraAnchor = inHubFocus ? hubCameraPosition : splashCameraPosition;
            ApplyCameraTransform(currentCameraAnchor);
            ApplySweepAngle(0f, rebuildImmediately: false);
        }

        private void OnDestroy()
        {
            if (runtimeVolumeProfile != null)
            {
                for (int i = 0; i < runtimeVolumeProfile.components.Count; i++)
                    Destroy(runtimeVolumeProfile.components[i]);
                Destroy(runtimeVolumeProfile);
                runtimeVolumeProfile = null;
            }
        }

        private void InitializeRuntimePostProcess()
        {
            if (postProcessVolume == null || postProcessVolume.sharedProfile == null) return;
            // 由 Volume 深拷贝各后处理组件，避免运行时氛围动画修改共享配置子资产。
            runtimeVolumeProfile = postProcessVolume.profile;
            runtimeVolumeProfile.TryGet(out colorAdjustments);
            runtimeVolumeProfile.TryGet(out vignetteEffect);
        }

        private void CacheIndicatorBaseScales()
        {
            if (indicatorRenderers == null || indicatorRenderers.Length == 0)
            {
                indicatorBaseScales = null;
                return;
            }

            indicatorBaseScales = new Vector3[indicatorRenderers.Length];
            for (int i = 0; i < indicatorRenderers.Length; i++)
            {
                indicatorBaseScales[i] = indicatorRenderers[i] != null
                    ? indicatorRenderers[i].transform.localScale
                    : Vector3.one;
            }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;

            elapsed += dt;

            if (cameraVisionCone != null)
            {
                float sweepAngle = Mathf.Sin(elapsed * sweepFrequency) * sweepHalfAngleDegrees;
                ApplySweepAngle(sweepAngle, rebuildImmediately: false);
            }

            Vector3 targetAnchor = inHubFocus ? hubCameraPosition : splashCameraPosition;
            currentCameraAnchor = Vector3.SmoothDamp(
                currentCameraAnchor,
                targetAnchor,
                ref cameraVelocity,
                Mathf.Max(0.05f, cameraSmoothTime),
                Mathf.Infinity,
                dt);

            float driftX = Mathf.Sin(elapsed * driftSpeedX) * driftAmplitudeX;
            float driftY = Mathf.Cos(elapsed * driftSpeedY) * driftAmplitudeY;
            ApplyCameraTransform(new Vector3(
                currentCameraAnchor.x + driftX,
                currentCameraAnchor.y + driftY,
                currentCameraAnchor.z));

            float targetAtmo = inHubFocus ? 1f : 0f;
            float step = 1f - Mathf.Exp(-atmosphereLerpSpeed * dt);
            atmosphereBlend = Mathf.MoveTowards(Mathf.Lerp(atmosphereBlend, targetAtmo, step), targetAtmo, dt * 0.4f);
            ApplyAtmosphere(atmosphereBlend);

            UpdateIndicators(elapsed);
        }

        public void SetHubFocus(bool hubFocused, bool instant = false)
        {
            inHubFocus = hubFocused;
            if (!instant) return;

            cameraVelocity = Vector3.zero;
            currentCameraAnchor = inHubFocus ? hubCameraPosition : splashCameraPosition;
            ApplyCameraTransform(currentCameraAnchor);
            atmosphereBlend = inHubFocus ? 1f : 0f;
            ApplyAtmosphere(atmosphereBlend);
        }

        private void ApplyAtmosphere(float hubFactor)
        {
            float t = Mathf.Clamp01(hubFactor);
            if (globalLight != null)
            {
                globalLight.intensity = Mathf.Lerp(splashLightIntensity, hubLightIntensity, t);
                globalLight.color = Color.Lerp(splashLightColor, hubLightColor, t);
            }

            if (colorAdjustments != null)
            {
                colorAdjustments.saturation.Override(Mathf.Lerp(splashSaturation, hubSaturation, t));
                colorAdjustments.postExposure.Override(Mathf.Lerp(splashExposure, hubExposure, t));
            }

            if (vignetteEffect != null)
            {
                vignetteEffect.intensity.Override(Mathf.Lerp(splashVignetteIntensity, hubVignetteIntensity, t));
            }
        }

        public void SetSweepAngleDegrees(float degrees, bool rebuildImmediately = true)
        {
            float clamped = Mathf.Clamp(degrees, -sweepHalfAngleDegrees, sweepHalfAngleDegrees);
            ApplySweepAngle(clamped, rebuildImmediately);
        }

        public bool IsPointInsideRoomFloor(Vector2 worldPoint, float tolerance = 0.03f)
        {
            // 顶点按逆时针顺序排列：South -> East -> North -> West
            return SignedEdgeDistance(roomFloorSouth, roomFloorEast, worldPoint) >= -tolerance
                && SignedEdgeDistance(roomFloorEast, roomFloorNorth, worldPoint) >= -tolerance
                && SignedEdgeDistance(roomFloorNorth, roomFloorWest, worldPoint) >= -tolerance
                && SignedEdgeDistance(roomFloorWest, roomFloorSouth, worldPoint) >= -tolerance;
        }

        public bool AreAllVisionSamplesInsideRoom(float tolerance, out Vector2 violatingPoint, out int occludedSampleCount)
        {
            violatingPoint = Vector2.zero;
            occludedSampleCount = 0;
            if (cameraVisionCone == null) return false;

            IReadOnlyList<VisionRaySample> samples = cameraVisionCone.LastSamples;
            if (samples == null || samples.Count == 0) return false;

            Vector2 origin = cameraVisionCone.WorldOrigin;
            if (!IsPointInsideRoomFloor(origin, tolerance))
            {
                violatingPoint = origin;
                return false;
            }

            for (int i = 0; i < samples.Count; i++)
            {
                VisionRaySample sample = samples[i];
                if (sample.Hit) occludedSampleCount++;
                Vector2 worldPt = origin + sample.WorldOffset;
                if (!IsPointInsideRoomFloor(worldPt, tolerance))
                {
                    violatingPoint = worldPt;
                    return false;
                }
            }

            return true;
        }

        private void ApplySweepAngle(float angleDegrees, bool rebuildImmediately)
        {
            CurrentSweepAngleDegrees = angleDegrees;
            if (cameraVisionCone == null) return;

            Vector2 anchor = baseGroundFacing.sqrMagnitude > 1e-6f
                ? baseGroundFacing.normalized
                : new Vector2(-0.88f, -0.47f);
            cameraVisionCone.Facing = VisionConeMath.RotateGroundVector(anchor, angleDegrees);
            if (rebuildImmediately)
            {
                cameraVisionCone.Rebuild();
            }
        }

        private void ApplyCameraTransform(Vector3 position)
        {
            if (backdropCamera != null)
            {
                backdropCamera.transform.position = position;
            }
        }

        private void UpdateIndicators(float timeSeconds)
        {
            if (indicatorRenderers == null || indicatorRenderers.Length == 0) return;

            for (int i = 0; i < indicatorRenderers.Length; i++)
            {
                SpriteRenderer sr = indicatorRenderers[i];
                if (sr == null) continue;

                Color baseColor = (indicatorColors != null && i < indicatorColors.Length)
                    ? indicatorColors[i]
                    : UiV2Palette.Cyan;
                float phase = (indicatorPhaseOffsets != null && i < indicatorPhaseOffsets.Length)
                    ? indicatorPhaseOffsets[i]
                    : i * 1.1f;

                float pulse = 0.52f + 0.48f * Mathf.Sin(timeSeconds * indicatorPulseSpeed + phase);
                sr.color = new Color(baseColor.r, baseColor.g, baseColor.b, baseColor.a * pulse);

                Vector3 baseScale = (indicatorBaseScales != null && i < indicatorBaseScales.Length)
                    ? indicatorBaseScales[i]
                    : Vector3.one;
                float scaleFactor = 0.88f + 0.24f * pulse;
                sr.transform.localScale = new Vector3(
                    baseScale.x * scaleFactor,
                    baseScale.y * scaleFactor,
                    baseScale.z);
            }
        }

        private static float SignedEdgeDistance(Vector2 a, Vector2 b, Vector2 p)
        {
            Vector2 edge = b - a;
            float len = edge.magnitude;
            if (len <= 1e-6f) return 0f;
            float cross = edge.x * (p.y - a.y) - edge.y * (p.x - a.x);
            return cross / len;
        }
    }
}
