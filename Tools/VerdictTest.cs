using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEditor;
using CinderConcern.Phase0;

/// <summary>
/// Tests the post-verdict fixes against the four defects reported in the Phase 0 verdict.
/// Drives the real MechMotor.Step at a fixed 60 Hz. Lives outside Assets/ so Unity never imports it.
/// </summary>
public static class VerdictTest
{
    const float Dt = 1f / 60f;

    static readonly string[] Paths =
    {
        "Assets/CinderConcern/Phase0/Resources/Chassis/Driftwork.asset",
        "Assets/CinderConcern/Phase0/Resources/Chassis/Anvil.asset",
        "Assets/CinderConcern/Phase0/Resources/Chassis/Sparrow.asset",
    };

    static string N(float v) { return v.ToString("0.00"); }

    public static string Execute()
    {
        var roster = new List<ChassisData>();
        foreach (string p in Paths)
        {
            ChassisData d = AssetDatabase.LoadAssetAtPath<ChassisData>(p);
            if (d != null) roster.Add(d);
        }
        if (roster.Count < 3)
            return "VerdictTest: expected 3 chassis, found " + roster.Count;

        var sb = new StringBuilder();
        sb.AppendLine("=== FIX VALIDATION vs PRIOR VERDICT ===  dt=1/60, editor edit mode");

        List<string> shipped = MechFeelSelfTest.Run(roster);
        sb.AppendLine("Shipped self-test: " + shipped.Count + " failure(s)");
        for (int i = 0; i < shipped.Count && i < 6; i++)
            sb.AppendLine("   ! " + shipped[i]);

        // ---------------- V1: turn bleed (verdict defect #1) ----------------
        sb.AppendLine();
        sb.AppendLine("--- V1  TURN BLEED  (defect #1: 'turning is free at top speed') ---");
        sb.AppendLine("chassis     max    min   drop  max*(1-ret)  biggest 1-frame drop  frame@min");
        foreach (ChassisData d in roster)
        {
            Reversal r = MeasureReversal(d.ToTuning());
            sb.AppendLine(string.Format("{0,-10} {1,5} {2,6} {3,6} {4,11} {5,19} {6,9}",
                d.ChassisID, N(r.Max), N(r.Min), N(r.Drop),
                N(r.Max * (1f - Mathf.Clamp01(r.Retention))),
                N(r.BiggestFrameDrop), r.FrameAtMin));
        }

        // ---------------- V2: aim-only speed cost (possible new regression) ----------------
        sb.AppendLine();
        sb.AppendLine("--- V2  AIM SWEEP: holding W, stick unchanged, only the reticle moves ---");
        sb.AppendLine("chassis    top   min@180-sweep  drop   biggest 1-frame drop  min@90-flick");
        foreach (ChassisData d in roster)
        {
            ChassisTuning t = d.ToTuning();
            Sweep slow = MeasureAimSweep(t, 180f, 30);
            Sweep flick = MeasureAimSweep(t, 90f, 1);
            sb.AppendLine(string.Format("{0,-10} {1,5} {2,13} {3,6} {4,19} {5,13}",
                d.ChassisID, N(slow.Top), N(slow.Min), N(slow.Top - slow.Min),
                N(slow.BiggestFrameDrop), N(flick.Min)));
        }

        // ---------------- V3: spool down + fuel-out cliff (defect #2) ----------------
        sb.AppendLine();
        sb.AppendLine("--- V3  VERTICAL SHUTOFF  (defect #2: 'spool hard-cuts') ---");
        sb.AppendLine("chassis   spool@hover  spool next frame  dVy powered  dVy released  gravity*dt   dVy last powered  dVy first unpowered");
        foreach (ChassisData d in roster)
        {
            SpoolTest s = MeasureSpool(d.ToTuning());
            sb.AppendLine(string.Format("{0,-10} {1,11} {2,16} {3,12} {4,13} {5,12} {6,17} {7,21}",
                d.ChassisID, N(s.SpoolHover), N(s.SpoolAfterRelease), N(s.DvPowered),
                N(s.DvRelease), N(s.GravityStep), N(s.DvLastPowered), N(s.DvFirstUnpowered)));
        }

        // ---------------- V4: air steering authority (defect #3) ----------------
        sb.AppendLine();
        sb.AppendLine("--- V4  AIR STEERING  (defect #3: 'Anvil has essentially no air steering') ---");
        sb.AppendLine("chassis    expected air accel  achieved  lateral m in 1.5 s  time to cross 2 m");
        foreach (ChassisData d in roster)
        {
            Air a = MeasureAir(d.ToTuning());
            sb.AppendLine(string.Format("{0,-10} {1,19} {2,9} {3,19} {4,17}",
                d.ChassisID, N(a.Expected), N(a.Achieved), N(a.Distance1500),
                a.Time2m < 0f ? "never" : N(a.Time2m)));
        }

        // ---------------- V5: self-test sensitivity (defect #4) ----------------
        sb.AppendLine();
        sb.AppendLine("--- V5  SELF-TEST SENSITIVITY  (defect #4: 'asserts on literals, not assets') ---");
        sb.AppendLine("clean clones                     : " + Faults(roster, -1) + " failure(s)");
        sb.AppendLine("Anvil MomentumRetention -> 0.95  : " + Faults(roster, 0) + " failure(s)  " + FirstFault(roster, 0));
        sb.AppendLine("Anvil JumpJetVerticalThrust->4000: " + Faults(roster, 1) + " failure(s)  " + FirstFault(roster, 1));
        sb.AppendLine("Driftwork JumpJetVert.Thrust->1000: " + Faults(roster, 2) + " failure(s)  " + FirstFault(roster, 2));

        return sb.ToString();
    }

