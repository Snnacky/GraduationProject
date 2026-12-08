using System;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AccessMaze.Tests
{
    public sealed class DoorPresentationTests
    {
        [Test]
        public void 门框嵌入墙体并完整覆盖原有门洞()
        {
            Inspect(session =>
            {
                var visual = session.Door.GetComponent<IsolationDevicePresenter>().Visual;
                Bounds bounds = visual.bounds;
                foreach (var renderer in session.Door.GetComponentsInChildren<SpriteRenderer>())
                    if (renderer.name == "门框外观") bounds.Encapsulate(renderer.bounds);
                Vector3 origin = session.Door.transform.position;
                Assert.That(bounds.min.y, Is.LessThanOrEqualTo(origin.y - 1.2f));
                Assert.That(bounds.max.y, Is.GreaterThanOrEqualTo(origin.y + 1.2f));
                Assert.That(bounds.size.x, Is.LessThanOrEqualTo(0.85f), "门框宽度应与竖墙厚度协调。");
            });
        }

        [Test]
        public void 门框两端具备独立于活动门板的实体阻挡()
        {
            Inspect(session =>
            {
                var north = session.Door.transform.Find("北侧门框");
                var south = session.Door.transform.Find("南侧门框");
                Assert.That(north, Is.Not.Null);
                Assert.That(south, Is.Not.Null);
                var northCollider = north.GetComponent<BoxCollider2D>();
                var southCollider = south.GetComponent<BoxCollider2D>();
                Assert.That(northCollider.enabled && southCollider.enabled, Is.True);
                Assert.That(northCollider.isTrigger || southCollider.isTrigger, Is.False);
                Assert.That(northCollider, Is.Not.SameAs(session.Door.Barrier));
                Assert.That(southCollider, Is.Not.SameAs(session.Door.Barrier));
                Assert.That(northCollider.bounds.min.y, Is.GreaterThan(session.Door.transform.position.y));
                Assert.That(southCollider.bounds.max.y, Is.LessThan(session.Door.transform.position.y));
            });
        }

        private static void Inspect(Action<PrototypeSession> inspect)
        {
            const string path = "Assets/AccessMaze/Scenes/IsolationPrototype.unity";
            Scene previous = SceneManager.GetActiveScene();
            Scene scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                PrototypeSession session = null;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    session = root.GetComponentInChildren<PrototypeSession>();
                    if (session != null) break;
                }
                Assert.That(session, Is.Not.Null);
                inspect(session);
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            }
        }
    }
}
