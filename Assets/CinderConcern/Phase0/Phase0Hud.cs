using UnityEngine;

namespace CinderConcern.Phase0
{
    public sealed class Phase0Hud : MonoBehaviour
    {
        MechController mech;
        float flash;
        bool wasOverdrive;

        public void Initialize(MechController controller)
        {
            mech = controller;
        }

        void Update()
        {
            if (flash > 0f)
                flash -= Time.deltaTime;

            if (mech == null)
                return;

            if (mech.OverdriveActive && !wasOverdrive)
                flash = 0.18f;
            wasOverdrive = mech.OverdriveActive;
        }

        void OnGUI()
        {
            if (mech == null || mech.Chassis == null)
                return;

            if (flash > 0f)
            {
                Color wash = new Color(1f, 0.9f, 0.6f, 0.18f * (flash / 0.18f));
                GUI.color = wash;
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }

            string overdrive = mech.OverdriveActive
                ? "ACTIVE " + mech.OverdriveTimeLeft.ToString("0.0") + "s"
                : mech.CooldownLeft > 0f
                    ? "COOLDOWN " + mech.CooldownLeft.ToString("0.0") + "s"
                    : "READY";

            MechPose pose = mech.Pose;
            string text =
                mech.Chassis.DisplayName + "   (" + mech.Chassis.ChassisID + ")\n" +
                "Fuel " + pose.Fuel.ToString("0.00") + "s    Spool " + pose.Spool.ToString("0.00") + "\n" +
                "Overdrive " + overdrive + "\n" +
                "Aim " + Mathf.DeltaAngle(0f, mech.AimYaw).ToString("0") +
                "°   Legs " + Mathf.DeltaAngle(0f, pose.LegYaw).ToString("0") +
                "°   Torso " + Mathf.DeltaAngle(0f, pose.TorsoYaw).ToString("0") + "°\n" +
                "1 Driftwork   2 Anvil   3 Sparrow    Q/E or d-pad to cycle\n" +
                "WASD / left stick    Mouse / right stick    Space or A hold jets\n" +
                "LMB / RT fire    RMB / LT alt    Shift / LB overdrive    Esc cursor";

            GUI.Label(new Rect(16f, 16f, 720f, 180f), text);
        }
    }
}
