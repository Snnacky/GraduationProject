using UnityEngine;

namespace AccessMaze
{
    [DisallowMultipleComponent]
    public sealed class GuardVisualPresenter : MonoBehaviour
    {
        public SecurityGuard Guard;
        public SpriteRenderer Body;
        public TextMesh Label;
        public LineRenderer Vision;
        private readonly RaycastHit2D[] hits = new RaycastHit2D[1];
        private ContactFilter2D filter;

        private void OnEnable() => Guard.StateChanged += Refresh;
        private void OnDisable() { if (Guard != null) Guard.StateChanged -= Refresh; }

        private void Start()
        {
            Font font = ProjectTypography.LoadPrimaryFont();
            Label.font = font;
            Label.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            filter = new ContactFilter2D { useLayerMask = true, layerMask = Guard.Settings.ObstacleMask, useTriggers = false };
            Refresh(Guard.State);
        }

        private void Refresh(GuardState state)
        {
            string status;
            switch (state)
            {
                case GuardState.Investigating: status = "调查警报"; break;
                case GuardState.Chasing: status = "追捕中！"; break;
                case GuardState.Searching: status = "搜索中"; break;
                case GuardState.Returning: status = "返回巡逻"; break;
                case GuardState.Captured: status = "已捕获"; break;
                default: status = "巡逻"; break;
            }
            Color color = state == GuardState.Chasing || state == GuardState.Captured
                ? new Color(1f, 0.25f, 0.2f) : state == GuardState.Patrol || state == GuardState.Returning
                ? new Color(0.65f, 0.8f, 0.88f) : new Color(1f, 0.7f, 0.2f);
            Body.color = color;
            Label.color = color;
            Label.text = "安保 S1 · " + status;
            Vision.startColor = Vision.endColor = new Color(color.r, color.g, color.b, 0.4f);
            if (state == GuardState.Chasing) Guard.Session.Notify("安保正在追捕 · 利用墙体脱离视线，避免近身捕获");
        }

        private void LateUpdate()
        {
            if (!Guard.Session.Pause.IsRunning) return;
            Vector3 origin = transform.position;
            float center = Mathf.Atan2(Guard.Facing.y, Guard.Facing.x);
            Vision.positionCount = 18;
            Vision.SetPosition(0, origin);
            for (int i = 0; i <= 15; i++)
            {
                float angle = center + (-0.5f + i / 15f) * Guard.Settings.ViewAngle * Mathf.Deg2Rad;
                Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                int count = Physics2D.Raycast(origin, direction, filter, hits, Guard.Settings.ViewDistance);
                float distance = count > 0 ? hits[0].distance : Guard.Settings.ViewDistance;
                Vision.SetPosition(i + 1, origin + (Vector3)(direction * distance));
            }
            Vision.SetPosition(17, origin);
        }
    }
}
