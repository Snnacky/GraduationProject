using NUnit.Framework;
using UnityEngine;

namespace AccessMaze.Tests
{
    public sealed class PlayerFacingTests
    {
        [TestCase(0f, -1f, 0)]
        [TestCase(-1f, 0f, 1)]
        [TestCase(1f, 0f, 2)]
        [TestCase(0f, 1f, 3)]
        [TestCase(-1f, -1f, 4)]
        [TestCase(1f, -1f, 5)]
        [TestCase(-1f, 1f, 6)]
        [TestCase(1f, 1f, 7)]
        public void 八方向输入由输入向量决定且不受旧朝向影响(float x, float y, int expected)
        {
            for (int previous = -1; previous < 8; previous++)
            {
                var input = new Vector2(x, y);
                Assert.That((int)PlayerAnimationPresenter.ResolveFacing(input, (PlayerFacing)previous),
                    Is.EqualTo(expected), "旧朝向：" + previous);
                Assert.That((int)PlayerAnimationPresenter.ResolveFacing(input.normalized, (PlayerFacing)previous),
                    Is.EqualTo(expected), "归一化后的旧朝向：" + previous);
            }
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        public void 零输入保留八方向中的最后朝向(int current)
        {
            Assert.That((int)PlayerAnimationPresenter.ResolveFacing(Vector2.zero, (PlayerFacing)current),
                Is.EqualTo(current));
        }

        [TestCase("Down", 0)]
        [TestCase("Left", 1)]
        [TestCase("Right", 2)]
        [TestCase("Up", 3)]
        [TestCase("DownLeft", 4)]
        [TestCase("DownRight", 5)]
        [TestCase("UpLeft", 6)]
        [TestCase("UpRight", 7)]
        public void 朝向名称与动画参数数值兼容(string name, int expected)
        {
            Assert.That(System.Enum.IsDefined(typeof(PlayerFacing), name), Is.True);
            Assert.That((int)System.Enum.Parse(typeof(PlayerFacing), name), Is.EqualTo(expected));
        }
    }
}
