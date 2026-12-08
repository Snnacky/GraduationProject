using System;
using NUnit.Framework;

namespace AccessMaze.Tests
{
    [TestFixture]
    public sealed class AuthorizationServiceTests
    {
        [Test]
        public void Request_BeforeConnect_PreservesAvailableToken()
        {
            using (var service = new AuthorizationService())
            {
                var device = new TestDevice("door");

                Assert.That(service.Request(device), Is.EqualTo(AuthorizationResult.NotConnected));
                Assert.That(service.Connected, Is.False);
                Assert.That(service.Owner, Is.Null);
                Assert.That(service.OccupiedCount, Is.Zero);
                Assert.That(device.AuthorizationState, Is.EqualTo(AuthorizationState.Default));
            }
        }

        [Test]
        public void Request_AfterConnect_GrantsSingleToken()
        {
            using (var service = new AuthorizationService())
            {
                var device = new TestDevice("door");
                service.Connect();

                Assert.That(service.Request(device), Is.EqualTo(AuthorizationResult.Success));
                Assert.That(service.Connected, Is.True);
                Assert.That(service.Owner, Is.SameAs(device));
                Assert.That(service.OccupiedCount, Is.EqualTo(1));
                Assert.That(device.AuthorizationState, Is.EqualTo(AuthorizationState.Authorized));
            }
        }

        [Test]
        public void Request_SameAuthorizedDevice_IsIdempotent()
        {
            using (var service = new AuthorizationService())
            {
                var device = new TestDevice("door");
                service.Connect();
                service.Request(device);

                Assert.That(service.Request(device), Is.EqualTo(AuthorizationResult.AlreadyAuthorized));
                Assert.That(service.OccupiedCount, Is.EqualTo(1));
                Assert.That(device.GrantCount, Is.EqualTo(1));
            }
        }

        [Test]
        public void Request_AnotherDeviceWhileOccupied_ReturnsBusy()
        {
            using (var service = new AuthorizationService())
            {
                var owner = new TestDevice("door");
                var other = new TestDevice("platform");
                service.Connect();
                service.Request(owner);

                Assert.That(service.Request(other), Is.EqualTo(AuthorizationResult.Busy));
                Assert.That(service.Owner, Is.SameAs(owner));
                Assert.That(other.AuthorizationState, Is.EqualTo(AuthorizationState.Default));
            }
        }

        [Test]
        public void Request_LockedDevice_DoesNotConsumeToken()
        {
            using (var service = new AuthorizationService())
            {
                var device = new TestDevice("alarm") { CanAuthorize = false };
                service.Connect();

                Assert.That(service.Request(device), Is.EqualTo(AuthorizationResult.Locked));
                Assert.That(service.OccupiedCount, Is.Zero);
            }
        }

        [Test]
        public void Request_NullDevice_ReturnsInvalidDevice()
        {
            using (var service = new AuthorizationService())
            {
                service.Connect();

                Assert.That(service.Request(null), Is.EqualTo(AuthorizationResult.InvalidDevice));
                Assert.That(service.OccupiedCount, Is.Zero);
            }
        }

        [Test]
        public void Revoke_WaitsForOwnerCompletionBeforeReturningToken()
        {
            using (var service = new AuthorizationService())
            {
                var owner = new TestDevice("door");
                var other = new TestDevice("platform");
                service.Connect();
                service.Request(owner);

                Assert.That(service.Revoke(owner), Is.EqualTo(AuthorizationResult.Success));
                Assert.That(service.Owner, Is.SameAs(owner));
                Assert.That(service.OccupiedCount, Is.EqualTo(1));
                Assert.That(service.Request(owner), Is.EqualTo(AuthorizationResult.Releasing));
                Assert.That(service.Request(other), Is.EqualTo(AuthorizationResult.Busy));

                owner.CompleteRelease();

                Assert.That(service.Owner, Is.Null);
                Assert.That(service.OccupiedCount, Is.Zero);
                Assert.That(service.Request(other), Is.EqualTo(AuthorizationResult.Success));
            }
        }

        [Test]
        public void Revoke_RepeatedRequest_DoesNotReturnTokenOrRestartRelease()
        {
            using (var service = new AuthorizationService())
            {
                var owner = new TestDevice("door");
                service.Connect();
                service.Request(owner);
                service.Revoke(owner);

                Assert.That(service.Revoke(owner), Is.EqualTo(AuthorizationResult.Releasing));
                Assert.That(owner.ReleaseCount, Is.EqualTo(1));
                Assert.That(service.OccupiedCount, Is.EqualTo(1));
            }
        }

        [Test]
        public void Revoke_NonOwner_CannotReturnAnotherDevicesToken()
        {
            using (var service = new AuthorizationService())
            {
                var owner = new TestDevice("door");
                var other = new TestDevice("platform");
                service.Connect();
                service.Request(owner);

                Assert.That(service.Revoke(other), Is.EqualTo(AuthorizationResult.InvalidDevice));
                Assert.That(service.Owner, Is.SameAs(owner));
                Assert.That(service.OccupiedCount, Is.EqualTo(1));
            }
        }

