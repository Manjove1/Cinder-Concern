using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using CinderConcern.Phase0;

/// <summary>
/// Reworks the two acceptance checks that were framed wrongly: the fight-gravity budget
/// (Anvil cannot reach vy 0 in 1.7 s) and corrective-circle visibility (the path ratio
/// under-weights the slow early arc). Also re-runs the shipped self-test, which grew.
/// </summary>
public static class Acceptance2
{
    const float Dt = 1f / 60f;
    static string N(float v) { return v.ToString("0.000"); }

    static ChassisData Load(string id)
    {
        return AssetDatabase.LoadAssetAtPath<ChassisData>(
            "Assets/CinderConcern/Phase0/Resources/Chassis/" + id + ".asset");
    }

    public static string Execute()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== PHASE 0 ACCEPTANCE, corrected probes ===");

        var roster = new List<ChassisData>();
        foreach (string id in new[] { "Driftwork", "Anvil", "Sparrow" })
        {
            ChassisData d = Load(id);
            if (d != null) roster.Add(d);
        }

        List<string> shipped = MechFeelSelfTest.Run(roster);
        sb.AppendLine();
        sb.AppendLine("shipped self-test: " + shipped.Count + " failure(s)");
        for (int i = 0; i < shipped.Count && i < 6; i++) sb.AppendLine("   ! " + shipped[i]);

        sb.AppendLine();
        sb.AppendLine("--- §1.4 fight-gravity budget from a -20 m/s fall (fuel 1/s) ---");
        sb.AppendLine("chassis    vy@0.5s   time to vy=0   fuel available   verdict");
        foreach (ChassisData d in roster)
        {
            ChassisTuning t = d.ToTuning();
            var p = new MechPose { Fuel = t.FuelDuration, Spool = 1f, VerticalVelocity = -20f };
            float atHalf = 0f, arrest = -1f;
            for (int i = 1; i <= 600; i++)
            {
                MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, Vector2.zero, 0f, 0f, true, false, 2f);
                if (i == 30) atHalf = p.VerticalVelocity;
                if (arrest < 0f && p.VerticalVelocity >= 0f) arrest = i * Dt;
                if (p.Fuel <= 0.0001f && p.Spool <= 0.0001f) break;
            }
            bool fits = arrest > 0f && arrest < t.FuelDuration;
            sb.AppendLine(string.Format("{0,-10} {1,8} {2,14} {3,16}   {4}",
                d.ChassisID, N(atHalf),
                arrest < 0f ? "never" : N(arrest),
                N(t.FuelDuration),
                fits ? "arrests in budget" : (arrest < 0f ? "NEVER ARRESTS" : "runs dry first")));
        }

        sb.AppendLine();
        sb.AppendLine("--- §1.1 corrective circle: 90 deg heading change at cruise ---");
        sb.AppendLine("chassis    legTurn  corrective   peak lag   time to align   lateral drift");
        foreach (ChassisData d in roster)
        {
            ChassisTuning t = d.ToTuning();

            var p = new MechPose { Fuel = t.FuelDuration };
            for (int i = 0; i < 240; i++)
                MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, new Vector2(0f, 1f), 0f, 0f, false, true, 0f);

            Vector3 wish = new Vector3(1f, 0f, 0f); // aim turned 90 deg: FlatForward(90)
            float peakLag = 0f, alignAt = -1f, lateral = 0f;
            for (int i = 1; i <= 240; i++)
            {
                MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, new Vector2(0f, 1f), 90f, 0f, false, true, 0f);
                Vector3 pos = p.PlanarVelocity * Dt;
                if (pos.z > 0f) lateral += pos.magnitude; // still travelling on the original axis

                if (p.PlanarVelocity.sqrMagnitude > 0.0001f)
                {
                    float ang = Vector3.Angle(p.PlanarVelocity.normalized, wish);
                    if (ang > peakLag) peakLag = ang;
                    if (alignAt < 0f && ang < 10f) alignAt = i * Dt;
                }
            }
            sb.AppendLine(string.Format("{0,-10} {1,8} {2,12} {3,10} {4,15} {5,14}",
                d.ChassisID, N(t.LegTurnRate), N(t.CorrectiveStrength), N(peakLag),
                alignAt < 0f ? "never" : N(alignAt), N(lateral)));
        }
        sb.AppendLine("   (peak lag 90 = velocity never left the old axis; lateral drift = metres still spent on the original heading)");

        return sb.ToString();
    }
}
