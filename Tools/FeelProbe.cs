using System.Text;
using UnityEditor;
using UnityEngine;
using CinderConcern.Phase0;

/// <summary>
/// Quantifies the three human-testing reports: how long a heading change takes,
/// and what actually happens on a full reversal today.
/// </summary>
public static class FeelProbe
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
        sb.AppendLine("=== FEEL PROBE: acceleration, 90 deg change, 180 deg reversal ===");

        sb.AppendLine();
        sb.AppendLine("--- acceleration from rest (is 'sluggish' in the legs or the turn?) ---");
        sb.AppendLine("chassis    accel   t to 0.9 MaxSpeed   t to MaxSpeed");
        foreach (string id in new[] { "Driftwork", "Anvil", "Sparrow" })
        {
            ChassisTuning t = Load(id).ToTuning();
            var p = new MechPose { Fuel = t.FuelDuration };
            float t90 = -1f, t100 = -1f;
            for (int i = 1; i <= 300; i++)
            {
                MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, new Vector2(0f, 1f), 0f, 0f, false, true, 0f);
                float s = p.PlanarVelocity.magnitude;
                if (t90 < 0f && s >= t.MaxSpeed * 0.9f) t90 = i * Dt;
                if (t100 < 0f && s >= t.MaxSpeed - 0.01f) t100 = i * Dt;
            }
            sb.AppendLine(string.Format("{0,-10} {1,7} {2,19} {3,16}", id, N(t.Acceleration), N(t90), N(t100)));
        }

        sb.AppendLine();
        sb.AppendLine("--- 180 deg reversal from cruise: hold BACK, does the mech actually reverse? ---");
        sb.AppendLine("chassis    legTurn  180 pivot   velocity flip   forward dist   min speed   end speed");
        foreach (string id in new[] { "Driftwork", "Anvil", "Sparrow" })
        {
            ChassisTuning t = Load(id).ToTuning();
            var p = new MechPose { Fuel = t.FuelDuration };
            for (int i = 0; i < 240; i++)
                MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, new Vector2(0f, 1f), 0f, 0f, false, true, 0f);

            float cruise = p.PlanarVelocity.magnitude;
            float pivot = 180f / Mathf.Max(t.LegTurnRate, 0.001f);
            float flipAt = -1f, forward = 0f, minSpeed = cruise;
            Vector3 revWish = new Vector3(0f, 0f, -1f);
            for (int i = 1; i <= 400; i++)
            {
                MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, new Vector2(0f, -1f), 0f, 0f, false, true, 0f);
                Vector3 step = p.PlanarVelocity * Dt;
                if (step.z > 0f) forward += step.z;
                float s = p.PlanarVelocity.magnitude;
                if (s < minSpeed) minSpeed = s;
                if (flipAt < 0f && s > 0.0001f
                    && Vector3.Angle(p.PlanarVelocity.normalized, revWish) < 10f) flipAt = i * Dt;
            }
            sb.AppendLine(string.Format("{0,-10} {1,8} {2,10} {3,14} {4,14} {5,11} {6,11}",
                id, N(t.LegTurnRate), N(pivot),
                flipAt < 0f ? "never" : N(flipAt),
                N(forward), N(minSpeed), N(p.PlanarVelocity.magnitude)));
        }
        sb.AppendLine("   (pivot = seconds for LegYaw to swing 180 deg at LegTurnRate; forward dist = metres still spent going the old way)");

        sb.AppendLine();
        sb.AppendLine("--- what thrustDir does a 180 deg reversal produce? ---");
        sb.AppendLine("   facing +Z, wishDir -Z, CorrectiveStrength 0.85");
        Vector3 facing = new Vector3(0f, 0f, 1f);
        Vector3 wish = new Vector3(0f, 0f, -1f);
        Vector3 blended = Vector3.Lerp(wish, facing, 0.85f);
        sb.AppendLine("   Vector3.Lerp(wish, facing, 0.85) = " + blended.ToString("0.000")
            + "  -> normalized " + (blended.sqrMagnitude > 0.0001f ? blended.normalized.ToString("0.000") : "n/a"));
        sb.AppendLine("   dot with facing = " + N(Vector3.Dot(blended.normalized, facing))
            + "   (> 0 means thrust still points FORWARD while the stick is held back)");

        sb.AppendLine();
        sb.AppendLine("--- idle: legs ease toward aim at 0.25x legTurn ---");
        sb.AppendLine("chassis    legTurn   0.25x rate   time for 90 deg at idle");
        foreach (string id in new[] { "Driftwork", "Anvil", "Sparrow" })
        {
            ChassisTuning t = Load(id).ToTuning();
            var p = new MechPose { Fuel = t.FuelDuration, LegYaw = 0f };
            float at = -1f;
            for (int i = 1; i <= 600; i++)
            {
                MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, Vector2.zero, 90f, 0f, false, true, 0f);
                if (at < 0f && Mathf.Abs(Mathf.DeltaAngle(p.LegYaw, 90f)) < 1f) at = i * Dt;
            }
            sb.AppendLine(string.Format("{0,-10} {1,8} {2,12} {3,23}", id, N(t.LegTurnRate),
                N(t.LegTurnRate * 0.25f), at < 0f ? "never" : N(at)));
        }

        return sb.ToString();
    }
}
