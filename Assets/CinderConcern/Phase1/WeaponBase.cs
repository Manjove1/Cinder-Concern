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

        public virtual void Initialize(MechInput input, Transform muzzle, HeatSystem heat, MechHealth owner)
        {
            InputSource = input;
            Muzzle = muzzle;
            Heat = heat;
            Owner = owner;
        }

        protected bool CanShoot()
        {
            if (InputSource == null || Muzzle == null || Heat == null)
                return false;
            if (Owner != null && !Owner.Alive)
                return false;
            return Heat.CanFire;
        }
    }
}
