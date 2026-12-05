using System.Text;
using UnityEditor;
using UnityEngine;
using CinderConcern.Phase0;

/// <summary>
/// Is the corrective circle still bending the path?
/// A corrective circle means: legs lag, thrust is blended toward the facing, and the
/// velocity therefore sweeps an arc. A straight line with the same speed profile means
/// the arc has been flattened.
/// </summary>
public static class CorrectiveCircleProbe
{
    const float Dt = 1f / 60f;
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

    struct Turn
    {
        public float PathDisp1, PathDisp2, Lat025, Lat05, Lat10, Lat20;
        public float AlignTime, PeakLegLag;
        public bool Engaged;
    }

    /// Cruise along +Z, then hold the stick at `newYaw` and integrate the path.
    static Turn Run(ChassisTuning t, float newYaw, bool fromRest, int seedFrames = 240)
    {
        var p = new MechPose { Fuel = t.FuelDuration };

        if (!fromRest)
            for (int i = 0; i < seedFrames; i++)
                MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, Move(0f), 0f, 0f, false, true, 0f);

        Vector3 stickDir = new Vector3(Mathf.Sin(newYaw * Mathf.Deg2Rad), 0f, Mathf.Cos(newYaw * Mathf.Deg2Rad));
        Vector3 perp = new Vector3(stickDir.z, 0f, -stickDir.x);   // left of the new stick

        var r = new Turn();
        Vector3 pos = Vector3.zero;
        float path = 0f;
        float path1 = 0f;
        Vector3 pos1 = Vector3.zero;
        float align = -1f;

        for (int f = 0; f < 120; f++)
        {
            MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, Move(newYaw), 0f, 0f, false, true, 0f);

            float desired = newYaw;
            float legLag = Mathf.Abs(Mathf.DeltaAngle(p.LegYaw, desired));
            if (legLag > r.PeakLegLag) r.PeakLegLag = legLag;
            if (legLag > t.AlignmentThreshold) r.Engaged = true;

            Vector3 step = p.PlanarVelocity * Dt;
            pos += step;
            path += step.magnitude;

            Vector3 v = p.PlanarVelocity;
            if (v.magnitude > 0.3f && align < 0f && Mathf.Abs(Mathf.DeltaAngle(
                    Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg, newYaw)) < 10f)
                align = f * Dt;

