using UnityEngine;

namespace PostureCheck
{
    /// <summary>
    /// Floor geometry in the front camera's device coordinates (x = screen right, y = screen up,
    /// z = out of the screen towards the room; see <see cref="TurnTracker"/>), using a pinhole camera
    /// with the field of view from config.json. Frame pixels are in the upright, unmirrored camera image.
    /// </summary>
    public static class FloorMath
    {
        /// <summary>Focal length in pixels of the upright front camera image.</summary>
        public static float FocalPx(Texture frame) =>
            frame.height * 0.5f / Mathf.Tan(AppConfig.Current.camera.frontVerticalFovDeg * 0.5f * Mathf.Deg2Rad);

        /// <summary>Direction (z = 1) of the ray from the camera through a frame pixel.</summary>
        public static Vector3 Ray(Vector2 framePx, Texture frame, float f) =>
            new(-(framePx.x - frame.width * 0.5f) / f, (framePx.y - frame.height * 0.5f) / f, 1f);

        /// <summary>Frame pixel where a device-space point is seen (point must be in front: z &gt; 0).</summary>
        public static Vector2 Project(Vector3 p, Texture frame, float f) =>
            new(frame.width * 0.5f - f * p.x / p.z, frame.height * 0.5f + f * p.y / p.z);

        /// <summary>
        /// Hits a ray with the floor <paramref name="height"/> below the camera (floor normal <paramref name="up"/>).
        /// False when the ray does not point down towards the floor.
        /// </summary>
        public static bool HitFloor(Vector3 dir, Vector3 up, float height, out Vector3 point)
        {
            point = default;
            float denom = Vector3.Dot(dir, up);
            if (denom > -1e-4f) return false;
            point = dir * (-height / denom);
            return true;
        }

        /// <summary>
        /// "Up" in device coordinates from the gravity sensor (or accelerometer); screen up when the phone has neither.
        /// </summary>
        public static Vector3 GravityUp()
        {
            Vector3 g;
            if (UnityEngine.InputSystem.GravitySensor.current is { enabled: true } gs) g = gs.gravity.ReadValue();
            else if (UnityEngine.InputSystem.Accelerometer.current is { enabled: true } acc) g = acc.acceleration.ReadValue();
            else return Vector3.up;
            return g.sqrMagnitude > 1e-4f ? -g.normalized : Vector3.up;
        }
    }
}
