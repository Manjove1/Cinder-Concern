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
            CheckSight(failures);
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

        static void CheckSight(List<string> failures)
        {
            int mask = EnemySenses.SightMask;
            if ((mask & (1 << 0)) == 0)
                failures.Add("sight mask dropped the default layer, so walls would be invisible.");
            if ((mask & (1 << 2)) == 0)
                failures.Add("sight mask dropped Ignore Raycast, so the player body would be invisible.");

            if (EnemySenses.MayFire(EnemyState.Fire, true) != true)
                failures.Add("clear LOS in the fire state should still fire.");
            if (EnemySenses.MayFire(EnemyState.Fire, false))
                failures.Add("broken LOS should block fire.");
            if (EnemySenses.MayFire(EnemyState.Approach, true))
                failures.Add("approach should not fire just because LOS is clear.");
            if (EnemySenses.StateAfterSight(EnemyState.Fire, false) != EnemyState.Approach)
                failures.Add("broken LOS should leave the fire band by approaching.");
            if (EnemySenses.StateAfterSight(EnemyState.Strafe, false) != EnemyState.Approach)
                failures.Add("broken LOS should not strafe from the live angle.");
            if (EnemySenses.StateAfterSight(EnemyState.Retreat, false) != EnemyState.Retreat)
                failures.Add("broken LOS should still retreat.");
            if (EnemySenses.ResolveState(EnemyState.Fire, 1f, 14f, 16f, true) != EnemyState.Fire)
                failures.Add("one frame between 10° and 18° should not leave Fire.");
            if (EnemySenses.ResolveState(EnemyState.Strafe, 1f, 14f, 12f, true) != EnemyState.Strafe)
                failures.Add("one frame between 10° and 18° should not leave Strafe.");
            if (EnemySenses.ResolveState(EnemyState.Approach, 1f, 14f, 0f, true) != EnemyState.Fire)
                failures.Add("clear LOS in range and in angle should reach Fire.");
            if (EnemySenses.ResolveState(EnemyState.Strafe, 1f, 14f, 40f, false) != EnemyState.Approach)
                failures.Add("broken LOS should approach instead of using the live angle.");
            if (EnemySenses.ResolveState(EnemyState.Fire, 0.2f, 10f, 0f, true) != EnemyState.Retreat)
                failures.Add("low HP should retreat even while aimed.");
            float blockedDwell = 0.2f;
            if (EnemySenses.AdvanceState(EnemyState.Fire, 1f, 14f, 30f, true, 1f / 60f, ref blockedDwell) != EnemyState.Fire)
                failures.Add("a state should not change again inside the 0.25 s dwell.");
            float retreatDwell = 0.2f;
            if (EnemySenses.AdvanceState(EnemyState.Fire, 0.2f, 14f, 0f, true, 1f / 60f, ref retreatDwell) != EnemyState.Retreat)
                failures.Add("retreat on low HP should ignore the dwell.");

            Vector3 strafeHidden = EnemySenses.MoveAim(false, EnemyState.Strafe, new Vector3(0f, 0f, 8f), new Vector3(2f, 0f, 1f));
            if (strafeHidden != new Vector3(2f, 0f, 1f))
                failures.Add("broken LOS should not keep a strafe on the live player.");
            CheckPillarDwell(failures);

            Vector3 live = new Vector3(0f, 0f, 8f);
            Vector3 known = new Vector3(2f, 0f, 1f);
            Vector3 hidden = EnemySenses.MoveAim(false, EnemyState.Fire, live, known);
            if (hidden != known)
                failures.Add("broken LOS should approach the last known position.");
            Vector3 seen = EnemySenses.MoveAim(true, EnemyState.Approach, live, known);
            if (seen != live)
                failures.Add("clear LOS should approach the live player.");

            if (EnemySenses.AtLastKnown(true, EnemyState.Approach, known, known, false))
                failures.Add("clear LOS should not hold at the last known point.");
            if (EnemySenses.AtLastKnown(false, EnemyState.Retreat, known, known, false))
                failures.Add("retreat should walk to the live player, not hold at the last known point.");
            if (!EnemySenses.AtLastKnown(false, EnemyState.Approach, known, known, false))
                failures.Add("broken LOS on the last known point should hold instead of reversing at the live player.");
            Vector3 insideArrive = known + new Vector3(0f, 0f, CombatTuning.EnemySearchArriveRadius * 0.9f);
            if (!EnemySenses.AtLastKnown(false, EnemyState.Approach, insideArrive, known, false))
                failures.Add("inside the arrival radius with broken LOS should hold.");
            Vector3 pastDepart = known + new Vector3(0f, 0f, CombatTuning.EnemySearchDepartRadius * 1.1f);
            if (EnemySenses.AtLastKnown(false, EnemyState.Approach, pastDepart, known, false))
                failures.Add("outside the arrival radius with broken LOS should keep walking to the last known point.");
            if (EnemySenses.AtLastKnown(false, EnemyState.Approach, pastDepart, known, true))
                failures.Add("past the departure radius should release the hold.");
            Vector3 betweenRadii = known + new Vector3(
                0f,
                0f,
                (CombatTuning.EnemySearchArriveRadius + CombatTuning.EnemySearchDepartRadius) * 0.5f);
            if (!EnemySenses.AtLastKnown(false, EnemyState.Approach, betweenRadii, known, true))
                failures.Add("between the two radii the hold should latch, or the waypoint leg oscillates.");
            if (EnemySenses.AtLastKnown(false, EnemyState.Approach, betweenRadii, known, false))
                failures.Add("between the two radii a fresh leg should still walk, not hold early.");
            // Locals, not the consts directly: a constant comparison folds at compile time and
            // makes the failure branch unreachable (CS0162), so the guard would never be a real check.
            float arriveRadius = CombatTuning.EnemySearchArriveRadius;
            float brakingDistance = CombatTuning.EnemyMaxSpeed * CombatTuning.EnemyMaxSpeed
                / (2f * CombatTuning.EnemyAcceleration);
            if (arriveRadius <= brakingDistance)
                failures.Add("arrival radius is inside the braking distance, so the hold overshoots and re-arms the leg.");

            Vector3 unityLeft = Quaternion.Euler(0f, -35f, 0f) * Vector3.forward;
            if (Vector3.Angle(unityLeft, EnemyMotor.FlatForward(-35f)) > 0.1f)
                failures.Add("whisker yaw does not match Unity's forward.");

            EnemySenses.AvoidSteer open = EnemySenses.Resolve(0f, 1.5f, 35f, 1.5f, 0.2f, 0.2f);
            if (open.Steering || open.SpeedScale < 1f)
                failures.Add("a clear forward ray should not steer.");

            EnemySenses.AvoidSteer blocked = EnemySenses.Resolve(0f, 1.5f, 35f, 0.4f, 1.5f, 0.2f);
            if (!blocked.Steering || !(blocked.SpeedScale < 1f))
                failures.Add("a forward wall should steer and slow.");
            if (Vector3.Angle(blocked.Direction, unityLeft) > 0.1f || !(blocked.Direction.x < -0.2f))
                failures.Add("the clearer left whisker should steer toward -X.");
            if (Mathf.Abs(Mathf.DeltaAngle(EnemyMotor.YawToward(blocked.Direction), -35f)) > 0.1f)
                failures.Add("avoid heading should be the whisker yaw.");

            int side = 0;
            int reversals = 0;
            for (int i = 0; i < 60; i++)
            {
                float leftClear = (i % 2) == 0 ? 0.3f : 0.25f;
                float rightClear = (i % 2) == 0 ? 0.25f : 0.3f;
                EnemySenses.AvoidSteer shuttle = EnemySenses.Resolve(0f, 1.5f, 35f, 0.2f, leftClear, rightClear, side);
                if (side != 0 && shuttle.Side != side)
                    reversals++;
                side = shuttle.Side;
                if (!shuttle.Steering || shuttle.SpeedScale < 0.5f)
                    failures.Add("a blocked whisker should keep sliding instead of crawling.");
                if (i == 59 && Vector3.Angle(shuttle.Direction, EnemyMotor.FlatForward(-90f)) > 1f)
                    failures.Add("a face blocked on both whiskers should slide along the wall.");
            }

            if (reversals != 0)
                failures.Add("whisker noise reversed the slide " + reversals + " times.");
            EnemySenses.AvoidSteer opened = EnemySenses.Resolve(0f, 1.5f, 35f, 0.3f, 1.5f, 0.1f, 1);
            if (opened.Side != -1)
                failures.Add("a clearly open side should override the remembered whisker.");

            var tuning = new EnemyTuning { MaxSpeed = 5f, Acceleration = 8f, TurnRate = 70f };
            var pose = new EnemyPose
            {
                PlanarVelocity = new Vector3(0f, 0f, 5f),
                Yaw = 0f,
            };
            EnemyMotor.Step(ref pose, tuning, 0.1f, blocked.Direction, EnemyMotor.YawToward(blocked.Direction), blocked.SpeedScale);
            if (!(pose.Yaw < 0f))
                failures.Add("avoidance should yaw toward the open whisker before contact.");
            if (!(pose.PlanarVelocity.magnitude < 4f) || !(pose.PlanarVelocity.x < 0f))
                failures.Add("avoidance should cut speed and pick up the left whisker.");
            if (!(pose.Position.z < 0.4f))
                failures.Add("the avoid step reached the wall. z " + pose.Position.z.ToString("0.00"));

            CheckSightWorld(failures);
        }

        /// <summary>
        /// Old rule: Choose, then Fire with no LOS becomes Approach and Strafe is kept.
        /// That flips every time the live angle crosses 15°.
        /// </summary>
        static void CheckPillarDwell(List<string> failures)
        {
            const int frames = 1500;
            const float dt = 1f / 60f;
            int before = 0;
            int after = 0;
            int worstSecond = 0;
            int secondCount = 0;
            int secondIndex = 0;
            EnemyState oldState = EnemyState.Fire;
            EnemyState state = EnemyState.Fire;
            float dwell = 0f;
            bool fired = false;
            for (int i = 0; i < frames; i++)
            {
                int span = 1 + (i / 17) % 4;
                float angle = ((i / span) % 2) == 0 ? 8f : 22f;
                EnemyState oldChosen = EnemyBrain.Choose(1f, 14f, angle);
                EnemyState oldMapped = oldChosen == EnemyState.Fire ? EnemyState.Approach : oldChosen;
                if (oldMapped != oldState)
                {
                    before++;
                    oldState = oldMapped;
                    int second = i / 60;
                    if (second != secondIndex)
                    {
                        if (secondCount > worstSecond)
                            worstSecond = secondCount;
                        secondCount = 0;
                        secondIndex = second;
                    }

                    secondCount++;
                }

                state = EnemySenses.AdvanceState(state, 1f, 14f, angle, false, dt, ref dwell);
                if (state != oldState && state != EnemyState.Approach && state != EnemyState.Fire)
                    fired = true;
                if (EnemySenses.MayFire(state, false))
                    fired = true;
            }

            if (secondCount > worstSecond)
                worstSecond = secondCount;

            int changes = 0;
            EnemyState held = EnemyState.Fire;
            dwell = 0f;
            for (int i = 0; i < frames; i++)
            {
                int span = 1 + (i / 17) % 4;
                float angle = ((i / span) % 2) == 0 ? 8f : 22f;
                EnemyState next = EnemySenses.AdvanceState(held, 1f, 14f, angle, false, dt, ref dwell);
                if (next != held)
                    changes++;
                held = next;
            }

            after = changes;
            Debug.Log("Phase 1 pillar dwell before " + before + " worst-second " + worstSecond + " after " + after);
            if (after >= 6)
                failures.Add("pillar LOS changed state " + after + " times in 25 s.");
            if (held != EnemyState.Approach || fired)
                failures.Add("pillar LOS should stay in approach and not fire.");

            dwell = 0f;
            EnemyState open = EnemySenses.AdvanceState(EnemyState.Approach, 1f, 14f, 0f, true, dt, ref dwell);
            if (open != EnemyState.Fire || !EnemySenses.MayFire(open, true))
                failures.Add("clear LOS in range and in angle should enter Fire and fire.");
        }

        static void CheckSightWorld(List<string> failures)
        {
            GameObject player = null;
            GameObject torso = null;
            GameObject wall = null;
            GameObject blocker = null;
            GameObject cover = null;
            GameObject flushEnemy = null;
            GameObject flushWall = null;
            GameObject farPlayer = null;
            GameObject farTorso = null;
            try
            {
                player = new GameObject("~los-player");
                player.layer = 2;
                player.transform.position = new Vector3(80f, 0f, 80f);
                torso = new GameObject("Torso");
                torso.transform.SetParent(player.transform, false);
                torso.transform.localPosition = new Vector3(0f, 1.35f, 0f);
                CharacterController body = player.AddComponent<CharacterController>();
                body.height = 2.2f;
                body.radius = 0.55f;
                body.center = new Vector3(0f, 1.1f, 0f);

                wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.name = "~los-wall";
                wall.transform.position = new Vector3(80f, 1.5f, 85f);
                wall.transform.localScale = new Vector3(6f, 4f, 1f);

                Vector3 eye = new Vector3(80f, 1.2f, 90f);
                Physics.SyncTransforms();
                Vector3 aim = EnemySenses.PlayerAimPoint(player.transform);
                if (EnemySenses.TryLineOfSight(eye, aim, player.transform, out _))
                    failures.Add("a wall between the eye and the player should block fire.");

                Object.DestroyImmediate(wall);
                wall = null;
                // A controller added this frame is not in the query world until it is cycled.
                body.enabled = false;
                body.enabled = true;
                Physics.SyncTransforms();
                if (!EnemySenses.TryLineOfSight(eye, aim, player.transform, out RaycastHit clearHit)
                    || !EnemySenses.IsPlayerBody(player.transform, clearHit.collider))
                {
                    Vector3 to = aim - eye;
                    float span = to.magnitude;
                    RaycastHit raw = default;
                    bool any = span > 0.05f && Physics.Raycast(
                        eye, to / span, out raw, span, EnemySenses.SightMask, QueryTriggerInteraction.Ignore);
                    string hitName = any ? raw.collider.name + " layer " + raw.collider.gameObject.layer : "none";
                    failures.Add("clear LOS should hit the player body. ray hit " + hitName
                        + " bounds " + body.bounds.ToString());
                }

                blocker = GameObject.CreatePrimitive(PrimitiveType.Cube);
                blocker.name = "~los-enemy";
                blocker.transform.position = new Vector3(80f, 1.2f, 85f);
                blocker.transform.localScale = new Vector3(2f, 2f, 1f);
                blocker.AddComponent<EnemyMechController>();
                Physics.SyncTransforms();
                if (EnemySenses.TryLineOfSight(eye, aim, player.transform, out _))
                    failures.Add("another enemy between the eye and the player should block fire.");

                blocker.transform.position = new Vector3(80f, 1f, 100.5f);
                blocker.transform.localScale = new Vector3(2f, 2f, 0.6f);
                Vector3 probeOrigin = new Vector3(80f, 1f, 100f);
                float probe = CombatTuning.EnemyAvoidDistance;
                Physics.SyncTransforms();
                float throughEnemy = EnemySenses.WallClearance(
                    probeOrigin, Vector3.forward, probe, null, player.transform);
                if (throughEnemy < probe - 0.001f)
                    failures.Add("avoidance should ignore other enemies. clearance " + throughEnemy.ToString("0.00"));

                cover = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cover.name = "~los-cover";
                cover.transform.position = new Vector3(80f, 1f, 101.3f);
                cover.transform.localScale = new Vector3(3f, 3f, 0.2f);
                Physics.SyncTransforms();
                float toCover = EnemySenses.WallClearance(
                    probeOrigin, Vector3.forward, probe, null, player.transform);
                if (toCover >= probe - 0.001f || toCover < 0.8f)
                    failures.Add("avoidance should see the wall behind an enemy. clearance " + toCover.ToString("0.00"));

                flushEnemy = new GameObject("~los-flush");
                flushEnemy.transform.position = new Vector3(140f, 0f, 120f);
                CharacterController capsule = flushEnemy.AddComponent<CharacterController>();
                capsule.height = 2f;
                capsule.radius = 0.5f;
                capsule.center = new Vector3(0f, 1f, 0f);
                flushWall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                flushWall.name = "~los-flush-wall";
                flushWall.transform.position = new Vector3(140f, 1.2f, 121f);
                flushWall.transform.localScale = new Vector3(4f, 3f, 1f);
                farPlayer = new GameObject("~los-far");
                farPlayer.layer = 2;
                farPlayer.transform.position = new Vector3(140f, 0f, 128f);
                farTorso = new GameObject("Torso");
                farTorso.transform.SetParent(farPlayer.transform, false);
                farTorso.transform.localPosition = new Vector3(0f, 1.35f, 0f);
                CharacterController farBody = farPlayer.AddComponent<CharacterController>();
                farBody.height = 2.2f;
                farBody.radius = 0.55f;
                farBody.center = new Vector3(0f, 1.1f, 0f);
                capsule.enabled = false;
                capsule.enabled = true;
                farBody.enabled = false;
                farBody.enabled = true;
                Physics.SyncTransforms();
                Vector3 centre = flushEnemy.transform.position + Vector3.up * capsule.center.y;
                Vector3 farAim = EnemySenses.PlayerAimPoint(farPlayer.transform);
                if (EnemySenses.TryLineOfSight(centre, farAim, farPlayer.transform, out RaycastHit flushHit))
                {
                    string hitName = flushHit.collider != null ? flushHit.collider.name : "none";
                    failures.Add("flush against a wall should block LOS from the capsule centre. hit " + hitName);
                }
            }
            finally
            {
                Object.DestroyImmediate(farTorso);
                Object.DestroyImmediate(farPlayer);
                Object.DestroyImmediate(flushWall);
                Object.DestroyImmediate(flushEnemy);
                Object.DestroyImmediate(cover);
                Object.DestroyImmediate(blocker);
                Object.DestroyImmediate(wall);
                Object.DestroyImmediate(torso);
                Object.DestroyImmediate(player);
            }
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
