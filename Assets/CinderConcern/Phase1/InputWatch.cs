using CinderConcern.Phase0;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CinderConcern.Phase1
{
    /// <summary>
    /// Editor playtest witness. Logs one line when a Mech action goes down.
    /// Move and Look log on the rising edge only, so a hold is a single line.
    /// </summary>
    public sealed class InputWatch : MonoBehaviour
    {
        MechInput input;
        bool primary;
        bool secondary;
        bool jet;
        bool overdrive;
        bool moving;
        float moveQuiet;
        float lookQuiet;

        public void Initialize(MechInput source)
        {
            input = source;
        }

        void Update()
        {
            if (input == null)
                return;

            Edge("FirePrimary", input.FirePrimary, ref primary);
            Edge("FireSecondary", input.FireSecondary, ref secondary);
            Edge("JumpJet", input.JumpJet, ref jet);
            Edge("Overdrive", input.Overdrive, ref overdrive);

            if (moveQuiet > 0f)
                moveQuiet -= Time.deltaTime;
            Vector2 move = input.Move.ReadValue<Vector2>();
            bool nowMoving = move.sqrMagnitude > 0.04f;
            if (nowMoving && !moving && moveQuiet <= 0f)
            {
                Debug.Log("Phase 1 input: Move");
                moveQuiet = 1.5f;
            }
            moving = nowMoving;

            if (lookQuiet > 0f)
                lookQuiet -= Time.deltaTime;
            Vector2 look = input.Look.ReadValue<Vector2>();
            if (look.sqrMagnitude > 0.0001f && lookQuiet <= 0f)
            {
                Debug.Log("Phase 1 input: Look");
                lookQuiet = 1.5f;
            }
        }

        static void Edge(string name, InputAction action, ref bool was)
        {
            bool down = action != null && action.IsPressed();
            if (down && !was)
                Debug.Log("Phase 1 input: " + name);
            was = down;
        }
    }
}
