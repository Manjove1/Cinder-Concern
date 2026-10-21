using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEditor;
using CinderConcern.Phase0;

/// <summary>
/// Headless deterministic harness for the live Phase 0 motor. Drives the real
/// MechMotor.Step at a fixed 60 Hz. Lives outside Assets/ so Unity never imports it.
/// </summary>
public static class Phase0Sim
{
    const float Dt = 1f / 60f;

    static readonly string[] ChassisPaths =
    {
        "Assets/CinderConcern/Phase0/Resources/Chassis/Driftwork.asset",
        "Assets/CinderConcern/Phase0/Resources/Chassis/Anvil.asset",
        "Assets/CinderConcern/Phase0/Resources/Chassis/Sparrow.asset",
    };

    // MechController overdrive stand-in, verbatim.
    const float OD_LegTurn = 1.6f;
    const float OD_TorsoTurn = 1.4f;
    const float OD_MaxSpeed = 1.15f;
    const float OD_AirControl = 1.25f;

    static string N(float v)
    {
        return v.ToString("0.00");
    }

    // Time / "not reached" formatter.
    static string T(float v)
    {
        return v < 0f ? "never" : v.ToString("0.00");
    }

    static OverdriveModifiers Mods(bool on)
    {
        if (!on)
            return OverdriveModifiers.Identity;

        return new OverdriveModifiers
        {
            LegTurn = OD_LegTurn,
            TorsoTurn = OD_TorsoTurn,
            MaxSpeed = OD_MaxSpeed,
            AirControl = OD_AirControl,
        };
    }

    public static string Execute()
    {
        StringBuilder sb = new StringBuilder();
        List<ChassisData> roster = new List<ChassisData>();

        foreach (string p in ChassisPaths)
        {
            ChassisData d = AssetDatabase.LoadAssetAtPath<ChassisData>(p);
            if (d != null)
                roster.Add(d);
        }

        if (roster.Count == 0)
            return "Phase0Sim: no ChassisData assets found.";

        sb.AppendLine("=== PHASE 0 SYSTEM SIMULATION ===  dt=1/60 (60 Hz), deterministic, editor edit mode");
        sb.AppendLine("Gravity=" + N(MechMotor.Gravity) + " m/s2   LandingRestVelocity=" + N(MechMotor.LandingRestVelocity)
            + "   LandingSettleRate=" + N(MechMotor.LandingSettleRate) + " m/s2   chassis loaded=" + roster.Count);

        sb.AppendLine();
        sb.AppendLine("--- A. TUNING (authored UE cm -> runtime m) ---");
        foreach (ChassisData d in roster)
            AppendTuning(sb, d);

        sb.AppendLine();
        sb.AppendLine("--- B. JUMP JETS: ascent, hover ceiling, fuel-out, landing ---");
        foreach (ChassisData d in roster)
            AppendJet(sb, d);

        sb.AppendLine();
        sb.AppendLine("--- C. LEGS: 90deg strafe command from rest (corrective circle) ---");
        foreach (ChassisData d in roster)
            AppendCircle(sb, d, false);

        sb.AppendLine();
        sb.AppendLine("--- D. LEGS: 180deg reversal from top speed (momentum shed) ---");
        foreach (ChassisData d in roster)
            AppendReversal(sb, d);

        sb.AppendLine();
        sb.AppendLine("--- E. TORSO: 0->90 aim step while grounded, plus idle leg re-align ---");
        foreach (ChassisData d in roster)
            AppendTorso(sb, d, false);

        sb.AppendLine();
        sb.AppendLine("--- F. OVERDRIVE ACTIVE: same 90deg strafe command ---");
        foreach (ChassisData d in roster)
            AppendCircle(sb, d, true);

        foreach (ChassisData d in roster)
            AppendTorso(sb, d, true);

        sb.AppendLine();
        sb.AppendLine("--- G. COMPOSITE: jet + strafe + snap-to-aim, then land ---");
        foreach (ChassisData d in roster)
            AppendComposite(sb, d);

        sb.AppendLine();
        sb.AppendLine("=== END ===");

        string report = sb.ToString();
        Debug.Log(report);
        return report;
    }

