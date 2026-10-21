using System.Text;
using UnityEditor;
using UnityEngine;
using CinderConcern.Phase0;

/// <summary>
/// Isolates CorrectiveStrength: same Driftwork tuning, only the blend changes.
/// Also fixes the drift metric to stop accumulating at alignment.
/// </summary>
public static class Acceptance3
{
    const float Dt = 1f / 60f;
    static string N(float v) { return v.ToString("0.000"); }

    public static string Execute()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== CorrectiveStrength isolation (Driftwork tuning, 90 deg change at cruise) ===");
        sb.AppendLine("corrective   time to align   drift on old axis at align   peak lag");

        ChassisData d = AssetDatabase.LoadAssetAtPath<ChassisData>(
            "Assets/CinderConcern/Phase0/Resources/Chassis/Driftwork.asset");
        Vector3 wish = new Vector3(1f, 0f, 0f);

        foreach (float strength in new[] { 0f, 0.5f, 0.85f, 1f })
        {
            ChassisTuning t = d.ToTuning();
            t.CorrectiveStrength = strength;

            var p = new MechPose { Fuel = t.FuelDuration };
            for (int i = 0; i < 240; i++)
                MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, new Vector2(0f, 1f), 0f, 0f, false, true, 0f);

            float drift = 0f, peakLag = 0f, alignAt = -1f;
            for (int i = 1; i <= 300; i++)
            {
                MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, new Vector2(0f, 1f), 90f, 0f, false, true, 0f);
                Vector3 step = p.PlanarVelocity * Dt;
                if (alignAt < 0f) drift += step.z;

                if (p.PlanarVelocity.sqrMagnitude > 0.0001f)
                {
                    float ang = Vector3.Angle(p.PlanarVelocity.normalized, wish);
                    if (ang > peakLag) peakLag = ang;
                    if (ang < 10f) { alignAt = i * Dt; break; }
                }
            }

            sb.AppendLine(string.Format("{0,-12} {1,14} {2,27} {3,10}",
                N(strength),
                alignAt < 0f ? "never" : N(alignAt),
                N(drift), N(peakLag)));
        }
        sb.AppendLine("   (drift is metres still travelled on the original axis before the velocity comes within 10 deg)");

        // per-chassis, with the drift metric now stopped at alignment
        sb.AppendLine();
        sb.AppendLine("=== per chassis, same manoeuvre ===");
        sb.AppendLine("chassis    legTurn   corrective   time to align   drift at align");
        foreach (string id in new[] { "Driftwork", "Anvil", "Sparrow" })
        {
            ChassisData cd = AssetDatabase.LoadAssetAtPath<ChassisData>(
                "Assets/CinderConcern/Phase0/Resources/Chassis/" + id + ".asset");
            ChassisTuning t = cd.ToTuning();
            var p = new MechPose { Fuel = t.FuelDuration };
            for (int i = 0; i < 240; i++)
                MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, new Vector2(0f, 1f), 0f, 0f, false, true, 0f);

            float drift = 0f, alignAt = -1f;
            for (int i = 1; i <= 300; i++)
            {
                MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, new Vector2(0f, 1f), 90f, 0f, false, true, 0f);
                Vector3 step = p.PlanarVelocity * Dt;
                if (alignAt < 0f) drift += step.z;
                if (p.PlanarVelocity.sqrMagnitude > 0.0001f
                    && Vector3.Angle(p.PlanarVelocity.normalized, wish) < 10f) { alignAt = i * Dt; break; }
            }
            sb.AppendLine(string.Format("{0,-10} {1,8} {2,12} {3,15} {4,15}",
                id, N(t.LegTurnRate), N(t.CorrectiveStrength),
                alignAt < 0f ? "never" : N(alignAt), N(drift)));
        }

        return sb.ToString();
    }
}
