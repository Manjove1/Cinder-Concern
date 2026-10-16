using UnityEngine;

namespace CinderConcern.Phase0
{
    /// <summary>
    /// Displays the aim yaw/pitch owned by <see cref="MechController"/>.
    /// Look input never comes from the body, and nothing here recenters the aim.
    /// The camera sits off the aim line, then is angled back onto it so the centre
    /// of screen stays on the shooting line rather than merely parallel to it.
    /// </summary>
    public sealed class AimCameraRig : MonoBehaviour
    {
        [SerializeField] float armLength = 6f;
        [SerializeField] float lagSpeed = 10f;
        [SerializeField] float shoulderOffset = 0.6f;
        [Tooltip("Metres the camera is raised above the shoulder offset. Positive pulls it up.")]
        [SerializeField] float riseOffset = 0.4f;
        [SerializeField] float pivotHeight = 1.8f;
        [Tooltip("Metres ahead of the pivot where the centre of screen crosses the aim line exactly.")]
        [SerializeField] float aimConvergeDistance = 30f;
        [SerializeField] float collisionRadius = 0.25f;
        [SerializeField] float minArm = 0.75f;
        [SerializeField] float baseFov = 60f;
        [SerializeField] float fovKick = 6f;

        Transform focus;
        float kickUntil;
        float kickStarted;

        public void SetFocus(Transform mech)
        {
            focus = mech;
        }

        public void KickFov()
        {
            kickStarted = Time.time;
            kickUntil = Time.time + 0.18f;
        }

        void LateUpdate()
        {
            if (focus == null)
                return;

            var mech = focus.GetComponent<MechController>();
            if (mech == null)
                return;

            Quaternion look = Quaternion.Euler(-mech.AimPitch, mech.AimYaw, 0f);
            Vector3 pivot = focus.position + Vector3.up * pivotHeight;
            Vector3 offset = look * new Vector3(shoulderOffset, riseOffset, -armLength);
            Vector3 desired = pivot + ResolveCollision(pivot, offset);

            float blend = 1f - Mathf.Exp(-lagSpeed * Time.deltaTime);
            transform.position = Vector3.Lerp(transform.position, desired, blend);

            // The shoulder and rise offsets lift the camera off the aim line. Aim at a point
            // further down that line so screen centre sits on it, converge instead of parallel.
            Vector3 convergePoint = pivot + (look * Vector3.forward) * aimConvergeDistance;
            Vector3 toAim = convergePoint - transform.position;
            Quaternion aimed = toAim.sqrMagnitude > 1e-4f
                ? Quaternion.LookRotation(toAim, Vector3.up)
                : look;
            transform.rotation = Quaternion.Slerp(transform.rotation, aimed, blend);

            var camera = GetComponent<Camera>();
            if (camera != null)
            {
                float kick = 0f;
                if (Time.time < kickUntil)
                {
                    float u = Mathf.Clamp01((Time.time - kickStarted) / 0.18f);
                    kick = Mathf.Sin(u * Mathf.PI) * fovKick;
                }
                camera.fieldOfView = baseFov + kick;
            }
        }

        Vector3 ResolveCollision(Vector3 pivot, Vector3 offset)
        {
            float distance = offset.magnitude;
            if (distance <= minArm)
                return offset;

            Vector3 direction = offset / distance;
            if (Physics.SphereCast(pivot, collisionRadius, direction, out RaycastHit hit, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                float shortened = Mathf.Max(minArm, hit.distance - 0.05f);
                return direction * shortened;
            }

            return offset;
        }
    }
}
