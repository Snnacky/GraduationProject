using NUnit.Framework;

namespace AccessMaze.Tests
{
    [TestFixture]
    public sealed class DoorMechanismTests
    {
        [Test]
        public void NewDoor_IsClosedAndBlocked()
        {
            var door = new DoorMechanism();

            Assert.That(door.State, Is.EqualTo(DoorState.Closed));
            Assert.That(door.IsPassable, Is.False);
            Assert.That(door.OpenFraction, Is.Zero);
        }

        [Test]
        public void Grant_OpensAfterFullDurationAndBlocksDuringOpening()
        {
            var door = new DoorMechanism();
            door.Grant();
            door.Tick(0.15f, false);

            Assert.That(door.State, Is.EqualTo(DoorState.Opening));
            Assert.That(door.IsPassable, Is.False);
            Assert.That(door.OpenFraction, Is.EqualTo(0.5f).Within(0.0001f));

            door.Tick(0.15f, false);

            Assert.That(door.State, Is.EqualTo(DoorState.Open));
            Assert.That(door.IsPassable, Is.True);
            Assert.That(door.OpenFraction, Is.EqualTo(1f));
        }

        [Test]
        public void Revoke_ClosesAfterFullDurationAndSignalsOnce()
        {
            var door = CreateOpenDoor();
            var releases = 0;
            door.Released += () => releases++;
            door.Revoke();

            Assert.That(door.State, Is.EqualTo(DoorState.Closing));
            Assert.That(door.IsPassable, Is.True);

            door.Tick(0.15f, false);

            Assert.That(door.OpenFraction, Is.EqualTo(0.5f).Within(0.0001f));
            Assert.That(releases, Is.Zero);

            door.Tick(0.15f, false);
            door.Tick(10f, false);
            door.Revoke();

            Assert.That(door.State, Is.EqualTo(DoorState.Closed));
            Assert.That(door.IsPassable, Is.False);
            Assert.That(door.OpenFraction, Is.Zero);
            Assert.That(releases, Is.EqualTo(1));
        }

        [Test]
        public void Revoke_WhileOccupied_WaitsUntilClearThenUsesFullDuration()
        {
            var door = CreateOpenDoor();
            door.Tick(0.01f, true);
            door.Revoke();

            Assert.That(door.State, Is.EqualTo(DoorState.WaitingToClose));
            Assert.That(door.IsPassable, Is.True);

            door.Tick(4f, true);

            Assert.That(door.State, Is.EqualTo(DoorState.WaitingToClose));
            Assert.That(door.OpenFraction, Is.EqualTo(1f));

            door.Tick(0.15f, false);

            Assert.That(door.State, Is.EqualTo(DoorState.Closing));
            Assert.That(door.OpenFraction, Is.EqualTo(0.5f).Within(0.0001f));

            door.Tick(0.15f, false);

            Assert.That(door.State, Is.EqualTo(DoorState.Closed));
        }

        [Test]
        public void Tick_OccupantEntersWhileClosing_RestartsFullClosingWindow()
        {
            var door = CreateOpenDoor();
            var releases = 0;
            door.Released += () => releases++;
            door.Revoke();
            door.Tick(0.2f, false);
            door.Tick(0.1f, true);

            Assert.That(door.State, Is.EqualTo(DoorState.WaitingToClose));
            Assert.That(door.IsPassable, Is.True);
            Assert.That(door.OpenFraction, Is.EqualTo(1f));
            Assert.That(releases, Is.Zero);

            door.Tick(0.2f, false);

            Assert.That(door.State, Is.EqualTo(DoorState.Closing));
            Assert.That(releases, Is.Zero);

            door.Tick(0.11f, false);

            Assert.That(door.State, Is.EqualTo(DoorState.Closed));
            Assert.That(releases, Is.EqualTo(1));
        }

        [Test]
        public void Revoke_WhileClosing_DoesNotResetElapsedTime()
        {
            var door = CreateOpenDoor();
            door.Revoke();
            door.Tick(0.2f, false);
            door.Revoke();
            door.Tick(0.11f, false);

            Assert.That(door.State, Is.EqualTo(DoorState.Closed));
        }

        [Test]
        public void Tick_NonPositiveDelta_DoesNotAdvanceOpeningOrClosing()
        {
            var door = new DoorMechanism();
            door.Grant();
            door.Tick(0f, false);
            door.Tick(-1f, false);

            Assert.That(door.State, Is.EqualTo(DoorState.Opening));
            Assert.That(door.OpenFraction, Is.Zero);

            door.Tick(0.3f, false);
            door.Revoke();
            door.Tick(0f, false);
            door.Tick(-1f, false);

            Assert.That(door.State, Is.EqualTo(DoorState.Closing));
            Assert.That(door.OpenFraction, Is.EqualTo(1f));
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        public void Tick_NonPositiveDelta_WhileClosingDoesNotReactToOccupancy(float deltaTime)
        {
            var door = CreateOpenDoor();
            var releases = 0;
            door.Released += () => releases++;
            door.Revoke();
            door.Tick(0.15f, false);

            door.Tick(deltaTime, true);

            Assert.That(door.State, Is.EqualTo(DoorState.Closing));
            Assert.That(door.OpenFraction, Is.EqualTo(0.5f).Within(0.0001f));
            Assert.That(door.IsPassable, Is.True);
            Assert.That(releases, Is.Zero);

            door.Tick(0.15f, false);

            Assert.That(door.State, Is.EqualTo(DoorState.Closed));
            Assert.That(releases, Is.EqualTo(1));
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        public void Tick_NonPositiveDelta_DoesNotChangeOccupancyForLaterRevoke(float deltaTime)
        {
            var door = CreateOpenDoor();

            door.Tick(deltaTime, true);
            door.Revoke();

            Assert.That(door.State, Is.EqualTo(DoorState.Closing));
            Assert.That(door.OpenFraction, Is.EqualTo(1f));
        }

        [Test]
        public void Grant_WhileWaitingToClose_CancelsPendingRelease()
        {
            var door = CreateOpenDoor();
            var releases = 0;
            door.Released += () => releases++;
            door.Tick(0.01f, true);
            door.Revoke();
            door.Grant();
            door.Tick(0.3f, false);

            Assert.That(door.State, Is.EqualTo(DoorState.Open));
            Assert.That(releases, Is.Zero);
        }

        [Test]
        public void Revoke_AcrossTwoGrantCycles_SignalsOncePerCompletedRelease()
        {
            var door = CreateOpenDoor();
            var releases = 0;
            door.Released += () => releases++;
            door.Revoke();
            door.Tick(0.3f, false);
            door.Grant();
            door.Tick(0.3f, false);
            door.Revoke();
            door.Tick(0.3f, false);

            Assert.That(door.State, Is.EqualTo(DoorState.Closed));
            Assert.That(releases, Is.EqualTo(2));
        }

        private static DoorMechanism CreateOpenDoor()
        {
            var door = new DoorMechanism();
            door.Grant();
            door.Tick(0.3f, false);
            return door;
        }
    }
}
