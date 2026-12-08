using LogistiCore.UI;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// The map scene requests landscape while it is active.
    /// This does not change PlayerSettings.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapOrientation : MonoBehaviour
    {
        void OnEnable()
        {
            if (!Application.isPlaying)
                return;

            ScreenLayouts.Apply(ScreenLayoutMode.Landscape);
        }
    }
}
