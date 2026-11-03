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

        bool spentThisFrame;

        public bool TrySpend(float amount)
        {
            if (Overheated || amount <= 0f)
                return false;

            float scale = GenerationScale > 0f ? GenerationScale : 1f;
            Heat = Mathf.Min(CombatTuning.OverheatLock, Heat + amount * scale);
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

        public void Load(float heat, bool overheated)
        {
            Heat = Mathf.Clamp(heat, 0f, CombatTuning.OverheatLock);
            Overheated = overheated && Heat > CombatTuning.OverheatUnlock;
        }

        void LateUpdate()
        {
            Advance(Time.deltaTime);
        }
    }
}
