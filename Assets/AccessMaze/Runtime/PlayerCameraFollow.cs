using UnityEngine;

namespace AccessMaze
{
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(Camera))]
    [DefaultExecutionOrder(100)]
    public sealed class PlayerCameraFollow : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private PlayerCameraSettings settings;

        private Camera view;
        private Vector3 focus;
        private Vector3 velocity;

        public Transform Target => target;
        public PlayerCameraSettings Settings => settings;

        public void Configure(Transform player, PlayerCameraSettings configuration)
        {
            target = player;
            settings = configuration;
            SnapToTarget();
        }

        private void OnEnable()
        {
            view = GetComponent<Camera>();
            SnapToTarget();
        }

        private void OnValidate()
        {
            view = GetComponent<Camera>();
            if (!Application.isPlaying) SnapToTarget();
        }

        public void SnapToTarget()
        {
            if (target == null || settings == null) return;
            if (view == null) view = GetComponent<Camera>();
            Quaternion rotation = ApplyLens();
            focus = Constrain(new Vector3(target.position.x, target.position.y, 0f));
            velocity = Vector3.zero;
            ApplyPose(rotation);
        }

        private void LateUpdate()
        {
            if (target == null || settings == null || view == null) return;
            // 战术暂停和通关当帧立即冻结，避免残余帧时间继续推动镜头。
            if (Application.isPlaying && (Time.timeScale <= 0f || Time.deltaTime <= 0f)) return;

            Quaternion rotation = ApplyLens();
            Vector3 desired = Constrain(new Vector3(target.position.x, target.position.y, 0f));
            focus = Application.isPlaying && settings.SmoothTime > 0f
                ? Vector3.SmoothDamp(focus, desired, ref velocity, settings.SmoothTime,
                    Mathf.Infinity, Time.deltaTime)
                : desired;
            // 屏幕比例改变时立即收回越界取景，再继续平滑跟随。
            focus = Constrain(focus);
            ApplyPose(rotation);
        }

        private Quaternion ApplyLens()
        {
            float tilt = Mathf.Clamp(settings.Tilt, 0f, 60f);
            float size = Mathf.Max(0.1f, settings.OrthographicSize);
            Rect bounds = settings.LevelBounds;
            if (settings.ClampToLevel && bounds.width > 0f && bounds.height > 0f)
            {
                // 倾斜后，视锥在二维平面上的纵向覆盖会增大。
                float verticalLimit = bounds.height * 0.5f * Mathf.Cos(tilt * Mathf.Deg2Rad);
                float horizontalLimit = bounds.width * 0.5f / Mathf.Max(0.01f, view.aspect);
                size = Mathf.Min(size, verticalLimit, horizontalLimit);
            }
            if (!view.orthographic) view.orthographic = true;
            size = Mathf.Max(0.01f, size);
            if (view.orthographicSize != size) view.orthographicSize = size;
            return Quaternion.Euler(tilt, 0f, 0f);
        }

        private Vector3 Constrain(Vector3 point)
        {
            Rect bounds = settings.LevelBounds;
            if (!settings.ClampToLevel || bounds.width <= 0f || bounds.height <= 0f) return point;
            float halfWidth = view.orthographicSize * view.aspect;
            float halfHeight = view.orthographicSize
                / Mathf.Cos(Mathf.Clamp(settings.Tilt, 0f, 60f) * Mathf.Deg2Rad);
            point.x = halfWidth * 2f >= bounds.width ? bounds.center.x
                : Mathf.Clamp(point.x, bounds.xMin + halfWidth, bounds.xMax - halfWidth);
            point.y = halfHeight * 2f >= bounds.height ? bounds.center.y
                : Mathf.Clamp(point.y, bounds.yMin + halfHeight, bounds.yMax - halfHeight);
            return point;
        }

        private void ApplyPose(Quaternion rotation)
        {
            Vector3 offset = rotation * (Vector3.back * Mathf.Max(1f, settings.Distance));
            Vector3 position = focus + offset;
            if (transform.position != position || transform.rotation != rotation)
                transform.SetPositionAndRotation(position, rotation);
        }
    }
}
