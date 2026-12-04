using UnityEngine;

namespace MemeHunter.Game
{
    /// <summary>
    /// Puts the meme into the camera view when the player is close enough to catch it.
    /// The meme is a cube with its picture on every face, floating in front of the player.
    /// Show(rarity) / Hide() / SetPhotoMode(bool). Creates everything from code: no scene or prefab edits.
    /// </summary>
    public static class MemeSpawner
    {
        static MemeSpawnerView view;

        /// <summary>Places a meme of this rarity in front of the player. Does nothing if one is already there.</summary>
        public static void Show(string rarity, string cardId = null) => Ensure().Show(rarity, cardId);

        /// <summary>Removes the meme (hunt cancelled, caught, or the player walked away).</summary>
        public static void Hide()
        {
            if (view != null) view.Hide();
        }

        /// <summary>true while the photo is taken: the meme must NOT be in the picture that goes to doskaz.</summary>
        public static void SetPhotoMode(bool on)
        {
            if (view != null) view.SetPhotoMode(on);
        }

        /// <summary>World position of the meme's centre while it is placed (for the HUD arrow and target frame).</summary>
        public static bool TryGetCenter(out Vector3 center)
        {
            center = default;
            return view != null && view.TryGetCenter(out center);
        }

        static MemeSpawnerView Ensure()
        {
            if (view == null)
                view = new GameObject("MemeSpawner").AddComponent<MemeSpawnerView>();
            return view;
        }
    }

    /// <summary>
    /// Where the meme pictures come from.
    /// For now: PNG files inside Assets/Resources/MemeBillboards/&lt;rarity&gt;/ (common, uncommon, rare, legendary).
    /// Later the backend can send an image address with every card: replace PickFor with a download.
    /// </summary>
    public static class MemeImages
    {
        const string Folder = "MemeBillboards";

        /// <summary>
        /// The picture for this card: the card's own meme art (MemeCatalog), else a random picture for this rarity
        /// from Resources/MemeBillboards. null if there is none (a coloured panel is shown instead).
        /// </summary>
        public static Texture2D PickFor(string rarity, string cardId = null)
        {
            var meme = cardId != null ? MemeCatalog.ForCard(cardId, rarity) : null;
            if (meme != null && meme.Artwork != null)
                return meme.Artwork.texture;

            var key = string.IsNullOrWhiteSpace(rarity) ? "common" : rarity.Trim().ToLowerInvariant();
            var pool = Resources.LoadAll<Texture2D>(Folder + "/" + key);
            if (pool.Length == 0)
                pool = Resources.LoadAll<Texture2D>(Folder);
            return pool.Length == 0 ? null : pool[Random.Range(0, pool.Length)];
        }
    }

    public sealed class MemeSpawnerView : MonoBehaviour
    {
        const float CubeSizeM = 0.6f;               // the cube is this wide, tall and deep
        const float DistanceM = 3f;                 // placed this far in front of the player (horizontally)
        const float BelowEyesM = 0.3f;              // and this far below the phone: about chest height, no floor needed

        GameObject cube;
        Material material;
        Texture2D placeholderTexture;
        bool wanted;            // a meme is shown
        bool photoMode;

        public void Show(string rarity, string cardId)
        {
            if (wanted) return;

            var cam = Camera.main != null ? Camera.main : FindFirstObjectByType<Camera>();
            if (cam == null) return;

            wanted = true;
            cube = BuildCube(rarity, cardId, SpotInFrontOf(cam.transform));
            cube.SetActive(!photoMode);
        }

        public void Hide()
        {
            wanted = false;
            if (cube != null) Destroy(cube);
            cube = null;
            if (material != null) Destroy(material);
            material = null;
            if (placeholderTexture != null) Destroy(placeholderTexture);
            placeholderTexture = null;
        }

        public bool TryGetCenter(out Vector3 center)
        {
            center = default;
            if (cube == null) return false;
            center = cube.transform.position;
            return true;
        }

        public void SetPhotoMode(bool on)
        {
            photoMode = on;
            if (cube != null) cube.SetActive(!on);
        }

        // ---------- Where to put it ----------

