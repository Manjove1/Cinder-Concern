#if UNITY_EDITOR
using System.Collections.Generic;
using System.Reflection;
using CinderConcern.Phase0;
using CinderConcern.Phase2;
using UnityEngine;

namespace CinderConcern.Phase1
{
    /// <summary>
    /// Editor assembly only. This file lives under Phase1/Editor, so a player build does not compile or run it.
    /// </summary>
    public static class CoverSelfTest
    {
        public static void Report()
        {
            List<string> failures = Run();
            for (int i = 0; i < failures.Count; i++)
                Debug.LogError("Cover self-test: " + failures[i]);
            if (failures.Count == 0)
                Debug.Log("Cover self-test passed.");
        }

        public static List<string> Run()
        {
            var failures = new List<string>();
            CheckBlockedAndClear(failures);
            CheckStateIgnoresCover(failures);
            CheckAuthoredCover(failures);
            CheckGeneratedCover(failures);
            return failures;
        }

        static void CheckBlockedAndClear(List<string> failures)
        {
            GameObject player = null;
            GameObject enemy = null;
            GameObject cover = null;
            Vector3 start = Vector3.zero;
            EnemyState state = EnemyState.Approach;
            try
            {
                player = MakePlayer(new Vector3(400f, 0f, 408f));
                enemy = MakeEnemy(new Vector3(400f, 0f, 400f));
                cover = Greybox.Cube("Cover", new Vector3(400f, 1.1f, 404f), new Vector3(4f, 3f, 0.6f), Color.gray);
                CoverVolume.Mark(cover);
                CharacterController body = enemy.GetComponent<CharacterController>();
                Collider coverCollider = cover.GetComponent<Collider>();
                start = enemy.transform.position;
                state = enemy.GetComponent<EnemyMechController>().State;
                Cycle(body);
                Cycle(player.GetComponent<CharacterController>());
                Physics.SyncTransforms();

                if (coverCollider == null || coverCollider.isTrigger)
                    failures.Add("cover should be a solid collider.");
                if (coverCollider != null && (EnemySenses.SightMask & (1 << cover.layer)) == 0)
                    failures.Add("the sight ray does not include the cover layer.");

                Vector3 aim = EnemySenses.PlayerAimPoint(player.transform);
                if (!EnemySenses.TrySightOrigin(body, aim, out Vector3 blockedOrigin))
                    failures.Add("sight origin was inside a collider while cover stood between them.");
                else if (!OriginClear(body, blockedOrigin))
                    failures.Add("blocked sight started inside a collider.");
                if (EnemySenses.HasLineOfSight(body, aim, player.transform, out _, out _))
                    failures.Add("cover between the enemy and the player should block LOS.");

                coverCollider.enabled = false;
                Physics.SyncTransforms();
                if (!EnemySenses.TrySightOrigin(body, aim, out Vector3 clearOrigin))
                    failures.Add("sight origin was inside a collider after cover was disabled.");
                else if (!OriginClear(body, clearOrigin))
                    failures.Add("clear sight started inside a collider.");
                if (!EnemySenses.HasLineOfSight(body, aim, player.transform, out RaycastHit clear, out _))
                    failures.Add("disabling the cover should clear LOS.");
                else if (!EnemySenses.IsPlayerBody(player.transform, clear.collider))
                    failures.Add("clear LOS should hit the player.");

                if ((enemy.transform.position - start).sqrMagnitude > 0.0001f)
                    failures.Add("the LOS check moved the enemy.");
                if (enemy.GetComponent<EnemyMechController>().State != state)
                    failures.Add("the LOS check changed the enemy state.");
            }
            finally
            {
                Object.DestroyImmediate(cover);
                Object.DestroyImmediate(enemy);
                Object.DestroyImmediate(player);
            }
        }

        static void CheckStateIgnoresCover(List<string> failures)
        {
            GameObject cover = Greybox.Cube("Cover", new Vector3(420f, 1f, 420f), new Vector3(2f, 2f, 2f), Color.gray);
            CoverVolume.Mark(cover);
            try
            {
                StateSample withCover = SampleStates();
                Object.DestroyImmediate(cover);
                cover = null;
                Physics.SyncTransforms();
                StateSample without = SampleStates();
                if (!SameSample(withCover, without))
                    failures.Add("state selection changed because a cover volume existed.");
                if (System.Enum.GetNames(typeof(EnemyState)).Length != 4)
                    failures.Add("cover added an enemy state.");
            }
            finally
            {
                if (cover != null)
                    Object.DestroyImmediate(cover);
            }
        }

