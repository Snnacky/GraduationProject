using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace AccessMaze.Tests
{
    public sealed class PlayerAnimationPlayModeTests
    {
        private PrototypeSession session;
        private Animator animator;
        private SpriteRenderer visual;
        private Rigidbody2D body;
        private Keyboard keyboard;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            yield return SceneManager.LoadSceneAsync("AuthorizationPrototype");
            yield return null;
            session = Object.FindFirstObjectByType<PrototypeSession>();
            body = session.Player.GetComponent<Rigidbody2D>();
            animator = session.Player.GetComponentInChildren<Animator>();
            keyboard = InputSystem.AddDevice<Keyboard>();
            Assert.That(animator, Is.Not.Null, "场景玩家必须接入 Animator");
            visual = animator.GetComponent<SpriteRenderer>();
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
        public IEnumerator 角色初始外观与原有碰撞尺寸一致()
        {
            Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Idle_Down"), Is.True);
            Assert.That(visual.sprite.name, Is.EqualTo("Walk_Down_0"));
            Assert.That(visual.sprite.texture.name, Is.EqualTo("player_walk"));
            Assert.That(session.Player.localScale, Is.EqualTo(Vector3.one));
            Assert.That(session.Player.GetComponent<CapsuleCollider2D>().size, Is.EqualTo(new Vector2(0.55f, 0.7f)));
            Assert.That(visual.color, Is.EqualTo(Color.white));
            yield break;
        }

        [UnityTest]
        public IEnumerator 四方向行走循环与停止朝向正确()
        {
            Key[] keys = { Key.S, Key.A, Key.D, Key.W };
            string[] directions = { "Down", "Left", "Right", "Up" };
            for (int i = 0; i < keys.Length; i++)
            {
                Teleport(new Vector2(-10f, -2f));
                yield return Keys(0.12f, keys[i]);
                Sprite first = visual.sprite;
                Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Walk_" + directions[i]), Is.True);
                yield return Keys(0.15f, keys[i]);
                Assert.That(visual.sprite, Is.Not.SameAs(first));
                yield return Keys(0.06f);
                Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Idle_" + directions[i]), Is.True);
            }
            Teleport(new Vector2(-10f, -4f));
            yield return Keys(0.9f, Key.W);
            Assert.That(animator.GetCurrentAnimatorStateInfo(0).normalizedTime, Is.GreaterThan(1f), "Any State 不应每帧重启自身");
        }

        [UnityTest]
        public IEnumerator 潜行四方向与移动中切换正确()
        {
            Key[] keys = { Key.S, Key.A, Key.D, Key.W };
            string[] directions = { "Down", "Left", "Right", "Up" };
            for (int i = 0; i < keys.Length; i++)
            {
                Teleport(new Vector2(-10f, -2f));
                yield return Keys(0.1f, keys[i]);
                yield return Keys(0.12f, keys[i], Key.LeftShift);
                Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Sneak_" + directions[i]), Is.True);
                Sprite first = visual.sprite;
                yield return Keys(0.19f, keys[i], Key.LeftShift);
                Assert.That(visual.sprite, Is.Not.SameAs(first));
                Assert.That(body.linearVelocity.magnitude, Is.EqualTo(1.5f).Within(0.02f));
                yield return Keys(0.08f, Key.LeftShift);
                Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("SneakIdle_" + directions[i]), Is.True);
                yield return Keys(0.08f);
                Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Idle_" + directions[i]), Is.True);
            }
        }

        [UnityTest]
        public IEnumerator 单轴与双轴切换朝向正确且顶墙停止迈步()
        {
            Teleport(new Vector2(-10f, -2f));
            yield return Keys(0.1f, Key.W);
            Assert.That(animator.GetInteger("Facing"), Is.EqualTo(3));
            yield return Keys(0.1f, Key.W, Key.D);
            Assert.That(animator.GetInteger("Facing"), Is.EqualTo(7));
            yield return Keys(0.1f, Key.D);
            Assert.That(animator.GetInteger("Facing"), Is.EqualTo(2));
            yield return Keys(0.1f, Key.S, Key.D);
            Assert.That(animator.GetInteger("Facing"), Is.EqualTo(5));
            yield return Keys(0.1f, Key.S);
            Assert.That(animator.GetInteger("Facing"), Is.EqualTo(0));
            Teleport(new Vector2(-8f, -2f));
            yield return Keys(0.9f, Key.D);
            Assert.That(body.position.x, Is.LessThan(-7.4f));
            Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Idle_Right"), Is.True);
        }

        [UnityTest]
        public IEnumerator 四组斜向行走潜行与待机保持一致()
        {
            Key[] horizontal = { Key.A, Key.D, Key.A, Key.D };
            Key[] vertical = { Key.S, Key.S, Key.W, Key.W };
            string[] directions = { "DownLeft", "DownRight", "UpLeft", "UpRight" };
            for (int i = 0; i < directions.Length; i++)
            {
                Teleport(new Vector2(-10f, -2f));
                yield return Keys(0.14f, horizontal[i], vertical[i]);
                Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Walk_" + directions[i]), Is.True);
                Assert.That(visual.sprite.name, Does.StartWith("Walk_" + directions[i] + "_"));
                Assert.That(visual.sprite.texture.name, Is.EqualTo("player_walk_diagonal"));
                Assert.That(body.linearVelocity.magnitude, Is.EqualTo(session.Settings.WalkSpeed).Within(0.02f));
                Sprite first = visual.sprite;
                yield return Keys(0.15f, horizontal[i], vertical[i]);
                Assert.That(visual.sprite, Is.Not.SameAs(first));
                yield return Keys(0.08f);
                Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Idle_" + directions[i]), Is.True);
                Assert.That(visual.sprite.name, Is.EqualTo("Walk_" + directions[i] + "_0"));

                yield return Keys(0.14f, horizontal[i], vertical[i], Key.LeftShift);
                Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Sneak_" + directions[i]), Is.True);
                Assert.That(visual.sprite.texture.name, Is.EqualTo("player_crouch_diagonal"));
                Assert.That(body.linearVelocity.magnitude, Is.EqualTo(session.Settings.SneakSpeed).Within(0.02f));
                first = visual.sprite;
                yield return Keys(0.19f, horizontal[i], vertical[i], Key.LeftShift);
                Assert.That(visual.sprite, Is.Not.SameAs(first));
                yield return Keys(0.08f, Key.LeftShift);
                Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("SneakIdle_" + directions[i]), Is.True);
                Assert.That(visual.sprite.name, Is.EqualTo("Sneak_" + directions[i] + "_0"));
                yield return Keys(0.08f);
                Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Idle_" + directions[i]), Is.True);
            }
        }

        [UnityTest]
        public IEnumerator 斜向在墙角完全受阻时保持对应待机()
        {
            var corner = new GameObject("斜向碰撞测试墙角");
            try
            {
                corner.transform.position = new Vector3(-9f, -1f, 0f);
                var rightWall = corner.AddComponent<BoxCollider2D>();
                rightWall.size = new Vector2(0.5f, 4f);
                var topWall = corner.AddComponent<BoxCollider2D>();
                topWall.size = new Vector2(4f, 0.5f);
                Teleport(new Vector2(-10f, -2f));
                yield return Keys(1f, Key.W, Key.D);
                Assert.That(session.Player.GetComponent<PlayerMotor>().CurrentState.IsMoving, Is.False);
                Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Idle_UpRight"), Is.True);
                yield return Keys(0.3f, Key.W, Key.D, Key.LeftShift);
                Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("SneakIdle_UpRight"), Is.True);
            }
            finally { Object.Destroy(corner); }
        }

        [UnityTest]
        public IEnumerator 暂停与通关冻结当前帧且重启恢复初始状态()
        {
            yield return Keys(0.15f, Key.S, Key.A);
            session.Pause.SetPaused(true);
            Sprite frame = visual.sprite;
            float normalizedTime = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
            yield return Keys(0.25f, Key.W, Key.LeftShift);
            Assert.That(visual.sprite, Is.SameAs(frame));
            Assert.That(animator.GetCurrentAnimatorStateInfo(0).normalizedTime, Is.EqualTo(normalizedTime).Within(0.0001f));
            session.Pause.SetPaused(false);
            yield return Keys(0.12f, Key.W, Key.LeftShift);
            Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Sneak_Up"), Is.True);
            session.AdvanceRead(true, session.Settings.ReadDuration);
            Assert.That(session.DataRead, Is.True);
            Teleport(session.Exit.position);
            // 刚体开启插值，等待物理与显示位置同步后再检查出口判定。
            yield return Keys(0.08f);
            Assert.That(session.Completed, Is.True);
            frame = visual.sprite;
            normalizedTime = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
            yield return Keys(0.2f, Key.D);
            Assert.That(visual.sprite, Is.SameAs(frame));
            Assert.That(animator.GetCurrentAnimatorStateInfo(0).normalizedTime, Is.EqualTo(normalizedTime).Within(0.0001f));
            yield return Keys(0.05f);
            session.Restart();
            yield return null;
            yield return null;
            session = Object.FindFirstObjectByType<PrototypeSession>();
            animator = session.Player.GetComponentInChildren<Animator>();
            yield return Keys(0.1f);
            Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Idle_Down"), Is.True);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        private void Teleport(Vector2 position)
        {
            body.position = position;
            body.linearVelocity = Vector2.zero;
            Physics2D.SyncTransforms();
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
