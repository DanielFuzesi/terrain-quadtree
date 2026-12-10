using UnityEngine;

namespace DanielFuzesi.Terrain.Quadtree.Samples
{
    /// <summary>Flies the camera slowly over the analytic terrain, keeping a fixed clearance above the hills ahead.</summary>
    public sealed class EndlessDemoFlyCamera : MonoBehaviour
    {
        [SerializeField] private AnalyticHeightSource heightSource;
        [Tooltip("Forward speed in metres per second.")]
        [SerializeField, Min(0f)] private float speed = 40f;
        [Tooltip("Compass heading the flight sways around, in degrees.")]
        [SerializeField] private float baseHeading = 30f;
        [Tooltip("How far the heading sways to each side, in degrees.")]
        [SerializeField, Min(0f)] private float swayDegrees = 25f;
        [Tooltip("Seconds for one full sway.")]
        [SerializeField, Min(1f)] private float swayPeriod = 90f;
        [Tooltip("Height above the highest ground under and ahead of the camera, in metres.")]
        [SerializeField, Min(0f)] private float clearance = 600f;
        [Tooltip("Smoothing time of the height changes, in seconds.")]
        [SerializeField, Min(0.01f)] private float heightSmoothing = 1.5f;
        [Tooltip("Downward pitch of the camera, in degrees.")]
        [SerializeField] private float pitchDegrees = 20f;

        private float elapsed;
        private float height;
        private bool hasHeight;

        private void Awake()
        {
            if (heightSource == null) heightSource = FindFirstObjectByType<AnalyticHeightSource>();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            elapsed += dt;
            float heading = baseHeading + swayDegrees * Mathf.Sin(elapsed * 2f * Mathf.PI / swayPeriod);
            Quaternion yaw = Quaternion.Euler(0f, heading, 0f);
            Vector3 forward = yaw * Vector3.forward;

            Vector3 position = transform.position + forward * (speed * dt);
            float target = GroundAhead(new Vector2(position.x, position.z), new Vector2(forward.x, forward.z)) + clearance;
            if (!hasHeight)
            {
                height = target;
                hasHeight = true;
            }
            else
            {
                height = Mathf.Lerp(height, target, 1f - Mathf.Exp(-dt / heightSmoothing));
            }
            position.y = height;

            transform.SetPositionAndRotation(position, yaw * Quaternion.Euler(pitchDegrees, 0f, 0f));
        }

        private float GroundAhead(Vector2 position, Vector2 forward)
        {
            if (heightSource == null) return 0f;
            float h = heightSource.SampleHeight(position);
            h = Mathf.Max(h, heightSource.SampleHeight(position + forward * 150f));
            h = Mathf.Max(h, heightSource.SampleHeight(position + forward * 300f));
            return Mathf.Max(h, heightSource.SampleHeight(position + forward * 450f));
        }
    }
}
