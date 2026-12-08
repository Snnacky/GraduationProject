using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace AccessMaze.Editor
{
    public static class PlayerCameraBuilder
    {
        public const string SettingsPath = "Assets/AccessMaze/Generated/PlayerCameraSettings.asset";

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
