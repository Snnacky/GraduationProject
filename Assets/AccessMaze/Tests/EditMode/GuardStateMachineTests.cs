using NUnit.Framework;

namespace AccessMaze.Tests
{
    public sealed class GuardStateMachineTests
    {
        [Test]
        public void 警报只触发调查且不能覆盖直接追捕()
        {
            var brain = new GuardStateMachine(0.3f, 0.25f, 6f);
            Assert.That(brain.ReportAlarm(), Is.True);
            Assert.That(brain.State, Is.EqualTo(GuardState.Investigating));
            brain.Tick(0.31f, true, false, false);
            Assert.That(brain.State, Is.EqualTo(GuardState.Chasing));
            Assert.That(brain.ReportAlarm(), Is.False);
        }

        [Test]
        public void 丢失视线后到最后位置搜索六秒再返回()
        {
            var brain = new GuardStateMachine(0.3f, 0.25f, 6f);
            brain.Tick(0.31f, true, false, false);
            brain.Tick(0.1f, false, false, false);
            Assert.That(brain.State, Is.EqualTo(GuardState.Searching));
            brain.Tick(10f, false, false, false);
            Assert.That(brain.State, Is.EqualTo(GuardState.Searching));
            brain.Tick(5.9f, false, false, true);
            Assert.That(brain.State, Is.EqualTo(GuardState.Searching));
            brain.Tick(0.11f, false, false, true);
            Assert.That(brain.State, Is.EqualTo(GuardState.Returning));
            brain.Tick(0.1f, false, false, true);
            Assert.That(brain.State, Is.EqualTo(GuardState.Patrol));
        }

        [Test]
        public void 捕获要求持续近身无遮挡且失败后不再转换()
        {
            var brain = new GuardStateMachine(0.3f, 0.25f, 6f);
            brain.Tick(0.31f, true, false, false);
            brain.Tick(0.2f, true, true, false);
            Assert.That(brain.State, Is.EqualTo(GuardState.Chasing));
            brain.Tick(0.1f, true, false, false);
            brain.Tick(0.2f, true, true, false);
            Assert.That(brain.State, Is.EqualTo(GuardState.Chasing));
            brain.Tick(0f, true, true, false);
            Assert.That(brain.State, Is.EqualTo(GuardState.Chasing));
            brain.Tick(0.06f, true, true, false);
            Assert.That(brain.State, Is.EqualTo(GuardState.Captured));
            Assert.That(brain.ReportAlarm(), Is.False);
            brain.Tick(100f, false, false, true);
            Assert.That(brain.State, Is.EqualTo(GuardState.Captured));
        }
    }
}
