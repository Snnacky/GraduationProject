using System;
using NUnit.Framework;
using UnityEngine;

namespace AccessMaze.Tests
{
    public sealed class NetworkCablePathTests
    {
        [Test]
        public void 光点按折线累计长度推进并准确经过拐角()
        {
            var path = new NetworkCablePath(Vector3.zero, new Vector3(3, 0),
                new[] { new Vector3(0, 4), new Vector3(3, 4) });
            Assert.That(path.Sample(0f), Is.EqualTo(Vector3.zero));
            Assert.That(Vector3.Distance(path.Sample(4f / 11f), new Vector3(0, 4)), Is.LessThan(0.0001f));
            Assert.That(Vector3.Distance(path.Sample(0.5f), new Vector3(1.5f, 4)), Is.LessThan(0.0001f));
            Assert.That(path.Sample(1f), Is.EqualTo(new Vector3(3, 0)));
            Assert.That(path.Sample(-1f), Is.EqualTo(Vector3.zero));
            Assert.That(path.Sample(2f), Is.EqualTo(new Vector3(3, 0)));
        }

        [Test]
        public void 反向链路复用同一条折线路径()
        {
            var points = new[] { new Vector3(0, 4), new Vector3(3, 4) };
            var forward = new NetworkCablePath(Vector3.zero, new Vector3(3, 0), points);
            var reverse = new NetworkCablePath(new Vector3(3, 0), Vector3.zero, points, true);
            for (int i = 0; i <= 10; i++)
                Assert.That(Vector3.Distance(forward.Sample(i * 0.1f), reverse.Sample(1f - i * 0.1f)),
                    Is.LessThan(0.0001f));
        }

        [Test]
        public void 重合拐点和零长度路径不会产生非法坐标()
        {
            var path = new NetworkCablePath(Vector3.zero, Vector3.right,
                new[] { Vector3.zero, Vector3.zero, Vector3.right });
            Assert.That(path.Sample(0.5f), Is.EqualTo(Vector3.right * 0.5f));
            var zero = new NetworkCablePath(Vector3.one, Vector3.one, new[] { Vector3.one });
            Assert.That(zero.Sample(0.5f), Is.EqualTo(Vector3.one));
        }

        [Test]
        public void 缺失拐点或非法坐标不能退回穿房间直连()
        {
            Assert.Throws<ArgumentException>(() => new NetworkCablePath(Vector3.zero, Vector3.one, null));
            Assert.Throws<ArgumentException>(() => new NetworkCablePath(Vector3.zero, Vector3.one, Array.Empty<Vector3>()));
            Assert.Throws<ArgumentException>(() => new NetworkCablePath(Vector3.zero, Vector3.one,
                new[] { new Vector3(float.NaN, 0, 0) }));
        }
    }
}
