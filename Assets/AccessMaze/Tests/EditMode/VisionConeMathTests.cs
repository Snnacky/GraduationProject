using NUnit.Framework;
using UnityEngine;

namespace AccessMaze.Tests
{
    public sealed class VisionConeMathTests
    {
        [Test]
        public void GroundAndWorldSpace_RoundTripIsExact()
        {
            Vector2 world = new Vector2(2.4f, -1.35f);
            Vector2 ground = VisionConeMath.ToGroundSpace(world, 0.5f);
            Assert.That(ground.x, Is.EqualTo(2.4f).Within(0.0001f));
            Assert.That(ground.y, Is.EqualTo(-2.7f).Within(0.0001f));

            Vector2 roundTrip = VisionConeMath.ToWorldSpace(ground, 0.5f);
            Assert.That(roundTrip.x, Is.EqualTo(world.x).Within(0.0001f));
            Assert.That(roundTrip.y, Is.EqualTo(world.y).Within(0.0001f));
        }

        [Test]
        public void GetWorldRay_ProjectsTwoToOneEllipseAtCardinalAxes()
        {
            VisionConeMath.GetWorldRay(0f, 4f, 0.5f, out Vector2 eastDir, out float eastDist);
            Assert.That(eastDir.x, Is.EqualTo(1f).Within(0.0001f));
            Assert.That(eastDir.y, Is.EqualTo(0f).Within(0.0001f));
            Assert.That(eastDist, Is.EqualTo(4f).Within(0.0001f));

            VisionConeMath.GetWorldRay(Mathf.PI * 0.5f, 4f, 0.5f, out Vector2 northDir, out float northDist);
            Assert.That(northDir.x, Is.EqualTo(0f).Within(0.0001f));
            Assert.That(northDir.y, Is.EqualTo(1f).Within(0.0001f));
            Assert.That(northDist, Is.EqualTo(2f).Within(0.0001f));

            // 地面东南 45° 在 2:1 等距下应指向世界 (2, -1) 方向
            VisionConeMath.GetWorldRay(-Mathf.PI * 0.25f, 4f, 0.5f, out Vector2 seDir, out float seDist);
            Assert.That(seDir.y / seDir.x, Is.EqualTo(-0.5f).Within(0.0001f));
            Vector2 seEnd = seDir * seDist;
            Assert.That(VisionConeMath.ToGroundSpace(seEnd, 0.5f).magnitude, Is.EqualTo(4f).Within(0.0001f));
        }

        [Test]
        public void IsInSector_RespectsRangeAngleAndIsometricScale()
        {
            Vector2 facing = new Vector2(1f, -1f).normalized;
            // 世界偏移 (2, -1) -> 地面偏移 (2, -2)，距离 2.828，位于扇形正中
            Assert.That(VisionConeMath.IsInSector(new Vector2(2f, -1f), facing, 4f, 70f, 0.5f), Is.True);
            // 世界偏移 (3.5, -1.75) -> 地面偏移 (3.5, -3.5)，距离 4.95 > 4
            Assert.That(VisionConeMath.IsInSector(new Vector2(3.5f, -1.75f), facing, 4f, 70f, 0.5f), Is.False);
            // 反方向在扇角外
            Assert.That(VisionConeMath.IsInSector(new Vector2(-1f, 0.5f), facing, 4f, 70f, 0.5f), Is.False);
        }

        [Test]
        public void RotateGroundVector_PreservesLength()
        {
            Vector2 rotated = VisionConeMath.RotateGroundVector(Vector2.right, 90f);
            Assert.That(rotated.x, Is.EqualTo(0f).Within(0.0001f));
            Assert.That(rotated.y, Is.EqualTo(1f).Within(0.0001f));
            Assert.That(rotated.magnitude, Is.EqualTo(1f).Within(0.0001f));
        }
    }
}