        [Test]
        public void Revoke_DeviceDefersStateChange_StillBeginsReleaseOnlyOnce()
        {
            using (var service = new AuthorizationService())
            {
                var owner = new TestDevice("door") { DeferReleaseStateChange = true };
                service.Connect();
                service.Request(owner);
                service.Revoke(owner);

                Assert.That(service.Revoke(owner), Is.EqualTo(AuthorizationResult.Releasing));
                Assert.That(service.Request(owner), Is.EqualTo(AuthorizationResult.Releasing));
                Assert.That(owner.ReleaseCount, Is.EqualTo(1));
                Assert.That(service.OccupiedCount, Is.EqualTo(1));
            }
        }

        [Test]
        public void ReleaseCompleted_WithDifferentDeviceIdentity_IsIgnored()
        {
            using (var service = new AuthorizationService())
            {
                var owner = new TestDevice("door");
                var sameIdImpostor = new TestDevice("door");
                service.Connect();
                service.Request(owner);
                service.Revoke(owner);

                owner.EmitReleaseCompleted(sameIdImpostor);

                Assert.That(service.Owner, Is.SameAs(owner));
                Assert.That(service.OccupiedCount, Is.EqualTo(1));
            }
        }

        [Test]
        public void ReleaseCompleted_StaleOwnerCannotReleaseNewOwnersToken()
        {
            using (var service = new AuthorizationService())
            {
                var first = new TestDevice("door");
                var second = new TestDevice("platform");
                service.Connect();
                service.Request(first);
                service.Revoke(first);
                first.CompleteRelease();
                service.Request(second);

                first.CompleteRelease();

                Assert.That(service.Owner, Is.SameAs(second));
                Assert.That(service.OccupiedCount, Is.EqualTo(1));
                Assert.That(first.SubscriberCount, Is.Zero);
            }
        }

        [Test]
        public void Request_SubscribesBeforeSynchronousGrantCompletion()
        {
            using (var service = new AuthorizationService())
            {
                var device = new TestDevice("door") { CompleteDuringGrant = true };
                service.Connect();

                Assert.That(service.Request(device), Is.EqualTo(AuthorizationResult.Success));
                Assert.That(service.Owner, Is.Null);
                Assert.That(service.OccupiedCount, Is.Zero);
                Assert.That(device.SubscriberCount, Is.Zero);
            }
        }

        [Test]
        public void Revoke_HandlesSynchronousReleaseCompletion()
        {
            using (var service = new AuthorizationService())
            {
                var device = new TestDevice("door") { CompleteDuringRelease = true };
                service.Connect();
                service.Request(device);

                Assert.That(service.Revoke(device), Is.EqualTo(AuthorizationResult.Success));
                Assert.That(service.Owner, Is.Null);
                Assert.That(service.OccupiedCount, Is.Zero);
                Assert.That(device.SubscriberCount, Is.Zero);
            }
        }

        [Test]
        public void Dispose_UnsubscribesFromOwnerAndIsIdempotent()
        {
            var service = new AuthorizationService();
            var device = new TestDevice("door");
            service.Connect();
            service.Request(device);

            service.Dispose();
            service.Dispose();

            Assert.That(device.SubscriberCount, Is.Zero);
        }

        [Test]
        public void Changed_ReportsConnectionGrantRevokeAndCompletion()
        {
            using (var service = new AuthorizationService())
            {
                var device = new TestDevice("door");
                var changes = 0;
                service.Changed += () => changes++;

                service.Connect();
                service.Connect();
                service.Request(device);
                service.Request(device);
                service.Revoke(device);
                service.Revoke(device);
                device.CompleteRelease();

                Assert.That(changes, Is.EqualTo(4));
            }
        }

        private sealed class TestDevice : IAuthorizableDevice
        {
            private Action<IAuthorizableDevice> _releaseCompleted;

            public TestDevice(string deviceId)
            {
                DeviceId = deviceId;
            }

            public string DeviceId { get; }
            public string DisplayName => DeviceId;
            public AuthorizationState AuthorizationState { get; private set; }
            public bool CanAuthorize { get; set; } = true;
            public bool CompleteDuringGrant { get; set; }
            public bool CompleteDuringRelease { get; set; }
            public bool DeferReleaseStateChange { get; set; }
            public int GrantCount { get; private set; }
            public int ReleaseCount { get; private set; }
            public int SubscriberCount => _releaseCompleted?.GetInvocationList().Length ?? 0;

            public event Action<IAuthorizableDevice> ReleaseCompleted
            {
                add => _releaseCompleted += value;
                remove => _releaseCompleted -= value;
            }

            public void GrantAuthorization()
            {
                GrantCount++;
                AuthorizationState = AuthorizationState.Authorized;
                if (CompleteDuringGrant)
                    CompleteRelease();
            }

            public void BeginRelease()
            {
                ReleaseCount++;
                if (!DeferReleaseStateChange)
                    AuthorizationState = AuthorizationState.Releasing;
                if (CompleteDuringRelease)
                    CompleteRelease();
            }

            public void CompleteRelease()
            {
                AuthorizationState = AuthorizationState.Default;
                EmitReleaseCompleted(this);
            }

            public void EmitReleaseCompleted(IAuthorizableDevice device)
            {
                _releaseCompleted?.Invoke(device);
            }
        }
    }
}
