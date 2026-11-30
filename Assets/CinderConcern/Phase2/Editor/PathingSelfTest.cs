#if UNITY_EDITOR
using System.Globalization;
using System.Text;
using CinderConcern.Phase1;
using UnityEngine;

namespace CinderConcern.Phase2
{
    /// <summary>
    /// Editor assembly only. This file lives under Phase2/Editor, so a player build does not compile or run it.
    /// Measured 2026-11-29, seed 1, CorridorAndPocket. Player at the south entry (0, 0.10, -10).
    /// Enemy at the pocket-side spawn (10, 0.10, 14). The simplified mover reached the search-hold
    /// radius in 6.14s (minimum 3.41m) without entering solid geometry. NavMesh was not added.
    /// </summary>
    public static class PathingSelfTest
    {
        public const int PocketSeed = 1;

        public static string Execute()
        {
            System.Collections.Generic.List<string> failures = Run();
            if (failures.Count == 0)
                return "Pathing self-test passed. The pocket mover reached the player. NavMesh was not added.";
            return string.Join("\n", failures);
        }

        public static System.Collections.Generic.List<string> Run()
        {
            var failures = new System.Collections.Generic.List<string>();
            ProbeResult result = Probe();
            if (result.Grammar != RoomGrammar.CorridorAndPocket)
                failures.Add("seed " + PocketSeed + " should be the corridor-and-pocket room.");
            if (!Near(result.Player, new Vector3(0f, 0.1f, -10f)) || !Near(result.EnemyStart, new Vector3(10f, 0.1f, 14f)))
                failures.Add("the probe should stand the player at the south entry and the enemy at the pocket-side spawn.");
            if (!result.Reached || result.Pinned)
                failures.Add("the simplified mover pinned in the pocket room. " + result.Report);
            if (result.InsideSolidFrames != 0)
                failures.Add("the mover passed through solid geometry. " + result.Report);
            if (result.LowestY < -1f)
                failures.Add("the mover fell out of the room. " + result.Report);
            if (result.MinDistance > CombatTuning.EnemySearchDepartRadius)
                failures.Add("the mover did not reach the player. " + result.Report);
            return failures;
        }

        public static ProbeResult Probe()
        {
            var result = new ProbeResult();
            ArenaData data = ArenaGenerator.Generate(PocketSeed);
            GameObject playerObject = null;
            EnemyMechController enemy = null;
            try
            {
                if (data == null || data.Root == null || data.Room == null)
                {
                    result.Report = "pocket seed " + PocketSeed + " did not generate a room.";
                    return result;
                }

                result.Grammar = data.Room.Grammar;
                if (data.Room.Grammar != RoomGrammar.CorridorAndPocket || data.Room.Repaired)
                {
                    result.Report = "seed " + PocketSeed + " is " + data.Room.Grammar
                        + (data.Room.Repaired ? " repaired" : "") + ", not an intact corridor-and-pocket.";
                    return result;
                }

                Vector3 offset = new Vector3(2500f, 0f, 2500f);
                data.Root.transform.position = offset;
                Vector3 playerLocal = data.PlayerSpawn;
                Vector3 enemyLocal = PocketEnd(data, playerLocal);
                result.Player = playerLocal;
                result.EnemyStart = enemyLocal;

                playerObject = new GameObject("PathingPlayer");
                playerObject.transform.position = offset + playerLocal;
                MechHealth health = playerObject.AddComponent<MechHealth>();
                health.Initialize(100000f);

                enemy = Phase1Bootstrap.SpawnEnemy(offset + enemyLocal, health, 1);
                CharacterController body = enemy.GetComponent<CharacterController>();
                body.enabled = false;
                body.enabled = true;
                Physics.SyncTransforms();

                const float dt = 0.02f;
                const float timeLimit = 25f;
                const float stallWindow = 8f;
                float reach = CombatTuning.EnemySearchDepartRadius;
                float travelled = 0f;
                float sinceClose = 0f;
                float anchor = Planar(enemy.transform.position, playerObject.transform.position);
                result.StartDistance = anchor;
                result.MinDistance = anchor;
                var trace = new StringBuilder();
                float nextTrace = 0f;
                Vector3 previous = enemy.transform.position;
                result.LowestY = enemy.transform.position.y;

                while (travelled < timeLimit)
                {
                    enemy.Simulate(dt);
                    travelled += dt;
                    Vector3 now = enemy.transform.position;
                    float distance = Planar(now, playerObject.transform.position);
                    if (distance < result.MinDistance)
                        result.MinDistance = distance;
                    if (now.y < result.LowestY)
                        result.LowestY = now.y;

                    Vector3 local = now - offset;
                    if (ArenaGenerator.OverlapsSolid(data.Room, local, 0.45f))
                        result.InsideSolidFrames++;
                    result.Frames++;

                    if (distance < anchor - 0.25f)
                    {
                        anchor = distance;
                        sinceClose = 0f;
                    }
                    else
                    {
                        sinceClose += dt;
                    }

                    if (travelled + 0.0001f >= nextTrace)
                    {
                        if (trace.Length > 0)
                            trace.Append(" ");
                        trace.Append(travelled.ToString("0.0", CultureInfo.InvariantCulture));
                        trace.Append(":");
                        trace.Append(Format(local));
                        trace.Append("/");
                        trace.Append(distance.ToString("0.0", CultureInfo.InvariantCulture));
                        nextTrace += 1f;
                    }

                    if (distance <= reach)
                    {
                        result.Reached = true;
                        result.Seconds = travelled;
                        break;
                    }

                    float step = Planar(now, previous);
                    previous = now;
                    if (sinceClose >= stallWindow && step < 0.05f)
                    {
                        result.Pinned = true;
                        result.Seconds = travelled;
                        result.PinPosition = local;
                        break;
                    }

                    if (sinceClose >= stallWindow && distance > reach)
                    {
                        result.Pinned = true;
                        result.Seconds = travelled;
                        result.PinPosition = local;
                        break;
                    }
                }

                if (!result.Reached && !result.Pinned)
                {
                    result.Pinned = true;
                    result.Seconds = travelled;
                    result.PinPosition = enemy.transform.position - offset;
                }

                result.FinalDistance = Planar(enemy.transform.position, playerObject.transform.position);
                result.EndState = enemy.State;
                result.Trace = trace.ToString();
                result.Report = Describe(result);
                return result;
            }
            finally
            {
                if (enemy != null)
                    Object.DestroyImmediate(enemy.gameObject);
                if (playerObject != null)
                    Object.DestroyImmediate(playerObject);
                if (data != null && data.Root != null)
                    Object.DestroyImmediate(data.Root);
                ShotCleanup();
            }
        }