        static void CheckAuthoredCover(List<string> failures)
        {
            CheckGreyboxPillar(failures);

            GameObject player = new GameObject("~cover-authored-player");
            GameObject encounter = null;
            try
            {
                MechHealth health = player.AddComponent<MechHealth>();
                encounter = Phase2Encounter.SpawnCombat(health, new SpawnBill(), 1f, 1f, 1f, null, null);
                Vector3 shift = new Vector3(300f, 0f, 300f);
                encounter.transform.position = shift;
                Physics.SyncTransforms();
                Bounds playable = new Bounds(new Vector3(0f, -0.5f, 6f) + shift, new Vector3(56f, 1f, 44f));
                if (!RoomBlocks(encounter, playable))
                    failures.Add("the hand-authored combat arena has no cover volume that blocks LOS.");
            }
            finally
            {
                if (encounter != null)
                    Object.DestroyImmediate(encounter);
                Object.DestroyImmediate(player);
            }
        }

        static void CheckGreyboxPillar(List<string> failures)
        {
            FieldInfo field = typeof(Phase0Bootstrap).GetField("authoredArena", BindingFlags.NonPublic | BindingFlags.Static);
            MethodInfo build = typeof(Phase0Bootstrap).GetMethod("BuildArena", BindingFlags.NonPublic | BindingFlags.Static);
            GameObject previous = field != null ? field.GetValue(null) as GameObject : null;
            if (build == null || field == null)
            {
                failures.Add("the authored arena could not be built for the cover check.");
                return;
            }

            build.Invoke(null, null);
            GameObject arena = field.GetValue(null) as GameObject;
            try
            {
                if (arena == null)
                {
                    failures.Add("the authored arena did not build.");
                    return;
                }

                arena.transform.position = new Vector3(300f, 0f, 300f);
                Physics.SyncTransforms();
                Transform pillar = arena.transform.Find("Pillar");
                if (pillar == null || pillar.GetComponent<CoverVolume>() == null)
                {
                    failures.Add("the hand-authored pillar is not a cover volume.");
                    return;
                }

                Collider floor = FindFloor(arena);
                if (floor == null || !RoomBlocks(arena, floor.bounds))
                    failures.Add("the hand-authored arena has no cover volume that blocks LOS.");
            }
            finally
            {
                if (arena != null && arena != previous)
                    Object.DestroyImmediate(arena);
                field.SetValue(null, previous);
            }
        }

        static void CheckGeneratedCover(List<string> failures)
        {
            var seen = new bool[4];
            var entry = new Vector3(0f, 0.1f, -10f);
            var anchors = new[] { new Vector3(0f, 0f, 12f) };
            for (int seed = 1; seed <= 24; seed++)
            {
                for (int alert = 0; alert <= 4; alert += 4)
                {
                    ArenaRoom room = ArenaGenerator.Build(
                        NodeType.Combat,
                        ArenaGenerator.GeneratedId,
                        null,
                        null,
                        alert,
                        seed,
                        entry,
                        anchors);
                    if (room == null)
                    {
                        failures.Add("combat seed " + seed + " did not build a room.");
                        continue;
                    }

                    seen[(int)room.Grammar] = true;
                    GameObject arena = ArenaBuilder.Build(room, null);
                    arena.transform.position = new Vector3(500f, 0f, 500f);
                    Physics.SyncTransforms();
                    try
                    {
                        Collider floor = FindFloor(arena);
                        if (floor == null || !RoomBlocks(arena, floor.bounds))
                            failures.Add(room.Grammar + " alert " + alert + " seed " + seed + " has no cover that blocks LOS.");
                    }
                    finally
                    {
                        Object.DestroyImmediate(arena);
                    }
                }
            }

            for (int i = 0; i < seen.Length; i++)
            {
                if (!seen[i])
                    failures.Add("generated cover was not checked for " + (RoomGrammar)i + ".");
            }
        }

