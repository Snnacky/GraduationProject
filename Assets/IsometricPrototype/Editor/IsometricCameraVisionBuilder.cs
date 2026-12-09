using AccessMaze;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace IsometricPrototype.Editor
{
    public static class IsometricCameraVisionBuilder
    {
        private const string ScenePath = "Assets/IsometricPrototype/Scenes/Isometric25DPrototype.unity";
        private const string SettingsPath = "Assets/IsometricPrototype/CameraVisionSettings.asset";
        private const string MaterialPath = "Assets/IsometricPrototype/CameraVisionMaterial.mat";
        private const string OutlineMaterialPath = "Assets/IsometricPrototype/CameraVisionOutlineMaterial.mat";
        private const string VisionShaderName = "AccessMaze/VisionCone";

        [MenuItem("Tools/Refresh Camera Vision In Scene")]
        public static void RefreshIsometricScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new System.InvalidOperationException("请先停止本项目的运行，再刷新监控光束。");
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(ScenePath);
            if (!scene.isLoaded)
            {
                for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
                    if (UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty)
                        throw new System.InvalidOperationException("存在未保存的场景修改，请先保存再刷新监控。");
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
            SpriteRenderer cameraSr = null;
            Transform playerTransform = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (playerTransform == null)
                {
                    if (root.name == "Player") playerTransform = root.transform;
                    else
                    {
                        Transform found = root.transform.Find("Player");
                        if (found != null) playerTransform = found;
                    }
                }

                if (cameraSr == null)
                {
                    Transform camNode = root.name == "Camera_C1_ReadOnly"
                        ? root.transform
                        : root.transform.Find("Camera_C1_ReadOnly");
                    if (camNode != null) cameraSr = camNode.GetComponent<SpriteRenderer>();
                }
            }

            if (cameraSr == null)
                throw new System.InvalidOperationException("场景中未找到 Camera_C1_ReadOnly。");

            Attach(cameraSr, null, playerTransform);

            Shader visionShader = Shader.Find(VisionShaderName);
            Material sharedVisionMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/AccessMaze/Generated/VisionMaterial.mat");
            if (visionShader != null && sharedVisionMat != null && sharedVisionMat.shader != visionShader)
            {
                sharedVisionMat.shader = visionShader;
                EditorUtility.SetDirty(sharedVisionMat);
            }

            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[IsometricCameraVisionBuilder] 已刷新地面遮挡范围与镜头投射光束：" + ScenePath);
        }

        public static ProjectedVisionCone Attach(
            SpriteRenderer camera,
            Collider2D legacyWallOccluder = null,
            Transform trackedTarget = null)
        {
            VisionConeSettings settings = AssetDatabase.LoadAssetAtPath<VisionConeSettings>(SettingsPath);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<VisionConeSettings>();
                AssetDatabase.CreateAsset(settings, SettingsPath);
            }

            Shader visionShader = Shader.Find(VisionShaderName)
                ?? Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (visionShader == null) throw new System.InvalidOperationException("缺少 URP 2D 视野着色器。");

            Material fillMaterial = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (fillMaterial == null)
            {
                fillMaterial = new Material(visionShader) { name = "CameraVisionMaterial" };
                AssetDatabase.CreateAsset(fillMaterial, MaterialPath);
            }
            else if (fillMaterial.shader != visionShader)
            {
                fillMaterial.shader = visionShader;
                EditorUtility.SetDirty(fillMaterial);
            }

            Material outlineMaterial = AssetDatabase.LoadAssetAtPath<Material>(OutlineMaterialPath);
            if (outlineMaterial == null)
            {
                Shader outlineShader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                if (outlineShader == null) throw new System.InvalidOperationException("缺少 URP 2D 非光照着色器。");
                outlineMaterial = new Material(outlineShader) { name = "CameraVisionOutlineMaterial" };
                AssetDatabase.CreateAsset(outlineMaterial, OutlineMaterialPath);
            }

            Transform existing = camera.transform.Find("VisionCone");
            ProjectedVisionCone vision;
            if (existing == null)
            {
                GameObject go = new GameObject("VisionCone", typeof(ProjectedVisionCone));
                Undo.RegisterCreatedObjectUndo(go, "添加监控范围");
                go.transform.SetParent(camera.transform, false);
                vision = go.GetComponent<ProjectedVisionCone>();
            }
            else
            {
                vision = existing.GetComponent<ProjectedVisionCone>();
                if (vision == null) vision = Undo.AddComponent<ProjectedVisionCone>(existing.gameObject);
            }

            Undo.RecordObject(vision, "配置实时遮挡监控范围");
            Undo.RecordObject(settings, "启用当前监控的镜头光束");
            settings.EnableBeam = true;

            Transform beamOrigin = camera.transform.Find("BeamOrigin");
            Vector3 defaultLensLocalPos = CameraLensAnchorUtility.ComputeLensLocalPosition(camera, camera.transform);
            if (beamOrigin == null)
            {
                var anchor = new GameObject("BeamOrigin");
                Undo.RegisterCreatedObjectUndo(anchor, "添加监控透镜锚点");
                beamOrigin = anchor.transform;
                beamOrigin.SetParent(camera.transform, false);
                // 首次创建按素材朝向精准定位蓝色透镜中心。
                beamOrigin.localPosition = defaultLensLocalPos;
            }
            else if (CameraLensAnchorUtility.ShouldAutoAlignExistingAnchor(beamOrigin.localPosition, camera, camera.transform))
            {
                // 仅当锚点仍停留在内置默认或历史错位坐标时自动校准，人工微调过的坐标保持不变。
                Undo.RecordObject(beamOrigin, "校准监控蓝色透镜锚点");
                beamOrigin.localPosition = defaultLensLocalPos;
                EditorUtility.SetDirty(beamOrigin);
            }

            Transform beamNode = camera.transform.Find("VisionBeam");
            if (beamNode == null)
            {
                var beamObject = new GameObject("VisionBeam", typeof(VisionBeamView));
                Undo.RegisterCreatedObjectUndo(beamObject, "添加监控镜头光束");
                beamNode = beamObject.transform;
                beamNode.SetParent(camera.transform, false);
            }
            VisionBeamView beam = beamNode.GetComponent<VisionBeamView>();
            if (beam == null) beam = Undo.AddComponent<VisionBeamView>(beamNode.gameObject);

            vision.ConfigureBeam(beamOrigin, beam);
            vision.Configure(settings, fillMaterial, outlineMaterial, trackedTarget);
            EditorUtility.SetDirty(settings);
            EditorUtility.SetDirty(vision);
            EditorSceneManager.MarkSceneDirty(camera.gameObject.scene);
            return vision;
        }

        /// <summary>
        /// 依据摄像头精灵与翻转状态计算蓝色透镜中心的默认局部坐标。
        /// </summary>
        public static Vector3 ComputeDefaultBeamOriginLocalPosition(Sprite sprite, bool flipX = false)
        {
            return CameraLensAnchorUtility.ComputeLensLocalPosition(sprite, flipX);
        }
    }
}
