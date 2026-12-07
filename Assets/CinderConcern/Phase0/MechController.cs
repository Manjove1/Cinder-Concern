using CinderConcern.Phase3;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CinderConcern.Phase0
{
    /// <summary>
    /// Multipliers applied to a tuning copy before the motor steps.
    /// Identity leaves the chassis asset and the motor unchanged.
    /// A non-positive component is treated as 1 so a default struct cannot stall the mech.
    /// </summary>
    public struct ChassisFeelScale
    {
        public float LegTurnRate;
        public float CorrectiveStrength;
        public float LateralThrust;
        public float AirControlStrength;

        public static ChassisFeelScale Identity => new ChassisFeelScale
        {
            LegTurnRate = 1f,
            CorrectiveStrength = 1f,
            LateralThrust = 1f,
            AirControlStrength = 1f,
        };
    }

    public sealed class MechController : MonoBehaviour
    {
        [Header("Overdrive")]
        [SerializeField] float overdriveDuration = 3.2f;
        [SerializeField] float overdriveCooldown = 9f;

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
        float overdriveDurationScale = 1f;
        float overdriveCooldownScale = 1f;
        float retentionBonus;
        ChassisFeelScale feelScale = ChassisFeelScale.Identity;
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
            ChassisTuning next = data.ToTuning();
            pose.Fuel = MechMotor.FuelAfterSwap(pose.Fuel, tuning.FuelDuration, next.FuelDuration);
            chassis = data;
            tuning = next;
        }

        public void SetFeelScale(ChassisFeelScale scale)
        {
            feelScale = scale;
        }

        public void SetOverdriveScales(float durationScale, float cooldownScale)
        {
            overdriveDurationScale = durationScale > 0f ? durationScale : 1f;
            overdriveCooldownScale = cooldownScale > 0f ? cooldownScale : 1f;
        }

        public void SetRetentionBonus(float bonus)
        {
            retentionBonus = bonus > 0f ? bonus : 0f;
        }

        public void ExportOverdrive(out float timeLeft, out float cooldown)
        {
            timeLeft = overdriveTimeLeft > 0f ? overdriveTimeLeft : 0f;
            cooldown = cooldownLeft > 0f ? cooldownLeft : 0f;
        }

        public void ImportOverdrive(float timeLeft, float cooldown)
        {
            overdriveTimeLeft = timeLeft > 0f ? timeLeft : 0f;
            cooldownLeft = cooldown > 0f ? cooldown : 0f;
        }

        public bool TrySelectChassis(string chassisId)
        {
            if (string.IsNullOrEmpty(chassisId))
                return false;

            SelectChassis(chassisId);
            return chassis != null && chassis.ChassisID == chassisId;
        }

        /// <summary>
        /// Ground respawn used by a node transition. Fuel is kept.
        /// Spool is left for the motor to ramp down, not cut to zero here.
        /// </summary>
        public void PlaceAt(Vector3 position, float yaw)
        {
            if (body != null)
                body.enabled = false;

            transform.position = position;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            pose.PlanarVelocity = Vector3.zero;
            pose.VerticalVelocity = 0f;
            pose.VerticalDisplacement = 0f;
            pose.LegYaw = yaw;
            pose.TorsoYaw = yaw;
            pose.Reversing = false;
            pose.Turnaround = false;
            AimYaw = yaw;
            AimPitch = Mathf.Clamp(12f, minPitch, maxPitch);

            if (body != null)
                body.enabled = true;
            if (cameraRig != null)
                cameraRig.Snap();
        }

        public static ChassisTuning ApplyFeel(in ChassisTuning source, ChassisFeelScale scale)
        {
            ChassisTuning felt = source;
            felt.LegTurnRate *= Positive(scale.LegTurnRate);
            felt.CorrectiveStrength *= Positive(scale.CorrectiveStrength);
            felt.LateralThrust *= Positive(scale.LateralThrust);
            felt.AirControlStrength *= Positive(scale.AirControlStrength);
            return felt;
        }

        static float Positive(float scale)
        {
            return scale > 0f ? scale : 1f;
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
            RecoverFromFall();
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

            if (input.Overdrive.WasPressedThisFrame() && cooldownLeft <= 0f && overdriveTimeLeft <= 0f)
            {
                overdriveTimeLeft = overdriveDuration * overdriveDurationScale;
                cooldownLeft = overdriveCooldown * overdriveCooldownScale;
                if (cameraRig != null)
                {
                    WeightClass weight = chassis != null ? chassis.WeightClass : WeightClass.Medium;
                    cameraRig.KickFov(OverdriveIdentity.For(weight).Kick);
                }
            }
        }

        void StepMotor(float dt)
        {
            float probed = ProbeGroundHeight();
            bool grounded = MechMotor.IsSupported(body.isGrounded, probed, pose.VerticalVelocity);
            float height = MechMotor.HeightForMotor(grounded, probed);
            OverdriveEffect surge = OverdriveEffect.Identity;
            if (OverdriveActive)
                surge = OverdriveIdentity.For(chassis != null ? chassis.WeightClass : WeightClass.Medium);

            ChassisTuning felt = ApplyFeel(tuning, feelScale);
            felt.CorrectiveStrength *= surge.Corrective > 0f ? surge.Corrective : 1f;
            felt.LateralThrust *= surge.Lateral > 0f ? surge.Lateral : 1f;
            float keep = felt.MomentumRetention + surge.RetentionAdd + retentionBonus;
            if (keep < 0f)
                keep = 0f;
            if (keep > EconomyTuning.MaxRetention)
                keep = EconomyTuning.MaxRetention;
            felt.MomentumRetention = keep;

            MechMotor.Step(
                ref pose,
                felt,
                surge.Motion,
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

        const float ProbeLift = 0.25f;
        const float ProbeRange = 40f;
        const float KillPlaneY = -12f;

        /// <summary>
        /// Nearest support under the capsule footprint. A miss on every ray is no ground (negative),
        /// not a height to subtract. Ground that is simply far away stays a real distance.
        /// </summary>
        float ProbeGroundHeight()
        {
            float radius = body != null ? body.radius : 0.55f;
            Vector3 origin = transform.position + Vector3.up * ProbeLift;
            Vector3[] offsets =
            {
                Vector3.zero,
                new Vector3(radius, 0f, 0f),
                new Vector3(-radius, 0f, 0f),
                new Vector3(0f, 0f, radius),
                new Vector3(0f, 0f, -radius),
            };

            bool any = false;
            float nearest = 0f;
            for (int i = 0; i < offsets.Length; i++)
            {
                if (!Physics.Raycast(origin + offsets[i], Vector3.down, out RaycastHit hit, ProbeRange, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    continue;

                float height = Mathf.Max(0f, hit.distance - ProbeLift);
                if (!any || height < nearest)
                    nearest = height;
                any = true;
            }

            return any ? nearest : -1f;
        }

        void RecoverFromFall()
        {
            if (transform.position.y >= KillPlaneY)
                return;

            // A real fall off the arena. The hover ceiling does not handle this.
            body.enabled = false;
            transform.position = new Vector3(0f, 0.1f, 0f);
            body.enabled = true;
            pose.VerticalVelocity = 0f;
            pose.PlanarVelocity = Vector3.zero;
        }

        void OnDestroy()
        {
            input?.Dispose();
        }
    }
}