        static bool RoomBlocks(GameObject root, Bounds floor)
        {
            if (root == null)
                return false;

            CoverVolume[] covers = root.GetComponentsInChildren<CoverVolume>(true);
            for (int i = 0; i < covers.Length; i++)
            {
                Collider col = covers[i].GetComponent<Collider>();
                if (col == null || col.isTrigger)
                    continue;
                if (!TrySegment(col, floor, out Vector3 from, out Vector3 to))
                    continue;

                Vector3 delta = to - from;
                float span = delta.magnitude;
                bool blocked = Physics.Raycast(
                    from,
                    delta / span,
                    out RaycastHit hit,
                    span,
                    EnemySenses.SightMask,
                    QueryTriggerInteraction.Ignore) && hit.collider == col;
                col.enabled = false;
                Physics.SyncTransforms();
                bool still = Physics.Raycast(
                    from,
                    delta / span,
                    out RaycastHit after,
                    span,
                    EnemySenses.SightMask,
                    QueryTriggerInteraction.Ignore) && after.collider == col;
                col.enabled = true;
                if (blocked && !still)
                    return true;
            }

            return false;
        }

        static bool TrySegment(Collider cover, Bounds floor, out Vector3 from, out Vector3 to)
        {
            from = Vector3.zero;
            to = Vector3.zero;
            Vector3[] axes = { Vector3.right, Vector3.forward };
            for (int i = 0; i < axes.Length; i++)
            {
                float half = axes[i] == Vector3.right ? cover.bounds.extents.x : cover.bounds.extents.z;
                Vector3 a = cover.bounds.center - axes[i] * (half + 0.35f);
                Vector3 b = cover.bounds.center + axes[i] * (half + 0.35f);
                if (!OnFloor(floor, a) || !OnFloor(floor, b))
                    continue;
                if (EnemySenses.IsInsideAnyCollider(a) || EnemySenses.IsInsideAnyCollider(b))
                    continue;
                from = a;
                to = b;
                return true;
            }

            return false;
        }

        static bool OnFloor(Bounds floor, Vector3 point)
        {
            return point.x > floor.min.x + 0.5f
                && point.x < floor.max.x - 0.5f
                && point.z > floor.min.z + 0.5f
                && point.z < floor.max.z - 0.5f
                && point.y > floor.max.y + 0.05f
                && point.y < floor.max.y + 4f;
        }

        static Collider FindFloor(GameObject root)
        {
            Transform[] children = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < children.Length; i++)
            {
                if (children[i].name != "Floor")
                    continue;
                Collider col = children[i].GetComponent<Collider>();
                if (col != null)
                    return col;
            }

            return null;
        }

        struct StateSample
        {
            public EnemyState Blocked;
            public EnemyState Clear;
            public EnemyState Chosen;
            public Vector3 Wish;
        }

        static StateSample SampleStates()
        {
            float dwell = 0f;
            return new StateSample
            {
                Blocked = EnemySenses.AdvanceState(EnemyState.Fire, 1f, 12f, 0f, false, 0.2f, ref dwell),
                Clear = EnemySenses.ResolveState(EnemyState.Approach, 1f, 12f, 0f, true),
                Chosen = EnemyBrain.Choose(1f, 12f, 0f),
                Wish = EnemyBrain.Wish(EnemyState.Strafe, Vector3.forward, 1, 12f),
            };
        }

        static bool SameSample(StateSample a, StateSample b)
        {
            return a.Blocked == b.Blocked
                && a.Clear == b.Clear
                && a.Chosen == b.Chosen
                && (a.Wish - b.Wish).sqrMagnitude < 0.0001f;
        }

        static bool OriginClear(CharacterController body, Vector3 origin)
        {
            return !EnemySenses.InsideOwnBody(body, origin) && !EnemySenses.IsInsideAnyCollider(origin);
        }

        static GameObject MakePlayer(Vector3 position)
        {
            var player = new GameObject("~cover-player");
            player.layer = 2;
            player.transform.position = position;
            var torso = new GameObject("Torso");
            torso.transform.SetParent(player.transform, false);
            torso.transform.localPosition = new Vector3(0f, 1.35f, 0f);
            CharacterController body = player.AddComponent<CharacterController>();
            body.height = 2.2f;
            body.radius = 0.55f;
            body.center = new Vector3(0f, 1.1f, 0f);
            return player;
        }

        static GameObject MakeEnemy(Vector3 position)
        {
            var enemy = new GameObject("~cover-enemy");
            enemy.transform.position = position;
            CharacterController body = enemy.AddComponent<CharacterController>();
            body.height = 2f;
            body.radius = 0.5f;
            body.center = new Vector3(0f, 1f, 0f);
            enemy.AddComponent<EnemyMechController>();
            return enemy;
        }

        static void Cycle(CharacterController body)
        {
            if (body == null)
                return;
            body.enabled = false;
            body.enabled = true;
        }
    }
}
#endif
