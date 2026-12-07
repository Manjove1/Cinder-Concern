using System;
using UnityEngine;

namespace CinderConcern.Phase1
{
    public sealed class MechHealth : MonoBehaviour
    {
        static int nextTargetId = 1;

        [SerializeField] float maxHp = 100f;

        bool destroyed;

        public float Hp { get; private set; }
        public float MaxHp => maxHp;
        public bool Alive => !destroyed;

        /// <summary>1 takes the hit as dealt. Heavy Overdrive and plating lower it.</summary>
        public float IncomingScale = 1f;
        public float Fraction => maxHp <= 0.0001f ? 0f : Hp / maxHp;
        public int TargetId { get; private set; }

        public event Action<MechHealth> OnMechDestroyed;

        void Awake()
        {
            if (TargetId == 0)
                TargetId = nextTargetId++;
            if (Hp <= 0f && !destroyed)
                Hp = maxHp;
        }

        public void Initialize(float max)
        {
            maxHp = Mathf.Max(1f, max);
            Hp = maxHp;
            destroyed = false;
        }

        public void ApplyDamage(float amount)
        {
            if (destroyed || amount <= 0f)
                return;

            float taken = IncomingScale > 0f ? IncomingScale : 1f;
            Hp = Mathf.Max(0f, Hp - amount * taken);
            if (Hp > 0f)
                return;

            destroyed = true;
            OnMechDestroyed?.Invoke(this);
        }

        public void Restore(float amount)
        {
            if (destroyed || amount <= 0f)
                return;

            Hp = Mathf.Min(maxHp, Hp + amount);
        }

        public void SetHp(float value)
        {
            if (destroyed)
                return;

            Hp = Mathf.Clamp(value, 1f, maxHp);
        }
    }
}
