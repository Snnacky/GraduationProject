using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AccessMaze
{
    /// <summary>
    /// 负责将 VisionConeSolver 输出的可见多边形零 GC 地写入动态 Mesh、外轮廓 LineRenderer 与着色器参数。
    /// </summary>
    public sealed class VisionConeView
    {
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int AlertColorId = Shader.PropertyToID("_AlertColor");
        private static readonly int AlertLevelId = Shader.PropertyToID("_AlertLevel");

        private readonly List<Vector3> vertices = new List<Vector3>(256);
        private readonly List<Vector2> uvs = new List<Vector2>(256);
        private readonly List<Vector2> uv1 = new List<Vector2>(256);
        private readonly List<Color32> colors = new List<Color32>(256);
        private readonly List<int> triangles = new List<int>(768);
        private readonly List<Vector3> outlinePoints = new List<Vector3>(256);
        private MaterialPropertyBlock propertyBlock;

        private Mesh mesh;
        private int lastTriangleVertexCount;

        public Mesh Mesh => mesh;

        public void EnsureMesh(MeshFilter meshFilter, MeshRenderer fillRenderer, LineRenderer outlineRenderer, string meshName)
        {
            if (mesh == null)
            {
                mesh = new Mesh { name = meshName, hideFlags = HideFlags.HideAndDontSave };
                mesh.MarkDynamic();
                lastTriangleVertexCount = 0;
            }

            if (meshFilter != null && meshFilter.sharedMesh != mesh)
                meshFilter.sharedMesh = mesh;

            if (fillRenderer != null)
            {
                fillRenderer.shadowCastingMode = ShadowCastingMode.Off;
                fillRenderer.receiveShadows = false;
            }

            if (outlineRenderer != null)
            {
                outlineRenderer.shadowCastingMode = ShadowCastingMode.Off;
                outlineRenderer.receiveShadows = false;
                outlineRenderer.loop = false;
                outlineRenderer.widthCurve = AnimationCurve.Constant(0f, 1f, 1f);
            }
        }

        public void ApplySamples(
            IReadOnlyList<VisionRaySample> samples,
            Vector2 worldOrigin,
            float viewAngleDegrees,
            MeshFilter meshFilter,
            MeshRenderer fillRenderer,
            LineRenderer outlineRenderer,
            Color baseFillColor,
            Color alertFillColor,
            Color baseOutlineColor,
            Color alertOutlineColor,
            float alertLevel,
            float outlineWidth,
            Vector3? outlineOriginOverride = null)
        {
            if (mesh == null) return;

            int count = samples != null ? samples.Count : 0;
            if (count < 2)
            {
                mesh.Clear();
                lastTriangleVertexCount = 0;
                if (outlineRenderer != null) outlineRenderer.positionCount = 0;
                return;
            }

            Transform meshTransform = meshFilter != null ? meshFilter.transform : null;
            Vector3 localOrigin = meshTransform != null
                ? meshTransform.InverseTransformPoint(new Vector3(worldOrigin.x, worldOrigin.y, meshTransform.position.z))
                : Vector3.zero;
            localOrigin.z = 0f;

            float clampedAlert = Mathf.Clamp01(alertLevel);
            Color blendedFill = Color.Lerp(baseFillColor, alertFillColor, clampedAlert);
            Color blendedOutline = Color.Lerp(baseOutlineColor, alertOutlineColor, clampedAlert);

            vertices.Clear();
            uvs.Clear();
            uv1.Clear();
            colors.Clear();

            // 顶点 0 严格位于地面射线原点，保证障碍物阴影跳变三角形退化为零面积、绝不漏光。
            vertices.Add(localOrigin);
            uvs.Add(new Vector2(0f, 0.5f));
            uv1.Add(new Vector2(0f, 0f));
            colors.Add(new Color32(255, 255, 255, 255));

            float invSpan = 1f / Mathf.Max(1, count - 1);
            for (int i = 0; i < count; i++)
            {
                VisionRaySample sample = samples[i];
                Vector3 worldPt = new Vector3(worldOrigin.x + sample.WorldOffset.x, worldOrigin.y + sample.WorldOffset.y, 0f);
                Vector3 localPt = meshTransform != null
                    ? meshTransform.InverseTransformPoint(new Vector3(worldPt.x, worldPt.y, meshTransform.position.z))
                    : new Vector3(sample.WorldOffset.x, sample.WorldOffset.y, 0f);
                localPt.z = 0f;

                vertices.Add(localPt);
                uvs.Add(new Vector2(sample.NormalizedRadius, i * invSpan));
                // UV1.x 记录是否命中障碍物（用于 Shader 强化遮挡接触边），顶点色保持纯白以兼容回退材质。
                uv1.Add(new Vector2(sample.Hit ? 1f : 0f, 1f));
                colors.Add(new Color32(255, 255, 255, 255));
            }

            int vertexCount = vertices.Count;
            if (vertexCount != lastTriangleVertexCount)
            {
                triangles.Clear();
                for (int i = 0; i < count - 1; i++)
                {
                    triangles.Add(0);
                    triangles.Add(i + 2);
                    triangles.Add(i + 1);
                }

                // 先清空旧索引避免顶点数缩小时越界
                mesh.Clear();
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uvs);
                mesh.SetUVs(1, uv1);
                mesh.SetColors(colors);
                mesh.SetTriangles(triangles, 0, true);
                lastTriangleVertexCount = vertexCount;
            }
            else
            {
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uvs);
                mesh.SetUVs(1, uv1);
                mesh.SetColors(colors);
                mesh.RecalculateBounds();
            }

            if (fillRenderer != null)
            {
                if (propertyBlock == null) propertyBlock = new MaterialPropertyBlock();
                fillRenderer.GetPropertyBlock(propertyBlock);
                propertyBlock.SetColor(ColorId, blendedFill);
                propertyBlock.SetColor(AlertColorId, alertFillColor);
                propertyBlock.SetFloat(AlertLevelId, clampedAlert);
                fillRenderer.SetPropertyBlock(propertyBlock);
            }

            if (outlineRenderer != null)
            {
                UpdateOutline(outlineRenderer, meshTransform, worldOrigin, viewAngleDegrees, blendedOutline, outlineWidth, outlineOriginOverride);
            }
        }

        private void UpdateOutline(
            LineRenderer outline,
            Transform meshTransform,
            Vector2 worldOrigin,
            float viewAngleDegrees,
            Color outlineColor,
            float outlineWidth,
            Vector3? outlineOriginOverride)
        {
            outlinePoints.Clear();
            bool fullCircle = viewAngleDegrees >= 359.99f;
            bool worldSpace = outline.useWorldSpace;
            Transform outlineTransform = outline.transform;

            Vector3 originPos;
            if (outlineOriginOverride.HasValue)
            {
                // 启用透镜光束时轮廓两侧从蓝色透镜中心发出，消除立管脚底交叉边线。
                Vector3 overrideWorld = outlineOriginOverride.Value;
                if (worldSpace)
                {
                    originPos = new Vector3(overrideWorld.x, overrideWorld.y, 0f);
                }
                else
                {
                    Vector3 local = outlineTransform.InverseTransformPoint(new Vector3(overrideWorld.x, overrideWorld.y, outlineTransform.position.z));
                    local.z = 0f;
                    originPos = local;
                }
            }
            else
            {
                originPos = worldSpace
                    ? new Vector3(worldOrigin.x, worldOrigin.y, 0f)
                    : ToOutlineLocal(outlineTransform, meshTransform, vertices[0]);
            }

            if (!fullCircle) outlinePoints.Add(originPos);

            for (int i = 1; i < vertices.Count; i++)
            {
                Vector3 pt = worldSpace
                    ? (meshTransform != null ? meshTransform.TransformPoint(vertices[i]) : vertices[i])
                    : ToOutlineLocal(outlineTransform, meshTransform, vertices[i]);
                pt.z = 0f;
                outlinePoints.Add(pt);
            }

            if (!fullCircle) outlinePoints.Add(originPos);
            else if (outlinePoints.Count > 0) outlinePoints.Add(outlinePoints[0]);

            outline.positionCount = outlinePoints.Count;
            for (int i = 0; i < outlinePoints.Count; i++)
                outline.SetPosition(i, outlinePoints[i]);

            outline.widthMultiplier = Mathf.Max(0.001f, outlineWidth);
            outline.startColor = outlineColor;
            outline.endColor = outlineColor;
        }

        private static Vector3 ToOutlineLocal(Transform outlineTransform, Transform meshTransform, Vector3 meshLocalPoint)
        {
            if (meshTransform == null || outlineTransform == meshTransform) return meshLocalPoint;
            Vector3 world = meshTransform.TransformPoint(meshLocalPoint);
            Vector3 local = outlineTransform.InverseTransformPoint(world);
            local.z = 0f;
            return local;
        }

        public void Release(MeshFilter meshFilter)
        {
            if (meshFilter != null && meshFilter.sharedMesh == mesh)
                meshFilter.sharedMesh = null;

            if (mesh == null) return;
            if (Application.isPlaying) Object.Destroy(mesh);
            else Object.DestroyImmediate(mesh);
            mesh = null;
            lastTriangleVertexCount = 0;
        }
    }
}