    static void AppendTuning(StringBuilder sb, ChassisData d)
    {
        ChassisTuning t = d.ToTuning();
        sb.AppendLine(d.ChassisID
            + "  MaxSpeed=" + d.MaxSpeed + "cm (" + N(t.MaxSpeed) + "m/s)"
            + "  Accel=" + d.Acceleration + "cm/s2 (" + N(t.Acceleration) + "m/s2)"
            + "  LegTurn=" + N(t.LegTurnRate) + "deg/s"
            + "  TorsoTurn=" + N(t.TorsoTurnRate) + "deg/s");
        sb.AppendLine("    correct=" + N(t.CorrectiveStrength)
            + "  alignThresh=" + N(t.AlignmentThreshold) + "deg"
            + "  retention=" + N(t.MomentumRetention)
            + "  pivotAssist=" + N(t.LowSpeedPivotAssist)
            + "  fuel=" + N(t.FuelDuration) + "s"
            + "  refill=" + N(t.RefillTime) + "s"
            + "  spool=" + N(t.SpoolUpTime) + "s");
        sb.AppendLine("    thrust=" + N(t.VerticalThrust) + "m/s2  lateral=" + N(t.LateralThrust)
            + "m/s2  ceiling=" + N(t.HoverCeiling) + "m  airCtl=" + N(t.AirControlStrength)
            + "  netLiftAccel=" + N(t.VerticalThrust - MechMotor.Gravity) + "m/s2"
            + "  predictedPeakClimb=" + N(Mathf.Sqrt(2f * MechMotor.Gravity * t.HoverCeiling)) + "m/s");
    }

    static void AppendJet(StringBuilder sb, ChassisData d)
    {
        ChassisTuning t = d.ToTuning();
        OverdriveModifiers id = OverdriveModifiers.Identity;
        MechPose pose = new MechPose();
        pose.Fuel = t.FuelDuration;

        float h = 0f;
        float tLiftoff = -1f, t1m = -1f, tCeil = -1f, tFuelOut = -1f, tTouch = -1f, tSettle = -1f;
        float peakVy = 0f, peakVyT = 0f, maxH = 0f, impactVy = 0f;
        int backstops = 0, sinkFrames = 0, ceilingFrames = 0;
        bool released = false;

        for (int i = 0; i < 60 * 30; i++)
        {
            float time = i * Dt;
            bool grounded = h <= 0.001f && pose.VerticalVelocity <= 0.25f;
            bool jets = !released;
            float prevVy = pose.VerticalVelocity;
            float prevH = h;

            MechMotor.Step(ref pose, ref t, ref id, Dt, Vector2.zero, 0f, 0f, jets, grounded, h);

            float vy = pose.VerticalVelocity;
            h += pose.VerticalDisplacement;
            if (h < 0f)
                h = 0f;

            if (tLiftoff < 0f && h > 0.02f)
                tLiftoff = time;
            if (t1m < 0f && h >= 1f)
                t1m = time;
            if (vy > peakVy)
            {
                peakVy = vy;
                peakVyT = time;
            }
            if (h > maxH)
                maxH = h;
            if (tCeil < 0f && h >= t.HoverCeiling - 0.01f)
                tCeil = time;

            if (jets && h > 0.2f && vy < -0.001f)
                sinkFrames++;
            if (jets && h >= t.HoverCeiling - 0.02f)
                ceilingFrames++;
            if (jets && prevVy > 0.01f && vy <= 0.001f && h >= t.HoverCeiling - 0.02f)
                backstops++;

            if (!released && pose.Fuel <= 0.0001f)
            {
                released = true;
                tFuelOut = time;
            }

            if (released && tTouch < 0f && h <= 0.001f && prevH > 0f)
            {
                tTouch = time;
                impactVy = vy;
            }

            if (tTouch > 0f && tSettle < 0f && Mathf.Abs(vy - MechMotor.LandingRestVelocity) < 0.01f)
                tSettle = time;
        }

        float fallTime = (tTouch > 0f && tFuelOut > 0f) ? tTouch - tFuelOut : -1f;
        float settleTime = (tSettle > 0f && tTouch > 0f) ? tSettle - tTouch : -1f;

        sb.AppendLine(d.ChassisID
            + "  liftoff=" + T(tLiftoff) + "s  1m=" + T(t1m) + "s  ceiling=" + T(tCeil)
            + "s  holdAtCeiling=" + N(ceilingFrames * Dt) + "s  apex=" + N(maxH) + "m (limit " + N(t.HoverCeiling) + "m)");
        sb.AppendLine("    peakClimb=" + N(peakVy) + "m/s@" + T(peakVyT)
            + "s  fuelOut=" + T(tFuelOut) + "s  backstopFirings=" + backstops
            + "  sinkFramesWhileJetting=" + sinkFrames
            + "  brakeSpeedAt1mBelowCeiling=" + N(MechMotor.CeilingBrakeSpeed(t.HoverCeiling - 1f, t.HoverCeiling)) + "m/s");
        sb.AppendLine("    touchdown=" + T(tTouch) + "s  fallFromFuelOut=" + T(fallTime)
            + "s  impactVy=" + N(impactVy) + "m/s  settleToRest=" + T(settleTime));
    }

