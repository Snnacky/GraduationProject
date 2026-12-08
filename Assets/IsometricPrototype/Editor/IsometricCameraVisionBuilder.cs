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
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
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
            Debug.Log("[IsometricCameraVisionBuilder] Refreshed real-time occluded vision cone in " + ScenePath);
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
            vision.Configure(settings, fillMaterial, outlineMaterial, trackedTarget);
            EditorUtility.SetDirty(settings);
            EditorUtility.SetDirty(vision);
            EditorSceneManager.MarkSceneDirty(camera.gameObject.scene);
            return vision;
        }
    }
}
