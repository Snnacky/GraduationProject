using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AccessMaze.Tests
{
    public sealed class SecurityGuardPlayModeTests
    {
        private PrototypeSession session;
        private SecurityGuard guard;
        private Rigidbody2D player;

        private IEnumerator Load(string name = "IsolationPrototype")
        {
            Time.timeScale = 1f;
            yield return SceneManager.LoadSceneAsync(name);
            yield return null;
            session = Object.FindFirstObjectByType<PrototypeSession>();
            guard = Object.FindFirstObjectByType<SecurityGuard>();
            player = session.Player.GetComponent<Rigidbody2D>();
            Assert.That(guard, Is.Not.Null);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            yield return SceneManager.LoadSceneAsync("IsolationPrototype");
            yield return null;
        }

        [UnityTest]
        public IEnumerator 授权关卡摄像头警报驱动绕墙调查并捕获()
        {
            yield return Load("AuthorizationPrototype");
            Teleport(new Vector2(-3f, 1f));
            yield return Until(() => session.SecurityCamera.AlarmCount > 0, 3f);
            Assert.That(guard.State, Is.EqualTo(GuardState.Investigating));
            Assert.That(session.Failed, Is.False, "警报本身不能直接判负");
            yield return Until(() => session.Failed, 18f);
            Assert.That(guard.State, Is.EqualTo(GuardState.Captured));
            Assert.That(session.Completed, Is.False);
            Assert.That(session.Pause.IsRunning, Is.False);
            Assert.That(GameObject.Find("失败面板"), Is.Not.Null);
        }

        [UnityTest]
        public IEnumerator 联网摄像头警报逐跳送达后调查并捕获()
        {
            yield return Load();
            Teleport(new Vector2(6f, -1.3f));
            yield return Until(() => session.SecurityCamera.AlarmCount > 0, 3f);
            Assert.That(session.Network.CentralAlarmCount, Is.Zero);
            Assert.That(guard.State, Is.EqualTo(GuardState.Patrol));
            yield return Until(() => session.Network.CentralAlarmCount > 0, 4f);
            Assert.That(guard.State, Is.EqualTo(GuardState.Investigating));
            Assert.That(session.Failed, Is.False);
            yield return Until(() => session.Failed, 15f);
            Assert.That(guard.State, Is.EqualTo(GuardState.Captured));
        }

        [UnityTest]
        public IEnumerator 隔离阻止远端调查但不会阻止机器人直接捕获()
        {
            yield return Load();
            session.Connect();
            Assert.That(session.Network.ToggleRelay(), Is.True);
            Teleport(new Vector2(6f, -1.3f));
            yield return Until(() => session.SecurityCamera.AlarmCount > 0, 3f);
            yield return new WaitForSecondsRealtime(2.5f);
            Assert.That(session.Network.CentralAlarmCount, Is.Zero);
            Assert.That(guard.State, Is.EqualTo(GuardState.Patrol));
            Assert.That(session.Failed, Is.False);
            Teleport((Vector2)guard.transform.position + guard.Facing * 0.4f);
            yield return Until(() => session.Failed, 2f);
            Assert.That(session.Network.CentralAlarmCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator 警报使用发现位置快照且战术暂停冻结调查()
        {
            yield return Load();
            Vector2 report = new Vector2(6f, -1.3f);
            Teleport(report);
            yield return Until(() => session.SecurityCamera.AlarmCount > 0, 3f);
            Teleport(new Vector2(-10f, 0f));
            yield return Until(() => session.Network.CentralAlarmCount > 0, 4f);
            Assert.That(Vector2.Distance(guard.LastKnownPosition, report), Is.LessThan(0.01f));
            session.Connect();
            Assert.That(session.Network.ToggleRelay(), Is.True);
            Assert.That(guard.State, Is.EqualTo(GuardState.Investigating), "警报送达后的断网不能撤回已派发的调查");
            session.Pause.SetPaused(true);
            Vector3 position = guard.transform.position;
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.That(guard.transform.position, Is.EqualTo(position));
            Assert.That(guard.State, Is.EqualTo(GuardState.Investigating));
            session.Pause.SetPaused(false);
            yield return Until(() => guard.State == GuardState.Searching, 10f);
            yield return Until(() => guard.State == GuardState.Returning, 7f);
            Assert.That(session.Failed, Is.False);
        }

        [UnityTest]
        public IEnumerator 绕墙寻路不穿实体墙且关闭门禁阻断移动()
        {
            yield return Load();
            guard.enabled = false;
            GuardNavigator navigation = guard.GetComponent<GuardNavigator>();
            guard.transform.position = new Vector2(-0.5f, 0f);
            guard.Facing = Vector2.right;
            Teleport(new Vector2(3f, 0f));
            Assert.That(guard.CanSee(player.position), Is.False);
            bool wentAround = false;
            Collider2D wall = GameObject.Find("中继安全区遮挡墙").GetComponent<Collider2D>();
            for (int i = 0; i < 320; i++)
            {
                navigation.Move(new Vector2(3f, 0f), 3.4f, 0.02f);
                Vector2 position = guard.transform.position;
                if (Mathf.Abs(position.y) > 3.2f) wentAround = true;
                Assert.That(Vector2.Distance(position, wall.ClosestPoint(position)), Is.GreaterThanOrEqualTo(guard.Settings.Radius - 0.002f), "机器人进入了墙体：" + position);
            }
            Assert.That(wentAround, Is.True);
            Assert.That(Vector2.Distance(guard.transform.position, new Vector2(3f, 0f)), Is.LessThan(0.1f));
            guard.transform.position = new Vector2(-5.2f, 0f);
            Teleport(new Vector2(-2.5f, 0f));
            Assert.That(guard.CanSee(player.position), Is.False, "关闭门禁应遮挡机器人视觉");
            for (int i = 0; i < 120; i++) navigation.Move(player.position, 3.4f, 0.02f);
            Assert.That(guard.transform.position.x, Is.LessThan(-4.4f));
            session.Connect();
            Assert.That(session.Request(session.Door), Is.EqualTo(AuthorizationResult.Success));
            yield return new WaitForSecondsRealtime(0.5f);
            for (int i = 0; i < 120; i++) navigation.Move(player.position, 3.4f, 0.02f);
            Assert.That(guard.transform.position.x, Is.GreaterThan(-3f));
            guard.transform.position = session.Door.transform.position;
            Physics2D.SyncTransforms();
            Assert.That(session.Door.IsOccupied(), Is.True, "机器人也应参与安全关门判定");
            Assert.That(session.Revoke(session.Door), Is.EqualTo(AuthorizationResult.Success));
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.That(session.Door.Mechanism.State, Is.EqualTo(DoorState.WaitingToClose));
            Assert.That(session.Door.Barrier.enabled, Is.False);
            for (int i = 0; i < 120; i++) navigation.Move(new Vector2(-2.5f, 0f), 3.4f, 0.02f);
            Physics2D.SyncTransforms();
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.That(session.Door.Mechanism.State, Is.EqualTo(DoorState.Closed));
            Assert.That(guard.transform.position.x, Is.GreaterThan(-3f), "关门不得把机器人夹死在门板内");
        }

        [UnityTest]
        public IEnumerator 捕获失败清空读取冻结世界并禁止继续通关和授权()
        {
            yield return Load();
            session.Connect();
            session.Network.ToggleRelay();
            session.AdvanceRead(true, 0.5f);
            Assert.That(session.ReadProgress, Is.GreaterThan(0f));
            Teleport((Vector2)guard.transform.position + guard.Facing * 0.4f);
            yield return Until(() => session.Failed, 2f);
            Assert.That(session.ReadProgress, Is.Zero);
            Assert.That(Time.timeScale, Is.Zero);
            Assert.That(player.linearVelocity, Is.EqualTo(Vector2.zero));
            Assert.That(session.Request(session.Door), Is.EqualTo(AuthorizationResult.SessionEnded));
            Assert.That(session.Revoke(session.Door), Is.EqualTo(AuthorizationResult.SessionEnded));
            Assert.That(session.Network.ToggleRelay(), Is.False);
            session.Pause.SetPaused(false);
            session.AdvanceRead(true, 100f);
            Teleport(session.Exit.position);
            yield return null;
            Assert.That(session.DataRead, Is.False);
            Assert.That(session.Completed, Is.False);
            Assert.That(session.Pause.IsRunning, Is.False);
            Assert.That(session.Hud.Interactor.IsPromptVisible, Is.False);
        }

        [UnityTest]
        public IEnumerator 连续三次捕获重开恢复机器人网络令牌和时间()
        {
            yield return Load();
            for (int i = 0; i < 3; i++)
            {
                session.Connect();
                session.Network.ToggleRelay();
                Teleport((Vector2)guard.transform.position + guard.Facing * 0.4f);
                yield return Until(() => session.Failed, 2f);
                int previous = session.GetInstanceID();
                GameObject.Find("重新开始本关").GetComponent<Button>().onClick.Invoke();
                yield return Until(() => Object.FindFirstObjectByType<PrototypeSession>() != null
                    && Object.FindFirstObjectByType<PrototypeSession>().GetInstanceID() != previous, 5f);
                yield return null;
                session = Object.FindFirstObjectByType<PrototypeSession>();
                guard = Object.FindFirstObjectByType<SecurityGuard>();
                player = session.Player.GetComponent<Rigidbody2D>();
                Assert.That(session.Ended, Is.False);
                Assert.That(session.Authorization.Connected, Is.False);
                Assert.That(session.Authorization.OccupiedCount, Is.Zero);
                Assert.That(session.Network.RelayConnected, Is.True);
                Assert.That(session.Network.CentralAlarmCount, Is.Zero);
                Assert.That(session.SecurityCamera.AlarmCount, Is.Zero);
                Assert.That(guard.State, Is.EqualTo(GuardState.Patrol));
                Assert.That(Time.timeScale, Is.EqualTo(1f));
            }
        }

        [UnityTest]
        public IEnumerator 通关后捕获回调不会覆盖成功()
        {
            yield return Load();
            session.Connect();
            session.Network.ToggleRelay();
            session.AdvanceRead(true, session.Settings.ReadDuration);
            Assert.That(session.DataRead, Is.True);
            Bounds exitBounds = session.Exit.GetComponent<Collider2D>().bounds;
            float playerHalfHeight = player.GetComponent<Collider2D>().bounds.extents.y;
            // 接触实体出口的边缘，避免瞬移到设备内部后被物理解穿透推出。
            Teleport(new Vector2(exitBounds.center.x, exitBounds.max.y + playerHalfHeight + 0.02f));
            yield return Until(() => session.Completed, 1f);
            session.Fail();
            Assert.That(session.Completed, Is.True);
            Assert.That(session.Failed, Is.False);
            Assert.That(session.Pause.IsRunning, Is.False);
            Assert.That(GameObject.Find("通关面板"), Is.Not.Null);
            Assert.That(GameObject.Find("失败面板"), Is.Null);
        }

        private void Teleport(Vector2 position)
        {
            player.position = position;
            player.linearVelocity = Vector2.zero;
            Physics2D.SyncTransforms();
        }

        private static IEnumerator Until(Func<bool> condition, float timeout)
        {
            float deadline = Time.realtimeSinceStartup + timeout;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(condition(), Is.True, "等待安保状态转换超时");
        }
    }
}
