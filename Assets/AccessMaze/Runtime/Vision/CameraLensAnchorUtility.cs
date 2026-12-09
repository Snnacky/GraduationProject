using System;
using UnityEngine;

namespace AccessMaze
{
    /// <summary>
    /// 统一维护各类监控精灵的蓝色透镜中心局部坐标映射与旧默认错位锚点校准规则。
    /// 所有坐标均来自素材切片像素实测，仅用于光束与轮廓线的视觉发射原点，不改变地面物理检测原点。
    /// </summary>
    public static class CameraLensAnchorUtility
    {
        // 2.5D 等距监控（256x256 切片，pivot 位于 (0.5, 0.25)，PPU = 256）实测蓝色透镜中心比例。
        private const float IsoSoutheastRatioX = 0.630215f;
        private const float IsoSoutheastRatioY = 0.514241f;
        private const float IsoSouthwestRatioX = 0.371094f;
        private const float IsoSouthwestRatioY = 0.513106f;

        // 隔离关 2D 监控（camera_states.png 共享画布 257x500，pivot 位于 (0.5, 0.5)）实测蓝色透镜中心比例。
        private const float IsolationCameraRatioX = 0.5425f;
        private const float IsolationCameraRatioY = 0.1217f;

        /// <summary>东南向 2.5D 监控实测蓝色透镜默认局部坐标。</summary>
        public static readonly Vector3 DefaultSoutheastLocalOffset = new Vector3(0.130215f, 0.264241f, 0f);
        /// <summary>西南向 2.5D 监控实测蓝色透镜默认局部坐标。</summary>
        public static readonly Vector3 DefaultSouthwestLocalOffset = new Vector3(-0.128906f, 0.263106f, 0f);

        // 历史版本使用过的默认局部坐标（用于刷新时自动纠正停留在旧默认值或反方向默认值的锚点，同时保留人工微调）。
        private static readonly Vector3 LegacySoutheastLocalOffset = new Vector3(0.1328125f, 0.265625f, 0f);
        private static readonly Vector3 LegacySouthwestLocalOffset = new Vector3(-0.1328125f, 0.265625f, 0f);
        private const float AutoAlignTolerance = 0.004f;

        /// <summary>
        /// 依据精灵与水平翻转状态计算透镜中心相对精灵节点自身的局部坐标。
        /// </summary>
        public static Vector3 ComputeLensLocalPosition(Sprite sprite, bool flipX = false)
        {
            if (sprite == null)
            {
                Vector3 fallback = DefaultSoutheastLocalOffset;
                if (flipX) fallback.x = -fallback.x;
                return fallback;
            }

            Vector3 local;
            string spriteName = sprite.name ?? string.Empty;
            if (spriteName.StartsWith("iso_camera_", StringComparison.OrdinalIgnoreCase))
            {
                bool isSouthwest = spriteName.IndexOf("_sw_", StringComparison.OrdinalIgnoreCase) >= 0;
                float xRatio = isSouthwest ? IsoSouthwestRatioX : IsoSoutheastRatioX;
                float yRatio = isSouthwest ? IsoSouthwestRatioY : IsoSoutheastRatioY;
                local = SliceRatioToLocal(sprite, xRatio, yRatio);
            }
            else if (spriteName.StartsWith("Camera_", StringComparison.OrdinalIgnoreCase))
            {
                local = SliceRatioToLocal(sprite, IsolationCameraRatioX, IsolationCameraRatioY);
            }
            else
            {
                Bounds bounds = sprite.bounds;
                local = new Vector3(bounds.center.x, bounds.min.y + bounds.size.y * 0.22f, 0f);
                if (local.sqrMagnitude < 0.01f)
                    local = DefaultSoutheastLocalOffset;
            }

            if (flipX) local.x = -local.x;
            return local;
        }

        /// <summary>
        /// 计算监控视觉精灵的蓝色透镜中心在监控宿主节点局部坐标系下的位置。
        /// </summary>
        public static Vector3 ComputeLensLocalPosition(SpriteRenderer visualRenderer, Transform ownerTransform)
        {
            if (visualRenderer == null)
                return DefaultSoutheastLocalOffset;

            Vector3 localOnVisual = ComputeLensLocalPosition(visualRenderer.sprite, visualRenderer.flipX);
            if (ownerTransform == null || visualRenderer.transform == ownerTransform)
                return localOnVisual;

            return ownerTransform.InverseTransformPoint(visualRenderer.transform.TransformPoint(localOnVisual));
        }

        /// <summary>
        /// 判断已有透镜锚点是否仍停留在内置默认或历史错位坐标上：
        /// 若是则允许刷新自动校准到当前精灵蓝点；若是开发者手工微调的其他位置则予以保留。
        /// </summary>
        public static bool ShouldAutoAlignExistingAnchor(
            Vector3 existingLocalPosition,
            SpriteRenderer visualRenderer,
            Transform ownerTransform)
        {
            if (existingLocalPosition.sqrMagnitude <= AutoAlignTolerance * AutoAlignTolerance)
                return true;

            Vector3 target = ComputeLensLocalPosition(visualRenderer, ownerTransform);
            if (IsClose(existingLocalPosition, target))
                return true;

            if (IsClose(existingLocalPosition, DefaultSoutheastLocalOffset)
                || IsClose(existingLocalPosition, DefaultSouthwestLocalOffset)
                || IsClose(existingLocalPosition, LegacySoutheastLocalOffset)
                || IsClose(existingLocalPosition, LegacySouthwestLocalOffset))
            {
                return true;
            }

            if (visualRenderer != null && visualRenderer.sprite != null)
            {
                Vector3 oppositeFlip = ComputeLensLocalPosition(visualRenderer.sprite, !visualRenderer.flipX);
                Vector3 oppositeInOwner = (ownerTransform == null || visualRenderer.transform == ownerTransform)
                    ? oppositeFlip
                    : ownerTransform.InverseTransformPoint(visualRenderer.transform.TransformPoint(oppositeFlip));
                if (IsClose(existingLocalPosition, oppositeInOwner))
                    return true;
            }

            return false;
        }

        private static Vector3 SliceRatioToLocal(Sprite sprite, float xRatio, float yRatio)
        {
            float ppu = Mathf.Max(1f, sprite.pixelsPerUnit);
            return new Vector3(
                (sprite.rect.width * xRatio - sprite.pivot.x) / ppu,
                (sprite.rect.height * yRatio - sprite.pivot.y) / ppu,
                0f);
        }

        private static bool IsClose(Vector3 a, Vector3 b)
        {
            return Vector3.Distance(a, b) <= AutoAlignTolerance;
        }
    }
}