    // ============================ V1 ============================

    struct Reversal
    {
        public float Max, Min, Drop, Retention, BiggestFrameDrop;
        public int FrameAtMin;
    }

    static Reversal MeasureReversal(ChassisTuning t)
    {
        OverdriveModifiers id = OverdriveModifiers.Identity;
        var pose = new MechPose { Fuel = t.FuelDuration };
        for (int i = 0; i < 240; i++)
            MechMotor.Step(ref pose, t, id, Dt, new Vector2(1f, 0f), 0f, 0f, false, true, 0f);

        float prev = pose.PlanarVelocity.magnitude;
        var r = new Reversal { Max = prev, Min = prev, Retention = t.MomentumRetention, FrameAtMin = -1 };
        for (int i = 0; i < 180; i++)
        {
            MechMotor.Step(ref pose, t, id, Dt, new Vector2(-1f, 0f), 0f, 0f, false, true, 0f);
            float s = pose.PlanarVelocity.magnitude;
            float d = prev - s;
            if (d > r.BiggestFrameDrop) r.BiggestFrameDrop = d;
            if (s < r.Min) { r.Min = s; r.FrameAtMin = i; }
            prev = s;
        }
        r.Drop = r.Max - r.Min;
        return r;
    }

    // ============================ V2 ============================

    struct Sweep
    {
        public float Top, Min, BiggestFrameDrop;
    }

    static Sweep MeasureAimSweep(ChassisTuning t, float sweepDegrees, int frames)
    {
        OverdriveModifiers id = OverdriveModifiers.Identity;
        var pose = new MechPose { Fuel = t.FuelDuration };
        for (int i = 0; i < 240; i++)
            MechMotor.Step(ref pose, t, id, Dt, new Vector2(0f, 1f), 0f, 0f, false, true, 0f);

        float prev = pose.PlanarVelocity.magnitude;
        var r = new Sweep { Top = prev, Min = prev };
        for (int i = 0; i < frames; i++)
        {
            float aim = sweepDegrees * (i + 1) / frames;
            MechMotor.Step(ref pose, t, id, Dt, new Vector2(0f, 1f), aim, 0f, false, true, 0f);
            float s = pose.PlanarVelocity.magnitude;
            if (prev - s > r.BiggestFrameDrop) r.BiggestFrameDrop = prev - s;
            if (s < r.Min) r.Min = s;
            prev = s;
        }
        return r;
    }

    // ============================ V3 ============================

    struct SpoolTest
    {
        public float SpoolHover, SpoolAfterRelease, DvPowered, DvRelease, GravityStep;
        public float DvLastPowered, DvFirstUnpowered;
    }

    static SpoolTest MeasureSpool(ChassisTuning t)
    {
        OverdriveModifiers id = OverdriveModifiers.Identity;
        var r = new SpoolTest { GravityStep = -MechMotor.Gravity * Dt };

        var pose = new MechPose { Fuel = t.FuelDuration, Spool = 1f };
        float h = t.HoverCeiling;

        float before = pose.VerticalVelocity;
        MechMotor.Step(ref pose, t, id, Dt, Vector2.zero, 0f, 0f, true, false, h);
        r.SpoolHover = pose.Spool;
        r.DvPowered = pose.VerticalVelocity - before;

        before = pose.VerticalVelocity;
        MechMotor.Step(ref pose, t, id, Dt, Vector2.zero, 0f, 0f, false, false, h);
        r.SpoolAfterRelease = pose.Spool;
        r.DvRelease = pose.VerticalVelocity - before;

        var p2 = new MechPose { Fuel = t.FuelDuration };
        float height = 0f;
        for (int i = 0; i < 2000; i++)
        {
            float vy0 = p2.VerticalVelocity;
            bool grounded = height <= 0.001f && vy0 <= 0.25f;
            MechMotor.Step(ref p2, t, id, Dt, Vector2.zero, 0f, 0f, true, grounded, height);
            height += p2.VerticalDisplacement;
            if (height < 0f) height = 0f;

            if (p2.Fuel <= 0.0001f)
            {
                r.DvLastPowered = p2.VerticalVelocity - vy0;
                float vy1 = p2.VerticalVelocity;
                MechMotor.Step(ref p2, t, id, Dt, Vector2.zero, 0f, 0f, true, false, height);
                r.DvFirstUnpowered = p2.VerticalVelocity - vy1;
                break;
            }
        }
        return r;
    }

