using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace IsometricPrototype.Login
{
    public sealed class LoginPointerHoverNotifier : MonoBehaviour, IPointerEnterHandler
    {
        public int MenuIndex;
        public Action<int> OnHovered;

        public void OnPointerEnter(PointerEventData eventData)
        {
            OnHovered?.Invoke(MenuIndex);
        }
    }
}
