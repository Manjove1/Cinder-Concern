using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CinderConcern.Phase0
{
    public sealed class MechInput : IDisposable
    {
        public InputAction Move { get; }
        public InputAction Look { get; }
        public InputAction JumpJet { get; }
        public InputAction FirePrimary { get; }
        public InputAction FireSecondary { get; }
        public InputAction Overdrive { get; }
        public InputAction NextChassis { get; }
        public InputAction PreviousChassis { get; }
        public InputAction SelectDriftwork { get; }
        public InputAction SelectAnvil { get; }
        public InputAction SelectSparrow { get; }

        readonly InputActionAsset asset;

        public MechInput(InputActionAsset source)
        {
            asset = source;
            InputActionMap map = asset.FindActionMap("Mech", true);
            Move = map.FindAction("Move", true);
            Look = map.FindAction("Look", true);
            JumpJet = map.FindAction("JumpJet", true);
            FirePrimary = map.FindAction("FirePrimary", true);
            FireSecondary = map.FindAction("FireSecondary", true);
            Overdrive = map.FindAction("Overdrive", true);
            NextChassis = map.FindAction("NextChassis", true);
            PreviousChassis = map.FindAction("PreviousChassis", true);
            SelectDriftwork = map.FindAction("SelectDriftwork", true);
            SelectAnvil = map.FindAction("SelectAnvil", true);
            SelectSparrow = map.FindAction("SelectSparrow", true);
            map.Enable();
        }

        public Vector2 ReadLook(out bool mouse)
        {
            Vector2 value = Look.ReadValue<Vector2>();
            InputDevice device = Look.activeControl != null ? Look.activeControl.device : null;
            mouse = device is Mouse;
            return value;
        }

        public void Dispose()
        {
            if (asset != null)
                asset.Disable();
        }
    }
}
