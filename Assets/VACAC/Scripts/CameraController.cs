using UnityEngine;

namespace VACAC
{
    /// <summary>
    /// Orbit camera: WASD pan, Q/E rotate, middle-mouse drag orbit, scroll zoom,
    /// hold Shift to move faster. Uses unscaled time so it works while paused.
    /// </summary>
    public class CameraController : MonoBehaviour
    {
        public Vector3 pivot = Vector3.zero;
        public float distance = 16f;
        public float yaw = 35f;
        public float pitch = 40f;
        public float panSpeed = 8f;
        public float rotateSpeed = 90f;
        public float minDistance = 2f;
        public float maxDistance = 120f;

        Vector2 lastMouse;

        void Start()
        {
            lastMouse = InputBridge.MousePosition;
            Apply();
        }

        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            Quaternion yawRot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 fwd = yawRot * Vector3.forward;
            Vector3 right = yawRot * Vector3.right;

            Vector3 move = Vector3.zero;
            if (InputBridge.GetKey(KeyCode.W)) move += fwd;
            if (InputBridge.GetKey(KeyCode.S)) move -= fwd;
            if (InputBridge.GetKey(KeyCode.D)) move += right;
            if (InputBridge.GetKey(KeyCode.A)) move -= right;
            float boost = InputBridge.Shift ? 2.5f : 1f;
            pivot += move * panSpeed * boost * dt * Mathf.Max(0.5f, distance / 16f);

            if (InputBridge.GetKey(KeyCode.Q)) yaw += rotateSpeed * dt;
            if (InputBridge.GetKey(KeyCode.E)) yaw -= rotateSpeed * dt;

            Vector2 mp = InputBridge.MousePosition;
            Vector2 delta = mp - lastMouse;
            lastMouse = mp;
            if (InputBridge.MouseHeld(2))
            {
                yaw += delta.x * 0.25f;
                pitch = Mathf.Clamp(pitch - delta.y * 0.25f, 8f, 85f);
            }

            bool overUI = ConveyorUI.Instance != null && ConveyorUI.Instance.IsOverUI(mp);
            float scroll = InputBridge.Scroll;
            if (!overUI && Mathf.Abs(scroll) > 0.01f)
                distance = Mathf.Clamp(distance * Mathf.Pow(0.88f, scroll), minDistance, maxDistance);

            Apply();
        }

        void Apply()
        {
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            transform.SetPositionAndRotation(pivot - rot * Vector3.forward * distance, rot);
        }
    }
}
