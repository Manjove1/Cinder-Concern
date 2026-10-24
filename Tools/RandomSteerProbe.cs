using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using CinderConcern.Phase0;

/// <summary>
/// Rapid direction changes at random intervals, seeded so every run is repeatable.
/// Everything below goes through the real MechMotor at 60 Hz on grounded contact.
/// </summary>
public static class RandomSteerProbe
{
    const float Dt = 1f / 60f;
    const int MaxFrames = 20 * 60;

    static string N(float v) { return v.ToString("0.000"); }
    static string N1(float v) { return v.ToString("0.0"); }
    static string F(float v) { return v.ToString("000.00"); }

    static ChassisData Load(string id)
    {
        return AssetDatabase.LoadAssetAtPath<ChassisData>(
            "Assets/CinderConcern/Phase0/Resources/Chassis/" + id + ".asset");
    }

    // aimYaw is fixed at 0, so world yaw maps straight onto the move vector.
    static Vector2 Move(float yawDeg, float mag)
    {
        float r = yawDeg * Mathf.Deg2Rad;
        return new Vector2(Mathf.Sin(r) * mag, Mathf.Cos(r) * mag);
    }

    static float YawOf(Vector3 v)
    {
        if (v.sqrMagnitude < 0.000001f) return 0f;
        return Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
    }

    struct Evt
    {
        public int Frame;
        public float Gap;
        public float StickYaw;
        public float SpeedBefore;
        public float LegYawBefore;
        public bool Resolved;
        public bool EnteredReverse;
        public float SpeedAfter;
        public float HeadingErrAfter;
        public int AlignFrames;
    }

    struct Stats
    {
        public int Frames, ReverseEntries, StateFlips, Events, ReverseEvents, Unresolved;
        public float SpeedSum, SpeedMin, SpeedMax;
        public float WorstDrop, WorstRise, WorstTurnRate, MaxLateral;
        public float ReverseDistance, TotalDistance;
        public int LongestReverseFrames, CurReverseFrames;
        public List<float> AlignTimes;
    }

    static Stats Run(
        ChassisTuning t,
        int seed,
        float iMin, float iMax,
        float mMin, float mMax,
        bool constrain,
        List<Evt> log,
        bool wantLog)
    {
        var rng = new System.Random(seed);
        var p = new MechPose { Fuel = t.FuelDuration };

        // Settle at cruise so every change starts from full speed.
        for (int i = 0; i < 240; i++)
            MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, Move(0f, 1f), 0f, 0f, false, true, 0f);

        var st = new Stats { SpeedMin = float.MaxValue, AlignTimes = new List<float>() };
        var evts = new List<Evt>();

        float yaw = 0f, mag = 1f;
        float nextChange = 0f;
        bool prevRev = p.Reversing;
        Vector3 prevVel = p.PlanarVelocity;

