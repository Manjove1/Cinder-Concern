using UnityEngine;
using UnityEngine.InputSystem;

namespace CinderConcern.Phase0
{
    public sealed class MechController : MonoBehaviour
    {
        [Header("Overdrive stand-in")]
        [SerializeField] float overdriveDuration = 3.2f;
        [SerializeField] float overdriveCooldown = 9f;
        [SerializeField] float overdriveLegTurn = 1.6f;
        [SerializeField] float overdriveTorsoTurn = 1.4f;
        [SerializeField] float overdriveMaxSpeed = 1.15f;
        [SerializeField] float overdriveAirControl = 1.25f;

        [Header("Look")]
        [SerializeField] float mouseDegreesPerPixel = 0.1f;
        [SerializeField] float stickDegreesPerSecond = 140f;
        [SerializeField] float minPitch = -45f;
        [SerializeField] float maxPitch = 70f;

        CharacterController body;
        MechInput input;
        ChassisData chassis;
        ChassisData[] roster;
        int rosterIndex;
        ChassisTuning tuning;
        MechPose pose;
        Transform torso;
        AimCameraRig cameraRig;

        float overdriveTimeLeft;
        float cooldownLeft;
        bool cursorLocked = true;

        public float AimYaw { get; private set; }
        public float AimPitch { get; private set; }
        public ChassisData Chassis => chassis;
        public MechPose Pose => pose;
        public bool OverdriveActive => overdriveTimeLeft > 0f;
        public float OverdriveTimeLeft => overdriveTimeLeft;
        public float CooldownLeft => cooldownLeft;
        public Transform Muzzle { get; private set; }

        void Awake()
        {
            body = GetComponent<CharacterController>();
        }

        public void Initialize(ChassisData data, ChassisData[] rosterData, MechInput source, Transform torsoTransform, Transform muzzle, AimCameraRig rig)
        {
            input = source;
            roster = rosterData;
            torso = torsoTransform;
            Muzzle = muzzle;
            cameraRig = rig;
            rosterIndex = IndexOf(data);
            ApplyChassisData(data);
            pose.LegYaw = transform.eulerAngles.y;
            pose.TorsoYaw = pose.LegYaw;
            AimYaw = pose.LegYaw;
        }

        public void ApplyChassisData(ChassisData data)
        {
            chassis = data;
            tuning = data.ToTuning();
            pose.Fuel = tuning.FuelDuration;
            pose.Spool = 0f;
        }

        void Update()
        {
            if (input == null || chassis == null)
                return;

            float dt = Time.deltaTime;
            UpdateCursor();
            ReadLook(dt);
            UpdateChassisSwap();
            UpdateOverdrive(dt);
            StepMotor(dt);
            ApplyBody();
            body.Move(pose.PlanarVelocity * dt + Vector3.up * pose.VerticalDisplacement);
            if ((body.collisionFlags & CollisionFlags.Sides) != 0)
            {
                Vector3 flat = Vector3.ProjectOnPlane(body.velocity, Vector3.up);
                pose.PlanarVelocity = flat;
            }
        }

        void UpdateCursor()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                cursorLocked = !cursorLocked;
            if (!cursorLocked && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                cursorLocked = true;

            Cursor.lockState = cursorLocked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !cursorLocked;
        }

        void ReadLook(float dt)
        {
            Vector2 look = input.ReadLook(out bool mouse);
            if (mouse && !cursorLocked)
                look = Vector2.zero;

            if (mouse)
            {
                AimYaw += look.x * mouseDegreesPerPixel;
                AimPitch += look.y * mouseDegreesPerPixel;
            }
            else
            {
                AimYaw += look.x * stickDegreesPerSecond * dt;
                AimPitch += look.y * stickDegreesPerSecond * dt;
            }

            AimPitch = Mathf.Clamp(AimPitch, minPitch, maxPitch);
        }

        void UpdateChassisSwap()
        {
            if (roster == null || roster.Length == 0)
                return;

            if (input.SelectDriftwork.WasPressedThisFrame())
                SelectChassis("Driftwork");
            else if (input.SelectAnvil.WasPressedThisFrame())
                SelectChassis("Anvil");
            else if (input.SelectSparrow.WasPressedThisFrame())
                SelectChassis("Sparrow");
            else if (input.NextChassis.WasPressedThisFrame())
                SelectChassis(roster[(rosterIndex + 1) % roster.Length].ChassisID);
            else if (input.PreviousChassis.WasPressedThisFrame())
                SelectChassis(roster[(rosterIndex + roster.Length - 1) % roster.Length].ChassisID);
        }

        void SelectChassis(string chassisId)
        {
            for (int i = 0; i < roster.Length; i++)
            {
                if (roster[i].ChassisID != chassisId || i == rosterIndex)
                    continue;

                rosterIndex = i;
                ApplyChassisData(roster[i]);
                return;
            }
        }

        int IndexOf(ChassisData data)
        {
            if (roster == null || data == null)
                return 0;

            for (int i = 0; i < roster.Length; i++)
            {
                if (roster[i] == data)
                    return i;
            }

            return 0;
        }

        void UpdateOverdrive(float dt)
        {
            if (overdriveTimeLeft > 0f)
                overdriveTimeLeft -= dt;
            if (cooldownLeft > 0f)
                cooldownLeft -= dt;

            if (input.Overdrive.WasPressedThisFrame() && cooldownLeft <= 0f)
            {
                overdriveTimeLeft = overdriveDuration;
                cooldownLeft = overdriveCooldown;
                if (cameraRig != null)
                    cameraRig.KickFov();
            }
        }

        void StepMotor(float dt)
        {
            float height = HeightAboveGround();
            bool grounded = body.isGrounded && height < 0.4f && pose.VerticalVelocity <= 0.25f;
            var overdrive = OverdriveModifiers.Identity;
            if (OverdriveActive)
            {
                overdrive.LegTurn = overdriveLegTurn;
                overdrive.TorsoTurn = overdriveTorsoTurn;
                overdrive.MaxSpeed = overdriveMaxSpeed;
                overdrive.AirControl = overdriveAirControl;
            }

            MechMotor.Step(
                ref pose,
                tuning,
                overdrive,
                dt,
                input.Move.ReadValue<Vector2>(),
                AimYaw,
                AimPitch,
                input.JumpJet.IsPressed(),
                grounded,
                height);
        }

        void ApplyBody()
        {
            transform.rotation = Quaternion.Euler(0f, pose.LegYaw, 0f);
            if (torso == null)
                return;

            float localYaw = Mathf.DeltaAngle(pose.LegYaw, pose.TorsoYaw);
            torso.localRotation = Quaternion.Euler(-pose.TorsoPitch, localYaw, 0f);
        }

        float HeightAboveGround()
        {
            Vector3 origin = transform.position + Vector3.up * 0.25f;
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 80f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return Mathf.Max(0f, hit.distance - 0.25f);
            return 80f;
        }

        void OnDestroy()
        {
            input?.Dispose();
        }
    }
}
