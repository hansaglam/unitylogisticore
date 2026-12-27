using LogistiCore.Map;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>Finds or makes a full-screen overlay on a screen's root canvas (the account cards, the notification question, the headquarters).</summary>
    internal static class AccountOverlay
    {
        /// <summary>Finds <typeparamref name="T"/> named <paramref name="name"/> on the root canvas above <paramref name="anchor"/>, or creates it inactive.</summary>
        internal static T FindOrCreate<T>(Transform anchor, string name) where T : Component
        {
            if (anchor == null)
                return null;
            var canvas = anchor.GetComponentInParent<Canvas>();
            var root = canvas != null ? canvas.rootCanvas.transform : anchor.root;
            var existing = root.Find(name);
            if (existing != null && existing.TryGetComponent<T>(out var found))
                return found;

            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(root, false);
            item.SetActive(false);
            return item.AddComponent<T>();
        }
    }
}