            float tl = (f + 1) * Dt;
            if (f == 14) r.Lat025 = Vector3.Dot(pos, perp);
            if (f == 29) r.Lat05 = Vector3.Dot(pos, perp);
            if (f == 59) { r.Lat10 = Vector3.Dot(pos, perp); path1 = path; pos1 = pos; }
            if (f == 119) r.Lat20 = Vector3.Dot(pos, perp);
        }

        r.PathDisp1 = pos1.magnitude > 0.001f ? path1 / pos1.magnitude : 0f;
        r.PathDisp2 = pos.magnitude > 0.001f ? path / pos.magnitude : 0f;
        r.AlignTime = align;
        return r;
    }

    public static string Execute()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== CORRECTIVE CIRCLE TEST ===  60 Hz, grounded");
        sb.AppendLine("Cruise on +Z, then hold the stick at a new yaw. lat = distance travelled sideways");
        sb.AppendLine("(i.e. still on the OLD heading). A circle banks lateral distance; a straight line does not.");

        string[] ids = { "Driftwork", "Anvil", "Sparrow" };

        // ---------------- A: 90 deg from cruise
        sb.AppendLine();
        sb.AppendLine("--- A: 90 deg change FROM CRUISE ---");
        sb.AppendLine("chassis    path/disp 1s  2s    lat@0.25  lat@0.5  lat@1.0  lat@2.0   align10   peakLegLag  engaged");
        foreach (string id in ids)
        {
            ChassisTuning t = Load(id).ToTuning();
            Turn r = Run(t, 90f, false);
            sb.AppendLine(string.Format(
                "{0,-10} {1,9} {2,5}  {3,8}  {4,7}  {5,7}  {6,7}  {7,9}  {8,10}  {9}",
                id, N(r.PathDisp1), N(r.PathDisp2), N(r.Lat025), N(r.Lat05), N(r.Lat10), N(r.Lat20),
                r.AlignTime < 0f ? "never" : N(r.AlignTime), N1(r.PeakLegLag), r.Engaged ? "yes" : "no"));
        }

        // ---------------- B: trajectory shape
        sb.AppendLine();
        sb.AppendLine("--- B: Driftwork, 90 deg from cruise. Position in the NEW stick frame. ---");
        sb.AppendLine("   t     along   lateral   lateralSpeed   velVsStick");
        {
            ChassisTuning t = Load("Driftwork").ToTuning();
            var p = new MechPose { Fuel = t.FuelDuration };
            for (int i = 0; i < 240; i++)
                MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, Move(0f), 0f, 0f, false, true, 0f);

            Vector3 stickDir = new Vector3(1f, 0f, 0f);
            Vector3 perp = new Vector3(0f, 0f, 1f);
            Vector3 pos = Vector3.zero;

            for (int f = 0; f < 90; f++)
            {
                MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, Move(90f), 0f, 0f, false, true, 0f);
                pos += p.PlanarVelocity * Dt;

                if (f % 5 == 0 || f < 5)
                {
                    Vector3 v = p.PlanarVelocity;
                    float velYaw = Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
                    sb.AppendLine(string.Format(
                        "{0,5}  {1,6}  {2,7}  {3,12}  {4,10}",
                        f, N(Vector3.Dot(pos, stickDir)), N(Vector3.Dot(pos, perp)),
                        N(Vector3.Dot(v, perp)), N1(Mathf.Abs(Mathf.DeltaAngle(velYaw, 90f))) + " deg"));
                }
            }
        }

        // ---------------- C: LateralDecayRate sweep
        sb.AppendLine();
        sb.AppendLine("--- C: LateralDecayRate sweep (Driftwork, 90 deg from cruise, 2 s) : is the shed what flattens it? ---");
        sb.AppendLine("  decay   path/disp 2s   lat@1.0   velVsStick@0.17   align10");
        foreach (float decay in new float[] { 0f, 1f, 3f, 6f, 10f, 18f, 24f, 100f })
        {
            ChassisTuning t = Load("Driftwork").ToTuning();
            t.LateralDecayRate = decay;
            Turn r = Run(t, 90f, false);
            sb.AppendLine(string.Format(
                "  {0,5}   {1,11}   {2,7}   {3,15}   {4,7}",
                N1(decay), N(r.PathDisp2), N(r.Lat10), "-",
                r.AlignTime < 0f ? "never" : N(r.AlignTime)));
        }

        // ---------------- D: CorrectiveStrength sweep
        sb.AppendLine();
        sb.AppendLine("--- D: CorrectiveStrength sweep (Driftwork, 90 deg from cruise, 2 s) : is the blend doing anything? ---");
        sb.AppendLine(" strength   path/disp 2s   lat@1.0   lat@0.5   align10   peakLegLag");
        foreach (float s in new float[] { 0f, 0.25f, 0.5f, 0.85f, 1f })
        {
            ChassisTuning t = Load("Driftwork").ToTuning();
            t.CorrectiveStrength = s;
            Turn r = Run(t, 90f, false);
            sb.AppendLine(string.Format(
                " {0,8}   {1,11}   {2,7}   {3,7}   {4,7}   {5,10}",
                N(s), N(r.PathDisp2), N(r.Lat10), N(r.Lat05),
                r.AlignTime < 0f ? "never" : N(r.AlignTime), N1(r.PeakLegLag)));
        }

        // ---------------- E: from rest
        sb.AppendLine();
        sb.AppendLine("--- E: 90 deg FROM REST (how Phase0Acceptance measures it) ---");
        sb.AppendLine("chassis    path/disp 1s   lat@1.0   align10   peakLegLag  engaged");
        foreach (string id in ids)
        {
            ChassisTuning t = Load(id).ToTuning();
            Turn r = Run(t, 90f, true, 0);
            sb.AppendLine(string.Format(
                "{0,-10} {1,12}   {2,7}   {3,7}   {4,10}  {5}",
                id, N(r.PathDisp1), N(r.Lat10),
                r.AlignTime < 0f ? "never" : N(r.AlignTime), N1(r.PeakLegLag), r.Engaged ? "yes" : "no"));
        }

        return sb.ToString();
    }
}
