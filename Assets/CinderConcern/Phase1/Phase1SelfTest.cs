using System.Collections.Generic;
using UnityEngine;

namespace CinderConcern.Phase1
{
    public static class Phase1SelfTest
    {
        public static void Report()
        {
#if UNITY_EDITOR
            List<string> failures = Run();
            for (int i = 0; i < failures.Count; i++)
                Debug.LogError("Phase 1 self-test: " + failures[i]);
            if (failures.Count == 0)
                Debug.Log("Phase 1 self-test passed.");
#endif
        }

        public static List<string> Run()
        {
            var failures = new List<string>();
            CheckLocks(failures);
            CheckHeat(failures);
            CheckEnemy(failures);
            CheckHealth(failures);
            CheckAimPoint(failures);
            return failures;
        }

        static void CheckLocks(List<string> failures)
        {
            Expect(failures, "ballistic heat", CombatTuning.BallisticHeat, 8f);
            Expect(failures, "missile heat", CombatTuning.MissileHeat, 15f);
            Expect(failures, "idle cool", CombatTuning.IdleCoolPerSecond, 10f);
            Expect(failures, "overheat lock", CombatTuning.OverheatLock, 100f);
            Expect(failures, "overheat unlock", CombatTuning.OverheatUnlock, 50f);
            Expect(failures, "lock angle", CombatTuning.LockHalfAngle, 30f);
            Expect(failures, "lock range", CombatTuning.LockRange, 30f);
            Expect(failures, "lock acquire", CombatTuning.LockAcquireSeconds, 0.5f);

            ExpectNear(failures, "score center", LockMath.Score(0f, 0f), 1f);
            ExpectNear(failures, "score edge angle", LockMath.Score(30f, 0f), 0f);
            ExpectNear(failures, "score edge distance", LockMath.Score(0f, 30f), 0f);
            ExpectNear(failures, "score mid", LockMath.Score(15f, 15f), 0.25f);
            if (!LockMath.Inside(30f, 30f))
                failures.Add("cone edge should count as inside.");
            if (LockMath.Inside(30.01f, 10f) || LockMath.Inside(10f, 30.01f))
                failures.Add("cone should break past 30 degrees or 30 metres.");

            if (LockMath.HoldOrSwitch(5, true, 9) != 5)
                failures.Add("lock should keep the current target while it stays in the cone.");
            if (LockMath.HoldOrSwitch(5, false, 9) != 9)
                failures.Add("lock should switch once the current target leaves.");
            if (LockMath.HoldOrSwitch(0, false, 0) != 0)
                failures.Add("lock should clear when nothing is inside.");

            var tracker = new LockTracker();
            tracker.Step(0.1f, 0, false);
            if (tracker.State != LockState.NoLock || tracker.TargetId != 0)
                failures.Add("empty cone should be NoLock.");

            for (int i = 0; i < 4; i++)
                tracker.Step(0.1f, 4, true);
            if (tracker.State != LockState.Acquiring || tracker.TargetId != 4)
                failures.Add("lock should still be acquiring before 0.5 seconds.");

            tracker.Step(0.1f, 4, true);
            if (tracker.State != LockState.Locked)
                failures.Add("lock should be Locked at 0.5 seconds.");

            tracker.Step(0.1f, 4, false);
            if (tracker.State != LockState.NoLock || tracker.TargetId != 0)
                failures.Add("leaving the cone should break the lock.");

            tracker.Step(0.5f, 2, true);
            if (tracker.State != LockState.Locked || tracker.TargetId != 2)
                failures.Add("a fresh target should be able to reach Locked.");

            tracker.Step(0.1f, 3, true);
            if (tracker.State != LockState.Acquiring || tracker.TargetId != 3)
                failures.Add("changing targets should restart acquire.");
        }

