using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MemeHunter.Net;
using MemeHunter.UI;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;

namespace MemeHunter.Game
{
    /// <summary>
    /// The meme library from the server (GET /memes): id, name, rarity and a PNG per meme. The list is cached in
    /// PlayerPrefs and the pictures on disk (persistentDataPath/memes), so the game works offline after the first
    /// start. Until it is downloaded, MemeCatalog uses the memes bundled in Resources/Memes.
    /// </summary>
    public static class MemeLibrary
    {
        const string JsonKey = "MemeLibraryJson";
        const string VersionKey = "MemeLibraryVersion";

        static MemeData[] items = Array.Empty<MemeData>();
        static bool loadedCache;
        static bool refreshing;

        public static event Action Changed;

        public static bool HasItems
        {
            get
            {
                LoadCache();
                return items.Length > 0;
            }
        }

        public static MemeData[] Items
        {
            get
            {
                LoadCache();
                return items;
            }
        }

        static string Folder => Path.Combine(Application.persistentDataPath, "memes");

        const float RefreshEverySeconds = 600f;
        static bool loopStarted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static async void Start()
        {
            if (loopStarted) return;
            loopStarted = true;
            Application.focusChanged += focus => { if (focus) Refresh(); };      // back in the app: check for news
            while (Application.isPlaying)
            {
                Refresh();
                await Awaitable.WaitForSecondsAsync(RefreshEverySeconds);        // the library follows the server
            }
        }

        /// <summary>Downloads the list and any missing pictures (once per app start; quiet on errors).</summary>
        public static async void Refresh()
        {
            if (refreshing) return;
            refreshing = true;
            try
            {
                var token = await Api.GetMemes();
                var entries = Parse(token, out var version);
                if (entries.Count == 0)
                {
                    Debug.LogWarning("MemeLibrary: /memes had no memes. Answer: " + Shorten(token));
                    return;
                }

                var oldVersion = PlayerPrefs.GetString(VersionKey, string.Empty);
                var versionChanged = !string.IsNullOrEmpty(version) && version != oldVersion;
                Directory.CreateDirectory(Folder);
                foreach (var entry in entries)
                    await Download(entry, versionChanged);

                PlayerPrefs.SetString(JsonKey, new JArray(entries.Select(e => e.ToJson())).ToString(Newtonsoft.Json.Formatting.None));
                PlayerPrefs.SetString(VersionKey, version ?? string.Empty);
                PlayerPrefs.Save();
                Build(entries);
            }
            catch (ApiException e)
            {
                Debug.LogWarning("MemeLibrary: " + e.Message);                    // offline: the cached library stays
            }
            catch (Exception e)
            {
                Debug.LogWarning("MemeLibrary failed: " + e);
            }
            finally
            {
                refreshing = false;
            }
        }

        // ---------- Parsing ----------

        sealed class Entry
        {
            public string Id, Name, Rarity, Url, Description;
            public int Price;

            public JObject ToJson() => new JObject
            {
                ["id"] = Id, ["name"] = Name, ["rarity"] = Rarity, ["url"] = Url, ["description"] = Description, ["price"] = Price
            };
        }

        static List<Entry> Parse(JToken token, out string version)
        {
            version = null;
            var list = new List<Entry>();
            JArray array = token as JArray;
            if (token is JObject obj)
            {
                version = Text(obj, "library_version", "version");
                array = (obj["memes"] ?? obj["items"] ?? obj["data"] ?? obj["library"]) as JArray;
            }
            if (array == null) return list;

            foreach (var item in array.OfType<JObject>())
            {
                var id = Text(item, "meme_id", "id");
                if (string.IsNullOrEmpty(id)) continue;
                var url = Text(item, "meme_image_url", "image_url", "image");
                if (string.IsNullOrEmpty(url)) url = "/memes/" + id + "/image";
                if (url.StartsWith("/")) url = ApiConfig.BaseUrl + url;
                int.TryParse(Text(item, "price", "coin_value", "value", "reward"), out var price);
                list.Add(new Entry
                {
                    Id = id,
                    Name = Text(item, "meme_name", "name", "title") ?? id,
                    Rarity = Text(item, "rarity", "meme_rarity") ?? "common",
                    Url = url,
                    Description = Text(item, "description") ?? string.Empty,
                    Price = price
                });
            }
            return list;
        }

