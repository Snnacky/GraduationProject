using System;
using UnityEngine;

namespace AccessMaze
{
    [DisallowMultipleComponent, RequireComponent(typeof(GuardNavigator))]
    public sealed class SecurityGuard : MonoBehaviour
    {
        public GuardSettings Settings;
        public PrototypeSession Session;
        public Vector2[] PatrolPoints = Array.Empty<Vector2>();
        public Vector2 Facing = Vector2.right;
        public GuardState State => brain.State;
        public bool PlayerVisible { get; private set; }
        public Vector2 LastKnownPosition { get; private set; }
        public event Action<GuardState> StateChanged;
        public event Action CaptureConfirmed;
        private GuardStateMachine brain;
        private GuardNavigator navigator;
        private int patrolIndex;
        private float senseTime;
        private Vector2 home;
        private ContactFilter2D filter;
        private readonly RaycastHit2D[] hits = new RaycastHit2D[1];

        private void Awake()
        {
            home = transform.position;
            LastKnownPosition = home;
            brain = new GuardStateMachine(Settings.ConfirmDuration, Settings.CaptureDuration, Settings.SearchDuration);
            brain.Changed += OnStateChanged;
            navigator = GetComponent<GuardNavigator>();
            filter = new ContactFilter2D { useLayerMask = true, layerMask = Settings.ObstacleMask, useTriggers = false };
        }

        private void OnEnable()
        {
            Session.CentralAlarmRaised += Investigate;
            CaptureConfirmed += Session.Fail;
        }

        public void Investigate(Vector2 position)
        {
            if (!Session.Pause.IsRunning || !brain.ReportAlarm()) return;
            LastKnownPosition = position;
            navigator.ResetPath();
        }

        public bool CanSee(Vector2 position)
        {
            Vector2 offset = position - (Vector2)transform.position;
            float distance = offset.magnitude;
            if (distance > Settings.ViewDistance) return false;
            if (distance < 0.001f) return true;
            // 近身仍需无遮挡，避免墙两侧的角色被捕获。
            if (distance > Settings.CaptureDistance * 1.5f
                && Vector2.Dot(offset / distance, Facing.normalized) < Mathf.Cos(Settings.ViewAngle * 0.5f * Mathf.Deg2Rad)) return false;
            return Physics2D.Raycast(transform.position, offset / distance, filter, hits, distance) == 0;
        }

        private void FixedUpdate()
        {
            if (!Session.Pause.IsRunning || Time.deltaTime <= 0f) return;
            float deltaTime = Time.fixedDeltaTime;
            senseTime -= deltaTime;
            if (senseTime <= 0f)
            {
                senseTime = Settings.SenseInterval;
                PlayerVisible = CanSee(Session.Player.position);
                if (PlayerVisible) LastKnownPosition = Session.Player.position;
            }
            Vector2 position = transform.position;
            Vector2 destination = Destination();
            bool arrived = (destination - position).sqrMagnitude <= 0.0625f;
            bool captureRange = ((Vector2)Session.Player.position - position).sqrMagnitude <= Settings.CaptureDistance * Settings.CaptureDistance;
            // 捕获当帧再次检查视线，感知缓存不能使穿墙或离开后的玩家失败。
            brain.Tick(deltaTime, PlayerVisible, captureRange && CanSee(Session.Player.position), arrived || navigator.Unreachable);
            if (!Session.Pause.IsRunning) return;
            if (State == GuardState.Patrol && arrived && PatrolPoints.Length > 1)
                patrolIndex = (patrolIndex + 1) % PatrolPoints.Length;
            if (State == GuardState.Searching && arrived)
            {
                float angle = deltaTime * 100f * Mathf.Deg2Rad;
                Facing = new Vector2(Facing.x * Mathf.Cos(angle) - Facing.y * Mathf.Sin(angle), Facing.x * Mathf.Sin(angle) + Facing.y * Mathf.Cos(angle));
                return;
            }
            Vector2 previous = transform.position;
            navigator.Move(Destination(), State == GuardState.Chasing ? Settings.ChaseSpeed : Settings.PatrolSpeed, deltaTime);
            Vector2 movement = (Vector2)transform.position - previous;
            if (movement.sqrMagnitude > 0.000001f) Facing = movement.normalized;
        }

        private Vector2 Destination()
        {
            switch (State)
            {
                case GuardState.Patrol: return PatrolPoints.Length > 0 ? PatrolPoints[patrolIndex] : home;
                case GuardState.Returning: return home;
                default: return LastKnownPosition;
            }
        }

        private void OnStateChanged(GuardState state)
        {
            navigator.ResetPath();
            StateChanged?.Invoke(state);
            if (state == GuardState.Captured) CaptureConfirmed?.Invoke();
        }

        private void OnDisable()
        {
            if (Session == null) return;
            Session.CentralAlarmRaised -= Investigate;
            CaptureConfirmed -= Session.Fail;
        }
    }
}