        static void CheckHeat(List<string> failures)
        {
            var host = new GameObject("~phase1-heat-test");
            try
            {
                HeatSystem heat = host.AddComponent<HeatSystem>();
                if (!heat.TrySpend(CombatTuning.BallisticHeat))
                    failures.Add("ballistic spend should succeed from empty heat.");
                heat.Advance(1f);
                ExpectNear(failures, "heat on a shot frame", heat.Heat, 8f);

                if (!heat.TrySpend(CombatTuning.MissileHeat))
                    failures.Add("missile spend should succeed below the lock.");
                heat.Advance(1f);
                ExpectNear(failures, "stacked shot frame", heat.Heat, 23f);

                int guard = 0;
                while (heat.CanFire && guard < 30)
                {
                    heat.TrySpend(CombatTuning.BallisticHeat);
                    guard++;
                }

                ExpectNear(failures, "heat at lock", heat.Heat, 100f);
                if (heat.CanFire || !heat.Overheated)
                    failures.Add("heat at 100 should disable firing.");

                heat.Advance(1f);
                ExpectNear(failures, "heat after the locking frame", heat.Heat, 100f);
                if (heat.TrySpend(CombatTuning.BallisticHeat))
                    failures.Add("a shot should be rejected while overheated.");
                heat.Advance(1f);
                ExpectNear(failures, "vent while a rejected shot is held", heat.Heat, 90f);
                if (!heat.Overheated)
                    failures.Add("heat should stay disabled until it reaches 50.");

                heat.Advance(4f);
                ExpectNear(failures, "heat at unlock", heat.Heat, 50f);
                if (heat.Overheated || !heat.CanFire)
                    failures.Add("heat should enable again at 50.");
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        static void CheckEnemy(List<string> failures)
        {
            if (EnemyBrain.Choose(1f, 30f, 0f) != EnemyState.Approach)
                failures.Add("a distant healthy enemy should approach.");
            if (EnemyBrain.Choose(1f, 18f, 0f) != EnemyState.Fire)
                failures.Add("an aimed enemy inside the band should fire.");
            if (EnemyBrain.Choose(1f, 18f, 20f) != EnemyState.Strafe)
                failures.Add("an enemy inside the band but off aim should strafe.");
            if (EnemyBrain.Choose(0.25f, 10f, 0f) != EnemyState.Fire)
                failures.Add("retreat starts under 25% health.");
            if (EnemyBrain.Choose(0.249f, 40f, 0f) != EnemyState.Retreat)
                failures.Add("under 25% health should retreat from any range.");

            Vector3 toward = Vector3.forward;
            Vector3 side = EnemyBrain.Wish(EnemyState.Strafe, toward, 1, 15f);
            ExpectNear(failures, "strafe x", side.x, 1f);
            ExpectNear(failures, "strafe z", side.z, 0f);
            Vector3 close = EnemyBrain.Wish(EnemyState.Strafe, toward, 1, 10f);
            ExpectNear(failures, "strafe out z", close.z, -0.65f);
            Vector3 fire = EnemyBrain.Wish(EnemyState.Fire, toward, 1, 15f);
            if (fire.sqrMagnitude > 0.0001f)
                failures.Add("fire should plant the enemy.");
            Vector3 retreat = EnemyBrain.Wish(EnemyState.Retreat, toward, 1, 8f);
            ExpectNear(failures, "retreat z", retreat.z, -1f);

            var tuning = new EnemyTuning
            {
                MaxSpeed = 5f,
                Acceleration = 8f,
                TurnRate = 70f,
            };
            var pose = new EnemyPose
            {
                PlanarVelocity = new Vector3(5f, 0f, 0f),
                Yaw = 0f,
            };
            EnemyMotor.Step(ref pose, tuning, 0.1f, new Vector3(-1f, 0f, 0f), 0f);
            ExpectNear(failures, "reverse wish x", pose.PlanarVelocity.x, 4.2f);
            ExpectNear(failures, "reverse wish z", pose.PlanarVelocity.z, 0f);
            ExpectNear(failures, "facing held", pose.Yaw, 0f);
            if (pose.PlanarVelocity.magnitude > 4.5f)
                failures.Add("a reverse wish should cost speed instead of sliding along the old facing.");

            pose = new EnemyPose
            {
                PlanarVelocity = new Vector3(5f, 0f, 0f),
                Yaw = 0f,
            };
            EnemyMotor.Step(ref pose, tuning, 0.1f, Vector3.zero, 40f);
            ExpectNear(failures, "turn rate", pose.Yaw, 7f);
            ExpectNear(failures, "turn leaves velocity x", pose.PlanarVelocity.x, 4.2f);
            ExpectNear(failures, "turn leaves velocity z", pose.PlanarVelocity.z, 0f);
        }

        static void CheckHealth(List<string> failures)
        {
            var host = new GameObject("~phase1-health-test");
            try
            {
                int calls = 0;
                MechHealth health = host.AddComponent<MechHealth>();
                health.Initialize(30f);
                health.OnMechDestroyed += _ => calls++;
                health.ApplyDamage(10f);
                ExpectNear(failures, "health after a hit", health.Hp, 20f);
                if (calls != 0)
                    failures.Add("OnMechDestroyed should wait until health reaches 0.");

                health.ApplyDamage(25f);
                if (calls != 1 || health.Alive)
                    failures.Add("OnMechDestroyed should fire once when health reaches 0.");

                health.ApplyDamage(5f);
                if (calls != 1)
                    failures.Add("OnMechDestroyed should not fire again after the mech is already destroyed.");
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        static void CheckAimPoint(List<string> failures)
        {
            Vector3 miss = ShotAim.Point(Vector3.zero, Vector3.forward, false, Vector3.one, 30f);
            ExpectNear(failures, "reticle air x", miss.x, 0f);
            ExpectNear(failures, "reticle air z", miss.z, 30f);
            Vector3 hit = ShotAim.Point(Vector3.zero, Vector3.forward, true, new Vector3(1f, 2f, 3f), 30f);
            if (hit != new Vector3(1f, 2f, 3f))
                failures.Add("the reticle should sit on the muzzle hit.");
        }

        static void Expect(List<string> failures, string label, float actual, float expected)
        {
            if (actual != expected)
                failures.Add(label + " expected " + expected.ToString("0.###") + " got " + actual.ToString("0.###"));
        }

        static void ExpectNear(List<string> failures, string label, float actual, float expected)
        {
            if (Mathf.Abs(actual - expected) > 0.001f)
                failures.Add(label + " expected " + expected.ToString("0.###") + " got " + actual.ToString("0.###"));
        }
    }
}
