using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace AccessMaze.Tests
{
    [TestFixture]
    public sealed class NetworkIsolationRulesTests
    {
        [Test]
        public void Topology_AlternateRoutePreservesConnectivityUntilBothPathsBreak()
        {
            var topology = new NetworkTopology(4, 0, new[]
            {
                new NetworkLink(0, 1), new NetworkLink(1, 3),
                new NetworkLink(0, 2), new NetworkLink(2, 3)
            });
            var changes = 0;
            topology.Changed += () => changes++;

            topology.SetLinkEnabled(1, false);
            topology.SetLinkEnabled(1, false);
            Assert.That(topology.IsReachable(3), Is.True);
            topology.SetLinkEnabled(3, false);

            Assert.That(topology.IsReachable(3), Is.False);
            Assert.That(topology.AreConnected(1, 2), Is.True);
            Assert.That(topology.AreConnected(3, 3), Is.True);
            Assert.That(changes, Is.EqualTo(2));
            Assert.That(topology.NodeCount, Is.EqualTo(4));
            Assert.That(topology.LinkCount, Is.EqualTo(4));
            Assert.That(topology.GatewayNode, Is.Zero);
            Assert.That(topology.GetLink(1).From, Is.EqualTo(1));
            Assert.That(topology.IsLinkEnabled(1), Is.False);
        }

        [Test]
        public void Topology_RejectsInvalidNodesDuplicateEdgesAndSelfLoops()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new NetworkTopology(0, 0, new NetworkLink[0]));
            Assert.Throws<ArgumentOutOfRangeException>(() => new NetworkTopology(2, 2, new NetworkLink[0]));
            Assert.Throws<ArgumentNullException>(() => new NetworkTopology(2, 0, null));
            Assert.Throws<ArgumentException>(() => new NetworkTopology(2, 0, new[] { new NetworkLink(0, 0) }));
            Assert.Throws<ArgumentException>(() => new NetworkTopology(2, 0, new[] { new NetworkLink(0, 2) }));
            Assert.Throws<ArgumentException>(() => new NetworkTopology(2, 0, new[]
            {
                new NetworkLink(0, 1), new NetworkLink(1, 0)
            }));
            var topology = new NetworkTopology(2, 0, new[] { new NetworkLink(0, 1, false) });
            Assert.That(topology.IsReachable(1), Is.False);
            Assert.Throws<ArgumentOutOfRangeException>(() => topology.IsReachable(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => topology.AreConnected(0, 2));
            Assert.Throws<ArgumentOutOfRangeException>(() => topology.SetLinkEnabled(1, true));
        }

        [Test]
        public void Authorization_TwoSlotsUseIdentityAndKeepReleasingSlotOccupied()
        {
            using (var service = new AuthorizationService(2))
            {
                var first = new Device("same");
                var second = new Device("same");
                var third = new Device("third");
                service.Connect();
                Assert.That(service.Request(first), Is.EqualTo(AuthorizationResult.Success));
                Assert.That(service.Request(second), Is.EqualTo(AuthorizationResult.Success));
                Assert.That(service.Request(third), Is.EqualTo(AuthorizationResult.Busy));
                Assert.That(service.Capacity, Is.EqualTo(2));
                Assert.That(service.GetOwner(0), Is.SameAs(first));
                Assert.That(service.GetOwner(1), Is.SameAs(second));
                Assert.That(service.Owns(second), Is.True);

                service.Revoke(first);
                Assert.That(service.Request(third), Is.EqualTo(AuthorizationResult.Busy));
                first.Complete();
                Assert.That(service.Owner, Is.SameAs(second));
                Assert.That(service.Request(third), Is.EqualTo(AuthorizationResult.Success));
                Assert.That(service.OccupiedCount, Is.EqualTo(2));
            }
        }

        [Test]
        public void Authorization_EligibilityFollowsExistingStatePrecedenceAndDoesNotBlockRevoke()
        {
            using (var service = new AuthorizationService(2))
            {
                var owner = new Device("owner");
                var other = new Device("other") { CanAuthorize = false };
                service.Eligibility = _ => AuthorizationResult.Offline;
                Assert.That(service.Request(owner), Is.EqualTo(AuthorizationResult.NotConnected));
                service.Connect();
                Assert.That(service.Request(other), Is.EqualTo(AuthorizationResult.Offline));
                service.Eligibility = _ => AuthorizationResult.ReadOnly;
                Assert.That(service.Request(owner), Is.EqualTo(AuthorizationResult.ReadOnly));
                service.Eligibility = null;
                service.Request(owner);
                service.Eligibility = _ => AuthorizationResult.Offline;
                Assert.That(service.Request(owner), Is.EqualTo(AuthorizationResult.AlreadyAuthorized));
                Assert.That(service.Revoke(owner), Is.EqualTo(AuthorizationResult.Success));
                Assert.That(service.Request(owner), Is.EqualTo(AuthorizationResult.Releasing));
                owner.Complete();
                Assert.That(service.OccupiedCount, Is.Zero);
            }
        }

        [Test]
        public void Authorization_ReconcileReleasesEveryOfflineOwnerWithSynchronousCallbacks()
        {
            using (var service = new AuthorizationService(3))
            {
                var first = new Device("first") { CompleteSynchronously = true };
                var second = new Device("second") { CompleteSynchronously = true };
                var connected = new Device("connected");
                service.Connect();
                service.Request(first);
                service.Request(second);
                service.Request(connected);

                service.ReconcileConnectivity(device => ReferenceEquals(device, connected));

                Assert.That(first.ReleaseCount, Is.EqualTo(1));
                Assert.That(second.ReleaseCount, Is.EqualTo(1));
                Assert.That(service.OccupiedCount, Is.EqualTo(1));
                Assert.That(service.Owner, Is.SameAs(connected));
                service.ReconcileConnectivity(_ => true);
                Assert.That(service.Owns(first), Is.False);
            }
        }

        [Test]
        public void Authorization_CompletionCannotSpoofAnotherOwnerOrAnEarlierLease()
        {
            using (var service = new AuthorizationService(2))
            {
                var first = new Device("same");
                var second = new Device("same");
                service.Connect();
                service.Request(first);
                service.Request(second);
                var staleCompletion = first.CaptureCompletion();

                first.Emit(second);
                Assert.That(service.OccupiedCount, Is.EqualTo(2));
                service.Revoke(first);
                first.Complete();
                service.Request(first);
                staleCompletion(first);

                Assert.That(service.OccupiedCount, Is.EqualTo(2));
                Assert.That(service.Owns(first), Is.True);
                Assert.That(service.Owns(second), Is.True);
            }
        }

        [Test]
        public void Authorization_DisposeUnsubscribesAllOwnersAndRejectsInvalidCapacity()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new AuthorizationService(0));
            var service = new AuthorizationService(2);
            var first = new Device("first");
            var second = new Device("second");
            service.Connect();
            service.Request(first);
            service.Request(second);
            service.Dispose();
            service.Dispose();

            Assert.That(first.SubscriberCount, Is.Zero);
            Assert.That(second.SubscriberCount, Is.Zero);
            Assert.That(service.OccupiedCount, Is.Zero);
            Assert.Throws<ObjectDisposedException>(() => service.Request(first));
        }

        [Test]
        public void Alarm_HopsExposeInterpolationAndEachEdgeConsumesTime()
        {
            var topology = Chain(3);
            using (var alarm = new AlarmPropagationService(topology, 2, 0.75f))
            {
                var delivered = new List<long>();
                alarm.Delivered += delivered.Add;
                var id = alarm.Raise(0);
                alarm.Tick(0.375f);
                var hop = alarm.GetActiveHop(0);
                Assert.That(hop.EventId, Is.EqualTo(id));
                Assert.That(hop.From, Is.Zero);
                Assert.That(hop.To, Is.EqualTo(1));
                Assert.That(hop.Progress, Is.EqualTo(0.5f).Within(0.00001f));
                alarm.Tick(0.375f);
                Assert.That(alarm.ActiveHopCount, Is.EqualTo(1));
                Assert.That(alarm.GetActiveHop(0).From, Is.EqualTo(1));
                Assert.That(delivered, Is.Empty);
                alarm.Tick(0.75f);
                Assert.That(delivered, Is.EqualTo(new[] { id }));
                Assert.That(alarm.ActiveHopCount, Is.Zero);
            }
        }

        [Test]
        public void Alarm_CycleAndForkReceiveEachNodeOnceAndDeliverOncePerEvent()
        {
            var topology = new NetworkTopology(5, 0, new[]
            {
                new NetworkLink(0, 1), new NetworkLink(0, 2),
                new NetworkLink(1, 3), new NetworkLink(2, 3),
                new NetworkLink(3, 4), new NetworkLink(4, 1)
            });
            using (var alarm = new AlarmPropagationService(topology, 3, 1f, 10f))
            {
                var delivered = new List<long>();
                var started = new List<string>();
                alarm.Delivered += delivered.Add;
                alarm.HopStarted += (id, from, to) => started.Add(id + ":" + from + ":" + to);
                var first = alarm.Raise(0);
                var second = alarm.Raise(0);
                alarm.Tick(8f);

                Assert.That(delivered, Is.EquivalentTo(new[] { first, second }));
                Assert.That(started.Count, Is.EqualTo(new HashSet<string>(started).Count));
                Assert.That(started.Count, Is.LessThanOrEqualTo(topology.LinkCount * 2));
                Assert.That(alarm.ActiveHopCount, Is.Zero);
            }
        }

        [Test]
        public void Alarm_GlobalLifetimeExpiresBeforeArrivalIncludingExactBoundary()
        {
            using (var alarm = new AlarmPropagationService(Chain(3), 2, 1f, 2f))
            {
                var count = 0;
                alarm.Delivered += _ => count++;
                alarm.Raise(0);
                alarm.Tick(3f);
                Assert.That(count, Is.Zero);
                Assert.That(alarm.ActiveHopCount, Is.Zero);
            }
            using (var alarm = new AlarmPropagationService(Chain(3), 2, 1f, 2.1f))
            {
                var count = 0;
                alarm.Delivered += _ => count++;
                alarm.Raise(0);
                alarm.Tick(3f);
                Assert.That(count, Is.EqualTo(1));
            }
        }

        [Test]
        public void Alarm_DisconnectCancelsImmediatelyAndReconnectDoesNotReplay()
        {
            var topology = Chain(3);
            using (var alarm = new AlarmPropagationService(topology, 2, 1f))
            {
                var cancelled = new List<string>();
                var delivered = 0;
                alarm.HopCancelled += (id, from, to) => cancelled.Add(from + ":" + to);
                alarm.Delivered += _ => delivered++;
                alarm.Raise(0);
                alarm.Tick(0.5f);
                topology.SetLinkEnabled(0, false);
                Assert.That(alarm.ActiveHopCount, Is.Zero);
                Assert.That(cancelled, Is.EqualTo(new[] { "0:1" }));
                topology.SetLinkEnabled(0, true);
                alarm.Tick(3f);
                Assert.That(delivered, Is.Zero);
                Assert.That(alarm.ActiveHopCount, Is.Zero);
                alarm.Raise(0);
                alarm.Tick(2f);
                Assert.That(delivered, Is.EqualTo(1));
            }
        }

        [Test]
        public void Alarm_AlternativeInFlightPathSurvivesOneBrokenBranch()
        {
            var topology = new NetworkTopology(4, 0, new[]
            {
                new NetworkLink(0, 1), new NetworkLink(0, 2),
                new NetworkLink(1, 3), new NetworkLink(2, 3)
            });
            using (var alarm = new AlarmPropagationService(topology, 3, 1f))
            {
                var delivered = 0;
                alarm.Delivered += _ => delivered++;
                alarm.Raise(0);
                alarm.Tick(1.5f);
                topology.SetLinkEnabled(2, false);
                alarm.Tick(0.5f);
                Assert.That(delivered, Is.EqualTo(1));
            }
        }

        [Test]
        public void Alarm_DeliveryCannotBeRetractedByLaterIsolation()
        {
            var topology = Chain(3);
            using (var alarm = new AlarmPropagationService(topology, 1, 1f))
            {
                var delivered = 0;
                alarm.Delivered += _ => delivered++;
                alarm.Raise(0);
                alarm.Tick(1f);
                topology.SetLinkEnabled(0, false);
                topology.SetLinkEnabled(1, false);
                topology.SetLinkEnabled(0, true);
                topology.SetLinkEnabled(1, true);
                alarm.Tick(5f);
                Assert.That(delivered, Is.EqualTo(1));
            }
        }

        [Test]
        public void Alarm_LongTickMatchesSmallTicksIncludingCallbackRaisedEvents()
        {
            var single = RunTimeline(4f, 1);
            var divided = RunTimeline(0.25f, 16);
            Assert.That(single, Is.EqualTo(divided));
        }

        [Test]
        public void Alarm_DecimalDurationsPreserveFramePartitionAndLifetimeBoundary()
        {
            using (var single = new AlarmPropagationService(Chain(2), 1, 0.3f))
            using (var divided = new AlarmPropagationService(Chain(2), 1, 0.3f))
            {
                var singleCount = 0;
                var dividedCount = 0;
                single.Delivered += _ => singleCount++;
                divided.Delivered += _ => dividedCount++;
                single.Raise(0);
                divided.Raise(0);
                single.Tick(0.3f);
                for (var i = 0; i < 3; i++)
                    divided.Tick(0.1f);
                Assert.That(singleCount, Is.EqualTo(1));
                Assert.That(dividedCount, Is.EqualTo(singleCount));
            }
            using (var alarm = new AlarmPropagationService(Chain(4), 3, 0.1f, 0.3f))
            {
                var delivered = 0;
                alarm.Delivered += _ => delivered++;
                alarm.Raise(0);
                alarm.Tick(0.3f);
                Assert.That(delivered, Is.Zero);
            }
        }

        [Test]
        public void Alarm_TopologyMayChangeDuringHopCallbacksAndDisposeStopsPropagation()
        {
            var topology = Chain(3);
            using (var alarm = new AlarmPropagationService(topology, 2, 1f))
            {
                var cancelled = 0;
                alarm.HopCancelled += (id, from, to) => cancelled++;
                alarm.HopStarted += (id, from, to) => topology.SetLinkEnabled(from, false);
                alarm.Raise(0);
                Assert.That(cancelled, Is.EqualTo(1));
                Assert.That(alarm.ActiveHopCount, Is.Zero);
            }
            var disposed = new AlarmPropagationService(Chain(3), 2, 1f);
            disposed.HopStarted += (id, from, to) => disposed.Dispose();
            disposed.Raise(0);
            Assert.That(disposed.ActiveHopCount, Is.Zero);
            Assert.Throws<ObjectDisposedException>(() => disposed.Tick(1f));
        }

        [Test]
        public void Alarm_DisposeClearsEventsAndUnsubscribesTopology()
        {
            var topology = Chain(3);
            var alarm = new AlarmPropagationService(topology, 2);
            var cancelled = 0;
            alarm.HopCancelled += (id, from, to) => cancelled++;
            alarm.Raise(0);
            alarm.Dispose();
            alarm.Dispose();
            topology.SetLinkEnabled(0, false);
            Assert.That(alarm.ActiveHopCount, Is.Zero);
            Assert.That(cancelled, Is.Zero);
            Assert.Throws<ObjectDisposedException>(() => alarm.Raise(0));
        }

        [Test]
        public void Alarm_ValidatesTimingAndNodeInputs()
        {
            Assert.Throws<ArgumentNullException>(() => new AlarmPropagationService(null, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new AlarmPropagationService(Chain(2), 2));
            Assert.Throws<ArgumentOutOfRangeException>(() => new AlarmPropagationService(Chain(2), 1, 0f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new AlarmPropagationService(Chain(2), 1, 1f, float.NaN));
            using (var alarm = new AlarmPropagationService(Chain(2), 1))
            {
                Assert.Throws<ArgumentOutOfRangeException>(() => alarm.Raise(-1));
                Assert.Throws<ArgumentOutOfRangeException>(() => alarm.Tick(float.PositiveInfinity));
                Assert.Throws<ArgumentOutOfRangeException>(() => alarm.Tick(-1f));
                Assert.Throws<ArgumentOutOfRangeException>(() => alarm.GetActiveHop(0));
            }
        }

        private static NetworkTopology Chain(int count)
        {
            var links = new NetworkLink[count - 1];
            for (var i = 0; i < links.Length; i++)
                links[i] = new NetworkLink(i, i + 1);
            return new NetworkTopology(count, 0, links);
        }

        private static List<string> RunTimeline(float step, int ticks)
        {
            var trace = new List<string>();
            using (var alarm = new AlarmPropagationService(Chain(4), 3, 0.5f, 3f))
            {
                alarm.HopStarted += (id, from, to) => trace.Add("H:" + id + ":" + from + ":" + to);
                alarm.Delivered += id =>
                {
                    trace.Add("D:" + id);
                    if (id == 1)
                        alarm.Raise(0);
                };
                alarm.Raise(0);
                for (var i = 0; i < ticks; i++)
                    alarm.Tick(step);
                Assert.That(alarm.ActiveHopCount, Is.Zero);
            }
            return trace;
        }

        private sealed class Device : IAuthorizableDevice
        {
            private Action<IAuthorizableDevice> _completed;
            public Device(string id) { DeviceId = id; }
            public string DeviceId { get; }
            public string DisplayName => DeviceId;
            public AuthorizationState AuthorizationState { get; private set; }
            public bool CanAuthorize { get; set; } = true;
            public bool CompleteSynchronously { get; set; }
            public int ReleaseCount { get; private set; }
            public int SubscriberCount => _completed?.GetInvocationList().Length ?? 0;
            public event Action<IAuthorizableDevice> ReleaseCompleted
            {
                add => _completed += value;
                remove => _completed -= value;
            }
            public void GrantAuthorization() { AuthorizationState = AuthorizationState.Authorized; }
            public void BeginRelease()
            {
                ReleaseCount++;
                AuthorizationState = AuthorizationState.Releasing;
                if (CompleteSynchronously)
                    Complete();
            }
            public void Complete()
            {
                AuthorizationState = AuthorizationState.Default;
                Emit(this);
            }
            public void Emit(IAuthorizableDevice payload) { _completed?.Invoke(payload); }
            public Action<IAuthorizableDevice> CaptureCompletion() { return _completed; }
        }
    }
}
