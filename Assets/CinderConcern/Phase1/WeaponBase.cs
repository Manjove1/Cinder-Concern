using CinderConcern.Phase0;
using UnityEngine;

namespace CinderConcern.Phase1
{
    public abstract class WeaponBase : MonoBehaviour
    {
        protected MechInput InputSource;
        protected Transform Muzzle;
        protected HeatSystem Heat;
        protected MechHealth Owner;

        public float IntervalScale = 1f;
        public float DamageScale = 1f;

        public virtual void Initialize(MechInput input, Transform muzzle, HeatSystem heat, MechHealth owner)
        {
            InputSource = input;
            Muzzle = muzzle;
            Heat = heat;
            Owner = owner;
        }

        /// <summary>Heat is the only weapon gate. Ammo is not an argument.</summary>
        public static bool Gate(bool alive, bool heatCanFire)
        {
            return alive && heatCanFire;
        }

        protected bool CanShoot()
        {
            if (InputSource == null || Muzzle == null || Heat == null)
                return false;
            bool alive = Owner == null || Owner.Alive;
            return Gate(alive, Heat.CanFire);
        }

        protected float Interval(float seconds)
        {
            float scale = IntervalScale > 0f ? IntervalScale : 1f;
            return seconds * scale;
        }

        protected float Damage(float amount)
        {
            float scale = DamageScale > 0f ? DamageScale : 1f;
            return amount * scale;
        }
    }
}