        static string Text(JObject obj, params string[] names)
        {
            foreach (var name in names)
            {
                var value = obj[name];
                if (value != null && value.Type != JTokenType.Null) return value.ToString();
            }
            return null;
        }

        static string Shorten(JToken token)
        {
            var text = token != null ? token.ToString(Newtonsoft.Json.Formatting.None) : "null";
            return text.Length > 300 ? text.Substring(0, 300) + "..." : text;
        }

        // ---------- Cache and pictures ----------

        static void LoadCache()
        {
            if (loadedCache) return;
            loadedCache = true;
            try
            {
                var json = PlayerPrefs.GetString(JsonKey, string.Empty);
                if (string.IsNullOrEmpty(json)) return;
                var entries = JArray.Parse(json).OfType<JObject>().Select(o => new Entry
                {
                    Id = Text(o, "id"), Name = Text(o, "name"), Rarity = Text(o, "rarity"), Url = Text(o, "url"),
                    Description = Text(o, "description") ?? string.Empty,
                    Price = int.TryParse(Text(o, "price"), out var p) ? p : 0
                }).Where(e => !string.IsNullOrEmpty(e.Id)).ToList();
                Build(entries, notify: false);
            }
            catch (Exception e)
            {
                Debug.LogWarning("MemeLibrary cache is unreadable: " + e.Message);
            }
        }

        static string PathFor(string id) => Path.Combine(Folder, Uri.EscapeDataString(id) + ".png");

        static bool IsPicture(byte[] bytes)
        {
            var probe = new Texture2D(2, 2);
            var ok = probe.LoadImage(bytes);
            UnityEngine.Object.Destroy(probe);
            return ok;
        }

        static async Awaitable Download(Entry entry, bool overwrite)
        {
            var path = PathFor(entry.Id);
            if (!overwrite && File.Exists(path) && IsPicture(File.ReadAllBytes(path))) return;     // a bad old file is fetched again
            using var req = UnityWebRequest.Get(entry.Url);
            req.timeout = 30;
            await req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success)
            {
                Debug.LogWarning($"MemeLibrary: picture of {entry.Id} failed: {req.error}");
                return;
            }
            var bytes = req.downloadHandler.data;
            var probe = new Texture2D(2, 2);
            var ok = probe.LoadImage(bytes);                                     // PNG / JPG only (not WebP)
            UnityEngine.Object.Destroy(probe);
            if (!ok)
            {
                Debug.LogWarning($"MemeLibrary: picture of {entry.Id} is not a PNG/JPG, skipped");
                return;
            }
            File.WriteAllBytes(path, bytes);
        }

        static void Build(List<Entry> entries, bool notify = true)
        {
            var built = new List<MemeData>();
            foreach (var entry in entries)
            {
                Sprite sprite = null;
                var path = PathFor(entry.Id);
                if (File.Exists(path))
                {
                    var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (texture.LoadImage(File.ReadAllBytes(path)))
                    {
                        texture.wrapMode = TextureWrapMode.Clamp;
                        sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f);
                    }
                    else UnityEngine.Object.Destroy(texture);
                }
                if (sprite == null) continue;                                    // no picture: never an empty cube
                built.Add(MemeData.CreateRuntime(entry.Id, entry.Name, Rarity.Parse(entry.Rarity), entry.Price, entry.Description, sprite));
            }
            items = built.OrderBy(m => m.Rarity).ThenBy(m => m.DisplayName).ToArray();
            if (notify) Changed?.Invoke();
        }
    }
}
