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
        float kickAmount;
        Vector3 solvedPosition;
        float shakeAmp;
        bool hasSolved;
        bool forceSnap;

        public void AddShake(float amplitude)
        {
            if (amplitude > shakeAmp)
                shakeAmp = amplitude;
        }

        public void SetFocus(Transform mech)
        {
            focus = mech;
        }

        public void KickFov()
        {
            KickFov(1f);
        }

        public void KickFov(float scale)
        {
            float used = scale > 0f ? scale : 1f;
            kickAmount = fovKick * used;
            kickStarted = Time.time;
            kickUntil = Time.time + 0.18f;
        }

        /// <summary>Node transitions snap the lagged arm. Play does not recenter onto the body.</summary>
        public void Snap()
        {
            forceSnap = true;
            shakeAmp = 0f;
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
            Vector3 desired = pivot + look * new Vector3(shoulderOffset, riseOffset, -armLength);

            float blend = 1f - Mathf.Exp(-lagSpeed * Time.deltaTime);
            if (forceSnap)
            {
                blend = 1f;
                forceSnap = false;
            }
            // Lag from the solved pose. A hit shake must not feed back into the arm.
            Vector3 from = hasSolved ? solvedPosition : transform.position;
            Vector3 lagged = Vector3.Lerp(from, desired, blend);
            // Collision is resolved against the lagged position, not the desired arm.
            Vector3 solved = ShortenLaggedArm(pivot, lagged);
            solvedPosition = solved;
            hasSolved = true;
            transform.position = solved;

            // The shoulder and rise offsets lift the camera off the aim line. Aim at a point
            // further down that line so screen centre sits on it, converge instead of parallel.
            Vector3 convergePoint = pivot + (look * Vector3.forward) * aimConvergeDistance;
            Vector3 toAim = convergePoint - transform.position;
            Quaternion aimed = toAim.sqrMagnitude > 1e-4f
                ? Quaternion.LookRotation(toAim, Vector3.up)
                : look;
            transform.rotation = Quaternion.Slerp(transform.rotation, aimed, blend);
            transform.position = solved + ShakeOffset();

            var camera = GetComponent<Camera>();
            if (camera != null)
            {
                float kick = 0f;
                if (Time.time < kickUntil)
                {
                    float u = Mathf.Clamp01((Time.time - kickStarted) / 0.18f);
                    kick = Mathf.Sin(u * Mathf.PI) * kickAmount;
                }
                camera.fieldOfView = baseFov + kick;
            }
        }

        Vector3 ShortenLaggedArm(Vector3 pivot, Vector3 lagged)
        {
            Vector3 arm = lagged - pivot;
            float distance = arm.magnitude;
            if (distance <= minArm)
                return lagged;

            // The cast ends at the lagged camera. Geometry past that, including the full desired arm, is ignored.
            Vector3 direction = arm / distance;
            if (!Physics.SphereCast(pivot, collisionRadius, direction, out RaycastHit hit, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return lagged;

            float cleared = Mathf.Max(minArm, hit.distance - 0.05f);
            if (cleared >= distance)
                return lagged;

            return pivot + direction * cleared;
        }

        Vector3 ShakeOffset()
        {
            if (shakeAmp <= 0.0001f)
                return Vector3.zero;

            float t = Time.time * 47f;
            Vector3 offset = transform.right * Mathf.Sin(t) + transform.up * (Mathf.Cos(t * 1.3f) * 0.7f);
            offset *= shakeAmp;
            shakeAmp = Mathf.Max(0f, shakeAmp - Time.deltaTime * 0.7f);
            return offset;
        }
    }
}
