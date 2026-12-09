using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AccessMaze.Editor
{
    /// <summary>
    /// 通用 SecurityCamera 路径的统一生产创建与透镜光束接入入口。
    /// 默认装配独立透镜锚点（BeamOrigin）与 VisionBeamView，复用同批地面遮挡采样，不改变地面检测原点。
    /// </summary>
    public static class SecurityCameraBuilder
    {
        public const string SharedVisionMaterialPath = "Assets/AccessMaze/Generated/VisionMaterial.mat";
        public const string VisionShaderName = "AccessMaze/VisionCone";
        private const string FallbackUnlitShaderName = "Universal Render Pipeline/2D/Sprite-Unlit-Default";

        /// <summary>
        /// 2.5D 东南向监控素材默认蓝色透镜局部偏移（来自 iso_camera.png 像素实测）。
        /// </summary>
        public static readonly Vector3 DefaultIsometricLensOffset = CameraLensAnchorUtility.DefaultSoutheastLocalOffset;

        /// <summary>
        /// 创建标准 SecurityCamera 节点，并默认配置地面视野与透镜光束。
        /// </summary>
        public static SecurityCamera Create(
            string name,
            Transform parent,
            PrototypeSettings settings,
            Transform player = null,
            Vector3? defaultLensLocalOffset = null)
        {
            string objectName = string.IsNullOrWhiteSpace(name) ? "SecurityCamera" : name;
            var host = new GameObject(objectName);
            Undo.RegisterCreatedObjectUndo(host, "创建安全监控");
            if (parent != null) host.transform.SetParent(parent, false);
            return Configure(host, settings, player, null, null, defaultLensLocalOffset);
        }

        /// <summary>
        /// 在既有宿主对象上幂等装配 SecurityCamera、地面视野节点、透镜锚点与透镜光束视图。
        /// </summary>
        public static SecurityCamera Configure(
            GameObject host,
            PrototypeSettings settings,
            Transform player = null,
            Material fillMaterial = null,
            Material outlineMaterial = null,
            Vector3? defaultLensLocalOffset = null)
        {
            if (host == null) throw new ArgumentNullException(nameof(host));

            SecurityCamera camera = host.GetComponent<SecurityCamera>();
            if (camera == null) camera = Undo.AddComponent<SecurityCamera>(host);

            Material resolvedFillMaterial = fillMaterial != null ? fillMaterial : LoadOrCreateSharedVisionMaterial();
            Material resolvedOutlineMaterial = outlineMaterial != null ? outlineMaterial : resolvedFillMaterial;

            Undo.RecordObject(camera, "配置通用监控与透镜光束");
            if (settings != null) camera.Settings = settings;
            if (player != null) camera.Player = player;
            if (camera.Visual == null) camera.Visual = host.GetComponent<SpriteRenderer>();

            if (camera.VisionFill == null)
            {
                Transform fillNode = host.transform.Find("VisionFill");
                if (fillNode == null)
                {
                    var fillGo = new GameObject("VisionFill", typeof(MeshFilter), typeof(MeshRenderer));
                    Undo.RegisterCreatedObjectUndo(fillGo, "创建监控地面填充");
                    fillNode = fillGo.transform;
                    fillNode.SetParent(host.transform, false);
                }

                MeshFilter filter = fillNode.GetComponent<MeshFilter>();
                if (filter == null) filter = Undo.AddComponent<MeshFilter>(fillNode.gameObject);
                MeshRenderer fillRenderer = fillNode.GetComponent<MeshRenderer>();
                if (fillRenderer == null) fillRenderer = Undo.AddComponent<MeshRenderer>(fillNode.gameObject);
                fillRenderer.sortingOrder = -5;
                camera.VisionFill = filter;
            }

            MeshRenderer visionRenderer = camera.VisionFill.GetComponent<MeshRenderer>();
            if (visionRenderer == null) visionRenderer = Undo.AddComponent<MeshRenderer>(camera.VisionFill.gameObject);
            if (visionRenderer.sharedMaterial == null && resolvedFillMaterial != null)
            {
                Undo.RecordObject(visionRenderer, "绑定监控视野材质");
                visionRenderer.sharedMaterial = resolvedFillMaterial;
                EditorUtility.SetDirty(visionRenderer);
            }

            if (camera.VisionOutline == null)
            {
                Transform outlineNode = host.transform.Find("VisionOutline");
                if (outlineNode == null)
                {
                    var outlineGo = new GameObject("VisionOutline", typeof(LineRenderer));
                    Undo.RegisterCreatedObjectUndo(outlineGo, "创建监控地面轮廓");
                    outlineNode = outlineGo.transform;
                    outlineNode.SetParent(host.transform, false);
                }

                LineRenderer outline = outlineNode.GetComponent<LineRenderer>();
                if (outline == null) outline = Undo.AddComponent<LineRenderer>(outlineNode.gameObject);
                outline.useWorldSpace = false;
                outline.sortingOrder = -4;
                outline.widthMultiplier = 0.016f;
                if (outline.sharedMaterial == null && resolvedOutlineMaterial != null)
                    outline.sharedMaterial = resolvedOutlineMaterial;
                camera.VisionOutline = outline;
            }

            return AttachBeam(camera, defaultLensLocalOffset);
        }

        /// <summary>
        /// 为已有 SecurityCamera 幂等补齐并绑定透镜锚点与光束视图；保留已存在锚点的手工微调位置。
        /// </summary>
        public static SecurityCamera AttachBeam(SecurityCamera camera, Vector3? defaultLensLocalOffset = null)
        {
            if (camera == null) throw new ArgumentNullException(nameof(camera));

            Undo.RecordObject(camera, "接入监控透镜光束");
            camera.EnableBeam = true;

            Transform beamOrigin = camera.BeamOrigin != null
                ? camera.BeamOrigin
                : camera.transform.Find("BeamOrigin");
            Vector3 resolvedLensLocalPos = defaultLensLocalOffset ?? ResolveDefaultLensLocalPosition(camera);
            if (beamOrigin == null)
            {
                var originGo = new GameObject("BeamOrigin");
                Undo.RegisterCreatedObjectUndo(originGo, "创建监控透镜锚点");
                beamOrigin = originGo.transform;
                beamOrigin.SetParent(camera.transform, false);
                beamOrigin.localPosition = resolvedLensLocalPos;
            }
            else if (!defaultLensLocalOffset.HasValue
                && CameraLensAnchorUtility.ShouldAutoAlignExistingAnchor(beamOrigin.localPosition, camera.Visual, camera.transform))
            {
                // 仅纠正停留在内置默认或历史错位坐标的锚点，人工微调位置完整保留。
                Undo.RecordObject(beamOrigin, "校准监控蓝色透镜锚点");
                beamOrigin.localPosition = resolvedLensLocalPos;
                EditorUtility.SetDirty(beamOrigin);
            }

            VisionBeamView beamView = camera.BeamView;
            if (beamView == null)
            {
                Transform beamNode = camera.transform.Find("VisionBeam");
                if (beamNode == null)
                {
                    var beamGo = new GameObject("VisionBeam", typeof(VisionBeamView));
                    Undo.RegisterCreatedObjectUndo(beamGo, "创建监控透镜光束");
                    beamNode = beamGo.transform;
                    beamNode.SetParent(camera.transform, false);
                }

                beamView = beamNode.GetComponent<VisionBeamView>();
                if (beamView == null) beamView = Undo.AddComponent<VisionBeamView>(beamNode.gameObject);
            }

            camera.ConfigureBeam(beamOrigin, beamView);
            EditorUtility.SetDirty(camera);
            if (camera.gameObject.scene.IsValid())
                EditorSceneManager.MarkSceneDirty(camera.gameObject.scene);
            return camera;
        }

        /// <summary>
        /// 加载或创建通用监控共享视野材质，确保使用 AccessMaze/VisionCone 着色器。
        /// </summary>
        public static Material LoadOrCreateSharedVisionMaterial()
        {
            Shader visionShader = Shader.Find(VisionShaderName) ?? Shader.Find(FallbackUnlitShaderName);
            if (visionShader == null)
                throw new InvalidOperationException("缺少 URP 2D 视野着色器。");

            Material material = AssetDatabase.LoadAssetAtPath<Material>(SharedVisionMaterialPath);
            if (material == null)
            {
                EnsureFolder("Assets/AccessMaze/Generated");
                material = new Material(visionShader) { name = "VisionMaterial" };
                AssetDatabase.CreateAsset(material, SharedVisionMaterialPath);
            }
            else if (material.shader != visionShader)
            {
                material.shader = visionShader;
                EditorUtility.SetDirty(material);
            }

            return material;
        }

        /// <summary>
        /// 依据当前监控精灵尺寸与朝向推导首次创建时的蓝色透镜局部坐标，保证与地面检测原点分离。
        /// </summary>
        public static Vector3 ResolveDefaultLensLocalPosition(SecurityCamera camera)
        {
            if (camera == null) return CameraLensAnchorUtility.DefaultSoutheastLocalOffset;
            return CameraLensAnchorUtility.ComputeLensLocalPosition(camera.Visual, camera.transform);
        }

        private static void EnsureFolder(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath)) return;
            int slash = folderPath.LastIndexOf('/');
            if (slash <= 0) return;
            string parent = folderPath.Substring(0, slash);
            string child = folderPath.Substring(slash + 1);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, child);
        }
    }
}
