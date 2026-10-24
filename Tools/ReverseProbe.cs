using System.Text;
using UnityEditor;
using UnityEngine;
using CinderConcern.Phase0;

/// <summary>
/// Reverse walking: the *trigger* is computed from the camera-relative wish direction,
/// the *thrust* is applied along -FlatForward(LegYaw), and while reversing the legs never turn.
/// This probe measures the consequence of that split.
/// </summary>
public static class ReverseProbe
{
    const float Dt = 1f / 60f;
    static string N(float v) { return v.ToString("0.000"); }
    static string N1(float v) { return v.ToString("0.0"); }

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

    // wishDir exactly as MechMotor.Step builds it
    static Vector3 Wish(Vector2 move, float aimYaw)
    {
        return MechMotor.FlatForward(aimYaw) * move.y + MechMotor.FlatRight(aimYaw) * move.x;
    }

    static float Gap(float legYaw, Vector2 move, float aimYaw)
    {
        Vector3 w = Wish(move, aimYaw);
        if (w.sqrMagnitude < 0.000001f) return 0f;
        float desired = Mathf.Atan2(w.x, w.z) * Mathf.Rad2Deg;
        return Mathf.Abs(Mathf.DeltaAngle(legYaw, desired));
    }

    static MechPose Run(ChassisTuning t, float legYaw, Vector2 move, float aimYaw, int frames)
    {
        var p = new MechPose { Fuel = t.FuelDuration, LegYaw = legYaw, TorsoYaw = legYaw };
        for (int i = 0; i < frames; i++)
            MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, move, aimYaw, 0f, false, true, 0f);
        return p;
    }

    public static string Execute()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== REVERSE WALK PROBE ===");

        ChassisTuning t = Load("Driftwork").ToTuning();
        sb.AppendLine(string.Format(
            "Driftwork: MaxSpeed {0} m/s   ReverseSpeedScale {1}   reverse cap {2} m/s   LegTurnRate {3}   CorrectiveStrength {4}   ReverseThreshold {5} deg",
            N(t.MaxSpeed), N(t.ReverseSpeedScale), N(t.MaxSpeed * t.ReverseSpeedScale),
            N(t.LegTurnRate), N(t.CorrectiveStrength), N(MechMotor.ReverseEnter)));

        // ---------------------------------------------------------------- T1
        sb.AppendLine();
        sb.AppendLine("--- T1: legs at 0 deg, stick held fully BACK (move.y = -1), camera yaw swept ---");
        sb.AppendLine("aimYaw  gap@entry  legYawEnd  headingEnd  vel.legFacing  speed   mode");
        for (int a = 0; a <= 180; a += 15)
        {
            float gap = Gap(0f, new Vector2(0f, -1f), a);
            MechPose p = Run(t, 0f, new Vector2(0f, -1f), a, 90);
            Vector3 v = p.PlanarVelocity;
            float along = Vector3.Dot(v, MechMotor.FlatForward(0f));
            string mode = p.Reversing ? "BACKSTEP"
                : (Vector3.Dot(v.normalized, MechMotor.FlatForward(0f)) > 0f ? "FORWARD" : "mixed");
            sb.AppendLine(string.Format("{0,6}  {1,9}  {2,9}  {3,10}  {4,13}  {5,6}   {6}",
                a, N1(gap), N1(Mathf.DeltaAngle(0f, p.LegYaw)), YawOf(v), N(along), N(v.magnitude), mode));
        }
        sb.AppendLine("   vel.legFacing = dot(velocity, original leg facing). Negative = walked backwards. Positive = walked FORWARD on a BACK press.");

        // ---------------------------------------------------------------- T2
        sb.AppendLine();
        sb.AppendLine("--- T2: camera aligned (aim 0), legs at 0 deg, stick swept from pure BACK toward BACK+RIGHT ---");
        sb.AppendLine("move.x  stickDir  gap@entry  legYawEnd  headingEnd  headingError  speed   mode");
        float[] xs = { 0f, 0.2f, 0.35f, 0.5f, 0.7f, 0.85f, 1f };
        for (int i = 0; i < xs.Length; i++)
        {
            var move = new Vector2(xs[i], -1f);
            float gap = Gap(0f, move, 0f);
            MechPose p = Run(t, 0f, move, 0f, 90);
            Vector3 v = p.PlanarVelocity;
            Vector3 stickDir = Wish(move, 0f).normalized;
            float err = v.sqrMagnitude < 0.000001f ? 0f : Vector3.Angle(v.normalized, stickDir);
            float along = Vector3.Dot(v, MechMotor.FlatForward(0f));
            string mode = p.Reversing ? "BACKSTEP"
                : (v.sqrMagnitude > 0.000001f && Vector3.Dot(v.normalized, MechMotor.FlatForward(0f)) > 0f ? "FORWARD" : "mixed");
            sb.AppendLine(string.Format("{0,6}  {1,8}  {2,9}  {3,9}  {4,10}  {5,12}  {6,6}   {7}",
                N(xs[i]), YawOf(stickDir), N1(gap), N1(Mathf.DeltaAngle(0f, p.LegYaw)),
                YawOf(v), N1(err) + " deg", N(v.magnitude), mode));
        }
        sb.AppendLine("   headingError = angle between where the stick points and where the mech actually travels.");

        // ---------------------------------------------------------------- T3
        sb.AppendLine();
        sb.AppendLine("--- T3: already reversing 1 s, then steer the stick: does the reverse heading correct? ---");
        sb.AppendLine("secondStick   gap@entry  legYawDrift  headingBefore  headingAfter  headingDelta  speed");
        Vector2[] steers = { new Vector2(0f, -1f), new Vector2(0.2f, -1f), new Vector2(0.35f, -1f), new Vector2(0.7f, -1f), new Vector2(1f, -1f) };
        for (int i = 0; i < steers.Length; i++)
        {
            var p = new MechPose { Fuel = t.FuelDuration, LegYaw = 0f, TorsoYaw = 0f };
            for (int f = 0; f < 60; f++)
                MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, new Vector2(0f, -1f), 0f, 0f, false, true, 0f);
            Vector3 before = p.PlanarVelocity;
            float legBefore = p.LegYaw;
            float gap = Gap(p.LegYaw, steers[i], 0f);
            for (int f = 0; f < 60; f++)
                MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, steers[i], 0f, 0f, false, true, 0f);
            Vector3 after = p.PlanarVelocity;
            float delta = (before.sqrMagnitude < 0.000001f || after.sqrMagnitude < 0.000001f)
                ? 0f : Vector3.Angle(before.normalized, after.normalized);
            sb.AppendLine(string.Format("{0,11}  {1,9}  {2,11}  {3,12}  {4,11}  {5,11}  {6,6}",
                YawOf(Wish(steers[i], 0f)), N1(gap), N1(Mathf.DeltaAngle(legBefore, p.LegYaw)),
                YawOf(before), YawOf(after), N1(delta) + " deg", N(after.magnitude)));
        }

        // ---------------------------------------------------------------- T4
        sb.AppendLine();
        sb.AppendLine("--- T4: reversing, then the camera rotates 5 deg/frame. Track gap and the frame the thrust flips ---");
        sb.AppendLine("frame  aimYaw  gap  legYaw  speed  velAlongLegFacing  heading");
        {
            var p = new MechPose { Fuel = t.FuelDuration, LegYaw = 0f, TorsoYaw = 0f };
            for (int f = 0; f < 60; f++)
                MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, new Vector2(0f, -1f), 0f, 0f, false, true, 0f);

            float prevAlong = Vector3.Dot(p.PlanarVelocity, MechMotor.FlatForward(0f));
            for (int f = 0; f <= 40; f++)
            {
                float aim = f * 5f;
                float gap = Gap(p.LegYaw, new Vector2(0f, -1f), aim);
                MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, new Vector2(0f, -1f), aim, 0f, false, true, 0f);
                float along = Vector3.Dot(p.PlanarVelocity, MechMotor.FlatForward(p.LegYaw));
                if (f % 2 == 0 || Mathf.Sign(along) != Mathf.Sign(prevAlong))
                {
                    sb.AppendLine(string.Format("{0,5}  {1,6}  {2,3}  {3,6}  {4,5}  {5,17}  {6}",
                        f, N1(aim), N1(gap), N1(Mathf.DeltaAngle(0f, p.LegYaw)),
                        N(p.PlanarVelocity.magnitude), N(along), YawOf(p.PlanarVelocity)));
                }
                prevAlong = along;
            }
        }

        // ---------------------------------------------------------------- T5
        sb.AppendLine();
        sb.AppendLine("--- T5: thrust direction either side of the gate band (Enter 140 / BackStep 135 / Exit 125) ---");
        sb.AppendLine("gap   thrustDirYaw   dot(thrust, legFacing)   reading");
        for (int g = 130; g <= 140; g += 1)
        {
            Vector3 wishDir = MechMotor.FlatForward(g);
            Vector3 facing = MechMotor.FlatForward(0f);
            Vector3 blended = Vector3.Lerp(wishDir, facing, Mathf.Clamp01(t.CorrectiveStrength));
            Vector3 thrust = (g > MechMotor.ReverseEnter || g >= MechMotor.ReverseBackStep - 0.05f)
                ? -facing
                : (blended.sqrMagnitude > 0.0001f ? blended.normalized : facing);
            float dot = Vector3.Dot(thrust, facing);
            sb.AppendLine(string.Format("{0,4}  {1,12}  {2,21}   {3}",
                g, YawOf(thrust), N(dot), dot > 0.5f ? "FORWARD" : (dot < -0.5f ? "BACKWARD" : "sideways")));
        }

        // ---------------------------------------------------------------- T6
        sb.AppendLine();
        sb.AppendLine("--- T6: all three chassis, pure back press, camera aligned vs camera 60 deg off ---");
        sb.AppendLine("chassis    aim  gap   legYawEnd  headingEnd  vel.legFacing  speed  mode");
        foreach (string id in new[] { "Driftwork", "Anvil", "Sparrow" })
        {
            ChassisTuning c = Load(id).ToTuning();
            float[] aims = { 0f, 30f, 60f };
            for (int i = 0; i < aims.Length; i++)
            {
                float gap = Gap(0f, new Vector2(0f, -1f), aims[i]);
                MechPose p = Run(c, 0f, new Vector2(0f, -1f), aims[i], 120);
                Vector3 v = p.PlanarVelocity;
                float along = Vector3.Dot(v, MechMotor.FlatForward(0f));
                string mode = p.Reversing ? "BACKSTEP"
                    : (v.sqrMagnitude > 0.000001f && Vector3.Dot(v.normalized, MechMotor.FlatForward(0f)) > 0f ? "FORWARD" : "mixed");
                sb.AppendLine(string.Format("{0,-10} {1,3}  {2,4}  {3,9}  {4,10}  {5,13}  {6,5}  {7}",
                    id, N1(aims[i]), N1(gap), N1(Mathf.DeltaAngle(0f, p.LegYaw)), YawOf(v), N(along), N(v.magnitude), mode));
            }
        }

        return sb.ToString();
    }
}
