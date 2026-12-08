using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace AccessMaze.Tests
{
    public sealed class IsolationPlayModeTests
    {
        private const string SceneName = "IsolationPrototype";
        private const string CleanupSceneName = "IsolationPlayModeCleanup";
        private static readonly Vector2 SafePosition = new Vector2(-10f, 0f);
        private static readonly Vector2 DataPosition = new Vector2(6f, -1.3f);

        private readonly List<string> previousScenes = new List<string>();
        private PrototypeSession session;
        private Keyboard keyboard;
        private Keyboard previousKeyboard;
        private Rigidbody2D body;
        private string previousActiveScene;
        private float previousTimeScale;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            previousTimeScale = Time.timeScale;
            previousKeyboard = Keyboard.current;
            previousActiveScene = SceneManager.GetActiveScene().path;
            previousScenes.Clear();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (scene.isLoaded && scene.buildIndex >= 0 && !string.IsNullOrEmpty(scene.path))
                    previousScenes.Add(scene.path);
            }

            Time.timeScale = 1f;
            keyboard = InputSystem.AddDevice<Keyboard>();
            yield return SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Single);
            yield return null;
            BindSession();
            Assert.That(session.Network, Is.Not.Null, "隔离关卡必须绑定网络组件");
            Assert.That(session.Network.Topology, Is.Not.Null);
            Assert.That(session.Network.Alarms, Is.Not.Null);
            yield return Keys(0.08f);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            // 即使测试在通关暂停或按住按键时失败，也要先释放输入与时间。
            Time.timeScale = 1f;
            if (keyboard != null && keyboard.added)
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
            keyboard = null;
            if (previousKeyboard != null && previousKeyboard.added) previousKeyboard.MakeCurrent();
            previousKeyboard = null;
            session = null;
            body = null;

            if (previousScenes.Count > 0)
            {
                yield return SceneManager.LoadSceneAsync(previousScenes[0], LoadSceneMode.Single);
                for (int i = 1; i < previousScenes.Count; i++)
                    yield return SceneManager.LoadSceneAsync(previousScenes[i], LoadSceneMode.Additive);
                Scene active = SceneManager.GetSceneByPath(previousActiveScene);
                if (active.IsValid() && active.isLoaded) SceneManager.SetActiveScene(active);
            }
            else
            {
                // 测试运行器的临时场景不在构建列表中，使用空场景承接卸载。
                Scene cleanup = SceneManager.GetSceneByName(CleanupSceneName);
                if (!cleanup.IsValid() || !cleanup.isLoaded) cleanup = SceneManager.CreateScene(CleanupSceneName);
                SceneManager.SetActiveScene(cleanup);
                Scene isolation = SceneManager.GetSceneByName(SceneName);
                if (isolation.IsValid() && isolation.isLoaded)
                    yield return SceneManager.UnloadSceneAsync(isolation);
            }

            yield return null;
            Time.timeScale = previousTimeScale;
        }

        [UnityTest]
        public IEnumerator 电线沿墙折线且警报光点贴合电线()
        {
            NetworkWorldPresenter presenter = Object.FindFirstObjectByType<NetworkWorldPresenter>();
            LineRenderer[] cables = presenter.GetComponentsInChildren<LineRenderer>();
            Assert.That(cables.Length, Is.EqualTo(session.Network.Topology.LinkCount));
            Collider2D[] colliders = Object.FindObjectsByType<Collider2D>(FindObjectsSortMode.None);
            foreach (LineRenderer cable in cables)
            {
                Assert.That(cable.positionCount, Is.GreaterThan(2), "电线必须通过墙边拐点连接设备。");
                for (int i = 1; i < cable.positionCount; i++)
                {
                    Vector3 delta = cable.GetPosition(i) - cable.GetPosition(i - 1);
                    Assert.That(Mathf.Min(Mathf.Abs(delta.x), Mathf.Abs(delta.y)), Is.LessThan(0.001f),
                        "电线应沿墙直角转弯，不能斜穿房间。");
                    if (i == 1 || i == cable.positionCount - 1) continue;
                    for (int sample = 0; sample <= 8; sample++)
                    {
                        Vector2 position = Vector3.Lerp(cable.GetPosition(i - 1), cable.GetPosition(i), sample / 8f);
                        float wallDistance = float.MaxValue;
                        foreach (Collider2D collider in colliders)
                            if (collider.gameObject.layer == 9)
                                wallDistance = Mathf.Min(wallDistance, Vector2.Distance(position, collider.ClosestPoint(position)));
                        Assert.That(wallDistance, Is.LessThan(0.65f), cable.name + " 的主干必须贴墙，检查点：" + position);
                    }
                }
            }

            // 冻结自动推进，通过网络逻辑控制每一跳的进度。
            session.Pause.SetPaused(true);
            session.Network.Alarms.Raise(session.Network.CameraNodeIndex);
            for (int step = 0; step < 8; step++)
            {
                session.Network.Alarms.Tick(session.Network.Settings.HopDuration * 0.25f);
                yield return null;
                int visible = 0;
                foreach (SpriteRenderer pulse in presenter.GetComponentsInChildren<SpriteRenderer>())
                {
                    if (!pulse.enabled || !pulse.name.StartsWith("警报脉冲 ")) continue;
                    visible++;
                    int pulseIndex = int.Parse(pulse.name.Substring("警报脉冲 ".Length));
                    AlarmHop hop = session.Network.Alarms.GetActiveHop(pulseIndex);
                    Assert.That(Vector3.Distance(pulse.transform.position,
                        presenter.GetLinkPosition(hop.From, hop.To, hop.Progress)), Is.LessThan(0.001f));
                    float nearest = float.MaxValue;
                    foreach (LineRenderer cable in cables)
                        for (int i = 1; i < cable.positionCount; i++)
                        {
                            Vector3 a = cable.GetPosition(i - 1);
                            Vector3 delta = cable.GetPosition(i) - a;
                            float t = delta.sqrMagnitude > 0f
                                ? Mathf.Clamp01(Vector3.Dot(pulse.transform.position - a, delta) / delta.sqrMagnitude) : 0f;
                            nearest = Mathf.Min(nearest, Vector3.Distance(pulse.transform.position, a + delta * t));
                        }
                    Assert.That(nearest, Is.LessThan(0.001f), "警报光点必须沿实际导线行进。");
                }
                if (session.Network.Alarms.ActiveHopCount > 0) Assert.That(visible, Is.GreaterThan(0));
            }
        }

        [UnityTest]
        public IEnumerator 隔离关卡通过真实移动按键与界面回调完成()
        {
            Assert.That(session.Request(session.Door), Is.EqualTo(AuthorizationResult.NotConnected));
            Assert.That(session.Network.ToggleRelay(), Is.False, "未接入时不能切换中继");
            yield return MoveTo(new Vector2(-10f, 1.1f));
            yield return Tap(Key.E);
            Assert.That(session.Authorization.Connected, Is.True);

            yield return Tap(Key.Tab);
            Assert.That(session.Pause.IsPaused, Is.True);
            Assert.That(session.Hud.TacticalVisible, Is.True);
            ClickButton("选择门禁 D1");
            ClickButton("分配令牌");
            Assert.That(session.Authorization.Owns(session.Door), Is.True);
            Assert.That(session.Door.Mechanism.State, Is.EqualTo(DoorState.Opening));
            ClickButton("恢复时间并执行（Tab）");
            Assert.That(session.Pause.IsRunning, Is.True);
            yield return new WaitForSeconds(0.4f);
            Assert.That(session.Door.Mechanism.State, Is.EqualTo(DoorState.Open));

            yield return MoveTo(new Vector2(-5.2f, 0f));
            yield return MoveTo(new Vector2(-2.7f, 0f));
            yield return MoveTo(new Vector2(-1.5f, -0.15f));
            yield return Tap(Key.E);
            Assert.That(session.Network.IsIsolated, Is.True);
            Assert.That(session.Network.RelayConnected, Is.False);
            Assert.That(session.CanReadData, Is.True);

            yield return MoveTo(new Vector2(-1.5f, -4.2f));
            yield return MoveTo(new Vector2(4.5f, -4.2f));
            yield return MoveTo(DataPosition);
            yield return RunningKeys(0.2f, Key.W);
            Assert.That(body.GetComponent<PlayerInteractor>().CurrentTarget, Is.TypeOf<DataTerminalInteraction>());
            yield return RunningKeys(3.3f, Key.E);
            Assert.That(session.DataRead, Is.True);
            Assert.That(session.SecurityCamera.AlarmCount, Is.GreaterThanOrEqualTo(1), "断网后摄像头仍须产生本地报警");
            Assert.That(session.Network.CentralAlarmCount, Is.Zero, "本地报警不应跨越隔离链路上传");
            Assert.That(session.Authorization.OccupiedCount, Is.Zero, "远离门口后，安全关闭应返还令牌");

            yield return MoveTo(session.Exit.GetComponent<Collider2D>().bounds.center);
            Assert.That(session.Completed, Is.True);
            Assert.That(session.Exit.GetComponent<Collider2D>().Distance(body.GetComponent<Collider2D>()).distance,
                Is.LessThanOrEqualTo(0.05f), "玩家必须实际接触出口设备后完成撤离");
            Assert.That(session.Network.CentralAlarmCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator 未接入与仍联网时按住交互均不能读取()
        {
            Teleport(DataPosition);
            Assert.That(session.Authorization.Connected, Is.False);
            Assert.That(session.CanReadData, Is.False);
            yield return RunningKeys(0.45f, Key.E);
            Assert.That(session.ReadProgress, Is.Zero);
            Assert.That(session.DataRead, Is.False);

            yield return Keys(0.08f);
            session.Connect();
            Assert.That(session.Network.IsIsolated, Is.False);
            Assert.That(session.CanReadData, Is.False);
            yield return RunningKeys(0.45f, Key.E);
            Assert.That(session.ReadProgress, Is.Zero);
            Assert.That(session.DataRead, Is.False);
        }

        [UnityTest]
        public IEnumerator 读取中重连立即清零但完成的数据在重连后保留()
        {
            session.Connect();
            Assert.That(session.Network.ToggleRelay(), Is.True);
            Teleport(DataPosition);
            yield return RunningKeys(0.55f, Key.E);
            Assert.That(session.ReadProgress, Is.GreaterThan(0.2f));
            Assert.That(session.DataRead, Is.False);

            Assert.That(session.Network.ToggleRelay(), Is.True);
            Assert.That(session.CanReadData, Is.False);
            Assert.That(session.ReadProgress, Is.Zero, "拓扑恢复的当帧就应清除未完成读取");
            yield return RunningKeys(0.25f, Key.E);
            Assert.That(session.ReadProgress, Is.Zero, "持续按住 E 也不能在联网状态继续读取");

            Assert.That(session.Network.ToggleRelay(), Is.True);
            yield return RunningKeys(3.3f, Key.E);
            Assert.That(session.DataRead, Is.True);
            float completedProgress = session.ReadProgress;
            Assert.That(completedProgress, Is.EqualTo(3f).Within(0.001f));
            Assert.That(session.Network.ToggleRelay(), Is.True);
            yield return RunningKeys(0.3f, Key.E);
            Assert.That(session.DataRead, Is.True);
            Assert.That(session.ReadProgress, Is.EqualTo(completedProgress));
            Assert.That(session.Completed, Is.False, "取得数据还需要实际抵达出口");
        }

        [UnityTest]
        public IEnumerator 警报在途时切断中继阻止送达且重连不会补发()
        {
            session.Connect();
            Teleport(SafePosition);
            Assert.That(session.SecurityCamera.CanSee(body.position), Is.False);
            session.Network.Alarms.Raise(3);
            Assert.That(session.Network.Alarms.ActiveHopCount, Is.GreaterThan(0));
            yield return new WaitForSeconds(0.3f);
            Assert.That(session.Network.CentralAlarmCount, Is.Zero);
            Assert.That(session.Network.ToggleRelay(), Is.True);
            yield return new WaitForSeconds(3.1f);
            Assert.That(session.Network.CentralAlarmCount, Is.Zero);
            Assert.That(session.Network.Alarms.ActiveHopCount, Is.Zero);

            Assert.That(session.Network.ToggleRelay(), Is.True);
            Assert.That(session.Network.IsIsolated, Is.False);
            yield return new WaitForSeconds(3.1f);
            Assert.That(session.Network.CentralAlarmCount, Is.Zero, "重新联网不能复活已被切断的旧警报");
            Assert.That(session.SecurityCamera.AlarmCount, Is.Zero, "此用例只注入一次传播事件，玩家必须保持不可见");
        }

        [UnityTest]
        public IEnumerator 战术暂停冻结在途传播与门禁且恢复按钮继续执行()
        {
            session.Connect();
            Teleport(SafePosition);
            session.Network.Alarms.Raise(3);
            yield return new WaitForSeconds(0.2f);
            yield return Tap(Key.Tab);
            Assert.That(session.Pause.IsPaused, Is.True);
            int hopCount = session.Network.Alarms.ActiveHopCount;
            Assert.That(hopCount, Is.GreaterThan(0));
            AlarmHop frozenHop = session.Network.Alarms.GetActiveHop(0);

            ClickButton("选择门禁 D1");
            ClickButton("分配令牌");
            Assert.That(session.Door.Mechanism.State, Is.EqualTo(DoorState.Opening));
            float frozenOpenFraction = session.Door.Mechanism.OpenFraction;
            Assert.That(session.Network.ToggleRelay(), Is.False, "暂停时不能修改中继拓扑");
            yield return Keys(0.6f, Key.E, Key.D);
            Assert.That(session.Network.RelayConnected, Is.True);
            Assert.That(session.Network.Alarms.ActiveHopCount, Is.EqualTo(hopCount));
            AlarmHop pausedHop = session.Network.Alarms.GetActiveHop(0);
            Assert.That(pausedHop.EventId, Is.EqualTo(frozenHop.EventId));
            Assert.That(pausedHop.From, Is.EqualTo(frozenHop.From));
            Assert.That(pausedHop.To, Is.EqualTo(frozenHop.To));
            Assert.That(pausedHop.Progress, Is.EqualTo(frozenHop.Progress).Within(0.00001f));
            Assert.That(session.Network.CentralAlarmCount, Is.Zero);
            Assert.That(session.Door.Mechanism.OpenFraction, Is.EqualTo(frozenOpenFraction));
            Assert.That(session.Door.Mechanism.State, Is.EqualTo(DoorState.Opening));
            Assert.That(Vector2.Distance(body.position, SafePosition), Is.LessThan(0.01f));

            yield return Keys(0.08f);
            ClickButton("恢复时间并执行（Tab）");
            Assert.That(session.Pause.IsRunning, Is.True);
            yield return new WaitForSeconds(0.4f);
            Assert.That(session.Door.Mechanism.State, Is.EqualTo(DoorState.Open));
            yield return new WaitForSeconds(2.6f);
            Assert.That(session.Network.CentralAlarmCount, Is.EqualTo(1));
            Assert.That(session.SecurityCamera.AlarmCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator 门口断网等待安全关闭且关闭完成前不返还令牌()
        {
            session.Connect();
            Assert.That(session.Request(session.Door), Is.EqualTo(AuthorizationResult.Success));
            yield return new WaitForSeconds(0.4f);
            Teleport(session.Door.transform.position);
            yield return RunningKeys(0.08f);
            Assert.That(session.Door.IsOccupied(), Is.True);
            Assert.That(session.Network.ToggleRelay(), Is.True);
            yield return RunningKeys(0.5f);
            Assert.That(session.Door.Mechanism.State, Is.EqualTo(DoorState.WaitingToClose));
            Assert.That(session.Door.Barrier.enabled, Is.False);
            Assert.That(session.Authorization.Owns(session.Door), Is.True);
            Assert.That(session.Authorization.Owner, Is.SameAs(session.Door));
            Assert.That(session.Authorization.OccupiedCount, Is.EqualTo(1));
            Assert.That(session.Request(session.Door), Is.EqualTo(AuthorizationResult.Releasing));

            Teleport(new Vector2(-5.5f, 0f));
            Assert.That(session.Authorization.Owns(session.Door), Is.True, "离开门口的当帧尚未完成关闭");
            yield return new WaitForSeconds(0.4f);
            Assert.That(session.Door.Mechanism.State, Is.EqualTo(DoorState.Closed));
            Assert.That(session.Door.Barrier.enabled, Is.True);
            Assert.That(session.Authorization.Owns(session.Door), Is.False);
            Assert.That(session.Authorization.OccupiedCount, Is.Zero);
            Assert.That(session.Authorization.Owner, Is.Null);
        }

        [UnityTest]
        public IEnumerator 只读摄像头与离线门禁拒绝授权且均不消耗令牌()
        {
            session.Connect();
            Assert.That(session.Authorization.Capacity, Is.EqualTo(2));
            for (int i = 0; i < 3; i++)
            {
                Assert.That(session.Request(session.SecurityCamera), Is.EqualTo(AuthorizationResult.ReadOnly));
                Assert.That(session.Authorization.OccupiedCount, Is.Zero);
                Assert.That(session.Authorization.Owns(session.SecurityCamera), Is.False);
            }

            Assert.That(session.Network.ToggleRelay(), Is.True);
            for (int i = 0; i < 3; i++)
            {
                Assert.That(session.Request(session.Door), Is.EqualTo(AuthorizationResult.Offline));
                Assert.That(session.Authorization.OccupiedCount, Is.Zero);
                Assert.That(session.Authorization.Owns(session.Door), Is.False);
                Assert.That(session.Authorization.Owner, Is.Null);
            }

            Assert.That(session.Network.ToggleRelay(), Is.True);
            Assert.That(session.Request(session.Door), Is.EqualTo(AuthorizationResult.Success));
            Assert.That(session.Authorization.OccupiedCount, Is.EqualTo(1));
            Assert.That(session.Authorization.Owns(session.Door), Is.True);
            yield return null;
        }

        [UnityTest]
        public IEnumerator 连续三次点击重试恢复令牌拓扑警报与读取状态()
        {
            for (int attempt = 0; attempt < 3; attempt++)
            {
                session.Connect();
                Assert.That(session.Request(session.Door), Is.EqualTo(AuthorizationResult.Success));
                yield return new WaitForSeconds(0.4f);
                // 门已授权时接收一次中央警报，避免锁门干扰后续状态准备。
                session.Network.Alarms.Raise(3);
                yield return new WaitForSeconds(2.4f);
                Assert.That(session.Network.CentralAlarmCount, Is.EqualTo(1));
                Assert.That(session.Network.ToggleRelay(), Is.True);
                Teleport(DataPosition);
                yield return RunningKeys(3.3f, Key.E);
                Assert.That(session.DataRead, Is.True);
                Assert.That(session.SecurityCamera.AlarmCount, Is.GreaterThanOrEqualTo(1));

                yield return Keys(0.08f);
                Assert.That(session.Network.ToggleRelay(), Is.True);
                Assert.That(session.Request(session.Door), Is.EqualTo(AuthorizationResult.Success));
                yield return new WaitForSeconds(0.4f);
                Teleport(session.Door.transform.position);
                yield return RunningKeys(0.08f);
                Assert.That(session.Network.ToggleRelay(), Is.True);
                Assert.That(session.Authorization.Owns(session.Door), Is.True);
                if (attempt == 2)
                {
                    Teleport(session.Exit.GetComponent<Collider2D>().bounds.center);
                    yield return Keys(0.08f);
                    Assert.That(session.Completed, Is.True);
                }
                else
                {
                    yield return Tap(Key.Tab);
                    Assert.That(session.Pause.IsPaused, Is.True);
                }

                int oldSessionId = session.GetInstanceID();
                ClickButton(session.Completed ? "重新试玩" : "重新开始");
                yield return WaitForRestart(oldSessionId);
                Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(SceneName));
                Assert.That(session.Authorization.Connected, Is.False);
                Assert.That(session.Authorization.Capacity, Is.EqualTo(2));
                Assert.That(session.Authorization.OccupiedCount, Is.Zero);
                Assert.That(session.Authorization.Owner, Is.Null);
                Assert.That(session.Authorization.Owns(session.Door), Is.False);
                Assert.That(session.Network.RelayConnected, Is.True);
                Assert.That(session.Network.IsIsolated, Is.False);
                Assert.That(session.Network.Topology.LinkCount, Is.EqualTo(4));
                for (int link = 0; link < session.Network.Topology.LinkCount; link++)
                    Assert.That(session.Network.Topology.IsLinkEnabled(link), Is.True);
                Assert.That(session.Network.CentralAlarmCount, Is.Zero);
                Assert.That(session.Network.Alarms.ActiveHopCount, Is.Zero);
                Assert.That(session.SecurityCamera.AlarmCount, Is.Zero);
                Assert.That(session.SecurityCamera.Detection, Is.Zero);
                Assert.That(session.Door.Mechanism.State, Is.EqualTo(DoorState.Closed));
                Assert.That(session.DataRead, Is.False);
                Assert.That(session.ReadProgress, Is.Zero);
                Assert.That(session.Completed, Is.False);
                Assert.That(session.Pause.IsPaused, Is.False);
                Assert.That(session.Pause.IsRunning, Is.True);
                Assert.That(session.CanReadData, Is.False);
                Assert.That(Time.timeScale, Is.EqualTo(1f));
                Assert.That(Vector2.Distance(body.position, SafePosition), Is.LessThan(0.01f));
            }
        }

        [UnityTest]
        public IEnumerator 全部固定设备底座阻挡且允许绕后遮挡()
        {
            var directions = new[] { Vector2.down, Vector2.up, Vector2.left, Vector2.right };
            var keys = new[] { Key.W, Key.S, Key.D, Key.A };
            var devices = Object.FindObjectsByType<IsolationDevicePresenter>(FindObjectsSortMode.None);
            var barriers = new List<BoxCollider2D>();
            foreach (var device in devices)
            {
                // 门禁的开闭和门框阻挡由已有门禁用例验证。
                if (device.Kind == IsolationVisualKind.Door) continue;
                var barrier = device.GetComponent<BoxCollider2D>();
                Assert.That(barrier, Is.Not.Null, device.name + " 缺少实体碰撞体");
                barriers.Add(barrier);
            }
            foreach (string name in new[] { "服务器机柜", "配电柜" })
            {
                var prop = GameObject.Find(name);
                Assert.That(prop, Is.Not.Null, "缺少设备：" + name);
                var barrier = prop.GetComponent<BoxCollider2D>();
                Assert.That(barrier, Is.Not.Null, name + " 缺少实体碰撞体");
                barriers.Add(barrier);
            }
            Assert.That(barriers.Count, Is.EqualTo(9));
            session.SecurityCamera.enabled = false;
            Collider2D playerCollider = body.GetComponent<Collider2D>();
            foreach (var barrier in barriers)
            {
                Assert.That(barrier.enabled && !barrier.isTrigger, Is.True);
                Assert.That(Physics2D.GetIgnoreLayerCollision(body.gameObject.layer, barrier.gameObject.layer), Is.False);
                Vector3 originalPosition = barrier.transform.position;
                // 临时移至空地，避免场景边界或邻近设备干扰四向阻挡验收。
                barrier.transform.position = new Vector3(-8f, -3.5f, 0f);
                Physics2D.SyncTransforms();
                try
                {
                    for (int side = 0; side < directions.Length; side++)
                    {
                        Vector2 direction = directions[side];
                        Vector2 axis = new Vector2(Mathf.Abs(direction.x), Mathf.Abs(direction.y));
                        float separation = Vector2.Dot(barrier.bounds.extents, axis) + Vector2.Dot(playerCollider.bounds.extents, axis);
                        Vector2 center = barrier.bounds.center;
                        Vector2 start = center + direction * (separation + 0.25f);
                        Teleport(start);
                        yield return RunningKeys(0.55f, keys[side]);
                        yield return Keys(0.06f);
                        float remaining = Vector2.Dot(body.position - center, direction);
                        Assert.That(remaining, Is.GreaterThanOrEqualTo(separation - 0.04f), barrier.name + " 被穿过：" + direction);
                        Assert.That(Vector2.Distance(body.position, start), Is.GreaterThan(0.1f), "输入未实际推动玩家");
                        Assert.That(barrier.Distance(playerCollider).distance, Is.GreaterThanOrEqualTo(-0.03f));
                    }
                    var depth = barrier.GetComponent<DeviceDepthPresenter>();
                    Assert.That(depth, Is.Not.Null, barrier.name + " 缺少脚底遮挡组件");
                    Bounds visualBounds = depth.Visual.bounds;
                    Assert.That(barrier.bounds.size.y, Is.LessThan(visualBounds.size.y * 0.35f));
                    Assert.That(barrier.bounds.max.y, Is.LessThan(visualBounds.center.y));
                    float behindY = barrier.bounds.max.y + playerCollider.bounds.extents.y + 0.08f;
                    Vector2 behind = new Vector2(visualBounds.min.x - playerCollider.bounds.extents.x - 0.1f, behindY);
                    Teleport(behind);
                    float crossingTime = (visualBounds.size.x + playerCollider.bounds.size.x + 0.3f) / session.Settings.WalkSpeed;
                    yield return RunningKeys(crossingTime, Key.D);
                    yield return Keys(0.06f);
                    Assert.That(body.position.x, Is.GreaterThan(visualBounds.max.x), barrier.name + " 无法从上半部后方绕过");
                    Assert.That(depth.Visual.sortingOrder, Is.GreaterThan(depth.PlayerVisual.sortingOrder));
                    Assert.That(barrier.enabled && !barrier.isTrigger, Is.True, "绕后时底座仍须保持碰撞");
                    Teleport(new Vector2(barrier.bounds.center.x, barrier.bounds.min.y - playerCollider.bounds.extents.y - 0.1f));
                    yield return Keys(0.08f);
                    Assert.That(depth.Visual.sortingOrder, Is.LessThan(depth.PlayerVisual.sortingOrder));
                }
                finally
                {
                    barrier.transform.position = originalPosition;
                    Physics2D.SyncTransforms();
                }
            }
        }

        [UnityTest]
        public IEnumerator 维护终端碰撞不阻断近身接入()
        {
            yield return MoveTo(new Vector2(-10f, 1.1f));
            Assert.That(session.Authorization.Connected, Is.False);
            var interactor = body.GetComponent<PlayerInteractor>();
            Assert.That(interactor.CurrentTarget, Is.TypeOf<MaintenanceTerminalInteraction>());
            Assert.That(interactor.IsPromptVisible, Is.True);
            yield return Tap(Key.E);
            Assert.That(session.Authorization.Connected, Is.True, "实体碰撞体不应遮挡终端自身的交互");
        }

        [UnityTest]
        public IEnumerator 隔离镜头四十五度且不同比例下四角不越界()
        {
            Camera view = Camera.main;
            var follow = view.GetComponent<PlayerCameraFollow>();
            Assert.That(follow.Settings.Tilt, Is.EqualTo(45f));
            session.Player.GetComponent<PlayerMotor>().enabled = false;
            body.simulated = false;
            float[] aspects = { 16f / 9f, 9f / 16f, 32f / 9f };
            Vector2[] positions = { new Vector2(-11f, -6f), new Vector2(-11f, 6f), new Vector2(11f, -6f), new Vector2(11f, 6f) };
            Vector2[] corners = { Vector2.zero, Vector2.right, Vector2.up, Vector2.one };
            try
            {
                foreach (float aspect in aspects)
                {
                    view.aspect = aspect;
                    foreach (Vector2 position in positions)
                    {
                        session.Player.position = position;
                        follow.SnapToTarget();
                        Assert.That(view.transform.eulerAngles.x, Is.EqualTo(45f).Within(0.01f));
                        foreach (Vector2 corner in corners)
                        {
                            Ray ray = view.ViewportPointToRay(corner);
                            var plane = new Plane(Vector3.forward, Vector3.zero);
                            Assert.That(plane.Raycast(ray, out float distance), Is.True);
                            Vector3 point = ray.GetPoint(distance);
                            Assert.That(point.x, Is.InRange(-12.01f, 12.01f));
                            Assert.That(point.y, Is.InRange(-7.01f, 7.01f));
                        }
                    }
                }
            }
            finally { view.ResetAspect(); }
            yield return null;
        }

        private void BindSession()
        {
            session = Object.FindFirstObjectByType<PrototypeSession>();
            Assert.That(session, Is.Not.Null, "场景中未找到关卡会话");
            Assert.That(session.Player, Is.Not.Null);
            body = session.Player.GetComponent<Rigidbody2D>();
            Assert.That(body, Is.Not.Null);
        }

        private void ClickButton(string name)
        {
            foreach (Button button in session.Hud.GetComponentsInChildren<Button>(true))
            {
                if (button.name != name || !button.gameObject.activeInHierarchy) continue;
                Assert.That(button.interactable, Is.True, "界面按钮不可交互：" + name);
                button.onClick.Invoke();
                return;
            }
            Assert.Fail("未找到可见的界面按钮：" + name);
        }

        private void Teleport(Vector2 position)
        {
            body.position = position;
            body.linearVelocity = Vector2.zero;
            Physics2D.SyncTransforms();
        }

        private IEnumerator WaitForRestart(int previousSessionId)
        {
            float deadline = Time.realtimeSinceStartup + 8f;
            do
            {
                yield return null;
                PrototypeSession current = Object.FindFirstObjectByType<PrototypeSession>();
                if (current == null || current.GetInstanceID() == previousSessionId) continue;
                BindSession();
                yield return Keys(0.08f);
                yield break;
            } while (Time.realtimeSinceStartup < deadline);
            Assert.Fail("点击重试后未能加载新的隔离关卡会话");
        }

        private IEnumerator MoveTo(Vector2 target)
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            while (Vector2.Distance(body.position, target) > 0.18f && Time.realtimeSinceStartup < deadline && !session.Completed)
            {
                Vector2 delta = target - body.position;
                if (Mathf.Abs(delta.x) > 0.12f && Mathf.Abs(delta.y) > 0.12f)
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(delta.x > 0f ? Key.D : Key.A, delta.y > 0f ? Key.W : Key.S));
                else if (Mathf.Abs(delta.x) > 0.12f)
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(delta.x > 0f ? Key.D : Key.A));
                else
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(delta.y > 0f ? Key.W : Key.S));
                yield return null;
            }
            yield return Keys(0.05f);
            if (!session.Completed)
                Assert.That(Vector2.Distance(body.position, target), Is.LessThan(0.3f), "玩家未能抵达路点：" + target);
        }

        private IEnumerator Tap(Key key)
        {
            yield return Keys(0.07f, key);
            yield return Keys(0.07f);
        }

        private IEnumerator Keys(float duration, params Key[] keys)
        {
            float deadline = Time.realtimeSinceStartup + duration;
            int frames = 0;
            do
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
                yield return null;
                frames++;
            // 慢帧时至少等待输入消费和组件更新，暂停时使用真实时间。
            } while (frames < 3 || Time.realtimeSinceStartup < deadline);
        }

        private IEnumerator RunningKeys(float duration, params Key[] keys)
        {
            Assert.That(session.Pause.IsRunning, Is.True, "运行时间输入只能用于未暂停的关卡");
            float elapsed = 0f;
            float deadline = Time.realtimeSinceStartup + duration * 4f + 8f;
            int frames = 0;
            do
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
                yield return null;
                elapsed += Time.deltaTime;
                frames++;
            // 读取按游戏时间推进，避免慢帧触发最大帧时长限制而缩短实际按住时间。
            } while ((elapsed < duration || frames < 3) && Time.realtimeSinceStartup < deadline);
            Assert.That(elapsed, Is.GreaterThanOrEqualTo(duration), "关卡未在期限内推进足够的运行时间");
        }
    }
}
