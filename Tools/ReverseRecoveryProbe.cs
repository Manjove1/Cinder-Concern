using System.Text;
using UnityEditor;
using UnityEngine;
using CinderConcern.Phase0;

/// <summary>
/// Random steering kept ending up with the velocity ~180 deg off the stick.
/// This reproduces that on purpose: back-step to the reverse cap, then hold a
/// constant stick and measure how long the mech keeps travelling backwards.
/// </summary>
public static class ReverseRecoveryProbe
{
    const float Dt = 1f / 60f;
    const int HoldFrames = 240;   // 4 s

    static string N(float v) { return v.ToString("0.000"); }
    static string N1(float v) { return v.ToString("0.0"); }

    static ChassisData Load(string id)
    {
        return AssetDatabase.LoadAssetAtPath<ChassisData>(
            "Assets/CinderConcern/Phase0/Resources/Chassis/" + id + ".asset");
    }

    static Vector2 Move(float yawDeg)
    {
        float r = yawDeg * Mathf.Deg2Rad;
        return new Vector2(Mathf.Sin(r), Mathf.Cos(r));
    }

    static float YawOf(Vector3 v)
    {
        if (v.sqrMagnitude < 0.000001f) return 0f;
        return Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
    }

    struct Res
    {
        public float Gap, SpeedAtFlip, TStopBack, TAlign, FinalSpeed, FinalErr, PeakBackSpeed;
        public bool ReversingAfter, Reversed;
    }

    // Legs at 0. Back-step on a stick at yaw 180 until the reverse cap is reached,
    // then hold a stick at `phi` (world yaw, which is also the gap from the legs).
    static Res Run(ChassisTuning t, float phi)
    {
        var p = new MechPose { Fuel = t.FuelDuration };

        for (int i = 0; i < 240; i++)
            MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, Move(0f), 0f, 0f, false, true, 0f);

        // Back-step phase: stick points at 180, legs are at 0, so thrust is -facing = 180.
        for (int i = 0; i < 90; i++)
            MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, Move(180f), 0f, 0f, false, true, 0f);

        var r = new Res { Gap = Mathf.Abs(Mathf.DeltaAngle(p.LegYaw, phi)), SpeedAtFlip = p.PlanarVelocity.magnitude };
        Vector3 stickDir = new Vector3(Mathf.Sin(phi * Mathf.Deg2Rad), 0f, Mathf.Cos(phi * Mathf.Deg2Rad));

        float tStop = -1f, tAlign = -1f;
        for (int f = 0; f < HoldFrames; f++)
        {
            MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, Move(phi), 0f, 0f, false, true, 0f);
            Vector3 v = p.PlanarVelocity;
            float along = Vector3.Dot(v, stickDir);
            float backSpeed = Mathf.Max(-along, 0f);
            if (backSpeed > r.PeakBackSpeed) r.PeakBackSpeed = backSpeed;
            if (tStop < 0f && along >= 0f) tStop = f * Dt;
            if (tAlign < 0f && v.magnitude > 0.3f && Mathf.Abs(Mathf.DeltaAngle(YawOf(v), phi)) < 10f)
                tAlign = f * Dt;
            if (f == HoldFrames - 1)
            {
                r.FinalSpeed = v.magnitude;
                r.FinalErr = Mathf.Abs(Mathf.DeltaAngle(YawOf(v), phi));
                r.ReversingAfter = p.Reversing;
            }
        }

        r.TStopBack = tStop;
        r.TAlign = tAlign;
        r.Reversed = tStop >= 0f;
        return r;
    }

    public static string Execute()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== BACK-STEP RECOVERY ===  60 Hz, grounded, legs fixed at 0 deg");
        sb.AppendLine("Phase 1: back-step on stick yaw 180 for 1.5 s (reaches the reverse cap).");
        sb.AppendLine("Phase 2: hold a constant stick at world yaw = phi for 4 s. Gap = phi.");
        sb.AppendLine("tStopBack = time until velocity has any forward component along the new stick.");
        sb.AppendLine();

        string[] ids = { "Driftwork", "Anvil", "Sparrow" };
        float[] phis = { 0f, 15f, 30f, 45f, 60f, 90f, 120f, 130f, 135f, 150f, 180f };

        foreach (string id in ids)
        {
            ChassisTuning t = Load(id).ToTuning();
            sb.AppendLine(string.Format("--- {0}  MaxSpeed {1}  revCap {2}  retention floor {3}  legTurn {4} ---",
                id, N(t.MaxSpeed), N(t.MaxSpeed * t.ReverseSpeedScale),
                N(t.MaxSpeed * t.MomentumRetention), N1(t.LegTurnRate)));
            sb.AppendLine(" stickPhi  gap   speedAtFlip  peakBackV  tStopBack  tAlign10  finalSpeed  finalErr  reversing  verdict");

            foreach (float phi in phis)
            {
                Res r = Run(t, phi);
                string verdict = !r.Reversed ? "STUCK BACKWARDS"
                    : (r.TStopBack > 1f ? "long slide" : (r.TAlign < 0f ? "no align" : "ok"));
                sb.AppendLine(string.Format(
                    " {0,7}  {1,4}  {2,10}  {3,9}  {4,9}  {5,8}  {6,10}  {7,7}  {8,9}  {9}",
                    N1(phi), N1(r.Gap), N(r.SpeedAtFlip), N(r.PeakBackSpeed),
                    r.TStopBack < 0f ? "never" : N(r.TStopBack),
                    r.TAlign < 0f ? "never" : N(r.TAlign),
                    N(r.FinalSpeed), N1(r.FinalErr),
                    r.ReversingAfter ? "yes" : "no", verdict));
            }
            sb.AppendLine();
        }

        // Per-frame trace of the worst-looking escape: stick straight forward off a full back-step.
        sb.AppendLine("--- Driftwork, phi = 0 (stick straight forward) : per-frame trace, first 90 frames ---");
        sb.AppendLine(" frame    t     speed   velYaw  stickYaw  alongStick  legYaw  thrustYaw  reversing");
        {
            ChassisTuning t = Load("Driftwork").ToTuning();
            var p = new MechPose { Fuel = t.FuelDuration };
            for (int i = 0; i < 240; i++)
                MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, Move(0f), 0f, 0f, false, true, 0f);
            for (int i = 0; i < 90; i++)
                MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, Move(180f), 0f, 0f, false, true, 0f);

            Vector3 stickDir = new Vector3(0f, 0f, 1f);
            for (int f = 0; f < 90; f++)
            {
                MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, Move(0f), 0f, 0f, false, true, 0f);
                if (f % 5 == 0 || f < 8)
                {
                    Vector3 v = p.PlanarVelocity;
                    sb.AppendLine(string.Format(
                        "{0,6}  {1,5}  {2,6}  {3,7}  {4,8}  {5,10}  {6,6}  {7,9}  {8}",
                        f, N(f * Dt), N(v.magnitude), N1(YawOf(v)), "0.0",
                        N(Vector3.Dot(v, stickDir)), N1(p.LegYaw), N1(p.ThrustYaw),
                        p.Reversing ? "yes" : "no"));
                }
            }
        }

        return sb.ToString();
    }
}
