using UnityEngine;

namespace CinderConcern.Phase1
{
    /// <summary>
    /// Line of sight and whisker avoidance. Movement stays acceleration plus turn rate.
    /// </summary>
    public static class EnemySenses
    {
        static readonly RaycastHit[] Hits = new RaycastHit[32];
        static readonly Collider[] Overlaps = new Collider[32];

        /// <summary>
        /// Walls and cover live on the default raycast layers. A <see cref="CoverVolume"/> is solid
        /// geometry on that mask, so the sight ray hits it before the player. The player body is
        /// Ignore Raycast (layer 2), so that bit has to be added or the player can never be the first hit.
        /// </summary>
        public static int SightMask => Physics.DefaultRaycastLayers | (1 << 2);

        public struct AvoidSteer
        {
            public bool Steering;
            public Vector3 Direction;
            public float SpeedScale;
            public int Side;
        }

        public static Vector3 PlayerAimPoint(Transform player)
        {
            if (player == null)
                return Vector3.zero;

            Transform torso = player.Find("Torso");
            if (torso != null)
                return torso.position;
            return player.position + Vector3.up * CombatTuning.EnemyAimHeight;
        }

        public static bool IsPlayerBody(Transform player, Collider col)
        {
            if (player == null || col == null)
                return false;
            Transform hit = col.transform;
            return hit == player || hit.IsChildOf(player);
        }

        public static bool TryLineOfSight(Vector3 eye, Vector3 aim, Transform player, out RaycastHit hit)
        {
            hit = default;
            Vector3 to = aim - eye;
            float span = to.magnitude;
            if (player == null || span < 0.05f)
                return false;
            if (!Physics.Raycast(eye, to / span, out hit, span, SightMask, QueryTriggerInteraction.Ignore))
                return false;
            return IsPlayerBody(player, hit.collider);
        }

        /// <summary>
        /// Sight used by an enemy. The ray starts outside the body. A start that would lie inside
        /// cover or a wall is refused, so the cast never begins inside a collider.
        /// </summary>
        public static bool HasLineOfSight(
            CharacterController body,
            Vector3 aim,
            Transform player,
            out RaycastHit hit,
            out Vector3 origin)
        {
            hit = default;
            if (!TrySightOrigin(body, aim, out origin))
                return false;
            return TryLineOfSight(origin, aim, player, out hit);
        }

        public static bool TrySightOrigin(CharacterController body, Vector3 aim, out Vector3 origin)
        {
            origin = Vector3.zero;
            if (body == null)
                return false;

            origin = SightOrigin(body, aim);
            if (InsideOwnBody(body, origin) || IsInsideAnyCollider(origin))
                return false;
            return true;
        }

        public static Vector3 SightOrigin(CharacterController body, Vector3 aim)
        {
            Vector3 center = body.transform.TransformPoint(body.center);
            Vector3 to = aim - center;
            if (to.sqrMagnitude < 0.0001f)
                to = body.transform.forward;
            Vector3 dir = to.normalized;
            float reach = body.radius + body.skinWidth + 0.05f;
            Vector3 origin = center + dir * reach;
            for (int i = 0; i < 6 && InsideOwnBody(body, origin); i++)
                origin += dir * 0.05f;
            return origin;
        }

        public static bool InsideOwnBody(CharacterController body, Vector3 point)
        {
            if (body == null)
                return false;

            Vector3 center = body.transform.TransformPoint(body.center);
            float radius = body.radius + body.skinWidth;
            float half = Mathf.Max(body.height * 0.5f - body.radius, 0f);
            Vector3 up = body.transform.up;
            Vector3 a = center - up * half;
            Vector3 b = center + up * half;
            Vector3 ab = b - a;
            float denom = ab.sqrMagnitude;
            float t = denom < 0.000001f ? 0f : Mathf.Clamp01(Vector3.Dot(point - a, ab) / denom);
            Vector3 closest = a + ab * t;
            return (point - closest).sqrMagnitude <= radius * radius + 0.000001f;
        }

