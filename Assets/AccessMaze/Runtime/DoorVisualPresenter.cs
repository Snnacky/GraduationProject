using UnityEngine;

namespace AccessMaze
{
    [DefaultExecutionOrder(50), DisallowMultipleComponent]
    public sealed class DoorVisualPresenter : MonoBehaviour
    {
        public DoorDevice Door;
        public IsolationArtSet Art;
        public SpriteRenderer Panel;
        public SpriteRenderer NorthFrame;
        public SpriteRenderer SouthFrame;
        public SpriteRenderer PlayerVisual;
        public Transform PlayerFeet;

        private int appliedFrame = -1;

        private void OnEnable()
        {
            if (Application.isPlaying && Door != null) Door.StateChanged += Refresh;
        }

        private void Start() => Refresh();

        private void OnDisable()
        {
            if (Door != null) Door.StateChanged -= Refresh;
        }

        private void LateUpdate()
        {
            if (Door == null || Door.Mechanism == null) return;
            if (Door.Mechanism.State == DoorState.Opening || Door.Mechanism.State == DoorState.Closing)
                Refresh();
            else RefreshDepth();
        }

        public void Refresh()
        {
            if (Door == null || Art == null || Panel == null || NorthFrame == null || SouthFrame == null
                || Art.DoorPanelFrames.Length != 4 || Art.DoorNorthFrames.Length != 4 || Art.DoorSouthFrames.Length != 4) return;
            int frame = 0;
            if (Door.Mechanism != null)
            {
                float fraction = Door.Mechanism.OpenFraction;
                frame = Door.LockRemaining > 0f ? 3 : fraction >= 0.75f ? 2 : fraction > 0.25f ? 1 : 0;
            }
            if (frame != appliedFrame || Panel.sprite != Art.DoorPanelFrames[frame]
                || NorthFrame.sprite != Art.DoorNorthFrames[frame] || SouthFrame.sprite != Art.DoorSouthFrames[frame])
            {
                appliedFrame = frame;
                Panel.sprite = Art.DoorPanelFrames[frame];
                NorthFrame.sprite = Art.DoorNorthFrames[frame];
                SouthFrame.sprite = Art.DoorSouthFrames[frame];
            }
            Panel.enabled = frame != 2;
            Panel.color = NorthFrame.color = SouthFrame.color = Color.white;
            RefreshDepth();
        }

        public void RefreshDepth()
        {
            if (PlayerFeet == null || PlayerVisual == null) return;
            SortPart(NorthFrame);
            SortPart(SouthFrame);
            SortPart(Panel);
        }

        private void SortPart(SpriteRenderer part)
        {
            if (part == null || part.sprite == null) return;
            int order = PlayerVisual.sortingOrder + (PlayerFeet.position.y >= part.bounds.min.y ? 1 : -1);
            if (part.sortingLayerID != PlayerVisual.sortingLayerID) part.sortingLayerID = PlayerVisual.sortingLayerID;
            if (part.sortingOrder != order) part.sortingOrder = order;
        }
    }
}
