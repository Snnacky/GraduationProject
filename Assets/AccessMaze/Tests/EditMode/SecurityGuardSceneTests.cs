using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AccessMaze.Tests
{
    public sealed class SecurityGuardSceneTests
    {
        [TestCase("AuthorizationPrototype")]
        [TestCase("IsolationPrototype")]
        public void 两个关卡均配置安保机器人(string name)
        {
            Scene scene = EditorSceneManager.OpenPreviewScene("Assets/AccessMaze/Scenes/" + name + ".unity");
            try
            {
                int count = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true))
                    .Count(component => component != null && component.GetType().Name == "SecurityGuard");
                Assert.That(count, Is.EqualTo(1), "关卡缺少安保机器人，中央警报不会引发调查或捕获");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
