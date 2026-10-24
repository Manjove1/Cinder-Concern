using System.Text;
using UnityEditor;
using UnityEngine;
using CinderConcern.Phase0;

/// <summary>
/// What actually rotates the velocity during a corrective-circle turn?
/// If the frame-to-frame velocity change is aligned with the applied thrust, the
/// corrective blend is doing the work. If it is perpendicular to the thrust, the
/// lateral shed plus the magnitude renormalisation are doing it instead.
/// </summary>
public static class TurnSourceProbe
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

    public static string Execute()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== WHAT TURNS THE MECH ===  60 Hz, grounded, Driftwork, cruise +Z then stick +X");
        sb.AppendLine("dV = velocity change this frame. thrust = FlatForward(ThrustYaw) actually applied.");
        sb.AppendLine("angle(dV,thrust) ~0 means thrust did the turn; ~90 means the shed did it.");
        sb.AppendLine();

        foreach (float decay in new float[] { -1f, 0f, 6f, 18f })
        {
            ChassisTuning t = Load("Driftwork").ToTuning();
            if (decay >= 0f) t.LateralDecayRate = decay;

            var p = new MechPose { Fuel = t.FuelDuration };
            for (int i = 0; i < 240; i++)
                MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, Move(0f), 0f, 0f, false, true, 0f);

            sb.AppendLine(string.Format(
                "--- LateralDecayRate {0}{1} ---",
                N1(t.LateralDecayRate), decay < 0f ? " (shipped)" : ""));
            sb.AppendLine("frame   |v|    velYaw  thrustYaw  angle(dV,thrust)   |dV|    dSpeed");

            float speedSum = 0f, speedMin = 999f;
            int frames = 0;
            float perpSum = 0f, alongSum = 0f;

            for (int f = 0; f < 40; f++)
            {
                Vector3 before = p.PlanarVelocity;
                MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, Move(90f), 0f, 0f, false, true, 0f);
                Vector3 after = p.PlanarVelocity;
                Vector3 dV = after - before;
                Vector3 thrust = MechMotor.FlatForward(p.ThrustYaw);

                float ang = dV.sqrMagnitude < 1e-10f ? 0f
                    : Vector3.Angle(dV, thrust);
                float perp = dV.sqrMagnitude < 1e-10f ? 0f : (dV - Vector3.Project(dV, thrust)).magnitude;
                perpSum += perp;
                alongSum += Mathf.Abs(Vector3.Dot(dV, thrust));

                speedSum += after.magnitude;
                if (after.magnitude < speedMin) speedMin = after.magnitude;
                frames++;

                if (f % 2 == 0 || f < 6)
                    sb.AppendLine(string.Format(
                        "{0,5}  {1,6}  {2,6}  {3,9}  {4,15}  {5,6}  {6,7}",
                        f, N(after.magnitude),
                        N1(Mathf.Atan2(after.x, after.z) * Mathf.Rad2Deg),
                        N1(p.ThrustYaw),
                        N1(ang) + " deg", N(dV.magnitude), N(after.magnitude - before.magnitude)));
            }

            sb.AppendLine(string.Format(
                "        mean |v| {0}  min |v| {1}  (MaxSpeed {2})   shed-driven dV {3}%  thrust-driven dV {4}%",
                N(speedSum / frames), N(speedMin), N(t.MaxSpeed),
                N1(100f * perpSum / Mathf.Max(perpSum + alongSum, 1e-6f)),
                N1(100f * alongSum / Mathf.Max(perpSum + alongSum, 1e-6f))));
            sb.AppendLine();
        }

        return sb.ToString();
    }
}
