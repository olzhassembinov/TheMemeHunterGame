using System.Collections.Generic;
using UnityEngine;

namespace MemeHunter.UI.Kit
{
    /// <summary>
    /// Line icons from Resources/Icons (white PNGs, tinted by the Image colour): map, cards, camera, trophy, user,
    /// plus, minus, close, check, back, locate, layers, flame, snow, bolt, coin, arrow.
    /// Sprites are created at runtime, so the PNGs need no special import settings.
    /// </summary>
    public static class Icons
    {
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        public static Sprite Get(string name)
        {
            if (cache.TryGetValue(name, out var cached) && cached != null) return cached;
            var texture = Resources.Load<Texture2D>("Icons/" + name);
            if (texture == null)
            {
                Debug.LogWarning("Icon missing: Resources/Icons/" + name);
                return null;
            }
            texture.filterMode = FilterMode.Bilinear;
            var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f);
            cache[name] = sprite;
            return sprite;
        }
    }
}
