using UnityEngine;
using UnityEngine.UI;

namespace AccessMaze
{
    [DisallowMultipleComponent, DefaultExecutionOrder(200)]
    public sealed class InteractionPromptPresenter : MonoBehaviour
    {
        private PlayerInteractor interactor;
        private InteractionPromptSettings settings;
        private Camera viewCamera;
        private RectTransform canvasRect;
        private RectTransform panel;
        private RectTransform keyFace;
        private Image keyFill;
        private Text actionText;
        private RectTransform progressTrack;
        private RectTransform progressFill;
        private float animationTime;
        private bool subscribed;
        private static readonly float[] PressFrames = { 0f, 0.5f, 1f, 0.5f };

        public RectTransform View => panel;
        public bool IsVisible => panel != null && panel.gameObject.activeSelf;

        public void Configure(PlayerInteractor source, InteractionPromptSettings configuration, Font font, Camera camera)
        {
            Unsubscribe();
            interactor = source;
            settings = configuration;
            viewCamera = camera;
            canvasRect = (RectTransform)transform;
            if (panel == null) Build(font);
            if (isActiveAndEnabled) Subscribe();
            Refresh();
        }

        private void OnEnable()
        {
            Subscribe();
            Refresh();
        }

        private void Subscribe()
        {
            if (subscribed || interactor == null) return;
            interactor.InteractionChanged += Refresh;
            subscribed = true;
        }

        private void Unsubscribe()
        {
            if (subscribed && interactor != null) interactor.InteractionChanged -= Refresh;
            subscribed = false;
        }

        private void Refresh()
        {
            if (panel == null) return;
            bool visible = interactor != null && interactor.isActiveAndEnabled
                && interactor.IsPromptVisible && interactor.CurrentTarget != null;
            if (visible)
            {
                if (!IsVisible) animationTime = 0f;
                actionText.text = interactor.CurrentTarget.ActionText;
            }
            panel.gameObject.SetActive(visible);
            RefreshProgress();
        }

        private void RefreshProgress()
        {
            InteractableTarget target = interactor != null ? interactor.CurrentTarget : null;
            bool show = IsVisible && target != null && target.Mode == InteractionMode.Hold;
            progressTrack.gameObject.SetActive(show);
            if (!show) return;
            // 直接映射目标进度，避免独立计时造成读条与完成时机不一致。
            float progress = Mathf.Clamp01(target.Progress01);
            progressFill.anchorMax = new Vector2(progress, 1f);
            progressFill.gameObject.SetActive(progress > 0f);
        }

        private void LateUpdate()
        {
            if (!IsVisible || viewCamera == null || settings == null) return;
            Vector3 screen = viewCamera.WorldToScreenPoint(interactor.transform.position + settings.WorldOffset);
            if (screen.z <= 0f) { panel.gameObject.SetActive(false); return; }
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out Vector2 point);
            point += settings.ScreenOffset;
            Rect bounds = canvasRect.rect;
            Vector2 size = panel.rect.size;
            float padding = Mathf.Max(0f, settings.EdgePadding);
            float minX = bounds.xMin + padding;
            float maxX = bounds.xMax - padding - size.x;
            float minY = bounds.yMin + padding + size.y * 0.5f;
            float maxY = bounds.yMax - padding - size.y * 0.5f;
            point.x = minX <= maxX ? Mathf.Clamp(point.x, minX, maxX) : bounds.center.x - size.x * 0.5f;
            point.y = minY <= maxY ? Mathf.Clamp(point.y, minY, maxY) : bounds.center.y;
            panel.localPosition = new Vector3(point.x, point.y, 0f);

            animationTime += Time.deltaTime;
            float depth = interactor.IsHeld ? 1f : PressFrames[(int)(animationTime * Mathf.Max(0.1f, settings.FramesPerSecond)) % 4];
            keyFace.anchoredPosition = new Vector2(8f, -depth * settings.PressDepth);
            keyFill.color = interactor.IsHeld ? Color.Lerp(settings.KeyBackground, settings.Accent, 0.45f) : settings.KeyBackground;
            RefreshProgress();
        }

        private void Build(Font font)
        {
            panel = Rect("近身交互提示", transform, new Vector2(Mathf.Max(120f, settings.Size.x), Mathf.Max(44f, settings.Size.y)));
            panel.pivot = new Vector2(0f, 0.5f);
            panel.gameObject.AddComponent<Image>().color = settings.Background;
            panel.GetComponent<Image>().raycastTarget = false;
            float keySize = Mathf.Min(Mathf.Max(20f, settings.KeySize), panel.sizeDelta.y - 12f);
            keyFace = Rect("E键帽", panel, new Vector2(keySize, keySize));
            keyFace.anchorMin = keyFace.anchorMax = new Vector2(0f, 0.5f);
            keyFace.pivot = new Vector2(0f, 0.5f);
            keyFace.anchoredPosition = new Vector2(8f, 0f);
            Image border = keyFace.gameObject.AddComponent<Image>();
            border.color = settings.Accent;
            border.raycastTarget = false;
            RectTransform face = Rect("键面", keyFace, new Vector2(keySize - 2f, keySize - 2f));
            keyFill = face.gameObject.AddComponent<Image>();
            keyFill.color = settings.KeyBackground;
            keyFill.raycastTarget = false;
            Label("E", keyFace, font, Mathf.Max(1, settings.FontSize + 3), settings.Accent);
            RectTransform caption = Rect("动作说明", panel, new Vector2(panel.sizeDelta.x - keySize - 28f, panel.sizeDelta.y));
            caption.anchorMin = caption.anchorMax = new Vector2(0f, 0.5f);
            caption.pivot = new Vector2(0f, 0.5f);
            caption.anchoredPosition = new Vector2(keySize + 20f, 0f);
            actionText = Label("", caption, font, Mathf.Max(1, settings.FontSize), settings.TextColor);
            actionText.alignment = TextAnchor.MiddleLeft;
            progressTrack = Rect("长按进度条", panel,
                new Vector2(caption.sizeDelta.x, Mathf.Clamp(settings.ProgressBarHeight, 1f, 8f)));
            progressTrack.anchorMin = progressTrack.anchorMax = new Vector2(0f, 0f);
            progressTrack.pivot = Vector2.zero;
            progressTrack.anchoredPosition = new Vector2(keySize + 20f, 5f);
            Image track = progressTrack.gameObject.AddComponent<Image>();
            track.color = settings.ProgressBackground;
            track.raycastTarget = false;
            progressFill = Rect("进度填充", progressTrack, Vector2.zero);
            progressFill.anchorMin = Vector2.zero;
            progressFill.anchorMax = new Vector2(0f, 1f);
            progressFill.offsetMin = progressFill.offsetMax = Vector2.zero;
            Image fill = progressFill.gameObject.AddComponent<Image>();
            fill.color = settings.Accent;
            fill.raycastTarget = false;
            progressTrack.gameObject.SetActive(false);
            panel.gameObject.SetActive(false);
        }

        private static RectTransform Rect(string title, Transform parent, Vector2 size)
        {
            var rect = (RectTransform)new GameObject(title, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            return rect;
        }

        private static Text Label(string value, RectTransform parent, Font font, int size, Color color)
        {
            RectTransform rect = Rect("文字", parent, parent.sizeDelta);
            Text text = rect.gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.color = color;
            text.text = value;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            text.supportRichText = false;
            return text;
        }

        private void OnDisable()
        {
            Unsubscribe();
            if (panel != null) panel.gameObject.SetActive(false);
        }
    }
}
