using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LogistiCore.Map
{
    /// <summary>
    /// A region menu row's tap. It takes the click only: drags and the mouse wheel go on to the menu's
    /// <see cref="UnityEngine.UI.ScrollRect"/>, so the list scrolls from a row too. (An <c>EventTrigger</c> here
    /// took every pointer event, the drag and the wheel included, and the list could not be scrolled from its rows.)
    /// A click that ends a drag is not a tap.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapRegionRowTap : MonoBehaviour, IPointerClickHandler
    {
        Action<int> _tap;

        /// <summary>The region index (<see cref="MapContent.RegionViews"/>) this row stands for.</summary>
        public int Slot { get; private set; } = -1;

        internal void Bind(int slot, Action<int> tap)
        {
            Slot = slot;
            _tap = tap;
        }

        public void OnPointerClick(PointerEventData data)
        {
            if (data == null || data.button != PointerEventData.InputButton.Left || data.dragging)
                return;
            _tap?.Invoke(Slot);
        }
    }
}