    // ============================ V4 ============================

    struct Air
    {
        public float Expected, Achieved, Distance1500, Time2m;
    }

    static Air MeasureAir(ChassisTuning t)
    {
        OverdriveModifiers id = OverdriveModifiers.Identity;
        var pose = new MechPose { Fuel = t.FuelDuration };
        float dist = 0f, time2 = -1f;
        for (int i = 0; i < 90; i++)
        {
            MechMotor.Step(ref pose, t, id, Dt, new Vector2(1f, 0f), 0f, 0f, false, false, 3f);
            float s = pose.PlanarVelocity.magnitude;
            dist += s * Dt;
            if (time2 < 0f && dist >= 2f) time2 = (i + 1) * Dt;
        }
        return new Air
        {
            Expected = t.LateralThrust * t.AirControlStrength,
            Achieved = pose.PlanarVelocity.magnitude,
            Distance1500 = dist,
            Time2m = time2,
        };
    }

    // ============================ V5 ============================

    static ChassisData Clone(ChassisData s)
    {
        ChassisData c = ScriptableObject.CreateInstance<ChassisData>();
        c.DisplayName = s.DisplayName;
        c.ChassisID = s.ChassisID;
        c.WeightClass = s.WeightClass;
        c.MaxSpeed = s.MaxSpeed;
        c.ReverseSpeedScale = s.ReverseSpeedScale;
        c.Acceleration = s.Acceleration;
        c.LegTurnRate = s.LegTurnRate;
        c.CorrectiveStrength = s.CorrectiveStrength;
        c.AlignmentThreshold = s.AlignmentThreshold;
        c.MomentumRetention = s.MomentumRetention;
        c.MomentumBleedRate = s.MomentumBleedRate;
        c.LowSpeedPivotAssist = s.LowSpeedPivotAssist;
        c.TorsoTurnRate = s.TorsoTurnRate;
        c.JumpJetFuelDuration = s.JumpJetFuelDuration;
        c.JumpJetRefillTime = s.JumpJetRefillTime;
        c.JumpJetSpoolUpTime = s.JumpJetSpoolUpTime;
        c.JumpJetSpoolDownTime = s.JumpJetSpoolDownTime;
        c.JumpJetVerticalThrust = s.JumpJetVerticalThrust;
        c.JumpJetLateralThrust = s.JumpJetLateralThrust;
        c.JumpJetHoverCeiling = s.JumpJetHoverCeiling;
        c.JumpJetAirControlStrength = s.JumpJetAirControlStrength;
        c.HardpointCount = s.HardpointCount;
        return c;
    }

    static List<ChassisData> ClonedRoster(IList<ChassisData> source, int fault)
    {
        var list = new List<ChassisData>();
        for (int i = 0; i < source.Count; i++)
            list.Add(Clone(source[i]));

        for (int i = 0; i < list.Count; i++)
        {
            ChassisData c = list[i];
            if (fault == 0 && c.ChassisID == "Anvil") c.MomentumRetention = 0.95f;
            if (fault == 1 && c.ChassisID == "Anvil") c.JumpJetVerticalThrust = 4000f;
            if (fault == 2 && c.ChassisID == "Driftwork") c.JumpJetVerticalThrust = 1000f;
        }
        return list;
    }

    static int Faults(IList<ChassisData> source, int fault)
    {
        List<ChassisData> roster = ClonedRoster(source, fault);
        int count = MechFeelSelfTest.Run(roster).Count;
        for (int i = 0; i < roster.Count; i++)
            UnityEngine.Object.DestroyImmediate(roster[i]);
        return count;
    }

    static string FirstFault(IList<ChassisData> source, int fault)
    {
        List<ChassisData> roster = ClonedRoster(source, fault);
        List<string> failures = MechFeelSelfTest.Run(roster);
        string first = failures.Count > 0 ? failures[0] : "(none)";
        for (int i = 0; i < roster.Count; i++)
            UnityEngine.Object.DestroyImmediate(roster[i]);
        return first;
    }
}
