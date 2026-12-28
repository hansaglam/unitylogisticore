using System.Collections.Generic;
using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// The painted pictures that stand alone in their file (28 Dec): the Shop tab's and the Founder badge. Each is loaded
    /// once; a picture that is not there yet is null and the screen shows its icon.
    /// </summary>
    public static class UiPictures
    {
        public const string ShopTab = "Company/ShopTab";
        public const string FounderBadge = "Company/FounderBadge";

        static readonly Dictionary<string, Sprite> Loaded = new Dictionary<string, Sprite>(2);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget()
        {
            Loaded.Clear();
        }

        /// <summary>The whole picture as a sprite; null when the game has no such file.</summary>
        public static Sprite Get(string path)
        {
            if (Loaded.TryGetValue(path, out var sprite) && (sprite != null || ReferenceEquals(sprite, null)))
                return sprite;
            var texture = Resources.Load<Texture2D>(path);
            sprite = null;
            if (texture != null)
            {
                sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                sprite.name = texture.name;
                sprite.hideFlags = HideFlags.DontSave;
            }

            Loaded[path] = sprite;
            return sprite;
        }
    }
}
