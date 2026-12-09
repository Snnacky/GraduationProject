using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AccessMaze
{
    /// <summary>
    /// 镜头光束显示参数快照，供不同监控组件复用同一套光束网格与着色参数构建流程。
    /// </summary>
    public struct VisionBeamAppearance
    {
        public bool EnableBeam;
        public float BeamOpacity;
        public float ViewAngle;
        public int BaseRayCount;
        public int EdgeResolveIterations;
        public float EdgeDistanceThreshold;
        public Color FillColor;
        public Color AlertFillColor;
    }

    /// <summary>
    /// 将同批地面遮挡采样连接至透镜锚点；只负责显示，不执行物理查询或玩家检测。
    /// </summary>
    [ExecuteAlways, DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class VisionBeamView : MonoBehaviour
    {
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int AlertColorId = Shader.PropertyToID("_AlertColor");
        private static readonly int AlertLevelId = Shader.PropertyToID("_AlertLevel");
        private static readonly int EdgeGlowId = Shader.PropertyToID("_EdgeGlow");
        private static readonly int RimGlowId = Shader.PropertyToID("_RimGlow");
        private static readonly int ScanStrengthId = Shader.PropertyToID("_ScanStrength");

        private readonly List<Vector3> vertices = new List<Vector3>(768);
        private readonly List<Vector2> uvs = new List<Vector2>(768);
        private readonly List<int> triangles = new List<int>(2304);
        private MeshFilter meshFilter;
        private MeshRenderer beamRenderer;
        private Mesh mesh;
        private MaterialPropertyBlock properties;

        /// <summary>
        /// 使用 VisionConeSettings 资产参数将地面遮挡采样渲染为透镜投射光束。
        /// </summary>
        public void ApplySamples(
            IReadOnlyList<VisionRaySample> samples,
            Vector2 groundOrigin,
            Vector3 lensOrigin,
            VisionConeSettings settings,
            Material material,
            float detection)
        {
            if (settings == null)
            {
                Hide();
                return;
            }

            var appearance = new VisionBeamAppearance
            {
                EnableBeam = settings.EnableBeam,
                BeamOpacity = settings.BeamOpacity,
                ViewAngle = settings.ViewAngle,
                BaseRayCount = settings.BaseRayCount,
                EdgeResolveIterations = settings.EdgeResolveIterations,
                EdgeDistanceThreshold = settings.EdgeDistanceThreshold,
                FillColor = settings.FillColor,
                AlertFillColor = settings.AlertFillColor
            };
            ApplySamples(samples, groundOrigin, lensOrigin, in appearance, material, detection);
        }

        /// <summary>
        /// 使用值类型显示参数将同批地面遮挡采样渲染为透镜投射光束，避免重复物理查询与托管分配。
        /// </summary>
        public void ApplySamples(
            IReadOnlyList<VisionRaySample> samples,
            Vector2 groundOrigin,
            Vector3 lensOrigin,
            in VisionBeamAppearance appearance,
            Material material,
            float detection)
        {
            if (!isActiveAndEnabled || !appearance.EnableBeam || material == null
                || samples == null || samples.Count < 2)
            {
                Hide();
                return;
            }

            EnsureResources();
            vertices.Clear();
            uvs.Clear();
            triangles.Clear();
            vertices.Add(transform.InverseTransformPoint(lensOrigin));
            uvs.Add(new Vector2(0f, 0.5f));
            float invSpan = 1f / (samples.Count - 1);
            float depthThreshold = Mathf.Max(0.01f, appearance.EdgeDistanceThreshold);
            float refinedAngleStep = Mathf.Clamp(appearance.ViewAngle, 1f, 360f) * Mathf.Deg2Rad
                / Mathf.Clamp(appearance.BaseRayCount, 8, 360)
                / (1 << Mathf.Clamp(appearance.EdgeResolveIterations, 0, 10));
            float groundZ = transform.position.z;
            for (int i = 0; i < samples.Count; i++)
            {
                VisionRaySample sample = samples[i];
                Vector2 point = groundOrigin + sample.WorldOffset;
                vertices.Add(transform.InverseTransformPoint(new Vector3(point.x, point.y, groundZ)));
                uvs.Add(new Vector2(1f, i * invSpan));
            }

            for (int i = 1; i < samples.Count; i++)
            {
                VisionRaySample previous = samples[i - 1];
                VisionRaySample current = samples[i];
                int previousIndex = i;
                int currentIndex = i + 1;
                if (IsDepthTransition(in previous, in current, depthThreshold, refinedAngleStep * 1.5f))
                {
                    bool previousIsNear = previous.NormalizedRadius <= current.NormalizedRadius;
                    VisionRaySample near = previousIsNear ? previous : current;
                    VisionRaySample far = previousIsNear ? current : previous;
                    int farIndex = previousIsNear ? currentIndex : previousIndex;
                    float ratio = Mathf.Clamp01(near.NormalizedRadius / Mathf.Max(1e-6f, far.NormalizedRadius));
                    int clippedIndex = vertices.Count;
                    // 只裁掉遮挡后的部分，保留从透镜到近端遮挡深度之前的连续光束。
                    vertices.Add(Vector3.Lerp(vertices[0], vertices[farIndex], ratio));
                    uvs.Add(Vector2.Lerp(uvs[0], uvs[farIndex], ratio));
                    if (previousIsNear) currentIndex = clippedIndex;
                    else previousIndex = clippedIndex;
                }
                triangles.Add(0);
                triangles.Add(currentIndex);
                triangles.Add(previousIndex);
            }

            // 顶点数缩小时先移除旧索引；数量相同时仍更新拓扑，以响应移动障碍物和门禁。
            if (mesh.vertexCount != vertices.Count) mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0, true);

            float alert = Mathf.Clamp01(detection);
            Color color = Color.Lerp(appearance.FillColor, appearance.AlertFillColor, alert);
            color.a = Mathf.Clamp01(appearance.BeamOpacity);
            Color alertColor = appearance.AlertFillColor;
            alertColor.a = color.a;
            properties.SetColor(ColorId, color);
            properties.SetColor(AlertColorId, alertColor);
            properties.SetFloat(AlertLevelId, alert);
            // 光束保持柔和透明，地面轮廓与扫描增强继续由原视图负责。
            properties.SetFloat(EdgeGlowId, 0f);
            properties.SetFloat(RimGlowId, 0f);
            properties.SetFloat(ScanStrengthId, 0f);
            beamRenderer.sharedMaterial = material;
            beamRenderer.SetPropertyBlock(properties);
            beamRenderer.enabled = triangles.Count > 0 && color.a > 0f;
        }

        private static bool IsDepthTransition(
            in VisionRaySample a, in VisionRaySample b, float depthThreshold, float refinedAngleStep)
        {
            if (!(a.Hit || b.Hit) || Mathf.Abs(a.WorldDistance - b.WorldDistance) <= depthThreshold)
                return false;
            if (a.Hit != b.Hit || a.Collider != b.Collider) return true;

            // 同一碰撞体的连续斜面会自然改变深度；真实断层位于求解器已二分精化的小角区间。
            return Mathf.Abs(a.GroundAngle - b.GroundAngle) <= refinedAngleStep;
        }

        public void Hide()
        {
            if (beamRenderer == null) beamRenderer = GetComponent<MeshRenderer>();
            beamRenderer.enabled = false;
        }

        private void EnsureResources()
        {
            if (meshFilter == null) meshFilter = GetComponent<MeshFilter>();
            if (beamRenderer == null) beamRenderer = GetComponent<MeshRenderer>();
            if (properties == null) properties = new MaterialPropertyBlock();
            if (mesh == null)
            {
                mesh = new Mesh { name = "监控镜头投射光束", hideFlags = HideFlags.HideAndDontSave };
                mesh.MarkDynamic();
                beamRenderer.sortingOrder = -6;
                beamRenderer.shadowCastingMode = ShadowCastingMode.Off;
                beamRenderer.receiveShadows = false;
            }
            if (meshFilter.sharedMesh != mesh) meshFilter.sharedMesh = mesh;
        }

        public void Release()
        {
            Hide();
            if (meshFilter != null && meshFilter.sharedMesh == mesh) meshFilter.sharedMesh = null;
            if (mesh == null) return;
            if (Application.isPlaying) Destroy(mesh);
            else DestroyImmediate(mesh);
            mesh = null;
        }

        private void OnEnable()
        {
            // 若父监控节点在整棵对象重新激活时先执行 OnEnable 并已写入有效光束网格，则保留当前显示。
            if (mesh == null) Hide();
        }
        private void OnDisable() => Release();
        private void OnDestroy() => Release();
    }
}
