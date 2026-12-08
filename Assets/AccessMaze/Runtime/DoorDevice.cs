using UnityEngine;

namespace AccessMaze
{
    public sealed class DoorDevice : AuthorizableDevice
    {
        public PrototypeSettings Settings;
        public SpriteRenderer Visual;
        public BoxCollider2D Barrier;
        public Rigidbody2D PlayerBody;
        private DoorMechanism mechanism;
        private LockoutWindow lockout;
        private readonly Collider2D[] occupants = new Collider2D[8];
        private readonly System.Collections.Generic.List<Collider2D> registeredOccupants = new System.Collections.Generic.List<Collider2D>(2);
        private ContactFilter2D actorFilter;
        public DoorMechanism Mechanism => mechanism;
        public float LockRemaining => lockout.Remaining;
        public override bool CanAuthorize => !lockout.IsLocked;
        public override string StatusText
        {
            get
            {
                if (lockout.IsLocked) return "临时封锁";
                switch (mechanism.State)
                {
                    case DoorState.Opening: return "正在开启";
                    case DoorState.Open: return "已授权 · 开启";
                    case DoorState.WaitingToClose: return "门口有人 · 等待关闭";
                    case DoorState.Closing: return "正在关闭 · 令牌未返还";
                    default: return "默认关闭";
                }
            }
        }

        private void Awake()
        {
            mechanism = new DoorMechanism(Settings.DoorDuration);
            lockout = new LockoutWindow(Settings.LockDuration, Settings.GraceDuration);
            mechanism.Released += CompleteRelease;
            actorFilter = new ContactFilter2D { useLayerMask = true, layerMask = 1 << 8, useTriggers = false };
        }

        private void Update()
        {
            if (Time.deltaTime <= 0f) return;
            DoorState previous = mechanism.State;
            bool wasLocked = lockout.IsLocked;
            lockout.Tick(Time.deltaTime);
            mechanism.Tick(Time.deltaTime, IsOccupied());
            Barrier.enabled = !mechanism.IsPassable;
            Visual.color = lockout.IsLocked ? new Color(0.9f, 0.22f, 0.25f) :
                AuthorizationState == AuthorizationState.Releasing ? new Color(1f, 0.68f, 0.2f) :
                mechanism.IsPassable ? new Color(0.18f, 0.8f, 0.9f, 0.25f) : new Color(0.2f, 0.65f, 0.8f);
            if (previous != mechanism.State || wasLocked != lockout.IsLocked) NotifyStateChanged();
        }

        public bool IsOccupied()
        {
            int count = Physics2D.OverlapBox(transform.position, new Vector2(1.1f, 2.2f), 0f, actorFilter, occupants);
            for (int i = 0; i < count; i++)
                if (occupants[i].attachedRigidbody == PlayerBody) return true;
            // 额外参与者通过通用碰撞体注册，不依赖安保或其他角色的具体类型。
            var doorway = new Bounds(transform.position, new Vector3(1.1f, 2.2f, 1f));
            for (int i = 0; i < registeredOccupants.Count; i++)
            {
                Collider2D occupant = registeredOccupants[i];
                if (occupant != null && occupant.enabled && occupant.gameObject.activeInHierarchy
                    && doorway.Intersects(occupant.bounds)) return true;
            }
            return false;
        }

        public void RegisterOccupant(Collider2D occupant)
        {
            if (occupant != null && !registeredOccupants.Contains(occupant)) registeredOccupants.Add(occupant);
        }

        public void UnregisterOccupant(Collider2D occupant) => registeredOccupants.Remove(occupant);

        public override void GrantAuthorization()
        {
            AuthorizationState = AuthorizationState.Authorized;
            mechanism.Grant();
            NotifyStateChanged();
        }

        public override void BeginRelease()
        {
            AuthorizationState = AuthorizationState.Releasing;
            mechanism.Revoke();
            NotifyStateChanged();
        }

        public bool ReceiveAlarm()
        {
            bool applied = lockout.TryTrigger(AuthorizationState != AuthorizationState.Default);
            if (applied) NotifyStateChanged();
            return applied;
        }

        private void OnDestroy()
        {
            if (mechanism != null) mechanism.Released -= CompleteRelease;
        }
    }
}
