using UnityEngine;

namespace CinderConcern.Phase1
{
    public enum LockState
    {
        NoLock,
        Acquiring,
        Locked,
    }

    public static class LockMath
    {
        public static float Score(float angleDeg, float distance)
        {
            float normAngle = Mathf.Clamp01(angleDeg / CombatTuning.LockHalfAngle);
            float normDistance = Mathf.Clamp01(distance / CombatTuning.LockRange);
            return (1f - normAngle) * (1f - normDistance);
        }

        public static bool Inside(float angleDeg, float distance)
        {
            return angleDeg >= 0f
                && angleDeg <= CombatTuning.LockHalfAngle
                && distance >= 0f
                && distance <= CombatTuning.LockRange;
        }

        public static int HoldOrSwitch(int currentId, bool currentInside, int bestId)
        {
            if (currentId != 0 && currentInside)
                return currentId;
            return bestId;
        }
    }

    public struct LockTracker
    {
        public LockState State;
        public float Timer;
        public int TargetId;

        public void Step(float dt, int targetId, bool inside, float acquireSeconds = -1f)
        {
            if (!inside || targetId == 0)
            {
                State = LockState.NoLock;
                Timer = 0f;
                TargetId = 0;
                return;
            }

            if (TargetId != targetId)
            {
                TargetId = targetId;
                Timer = 0f;
            }

            if (dt > 0f)
                Timer += dt;

            float need = acquireSeconds > 0f ? acquireSeconds : CombatTuning.LockAcquireSeconds;
            State = Timer >= need ? LockState.Locked : LockState.Acquiring;
        }
    }

    /// <summary>
    /// Cone lock from the torso muzzle. The camera is not the aim axis.
    /// The current target stays selected until it leaves the cone or range.
    /// </summary>
    public sealed class TargetingComponent : MonoBehaviour
    {
        static readonly Collider[] Overlap = new Collider[32];

        Transform aim;
        Transform ownerRoot;
        LockTracker tracker;
        MechHealth current;

        public LockState State => tracker.State;
        public MechHealth CurrentLockTarget => current;
        public float AcquireScale = 1f;

        public void Initialize(Transform aimTransform, Transform owner)
        {
            aim = aimTransform;
            ownerRoot = owner;
        }

        void FixedUpdate()
        {
            MechHealth chosen = aim != null ? Pick(aim.position, aim.forward) : null;
            int id = chosen != null ? chosen.TargetId : 0;
            float acquire = CombatTuning.LockAcquireSeconds * (AcquireScale > 0.05f ? AcquireScale : 1f);
            tracker.Step(Time.fixedDeltaTime, id, chosen != null, acquire);
            current = tracker.TargetId == 0 ? null : chosen;
        }

        MechHealth Pick(Vector3 origin, Vector3 forward)
        {
            int count = Physics.OverlapSphereNonAlloc(
                origin,
                CombatTuning.LockRange,
                Overlap,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            MechHealth sticky = current;
            bool stickyInside = false;
            MechHealth best = null;
            float bestScore = -1f;

            for (int i = 0; i < count; i++)
            {
                Collider collider = Overlap[i];
                Overlap[i] = null;
                if (collider == null)
                    continue;

                MechHealth hp = collider.GetComponentInParent<MechHealth>();
                if (hp == null || !hp.Alive)
                    continue;
                if (ownerRoot != null && (hp.transform == ownerRoot || hp.transform.IsChildOf(ownerRoot)))
                    continue;

                Vector3 to = collider.bounds.center - origin;
                float distance = to.magnitude;
                if (distance < 0.001f)
                    continue;

                float angle = Vector3.Angle(forward, to);
                if (!LockMath.Inside(angle, distance))
                    continue;

                if (hp == sticky)
                    stickyInside = true;

                float score = LockMath.Score(angle, distance);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = hp;
                }
            }

            int stickyId = sticky != null ? sticky.TargetId : 0;
            int bestId = best != null ? best.TargetId : 0;
            int chosenId = LockMath.HoldOrSwitch(stickyId, stickyInside, bestId);
            if (chosenId == 0)
                return null;
            if (sticky != null && chosenId == stickyId)
                return sticky;
            return best;
        }
    }
}