        for (int f = 0; f < MaxFrames; f++)
        {
            float tl = f * Dt;

            if (tl >= nextChange)
            {
                float pick;
                if (constrain)
                    pick = p.LegYaw + (float)(rng.NextDouble() * 160.0 - 80.0);   // stay under the 135 gate
                else
                    pick = (float)(rng.NextDouble() * 360.0 - 180.0);

                evts.Add(new Evt
                {
                    Frame = f,
                    StickYaw = pick,
                    Gap = Mathf.Abs(Mathf.DeltaAngle(p.LegYaw, pick)),
                    SpeedBefore = p.PlanarVelocity.magnitude,
                    LegYawBefore = p.LegYaw,
                });
                st.Events++;

                yaw = pick;
                mag = mMin + (float)rng.NextDouble() * (mMax - mMin);
                nextChange = tl + iMin + (float)rng.NextDouble() * (iMax - iMin);
            }

            MechMotor.Step(ref p, t, OverdriveModifiers.Identity, Dt, Move(yaw, mag), 0f, 0f, false, true, 0f);

            Vector3 v = p.PlanarVelocity;
            float speed = v.magnitude;

            st.Frames++;
            st.SpeedSum += speed;
            if (speed < st.SpeedMin) st.SpeedMin = speed;
            if (speed > st.SpeedMax) st.SpeedMax = speed;
            st.TotalDistance += speed * Dt;

            float d = speed - prevVel.magnitude;
            if (-d > st.WorstDrop) st.WorstDrop = -d;
            if (d > st.WorstRise) st.WorstRise = d;

            if (speed > 1f)
            {
                float turn = Mathf.Abs(Mathf.DeltaAngle(YawOf(prevVel), YawOf(v)));
                if (turn > st.WorstTurnRate) st.WorstTurnRate = turn;
            }

            // How much velocity is off the stick axis right now.
            Vector3 wishDir = new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad), 0f, Mathf.Cos(yaw * Mathf.Deg2Rad));
            float lateral = (v - Vector3.Project(v, wishDir)).magnitude;
            if (lateral > st.MaxLateral) st.MaxLateral = lateral;

            if (p.Reversing)
            {
                st.ReverseDistance += speed * Dt;
                st.CurReverseFrames++;
                if (st.CurReverseFrames > st.LongestReverseFrames)
                    st.LongestReverseFrames = st.CurReverseFrames;
            }
            else
            {
                st.CurReverseFrames = 0;
            }

            if (p.Reversing != prevRev)
            {
                st.StateFlips++;
                if (p.Reversing) st.ReverseEntries++;
            }

            // Resolve logged events 0.5 s after they were issued.
            {
                for (int e = 0; e < evts.Count; e++)
                {
                    Evt ev = evts[e];
                    if (ev.Resolved) continue;
                    if (p.Reversing) { ev.EnteredReverse = true; }
                    if (Mathf.Abs(Mathf.DeltaAngle(YawOf(v), ev.StickYaw)) < 10f && ev.AlignFrames == 0)
                        ev.AlignFrames = f - ev.Frame;
                    if (f - ev.Frame >= 30)
                    {
                        ev.Resolved = true;
                        ev.SpeedAfter = speed;
                        ev.HeadingErrAfter = Mathf.Abs(Mathf.DeltaAngle(YawOf(v), ev.StickYaw));
                        evts[e] = ev;
                        if (ev.EnteredReverse) st.ReverseEvents++;
                        if (ev.AlignFrames > 0) st.AlignTimes.Add(ev.AlignFrames * Dt);
                        else st.Unresolved++;
                    }
                    else
                    {
                        evts[e] = ev;
                    }
                }
            }

            prevRev = p.Reversing;
            prevVel = v;
        }

        if (wantLog) log.AddRange(evts);
        return st;
    }

    static string Pct(float a, float b)
    {
        return b <= 0.0001f ? "0" : (100f * a / b).ToString("0.0");
    }

    static string Quant(List<float> v, float q)
    {
        if (v.Count == 0) return "-";
        var c = new List<float>(v);
        c.Sort();
        int i = Mathf.Clamp(Mathf.RoundToInt(q * (c.Count - 1)), 0, c.Count - 1);
        return N(c[i]);
    }

    static void Row(StringBuilder sb, string id, Stats st)
    {
        float mean = st.SpeedSum / Mathf.Max(st.Frames, 1);
        sb.AppendLine(string.Format(
            "{0,-10} {1,6} {2,6} {3,6} {4,5} {5,7} {6,8}  {7,7} {8,7} {9,7} {10,6}  {11,6} {12,6} {13,5}",
            id, N(mean), N(st.SpeedMin), N(st.SpeedMax),
            Pct(st.ReverseDistance, st.TotalDistance),
            st.ReverseEntries, N(st.LongestReverseFrames * Dt),
            N(st.WorstDrop), N(st.WorstRise), N(st.WorstTurnRate), N(st.MaxLateral),
            Quant(st.AlignTimes, 0.5f), Quant(st.AlignTimes, 0.9f), st.Unresolved));
    }

    static void Header(StringBuilder sb, string title)
    {
        sb.AppendLine();
        sb.AppendLine(title);
        sb.AppendLine("chassis     meanV   minV   maxV  %rev  revNtr  longest  drop/f   rise/f  turn/f  latV   align10 med/p90  unres");
    }

    public static string Execute()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== RANDOM DIRECTION CHANGE PROBE ===  60 Hz, grounded, seeded, camera fixed");
        sb.AppendLine("P(all stick gaps) = 25% land past the 135 deg back-step gate.");
        sb.AppendLine("drop/f and rise/f are per-frame |v| deltas. turn/f is velocity heading change per frame (deg).");

        string[] ids = { "Driftwork", "Anvil", "Sparrow" };

        var s1 = new Dictionary<string, Stats>();
        var log1 = new List<Evt>();

        // ---- S1 moderate random, full magnitude
        Header(sb, "--- S1  new direction every 0.25-0.85 s, full stick, 20 s ---");
        foreach (string id in ids)
        {
            ChassisTuning t = Load(id).ToTuning();
            Stats st = Run(t, 1234, 0.25f, 0.85f, 1f, 1f, false, log1, id == "Driftwork");
            s1[id] = st;
            Row(sb, id, st);
        }

        // ---- S2 rapid flicking
        Header(sb, "--- S2  new direction every 0.08-0.22 s (flicking), full stick, 20 s ---");
        foreach (string id in ids)
        {
            ChassisTuning t = Load(id).ToTuning();
            Row(sb, id, Run(t, 99, 0.08f, 0.22f, 1f, 1f, false, log1, false));
        }

        // ---- S3 random magnitude too
        Header(sb, "--- S3  interval 0.15-0.60 s, stick magnitude 0.30-1.00, 20 s ---");
        foreach (string id in ids)
        {
            ChassisTuning t = Load(id).ToTuning();
            Row(sb, id, Run(t, 777, 0.15f, 0.60f, 0.30f, 1f, false, log1, false));
        }

        // ---- S4 control: never past the gate
        Header(sb, "--- S4  CONTROL - direction changes clamped to +/-80 deg off the legs, 20 s ---");
        foreach (string id in ids)
        {
            ChassisTuning t = Load(id).ToTuning();
            Row(sb, id, Run(t, 1234, 0.25f, 0.85f, 1f, 1f, true, log1, false));
        }

        // ---- event log
        sb.AppendLine();
        sb.AppendLine("--- Driftwork, S1: first 16 direction changes (gap = stick vs legs at the instant of the change) ---");
        sb.AppendLine("   t     stickYaw  legYaw  gap    >135?  speedAt  speed+0.5s  headErr+0.5s  mode");
        int shown = 0;
        for (int i = 0; i < log1.Count && shown < 16; i++)
        {
            Evt e = log1[i];
            if (!e.Resolved) continue;
            shown++;
            sb.AppendLine(string.Format(
                "{0,7}  {1,8}  {2,6}  {3,5}  {4,6}  {5,7}  {6,10}  {7,12}  {8}",
                N(e.Frame * Dt), N1(e.StickYaw), N1(e.LegYawBefore), N1(e.Gap),
                e.Gap >= 135f ? "YES" : "-",
                N(e.SpeedBefore), N(e.SpeedAfter), N1(e.HeadingErrAfter) + " deg",
                e.EnteredReverse ? "BACK-STEP" : "turn"));
        }

        // ---- gap distribution of the events that reversed
        Stats d1 = s1["Driftwork"];
        sb.AppendLine();
        sb.AppendLine(string.Format(
            "Driftwork S1: {0} logged changes, {1} became a back-step ({2}%), {3} never reached 10 deg of the stick",
            d1.Events, d1.ReverseEvents, Pct(d1.ReverseEvents, d1.Events), d1.Unresolved));

        return sb.ToString();
    }
}
