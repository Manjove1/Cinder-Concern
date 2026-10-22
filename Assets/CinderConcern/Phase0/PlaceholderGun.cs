using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace CinderConcern.Phase0
{
    public sealed class PlaceholderGun : MonoBehaviour
    {
        [SerializeField] float primaryInterval = 0.12f;
        [SerializeField] float secondaryInterval = 0.4f;
        [SerializeField] float primarySpeed = 45f;
        [SerializeField] float secondarySpeed = 28f;

        MechInput input;
        Transform muzzle;
        float cooldown;
        bool cursorWasLocked = true;
        bool swallowPrimary;

        public void Initialize(MechInput source, Transform muzzleTransform)
        {
            input = source;
            muzzle = muzzleTransform;
        }

        void Update()
        {
            if (input == null || muzzle == null)
                return;

            // A click that recaptures the cursor is not a shot. The hold is swallowed until release.
            bool mouseDown = Mouse.current != null && Mouse.current.leftButton.isPressed;
            bool mousePressed = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
            if (mousePressed && !cursorWasLocked)
                swallowPrimary = true;
            if (swallowPrimary && !mouseDown)
                swallowPrimary = false;

            cooldown -= Time.deltaTime;
            if (cooldown > 0f)
                return;

            if (PrimaryHeld())
            {
                Spawn(new Color(1f, 0.85f, 0.2f), primarySpeed, 0.12f);
                cooldown = primaryInterval;
            }
            else if (input.FireSecondary.IsPressed())
            {
                Spawn(new Color(0.35f, 0.85f, 1f), secondarySpeed, 0.2f);
                cooldown = secondaryInterval;
            }
        }

        void LateUpdate()
        {
            cursorWasLocked = Cursor.lockState == CursorLockMode.Locked;
        }

        bool PrimaryHeld()
        {
            if (!swallowPrimary)
                return input.FirePrimary.IsPressed();

            var controls = input.FirePrimary.controls;
            for (int i = 0; i < controls.Count; i++)
            {
                if (controls[i].device is Mouse)
                    continue;
                if (controls[i] is ButtonControl button && button.isPressed)
                    return true;
            }

            return false;
        }

        void Spawn(Color color, float speed, float scale)
        {
            GameObject round = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            round.name = "Tracer";
            round.transform.position = muzzle.position;
            round.transform.localScale = Vector3.one * scale;
            Destroy(round.GetComponent<Collider>());
            Greybox.Paint(round, color);

            var tracer = round.AddComponent<TracerRound>();
            tracer.Velocity = muzzle.forward * speed;
        }
    }

    public sealed class TracerRound : MonoBehaviour
    {
        public Vector3 Velocity;
        float life = 1.6f;

        void Update()
        {
            float dt = Time.deltaTime;
            Vector3 next = transform.position + Velocity * dt;
            if (Physics.Linecast(transform.position, next, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                var dummy = hit.collider.GetComponent<TargetDummy>();
                if (dummy != null)
                    dummy.React();
                Destroy(gameObject);
                return;
            }

            transform.position = next;
            life -= dt;
            if (life <= 0f)
                Destroy(gameObject);
        }

        void OnDestroy()
        {
            var renderer = GetComponent<Renderer>();
            if (renderer == null)
                return;

            Material owned = renderer.sharedMaterial;
            renderer.sharedMaterial = null;
            if (owned != null)
                Destroy(owned);
        }
    }

    public sealed class TargetDummy : MonoBehaviour
    {
        Renderer[] renderers;
        Color[] baseColors;
        float flash;

        void Awake()
        {
            renderers = GetComponentsInChildren<Renderer>();
            baseColors = new Color[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
                baseColors[i] = renderers[i].material.color;
        }

        public void React()
        {
            flash = 0.12f;
        }

        void Update()
        {
            if (flash <= 0f)
                return;

            flash -= Time.deltaTime;
            for (int i = 0; i < renderers.Length; i++)
            {
                Color color = flash > 0f ? Color.white : baseColors[i];
                Greybox.SetColor(renderers[i], color);
            }
        }
    }
}
