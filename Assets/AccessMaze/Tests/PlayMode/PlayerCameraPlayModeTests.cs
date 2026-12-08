using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace AccessMaze.Tests
{
    public sealed class PlayerCameraPlayModeTests
    {
        private Camera camera;
        private PrototypeSession session;
        private Rigidbody2D body;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            yield return SceneManager.LoadSceneAsync("AuthorizationPrototype");
            yield return null;
            camera = Camera.main;
            session = Object.FindFirstObjectByType<PrototypeSession>();
            session.Player.GetComponent<PlayerMotor>().enabled = false;
            body = session.Player.GetComponent<Rigidbody2D>();
            body.simulated = false;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            camera.ResetAspect();
            yield return null;
        }

        [UnityTest]
        public IEnumerator 近景斜俯视镜头跟随玩家移动()
        {
            Assert.That(camera.orthographic, Is.True);
            Assert.That(camera.orthographicSize, Is.LessThan(6f));
            Assert.That(camera.transform.eulerAngles.x, Is.InRange(5f, 35f));
            MovePlayer(new Vector2(-2f, -2f));
            yield return new WaitForSecondsRealtime(0.8f);
            float previousX = GroundPoint(new Vector2(0.5f, 0.5f)).x;
            MovePlayer(new Vector2(1f, -2f));
            yield return new WaitForSecondsRealtime(0.8f);
            Assert.That(GroundPoint(new Vector2(0.5f, 0.5f)).x - previousX, Is.EqualTo(3f).Within(0.06f));
            Assert.That(camera.WorldToViewportPoint(session.Player.position).x, Is.EqualTo(0.5f).Within(0.02f));
        }

        [UnityTest]
        public IEnumerator 不同比例和四角位置均不露出关卡外空白()
        {
            float[] aspects = { 16f / 9f, 9f / 16f, 32f / 9f };
            Vector2[] positions = { new Vector2(-11f, -6f), new Vector2(-11f, 6f), new Vector2(11f, -6f), new Vector2(11f, 6f) };
            Vector2[] corners = { Vector2.zero, Vector2.right, Vector2.up, Vector2.one };
            foreach (float aspect in aspects)
            {
                camera.aspect = aspect;
                foreach (Vector2 position in positions)
                {
                    MovePlayer(position);
                    yield return new WaitForSecondsRealtime(0.8f);
                    foreach (Vector2 corner in corners)
                    {
                        Vector3 point = GroundPoint(corner);
                        Assert.That(point.x, Is.InRange(-12.01f, 12.01f));
                        Assert.That(point.y, Is.InRange(-7.01f, 7.01f));
                    }
                    Vector3 playerViewport = camera.WorldToViewportPoint(session.Player.position);
                    Assert.That(playerViewport.x, Is.InRange(0f, 1f));
                    Assert.That(playerViewport.y, Is.InRange(0f, 1f));
                }
            }
        }

        [UnityTest]
        public IEnumerator 战术暂停当帧冻结镜头并在恢复后继续跟随()
        {
            MovePlayer(new Vector2(-2f, -2f));
            yield return new WaitForSecondsRealtime(0.8f);
            MovePlayer(new Vector2(2f, -2f));
            session.Pause.SetPaused(true);
            Vector3 before = camera.transform.position;
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.That(Vector3.Distance(before, camera.transform.position), Is.LessThan(0.001f));
            session.Pause.SetPaused(false);
            yield return new WaitForSecondsRealtime(0.8f);
            Assert.That(GroundPoint(new Vector2(0.5f, 0.5f)).x, Is.EqualTo(2f).Within(0.06f));
        }

        private void MovePlayer(Vector2 position)
        {
            body.position = position;
            session.Player.position = new Vector3(position.x, position.y, 0f);
            Physics2D.SyncTransforms();
        }

        private Vector3 GroundPoint(Vector2 viewport)
        {
            Ray ray = camera.ViewportPointToRay(new Vector3(viewport.x, viewport.y, 0f));
            var plane = new Plane(Vector3.forward, Vector3.zero);
            Assert.That(plane.Raycast(ray, out float distance), Is.True);
            return ray.GetPoint(distance);
        }
    }
}
