using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using CinderConcern.Phase0;

/// <summary>
/// Phase 0 acceptance run against the agent-verifiable criteria in GDD section 3,
/// plus the machine-checkable behaviours locked in section 1.
/// </summary>
public static class Phase0Acceptance
{
    const float Dt = 1f / 60f;
    static readonly List<string> Fails = new List<string>();
    static readonly List<string> Unverifiable = new List<string>();
    static readonly List<string> Statics = new List<string>();
    static int passes;

    /// Recorded from reading the source, not executed. Counted separately so the tally stays honest.
    static void Static(string label, string where)
    {
        Statics.Add(label + "  (" + where + ")");
    }

    static string N(float v) { return v.ToString("0.000"); }

    static void Check(bool ok, string label, string detail)
    {
        if (ok) { passes++; }
        else Fails.Add(label + "  [" + detail + "]");
    }

    static ChassisData Load(string id)
    {
        return AssetDatabase.LoadAssetAtPath<ChassisData>(
            "Assets/CinderConcern/Phase0/Resources/Chassis/" + id + ".asset");
    }

    public static string Execute()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== PHASE 0 ACCEPTANCE ===  dt=1/60, edit mode, GDD section 3 + section 1");

        var roster = new List<ChassisData>();
        foreach (string id in new[] { "Driftwork", "Anvil", "Sparrow" })
        {
            ChassisData d = Load(id);
            if (d != null) roster.Add(d);
        }
        Check(roster.Count == 3, "§3.8 three chassis assets exist", "found " + roster.Count);
        sb.AppendLine();

        Section3(sb, roster);
        Section1(sb, roster);

