using UnityEngine;

namespace CinderConcern.Phase1
{
    /// <summary>
    /// Shared weapon heat. A frame that spends heat does not also cool.
    /// A rejected shot does not count as spending, so holding fire while
    /// overheated still vents. Locked at 100 until heat is back to 50.
    /// </summary>
    public sealed class HeatSystem : MonoBehaviour
    {
        public float Heat { get; private set; }
        public bool Overheated { get; private set; }
        public bool CanFire => !Overheated;

        /// <summary>1 leaves the locked +8 / +15 costs alone. Heat Interference raises it.</summary>
        public float GenerationScale = 1f;

        /// <summary>Added to the lock. Commons stack this. 0 keeps the lock at 100.</summary>
        public float CapacityBonus;

        public float CoolScale = 1f;
        public float SpendScale = 1f;

        public float Lock => CombatTuning.OverheatLock + (CapacityBonus > 0f ? CapacityBonus : 0f);

        bool spentThisFrame;

        public bool TrySpend(float amount)
        {
            if (Overheated || amount <= 0f)
                return false;

            float generation = GenerationScale > 0f ? GenerationScale : 1f;
            float spend = SpendScale > 0f ? SpendScale : 1f;
            float lockAt = Lock;
            Heat = Mathf.Min(lockAt, Heat + amount * generation * spend);
            spentThisFrame = true;
            if (Heat >= lockAt)
                Overheated = true;
            return true;
        }

        public void Advance(float dt)
        {
            if (dt > 0f && !spentThisFrame)
            {
                float cool = CoolScale > 0f ? CoolScale : 1f;
                Heat = Mathf.Max(0f, Heat - CombatTuning.IdleCoolPerSecond * cool * dt);
            }

            if (Overheated && Heat <= CombatTuning.OverheatUnlock)
                Overheated = false;

            spentThisFrame = false;
        }

        public void Load(float heat, bool overheated)
        {
            Heat = Mathf.Clamp(heat, 0f, Lock);
            Overheated = overheated && Heat > CombatTuning.OverheatUnlock;
        }

        void LateUpdate()
        {
            Advance(Time.deltaTime);
        }
    }
}