    static void AppendCircle(StringBuilder sb, ChassisData d, bool overdrive)
    {
        ChassisTuning t = d.ToTuning();
        OverdriveModifiers od = Mods(overdrive);
        MechPose pose = new MechPose();
        pose.Fuel = t.FuelDuration;

        float h = 0f;
        float path = 0f, pathAtExit = -1f, tExit = -1f, tTop = -1f, tHalf = -1f;
        float peakLegRate = 0f;
        float maxSpeed = t.MaxSpeed * od.MaxSpeed;
        Vector2 move = new Vector2(1f, 0f);
        bool everCorrective = false;

        for (int i = 0; i < 60 * 4; i++)
        {
            float time = i * Dt;
            bool grounded = h <= 0.001f && pose.VerticalVelocity <= 0.25f;
            float legBefore = pose.LegYaw;
            float speedBefore = pose.PlanarVelocity.magnitude;

            MechMotor.Step(ref pose, ref t, ref od, Dt, move, 0f, 0f, false, grounded, 0f);

            path += pose.PlanarVelocity.magnitude * Dt;
            float legRate = Mathf.Abs(Mathf.DeltaAngle(legBefore, pose.LegYaw)) / Dt;
            if (legRate > peakLegRate)
                peakLegRate = legRate;

            float gap = Mathf.Abs(Mathf.DeltaAngle(pose.LegYaw, 90f));
            if (gap > t.AlignmentThreshold)
                everCorrective = true;
            else if (pathAtExit < 0f)
            {
                pathAtExit = path;
                tExit = time;
            }

            if (tHalf < 0f && pose.PlanarVelocity.magnitude >= maxSpeed * 0.5f)
                tHalf = time;
            if (tTop < 0f && pose.PlanarVelocity.magnitude >= maxSpeed * 0.97f)
                tTop = time;

            if (speedBefore == 0f && time > 0f)
            {
                // no-op guard, keeps speedBefore referenced
            }
        }

        sb.AppendLine(d.ChassisID + (overdrive ? " [OVERDRIVE]" : "")
            + "  topSpeed=" + N(pose.PlanarVelocity.magnitude) + "m/s (max " + N(maxSpeed) + "m/s)"
            + "  50%max=" + T(tHalf) + "s  97%max=" + T(tTop) + "s");
        sb.AppendLine("    correctiveEngaged=" + (everCorrective ? "yes" : "no")
            + "  circleExit=" + T(tExit) + "s  pathInsideCircle=" + (pathAtExit < 0f ? "never" : N(pathAtExit)) + "m"
            + "  peakLegRate=" + N(peakLegRate) + "deg/s (base " + N(t.LegTurnRate * od.LegTurn) + "x" + N(t.LowSpeedPivotAssist) + " assist)");
        sb.AppendLine("    finalLegYaw=" + N(pose.LegYaw) + "deg (command 90deg)  finalGap=" + N(Mathf.Abs(Mathf.DeltaAngle(pose.LegYaw, 90f))) + "deg");
    }

