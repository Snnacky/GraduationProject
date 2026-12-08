using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace AccessMaze.Tests
{
    public sealed class DoorVisualPlayModeTests
    {
        private PrototypeSession session;
        private Rigidbody2D body;
        private Keyboard keyboard;
        private SpriteRenderer frame;
        private SpriteRenderer player;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            yield return SceneManager.LoadSceneAsync("IsolationPrototype");
            yield return null;
            session = Object.FindFirstObjectByType<PrototypeSession>();
            body = session.Player.GetComponent<Rigidbody2D>();
            frame = session.Door.GetComponent<IsolationDevicePresenter>().Visual;
            Transform south = session.Door.transform.Find("南侧门框");
            if (south != null) frame = south.GetComponentInChildren<SpriteRenderer>();
            player = session.Player.Find("PlayerVisual").GetComponent<SpriteRenderer>();
            keyboard = InputSystem.AddDevice<Keyboard>();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
            yield return null;
        }

        [UnityTest]
        public IEnumerator 角色穿过开启门洞时门框正确遮挡且前侧排序能恢复()
        {
            session.Connect();
            session.Request(session.Door);
            yield return new WaitForSeconds(0.4f);
            Assert.That(session.Door.GetComponent<IsolationDevicePresenter>().Visual.enabled, Is.False,
                "完全开启后通道中央不应遗留整张门框或门板。");
            body.position = session.Door.transform.position + new Vector3(-1.1f, 0f);
            body.linearVelocity = Vector2.zero;
            Physics2D.SyncTransforms();
            bool crossedFrame = false;
            float deadline = Time.unscaledTime + 3f;
            while (body.position.x < session.Door.transform.position.x + 1f && Time.unscaledTime < deadline)
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.D));
                yield return null;
                if (Mathf.Abs(body.position.x - session.Door.transform.position.x) < 0.35f)
                {
                    crossedFrame = true;
                    Assert.That(frame.sortingOrder, Is.GreaterThan(player.sortingOrder), "穿门时不能让人物盖住门框。");
                }
            }
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            Assert.That(crossedFrame, Is.True);
            Assert.That(body.position.x, Is.GreaterThan(session.Door.transform.position.x + 0.9f));

            body.position = session.Door.transform.position + new Vector3(0.8f, -1.5f);
            body.linearVelocity = Vector2.zero;
            Physics2D.SyncTransforms();
            // 刚体开启插值，必须等待物理步落实新位置后再判断脚底的前后关系。
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            yield return null;
            Assert.That(player.transform.position.y, Is.LessThan(frame.bounds.min.y), "角色脚底应已经移动到门框前侧。");
            Assert.That(frame.sortingOrder, Is.LessThan(player.sortingOrder), "角色站在门框前侧时应显示在前。");
        }

        [UnityTest]
        public IEnumerator 开门后门框两端仍阻挡角色但中间通道可通过()
        {
            session.Connect();
            session.Request(session.Door);
            yield return new WaitForSeconds(0.4f);
            var north = session.Door.transform.Find("北侧门框").GetComponent<BoxCollider2D>();
            var south = session.Door.transform.Find("南侧门框").GetComponent<BoxCollider2D>();
            float halfHeight = session.Player.GetComponent<CapsuleCollider2D>().size.y * 0.5f;
            body.position = session.Door.transform.position;
            body.linearVelocity = Vector2.zero;
            Physics2D.SyncTransforms();
            float until = Time.time + 0.65f;
            while (Time.time < until)
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                yield return null;
            }
            Assert.That(body.position.y + halfHeight, Is.LessThanOrEqualTo(north.bounds.min.y + 0.04f));
            body.position = session.Door.transform.position;
            body.linearVelocity = Vector2.zero;
            Physics2D.SyncTransforms();
            until = Time.time + 0.65f;
            while (Time.time < until)
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.S));
                yield return null;
            }
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            Assert.That(body.position.y - halfHeight, Is.GreaterThanOrEqualTo(south.bounds.max.y - 0.04f));
        }
    }
}
