using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AccessMaze
{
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

        public void ApplySamples(
            IReadOnlyList<VisionRaySample> samples,
            Vector2 groundOrigin,
            Vector3 lensOrigin,
            VisionConeSettings settings,
            Material material,
            float detection)
        {
            if (!isActiveAndEnabled || settings == null || !settings.EnableBeam || material == null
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
            float depthThreshold = Mathf.Max(0.01f, settings.EdgeDistanceThreshold);
            float groundZ = transform.position.z;
            for (int i = 0; i < samples.Count; i++)
            {
                VisionRaySample sample = samples[i];
                Vector2 point = groundOrigin + sample.WorldOffset;
                vertices.Add(transform.InverseTransformPoint(new Vector3(point.x, point.y, groundZ)));
                uvs.Add(new Vector2(1f, i * invSpan));
                if (i == 0) continue;

                VisionRaySample previous = samples[i - 1];
                // 抬高的透镜会让地面阴影跳变形成有面积的面片，必须在深度断层处断开。
                if ((previous.Hit || sample.Hit)
                    && Mathf.Abs(previous.WorldDistance - sample.WorldDistance) > depthThreshold)
                    continue;

                triangles.Add(0);
                triangles.Add(i + 1);
                triangles.Add(i);
            }

            // 顶点数缩小时先移除旧索引；数量相同时仍更新拓扑，以响应移动障碍物和门禁。
            if (mesh.vertexCount != vertices.Count) mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0, true);

            float alert = Mathf.Clamp01(detection);
            Color color = Color.Lerp(settings.FillColor, settings.AlertFillColor, alert);
            color.a = Mathf.Clamp01(settings.BeamOpacity);
            Color alertColor = settings.AlertFillColor;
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

        private void OnEnable() => Hide();
        private void OnDisable() => Release();
        private void OnDestroy() => Release();
    }
}