    static void AppendReversal(StringBuilder sb, ChassisData d)
    {
        ChassisTuning t = d.ToTuning();
        OverdriveModifiers id = OverdriveModifiers.Identity;
        MechPose pose = new MechPose();
        pose.Fuel = t.FuelDuration;

        float h = 0f;
        Vector3 pos = Vector3.zero;
        Vector2 forward = new Vector2(1f, 0f);
        Vector2 back = new Vector2(-1f, 0f);

        for (int i = 0; i < 60 * 4; i++)
        {
            MechMotor.Step(ref pose, ref t, ref id, Dt, forward, 0f, 0f, false, true, 0f);
            pos += pose.PlanarVelocity * Dt;
        }

        float speedBefore = pose.PlanarVelocity.magnitude;
        float legBefore = pose.LegYaw;
        float skid = 0f, minSpeed = speedBefore, tFlip = -1f, tAligned = -1f, peakLegRate = 0f;

        for (int i = 0; i < 60 * 3; i++)
        {
            float time = i * Dt;
            float x0 = pos.x;
            float legBeforeStep = pose.LegYaw;
            float speedBeforeStep = pose.PlanarVelocity.magnitude;

            MechMotor.Step(ref pose, ref t, ref id, Dt, back, 0f, 0f, false, true, 0f);
            pos += pose.PlanarVelocity * Dt;

            float legRate = Mathf.Abs(Mathf.DeltaAngle(legBeforeStep, pose.LegYaw)) / Dt;
            if (legRate > peakLegRate)
                peakLegRate = legRate;

            if (tFlip < 0f)
                skid += Mathf.Max(0f, pos.x - x0);
            if (tFlip < 0f && pose.PlanarVelocity.x <= 0f)
                tFlip = time;
            if (tAligned < 0f && Mathf.Abs(Mathf.DeltaAngle(pose.LegYaw, -90f)) <= t.AlignmentThreshold)
                tAligned = time;

            float s = pose.PlanarVelocity.magnitude;
            if (s < minSpeed)
                minSpeed = s;
            if (speedBeforeStep == 0f && time > 0f)
            {
                // no-op guard
            }
        }

        sb.AppendLine(d.ChassisID
            + "  speedBeforeFlip=" + N(speedBefore) + "m/s  legBeforeFlip=" + N(legBefore) + "deg"
            + "  skidAfterFlip=" + N(skid) + "m  timeToReverse=" + T(tFlip)
            + "s  circleExit=" + T(tAligned) + "s  peakLegRate=" + N(peakLegRate) + "deg/s");
        sb.AppendLine("    minSpeedDuringTurn=" + N(minSpeed) + "m/s  speedAfter3s=" + N(pose.PlanarVelocity.magnitude)
            + "m/s  finalLegYaw=" + N(pose.LegYaw) + "deg (command -90deg)");
    }

