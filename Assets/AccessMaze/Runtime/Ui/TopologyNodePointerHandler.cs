using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace AccessMaze
{
    public sealed class TopologyNodePointerHandler : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public int NodeIndex;
        public event Action<int> Entered;
        public event Action<int> Exited;

        public void OnPointerEnter(PointerEventData eventData) => Entered?.Invoke(NodeIndex);
        public void OnPointerExit(PointerEventData eventData) => Exited?.Invoke(NodeIndex);
    }
}
