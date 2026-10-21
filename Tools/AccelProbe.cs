using System.Text;
using UnityEditor;
using UnityEngine;
using CinderConcern.Phase0;

/// <summary>
/// Is the measured acceleration actually the Acceleration field? BleedHeading walks speed
/// toward MaxSpeed*retention with MoveTowards, which RAISES speed when below that target.
/// </summary>
public static class AccelProbe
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
        sb.AppendLine("=== ACCELERATION AUDIT ===");

        sb.AppendLine();
        sb.AppendLine("--- Acceleration forced to 0: does speed still grow? ---");
        foreach (string id in new[] { "Driftwork", "Anvil", "Sparrow" })
        {
            ChassisTuning t = Load(id).ToTuning();
            t.Acceleration = 0f;
            var p = new MechPose { Fuel = t.FuelDuration };
            var curve = new StringBuilder();
            for (int i = 1; i <= 12; i++)
            {
                MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, new Vector2(0f, 1f), 0f, 0f, false, true, 0f);
                if (i == 1 || i == 6 || i == 12) curve.Append("f" + i + "=" + N(p.PlanarVelocity.magnitude) + " ");
            }
            sb.AppendLine(string.Format("{0,-10} accel 0 -> {1}", id, curve.ToString().Trim()));
        }

        sb.AppendLine();
        sb.AppendLine("--- measured acceleration vs the authored field ---");
        sb.AppendLine("chassis    authored   bleedRate   measured   inflation   time to MaxSpeed");
        foreach (string id in new[] { "Driftwork", "Anvil", "Sparrow" })
        {
            ChassisTuning t = Load(id).ToTuning();
            var p = new MechPose { Fuel = t.FuelDuration };
            float before = 0f, measured = 0f;
            for (int i = 1; i <= 6; i++)
            {
                float prev = p.PlanarVelocity.magnitude;
                MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, new Vector2(0f, 1f), 0f, 0f, false, true, 0f);
                float now = p.PlanarVelocity.magnitude;
                if (i >= 3) measured += (now - prev) / Dt;
            }
            measured /= 4f;

            var q = new MechPose { Fuel = t.FuelDuration };
            float tFull = -1f;
            for (int i = 1; i <= 300; i++)
            {
                MechMotor.Step(ref q, t, OverdriveModifiers.Identity, Dt, new Vector2(0f, 1f), 0f, 0f, false, true, 0f);
                if (tFull < 0f && q.PlanarVelocity.magnitude >= t.MaxSpeed - 0.01f) tFull = i * Dt;
            }
            sb.AppendLine(string.Format("{0,-10} {1,9} {2,11} {3,10} {4,11} {5,16}",
                id, N(t.Acceleration), N(t.MomentumBleedRate), N(measured),
                N(measured / Mathf.Max(t.Acceleration, 0.001f)), N(tFull)));
            before = t.Acceleration + t.MomentumBleedRate;
            sb.AppendLine(string.Format("{0,-10}   authored + bleedRate = {1,7}", "", N(before)));
        }

        sb.AppendLine();
        sb.AppendLine("--- current MaxSpeed in human units ---");
        foreach (string id in new[] { "Driftwork", "Anvil", "Sparrow" })
        {
            ChassisTuning t = Load(id).ToTuning();
            sb.AppendLine(string.Format("{0,-10} {1,7} m/s   {2,7} km/h   turn radius at MaxSpeed {3} m",
                id, N(t.MaxSpeed), N(t.MaxSpeed * 3.6f),
                N(t.MaxSpeed / Mathf.Max(t.LegTurnRate * Mathf.Deg2Rad, 0.001f))));
        }

        return sb.ToString();
    }
}
