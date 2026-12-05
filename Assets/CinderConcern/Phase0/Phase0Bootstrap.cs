using System.Collections.Generic;
using CinderConcern.Phase1;
using CinderConcern.Phase2;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CinderConcern.Phase0
{
    public sealed class Phase0Bootstrap : MonoBehaviour
    {
        static readonly string[] ChassisOrder = { "Driftwork", "Anvil", "Sparrow" };

        static GameObject authoredArena;

        public static void SetAuthoredArenaActive(bool active)
        {
            if (authoredArena != null)
                authoredArena.SetActive(active);
        }

        void Awake()
        {
            ChassisData[] roster = Order(Resources.LoadAll<ChassisData>("Chassis"));
            if (roster.Length == 0)
            {
                Debug.LogError("Phase 0: no chassis assets in Resources/Chassis.");
                return;
            }

#if UNITY_EDITOR
            var failures = MechFeelSelfTest.Run(roster);
            for (int i = 0; i < failures.Count; i++)
                Debug.LogError("Phase 0 self-test: " + failures[i]);
            if (failures.Count == 0)
                Debug.Log("Phase 0 self-test passed (" + roster.Length + " chassis).");
#endif

            var actions = Resources.Load<InputActionAsset>("MechControls");
            if (actions == null)
            {
                Debug.LogError("Phase 0: Resources/MechControls input asset is missing.");
                return;
            }

            BuildArena();
            BuildMech(gameObject, roster, new MechInput(actions));
            var hud = gameObject.AddComponent<Phase0Hud>();
            hud.Initialize(FindAnyObjectByType<MechController>());
        }

        static ChassisData[] Order(ChassisData[] loaded)
        {
            var ordered = new List<ChassisData>();
            var used = new bool[loaded.Length];
            for (int i = 0; i < ChassisOrder.Length; i++)
            {
                bool found = false;
                for (int j = 0; j < loaded.Length; j++)
                {
                    if (loaded[j] == null || loaded[j].ChassisID != ChassisOrder[i])
                        continue;

                    ordered.Add(loaded[j]);
                    used[j] = true;
                    found = true;
                }

                if (!found)
                    Debug.LogWarning("Phase 0: chassis '" + ChassisOrder[i] + "' is missing from the roster.");
            }

            for (int j = 0; j < loaded.Length; j++)
            {
                if (used[j] || loaded[j] == null)
                    continue;

                string id = string.IsNullOrEmpty(loaded[j].ChassisID) ? "(no id)" : loaded[j].ChassisID;
                Debug.LogWarning("Phase 0: unknown chassis ID '" + id + "' kept in the roster.");
                ordered.Add(loaded[j]);
            }

            return ordered.ToArray();
        }

        static void BuildArena()
        {
            authoredArena = new GameObject("AuthoredArena");
            Parent(Greybox.Cube("Floor", new Vector3(0f, -0.5f, 0f), new Vector3(64f, 1f, 64f), new Color(0.22f, 0.23f, 0.25f)));
            Parent(Greybox.Cube("Wall North", new Vector3(0f, 2f, 30f), new Vector3(64f, 4f, 1f), new Color(0.35f, 0.36f, 0.38f)));
            Parent(Greybox.Cube("Wall South", new Vector3(0f, 2f, -18f), new Vector3(64f, 4f, 1f), new Color(0.35f, 0.36f, 0.38f)));
            Parent(Greybox.Cube("Wall East", new Vector3(30f, 2f, 6f), new Vector3(1f, 4f, 50f), new Color(0.35f, 0.36f, 0.38f)));
            Parent(Greybox.Cube("Wall West", new Vector3(-30f, 2f, 6f), new Vector3(1f, 4f, 50f), new Color(0.35f, 0.36f, 0.38f)));
            GameObject pillar = Greybox.Cube("Pillar", new Vector3(4.5f, 2.5f, 2f), new Vector3(2f, 5f, 2f), new Color(0.45f, 0.46f, 0.48f));
            CoverVolume.Mark(pillar);
            Parent(pillar);

            GameObject dummy = Greybox.Cube("Target Dummy", new Vector3(0f, 1.2f, 16f), new Vector3(1.2f, 2.4f, 1.2f), new Color(0.75f, 0.18f, 0.16f));
            dummy.AddComponent<TargetDummy>();
            Parent(dummy);
        }

        static void Parent(GameObject go)
        {
            go.transform.SetParent(authoredArena.transform, true);
        }

        static void BuildMech(GameObject host, ChassisData[] roster, MechInput input)
        {
            var root = new GameObject("Mech");
            root.layer = 2;
            root.transform.position = Vector3.zero;

            var controller = root.AddComponent<CharacterController>();
            controller.height = 2.2f;
            controller.radius = 0.55f;
            controller.center = new Vector3(0f, 1.1f, 0f);
            controller.stepOffset = 0.3f;

            GameObject legs = Greybox.Cube("Legs", Vector3.zero, new Vector3(1.3f, 0.7f, 1.7f), new Color(0.28f, 0.32f, 0.38f));
            legs.layer = 2;
            Destroy(legs.GetComponent<Collider>());
            legs.transform.SetParent(root.transform, false);
            legs.transform.localPosition = new Vector3(0f, 0.55f, 0f);

            var torso = new GameObject("Torso").transform;
            torso.SetParent(root.transform, false);
            torso.localPosition = new Vector3(0f, 1.35f, 0f);
            GameObject torsoMesh = Greybox.Cube("Torso Mesh", Vector3.zero, new Vector3(1.15f, 0.75f, 1.15f), new Color(0.55f, 0.58f, 0.62f));
            torsoMesh.layer = 2;
            Destroy(torsoMesh.GetComponent<Collider>());
            torsoMesh.transform.SetParent(torso, false);

            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(torso, false);
            muzzle.localPosition = new Vector3(0f, 0f, 0.7f);
            GameObject muzzleTip = Greybox.Cube("Muzzle Tip", Vector3.zero, new Vector3(0.12f, 0.12f, 0.4f), new Color(0.9f, 0.75f, 0.2f));
            muzzleTip.layer = 2;
            Destroy(muzzleTip.GetComponent<Collider>());
            muzzleTip.transform.SetParent(muzzle, false);
            muzzleTip.transform.localPosition = new Vector3(0f, 0f, 0.2f);

            Camera camera = Camera.main;
            if (camera == null)
            {
                var cameraObject = new GameObject("Main Camera");
                camera = cameraObject.AddComponent<Camera>();
                cameraObject.tag = "MainCamera";
                cameraObject.AddComponent<AudioListener>();
            }

            var rig = camera.GetComponent<AimCameraRig>();
            if (rig == null)
                rig = camera.gameObject.AddComponent<AimCameraRig>();
            rig.SetFocus(root.transform);

            var mech = root.AddComponent<MechController>();
            mech.Initialize(roster[0], roster, input, torso, muzzle, rig);
            Phase1Bootstrap.Install(host, mech, input, muzzle, false);
            Phase2Flow.Install(host, mech, input, muzzle);
        }
    }
}
