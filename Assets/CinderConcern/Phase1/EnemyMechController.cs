using CinderConcern.Phase0;
using UnityEngine;

namespace CinderConcern.Phase1
{
    public sealed class EnemyMechController : MonoBehaviour
    {
        public EnemyState State { get; private set; }
        public EnemyArchetype Archetype { get; private set; }
        public MechHealth Health { get; private set; }

        MechHealth player;
        Transform muzzle;
        CharacterController body;
        Renderer[] skins;
        EnemyPose pose;
        EnemyTuning tuning;
        Vector3 lastKnown;
        int strafeSign = 1;
        float shotCooldown;
        float verticalVelocity;
        float stateDwell;
        float avoidMemory;
        int avoidSide;
        bool searchHold;
        float damageScale = 1f;
        float fireIntervalScale = 1f;
        float sensedDistanceScale = 1f;

        public void Initialize(MechHealth target, int side, Transform eye)
        {
            Initialize(target, side, eye, EnemyArchetype.Generic, 1f, 1f, 1f, 1f);
        }

        public void Initialize(
            MechHealth target,
            int side,
            Transform eye,
            EnemyArchetype archetype,
            float damage,
            float fireInterval,
            float speed,
            float sensedDistance)
        {
            player = target;
            strafeSign = side >= 0 ? 1 : -1;
            Archetype = archetype;
            damageScale = damage > 0f ? damage : 1f;
            fireIntervalScale = fireInterval > 0f ? fireInterval : 1f;
            sensedDistanceScale = sensedDistance > 0f ? sensedDistance : 1f;
            float pace = speed > 0f ? speed : 1f;
            tuning = EnemyTuning.Greybox;
            tuning.MaxSpeed *= pace;
            tuning.Acceleration *= pace;
            muzzle = eye;
            Health = GetComponent<MechHealth>();
            body = GetComponent<CharacterController>();
            skins = GetComponentsInChildren<Renderer>();
            pose.Position = transform.position;
            pose.Yaw = transform.eulerAngles.y;
            if (player != null)
                lastKnown = player.transform.position;
            if (Health != null)
                Health.OnMechDestroyed += OnDestroyed;
        }

        void OnDestroyed(MechHealth _)
        {
            enabled = false;
            if (body != null)
                body.enabled = false;
            Tint(new Color(0.12f, 0.12f, 0.12f));
        }

        void Update()
        {
            if (player == null || !player.Alive || Health == null || !Health.Alive || body == null)
                return;

            float dt = Time.deltaTime;
            Vector3 live = player.transform.position;
            Vector3 aim = EnemySenses.PlayerAimPoint(player.transform);
            Vector3 sightFrom = SightOrigin();
            bool los = EnemySenses.TryLineOfSight(sightFrom, aim, player.transform, out RaycastHit seen);
            if (los)
                lastKnown = live;

            Vector3 livePlanar = live - transform.position;
            livePlanar.y = 0f;
            float distance = livePlanar.magnitude;
            Vector3 liveToward = distance > 0.001f ? livePlanar / distance : EnemyMotor.FlatForward(pose.Yaw);
            float angle = Vector3.Angle(EnemyMotor.FlatForward(pose.Yaw), liveToward);
            float sensed = distance * sensedDistanceScale;
            State = EnemySenses.AdvanceState(State, Health.Fraction, sensed, angle, los, dt, ref stateDwell);

            searchHold = EnemySenses.AtLastKnown(los, State, transform.position, lastKnown, searchHold);

            Vector3 movePoint = EnemySenses.MoveAim(los, State, live, lastKnown);
            Vector3 movePlanar = movePoint - transform.position;
            movePlanar.y = 0f;
            Vector3 moveToward = !searchHold && movePlanar.sqrMagnitude > 0.0001f ? movePlanar.normalized : liveToward;
            // Arrived at the stale waypoint: hold and face the player's bearing. Thrusting at the
            // live player from here is a 180° reversal, and the avoidance whiskers have nothing to
            // avoid while standing still, so both are suppressed.
            Vector3 wish = searchHold ? Vector3.zero : EnemyBrain.Wish(State, moveToward, strafeSign, sensed);
            float faceYaw = EnemyMotor.YawToward(moveToward);
            float speedScale = 1f;
            if (!searchHold)
                ApplyAvoidance(ref wish, ref faceYaw, ref speedScale);

            Vector3 origin = transform.position;
            pose.Position = origin;
            EnemyMotor.Step(ref pose, tuning, dt, wish, faceYaw, speedScale);

            if (body.isGrounded && verticalVelocity < 0f)
                verticalVelocity = -2f;
            else
                verticalVelocity -= MechMotor.Gravity * dt;

            Vector3 delta = pose.Position - origin;
            delta.y = verticalVelocity * dt;
            CollisionFlags flags = body.Move(delta);
            pose.Position = transform.position;
            if ((flags & CollisionFlags.Sides) != 0 && dt > 0f)
            {
                Vector3 slid = transform.position - origin;
                slid.y = 0f;
                pose.PlanarVelocity = slid / dt;
            }

            transform.rotation = Quaternion.Euler(0f, pose.Yaw, 0f);
            Tint(ColorFor(State));

            shotCooldown -= dt;
            if (!EnemySenses.MayFire(State, los) || shotCooldown > 0f)
                return;

            shotCooldown = CombatTuning.EnemyShotInterval * fireIntervalScale;
            Vector3 muzzlePoint = EyePosition();
            ShotTracer.Spawn(muzzlePoint, seen.point, new Color(1f, 0.35f, 0.25f));
            player.ApplyDamage(CombatTuning.EnemyDamage * damageScale);
            HitFeedback.Hurt(seen.point);
        }

