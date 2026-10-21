using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using CinderConcern.Phase0;

/// <summary>
/// Focused probe of the new spool-down ramp: does it produce a real thrust tail in the air,
/// does it lift a mech that is standing on the ground, and does it grant free hover time on fuel-out.
/// </summary>
public static class SpoolProbe
{
    const float Dt = 1f / 60f;

    static readonly string[] Paths =
    {
        "Assets/CinderConcern/Phase0/Resources/Chassis/Driftwork.asset",
        "Assets/CinderConcern/Phase0/Resources/Chassis/Anvil.asset",
        "Assets/CinderConcern/Phase0/Resources/Chassis/Sparrow.asset",
    };

    static string N(float v) { return v.ToString("0.000"); }

    public static string Execute()
    {
        var roster = new List<ChassisData>();
        foreach (string p in Paths)
        {
            ChassisData d = AssetDatabase.LoadAssetAtPath<ChassisData>(p);
            if (d != null) roster.Add(d);
        }
        var sb = new StringBuilder();
        sb.AppendLine("=== SPOOL-DOWN RAMP PROBE ===  dt=1/60");
        sb.AppendLine();

        // ---- A: release while airborne at rest (hovering), height 2 m ----
        sb.AppendLine("--- A  AIRBORNE release from hover (vy 0, h 2 m): thrust tail present? ---");
        sb.AppendLine("chassis    peak vy   peak rise (m)   vy at end of 0.2 s");
        foreach (ChassisData d in roster)
        {
            ChassisTuning t = d.ToTuning();
            var pose = new MechPose { Fuel = t.FuelDuration, Spool = 1f };
            float h = 2f, rise = 0f, peakVy = 0f, vyAtRamp = 0f;
            int rampFrames = Mathf.CeilToInt(t.SpoolDownTime / Dt);
            for (int i = 1; i <= 60; i++)
            {
                MechMotor.Step(ref pose, t, OverdriveModifiers.Identity, Dt, Vector2.zero, 0f, 0f, false, false, h);
                h += pose.VerticalDisplacement;
                if (i <= rampFrames) rise += pose.VerticalDisplacement;
                if (pose.VerticalVelocity > peakVy) peakVy = pose.VerticalVelocity;
                if (i == rampFrames) vyAtRamp = pose.VerticalVelocity;
            }
            sb.AppendLine(string.Format("{0,-10} {1,8} {2,14} {3,20}", d.ChassisID, N(peakVy), N(rise), N(vyAtRamp)));
        }
        sb.AppendLine("   (a hard spool cut would give peak vy 0.000 and an immediate negative vy)");
        sb.AppendLine();

        // ---- B: release while standing on the ground ----
        sb.AppendLine("--- B  GROUNDED release (spool 1, h 0, isGrounded): does the mech hop? ---");
        sb.AppendLine("chassis    peak height (m)   height after 0.6 s   frames airborne");
        foreach (ChassisData d in roster)
        {
            ChassisTuning t = d.ToTuning();
            var pose = new MechPose { Fuel = t.FuelDuration, Spool = 1f };
            float h = 0f, peak = 0f;
            int liftFrames = 0;
            for (int i = 1; i <= 36; i++)
            {
                bool grounded = h <= 0.0001f;
                MechMotor.Step(ref pose, t, OverdriveModifiers.Identity, Dt, Vector2.zero, 0f, 0f, false, grounded, Mathf.Max(h, 0f));
                h += pose.VerticalDisplacement;
                if (h > peak) peak = h;
                if (h > 0.005f) liftFrames++;
            }
            sb.AppendLine(string.Format("{0,-10} {1,16} {2,19} {3,15}", d.ChassisID, N(peak), N(h), liftFrames));
        }
        sb.AppendLine();

        // ---- C: fuel-out at altitude — is thrust extended past an empty tank? ----
        sb.AppendLine("--- C  FUEL-OUT at 2 m, jets held: thrust time granted past an empty tank ---");
        sb.AppendLine("chassis    ramp (s)   integral of spool   = full-thrust equivalent (s)");
        foreach (ChassisData d in roster)
        {
            ChassisTuning t = d.ToTuning();
            var pose = new MechPose { Fuel = 0f, Spool = 1f };
            float h = 2f, area = 0f;
            int frames = 0;
            for (int i = 1; i <= 120 && pose.Spool > 0.0001f; i++)
            {
                MechMotor.Step(ref pose, t, OverdriveModifiers.Identity, Dt, Vector2.zero, 0f, 0f, true, false, h);
                h += pose.VerticalDisplacement;
                area += pose.Spool * Dt;
                frames++;
            }
            sb.AppendLine(string.Format("{0,-10} {1,9} {2,19} {3,31}",
                d.ChassisID, N(frames * Dt), N(area), N(area)));
        }
        sb.AppendLine();

        // ---- D: touchdown during spool-down — is the settle bypassed? ----
        sb.AppendLine("--- D  touchdown mid-spool-down (h 1, vy -5): vy on the frame ground is reported ---");
        sb.AppendLine("chassis    vy at touchdown   vy 1 frame after   settle or hard zero?");
        foreach (ChassisData d in roster)
        {
            ChassisTuning t = d.ToTuning();
            var pose = new MechPose { Fuel = t.FuelDuration, Spool = 1f, VerticalVelocity = -5f };
            float h = 1f;
            float vyTouch = 0f, vyAfter = 0f;
            bool touched = false;
            for (int i = 1; i <= 120; i++)
            {
                bool grounded = h <= 0.0001f;
                MechMotor.Step(ref pose, t, OverdriveModifiers.Identity, Dt, Vector2.zero, 0f, 0f, false, grounded, Mathf.Max(h, 0f));
                h += pose.VerticalDisplacement;
                if (!touched && h <= 0f) { touched = true; vyTouch = pose.VerticalVelocity; }
                else if (touched && i > 0 && vyAfter == 0f) { vyAfter = pose.VerticalVelocity; break; }
            }
            bool hardZero = Mathf.Abs(vyTouch) < 0.01f;
            sb.AppendLine(string.Format("{0,-10} {1,14} {2,17} {3,18}",
                d.ChassisID, N(vyTouch), N(vyAfter), hardZero ? "HARD ZERO" : "settling"));
        }

        return sb.ToString();
    }
}
