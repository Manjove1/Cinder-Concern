using UnityEngine;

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

        public void Initialize(MechInput source, Transform muzzleTransform)
        {
            input = source;
            muzzle = muzzleTransform;
        }

        void Update()
        {
            if (input == null || muzzle == null)
                return;

            cooldown -= Time.deltaTime;
            if (cooldown > 0f)
                return;

            if (input.FirePrimary.IsPressed())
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
                if (flash <= 0f)
                    baseColors[i] = baseColors[i];
            }
        }
    }
}
