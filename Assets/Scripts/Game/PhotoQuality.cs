using UnityEngine;

namespace MemeHunter.Game
{
    /// <summary>
    /// Cheap check that an automatically taken photo is usable: not too dark, not blown out, not blurred.
    /// The photo is shrunk to a tiny picture first, so the check takes a few milliseconds.
    /// </summary>
    public static class PhotoQuality
    {
        const int SampleWidth = 96;
        const float MinBrightness = 40f;       // 0..255, average of the picture
        const float MaxBrightness = 225f;
        const float MinSharpness = 12f;        // variance of the Laplacian: a blurred or empty picture is far below this

        public static bool IsGood(Texture2D photo)
        {
            Measure(photo, out var brightness, out var sharpness);
            return brightness >= MinBrightness && brightness <= MaxBrightness && sharpness >= MinSharpness;
        }

        static void Measure(Texture2D photo, out float brightness, out float sharpness)
        {
            var w = SampleWidth;
            var h = Mathf.Max(8, Mathf.RoundToInt(SampleWidth * (float)photo.height / photo.width));

            var target = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            Graphics.Blit(photo, target);
            RenderTexture.active = target;
            var small = new Texture2D(w, h, TextureFormat.RGBA32, false);
            small.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            var pixels = small.GetPixels32();
            Object.Destroy(small);

            var gray = new float[w * h];
            double sum = 0;
            for (var i = 0; i < gray.Length; i++)
            {
                gray[i] = 0.299f * pixels[i].r + 0.587f * pixels[i].g + 0.114f * pixels[i].b;
                sum += gray[i];
            }
            brightness = (float)(sum / gray.Length);

            double lapSum = 0, lapSquares = 0;
            var count = 0;
            for (var y = 1; y < h - 1; y++)
            for (var x = 1; x < w - 1; x++)
            {
                var i = y * w + x;
                var laplacian = 4f * gray[i] - gray[i - 1] - gray[i + 1] - gray[i - w] - gray[i + w];
                lapSum += laplacian;
                lapSquares += laplacian * laplacian;
                count++;
            }
            var mean = lapSum / count;
            sharpness = (float)(lapSquares / count - mean * mean);
        }
    }
}
