using NUnit.Framework;

namespace AccessMaze.Tests
{
    [TestFixture]
    public sealed class LockoutWindowTests
    {
        [Test]
        public void TryTrigger_WhileAuthorized_DoesNotLock()
        {
            var window = new LockoutWindow();

            Assert.That(window.TryTrigger(true), Is.False);
            Assert.That(window.IsLocked, Is.False);
            Assert.That(window.Remaining, Is.Zero);
        }

        [Test]
        public void TryTrigger_LocksForEightSecondsWithoutStacking()
        {
            var window = new LockoutWindow();

            Assert.That(window.TryTrigger(false), Is.True);
            Assert.That(window.Remaining, Is.EqualTo(8f));

            window.Tick(3f);

            Assert.That(window.TryTrigger(false), Is.False);
            Assert.That(window.Remaining, Is.EqualTo(5f));

            window.Tick(5f);

            Assert.That(window.IsLocked, Is.False);
            Assert.That(window.Remaining, Is.Zero);
        }

        [Test]
        public void TryTrigger_IgnoresAlarmsDuringFourSecondGracePeriod()
        {
            var window = new LockoutWindow();
            window.TryTrigger(false);
            window.Tick(8f);

            Assert.That(window.TryTrigger(false), Is.False);

            window.Tick(3.9f);

            Assert.That(window.TryTrigger(false), Is.False);

            window.Tick(0.2f);

            Assert.That(window.TryTrigger(false), Is.True);
            Assert.That(window.Remaining, Is.EqualTo(8f));
        }

        [Test]
        public void Tick_CrossingLockBoundary_ConsumesRemainingTimeFromGrace()
        {
            var window = new LockoutWindow();
            window.TryTrigger(false);
            window.Tick(10f);

            Assert.That(window.IsLocked, Is.False);
            Assert.That(window.TryTrigger(false), Is.False);

            window.Tick(2f);

            Assert.That(window.TryTrigger(false), Is.True);
        }

        [Test]
        public void Tick_CrossingBothBoundaries_AllowsImmediateNextAlarm()
        {
            var window = new LockoutWindow();
            window.TryTrigger(false);
            window.Tick(20f);

            Assert.That(window.IsLocked, Is.False);
            Assert.That(window.TryTrigger(false), Is.True);
        }

        [Test]
        public void Tick_NonPositiveDelta_PausesLockAndGrace()
        {
            var window = new LockoutWindow();
            window.TryTrigger(false);
            window.Tick(0f);
            window.Tick(-10f);

            Assert.That(window.Remaining, Is.EqualTo(8f));

            window.Tick(8f);
            window.Tick(0f);
            window.Tick(-10f);

            Assert.That(window.TryTrigger(false), Is.False);

            window.Tick(4f);

            Assert.That(window.TryTrigger(false), Is.True);
        }

        [Test]
        public void Tick_RepeatedSmallSteps_EndsLockAndGraceAtTheirDurations()
        {
            var window = new LockoutWindow();
            window.TryTrigger(false);
            for (var frame = 0; frame < 80; frame++)
                window.Tick(0.1f);

            Assert.That(window.IsLocked, Is.False);
            Assert.That(window.TryTrigger(false), Is.False);

            for (var frame = 0; frame < 40; frame++)
                window.Tick(0.1f);

            Assert.That(window.TryTrigger(false), Is.True);
        }
    }
}
