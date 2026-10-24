using CinderConcern.Phase0;
using UnityEngine;

namespace CinderConcern.Phase1
{
    public sealed class EnemyMechController : MonoBehaviour
    {
        public EnemyState State { get; private set; }
        public MechHealth Health { get; private set; }

        MechHealth player;
        CharacterController body;
        Renderer[] skins;
        EnemyPose pose;
        EnemyTuning tuning;
        int strafeSign = 1;
        float shotCooldown;
        float verticalVelocity;

        public void Initialize(MechHealth target, int side)
        {
            player = target;
            strafeSign = side >= 0 ? 1 : -1;
            tuning = EnemyTuning.Greybox;
            Health = GetComponent<MechHealth>();
            body = GetComponent<CharacterController>();
            skins = GetComponentsInChildren<Renderer>();
            pose.Position = transform.position;
            pose.Yaw = transform.eulerAngles.y;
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
            Vector3 offset = player.transform.position - transform.position;
            offset.y = 0f;
            float distance = offset.magnitude;
            Vector3 toward = distance > 0.001f ? offset / distance : EnemyMotor.FlatForward(pose.Yaw);
            float angle = Vector3.Angle(EnemyMotor.FlatForward(pose.Yaw), toward);

            State = EnemyBrain.Choose(Health.Fraction, distance, angle);
            Vector3 wish = EnemyBrain.Wish(State, toward, strafeSign, distance);
            float faceYaw = distance > 0.001f ? EnemyMotor.YawToward(toward) : pose.Yaw;

            Vector3 origin = transform.position;
            pose.Position = origin;
            EnemyMotor.Step(ref pose, tuning, dt, wish, faceYaw);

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
            TryShoot(dt);
        }

        void TryShoot(float dt)
        {
            shotCooldown -= dt;
            if (State != EnemyState.Fire || shotCooldown > 0f)
                return;

            shotCooldown = CombatTuning.EnemyShotInterval;
            Vector3 origin = transform.position + Vector3.up * 1.2f + EnemyMotor.FlatForward(pose.Yaw) * 0.8f;
            Vector3 chest = player.transform.position + Vector3.up * 1.1f;
            Vector3 to = chest - origin;
            float span = to.magnitude;
            Vector3 end = chest;
            bool clear = span > 0.05f;
            if (clear && Physics.Raycast(origin, to / span, out RaycastHit hit, span, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.distance < span - 0.35f)
                {
                    clear = false;
                    end = hit.point;
                }
            }

            ShotTracer.Spawn(origin, end, new Color(1f, 0.35f, 0.25f));
            if (!clear)
                return;

            player.ApplyDamage(CombatTuning.EnemyDamage);
            HitFeedback.Hurt(chest);
        }

        static Color ColorFor(EnemyState state)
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

        void Tint(Color color)
        {
            if (skins == null)
                return;

            for (int i = 0; i < skins.Length; i++)
                Greybox.SetColor(skins[i], color);
        }
    }
}
