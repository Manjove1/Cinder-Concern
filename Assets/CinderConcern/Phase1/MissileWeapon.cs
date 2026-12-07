using CinderConcern.Phase0;
using UnityEngine;

namespace CinderConcern.Phase1
{
    public sealed class MissileWeapon : WeaponBase
    {
        TargetingComponent targeting;
        float cooldown;

        public void Bind(TargetingComponent source)
        {
            targeting = source;
        }

        void Update()
        {
            cooldown -= Time.deltaTime;
            if (cooldown > 0f || InputSource == null)
                return;
            if (!InputSource.FireSecondary.IsPressed())
                return;
            if (!CanShoot())
                return;
            if (targeting == null || targeting.State != LockState.Locked || targeting.CurrentLockTarget == null)
                return;
            if (!Heat.TrySpend(CombatTuning.MissileHeat))
                return;

            cooldown = Interval(CombatTuning.MissileInterval);
            Launch(targeting.CurrentLockTarget);
        }

        void Launch(MechHealth target)
        {
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            body.name = "Missile";
            body.transform.position = Muzzle.position;
            body.transform.localScale = Vector3.one * 0.22f;
            DestroyImmediate(body.GetComponent<Collider>());
            Greybox.Paint(body, new Color(0.35f, 0.85f, 1f));
            body.AddComponent<OwnedMaterial>();

            MissileProjectile missile = body.AddComponent<MissileProjectile>();
            missile.Launch(Muzzle.forward, target, Damage(CombatTuning.MissileDamage));
        }
    }

    public sealed class MissileProjectile : MonoBehaviour
    {
        MechHealth target;
        Vector3 velocity;
        float damage = CombatTuning.MissileDamage;
        float life = CombatTuning.MissileLifetime;

        public void Launch(Vector3 direction, MechHealth locked, float hitDamage)
        {
            Vector3 dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
            velocity = dir * CombatTuning.MissileSpeed;
            target = locked;
            if (hitDamage > 0f)
                damage = hitDamage;
            transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
                return;

            if (target != null && target.Alive)
                Steer(dt);
            else
                target = null;

            Vector3 next = transform.position + velocity * dt;
            if (Physics.Linecast(transform.position, next, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                MechHealth victim = hit.collider.GetComponentInParent<MechHealth>();
                if (victim != null && victim.Alive)
                {
                    victim.ApplyDamage(damage);
                    HitFeedback.Impact(hit.point);
                }

                Destroy(gameObject);
                return;
            }

            transform.position = next;
            if (velocity.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.LookRotation(velocity, Vector3.up);

            life -= dt;
            if (life <= 0f)
                Destroy(gameObject);
        }

        void Steer(float dt)
        {
            Vector3 aim = target.transform.position + Vector3.up * 1.1f;
            Vector3 to = aim - transform.position;
            if (to.sqrMagnitude < 0.0001f || velocity.sqrMagnitude < 0.0001f)
                return;

            Quaternion from = Quaternion.LookRotation(velocity, Vector3.up);
            Quaternion toward = Quaternion.LookRotation(to, Vector3.up);
            Quaternion steered = Quaternion.RotateTowards(from, toward, CombatTuning.MissileSteerDegrees * dt);
            velocity = (steered * Vector3.forward) * CombatTuning.MissileSpeed;
        }
    }
}
