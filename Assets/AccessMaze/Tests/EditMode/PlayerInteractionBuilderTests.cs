using AccessMaze.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AccessMaze.Tests
{
    public sealed class PlayerInteractionBuilderTests
    {
        [Test]
        public void 重复接入保留配置且不重复目标组件()
        {
            var preview = EditorSceneManager.NewPreviewScene();
            var root = new GameObject("交互接入测试");
            SceneManager.MoveGameObjectToScene(root, preview);
            var custom = ScriptableObject.CreateInstance<InteractionPromptSettings>();
            try
            {
                var session = root.AddComponent<PrototypeSession>();
                var player = new GameObject("玩家");
                player.transform.SetParent(root.transform);
                session.Player = player.transform;
                var interactor = player.AddComponent<PlayerInteractor>();
                interactor.Session = session;
                var maintenance = new GameObject("维护终端");
                maintenance.transform.SetParent(root.transform);
                var data = new GameObject("数据台");
                data.transform.SetParent(root.transform);
                interactor.MaintenanceTerminal = maintenance.transform;
                interactor.DataTerminal = data.transform;
                var hud = new GameObject("界面", typeof(RectTransform));
                hud.transform.SetParent(root.transform);
                session.Hud = hud.AddComponent<PrototypeHud>();
                custom.ScreenOffset = new Vector2(47f, 29f);
                custom.FramesPerSecond = 11f;
                session.Hud.InteractionSettings = custom;
                PlayerInteractionBuilder.Apply(session);
                var first = interactor.Targets[0];
                var second = interactor.Targets[1];
                PlayerInteractionBuilder.Apply(session);
                Assert.That(interactor.Targets.Count, Is.EqualTo(2));
                Assert.That(interactor.Targets[0], Is.SameAs(first));
                Assert.That(interactor.Targets[1], Is.SameAs(second));
                Assert.That(maintenance.GetComponents<MaintenanceTerminalInteraction>().Length, Is.EqualTo(1));
                Assert.That(data.GetComponents<DataTerminalInteraction>().Length, Is.EqualTo(1));
                Assert.That(session.Hud.InteractionSettings, Is.SameAs(custom));
                Assert.That(custom.ScreenOffset, Is.EqualTo(new Vector2(47f, 29f)));
                Assert.That(custom.FramesPerSecond, Is.EqualTo(11f));
                Assert.That(AssetDatabase.LoadAssetAtPath<InteractionPromptSettings>(PlayerInteractionBuilder.SettingsPath), Is.Not.Null);
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(custom);
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }
    }
}