        /// <summary>
        /// A point DistanceM in front of the camera (flat), a bit below the phone. It does not depend on the floor, so a
        /// wrong floor height cannot put the meme into the ground or up in the sky. The point is fixed in the world.
        /// </summary>
        static Vector3 SpotInFrontOf(Transform cam)
        {
            var forward = cam.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.01f)                       // looking straight down or up: use the top edge of the phone
                forward = Vector3.ProjectOnPlane(cam.up, Vector3.up);
            if (forward.sqrMagnitude < 0.01f)
                forward = Vector3.forward;
            forward.Normalize();
            return cam.position + forward * DistanceM + Vector3.down * BelowEyesM;
        }

        // ---------- What to show ----------

        /// <summary>
        /// A real solid cube (Unity's built-in cube mesh, so every face is opaque and hides the ones behind it).
        /// The meme picture is on every face, cropped to a square from the centre.
        /// </summary>
        GameObject BuildCube(string rarity, string cardId, Vector3 spot)
        {
            var root = GameObject.CreatePrimitive(PrimitiveType.Cube);
            root.name = "MemeCube";
            var collider = root.GetComponent<Collider>();
            if (collider != null) Destroy(collider);                // nothing should bump into it
            root.transform.position = spot;

            var renderer = root.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            // The flat Unlit material lives in Resources, so the build always contains its shader variants
            // (Shader.Find gave a pink cube on the phone). If it is missing, the primitive's own material is used.
            var template = Resources.Load<Material>("MemeCube/MemeCube");
            material = new Material(template != null ? template : renderer.sharedMaterial);

            var texture = MemeImages.PickFor(rarity, cardId);
            var scale = Vector2.one;
            var offset = Vector2.zero;
            if (texture != null)
            {
                // Crop to a square from the centre so the picture is not stretched.
                if (texture.width > texture.height)
                {
                    scale.x = (float)texture.height / texture.width;
                    offset.x = (1f - scale.x) * 0.5f;
                }
                else if (texture.height > texture.width)
                {
                    scale.y = (float)texture.width / texture.height;
                    offset.y = (1f - scale.y) * 0.5f;
                }
            }
            else
            {
                // No pictures yet: a plain colour by rarity.
                placeholderTexture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                placeholderTexture.SetPixel(0, 0, PlaceholderColor(rarity));
                placeholderTexture.Apply();
                texture = placeholderTexture;
            }

            texture.wrapMode = TextureWrapMode.Clamp;
            material.mainTexture = texture;
            material.mainTextureScale = scale;
            material.mainTextureOffset = offset;
            material.color = Color.white;
            renderer.sharedMaterial = material;

            root.AddComponent<MemeCubeView>().Init(spot, CubeSizeM);
            return root;
        }

        static Color PlaceholderColor(string rarity)
        {
            switch ((rarity ?? "").Trim().ToLowerInvariant())
            {
                // Same palette as the UI (MemeHunter.UI.Rarity).
                case "uncommon":  return new Color32(128, 239, 141, 255);
                case "rare":      return new Color32(102, 44, 248, 255);
                case "epic":      return new Color32(168, 85, 247, 255);
                case "legendary": return new Color32(255, 196, 37, 255);
                default:          return new Color32(194, 194, 194, 255);
            }
        }
    }

    /// <summary>
    /// Pop-in animation, a slow spin and a gentle float. The cube stays at its world point (it does not follow the player),
    /// so walking towards it really gets you closer.
    /// </summary>
    public sealed class MemeCubeView : MonoBehaviour
    {
        const float PopSeconds = 0.35f;
        const float SpinDegreesPerSecond = 35f;
        const float TiltDegrees = 15f;              // leaning forward a little shows the top face too
        const float FloatMeters = 0.05f;
        const float FloatSpeed = 1.6f;

        Vector3 anchor;
        float size = 1f;
        float age;

        public void Init(Vector3 worldPoint, float cubeSize)
        {
            anchor = worldPoint;
            size = cubeSize;
            age = 0f;
            transform.localScale = Vector3.zero;
        }

        void Update()
        {
            age += Time.deltaTime;

            var pop = Mathf.Clamp01(age / PopSeconds);
            transform.localScale = Vector3.one * size * (pop < 1f ? EaseOutBack(pop) : 1f);
            transform.position = anchor + Vector3.up * (Mathf.Sin(age * FloatSpeed) * FloatMeters);
            transform.rotation = Quaternion.Euler(TiltDegrees, age * SpinDegreesPerSecond, 0f);
        }

        static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
        }
    }
}
