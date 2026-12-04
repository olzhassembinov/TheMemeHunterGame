using System.Collections.Generic;
using System.IO;
using MemeHunter.Dev;
using MemeHunter.Net;
using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace MemeHunter.Game
{
    public static class PhotoCapture
    {
        const int JpegQuality = 85;
        const int MaxJpegBytes = 9 * 1024 * 1024;   // the server accepts at most 10 MB per request

        /// <summary>
        /// The photo for the hunt.
        /// Phone: the live AR view is the viewfinder: all UI is hidden for one frame and the screen is captured.
        /// Editor: a file picker (the Editor has no camera).
        /// Set ApiConfig.UseNativeCamera = true to open the phone's camera app instead.
        /// Returns JPEG bytes, or null if nothing was captured.
        /// </summary>
        public static async Awaitable<byte[]> TakeAsync()
        {
#if UNITY_EDITOR
            return await TakeNativeAsync();
#else
            if (ApiConfig.UseNativeCamera)
                return await TakeNativeAsync();
            return await CaptureViewfinderAsync();
#endif
        }

        /// <summary>
        /// Photos 2 and 3 of a hunt, taken by the game itself: the same screenshot as the shutter, but it is only kept when
        /// the picture is bright enough and sharp (or when <paramref name="acceptAny"/> is set, so the hunt never gets stuck).
        /// Returns null when the picture was rejected. Not used in the Editor.
        /// </summary>
        public static async Awaitable<byte[]> TakeAutoAsync(bool acceptAny)
        {
#if UNITY_EDITOR
            await Awaitable.NextFrameAsync();
            return null;
#else
            var shot = await CaptureViewfinderTextureAsync();
            if (shot == null) return null;
            if (!acceptAny && !PhotoQuality.IsGood(shot))
            {
                Object.Destroy(shot);
                return null;
            }
            ShutterFlash.Play();
            return Encode(shot);
#endif
        }

        /// <summary>In-app shutter: screenshot of the camera view without any UI, a short flash, JPEG bytes.</summary>
        static async Awaitable<byte[]> CaptureViewfinderAsync()
        {
            var shot = await CaptureViewfinderTextureAsync();
            if (shot == null)
                return null;
            ShutterFlash.Play();
            return Encode(shot);
        }

        static byte[] Encode(Texture2D shot)
        {
            var jpeg = shot.EncodeToJPG(JpegQuality);
            if (jpeg.Length > MaxJpegBytes) jpeg = shot.EncodeToJPG(60);   // very large screen: compress harder
            Object.Destroy(shot);
            return jpeg;
        }

        /// <summary>
        /// Hides every Canvas, the DEV panels, the meme and the AR surface overlay for one frame and takes a screenshot of the
        /// camera image, then shows them again. The caller destroys the texture.
        /// </summary>
        static async Awaitable<Texture2D> CaptureViewfinderTextureAsync()
        {
            var hidden = new List<Canvas>();
            foreach (var canvas in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!canvas.enabled) continue;
                canvas.enabled = false;
                hidden.Add(canvas);
            }
            DevGui.Hidden = true;
            MemeSpawner.SetPhotoMode(true);          // the virtual meme must not be in the real photo
            // The dotted surface overlay AR draws on floors and walls must not be in the photo either.
            var planes = Object.FindFirstObjectByType<ARPlaneManager>();
            if (planes != null) planes.SetTrackablesActive(false);

            Texture2D shot = null;
            try
            {
                await Awaitable.NextFrameAsync();      // one frame is drawn without any UI
                await Awaitable.EndOfFrameAsync();     // wait until that frame is completely rendered
                shot = ScreenCapture.CaptureScreenshotAsTexture();
            }
            finally
            {
                foreach (var canvas in hidden)
                    if (canvas != null) canvas.enabled = true;
                DevGui.Hidden = false;
                MemeSpawner.SetPhotoMode(false);
                if (planes != null) planes.SetTrackablesActive(true);
            }
            return shot;
        }

        /// <summary>
        /// Opens the phone's camera app (Android/iOS) or a file picker (Unity Editor).
        /// Returns JPEG bytes, or null if the player cancelled or denied the camera permission.
        /// </summary>
        public static async Awaitable<byte[]> TakeNativeAsync()
        {
#if UNITY_EDITOR
            // The Editor has no camera: pick any .jpg from disk instead.
            await Awaitable.NextFrameAsync();
            var picked = UnityEditor.EditorUtility.OpenFilePanel("Pick a test photo (jpg)", "", "jpg");
            return string.IsNullOrEmpty(picked) ? null : File.ReadAllBytes(picked);
#else
            string path = null;
            var done = false;

            // NativeCamera asks for the camera permission itself, opens the camera app and calls us back
            // on the main thread. path is null when the player cancelled or denied the permission.
            // maxSize 1600: shrink to at most 1600 px so the upload is a few hundred KB, not several MB.
            NativeCamera.TakePicture(p => { path = p; done = true; }, 1600);

            while (!done)
                await Awaitable.NextFrameAsync();

            if (string.IsNullOrEmpty(path))
                return null;

            var bytes = File.ReadAllBytes(path);
            try { File.Delete(path); } catch { /* temp file, ignore */ }
            return bytes;
#endif
        }
    }
}
