using System.Collections;
using CinderConcern.Phase0;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CinderConcern.Phase1
{
    public sealed class Phase1Bootstrap : MonoBehaviour
    {
        static readonly Vector3[] Spawns =
        {
            new Vector3(12f, 0f, 22f),
            new Vector3(-16f, 0f, 18f),
            new Vector3(20f, 0f, 14f),
        };

        Phase1Hud hud;
        bool retrying;

        public static void Install(GameObject host, MechController mech, MechInput input, Transform muzzle)
        {
            Phase1SelfTest.Report();
            if (host == null || mech == null || input == null || muzzle == null)
            {
                Debug.LogError("Phase 1: mech install is missing a reference.");
                return;
            }

            Phase1Bootstrap boot = host.GetComponent<Phase1Bootstrap>();
            if (boot == null)
                boot = host.AddComponent<Phase1Bootstrap>();
            boot.Build(mech, input, muzzle);
        }

        void Build(MechController mech, MechInput input, Transform muzzle)
        {
            HeatSystem heat = mech.gameObject.AddComponent<HeatSystem>();
            MechHealth health = mech.gameObject.AddComponent<MechHealth>();
            health.Initialize(CombatTuning.PlayerHp);
            health.OnMechDestroyed += OnPlayerDestroyed;

            TargetingComponent targeting = mech.gameObject.AddComponent<TargetingComponent>();
            targeting.Initialize(muzzle, mech.transform);

            BallisticWeapon ballistic = muzzle.gameObject.AddComponent<BallisticWeapon>();
            ballistic.Initialize(input, muzzle, heat, health);

            MissileWeapon missile = muzzle.gameObject.AddComponent<MissileWeapon>();
            missile.Initialize(input, muzzle, heat, health);
            missile.Bind(targeting);

#if UNITY_EDITOR
            InputWatch watch = mech.gameObject.AddComponent<InputWatch>();
            watch.Initialize(input);
#endif

            ArmDummy();
            for (int i = 0; i < Spawns.Length; i++)
                SpawnEnemy(Spawns[i], health, i % 2 == 0 ? 1 : -1);

            hud = gameObject.AddComponent<Phase1Hud>();
            hud.Initialize(heat, health, targeting, muzzle);
        }

        static void ArmDummy()
        {
            GameObject dummy = GameObject.Find("Target Dummy");
            if (dummy == null)
                return;

            MechHealth health = dummy.AddComponent<MechHealth>();
            health.Initialize(CombatTuning.DummyHp);
            health.OnMechDestroyed += _ =>
            {
                Collider[] colliders = dummy.GetComponentsInChildren<Collider>();
                for (int i = 0; i < colliders.Length; i++)
                    colliders[i].enabled = false;
                Greybox.SetColor(dummy.GetComponent<Renderer>(), Color.black);
            };
        }

        static void SpawnEnemy(Vector3 position, MechHealth player, int side)
        {
            var root = new GameObject("Enemy");
            root.transform.position = position;

            CharacterController controller = root.AddComponent<CharacterController>();
            controller.height = 2f;
            controller.radius = 0.5f;
            controller.center = new Vector3(0f, 1f, 0f);
            controller.stepOffset = 0.3f;

            GameObject body = Greybox.Cube("Body", Vector3.zero, new Vector3(0.95f, 1.15f, 0.95f), new Color(0.55f, 0.18f, 0.14f));
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, 1.05f, 0f);

            GameObject nose = Greybox.Cube("Nose", Vector3.zero, new Vector3(0.18f, 0.18f, 0.45f), new Color(0.85f, 0.45f, 0.15f));
            Object.DestroyImmediate(nose.GetComponent<Collider>());
            nose.transform.SetParent(root.transform, false);
            nose.transform.localPosition = new Vector3(0f, 1.2f, 0.6f);

            MechHealth health = root.AddComponent<MechHealth>();
            health.Initialize(CombatTuning.EnemyHp);
            EnemyMechController enemy = root.AddComponent<EnemyMechController>();
            enemy.Initialize(player, side);
        }

        void OnPlayerDestroyed(MechHealth _)
        {
            if (retrying)
                return;

            retrying = true;
            if (hud != null)
                hud.NotifyDeath();

            EnemyMechController[] enemies = FindObjectsByType<EnemyMechController>(FindObjectsInactive.Exclude);
            for (int i = 0; i < enemies.Length; i++)
            {
                if (enemies[i] != null)
                    enemies[i].enabled = false;
            }

            StartCoroutine(Retry());
        }

        IEnumerator Retry()
        {
            yield return new WaitForSeconds(CombatTuning.RetryDelay);
            ReloadActive();
        }

        static void ReloadActive()
        {
            Scene scene = SceneManager.GetActiveScene();
#if UNITY_EDITOR
            if (scene.buildIndex < 0 && !string.IsNullOrEmpty(scene.path))
            {
                UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                    scene.path,
                    new LoadSceneParameters(LoadSceneMode.Single));
                return;
            }
#endif
            if (scene.buildIndex >= 0)
                SceneManager.LoadScene(scene.buildIndex);
            else
                Debug.LogError("Phase 1: the active scene is not in the build, so the retry loop cannot reload it.");
        }
    }
}