        public static bool IsInsideCollider(Collider col, Vector3 point)
        {
            if (col == null || !col.enabled || col.isTrigger)
                return false;

            CharacterController body = col as CharacterController;
            if (body != null)
                return InsideOwnBody(body, point);

            Vector3 closest = col.ClosestPoint(point);
            return (closest - point).sqrMagnitude <= 0.0000001f;
        }

        public static bool IsInsideAnyCollider(Vector3 point)
        {
            int count = Physics.OverlapSphereNonAlloc(
                point,
                0.03f,
                Overlaps,
                ~0,
                QueryTriggerInteraction.Ignore);
            bool inside = false;
            for (int i = 0; i < count; i++)
            {
                if (!inside && IsInsideCollider(Overlaps[i], point))
                    inside = true;
                Overlaps[i] = null;
            }

            return inside;
        }

        public static EnemyState StateAfterSight(EnemyState chosen, bool lineOfSight)
        {
            if (!lineOfSight && chosen != EnemyState.Retreat)
                return EnemyState.Approach;
            return chosen;
        }

        /// <summary>
        /// Retreat and range still follow Choose. Broken sight does not consult the live angle.
        /// Clear sight holds Fire and Strafe between 10° and 18° so one frame cannot flip them.
        /// </summary>
        public static EnemyState ResolveState(
            EnemyState current,
            float hpFraction,
            float distance,
            float angle,
            bool lineOfSight)
        {
            if (hpFraction < CombatTuning.RetreatFraction)
                return EnemyState.Retreat;
            if (!lineOfSight || distance > CombatTuning.BandFar)
                return EnemyState.Approach;
            if (current == EnemyState.Strafe)
                return angle < CombatTuning.EnemyStrafeExit ? EnemyState.Fire : EnemyState.Strafe;
            if (current == EnemyState.Fire)
                return angle > CombatTuning.EnemyStrafeEnter ? EnemyState.Strafe : EnemyState.Fire;
            return angle > CombatTuning.EnemyStrafeEnter ? EnemyState.Strafe : EnemyState.Fire;
        }

        public static EnemyState CommitState(EnemyState current, EnemyState candidate, float hpFraction, ref float dwell)
        {
            bool retreat = candidate == EnemyState.Retreat && hpFraction < CombatTuning.RetreatFraction;
            if (candidate != current && (retreat || dwell <= 0f))
            {
                dwell = CombatTuning.EnemyStateDwell;
                return candidate;
            }

            return current;
        }

        public static EnemyState AdvanceState(
            EnemyState current,
            float hpFraction,
            float distance,
            float angle,
            bool lineOfSight,
            float dt,
            ref float dwell)
        {
            if (dt > 0f)
                dwell -= dt;
            EnemyState candidate = ResolveState(current, hpFraction, distance, angle, lineOfSight);
            return CommitState(current, candidate, hpFraction, ref dwell);
        }

        public static bool MayFire(EnemyState state, bool lineOfSight)
        {
            return state == EnemyState.Fire && lineOfSight;
        }

        /// <summary>
        /// Broken sight walks to the last place the player was seen. Retreat still uses the live position.
        /// </summary>
        public static Vector3 MoveAim(bool lineOfSight, EnemyState state, Vector3 live, Vector3 lastKnown)
        {
            if (!lineOfSight && state != EnemyState.Retreat)
                return lastKnown;
            return live;
        }

        /// <summary>
        /// Broken sight walks to the last known point and stops there. Without an arrival radius
        /// the leg oscillates: the instant the point is reached <see cref="MoveAim"/> hands back
        /// the live player, which on a stale waypoint is very nearly the opposite bearing, so the
        /// body reverses 180° at full thrust and then walks back out to the waypoint again.
        /// <paramref name="holding"/> latches the hold across the braking run so overshooting the
        /// arrival radius cannot re-arm the leg one frame later.
        /// </summary>
        public static bool AtLastKnown(
            bool lineOfSight,
            EnemyState state,
            Vector3 self,
            Vector3 lastKnown,
            bool holding)
        {
            if (lineOfSight || state == EnemyState.Retreat)
                return false;

            Vector3 flat = lastKnown - self;
            flat.y = 0f;
            float limit = holding
                ? CombatTuning.EnemySearchDepartRadius
                : CombatTuning.EnemySearchArriveRadius;
            return flat.sqrMagnitude <= limit * limit;
        }

