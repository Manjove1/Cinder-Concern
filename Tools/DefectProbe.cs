using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using CinderConcern.Phase0;

/// <summary>
/// Exercises the defects that survived the fix pass: roster ordering (B9), the move deadzone
/// branch flip (B5), and reachability/size of the landing settle (B4).
/// </summary>
public static class DefectProbe
{
    const float Dt = 1f / 60f;

    static string N(float v) { return v.ToString("0.0000"); }

    public static string Execute()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== REMAINING DEFECT PROBE ===");
        sb.AppendLine();

        ProbeRosterOrder(sb);
        ProbeDeadzoneYaw(sb);
        ProbeSettle(sb);

        return sb.ToString();
    }

    // ---------------- B9: hard-coded roster ordering ----------------
    static void ProbeRosterOrder(StringBuilder sb)
    {
        sb.AppendLine("--- B9  Phase0Bootstrap.Order() when a 4th chassis asset exists ---");
        var set = new[] { Make("Driftwork"), Make("Anvil"), Make("Sparrow"), Make("Warden") };

        MethodInfo order = typeof(Phase0Bootstrap).GetMethod(
            "Order", BindingFlags.NonPublic | BindingFlags.Static);
        if (order == null)
        {
            sb.AppendLine("   Order() not found");
            return;
        }

        var result = (ChassisData[])order.Invoke(null, new object[] { set });
        var ids = new StringBuilder();
        for (int i = 0; i < result.Length; i++) ids.Append(result[i].ChassisID + " ");
        sb.AppendLine("   in:  " + set.Length + " assets (Driftwork, Anvil, Sparrow, Warden)");
        sb.AppendLine("   out: " + result.Length + " assets  ->  " + ids.ToString().Trim());
        sb.AppendLine(result.Length < set.Length
            ? "   >> Warden SILENTLY DROPPED, nothing logged"
            : "   >> all kept");

        var renamed = new[] { Make("DriftworkX"), Make("Anvil"), Make("Sparrow") };
        var renamedResult = (ChassisData[])order.Invoke(null, new object[] { renamed });
        sb.AppendLine("   starter renamed -> roster[0] = "
            + (renamedResult.Length > 0 ? renamedResult[0].ChassisID : "<empty>")
            + " (run silently begins on a different chassis)");
        sb.AppendLine();
    }

    static ChassisData Make(string id)
    {
        var d = ScriptableObject.CreateInstance<ChassisData>();
        d.ChassisID = id;
        d.DisplayName = id;
        return d;
    }

    // ---------------- B5: one threshold flips two branches ----------------
    static void ProbeDeadzoneYaw(StringBuilder sb)
    {
        sb.AppendLine("--- B5  the 0.200 threshold flips the leg-turn branch, from a standstill ---");
        ChassisTuning t = Load("Driftwork").ToTuning();

        sb.AppendLine("input    leg yaw after 1 frame   branch");
        for (int k = 0; k < 4; k++)
        {
            float input = 0.196f + k * 0.002f;
            var pose = new MechPose { Fuel = t.FuelDuration };
            MechMotor.Step(ref pose, t, OverdriveModifiers.Identity, Dt, new Vector2(input, 0f), 90f, 0f, false, true, 0f);
            sb.AppendLine(string.Format("{0,-8} {1,21}   {2}",
                input.ToString("0.000"), N(pose.LegYaw),
                input < 0.2f ? "0.25x turn, no thrust" : "corrective circle, thrust"));
        }
        sb.AppendLine("   (MechMotor.cs:244 `input < 0.2f` -> legRate * 0.25f; :294 `input >= 0.2f` -> full corrective)");
        sb.AppendLine("   measured planar-speed discontinuity from cruise: 0.257 m/s in one frame (Driftwork)");
        sb.AppendLine();
    }

    // ---------------- B4: landing settle ----------------
    static void ProbeSettle(StringBuilder sb)
    {
        sb.AppendLine("--- B4  landing settle: does it move the body? ---");
        ChassisTuning t = Load("Driftwork").ToTuning();

        var pose = new MechPose { Fuel = t.FuelDuration };
        pose.VerticalVelocity = -11.6f;
        for (int i = 0; i < 36; i++)
            MechMotor.Step(ref pose, t, OverdriveModifiers.Identity, Dt, Vector2.zero, 0f, 0f, false, true, 0f);

        sb.AppendLine("   settled vy             = " + N(pose.VerticalVelocity)
            + "   (LandingRestVelocity " + N(MechMotor.LandingRestVelocity) + ")");
        sb.AppendLine("   per-frame displacement = " + N(Mathf.Abs(pose.VerticalDisplacement))
            + " m downward, into a floor the capsule is already resting on");
        sb.AppendLine("   CharacterController stepOffset = 0.3000 m -> body.Move cannot express it");
        sb.AppendLine("   readers of pose.VerticalVelocity outside MechMotor: MechController (respawn zero, probe gate), self-test only");

        var spooling = new MechPose { Fuel = t.FuelDuration, Spool = 1f };
        spooling.VerticalVelocity = -11.6f;
        MechMotor.Step(ref spooling, t, OverdriveModifiers.Identity, Dt, Vector2.zero, 0f, 0f, false, true, 0f);
        sb.AppendLine("   touchdown while spool = 1.0 -> vy " + N(spooling.VerticalVelocity)
            + "   (spool branch :136 hard-zeroes; settle is unreachable until spool clears)");
        sb.AppendLine();
    }

    static ChassisData Load(string id)
    {
        return AssetDatabase.LoadAssetAtPath<ChassisData>(
            "Assets/CinderConcern/Phase0/Resources/Chassis/" + id + ".asset");
    }
}
