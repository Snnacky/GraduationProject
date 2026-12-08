using System;
using UnityEngine;

namespace AccessMaze
{
    public sealed class SecurityCamera : AuthorizableDevice
    {
        public PrototypeSettings Settings;
        public Transform Player;
        public SpriteRenderer Visual;
        public LineRenderer VisionOutline;
        public MeshFilter VisionFill;
        public Vector2 Facing = Vector2.left;
        public float Detection { get; private set; }
        public bool PlayerVisible { get; private set; }
        public int AlarmCount { get; private set; }
        public Vector2 LastDetectedPosition { get; private set; }
        public event Action AlarmRaised;
        public override bool CanAuthorize => true;
        public override string StatusText => AuthorizationState == AuthorizationState.Authorized ? "已授权 · 监视暂停" : "本地监视中";
        private float senseTimer;
        private float alarmCooldown;
        private readonly RaycastHit2D[] hits = new RaycastHit2D[8];
        private ContactFilter2D wallFilter;
        private Mesh visionMesh;
        private readonly Vector3[] vertices = new Vector3[26];
        private readonly int[] triangles = new int[72];

        private void Awake()
        {
            wallFilter = new ContactFilter2D { useLayerMask = true, layerMask = 1 << 9, useTriggers = false };
            visionMesh = new Mesh { name = "摄像头可见范围" };
            visionMesh.MarkDynamic();
            VisionFill.sharedMesh = visionMesh;
            for (int i = 0; i < 24; i++)
            {
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = i + 1;
                triangles[i * 3 + 2] = i + 2;
            }
            UpdateVision();
        }

        private void Update()
        {
            if (Time.deltaTime <= 0f) return;
            alarmCooldown = Mathf.Max(0f, alarmCooldown - Time.deltaTime);
            if (AuthorizationState == AuthorizationState.Authorized) return;
            senseTimer += Time.deltaTime;
            if (senseTimer < Settings.SenseInterval) return;
            float elapsed = senseTimer;
            senseTimer = 0f;
            PlayerVisible = CanSee(Player.position);
            Detection = Mathf.Clamp01(Detection + (PlayerVisible ? elapsed : -elapsed) / Settings.DetectionDuration);
            if (Detection >= 1f && alarmCooldown <= 0f)
            {
                alarmCooldown = Settings.AlarmInterval;
                AlarmCount++;
                LastDetectedPosition = Player.position;
                AlarmRaised?.Invoke();
            }
        }

        public bool CanSee(Vector2 point)
        {
            Vector2 offset = point - (Vector2)transform.position;
            float distance = offset.magnitude;
            if (distance > Settings.ViewDistance || distance < 0.001f) return false;
            if (Vector2.Dot(offset / distance, Facing.normalized) < Mathf.Cos(Settings.ViewAngle * 0.5f * Mathf.Deg2Rad)) return false;
            return Physics2D.Raycast(transform.position, offset / distance, wallFilter, hits, distance) == 0;
        }

        public override void GrantAuthorization()
        {
            AuthorizationState = AuthorizationState.Authorized;
            Detection = 0f;
            PlayerVisible = false;
            senseTimer = 0f;
            Visual.color = new Color(0.2f, 0.8f, 1f);
            VisionOutline.enabled = false;
            VisionFill.gameObject.SetActive(false);
            NotifyStateChanged();
        }

        public override void BeginRelease()
        {
            VisionOutline.enabled = true;
            VisionFill.gameObject.SetActive(true);
            Visual.color = new Color(1f, 0.6f, 0.22f);
            CompleteRelease();
        }

        public void UpdateVision()
        {
            if (visionMesh == null) return;
            float center = Mathf.Atan2(Facing.y, Facing.x) * Mathf.Rad2Deg;
            vertices[0] = Vector3.zero;
            VisionOutline.positionCount = vertices.Length + 1;
            VisionOutline.SetPosition(0, transform.position);
            for (int i = 0; i <= 24; i++)
            {
                float angle = (center - Settings.ViewAngle * 0.5f + Settings.ViewAngle * i / 24f) * Mathf.Deg2Rad;
                Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                int count = Physics2D.Raycast(transform.position, direction, wallFilter, hits, Settings.ViewDistance);
                float length = Settings.ViewDistance;
                for (int j = 0; j < count; j++) length = Mathf.Min(length, hits[j].distance);
                vertices[i + 1] = direction * length;
                VisionOutline.SetPosition(i + 1, transform.position + vertices[i + 1]);
            }
            VisionOutline.SetPosition(vertices.Length, transform.position);
            visionMesh.vertices = vertices;
            visionMesh.triangles = triangles;
            visionMesh.RecalculateBounds();
        }

        private void OnDestroy()
        {
            if (visionMesh != null) Destroy(visionMesh);
        }
    }
}