        /// <summary>Capsule centre. A muzzle in front of the skin starts inside a wall the body is flush against.</summary>
        Vector3 SightOrigin()
        {
            float height = body != null ? body.center.y : 1f;
            return transform.position + Vector3.up * height;
        }

        Vector3 EyePosition()
        {
            if (muzzle != null)
                return muzzle.position;
            return transform.position + Vector3.up * 1.2f + EnemyMotor.FlatForward(pose.Yaw) * 0.9f;
        }

        void ApplyAvoidance(ref Vector3 wish, ref float faceYaw, ref float speedScale)
        {
            Vector3 travel = wish;
            travel.y = 0f;
            if (travel.sqrMagnitude < 0.0001f)
                travel = EnemyMotor.FlatForward(pose.Yaw);

            float travelYaw = EnemyMotor.YawToward(travel);
            float probe = CombatTuning.EnemyAvoidDistance;
            float whisker = CombatTuning.EnemyWhiskerDegrees;
            float radius = body != null ? body.radius * 0.85f : 0.4f;
            float height = body != null ? body.center.y : 1f;
            Vector3 from = transform.position + Vector3.up * height;
            int held = avoidMemory > 0f ? avoidSide : 0;
            float forward = EnemySenses.BodyClearance(from, EnemyMotor.FlatForward(travelYaw), radius, probe, transform, player.transform);
            float left = EnemySenses.BodyClearance(from, EnemyMotor.FlatForward(travelYaw - whisker), radius, probe, transform, player.transform);
            float right = EnemySenses.BodyClearance(from, EnemyMotor.FlatForward(travelYaw + whisker), radius, probe, transform, player.transform);
            EnemySenses.AvoidSteer steer = EnemySenses.Resolve(travelYaw, probe, whisker, forward, left, right, held);
            if (!steer.Steering)
            {
                if (avoidMemory > 0f)
                    avoidMemory -= Time.deltaTime;
                return;
            }

            avoidSide = steer.Side;
            avoidMemory = CombatTuning.EnemyAvoidSideMemory;
            wish = steer.Direction;
            faceYaw = EnemyMotor.YawToward(steer.Direction);
            speedScale = steer.SpeedScale;
        }

        Color ColorFor(EnemyState state)
        {
            if (Archetype == EnemyArchetype.Generic)
            {
                switch (state)
                {
                    case EnemyState.Approach:
                        return new Color(0.85f, 0.45f, 0.15f);
                    case EnemyState.Strafe:
                        return new Color(0.9f, 0.75f, 0.2f);
                    case EnemyState.Retreat:
                        return new Color(0.3f, 0.55f, 0.9f);
                    default:
                        return new Color(0.85f, 0.2f, 0.16f);
                }
            }

            Color tint = Archetype == EnemyArchetype.RangedAttacker
                ? new Color(0.35f, 0.55f, 0.85f)
                : Archetype == EnemyArchetype.AttentionGrabber
                    ? new Color(0.9f, 0.62f, 0.15f)
                    : new Color(0.9f, 0.28f, 0.12f);
            if (state == EnemyState.Retreat)
                tint = Color.Lerp(tint, new Color(0.3f, 0.55f, 0.9f), 0.65f);
            else if (state == EnemyState.Fire)
                tint = Color.Lerp(tint, Color.white, 0.25f);
            return tint;
        }

        void Tint(Color color)
        {
            if (skins == null)
                return;

            for (int i = 0; i < skins.Length; i++)
                Greybox.SetColor(skins[i], color);
        }
    }
}
