using System.IO;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AccessMaze.Tests
{
    public sealed class IsolationSceneAcceptanceTests
    {
        [Test]
        public void 隔离关卡具备可打开的独立场景()
        {
            Assert.That(File.Exists("Assets/AccessMaze/Scenes/IsolationPrototype.unity"), Is.True,
                "需要新增可通关的隔离作业场景。");
        }

        [Test]
        public void 隔离场景所有可见外观都绑定有效贴图()
        {
            Scene previous = SceneManager.GetActiveScene();
            Scene scene = SceneManager.GetSceneByPath("Assets/AccessMaze/Scenes/IsolationPrototype.unity");
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene("Assets/AccessMaze/Scenes/IsolationPrototype.unity", OpenSceneMode.Additive);
            try
            {
                foreach (GameObject root in scene.GetRootGameObjects())
                    foreach (SpriteRenderer renderer in root.GetComponentsInChildren<SpriteRenderer>(true))
                        if (renderer.enabled)
                        {
                            Assert.That(renderer.sprite, Is.Not.Null, renderer.name + " 的贴图引用丢失。");
                            if (renderer.name == "设施地板")
                            {
                                Assert.That(renderer.drawMode, Is.EqualTo(SpriteDrawMode.Tiled));
                                Assert.That(renderer.size.x, Is.GreaterThanOrEqualTo(24f));
                                Assert.That(renderer.size.y, Is.GreaterThanOrEqualTo(14f));
                            }
                        }
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            }
        }
    }
}