        static string Describe(ProbeResult result)
        {
            var text = new StringBuilder();
            text.Append("seed ").Append(PocketSeed.ToString(CultureInfo.InvariantCulture));
            text.Append(" grammar ").Append(result.Grammar);
            text.Append(" player ").Append(Format(result.Player));
            text.Append(" enemy ").Append(Format(result.EnemyStart));
            text.Append(" start ").Append(result.StartDistance.ToString("0.00", CultureInfo.InvariantCulture)).Append("m");
            text.Append(" min ").Append(result.MinDistance.ToString("0.00", CultureInfo.InvariantCulture)).Append("m");
            text.Append(" final ").Append(result.FinalDistance.ToString("0.00", CultureInfo.InvariantCulture)).Append("m");
            text.Append(" t ").Append(result.Seconds.ToString("0.00", CultureInfo.InvariantCulture)).Append("s");
            text.Append(" state ").Append(result.EndState);
            text.Append(" lowY ").Append(result.LowestY.ToString("0.00", CultureInfo.InvariantCulture));
            text.Append(" solidFrames ").Append(result.InsideSolidFrames).Append("/").Append(result.Frames);
            if (result.Reached)
                text.Append(" outcome reached");
            else if (result.Pinned)
                text.Append(" outcome pinned at ").Append(Format(result.PinPosition));
            else
                text.Append(" outcome unfinished");
            text.Append(" trace ").Append(result.Trace);
            return text.ToString();
        }

        static Vector3 PocketEnd(ArenaData data, Vector3 player)
        {
            float wallX = 0f;
            bool foundWall = false;
            ArenaVolume[] volumes = data.Room.Volumes;
            for (int i = 0; i < volumes.Length; i++)
            {
                ArenaVolume volume = volumes[i];
                if (volume.Kind != VolumeKind.Wall || Shell(volume))
                    continue;
                wallX = volume.Position.x;
                foundWall = true;
                break;
            }

            Vector3 best = player;
            float bestScore = -1f;
            if (data.EnemySpawns != null)
            {
                for (int i = 0; i < data.EnemySpawns.Length; i++)
                {
                    Vector3 spawn = data.EnemySpawns[i];
                    float score = Planar(spawn, player);
                    if (foundWall && Mathf.Abs(wallX) > 0.01f && Mathf.Sign(spawn.x) == Mathf.Sign(wallX))
                        score += 1000f;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = spawn;
                    }
                }
            }

            return best;
        }

        static bool Shell(ArenaVolume volume)
        {
            if (Mathf.Abs(volume.Position.z - 22f) < 0.05f && Mathf.Abs(volume.Position.x) < 0.05f)
                return true;
            if (Mathf.Abs(volume.Position.z + 18f) < 0.05f && Mathf.Abs(volume.Position.x) < 0.05f)
                return true;
            return Mathf.Abs(Mathf.Abs(volume.Position.x) - 17f) < 0.05f && volume.Size.z >= 30f;
        }

        static bool Near(Vector3 a, Vector3 b)
        {
            return (a - b).sqrMagnitude < 0.0001f;
        }

        static float Planar(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        static string Format(Vector3 value)
        {
            return value.x.ToString("0.00", CultureInfo.InvariantCulture)
                + ","
                + value.y.ToString("0.00", CultureInfo.InvariantCulture)
                + ","
                + value.z.ToString("0.00", CultureInfo.InvariantCulture);
        }

        static void ShotCleanup()
        {
            GameObject[] all = Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include);
            for (int i = 0; i < all.Length; i++)
            {
                GameObject go = all[i];
                if (go == null)
                    continue;
                if (go.name == "Shot" || go.name == "One shot audio")
                    Object.DestroyImmediate(go);
            }
        }

        public struct ProbeResult
        {
            public RoomGrammar Grammar;
            public Vector3 Player;
            public Vector3 EnemyStart;
            public Vector3 PinPosition;
            public EnemyState EndState;
            public float StartDistance;
            public float MinDistance;
            public float FinalDistance;
            public float Seconds;
            public float LowestY;
            public int InsideSolidFrames;
            public int Frames;
            public bool Reached;
            public bool Pinned;
            public string Trace;
            public string Report;
        }
    }
}
#endif
