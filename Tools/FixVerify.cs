using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using CinderConcern.Phase0;

/// <summary>
/// Reports the current Phase 0 audit state by audit ID, driving the real MechMotor at 60 Hz.
/// Lives outside Assets/ so Unity never imports it.
/// </summary>
public static class FixVerify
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
        if (roster.Count < 3)
            return "FixVerify: expected 3 chassis, found " + roster.Count;

        var sb = new StringBuilder();
        sb.AppendLine("=== PHASE 0 AUDIT STATE ===  dt=1/60, edit mode");
        sb.AppendLine();

        // ---- shipped self-test ----
        List<string> shipped = MechFeelSelfTest.Run(roster);
        sb.AppendLine("SHIPPED SELF-TEST: " + shipped.Count + " failure(s)");
        for (int i = 0; i < shipped.Count && i < 10; i++)
            sb.AppendLine("   ! " + shipped[i]);
        sb.AppendLine();

        // ---- A1 / A2 regression ----
        sb.AppendLine("--- A1 probe-miss teleport (regression) : worst DOWNWARD single-frame dY, 2 s jets ---");
        sb.AppendLine("chassis    probe=-1  probe=0  probe=4.75  probe=80");
        foreach (ChassisData d in roster)
        {
            ChassisTuning t = d.ToTuning();
            sb.AppendLine(string.Format("{0,-10} {1,9} {2,8} {3,11} {4,9}",
                d.ChassisID, N(WorstDown(t, -1f)), N(WorstDown(t, 0f)), N(WorstDown(t, 4.75f)), N(WorstDown(t, 80f))));
        }
        sb.AppendLine();

        sb.AppendLine("--- A2 ledge support (regression) ---");
        sb.AppendLine("IsSupported(true,5m,0)=" + MechMotor.IsSupported(true, 5f, 0f)
            + "  HeightForMotor=" + N(MechMotor.HeightForMotor(MechMotor.IsSupported(true, 5f, 0f), 5f))
            + "  IsSupported(false,5m,0)=" + MechMotor.IsSupported(false, 5f, 0f)
            + "  IsSupported(true,0,2)=" + MechMotor.IsSupported(true, 0f, 2f));
        sb.AppendLine();

        // ---- A4 Anvil pillar ----
        sb.AppendLine("--- A4 Anvil jetting from 5 m pillar (ceiling 3.80) ---");
        Climb(roster[1].ToTuning(), 0f, out float peakA, out float worstA, out float endVyA);
        sb.AppendLine("peak height " + N(peakA) + " m, worst downward dY " + N(worstA) + ", end vy " + N(endVyA));
        sb.AppendLine();

        // ---- B1 / B2 spool-down ----
        sb.AppendLine("--- B1 spool-down on RELEASE / B2 spool-down on FUEL-OUT ---");
        sb.AppendLine("chassis    mode       spool f1   spool f6   clears at (s)   asset (s)   fuel burned   height gained");
        foreach (ChassisData d in roster)
        {
            ChassisTuning t = d.ToTuning();
            SpoolRow(sb, d.ChassisID, t, true);
            SpoolRow(sb, d.ChassisID, t, false);
        }
        sb.AppendLine();

        // ---- B3 air steering ----
        sb.AppendLine("--- B3 airborne steering: peak |v| and time to cross 2 m, no ground ---");
        sb.AppendLine("chassis    air accel (m/s2)   peak |v|   time to 2 m   saturates at MaxSpeed");
        foreach (ChassisData d in roster)
        {
            ChassisTuning t = d.ToTuning();
            var pose = new MechPose { Fuel = t.FuelDuration };
            float dist = 0f, t2 = -1f;
            for (int i = 0; i < 90; i++)
            {
                MechMotor.Step(ref pose, t, OverdriveModifiers.Identity, Dt, new Vector2(1f, 0f), 0f, 0f, false, false, 3f);
                dist += pose.PlanarVelocity.magnitude * Dt;
                if (t2 < 0f && dist >= 2f) t2 = (i + 1) * Dt;
            }
            sb.AppendLine(string.Format("{0,-10} {1,17} {2,10} {3,13}   {4}/{5}",
                d.ChassisID, N(t.LateralThrust * t.AirControlStrength), N(pose.PlanarVelocity.magnitude),
                t2 < 0f ? "never" : N(t2), N(pose.PlanarVelocity.magnitude), N(t.MaxSpeed)));
        }
        sb.AppendLine();

        // ---- B5 deadzone step ----
        sb.AppendLine("--- B5 idle deadzone: |v| step on ONE frame at the 0.20 threshold ---");
        sb.AppendLine("chassis    |v| before   input 0.19 -> |v|   input 0.21 -> |v|   spread");
        foreach (ChassisData d in roster)
        {
            ChassisTuning t = d.ToTuning();
            float below = DeadzoneFrame(t, 0.19f, out float beforeB);
            float above = DeadzoneFrame(t, 0.21f, out float beforeA);
            sb.AppendLine(string.Format("{0,-10} {1,10} {2,18} {3,18} {4,8}",
                d.ChassisID, N(beforeB), N(below), N(above), N(Mathf.Abs(below - above))));
        }
        sb.AppendLine();

        // ---- B10 chassis swap ----
        sb.AppendLine("--- B10 chassis swap carries fuel fraction ---");
        sb.AppendLine("FuelAfterSwap(1.5 of 3.0, -> 4.5) = " + N(MechMotor.FuelAfterSwap(1.5f, 3f, 4.5f)) + "  (expect 2.250)");
        sb.AppendLine("FuelAfterSwap(1.5 of 3.0, -> 2.0) = " + N(MechMotor.FuelAfterSwap(1.5f, 3f, 2f)) + "  (expect 1.000)");
        sb.AppendLine("FuelAfterSwap(0.0 of 3.0, -> 4.5) = " + N(MechMotor.FuelAfterSwap(0f, 3f, 4.5f)) + "  (expect 0.000)");
        sb.AppendLine("FuelAfterSwap(0.0, first apply  -> 3.0) = " + N(MechMotor.FuelAfterSwap(0f, 0f, 3f)) + "  (expect 3.000)");
        float cycle = MechMotor.FuelAfterSwap(MechMotor.FuelAfterSwap(MechMotor.FuelAfterSwap(1.5f, 3f, 2f), 2f, 3f), 3f, 2f);
        sb.AppendLine("three chained swaps from 1.5/3.0       = " + N(cycle) + "  (no free fuel if <= 1.500)");
        sb.AppendLine();

        // ---- flight profile regression ----
        sb.AppendLine("--- FLIGHT PROFILE regression: grounded hover, fuel-limited, peak vs ceiling ---");
        sb.AppendLine("chassis    ceiling   peak height   frames   end vy   spool at end");
        foreach (ChassisData d in roster)
        {
            ChassisTuning t = d.ToTuning();
            Climb(t, 0f, out float peak, out float worst, out float endVy);
            sb.AppendLine(string.Format("{0,-10} {1,8} {2,13} {3,8} {4,9}",
                d.ChassisID, N(t.HoverCeiling), N(peak), "-", N(endVy)));
        }
        sb.AppendLine();

        // ---- static-only items ----
        sb.AppendLine("--- STATIC (not measurable without play mode) ---");
        sb.AppendLine("B4  landing settle: LandingRestVelocity/SettleRate consumed only by MechMotor + self-test.");
        sb.AppendLine("B13 RecoverFromFall resets position, VerticalVelocity, PlanarVelocity only.");
        sb.AppendLine("B6/B7/B8/B9/B11  untouched files (PlaceholderGun, AimCameraRig, Phase0Hud, Phase0Bootstrap.Order, TargetDummy).");

        return sb.ToString();
    }

    static float WorstDown(ChassisTuning t, float probe)
    {
        var pose = new MechPose { Fuel = t.FuelDuration, Spool = 1f };
        float worst = 0f;
        for (int i = 0; i < 120; i++)
        {
            MechMotor.Step(ref pose, t, OverdriveModifiers.Identity, Dt, Vector2.zero, 0f, 0f, true, false, probe);
            if (pose.VerticalDisplacement < worst) worst = pose.VerticalDisplacement;
        }
        return worst;
    }

    /// <summary>Anvil-style pillar climb finished when fuel runs out; reports peak height and worst downward step.</summary>
    static void Climb(ChassisTuning t, float startHeight, out float peak, out float worst, out float endVy)
    {
        var pose = new MechPose { Fuel = t.FuelDuration, Spool = 1f };
        float h = startHeight;
        peak = h;
        worst = 0f;
        for (int i = 0; i < 400 && pose.Fuel > 0.0001f; i++)
        {
            MechMotor.Step(ref pose, t, OverdriveModifiers.Identity, Dt, Vector2.zero, 0f, 0f, true, h <= 0.001f, h);
            float dy = pose.VerticalDisplacement;
            if (dy < worst) worst = dy;
            h += dy;
            if (h > peak) peak = h;
        }
        endVy = pose.VerticalVelocity;
    }

    static void SpoolRow(StringBuilder sb, string id, ChassisTuning t, bool release)
    {
        var pose = new MechPose
        {
            Fuel = release ? t.FuelDuration : 0f,
            Spool = 1f,
        };
        float fuelBefore = pose.Fuel;
        float f1 = -1f, f6 = -1f, clearAt = -1f, heightGained = 0f;
        float h = 2f;
        for (int i = 1; i <= 120; i++)
        {
            MechMotor.Step(ref pose, t, OverdriveModifiers.Identity, Dt, Vector2.zero, 0f, 0f, !release, false, h);
            if (i == 1) f1 = pose.Spool;
            if (i == 6) f6 = pose.Spool;
            heightGained += pose.VerticalDisplacement;
            h += pose.VerticalDisplacement;
            if (clearAt < 0f && pose.Spool <= 0.0001f) clearAt = i * Dt;
            if (clearAt > 0f && i * Dt > clearAt + 0.3001f) break;
        }
        // height gained after the spool clears is gravity-only; report the spool window only
        float tail = heightGained;
        sb.AppendLine(string.Format("{0,-10} {1,-10} {2,9} {3,10} {4,14} {5,11} {6,13} {7,14}",
            id, release ? "release" : "fuel-out", N(f1), N(f6),
            clearAt < 0f ? "never" : N(clearAt), N(t.SpoolDownTime),
            N(Mathf.Abs(pose.Fuel - fuelBefore)), N(tail)));
    }

    /// <summary>One frame at a near-threshold stick value after reaching cruise.</summary>
    static float DeadzoneFrame(ChassisTuning t, float input, out float before)
    {
        var pose = new MechPose { Fuel = t.FuelDuration };
        for (int i = 0; i < 40; i++)
            MechMotor.Step(ref pose, t, OverdriveModifiers.Identity, Dt, new Vector2(1f, 0f), 0f, 0f, false, true, 0f);
        before = pose.PlanarVelocity.magnitude;
        MechMotor.Step(ref pose, t, OverdriveModifiers.Identity, Dt, new Vector2(input, 0f), 0f, 0f, false, true, 0f);
        return pose.PlanarVelocity.magnitude;
    }
}
