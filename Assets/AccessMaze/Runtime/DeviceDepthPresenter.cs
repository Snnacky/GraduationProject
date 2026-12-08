using UnityEngine;

namespace AccessMaze
{
    [ExecuteAlways, DefaultExecutionOrder(50), DisallowMultipleComponent]
    public sealed class DeviceDepthPresenter : MonoBehaviour
    {
        public SpriteRenderer Visual;
        public BoxCollider2D Footprint;
        public Transform PlayerFeet;
        public SpriteRenderer PlayerVisual;

        private void OnEnable() => RefreshDepth();

        private void LateUpdate() => RefreshDepth();

        public void RefreshDepth()
        {
            if (Visual == null || Footprint == null || PlayerFeet == null || PlayerVisual == null) return;
            // 以固定底座为地面锚点，贴图切换不会改变前后遮挡边界。
            float groundY = Footprint.transform.TransformPoint(Footprint.offset).y;
            int order = PlayerVisual.sortingOrder + (PlayerFeet.position.y >= groundY ? 1 : -1);
            if (Visual.sortingLayerID != PlayerVisual.sortingLayerID)
                Visual.sortingLayerID = PlayerVisual.sortingLayerID;
            if (Visual.sortingOrder != order) Visual.sortingOrder = order;
        }
    }
}
