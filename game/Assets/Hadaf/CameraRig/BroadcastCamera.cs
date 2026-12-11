using UnityEngine;

namespace Hadaf.CameraRig
{
    /// First-pass broadcast camera: fixed height on the near touch line, pans along the
    /// pitch to follow a target (the interpolated ball). Reads presentation state only.
    [RequireComponent(typeof(Camera))]
    public sealed class BroadcastCamera : MonoBehaviour
    {
        public Transform Target;
        public float Height = 24f, Distance = 62f, FieldOfView = 32f, Follow = 2.5f, MaxPan = 30f;
        float _x;

        void Awake()
        {
            var cam = GetComponent<Camera>();
            cam.fieldOfView = FieldOfView; cam.farClipPlane = 600f; cam.nearClipPlane = 0.3f;
        }

        void LateUpdate()
        {
            float tx = Target ? Mathf.Clamp(Target.position.x, -MaxPan, MaxPan) : 0f;
            _x = Mathf.Lerp(_x, tx, 1f - Mathf.Exp(-Follow * Time.deltaTime));
            transform.position = new Vector3(_x, Height, -Distance);
            transform.LookAt(new Vector3(_x * 1.05f, 0f, 0f));
        }
    }
}
