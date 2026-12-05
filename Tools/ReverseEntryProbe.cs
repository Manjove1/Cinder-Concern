using System.Text;
using UnityEditor;
using UnityEngine;
using CinderConcern.Phase0;

/// <summary>
/// Finds and explains the worst single-frame speed drops in a random-steer run.
/// Replays the exact S1 sequence so the frames are reproducible.
/// </summary>
public static class ReverseEntryProbe
{
    const float Dt = 1f / 60f;
    const int MaxFrames = 20 * 60;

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
        sb.AppendLine("=== WORST SPEED DROPS IN S1 (seed 1234, 0.25-0.85 s changes) ===");
        sb.AppendLine("along = dot(velocity, leg facing). below = the reverse cap that StepReverse would apply.");

        foreach (string id in new[] { "Driftwork", "Anvil", "Sparrow" })
        {
            ChassisTuning t = Load(id).ToTuning();
            var rng = new System.Random(1234);
            var p = new MechPose { Fuel = t.FuelDuration };

            for (int i = 0; i < 240; i++)
                MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, Move(0f), 0f, 0f, false, true, 0f);

            float yaw = 0f, nextChange = 0f;
            float max = t.MaxSpeed;
            float cap = t.MaxSpeed * t.ReverseSpeedScale;

            // Keep the three worst frames.
            float[] wDrop = new float[3];
            int[] wFrame = { -1, -1, -1 };
            float[] wBefore = new float[3], wAfter = new float[3], wAlong = new float[3], wLimit = new float[3];
            bool[] wRev = new bool[3];
            float[] wPrevYaw = new float[3];

            float prevSpeed = p.PlanarVelocity.magnitude;
            float prevYaw = Mathf.Atan2(p.PlanarVelocity.x, p.PlanarVelocity.z) * Mathf.Rad2Deg;

            for (int f = 0; f < MaxFrames; f++)
            {
                float tl = f * Dt;
                if (tl >= nextChange)
                {
                    yaw = (float)(rng.NextDouble() * 360.0 - 180.0);
                    // S1 draws a magnitude here too even though min == max; keep the draw so the
                    // sequence matches RandomSteerProbe exactly.
                    float mag = 1f + (float)rng.NextDouble() * 0f;
                    nextChange = tl + 0.25f + (float)rng.NextDouble() * 0.60f;
                    if (mag < 0f) sb.Append(string.Empty);
                }

                bool revBefore = p.Reversing;
                float before = p.PlanarVelocity.magnitude;

                MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, Move(yaw), 0f, 0f, false, true, 0f);

                Vector3 v = p.PlanarVelocity;
                float after = v.magnitude;
                float drop = before - after;

                Vector3 facing = MechMotor.FlatForward(p.LegYaw);
                float along = Vector3.Dot(v, facing);
                float limit = along < 0f ? max * Mathf.Clamp01(t.ReverseSpeedScale) : max;

                for (int s = 0; s < 3; s++)
                {
                    if (drop > wDrop[s])
                    {
                        for (int k = 2; k > s; k--)
                        {
                            wDrop[k] = wDrop[k - 1]; wFrame[k] = wFrame[k - 1];
                            wBefore[k] = wBefore[k - 1]; wAfter[k] = wAfter[k - 1];
                            wAlong[k] = wAlong[k - 1]; wLimit[k] = wLimit[k - 1];
                            wRev[k] = wRev[k - 1]; wPrevYaw[k] = wPrevYaw[k - 1];
                        }
                        wDrop[s] = drop; wFrame[s] = f;
                        wBefore[s] = before; wAfter[s] = after;
                        wAlong[s] = along; wLimit[s] = limit;
                        wRev[s] = revBefore; wPrevYaw[s] = prevYaw;
                        break;
                    }
                }

                prevSpeed = after;
                prevYaw = Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
            }

            sb.AppendLine();
            sb.AppendLine(string.Format("--- {0}   max {1}   reverse cap {2}   Accel*dt {3} ---",
                id, N(max), N(cap), N(t.Acceleration * Dt)));
            sb.AppendLine(" rank  frame    t     before   after    drop   velYawIn  along   below?  wasReversing");
            for (int s = 0; s < 3; s++)
            {
                if (wFrame[s] < 0) continue;
                sb.AppendLine(string.Format(
                    "  {0}   {1,5}  {2,5}  {3,7}  {4,6}  {5,6}  {6,8}  {7,7}  {8,6}  {9}",
                    s + 1, wFrame[s], N(wFrame[s] * Dt), N(wBefore[s]), N(wAfter[s]), N(wDrop[s]),
                    N1(wPrevYaw[s]), N(wAlong[s]),
                    wBefore[s] > wLimit[s] + 0.001f ? "CLAMP" : "-",
                    wRev[s] ? "yes" : "no"));
            }
        }

        return sb.ToString();
    }
}
