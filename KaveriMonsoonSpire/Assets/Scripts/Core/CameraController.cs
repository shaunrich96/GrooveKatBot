using UnityEngine;

namespace Kaveri.Core
{
    /// <summary>
    /// Pixel-perfect camera that follows the player with optional deadzone.
    /// Set the Camera's orthographic size based on your reference resolution.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraController : MonoBehaviour
    {
        [Header("Target")]
        public Transform target;

        [Header("Deadzone")]
        public Vector2 deadzone = new Vector2(2f, 1.5f);

        [Header("Smoothing")]
        public float smoothSpeed = 8f;

        [Header("Bounds")]
        public Vector2 minBounds;
        public Vector2 maxBounds;
        public bool useBounds = false;

        private Camera cam;
        private Vector3 velocity = Vector3.zero;
        private float halfHeight;
        private float halfWidth;

        private void Awake()
        {
            cam = GetComponent<Camera>();
        }

        private void LateUpdate()
        {
            if (target == null) return;

            UpdateCameraSize();

            Vector3 desiredPosition = transform.position;
            float deltaX = target.position.x - transform.position.x;
            float deltaY = target.position.y - transform.position.y;

            if (Mathf.Abs(deltaX) > deadzone.x)
                desiredPosition.x = target.position.x - (deltaX > 0 ? deadzone.x : -deadzone.x);

            if (Mathf.Abs(deltaY) > deadzone.y)
                desiredPosition.y = target.position.y - (deltaY > 0 ? deadzone.y : -deadzone.y);

            desiredPosition.z = transform.position.z;

            if (useBounds)
            {
                desiredPosition.x = Mathf.Clamp(desiredPosition.x, minBounds.x + halfWidth, maxBounds.x - halfWidth);
                desiredPosition.y = Mathf.Clamp(desiredPosition.y, minBounds.y + halfHeight, maxBounds.y - halfHeight);
            }

            transform.position = Vector3.SmoothDamp(transform.position, desiredPosition, ref velocity, smoothSpeed);
        }

        private void UpdateCameraSize()
        {
            // Maintain pixel-perfect orthographic size based on reference height (180px at 16 PPU)
            const float referenceHeight = 180f;
            const float pixelsPerUnit = 16f;
            float targetOrthoSize = referenceHeight / pixelsPerUnit / 2f;
            cam.orthographicSize = targetOrthoSize;

            halfHeight = cam.orthographicSize;
            halfWidth = halfHeight * cam.aspect;
        }

        public void SetBounds(Vector2 min, Vector2 max)
        {
            minBounds = min;
            maxBounds = max;
            useBounds = true;
        }
    }
}
