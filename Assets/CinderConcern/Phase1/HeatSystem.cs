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

        bool spentThisFrame;

        public bool TrySpend(float amount)
        {
            if (Overheated || amount <= 0f)
                return false;

            Heat = Mathf.Min(CombatTuning.OverheatLock, Heat + amount);
            spentThisFrame = true;
            if (Heat >= CombatTuning.OverheatLock)
                Overheated = true;
            return true;
        }

        public void Advance(float dt)
        {
            if (dt > 0f && !spentThisFrame)
                Heat = Mathf.Max(0f, Heat - CombatTuning.IdleCoolPerSecond * dt);

            if (Overheated && Heat <= CombatTuning.OverheatUnlock)
                Overheated = false;

            spentThisFrame = false;
        }

        void LateUpdate()
        {
            Advance(Time.deltaTime);
        }
    }
}