    static void AppendTorso(StringBuilder sb, ChassisData d, bool overdrive)
    {
        ChassisTuning t = d.ToTuning();
        OverdriveModifiers od = Mods(overdrive);
        MechPose pose = new MechPose();
        pose.Fuel = t.FuelDuration;

        float torsoT = -1f, legT = -1f;

        for (int i = 0; i < 60 * 10; i++)
        {
            float time = i * Dt;
            MechMotor.Step(ref pose, ref t, ref od, Dt, Vector2.zero, 90f, 0f, false, true, 0f);

            if (torsoT < 0f && Mathf.Abs(Mathf.DeltaAngle(pose.TorsoYaw, 90f)) < 1f)
                torsoT = time;
            if (legT < 0f && Mathf.Abs(Mathf.DeltaAngle(pose.LegYaw, 90f)) < 1f)
                legT = time;
        }

        float torsoRate = t.TorsoTurnRate * od.TorsoTurn;
        float idleLegRate = t.LegTurnRate * od.LegTurn * 0.25f;

        sb.AppendLine(d.ChassisID + (overdrive ? " [OVERDRIVE]" : "")
            + "  torso 0->89deg in " + T(torsoT) + "s  (analytic " + N(89f / torsoRate) + "s @ " + N(torsoRate) + "deg/s)"
            + "  idle legs 0->89deg in " + T(legT) + "s  (analytic " + N(89f / idleLegRate) + "s @ " + N(idleLegRate) + "deg/s)");
    }

    static void AppendComposite(StringBuilder sb, ChassisData d)
    {
        ChassisTuning t = d.ToTuning();
        OverdriveModifiers id = OverdriveModifiers.Identity;
        MechPose pose = new MechPose();
        pose.Fuel = t.FuelDuration;

        float h = 0f;
        Vector3 pos = Vector3.zero;
        float aim = 45f;
        Vector2 move = new Vector2(1f, 0f);
        float maxH = 0f, maxHT = -1f, tTop = -1f, impactVy = 0f, tTouch = -1f;
        float legAtApex = 0f, spoolAtApex = 0f, path = 0f, drainAtApex = 0f;
        bool released = false;

        for (int i = 0; i < 60 * 6; i++)
        {
            float time = i * Dt;
            bool jets = time >= 0.25f && time < 2.25f;
            if (time >= 2.25f)
                released = true;

            bool grounded = h <= 0.001f && pose.VerticalVelocity <= 0.25f;
            Vector2 stick = time < 2.45f ? move : Vector2.zero;

            MechMotor.Step(ref pose, ref t, ref id, Dt, stick, aim, 0f, jets, grounded, h);

            pos += pose.PlanarVelocity * Dt;
            path += pose.PlanarVelocity.magnitude * Dt;
            h += pose.VerticalDisplacement;
            if (h < 0f)
                h = 0f;

            if (h > maxH)
            {
                maxH = h;
                maxHT = time;
                legAtApex = pose.LegYaw;
                spoolAtApex = pose.Spool;
                drainAtApex = pose.Fuel;
            }

            if (tTop < 0f && pose.PlanarVelocity.magnitude >= t.MaxSpeed * 0.97f)
                tTop = time;

            if (released && tTouch < 0f && h <= 0.001f)
            {
                tTouch = time;
                impactVy = pose.VerticalVelocity;
            }
        }

        sb.AppendLine(d.ChassisID + "  apex=" + N(maxH) + "m@" + T(maxHT)
            + "s  legYawAtApex=" + N(legAtApex) + "deg (aim 45)  spoolAtApex=" + N(spoolAtApex)
            + "  fuelAtApex=" + N(drainAtApex) + "s");
        sb.AppendLine("    planarOffset=" + N(pos.magnitude) + "m (x=" + N(pos.x) + " z=" + N(pos.z)
            + ")  pathLength=" + N(path) + "m  topSpeed=" + N(pose.PlanarVelocity.magnitude) + "m/s@" + T(tTop) + "s");
        sb.AppendLine("    touchdown=" + T(tTouch) + "s  impactVy=" + N(impactVy)
            + "m/s  finalHeight=" + N(h) + "m  finalSpool=" + N(pose.Spool) + "  fuelRemaining=" + N(pose.Fuel) + "s");
    }
}
