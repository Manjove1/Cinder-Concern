using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace CinderConcern.Phase1
{
    public sealed class BallisticWeapon : WeaponBase
    {
        readonly FireGate gate = new FireGate();
        float cooldown;

        void Update()
        {
            gate.ObservePress();
            cooldown -= Time.deltaTime;
            if (cooldown > 0f)
                return;
            if (InputSource == null || !gate.PrimaryHeld(InputSource.FirePrimary))
                return;
            if (!CanShoot())
                return;
            if (!Heat.TrySpend(CombatTuning.BallisticHeat))
                return;

            cooldown = Interval(CombatTuning.BallisticInterval);
            Fire();
        }

        void LateUpdate()
        {
            gate.SampleCursor();
        }

        void Fire()
        {
            Vector3 origin = Muzzle.position;
            Vector3 direction = Muzzle.forward;
            bool hit = Physics.Raycast(
                origin,
                direction,
                out RaycastHit impact,
                CombatTuning.BallisticRange,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            Vector3 end = ShotAim.Point(origin, direction, hit, impact.point, CombatTuning.ReticleDistance);
            ShotTracer.Spawn(origin, end, new Color(1f, 0.85f, 0.2f));
            if (!hit)
                return;

            MechHealth victim = impact.collider.GetComponentInParent<MechHealth>();
            if (victim == null || !victim.Alive || victim == Owner)
                return;

            victim.ApplyDamage(Damage(CombatTuning.BallisticDamage));
            HitFeedback.Impact(impact.point);
        }
    }

    /// <summary>
    /// A click that recaptures the cursor is not a shot. Gamepad fire still works during that hold.
    /// The locked state is sampled in LateUpdate so it is read after the controller has updated the cursor.
    /// </summary>
    sealed class FireGate
    {
        bool cursorWasLocked = true;
        bool swallowPrimary;

        public void ObservePress()
        {
            bool mouseDown = Mouse.current != null && Mouse.current.leftButton.isPressed;
            bool mousePressed = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
            if (mousePressed && !cursorWasLocked)
                swallowPrimary = true;
            if (swallowPrimary && !mouseDown)
                swallowPrimary = false;
        }

        public void SampleCursor()
        {
            cursorWasLocked = Cursor.lockState == CursorLockMode.Locked;
        }

        public bool PrimaryHeld(InputAction fire)
        {
            if (fire == null)
                return false;
            if (!swallowPrimary)
                return fire.IsPressed();

            var controls = fire.controls;
            for (int i = 0; i < controls.Count; i++)
            {
                if (controls[i].device is Mouse)
                    continue;
                if (controls[i] is ButtonControl button && button.isPressed)
                    return true;
            }

            return false;
        }
    }
}
