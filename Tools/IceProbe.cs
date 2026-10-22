using System.Text;
using UnityEditor;
using UnityEngine;
using CinderConcern.Phase0;

/// <summary>
/// Sliding / "ice" behaviour: how long planar momentum survives after the input stops
/// agreeing with it, and what the brake does below the 0.2 input threshold.
/// </summary>
public static class IceProbe
{
    const float Dt = 1f / 60f;
    static string N(float v) { return v.ToString("0.000"); }
    static string N1(float v) { return v.ToString("0.0"); }
    static string N2(float v) { return v.ToString("0.00"); }

    static ChassisData Load(string id)
    {
        return AssetDatabase.LoadAssetAtPath<ChassisData>(
            "Assets/CinderConcern/Phase0/Resources/Chassis/" + id + ".asset");
    }

    static string YawOf(Vector3 v)
    {
        if (v.sqrMagnitude < 0.000001f) return "n/a";
        return N1(Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg);
    }

    static MechPose Step(ref MechPose p, ChassisTuning t, Vector2 move, float aim)
    {
        MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, move, aim, 0f, false, true, 0f);
        return p;
    }

    // reach a steady forward run, legs at 0
    static MechPose Cruise(ChassisTuning t)
    {
        var p = new MechPose { Fuel = t.FuelDuration };
        for (int i = 0; i < 300; i++)
            Step(ref p, t, new Vector2(0f, 1f), 0f);
        return p;
    }

    public static string Execute()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== SLIDE / ICE PROBE ===");
        ChassisTuning d = Load("Driftwork").ToTuning();
        ChassisTuning a = Load("Anvil").ToTuning();
        ChassisTuning s = Load("Sparrow").ToTuning();

        sb.AppendLine("retention per chassis:  Driftwork " + N(d.MomentumRetention)
            + "   Anvil " + N(a.MomentumRetention) + "   Sparrow " + N(s.MomentumRetention));
        sb.AppendLine("ShedLateral uses Pow(retention, dt) => exponential per-second decay.");
        sb.AppendLine(string.Format("  Driftwork tau {0} s, 95% shed in {1} s", N(-1f / Mathf.Log(d.MomentumRetention)), N(3f * -1f / Mathf.Log(d.MomentumRetention))));
        sb.AppendLine(string.Format("  Anvil     tau {0} s, 95% shed in {1} s", N(-1f / Mathf.Log(a.MomentumRetention)), N(3f * -1f / Mathf.Log(a.MomentumRetention))));
        sb.AppendLine(string.Format("  Sparrow   tau {0} s, 95% shed in {1} s", N(-1f / Mathf.Log(s.MomentumRetention)), N(3f * -1f / Mathf.Log(s.MomentumRetention))));

        // ------------------------------------------------------------------ P1
        sb.AppendLine();
        sb.AppendLine("--- P1: full-speed run, then hold the stick at magnitude m for 3 s. Does it coast? (Driftwork) ---");
        sb.AppendLine("  m   brakeDepth  decel m/s^2  speed@3s  distance travelled  reading");
        float[] ms = { 0f, 0.05f, 0.10f, 0.15f, 0.19f, 0.199f, 0.20f, 0.25f, 0.5f, 1.0f };
        for (int i = 0; i < ms.Length; i++)
        {
            MechPose p = Cruise(d);
            float start = p.PlanarVelocity.magnitude;
            Vector3 from = p.PlanarVelocity * 0f;
            // accumulate displacement
            Vector3 origin = Vector3.zero;
            Vector3 last = origin;
            int frames = 90;
            for (int f = 0; f < frames; f++)
            {
                Step(ref p, d, new Vector2(0f, ms[i]), 0f);
                Vector3 now = origin + p.PlanarVelocity * 0f; // placeholder, use integrated below
            }
            // redo with integration
            p = Cruise(d);
            Vector3 pos = Vector3.zero;
            for (int f = 0; f < frames; f++)
            {
                Step(ref p, d, new Vector2(0f, ms[i]), 0f);
                pos += p.PlanarVelocity * Dt;
            }
            float depth = ms[i] >= 0.2f ? 0f : 1f - ms[i] / 0.2f;
            float decel = d.Acceleration * depth;
            string reading = ms[i] >= 0.2f
                ? (p.PlanarVelocity.magnitude > start ? "still driving" : "still driving")
                : (p.PlanarVelocity.magnitude > start * 0.6f ? "COASTING" : "braked");
            sb.AppendLine(string.Format("{0,6}  {1,10}  {2,12}  {3,8}  {4,17}  {5}",
                N(ms[i]), N(depth), N(decel), N(p.PlanarVelocity.magnitude), N(pos.magnitude), reading));
        }
        sb.AppendLine("   m just under 0.2 => brake depth ~0 => the mech keeps nearly all its speed indefinitely.");

        // ------------------------------------------------------------------ P2
        sb.AppendLine();
        sb.AppendLine("--- P2: steady run +Z (legs 0, 11 m/s), then stick hard RIGHT for 2 s. Velocity vs wish ---");
        sb.AppendLine("   t    wishYaw  velYaw  angleOff  speed  lateral(+Z)comp  forward(+X)comp");
        {
            MechPose p = Cruise(d);
            for (int f = 0; f <= 120; f++)
            {
                if (f % 10 == 0)
                {
                    Vector3 v = p.PlanarVelocity;
                    float off = v.sqrMagnitude < 0.0001f ? 0f : Vector3.Angle(v.normalized, new Vector3(1f, 0f, 0f));
                    sb.AppendLine(string.Format("{0,5}  {1,7}  {2,6}  {3,8}  {4,5}  {5,15}  {6,15}",
                        N2(f * Dt), "90.0", YawOf(v), N1(off) + " deg", N(v.magnitude), N(v.z), N(v.x)));
                }
                Step(ref p, d, new Vector2(1f, 0f), 0f);
            }
            sb.AppendLine("   final legYaw " + N1(Mathf.DeltaAngle(0f, p.LegYaw)) + " deg   final velocity " + YawOf(p.PlanarVelocity));
        }

        // ------------------------------------------------------------------ P3
        sb.AppendLine();
        sb.AppendLine("--- P3: same 90 deg turn, all chassis. Time until velocity is within 10 deg of the wish, and the drift ---");
        sb.AppendLine("chassis    legYaw@2s  velYaw@2s  angleOff@2s   speed  peakLateral  tAlign10deg  driftDist");
        ChassisData[] all = { Load("Driftwork"), Load("Anvil"), Load("Sparrow") };
        for (int i = 0; i < all.Length; i++)
        {
            ChassisTuning t = all[i].ToTuning();
            MechPose p = Cruise(t);
            float align = -1f;
            float peakLat = 0f;
            Vector3 pos = Vector3.zero;
            for (int f = 0; f < 300; f++)
            {
                Step(ref p, t, new Vector2(1f, 0f), 0f);
                pos += p.PlanarVelocity * Dt;
                Vector3 v = p.PlanarVelocity;
                if (v.sqrMagnitude > 0.01f)
                {
                    float lat = Mathf.Abs(Vector3.Dot(v, MechMotor.FlatRight(p.LegYaw)));
                    if (lat > peakLat) peakLat = lat;
                    if (align < 0f && Vector3.Angle(v.normalized, new Vector3(1f, 0f, 0f)) <= 10f)
                        align = (f + 1) * Dt;
                }
            }
            Vector3 fv = p.PlanarVelocity;
            float offFinal = fv.sqrMagnitude < 0.0001f ? 0f : Vector3.Angle(fv.normalized, new Vector3(1f, 0f, 0f));
            sb.AppendLine(string.Format("{0,-10} {1,9}  {2,9}  {3,11}  {4,5}  {5,11}  {6,11}  {7,9}",
                all[i].ChassisID, N1(Mathf.DeltaAngle(0f, p.LegYaw)) + " deg", YawOf(fv),
                N1(offFinal) + " deg", N(fv.magnitude), N(peakLat),
                align < 0f ? "never" : N(align) + " s", N(pos.magnitude)));
        }

        // ------------------------------------------------------------------ P4
        sb.AppendLine();
        sb.AppendLine("--- P4: release from a 45 deg drift. Pure lateral speed (perpendicular to facing) decays how fast? ---");
        sb.AppendLine("   t   Driftwork-lat  Anvil-lat  Sparrow-lat");
        {
            MechPose pd = new MechPose { Fuel = d.FuelDuration };
            MechPose pa = new MechPose { Fuel = a.FuelDuration };
            MechPose ps = new MechPose { Fuel = s.FuelDuration };
            for (int f = 0; f < 300; f++)
                Step(ref pd, d, new Vector2(0f, 1f), 0f);
            for (int f = 0; f < 300; f++)
                Step(ref pa, a, new Vector2(0f, 1f), 0f);
            for (int f = 0; f < 300; f++)
                Step(ref ps, s, new Vector2(0f, 1f), 0f);

            for (int f = 0; f <= 180; f++)
            {
                if (f % 20 == 0)
                {
                    sb.AppendLine(string.Format("{0,5}  {1,13}  {2,9}  {3,11}",
                        N2(f * Dt),
                        N(Vector3.Dot(pd.PlanarVelocity, MechMotor.FlatRight(pd.LegYaw))),
                        N(Vector3.Dot(pa.PlanarVelocity, MechMotor.FlatRight(pa.LegYaw))),
                        N(Vector3.Dot(ps.PlanarVelocity, MechMotor.FlatRight(ps.LegYaw)))));
                }
                // hold forward but force the stick 90 deg off so the old velocity becomes lateral
                Step(ref pd, d, new Vector2(1f, 0f), 0f);
                Step(ref pa, a, new Vector2(1f, 0f), 0f);
                Step(ref ps, s, new Vector2(1f, 0f), 0f);
            }
        }
        sb.AppendLine("   Values are the residual sideways component (m/s) that ShedLateral is supposed to remove.");

        // ------------------------------------------------------------------ P5
        sb.AppendLine();
        sb.AppendLine("--- P5: the two meanings of MomentumRetention in the same field ---");
        sb.AppendLine("chassis    retention  floor if fraction of MaxSpeed  lateral kept after 1 s  lateral kept after 5 s");
        for (int i = 0; i < all.Length; i++)
        {
            ChassisTuning t = all[i].ToTuning();
            sb.AppendLine(string.Format("{0,-10} {1,9}  {2,26}  {3,23}  {4,23}",
                all[i].ChassisID, N(t.MomentumRetention),
                N(t.MaxSpeed * t.MomentumRetention) + " m/s",
                N(Mathf.Pow(t.MomentumRetention, 1f) * 100f) + " %",
                N(Mathf.Pow(t.MomentumRetention, 5f) * 100f) + " %"));
        }

        return sb.ToString();
    }
}