        sb.AppendLine("=== RESULT ===");
        sb.AppendLine("PASS " + passes + " (executed)   FAIL " + Fails.Count
            + "   STATIC " + Statics.Count + " (read from source)   UNVERIFIABLE " + Unverifiable.Count);
        sb.AppendLine();
        sb.AppendLine("STATIC-ONLY");
        for (int i = 0; i < Statics.Count; i++) sb.AppendLine("  - " + Statics[i]);
        if (Fails.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("FAILURES");
        }
        if (Fails.Count > 0)
        {
            for (int i = 0; i < Fails.Count; i++) sb.AppendLine("  x " + Fails[i]);
        }
        if (Unverifiable.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("NEEDS PLAY MODE / HUMAN");
            for (int i = 0; i < Unverifiable.Count; i++) sb.AppendLine("  ? " + Unverifiable[i]);
        }
        return sb.ToString();
    }

    // =================== SECTION 3 ===================
    static void Section3(StringBuilder sb, List<ChassisData> roster)
    {
        sb.AppendLine("--- §3 ACCEPTANCE (agent-verifiable) ---");

        // 1. All Section 1 systems present -> required ChassisData fields
        string[] required =
        {
            "DisplayName", "ChassisID", "WeightClass",
            "MaxSpeed", "Acceleration", "LegTurnRate", "CorrectiveStrength", "AlignmentThreshold",
            "MomentumRetention", "MomentumBleedRate", "LowSpeedPivotAssist",
            "TorsoTurnRate",
            "JumpFuelDuration", "JumpRefillTime", "JumpSpoolUpTime", "JumpSpoolDownTime",
            "JumpVerticalThrust", "JumpLateralThrust", "JumpHoverCeiling", "JumpAirControlStrength",
            "MechMeshPrefab", "HardpointCount",
        };
        var fields = typeof(ChassisData).GetFields(BindingFlags.Public | BindingFlags.Instance);
        var names = new HashSet<string>();
        for (int i = 0; i < fields.Length; i++) names.Add(fields[i].Name);

        var missing = new List<string>();
        var renamed = new List<string>();
        for (int i = 0; i < required.Length; i++)
        {
            if (names.Contains(required[i])) continue;
            if (names.Contains("JumpJet" + required[i].Substring(4)))
            {
                renamed.Add(required[i] + "->JumpJet" + required[i].Substring(4));
                continue;
            }
            missing.Add(required[i]);
        }
        Check(missing.Count == 0, "§3.1/§1.5 every required ChassisData field exists", "missing " + string.Join(", ", missing));
        sb.AppendLine("     renamed vs doc: " + (renamed.Count == 0 ? "none" : string.Join(", ", renamed)));

        // 2. ChassisData drives the values -> same input, distinct outcome per chassis
        var capsule = new StringBuilder();
        foreach (ChassisData d in roster)
        {
            ChassisTuning t = d.ToTuning();
            var p = new MechPose { Fuel = t.FuelDuration };
            for (int i = 0; i < 240; i++)
                MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, new Vector2(0f, 1f), 0f, 0f, false, true, 0f);
            float reached = p.PlanarVelocity.magnitude;
            capsule.Append(d.ChassisID + "=" + N(reached) + "/" + N(t.MaxSpeed) + " ");
            Check(Mathf.Abs(reached - t.MaxSpeed) < 0.05f,
                "§3.2 ChassisData MaxSpeed drives cruise speed", d.ChassisID + " " + N(reached) + " vs " + N(t.MaxSpeed));
        }
        sb.AppendLine("     cruise reached/asset: " + capsule.ToString().Trim());

        // 3. runtime swap
        MethodInfo apply = typeof(MechController).GetMethod("ApplyChassisData", new[] { typeof(ChassisData) });
        Check(apply != null, "§3.3 ApplyChassisData(ChassisData) public", apply == null ? "not found" : "present");
        Check(Mathf.Abs(MechMotor.FuelAfterSwap(1.5f, 3f, 4.5f) - 2.25f) < 0.001f,
            "§3.3 swap carries fuel fraction, no free tank", N(MechMotor.FuelAfterSwap(1.5f, 3f, 4.5f)));
        Unverifiable.Add("§3.3 in-scene apply on a live CharacterController");

        // 4. dual input schemes
        var asset = Resources.Load<InputActionAsset>("MechControls");
        Check(asset != null, "§3.1 input asset loads", asset == null ? "Resources/MechControls missing" : "ok");
        if (asset != null)
        {
            Check(asset.controlSchemes.Count == 2, "§3.1 two control schemes", asset.controlSchemes.Count + " schemes");
            var map = asset.actionMaps[0];
            Check(map.name == "Mech", "§2 single map named Mech", map.name);
            var kb = new StringBuilder();
            var gp = new StringBuilder();
            for (int i = 0; i < map.actions.Count; i++)
            {
                var a = map.actions[i];
                bool inKb = false, inGp = false;
                for (int b = 0; b < a.bindings.Count; b++)
                {
                    string g = a.bindings[b].groups;
                    if (g != null && g.Contains("Keyboard&Mouse")) inKb = true;
                    if (g != null && g.Contains("Gamepad")) inGp = true;
                }
                if (!inKb) kb.Append(a.name + " ");
                if (!inGp) gp.Append(a.name + " ");
            }
            Check(kb.Length == 0, "§3.1 every action bound on Keyboard&Mouse", kb.ToString().Trim());
            Check(gp.Length == 0, "§3.1 every action bound on Gamepad", gp.ToString().Trim());
        }

        // 5. muzzle parented to torso
        Unverifiable.Add("§3.9 fire origin on the torso muzzle (Phase0Bootstrap parents Muzzle under Torso)");

        // 6. Overdrive multipliers
        OverdriveMultipliers(sb, roster);

        // 7. pitch limits
        Static("§3.1 pitch clamp -45/+70 on every frame", "MechController.cs:121, defaults :19-20");

        // 8. self-test gated
        Static("§2 self-test gated out of player builds", "Phase0Bootstrap.cs:20 #if UNITY_EDITOR");

        // arena / kill plane
        Static("§3.9 arena, target dummy, kill plane", "Phase0Bootstrap.cs:56 BuildArena, MechController.cs:258 RecoverFromFall");
        sb.AppendLine();
    }

    static void OverdriveMultipliers(StringBuilder sb, List<ChassisData> roster)
    {
        var on = OverdriveModifiers.Identity;
        on.LegTurn = 1.6f; on.TorsoTurn = 1.4f; on.MaxSpeed = 1.15f; on.AirControl = 1.25f;

        sb.AppendLine("     overdrive: chassis    maxSpeed x   legTurn x   torsoTurn x   airControl x");
        bool ok = true;
        foreach (ChassisData d in roster)
        {
            ChassisTuning t = d.ToTuning();
            float baseMax = Cruise(t, OverdriveModifiers.Identity);
            float odMax = Cruise(t, on);
            float speedRatio = odMax / baseMax;

            float legBase = LegRate(t, OverdriveModifiers.Identity);
            float legOd = LegRate(t, on);
            float torsoBase = TorsoRate(t, OverdriveModifiers.Identity);
            float torsoOd = TorsoRate(t, on);
            float airBase = AirAccel(t, OverdriveModifiers.Identity);
            float airOd = AirAccel(t, on);

            float rSpeed = speedRatio / 1.15f;
            float rLeg = (legOd / legBase) / 1.6f;
            float rTorso = (torsoOd / torsoBase) / 1.4f;
            float rAir = (airOd / airBase) / 1.25f;
            sb.AppendLine(string.Format("     {0,-16} {1,10} {2,11} {3,13} {4,14}",
                d.ChassisID, N(rSpeed), N(rLeg), N(rTorso), N(rAir)));
            if (Mathf.Abs(rSpeed - 1f) > 0.02f || Mathf.Abs(rLeg - 1f) > 0.02f
                || Mathf.Abs(rTorso - 1f) > 0.02f || Mathf.Abs(rAir - 1f) > 0.02f)
                ok = false;
        }
        Check(ok, "§1.6 Overdrive multipliers x1.15 / x1.6 / x1.4 / x1.25", "see table");
        Static("§1.6 Overdrive 3.2 s duration / 9 s cooldown", "MechController.cs:9-10");
        Unverifiable.Add("§1.6 Overdrive expiry + cooldown over real time");
    }

    static float Cruise(ChassisTuning t, OverdriveModifiers od)
    {
        var p = new MechPose { Fuel = t.FuelDuration };
        for (int i = 0; i < 240; i++)
            MechMotor.Step(ref p, t, od, Dt, new Vector2(0f, 1f), 0f, 0f, false, true, 0f);
        return p.PlanarVelocity.magnitude;
    }

    static float LegRate(ChassisTuning t, OverdriveModifiers od)
    {
        var p = new MechPose { Fuel = t.FuelDuration, LegYaw = 0f };
        MechMotor.Step(ref p, t, od, Dt, new Vector2(0f, 1f), 90f, 0f, false, true, 0f);
        return Mathf.Abs(p.LegYaw);
    }

    static float TorsoRate(ChassisTuning t, OverdriveModifiers od)
    {
        var p = new MechPose { Fuel = t.FuelDuration, TorsoYaw = 0f };
        MechMotor.Step(ref p, t, od, Dt, Vector2.zero, 90f, 0f, false, true, 0f);
        return Mathf.Abs(p.TorsoYaw);
    }

    static float AirAccel(ChassisTuning t, OverdriveModifiers od)
    {
        var p = new MechPose { Fuel = t.FuelDuration };
        MechMotor.Step(ref p, t, od, Dt, new Vector2(1f, 0f), 0f, 0f, false, false, 3f);
        return p.PlanarVelocity.magnitude;
    }

    // =================== SECTION 1 ===================
    static void Section1(StringBuilder sb, List<ChassisData> roster)
    {
        sb.AppendLine("--- §1 LOCKED BEHAVIOURS ---");

        // 1.1 decoupled: legs follow the MOVE direction, torso keeps the AIM direction
        sb.AppendLine("     1.1 aim decoupled from movement (aim 0, stick right)");
        sb.AppendLine("         chassis    leg yaw   torso yaw   (legs track stick, torso holds aim)");
        foreach (ChassisData d in roster)
        {
            ChassisTuning t = d.ToTuning();
            var p = new MechPose { Fuel = t.FuelDuration };
            for (int i = 0; i < 120; i++)
                MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, new Vector2(1f, 0f), 0f, 0f, false, true, 0f);
            sb.AppendLine(string.Format("         {0,-10} {1,8} {2,11}", d.ChassisID, N(p.LegYaw), N(p.TorsoYaw)));
            Check(Mathf.Abs(Mathf.DeltaAngle(p.LegYaw, 90f)) < 5f && Mathf.Abs(p.TorsoYaw) < 1f,
                "§1.1 legs track move, torso holds aim", d.ChassisID + " leg " + N(p.LegYaw) + " torso " + N(p.TorsoYaw));
        }

        // 1.1 curved path
        sb.AppendLine("     1.1 corrective circle curvature (path length / displacement over 1 s)");
        foreach (ChassisData d in roster)
        {
            ChassisTuning t = d.ToTuning();
            var p = new MechPose { Fuel = t.FuelDuration };
            Vector3 pos = Vector3.zero;
            float path = 0f;
            for (int i = 0; i < 60; i++)
            {
                MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, new Vector2(1f, 0f), 0f, 0f, false, true, 0f);
                Vector3 step = p.PlanarVelocity * Dt;
                pos += step;
                path += step.magnitude;
            }
            float ratio = pos.magnitude > 0.001f ? path / pos.magnitude : 1f;
            sb.AppendLine(string.Format("         {0,-10} path {1,7} m   displacement {2,7} m   curvature {3}",
                d.ChassisID, N(path), N(pos.magnitude), N(ratio)));
            Check(ratio > 1.01f, "§1.1 movement curves on a heading change", d.ChassisID + " ratio " + N(ratio));
        }

        // 1.1 bleed rate-limited, no hitch
        sb.AppendLine("     1.1 momentum bleed is rate-limited over frames (180 deg reversal from cruise)");
        sb.AppendLine("         chassis    cruise   floor   final   max drop/frame   budget   frames");
        foreach (ChassisData d in roster)
        {
            ChassisTuning t = d.ToTuning();
            var p = new MechPose { Fuel = t.FuelDuration };
            for (int i = 0; i < 240; i++)
                MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, new Vector2(0f, 1f), 0f, 0f, false, true, 0f);
            float cruise = p.PlanarVelocity.magnitude;
            float prev = cruise, worst = 0f;
            int frames = 0;
            for (int i = 0; i < 60; i++)
            {
                MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, new Vector2(0f, -1f), 0f, 0f, false, true, 0f);
                float now = p.PlanarVelocity.magnitude;
                float drop = prev - now;
                if (drop > worst) worst = drop;
                if (drop > 0.001f) frames++;
                prev = now;
            }
            float budget = t.MomentumBleedRate * Dt;
            sb.AppendLine(string.Format("         {0,-10} {1,7} {2,7} {3,7} {4,16} {5,8} {6,7}",
                d.ChassisID, N(cruise), N(t.MaxSpeed * t.MomentumRetention), N(p.PlanarVelocity.magnitude),
                N(worst), N(budget), frames));
            Check(worst <= budget + 0.001f, "§1.1 no single-frame speed hitch", d.ChassisID + " drop " + N(worst) + " > " + N(budget));
            Check(frames >= 3, "§1.1 bleed spreads over multiple frames", d.ChassisID + " " + frames + " frames");
        }

        // 1.1 Anvil bleeds more than Driftwork bleeds more than Sparrow
        var bleedFraction = new List<float>();
        foreach (ChassisData d in roster)
        {
            ChassisTuning t = d.ToTuning();
            var p = new MechPose { Fuel = t.FuelDuration };
            for (int i = 0; i < 240; i++)
                MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, new Vector2(0f, 1f), 0f, 0f, false, true, 0f);
            for (int i = 0; i < 90; i++)
                MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, new Vector2(0f, -1f), 0f, 0f, false, true, 0f);
            bleedFraction.Add(p.PlanarVelocity.magnitude / t.MaxSpeed);
        }
        // roster order is Driftwork, Anvil, Sparrow -> expect Anvil < Driftwork < Sparrow
        bool order = bleedFraction[1] < bleedFraction[0] && bleedFraction[0] < bleedFraction[2];
        sb.AppendLine("     1.1 retention floor order (Anvil bleeds most): "
            + N(bleedFraction[0]) + " / " + N(bleedFraction[1]) + " / " + N(bleedFraction[2]));
        Check(order, "§1.1 Anvil > Driftwork > Sparrow bleed", "ratios above");

        // 1.3 torso independently faster than legs
        sb.AppendLine("     1.3 torso turn vs leg turn rate");
        foreach (ChassisData d in roster)
        {
            ChassisTuning t = d.ToTuning();
            Check(t.TorsoTurnRate > t.LegTurnRate, "§1.3 torso faster than legs", d.ChassisID
                + " torso " + N(t.TorsoTurnRate) + " leg " + N(t.LegTurnRate));
        }

        // 1.4 spool-up ramp tracks the asset
        sb.AppendLine("     1.4 jet timings");
        sb.AppendLine("         chassis    spoolUp   spoolDown   fuel   refill");
        foreach (ChassisData d in roster)
        {
            ChassisTuning t = d.ToTuning();
            float up = RampTime(t, true);
            float down = RampTime(t, false);
            sb.AppendLine(string.Format("         {0,-10} {1,8} {2,11} {3,7} {4,8}",
                d.ChassisID, N(up), N(down), N(t.FuelDuration), N(t.RefillTime)));
            Check(Mathf.Abs(up - t.SpoolUpTime) <= Dt + 0.001f, "§1.4 spool-up ramp matches asset", d.ChassisID + " " + N(up));
            Check(Mathf.Abs(down - t.SpoolDownTime) <= Dt + 0.001f, "§1.4 spool-down ramp matches asset", d.ChassisID + " " + N(down));
            Check(down >= 0.15f && down <= 0.25f, "§1.4 spool-down inside the 0.15-0.25 s band", N(down));
        }

        // 1.4 fight gravity before climbing
        foreach (ChassisData d in roster)
        {
            ChassisTuning t = d.ToTuning();
            MechPose p = FullFuel(t);
            p.VerticalVelocity = -20f; p.Spool = 1f;
            for (int i = 0; i < 30; i++) MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, Vector2.zero, 0f, 0f, true, false, 2f);
            float atHalf = p.VerticalVelocity;
            for (int i = 0; i < 72; i++) MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, Vector2.zero, 0f, 0f, true, false, 2f);
            float atTwo = p.VerticalVelocity;
            Check(atHalf < 0f && atTwo > 0f, "§1.4 jets fight the fall before climbing",
                d.ChassisID + " vy 0.5s " + N(atHalf) + ", 1.7s " + N(atTwo));
        }

        // 1.4 airborne: corrective suspended, feet align to aim
        sb.AppendLine("     1.4 airborne: corrective suspended, feet align to aim (aim 0, stick right)");
        foreach (ChassisData d in roster)
        {
            ChassisTuning t = d.ToTuning();
            var p = new MechPose { Fuel = t.FuelDuration };
            Vector3 pos = Vector3.zero;
            float path = 0f;
            for (int i = 0; i < 60; i++)
            {
                MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, new Vector2(1f, 0f), 0f, 0f, false, false, 3f);
                Vector3 step = p.PlanarVelocity * Dt;
                pos += step;
                path += step.magnitude;
            }
            float ratio = pos.magnitude > 0.001f ? path / pos.magnitude : 1f;
            sb.AppendLine(string.Format("         {0,-10} leg yaw {1,7}  curvature {2}  (expect 0 and 1.00)",
                d.ChassisID, N(p.LegYaw), N(ratio)));
            Check(Mathf.Abs(p.LegYaw) < 1f, "§1.4 feet align to aim airborne", d.ChassisID + " leg " + N(p.LegYaw));
            Check(ratio < 1.001f, "§1.4 corrective circle suspended airborne", d.ChassisID + " curvature " + N(ratio));
        }

        // 1.4 fuel refills only while grounded, at the asset rate
        foreach (ChassisData d in roster)
        {
            ChassisTuning t = d.ToTuning();
            float burnTime = BurnTime(t);
            float refillTime = RefillTime(t);
            Check(Mathf.Abs(burnTime - t.FuelDuration) <= 2f * Dt, "§1.4 fuel duration matches asset", d.ChassisID + " " + N(burnTime));
            Check(Mathf.Abs(refillTime - t.RefillTime) <= 2f * Dt, "§1.4 grounded refill matches asset", d.ChassisID + " " + N(refillTime));
        }

        // 1.4 hover ceiling per chassis
        sb.AppendLine("     1.4 hover ceiling");
        foreach (ChassisData d in roster)
        {
            ChassisTuning t = d.ToTuning();
            MechPose p = FullFuel(t);
            p.Spool = 1f;
            float h = 0f, peak = 0f;
            for (int i = 0; i < 120; i++)
            {
                MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, Vector2.zero, 0f, 0f, true, h <= 0.001f, h);
                h += p.VerticalDisplacement;
                if (h > peak) peak = h;
            }
            sb.AppendLine(string.Format("         {0,-10} ceiling {1,6}  peak {2,6}", d.ChassisID, N(t.HoverCeiling), N(peak)));
            Check(Mathf.Abs(peak - t.HoverCeiling) < 0.05f, "§1.4 ceiling brake curve stops at the ceiling",
                d.ChassisID + " peak " + N(peak) + " vs " + N(t.HoverCeiling));
        }
        sb.AppendLine();
    }

    static MechPose FullFuel(ChassisTuning t)
    {
        return new MechPose { Fuel = t.FuelDuration };
    }

    static float RampTime(ChassisTuning t, bool up)
    {
        var p = new MechPose { Fuel = up ? t.FuelDuration : 0f, Spool = up ? 0f : 1f };
        for (int i = 1; i <= 240; i++)
        {
            MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, Vector2.zero, 0f, 0f, up, false, 2f);
            if (up ? p.Spool >= 0.9999f : p.Spool <= 0.0001f) return i * Dt;
        }
        return 99f;
    }

    static float BurnTime(ChassisTuning t)
    {
        var p = new MechPose { Fuel = t.FuelDuration, Spool = 1f };
        for (int i = 1; i <= 900; i++)
        {
            MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, Vector2.zero, 0f, 0f, true, false, 2f);
            if (p.Fuel <= 0.0001f) return i * Dt;
        }
        return -1f;
    }

    static float RefillTime(ChassisTuning t)
    {
        var p = new MechPose { Fuel = 0f };
        for (int i = 1; i <= 900; i++)
        {
            MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, Vector2.zero, 0f, 0f, false, true, 0f);
            if (p.Fuel >= t.FuelDuration - 0.0001f) return i * Dt;
        }
        return -1f;
    }
}
