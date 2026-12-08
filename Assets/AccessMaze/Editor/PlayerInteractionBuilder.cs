using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AccessMaze.Editor
{
    public static class PlayerInteractionBuilder
    {
        public const string SettingsPath = "Assets/AccessMaze/Generated/InteractionPromptSettings.asset";

        [MenuItem("权限迷城/接入E键交互提示")]
        public static void ApplyToOpenScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请先退出运行模式，再接入交互提示。");
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != PrototypeSceneBuilder.ScenePath)
                throw new InvalidOperationException("请先打开授权原型场景。");
            var session = UnityEngine.Object.FindFirstObjectByType<PrototypeSession>();
            if (session == null || session.Player == null || session.Hud == null)
                throw new InvalidOperationException("场景缺少关卡系统、玩家或界面。");
            Apply(session);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }

        public static void Apply(PrototypeSession session)
        {
            var interactor = session.Player.GetComponent<PlayerInteractor>();
            if (interactor == null) throw new InvalidOperationException("玩家缺少交互控制器。");
            if (interactor.MaintenanceTerminal == null || interactor.DataTerminal == null)
                throw new InvalidOperationException("交互控制器缺少用于迁移的终端引用。");
            var maintenance = Ensure<MaintenanceTerminalInteraction>(interactor.MaintenanceTerminal.gameObject);
            var data = Ensure<DataTerminalInteraction>(interactor.DataTerminal.gameObject);
            Undo.RecordObject(maintenance, "配置维护交互");
            Undo.RecordObject(data, "配置数据交互");
            maintenance.Configure(session);
            data.Configure(session);
            EditorUtility.SetDirty(maintenance);
            EditorUtility.SetDirty(data);

            // 保留已有目标的顺序及额外配置，仅补齐缺少的终端。
            var targets = new List<InteractableTarget>(interactor.Targets.Count + 2);
            for (int i = 0; i < interactor.Targets.Count; i++)
                if (interactor.Targets[i] != null && !targets.Contains(interactor.Targets[i])) targets.Add(interactor.Targets[i]);
            if (!targets.Contains(maintenance)) targets.Add(maintenance);
            if (!targets.Contains(data)) targets.Add(data);
            Undo.RecordObject(interactor, "迁移交互目标列表");
            interactor.ConfigureTargets(targets.ToArray());
            EditorUtility.SetDirty(interactor);

            InteractionPromptSettings config = session.Hud.InteractionSettings;
            if (config == null) config = AssetDatabase.LoadAssetAtPath<InteractionPromptSettings>(SettingsPath);
            if (config == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath));
                AssetDatabase.Refresh();
                config = ScriptableObject.CreateInstance<InteractionPromptSettings>();
                AssetDatabase.CreateAsset(config, SettingsPath);
            }
            Undo.RecordObject(session.Hud, "绑定交互提示配置");
            session.Hud.InteractionSettings = config;
            EditorUtility.SetDirty(session.Hud);
        }

        private static T Ensure<T>(GameObject target) where T : Component
        {
            var component = target.GetComponent<T>();
            return component != null ? component : Undo.AddComponent<T>(target);
        }
    }
}
