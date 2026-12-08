using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AccessMaze.Editor
{
    public static class PlayerCameraBuilder
    {
        public const string SettingsPath = "Assets/AccessMaze/Generated/PlayerCameraSettings.asset";

        [MenuItem("权限迷城/接入玩家跟随镜头")]
        public static void ApplyToOpenScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请先退出运行模式，再接入玩家镜头。");
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != PrototypeSceneBuilder.ScenePath)
                throw new InvalidOperationException("请先打开授权原型场景。");
            var session = UnityEngine.Object.FindFirstObjectByType<PrototypeSession>();
            if (session == null || session.Player == null || Camera.main == null)
                throw new InvalidOperationException("场景缺少玩家或主相机。");
            Apply(Camera.main, session.Player);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }

        public static void Apply(Camera camera, Transform player)
        {
            var follow = camera.GetComponent<PlayerCameraFollow>();
            if (follow == null) follow = Undo.AddComponent<PlayerCameraFollow>(camera.gameObject);
            PlayerCameraSettings config = follow.Settings;
            if (config == null) config = AssetDatabase.LoadAssetAtPath<PlayerCameraSettings>(SettingsPath);
            if (config == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath));
                AssetDatabase.Refresh();
                config = ScriptableObject.CreateInstance<PlayerCameraSettings>();
                AssetDatabase.CreateAsset(config, SettingsPath);
            }
            Undo.RecordObject(follow, "绑定玩家镜头");
            Undo.RecordObject(camera, "调整镜头取景");
            Undo.RecordObject(camera.transform, "对齐玩家镜头");
            follow.Configure(player, config);
            EditorUtility.SetDirty(follow);
            EditorUtility.SetDirty(camera);
        }
    }
}
