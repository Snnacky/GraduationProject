using System.Collections.Generic;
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

        private readonly VisionConeSolver solver = new VisionConeSolver();
        private readonly List<VisionRaySample> samples = new List<VisionRaySample>(192);

        private void OnEnable() => Guard.StateChanged += Refresh;
        private void OnDisable() { if (Guard != null) Guard.StateChanged -= Refresh; }

        private void Start()
        {
            Font font = ProjectTypography.LoadPrimaryFont();
            Label.font = font;
            Label.GetComponent<MeshRenderer>().sharedMaterial = font.material;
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
            Vision.startColor = Vision.endColor = new Color(color.r, color.g, color.b, 0.45f);
            if (state == GuardState.Chasing) Guard.Session.Notify("安保正在追捕 · 利用墙体脱离视线，避免近身捕获");
        }

        private void LateUpdate()
        {
            if (Guard == null || Guard.Settings == null || Vision == null) return;
            if (Guard.Session != null && Guard.Session.Pause != null && !Guard.Session.Pause.IsRunning) return;

            VisionQueryConfig query = Guard.BuildQueryConfig();
            solver.Solve(in query, Guard.SelfColliders, samples);

            int count = samples.Count;
            if (count < 2)
            {
                Vision.positionCount = 0;
                return;
            }

            Vector3 origin = new Vector3(query.Origin.x, query.Origin.y, 0f);
            bool fullCircle = query.ViewAngle >= 359.99f;
            Vision.positionCount = fullCircle ? count + 1 : count + 2;
            int writeIndex = 0;
            if (!fullCircle) Vision.SetPosition(writeIndex++, origin);
            for (int i = 0; i < count; i++)
            {
                Vector2 offset = samples[i].WorldOffset;
                Vision.SetPosition(writeIndex++, new Vector3(origin.x + offset.x, origin.y + offset.y, 0f));
            }
            Vision.SetPosition(writeIndex, fullCircle ? Vision.GetPosition(0) : origin);
        }
    }
}
