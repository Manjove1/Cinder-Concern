using CinderConcern.Phase1;
using UnityEngine;

namespace CinderConcern.Phase3
{
    /// <summary>
    /// Rare hardpoints auto-fire. They share the player's heat and the rare magazine.
    /// The player's own weapons do not read ammo.
    /// </summary>
    public static class RareVolley
    {
        public static bool CanAutoFire(bool heatCanFire, int ammo, float cooldownLeft)
        {
            return heatCanFire && ammo > 0 && cooldownLeft <= 0f;
        }

        public static void Fire(Transform muzzle, MechHealth owner, float damage, Color color)
        {
            if (muzzle == null || damage <= 0f)
                return;

            Vector3 origin = muzzle.position;
            Vector3 direction = muzzle.forward;
            bool hit = Physics.Raycast(
                origin,
                direction,
                out RaycastHit impact,
                CombatTuning.BallisticRange,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            Vector3 end = ShotAim.Point(origin, direction, hit, impact.point, CombatTuning.ReticleDistance);
            ShotTracer.Spawn(origin, end, color);
            if (!hit)
                return;

            MechHealth victim = impact.collider.GetComponentInParent<MechHealth>();
            if (victim == null || !victim.Alive || victim == owner)
                return;

            victim.ApplyDamage(damage);
            HitFeedback.Impact(impact.point);
        }
    }
}
