using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace AccessMaze.Tests
{
    public sealed class PlayerInteractionPlayModeTests
    {
        private PrototypeSession session;
        private Keyboard keyboard;
        private Rigidbody2D body;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            yield return SceneManager.LoadSceneAsync("AuthorizationPrototype");
            yield return null;
            session = Object.FindFirstObjectByType<PrototypeSession>();
            body = session.Player.GetComponent<Rigidbody2D>();
            keyboard = InputSystem.AddDevice<Keyboard>();
            yield return Keys(0.08f);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            yield return null;
        }

        [UnityTest]
        public IEnumerator 靠近显示近身提示且暂停当帧隐藏()
        {
            Teleport(new Vector2(-10f, 2.3f));
            yield return Keys(0.1f);
            Transform prompt = session.Hud.transform.Find("近身交互提示");
            Assert.That(prompt, Is.Not.Null, "靠近终端应创建并显示角色旁的交互提示");
            Assert.That(prompt.gameObject.activeInHierarchy, Is.True);
            session.Pause.SetPaused(true);
            Assert.That(prompt.gameObject.activeInHierarchy, Is.False);
            session.Pause.SetPaused(false);
            yield return Keys(0.1f);
            Assert.That(prompt.gameObject.activeInHierarchy, Is.True);
            Teleport(new Vector2(-10f, 0f));
            yield return Keys(0.1f);
            Assert.That(prompt.gameObject.activeInHierarchy, Is.False);
        }

        [UnityTest]
        public IEnumerator 接入完成后隐藏提示且连续按键不会再次执行()
        {
            Teleport(new Vector2(-10f, 2.3f));
            yield return Keys(0.1f);
            var interactor = session.Player.GetComponent<PlayerInteractor>();
            int changes = 0;
            session.Changed += Count;
            void Count() => changes++;
            yield return Keys(0.15f, Key.E);
            Assert.That(session.Authorization.Connected, Is.True);
            Assert.That(interactor.IsPromptVisible, Is.False);
            int afterConnect = changes;
            yield return Keys(0.08f);
            yield return Keys(0.15f, Key.E);
            Assert.That(changes, Is.EqualTo(afterConnect));
            session.Changed -= Count;
            Assert.That(interactor.Prompt, Does.Contain("Tab"));
        }

        [UnityTest]
        public IEnumerator 按住进入范围开始读取且松开离开和禁用均取消()
        {
            session.Connect();
            Teleport(new Vector2(8.2f, -4f));
            yield return Keys(0.1f, Key.E);
            Assert.That(session.ReadProgress, Is.Zero);
            Teleport(new Vector2(8.2f, -2.7f));
            yield return Keys(0.25f, Key.E);
            Assert.That(session.ReadProgress, Is.GreaterThan(0.1f));
            yield return Keys(0.08f);
            Assert.That(session.ReadProgress, Is.Zero);
            yield return Keys(0.2f, Key.E);
            Teleport(new Vector2(8.2f, -4f));
            yield return Keys(0.08f, Key.E);
            Assert.That(session.ReadProgress, Is.Zero);
            Teleport(new Vector2(8.2f, -2.7f));
            yield return Keys(0.2f, Key.E);
            var data = Object.FindFirstObjectByType<DataTerminalInteraction>();
            data.enabled = false;
            Assert.That(session.ReadProgress, Is.Zero);
            yield return Keys(0.1f, Key.E);
            Assert.That(session.Player.GetComponent<PlayerInteractor>().IsPromptVisible, Is.False);
            data.enabled = true;
            yield return Keys(3.2f, Key.E);
            Assert.That(session.DataRead, Is.True);
            Assert.That(session.Player.GetComponent<PlayerInteractor>().IsPromptVisible, Is.False);
            Teleport(new Vector2(10.3f, -4.8f));
            yield return Keys(0.1f);
            Assert.That(session.Completed, Is.True);
            Assert.That(session.Hud.GetComponent<InteractionPromptPresenter>().IsVisible, Is.False);
        }

        [UnityTest]
        public IEnumerator 长按进度条同步读取并在松开离开暂停和完成时正确显示()
        {
            var presenter = session.Hud.GetComponent<InteractionPromptPresenter>();
            Teleport(new Vector2(-10f, 2.3f));
            yield return Keys(0.1f);
            Transform track = presenter.View.Find("长按进度条");
            Assert.That(track, Is.Not.Null, "近身提示应提供长按进度条");
            Assert.That(track.gameObject.activeSelf, Is.False, "单次按键目标不显示进度条");

            session.Connect();
            Teleport(new Vector2(8.2f, -2.7f));
            yield return Keys(0.1f);
            var fill = (RectTransform)track.Find("进度填充");
            Assert.That(track.gameObject.activeInHierarchy, Is.True);
            Assert.That(fill.anchorMax.x, Is.Zero);
            yield return Keys(0.35f, Key.E);
            Assert.That(fill.anchorMax.x, Is.GreaterThan(0f).And.LessThan(1f));
            // 协程断言先于 LateUpdate，允许当前帧尚未呈现的读取增量。
            Assert.That(fill.anchorMax.x,
                Is.EqualTo(session.ReadProgress / session.Settings.ReadDuration)
                    .Within(Time.deltaTime / session.Settings.ReadDuration + 0.001f));

            session.Pause.SetPaused(true);
            float frozen = fill.anchorMax.x;
            Assert.That(track.gameObject.activeInHierarchy, Is.False);
            yield return Keys(0.1f, Key.E);
            Assert.That(fill.anchorMax.x, Is.EqualTo(frozen));
            session.Pause.SetPaused(false);
            yield return Keys(0.15f, Key.E);
            Assert.That(track.gameObject.activeInHierarchy, Is.True);
            Assert.That(fill.anchorMax.x, Is.GreaterThan(frozen));

            yield return Keys(0.08f);
            Assert.That(fill.anchorMax.x, Is.Zero, "松开按键清空显示进度");
            yield return Keys(0.2f, Key.E);
            Teleport(new Vector2(8.2f, -4f));
            yield return Keys(0.1f, Key.E);
            Assert.That(track.gameObject.activeInHierarchy, Is.False);
            Teleport(new Vector2(8.2f, -2.7f));
            yield return Keys(0.08f);
            Assert.That(fill.anchorMax.x, Is.Zero, "重新靠近不得残留上次进度");

            yield return Keys(session.Settings.ReadDuration + 0.2f, Key.E);
            Assert.That(session.DataRead, Is.True);
            Assert.That(track.gameObject.activeInHierarchy, Is.False, "读取完成撤下提示");
        }

        [UnityTest]
        public IEnumerator 读取遇墙取消且遮挡消失后可重新开始()
        {
            session.Connect();
            Teleport(new Vector2(8.2f, -2.9f));
            yield return Keys(0.2f, Key.E);
            var wall = new GameObject("测试遮挡", typeof(BoxCollider2D));
            wall.layer = 9;
            wall.transform.position = new Vector3(8.2f, -2.55f, 0f);
            wall.transform.localScale = new Vector3(0.8f, 0.08f, 1f);
            Physics2D.SyncTransforms();
            yield return Keys(0.1f, Key.E);
            Assert.That(session.ReadProgress, Is.Zero);
            Assert.That(session.Player.GetComponent<PlayerInteractor>().IsPromptVisible, Is.False);
            Object.Destroy(wall);
            yield return Keys(0.2f, Key.E);
            Assert.That(session.ReadProgress, Is.GreaterThan(0f));
        }

        [UnityTest]
        public IEnumerator 暂停冻结读取且恢复按当前按键状态继续或清零()
        {
            session.Connect();
            Teleport(new Vector2(8.2f, -2.7f));
            yield return Keys(0.2f, Key.E);
            session.Pause.SetPaused(true);
            float frozen = session.ReadProgress;
            yield return Keys(0.2f, Key.E);
            Assert.That(session.ReadProgress, Is.EqualTo(frozen));
            session.Pause.SetPaused(false);
            yield return Keys(0.15f, Key.E);
            Assert.That(session.ReadProgress, Is.GreaterThan(frozen));
            session.Pause.SetPaused(true);
            frozen = session.ReadProgress;
            yield return Keys(0.15f);
            Assert.That(session.ReadProgress, Is.EqualTo(frozen));
            session.Pause.SetPaused(false);
            yield return Keys(0.08f);
            Assert.That(session.ReadProgress, Is.Zero);
        }

        [UnityTest]
        public IEnumerator 最近目标优先且等距保留当前目标切换时取消读取()
        {
            var interactor = session.Player.GetComponent<PlayerInteractor>();
            var maintenance = Object.FindFirstObjectByType<MaintenanceTerminalInteraction>();
            var data = Object.FindFirstObjectByType<DataTerminalInteraction>();
            // 模拟刚体插值在相等距离附近产生的微小位置误差。
            Teleport(new Vector2(-10f + 0.000001f, 0f));
            maintenance.transform.position = new Vector3(-9f, 0f, 0f);
            data.transform.position = new Vector3(-10.5f, 0f, 0f);
            yield return Keys(0.1f);
            Assert.That(interactor.CurrentTarget, Is.SameAs(data));
            maintenance.transform.position = new Vector3(-9.5f, 0f, 0f);
            yield return Keys(0.1f);
            Assert.That(interactor.CurrentTarget, Is.SameAs(data),
                "微小位置误差不应打断等距目标：玩家=" + session.Player.position.ToString("R")
                + "，维护距离平方=" + (maintenance.transform.position - session.Player.position).sqrMagnitude.ToString("R")
                + "，数据距离平方=" + (data.transform.position - session.Player.position).sqrMagnitude.ToString("R"));
            yield return Keys(0.2f, Key.E);
            Assert.That(interactor.CurrentTarget, Is.SameAs(data), "等距情况下按住 E 不应改变当前目标");
            Assert.That(session.ReadProgress, Is.GreaterThan(0f),
                "读取状态：按住=" + interactor.Input.InteractHeld + "，运行=" + session.Pause.IsRunning
                + "，位置=" + session.Player.position + "，目标可用=" + data.CanInteract);
            maintenance.transform.position = new Vector3(-9.8f, 0f, 0f);
            yield return Keys(0.1f, Key.E);
            Assert.That(interactor.CurrentTarget, Is.SameAs(maintenance));
            Assert.That(session.ReadProgress, Is.Zero);
            Assert.That(session.Authorization.Connected, Is.False, "持续按住时切换到单次目标不得误触接入");
            yield return Keys(0.08f);
            yield return Keys(0.08f, Key.E);
            Assert.That(session.Authorization.Connected, Is.True);
        }

        [UnityTest]
        public IEnumerator 提示适配镜头与画面比例且不拦截点击()
        {
            Teleport(new Vector2(-10f, 2.3f));
            yield return Keys(0.2f);
            var presenter = session.Hud.GetComponent<InteractionPromptPresenter>();
            var canvasRect = (RectTransform)session.Hud.transform;
            foreach (Graphic graphic in presenter.View.GetComponentsInChildren<Graphic>())
                Assert.That(graphic.raycastTarget, Is.False);
            foreach (float aspect in new[] { 16f / 9f, 9f / 16f, 32f / 9f })
            {
                Camera.main.aspect = aspect;
                yield return Keys(0.2f);
                var corners = new Vector3[4];
                presenter.View.GetWorldCorners(corners);
                foreach (Vector3 corner in corners)
                {
                    Vector3 local = canvasRect.InverseTransformPoint(corner);
                    Assert.That(local.x, Is.InRange(canvasRect.rect.xMin, canvasRect.rect.xMax));
                    Assert.That(local.y, Is.InRange(canvasRect.rect.yMin, canvasRect.rect.yMax));
                }
            }
            Camera.main.ResetAspect();
            Vector3 first = presenter.View.position;
            Teleport(new Vector2(-10.5f, 2.3f));
            yield return Keys(0.2f);
            Assert.That(Vector3.Distance(first, presenter.View.position), Is.GreaterThan(0.01f));
            Assert.That(presenter.View.lossyScale.x, Is.GreaterThan(0f));
            Assert.That(presenter.View.rotation, Is.EqualTo(Quaternion.identity));
            var key = (RectTransform)presenter.View.Find("E键帽");
            float minY = key.anchoredPosition.y;
            float maxY = minY;
            for (int i = 0; i < 8; i++)
            {
                yield return Keys(0.08f);
                minY = Mathf.Min(minY, key.anchoredPosition.y);
                maxY = Mathf.Max(maxY, key.anchoredPosition.y);
            }
            Assert.That(maxY - minY, Is.GreaterThan(0f));
        }

        private void Teleport(Vector2 position)
        {
            body.position = position;
            body.linearVelocity = Vector2.zero;
            Physics2D.SyncTransforms();
        }

        private IEnumerator Keys(float duration, params Key[] keys)
        {
            float end = Time.realtimeSinceStartup + duration;
            int frames = 0;
            do
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
                yield return null;
                frames++;
            // 慢帧时也等待输入消费及交互更新，避免只排队尚未执行就断言。
            } while (frames < 3 || Time.realtimeSinceStartup < end);
        }
    }
}
