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
    public sealed class PrototypePlayModeTests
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
            yield return Keys(0.06f);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            yield return null;
        }

        [UnityTest]
        public IEnumerator 完整通关使用真实移动交互和界面按钮()
        {
            Assert.That(session.Request(session.Door), Is.EqualTo(AuthorizationResult.NotConnected));
            yield return MoveTo(new Vector2(-10f, 2f));
            yield return Tap(Key.E);
            Assert.That(session.Authorization.Connected, Is.True);
            yield return Tap(Key.Tab);
            Assert.That(session.Pause.IsPaused, Is.True);
            Assert.That(session.Hud.TacticalVisible, Is.True);
            session.Hud.SelectDevice(session.SecurityCamera);
            GameObject.Find("分配令牌").GetComponent<Button>().onClick.Invoke();
            Assert.That(session.Authorization.Owner, Is.SameAs(session.SecurityCamera));
            Assert.That(session.Request(session.Door), Is.EqualTo(AuthorizationResult.Busy));
            yield return Tap(Key.Tab);
            yield return MoveTo(new Vector2(-9f, 1f));
            yield return MoveTo(new Vector2(-0.2f, 1f));
            yield return MoveTo(new Vector2(-0.2f, -2.5f));
            yield return MoveTo(new Vector2(1f, -2.5f));
            Assert.That(session.SecurityCamera.AlarmCount, Is.Zero);
            yield return Tap(Key.Tab);
            session.Hud.SelectDevice(session.SecurityCamera);
            GameObject.Find("撤销授权").GetComponent<Button>().onClick.Invoke();
            session.Hud.SelectDevice(session.Door);
            GameObject.Find("分配令牌").GetComponent<Button>().onClick.Invoke();
            Assert.That(session.Authorization.OccupiedCount, Is.EqualTo(1));
            Assert.That(session.Door.Mechanism.State, Is.EqualTo(DoorState.Opening));
            yield return Keys(0.2f);
            Assert.That(session.Door.Mechanism.State, Is.EqualTo(DoorState.Opening));
            yield return Tap(Key.Tab);
            yield return new WaitForSeconds(0.4f);
            yield return MoveTo(new Vector2(6.2f, -2.5f));
            yield return MoveTo(new Vector2(8.2f, -2.7f));
            yield return Keys(0.6f, Key.E);
            Assert.That(session.ReadProgress, Is.GreaterThan(0.3f));
            yield return Keys(0.1f);
            Assert.That(session.ReadProgress, Is.Zero);
            yield return Keys(3.3f, Key.E);
            Assert.That(session.DataRead, Is.True);
            yield return MoveTo(new Vector2(10.3f, -4.8f));
            Assert.That(session.Completed, Is.True);
        }

        [UnityTest]
        public IEnumerator 暂停授权门禁应提示等待恢复并可点击继续()
        {
            session.Connect();
            session.Pause.SetPaused(true);
            session.Hud.SelectDevice(session.Door);
            GameObject.Find("分配令牌").GetComponent<Button>().onClick.Invoke();
            yield return Keys(0.12f);
            Assert.That(session.Pause.IsPaused, Is.True);
            Assert.That(session.Door.Mechanism.State, Is.EqualTo(DoorState.Opening));
            Assert.That(VisibleHudText(), Does.Contain("等待恢复后开启"));
            Assert.That(VisibleHudText(), Does.Not.Contain("正在开启"));
            Assert.That(session.Notice, Does.Contain("Tab"));
            GameObject resume = GameObject.Find("恢复时间并执行（Tab）");
            Assert.That(resume, Is.Not.Null);
            resume.GetComponent<Button>().onClick.Invoke();
            Assert.That(session.Pause.IsPaused, Is.False);
            Assert.That(session.Hud.TacticalVisible, Is.False);
            yield return new WaitForSeconds(0.4f);
            Assert.That(session.Door.Mechanism.State, Is.EqualTo(DoorState.Open));
        }

        [UnityTest]
        public IEnumerator 暂停撤销门禁应提示等待关闭且继续占用令牌()
        {
            session.Connect();
            session.Request(session.Door);
            yield return new WaitForSeconds(0.4f);
            session.Pause.SetPaused(true);
            session.Hud.SelectDevice(session.Door);
            GameObject.Find("撤销授权").GetComponent<Button>().onClick.Invoke();
            yield return Keys(0.12f);
            Assert.That(VisibleHudText(), Does.Contain("等待恢复后关闭"));
            Assert.That(VisibleHudText(), Does.Not.Contain("正在关闭"));
            Assert.That(session.Authorization.Owner, Is.SameAs(session.Door));
            GameObject.Find("恢复时间并执行（Tab）").GetComponent<Button>().onClick.Invoke();
            yield return new WaitForSeconds(0.4f);
            Assert.That(session.Authorization.Owner, Is.Null);
        }

        private string VisibleHudText()
        {
            Text[] texts = session.Hud.GetComponentsInChildren<Text>();
            var builder = new System.Text.StringBuilder();
            foreach (Text text in texts) builder.AppendLine(text.text);
            return builder.ToString();
        }

        [UnityTest]
        public IEnumerator 门口等待与关闭中重新进入不会提前返还令牌()
        {
            session.Connect();
            session.Request(session.Door);
            yield return new WaitForSeconds(0.4f);
            Teleport(new Vector2(5f, -2.5f));
            yield return null;
            session.Revoke(session.Door);
            yield return null;
            Assert.That(session.Door.Mechanism.State, Is.EqualTo(DoorState.WaitingToClose));
            yield return new WaitForSeconds(0.35f);
            Assert.That(session.Authorization.Owner, Is.SameAs(session.Door));
            session.Pause.SetPaused(true);
            Assert.That(session.Request(session.SecurityCamera), Is.EqualTo(AuthorizationResult.Busy));
            Assert.That(session.Revoke(session.Door), Is.EqualTo(AuthorizationResult.Releasing));
            yield return Keys(0.2f);
            Assert.That(session.Door.Mechanism.State, Is.EqualTo(DoorState.WaitingToClose));
            session.Pause.SetPaused(false);
            Teleport(new Vector2(4f, -2.5f));
            yield return new WaitForSeconds(0.12f);
            Assert.That(session.Door.Mechanism.State, Is.EqualTo(DoorState.Closing));
            Teleport(new Vector2(5f, -2.5f));
            yield return null;
            Assert.That(session.Door.Mechanism.State, Is.EqualTo(DoorState.WaitingToClose));
            Assert.That(session.Door.Barrier.enabled, Is.False);
            Teleport(new Vector2(4f, -2.5f));
            yield return new WaitForSeconds(0.4f);
            Assert.That(session.Authorization.Owner, Is.Null);
            Assert.That(session.Door.Mechanism.State, Is.EqualTo(DoorState.Closed));
        }

        [UnityTest]
        public IEnumerator 摄像头遮挡报警与暂停倒计时正确()
        {
            session.Connect();
            Assert.That(session.SecurityCamera.CanSee(new Vector2(-3f, 1f)), Is.True);
            Assert.That(session.SecurityCamera.CanSee(new Vector2(1f, -2.5f)), Is.False);
            Assert.That(session.SecurityCamera.CanSee(new Vector2(5f, -2.5f)), Is.False);
            Assert.That(session.SecurityCamera.CanSee(new Vector2(-3f, -1f)), Is.False);
            Teleport(new Vector2(-3f, 1f));
            yield return new WaitForSeconds(1.5f);
            Assert.That(session.SecurityCamera.AlarmCount, Is.EqualTo(1));
            Assert.That(session.Door.LockRemaining, Is.GreaterThan(7f));
            Assert.That(session.Request(session.Door), Is.EqualTo(AuthorizationResult.Locked));
            session.Request(session.SecurityCamera);
            Assert.That(session.SecurityCamera.Detection, Is.Zero);
            session.Pause.SetPaused(true);
            float remaining = session.Door.LockRemaining;
            yield return Keys(0.3f);
            Assert.That(session.Door.LockRemaining, Is.EqualTo(remaining));
            session.Pause.SetPaused(false);
            Assert.That(session.Door.LockRemaining, Is.GreaterThan(0f));
            // 机器人已收到报告，先离开目击位置再验证门禁倒计时。
            Teleport(new Vector2(-10f, -2f));
            yield return new WaitForSeconds(8.1f);
            Assert.That(session.Door.CanAuthorize, Is.True);
        }

        [UnityTest]
        public IEnumerator 连续三次重试恢复关卡状态()
        {
            for (int i = 0; i < 3; i++)
            {
                session.Connect();
                session.Request(session.SecurityCamera);
                session.Pause.SetPaused(true);
                session.Restart();
                yield return null;
                yield return null;
                session = Object.FindFirstObjectByType<PrototypeSession>();
                Assert.That(session.Authorization.Connected, Is.False);
                Assert.That(session.Authorization.Owner, Is.Null);
                Assert.That(session.Pause.IsPaused, Is.False);
                Assert.That(session.DataRead, Is.False);
                Assert.That(session.Completed, Is.False);
                Assert.That(Time.timeScale, Is.EqualTo(1f));
            }
        }

        [UnityTest]
        public IEnumerator 暂停冻结读取与移动且潜行速度正确()
        {
            session.Connect();
            Teleport(new Vector2(8.2f, -2.7f));
            yield return Keys(0.4f, Key.E);
            Assert.That(session.ReadProgress, Is.GreaterThan(0f));
            session.Pause.SetPaused(true);
            float progress = session.ReadProgress;
            Vector2 position = body.position;
            yield return Keys(0.3f, Key.E, Key.D);
            Assert.That(session.ReadProgress, Is.EqualTo(progress));
            Assert.That(Vector2.Distance(position, body.position), Is.LessThan(0.001f));
            session.Pause.SetPaused(false);
            yield return Keys(0.1f);
            Assert.That(session.ReadProgress, Is.Zero);
            Teleport(new Vector2(-10f, -2f));
            yield return Keys(0.15f, Key.W, Key.D);
            Assert.That(body.linearVelocity.magnitude, Is.EqualTo(3f).Within(0.01f));
            yield return Keys(0.15f, Key.W, Key.D, Key.LeftShift);
            Assert.That(body.linearVelocity.magnitude, Is.EqualTo(1.5f).Within(0.01f));
        }

        [UnityTest]
        public IEnumerator 实体墙阻止绕过走廊()
        {
            Teleport(new Vector2(-8f, -2f));
            yield return Keys(0.8f, Key.D);
            Assert.That(body.position.x, Is.LessThan(-7.4f));
        }

        private void Teleport(Vector2 position)
        {
            body.position = position;
            body.linearVelocity = Vector2.zero;
            Physics2D.SyncTransforms();
        }

        private IEnumerator MoveTo(Vector2 target)
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            while (Vector2.Distance(body.position, target) > 0.18f && Time.realtimeSinceStartup < deadline && !session.Completed)
            {
                Vector2 delta = target - body.position;
                if (Mathf.Abs(delta.x) > 0.12f && Mathf.Abs(delta.y) > 0.12f)
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(delta.x > 0 ? Key.D : Key.A, delta.y > 0 ? Key.W : Key.S));
                else if (Mathf.Abs(delta.x) > 0.12f)
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(delta.x > 0 ? Key.D : Key.A));
                else
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(delta.y > 0 ? Key.W : Key.S));
                yield return null;
            }
            yield return Keys(0.05f);
            if (!session.Completed) Assert.That(Vector2.Distance(body.position, target), Is.LessThan(0.3f), "玩家未能抵达路点 " + target);
        }

        private IEnumerator Tap(Key key)
        {
            yield return Keys(0.07f, key);
            yield return Keys(0.07f);
        }

        private IEnumerator Keys(float duration, params Key[] keys)
        {
            float deadline = Time.realtimeSinceStartup + duration;
            do
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
                yield return null;
            } while (Time.realtimeSinceStartup < deadline);
        }
    }
}
