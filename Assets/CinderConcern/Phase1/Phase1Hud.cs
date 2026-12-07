using UnityEngine;

namespace CinderConcern.Phase1
{
    public sealed class Phase1Hud : MonoBehaviour
    {
        HeatSystem heat;
        MechHealth health;
        TargetingComponent targeting;
        Transform muzzle;
        Camera view;
        bool dead;
        string deathMessage = "Destroyed. Retrying...";

        public bool ShowReticle = true;
        EnemyMechController[] enemies = System.Array.Empty<EnemyMechController>();

        public void Initialize(HeatSystem heatSource, MechHealth healthSource, TargetingComponent targetingSource, Transform muzzleTransform)
        {
            heat = heatSource;
            health = healthSource;
            targeting = targetingSource;
            muzzle = muzzleTransform;
            view = Camera.main;
        }

        public void NotifyDeath()
        {
            NotifyDeath("Destroyed. Retrying...");
        }

        public void NotifyDeath(string message)
        {
            dead = true;
            deathMessage = message;
        }

        void Update()
        {
            if (view == null)
                view = Camera.main;
            enemies = FindObjectsByType<EnemyMechController>(FindObjectsInactive.Exclude);
        }

        void OnGUI()
        {
            DrawBars();
            DrawEnemies();
            if (dead)
                DrawDeath();
            else if (ShowReticle)
                DrawReticle();
        }

        void DrawBars()
        {
            float x = 16f;
            float y = Screen.height - 118f;
            float hpFill = health != null ? health.Fraction : 0f;
            string hp = health != null ? health.Hp.ToString("0") : "0";
            GUI.Label(new Rect(x, y, 280f, 20f), "HP  " + hp);
            Bar(x, y + 18f, 220f, 12f, hpFill, hpFill > 0.25f ? new Color(0.35f, 0.8f, 0.4f) : new Color(0.85f, 0.25f, 0.2f));

            float heatFill = 0f;
            string heatText = "HEAT  0";
            if (heat != null)
            {
                float heatLock = heat.Lock > 0.01f ? heat.Lock : CombatTuning.OverheatLock;
                heatFill = heat.Heat / heatLock;
                heatText = heat.Overheated
                    ? "HEAT  " + heat.Heat.ToString("0") + "   VENTING"
                    : "HEAT  " + heat.Heat.ToString("0");
            }

            GUI.Label(new Rect(x, y + 34f, 280f, 20f), heatText);
            Color heatColor = heat != null && heat.Overheated
                ? new Color(0.9f, 0.25f, 0.15f)
                : new Color(0.95f, 0.6f, 0.15f);
            Bar(x, y + 52f, 220f, 12f, heatFill, heatColor);
            GUI.Label(new Rect(x, y + 68f, 420f, 20f), "LMB / RT ballistic    RMB / LT missile (needs lock)");
        }

        void DrawReticle()
        {
            if (muzzle == null || view == null)
                return;

            bool hit = Physics.Raycast(
                muzzle.position,
                muzzle.forward,
                out RaycastHit impact,
                CombatTuning.BallisticRange,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            Vector3 world = ShotAim.Point(
                muzzle.position,
                muzzle.forward,
                hit,
                impact.point,
                CombatTuning.ReticleDistance);
            Vector3 screen = view.WorldToScreenPoint(world);
            if (screen.z < 0f)
                return;

            float x = screen.x;
            float y = Screen.height - screen.y;
            LockState state = targeting != null ? targeting.State : LockState.NoLock;
            Color color = state == LockState.Locked
                ? new Color(0.35f, 0.9f, 1f)
                : state == LockState.Acquiring
                    ? new Color(0.95f, 0.8f, 0.25f)
                    : Color.white;
            Cross(x, y, color);

            string label = state == LockState.Locked ? "LOCKED" : state == LockState.Acquiring ? "LOCKING" : "";
            if (label.Length > 0)
                GUI.Label(new Rect(x + 14f, y - 10f, 100f, 20f), label);
        }

        void DrawEnemies()
        {
            if (view == null)
                return;

            for (int i = 0; i < enemies.Length; i++)
            {
                EnemyMechController enemy = enemies[i];
                if (enemy == null || enemy.Health == null)
                    continue;

                Vector3 screen = view.WorldToScreenPoint(enemy.transform.position + Vector3.up * 2.5f);
                if (screen.z < 0f)
                    continue;

                float x = screen.x - 40f;
                float y = Screen.height - screen.y;
                string who = enemy.Archetype == EnemyArchetype.Generic ? enemy.State.ToString() : enemy.name;
                string text = who + "  " + enemy.State + "  " + enemy.Health.Hp.ToString("0");
                GUI.Label(new Rect(x, y, 260f, 18f), text);
                Bar(x, y + 16f, 80f, 6f, enemy.Health.Fraction, new Color(0.85f, 0.3f, 0.22f));
            }
        }

        void DrawDeath()
        {
            float width = 360f;
            float height = 32f;
            float x = (Screen.width - width) * 0.5f;
            float y = (Screen.height - height) * 0.5f;
            if (string.IsNullOrEmpty(deathMessage))
                return;

            GUI.Label(new Rect(x, y, width, height), deathMessage);
        }

        static void Cross(float x, float y, Color color)
        {
            GUI.color = color;
            const float gap = 4f;
            const float arm = 9f;
            GUI.DrawTexture(new Rect(x - gap - arm, y - 1f, arm, 2f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x + gap, y - 1f, arm, 2f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x - 1f, y - gap - arm, 2f, arm), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x - 1f, y + gap, 2f, arm), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        static void Bar(float x, float y, float width, float height, float fill, Color color)
        {
            GUI.color = new Color(0.08f, 0.08f, 0.08f, 0.85f);
            GUI.DrawTexture(new Rect(x, y, width, height), Texture2D.whiteTexture);
            GUI.color = color;
            GUI.DrawTexture(new Rect(x, y, width * Mathf.Clamp01(fill), height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }
    }
}
