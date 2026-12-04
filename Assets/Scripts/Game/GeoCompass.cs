using System;
using UnityEngine;

namespace MemeHunter.Game
{
    /// <summary>
    /// Which way the phone points (degrees clockwise from north) and the bearing to a place.
    /// The heading follows the AR camera every frame (smooth, no lag). The phone's compass only calibrates the
    /// difference between the AR world and real north, slowly, so a noisy sensor cannot make the arrow jump.
    /// Fallbacks: the raw compass, then the walking direction from GPS, then north-up (heading 0).
    /// </summary>
    public static class GeoCompass
    {
        const float CalibrationGain = 0.04f;        // how fast the offset follows the compass (per sample)
        const float MaxPitchForSample = 0.85f;      // skip samples when the camera looks almost straight up or down

        static bool started;
        static bool compassBroken;
        static bool warned;
        static double lastLat, lastLng;
        static bool hasLast;
        static float movementHeading = float.NaN;

        // Offset between the AR world and north, kept as a unit vector so that 359 and 1 average correctly.
        static bool calibrated;
        static Vector2 offsetVector;
        static int lastSampleFrame = -1;
        static float lastCompassStamp = -1f;

        /// <summary>True when the heading comes from a real sensor or from walking, false for the north-up fallback.</summary>
        public static bool HasHeading { get; private set; }

        public static float Heading
        {
            get
            {
                Start();
                TrackMovement();
                SampleCompass();

                var cam = Camera.main;
                if (calibrated && cam != null && CameraYaw(cam, out var yaw))
                {
                    HasHeading = true;
                    return Mathf.Repeat(yaw + CurrentOffset(), 360f);
                }

                if (TryReadCompass(out var raw))
                {
                    HasHeading = true;
                    return raw;
                }

                HasHeading = !float.IsNaN(movementHeading);
                return HasHeading ? movementHeading : 0f;
            }
        }

        static float CurrentOffset() => Mathf.Atan2(offsetVector.y, offsetVector.x) * Mathf.Rad2Deg;

        /// <summary>Direction the camera looks in the AR world (degrees, clockwise from the world's +Z). false if it looks straight up/down.</summary>
        static bool CameraYaw(Camera cam, out float yaw)
        {
            var f = cam.transform.forward;
            yaw = 0f;
            if (Mathf.Abs(f.y) > MaxPitchForSample) return false;
            yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            return true;
        }

        /// <summary>Once per frame: nudges the AR-to-north offset towards (compass - camera yaw).</summary>
        static void SampleCompass()
        {
            if (lastSampleFrame == Time.frameCount) return;
            lastSampleFrame = Time.frameCount;

            var cam = Camera.main;
            if (cam == null || !CameraYaw(cam, out var yaw)) return;
            if (!TryReadCompass(out var compass, requireNewSample: true)) return;

            var diff = (compass - yaw) * Mathf.Deg2Rad;
            var sample = new Vector2(Mathf.Cos(diff), Mathf.Sin(diff));
            if (!calibrated) { offsetVector = sample; calibrated = true; return; }
            offsetVector = Vector2.Lerp(offsetVector, sample, CalibrationGain);
            if (offsetVector.sqrMagnitude < 1e-6f) offsetVector = sample;
            offsetVector.Normalize();
        }

        static bool TryReadCompass(out float heading, bool requireNewSample = false)
        {
            heading = 0f;
            if (compassBroken) return false;
            try
            {
                if (!Input.compass.enabled || Input.compass.timestamp <= 0) return false;
                if (requireNewSample)
                {
                    var stamp = (float)Input.compass.timestamp;
                    if (Mathf.Approximately(stamp, lastCompassStamp)) return false;
                    lastCompassStamp = stamp;
                }
                heading = Input.compass.trueHeading > 0f ? Input.compass.trueHeading : Input.compass.magneticHeading;
                return true;
            }
            catch (InvalidOperationException)
            {
                MarkBroken();
                return false;
            }
        }

        static void Start()
        {
            if (started) return;
            started = true;
            try { Input.compass.enabled = true; }
            catch (InvalidOperationException) { MarkBroken(); }
        }

        static void MarkBroken()
        {
            compassBroken = true;
            if (warned) return;
            warned = true;
            Debug.LogWarning("GeoCompass: Input.compass is unavailable (Player > Active Input Handling is 'Input System Package' only). " +
                             "The arrow falls back to the walking direction. Set it to 'Both' to use the compass.");
        }

        /// <summary>Walking direction: bearing between GPS fixes at least 8 m apart.</summary>
        static void TrackMovement()
        {
            if (!Geo.TryGetFix(out var fix)) return;
            if (!hasLast) { lastLat = fix.Lat; lastLng = fix.Lng; hasLast = true; return; }
            if (Geo.DistanceMeters(lastLat, lastLng, fix.Lat, fix.Lng) < 8.0) return;
            movementHeading = Bearing(lastLat, lastLng, fix.Lat, fix.Lng);
            lastLat = fix.Lat;
            lastLng = fix.Lng;
        }

        /// <summary>Initial great-circle bearing from point 1 to point 2, degrees clockwise from north (0..360).</summary>
        public static float Bearing(double lat1, double lng1, double lat2, double lng2)
        {
            var p1 = lat1 * Math.PI / 180.0;
            var p2 = lat2 * Math.PI / 180.0;
            var dl = (lng2 - lng1) * Math.PI / 180.0;
            var y = Math.Sin(dl) * Math.Cos(p2);
            var x = Math.Cos(p1) * Math.Sin(p2) - Math.Sin(p1) * Math.Cos(p2) * Math.Cos(dl);
            var deg = Math.Atan2(y, x) * 180.0 / Math.PI;
            return (float)((deg + 360.0) % 360.0);
        }
    }
}