        public static bool IsAvoidIgnored(Collider col, Transform self, Transform player)
        {
            if (col == null)
                return true;
            Transform hit = col.transform;
            if (self != null && (hit == self || hit.IsChildOf(self)))
                return true;
            if (player != null && (hit == player || hit.IsChildOf(player)))
                return true;
            return hit.GetComponentInParent<EnemyMechController>() != null;
        }

        /// <summary>
        /// Distance to the nearest wall or cover. The player and other enemies do not count.
        /// A clear probe returns <paramref name="probe"/>.
        /// </summary>
        public static float WallClearance(Vector3 origin, Vector3 dir, float probe, Transform self, Transform player)
        {
            if (probe <= 0f || dir.sqrMagnitude < 0.0001f)
                return 0f;

            int count = Physics.RaycastNonAlloc(
                origin,
                dir.normalized,
                Hits,
                probe,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            float best = probe;
            for (int i = 0; i < count; i++)
            {
                if (IsAvoidIgnored(Hits[i].collider, self, player))
                    continue;
                if (Hits[i].distance < best)
                    best = Hits[i].distance;
            }

            return best;
        }

        /// <summary>
        /// Same filter as <see cref="WallClearance"/>, but the cast has the body's radius
        /// so a thin gap that the capsule cannot enter still counts as a wall.
        /// </summary>
        public static float BodyClearance(
            Vector3 origin,
            Vector3 dir,
            float radius,
            float probe,
            Transform self,
            Transform player)
        {
            if (probe <= 0f || dir.sqrMagnitude < 0.0001f)
                return 0f;

            int count = Physics.SphereCastNonAlloc(
                origin,
                Mathf.Max(0.05f, radius),
                dir.normalized,
                Hits,
                probe,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            float best = probe;
            for (int i = 0; i < count; i++)
            {
                if (IsAvoidIgnored(Hits[i].collider, self, player))
                    continue;
                if (Hits[i].distance < best)
                    best = Hits[i].distance;
            }

            return best;
        }

        /// <summary>
        /// <paramref name="heldSide"/> is -1 for left, +1 for right, and 0 when none is remembered.
        /// A blocked whisker slides along the wall instead of nosing in at 35°.
        /// </summary>
        public static AvoidSteer Resolve(
            float travelYaw,
            float probe,
            float whiskerDegrees,
            float forward,
            float left,
            float right,
            int heldSide = 0)
        {
            var steer = new AvoidSteer
            {
                Steering = false,
                Direction = EnemyMotor.FlatForward(travelYaw),
                SpeedScale = 1f,
                Side = 0,
            };
            if (probe <= 0f || forward >= probe - 0.0001f)
                return steer;

            steer.Steering = true;
            steer.Side = PickSide(left, right, heldSide);
            float chosen = steer.Side < 0 ? left : right;
            bool slideAlong = chosen < probe - 0.0001f;
            float offset = slideAlong ? 90f : whiskerDegrees;
            steer.Direction = EnemyMotor.FlatForward(travelYaw + steer.Side * offset);
            if (slideAlong)
                steer.SpeedScale = CombatTuning.EnemyAvoidSlideScale;
            else
                steer.SpeedScale = Mathf.Clamp(forward / probe, 0.15f, 0.65f);
            return steer;
        }

        public static int PickSide(float left, float right, int heldSide)
        {
            float margin = CombatTuning.EnemyAvoidSideMargin;
            if (left > right + margin)
                return -1;
            if (right > left + margin)
                return 1;
            if (heldSide < 0)
                return -1;
            if (heldSide > 0)
                return 1;
            return left >= right ? -1 : 1;
        }
    }
}
