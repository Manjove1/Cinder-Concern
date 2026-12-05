#if UNITY_EDITOR
using System.Collections.Generic;
using System.Globalization;
using CinderConcern.Phase0;
using CinderConcern.Phase1;
using UnityEngine;

namespace CinderConcern.Phase2
{
    /// <summary>
    /// Editor assembly only. This file lives under Phase2/Editor, so a player build does not compile or run it.
    /// </summary>
    public static class ArenaSelfTest
    {
        public static void Report()
        {
            List<string> failures = Run();
            for (int i = 0; i < failures.Count; i++)
                Debug.LogError("Arena self-test: " + failures[i]);
            if (failures.Count == 0)
                Debug.Log("Arena self-test passed.");
        }

        public static string Execute()
        {
            List<string> failures = Run();
            if (failures.Count == 0)
                return "Arena self-test passed.";
            return string.Join("\n", failures);
        }

        public static List<string> Run()
        {
            var failures = new List<string>();
            CheckHandAuthored(failures);
            CheckSameSeed(failures);
            CheckDifferentSeeds(failures);
            CheckRooms(failures);
            CheckTheme(failures);
            return failures;
        }

        static void CheckHandAuthored(List<string> failures)
        {
            var entry = new Vector3(0f, 0.1f, -10f);
            var anchors = new[] { new Vector3(0f, 0f, 12f) };
            if (ArenaGenerator.IsGenerated(NodeType.Combat, ArenaGenerator.CommanderId))
                failures.Add("commander encounters should stay off the generator.");
            if (ArenaGenerator.IsGenerated(NodeType.Combat, ArenaGenerator.RivalId))
                failures.Add("rival encounters should stay off the generator.");
            if (ArenaGenerator.Build(NodeType.Combat, ArenaGenerator.CommanderId, null, null, 0, 3, entry, anchors) != null)
                failures.Add("commander rooms stay hand-built.");
            if (ArenaGenerator.Build(NodeType.Combat, ArenaGenerator.RivalId, null, null, 0, 3, entry, anchors) != null)
                failures.Add("rival rooms stay hand-built.");
            if (!ArenaGenerator.IsGenerated(NodeType.Combat, ArenaGenerator.GeneratedId))
                failures.Add("ordinary combat nodes should use the generator.");
        }

        static void CheckSameSeed(List<string> failures)
        {
            const int seed = 11;
            ArenaData first = ArenaGenerator.Generate(seed);
            ArenaData second = ArenaGenerator.Generate(seed);
            try
            {
                if (first == null || first.Root == null || first.Room == null || second == null || second.Root == null)
                {
                    failures.Add("Generate should return a room.");
                    return;
                }

                if (first.Root.transform.Find("Dressing") != null || second.Root.transform.Find("Dressing") != null)
                    failures.Add("Generate should build geometry before the theme.");
                if (first.Root.transform.Find("Combat") == null)
                    failures.Add("Generate should build the combat geometry.");
                if (first.Room.Grammar != (RoomGrammar)new System.Random(seed).Next(4))
                    failures.Add("the grammar should come from the seed.");
                if (!SameSpawns(first, second) || CoverKey(first) != CoverKey(second))
                    failures.Add("the same seed should reproduce spawn positions and cover bounds.");
                if (first.Room.Grammar != second.Room.Grammar)
                    failures.Add("the same seed should reproduce the grammar.");
            }
            finally
            {
                DestroyRoot(first);
                DestroyRoot(second);
            }
        }

        static void CheckDifferentSeeds(List<string> failures)
        {
            var seen = new HashSet<string>();
            for (int seed = 1; seed <= 8; seed++)
            {
                ArenaData data = ArenaGenerator.Generate(seed);
                try
                {
                    if (data == null || data.Room == null)
                    {
                        failures.Add("seed " + seed + " did not generate a room.");
                        continue;
                    }

                    seen.Add((int)data.Room.Grammar + "|" + SpawnKey(data) + "|" + CoverKey(data));
                }
                finally
                {
                    DestroyRoot(data);
                }
            }

            if (seen.Count < 2)
                failures.Add("different seeds produced the same layout.");
        }

        static void CheckRooms(List<string> failures)
        {
            var grammars = new bool[4];
            var roles = new[] { SpawnRole.Grabber, SpawnRole.Ranged, SpawnRole.Rusher };
            for (int seed = 1; seed <= 40; seed++)
            {
                ArenaData data = ArenaGenerator.Generate(seed);
                try
                {
                    if (data == null || data.Root == null || data.Room == null)
                    {
                        failures.Add("seed " + seed + " did not generate a room.");
                        continue;
                    }

                    if (data.Room.Repaired)
                        failures.Add("seed " + seed + " " + data.Room.Grammar + " failed: " + data.Room.RepairReason);
                    if (data.Room.Grammar != (RoomGrammar)new System.Random(seed).Next(4))
                        failures.Add("seed " + seed + " grammar did not follow the seed.");
                    grammars[(int)data.Room.Grammar] = true;
                    if (!ClosedShell(data.Room))
                        failures.Add("seed " + seed + " is missing a closed outer wall.");
                    if (data.Cover == null || data.Cover.Length == 0)
                        failures.Add("seed " + seed + " has no cover volume.");
                    if (!ArenaGenerator.InsidePlayable(data.Room, data.PlayerSpawn))
                        failures.Add("seed " + seed + " player spawn is outside the playable volume.");
                    if (ArenaGenerator.InsidePlayable(data.Room, new Vector3(0f, 0.1f, 30f))
                        || ArenaGenerator.InsidePlayable(data.Room, new Vector3(0f, 0.1f, 21.6f)))
                        failures.Add("seed " + seed + " treats a point outside the walls as playable.");
                    if (!ArenaGenerator.HasClearPath(data.Room) || !WalksToFarSide(data.Room, data.PlayerSpawn))
                        failures.Add("seed " + seed + " has no clear path from the player spawn to the far side.");

                    if (data.EnemySpawns == null || data.EnemySpawns.Length == 0)
                        failures.Add("seed " + seed + " has no enemy spawn.");
                    else
                    {
                        for (int i = 0; i < data.EnemySpawns.Length; i++)
                            CheckSpawn(failures, data.Room, seed, "pad", i, data.EnemySpawns[i]);
                    }

                    for (int r = 0; r < roles.Length; r++)
                    {
                        for (int nth = 0; nth < 16; nth++)
                        {
                            Vector3 at = ArenaGenerator.SpawnPosition(data.Room, roles[r], nth);
                            CheckSpawn(failures, data.Room, seed, roles[r].ToString(), nth, at);
                        }
                    }

                    CheckPhysics(failures, data, seed);
                }
                finally
                {
                    DestroyRoot(data);
                }
            }

            for (int i = 0; i < grammars.Length; i++)
            {
                if (!grammars[i])
                    failures.Add("grammar " + (RoomGrammar)i + " was never generated.");
            }
        }

        static void CheckSpawn(List<string> failures, ArenaRoom room, int seed, string label, int index, Vector3 at)
        {
            if (!ArenaGenerator.InsidePlayable(room, at) || ArenaGenerator.OverlapsSolid(room, at, 0.75f))
                failures.Add("seed " + seed + " " + label + " spawn " + index + " is outside the arena or inside geometry at " + at + ".");
        }

        static void CheckPhysics(List<string> failures, ArenaData data, int seed)
        {
            data.Root.transform.position = new Vector3(2000f, 0f, 2000f);
            Physics.SyncTransforms();
            if (!WallsEnclose(data.Root))
                failures.Add("seed " + seed + " outer walls do not enclose the room.");
            if (!CoverBlocks(data))
                failures.Add(data.Room.Grammar + " seed " + seed + " has no cover that blocks LOS.");
        }

        static void CheckTheme(List<string> failures)
        {
            ArenaData data = ArenaGenerator.Generate(5);
            GameObject hazard = null;
            ArenaThemeData dressed = null;
            try
            {
                if (data == null || data.Root == null || data.Room == null)
                {
                    failures.Add("the theme check had no room.");
                    return;
                }

                Transform combat = data.Root.transform.Find("Combat");
                if (combat == null)
                {
                    failures.Add("the theme check had no combat geometry.");
                    return;
                }

                string before = Snapshot(combat);
                int colliders = combat.GetComponentsInChildren<Collider>().Length;
                string cover = CoverKey(data);
                Vector3 player = data.PlayerSpawn;
                Vector3[] enemies = (Vector3[])data.EnemySpawns.Clone();

                ArenaBuilder.ApplyTheme(data.Root, data.Room, ArenaThemeCatalog.CompactIndustrial);
                Light compactLight = FindLight(data.Root);
                if (compactLight == null)
                {
                    failures.Add("the theme should place a light on the dressing.");
                    return;
                }

                Color compactColor = compactLight.color;
                ArenaBuilder.ApplyTheme(data.Root, data.Room, ArenaThemeCatalog.DominionAgile);
                Light dominionLight = FindLight(data.Root);
                if (Snapshot(combat) != before || combat.GetComponentsInChildren<Collider>().Length != colliders)
                    failures.Add("a theme swap should not move colliders.");
                if (CoverKey(data) != cover)
                    failures.Add("a theme swap should not move cover bounds.");
                if (!SamePoints(player, enemies, data))
                    failures.Add("a theme swap should not move spawn points.");
                if (dominionLight == null)
                    failures.Add("the theme should place a light on the dressing.");
                else if (ColorsMatch(compactColor, dominionLight.color))
                    failures.Add("the two themes should carry different light colors.");

                hazard = Greybox.Cube("HazardProp", Vector3.zero, new Vector3(0.4f, 0.4f, 0.4f), Color.red);
                dressed = ScriptableObject.CreateInstance<ArenaThemeData>();
                dressed.HazardPrefab = hazard;
                dressed.Floor = ArenaThemeCatalog.DominionAgile.Floor;
                dressed.Wall = ArenaThemeCatalog.DominionAgile.Wall;
                dressed.Pillar = ArenaThemeCatalog.DominionAgile.Pillar;
                dressed.Crate = ArenaThemeCatalog.DominionAgile.Crate;
                dressed.Gantry = ArenaThemeCatalog.DominionAgile.Gantry;
                ArenaBuilder.ApplyTheme(data.Root, data.Room, dressed);
                Transform dressing = data.Root.transform.Find("Dressing");
                if (Snapshot(combat) != before || combat.GetComponentsInChildren<Collider>().Length != colliders)
                    failures.Add("hazard dressing should not add or move colliders.");
                if (CoverKey(data) != cover || !SamePoints(player, enemies, data))
                    failures.Add("hazard dressing should not move cover or spawns.");
                if (dressing == null || dressing.Find("HazardDressing") == null || dressing.Find("ThemeLight") == null)
                    failures.Add("props and lighting should sit on the dressing.");
                if (dressing != null && dressing.GetComponentsInChildren<Collider>().Length != 0)
                    failures.Add("dressing should not keep colliders.");
            }
            finally
            {
                DestroyRoot(data);
                if (hazard != null)
                    Object.DestroyImmediate(hazard);
                if (dressed != null)
                    Object.DestroyImmediate(dressed);
            }
        }

        static bool SamePoints(Vector3 player, Vector3[] enemies, ArenaData data)
        {
            if (!Near(player, data.PlayerSpawn) || enemies == null || data.EnemySpawns == null || enemies.Length != data.EnemySpawns.Length)
                return false;
            for (int i = 0; i < enemies.Length; i++)
            {
                if (!Near(enemies[i], data.EnemySpawns[i]))
                    return false;
            }

            return true;
        }

        static bool ColorsMatch(Color a, Color b)
        {
            return Mathf.Abs(a.r - b.r) < 0.02f
                && Mathf.Abs(a.g - b.g) < 0.02f
                && Mathf.Abs(a.b - b.b) < 0.02f;
        }

        static Light FindLight(GameObject root)
        {
            Transform dressing = root.transform.Find("Dressing");
            if (dressing == null)
                return null;
            Transform light = dressing.Find("ThemeLight");
            return light != null ? light.GetComponent<Light>() : null;
        }

        static bool WallsEnclose(GameObject root)
        {
            Vector3 origin = root.transform.TransformPoint(new Vector3(0f, 1.2f, -10f));
            Vector3[] dirs = { Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
            int walls = 0;
            for (int i = 0; i < dirs.Length; i++)
            {
                RaycastHit[] hits = Physics.RaycastAll(origin, dirs[i], 40f, EnemySenses.SightMask, QueryTriggerInteraction.Ignore);
                for (int h = 0; h < hits.Length; h++)
                {
                    Collider col = hits[h].collider;
                    if (col != null && !col.isTrigger && col.name == "Wall" && col.transform.IsChildOf(root.transform))
                    {
                        walls++;
                        break;
                    }
                }
            }

            return walls == 4;
        }

        static bool CoverBlocks(ArenaData data)
        {
            Collider floor = FindFloor(data.Root);
            if (floor == null || data.Cover == null)
                return false;

            for (int i = 0; i < data.Cover.Length; i++)
            {
                if (data.Cover[i] == null)
                    continue;
                Collider col = data.Cover[i].GetComponent<Collider>();
                if (col == null || col.isTrigger)
                    continue;
                if (!TrySegment(data, col, floor.bounds, out Vector3 from, out Vector3 to))
                    continue;

                Vector3 delta = to - from;
                float span = delta.magnitude;
                if (span < 0.01f)
                    continue;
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

        static bool TrySegment(ArenaData data, Collider cover, Bounds floor, out Vector3 from, out Vector3 to)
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
                if (!InShell(data, a) || !InShell(data, b))
                    continue;
                from = a;
                to = b;
                return true;
            }

            return false;
        }

        static bool InShell(ArenaData data, Vector3 world)
        {
            Vector3 local = data.Root.transform.InverseTransformPoint(world);
            ArenaVolume floor = default;
            bool found = false;
            ArenaVolume[] volumes = data.Room.Volumes;
            for (int i = 0; i < volumes.Length; i++)
            {
                if (volumes[i].Kind != VolumeKind.Floor)
                    continue;
                floor = volumes[i];
                found = true;
                break;
            }

            if (!found)
                return false;

            const float wallHalf = 0.5f;
            float minX = floor.Position.x - floor.Size.x * 0.5f + wallHalf;
            float maxX = floor.Position.x + floor.Size.x * 0.5f - wallHalf;
            float minZ = floor.Position.z - floor.Size.z * 0.5f + wallHalf;
            float maxZ = floor.Position.z + floor.Size.z * 0.5f - wallHalf;
            return local.x > minX && local.x < maxX && local.z > minZ && local.z < maxZ;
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

        static bool WalksToFarSide(ArenaRoom room, Vector3 from)
        {
            ArenaVolume floor = default;
            bool found = false;
            for (int i = 0; i < room.Volumes.Length; i++)
            {
                if (room.Volumes[i].Kind != VolumeKind.Floor)
                    continue;
                floor = room.Volumes[i];
                found = true;
                break;
            }

            if (!found)
                return false;

            const float step = 1f;
            const float margin = 0.6f;
            float minX = floor.Position.x - floor.Size.x * 0.5f + margin;
            float maxX = floor.Position.x + floor.Size.x * 0.5f - margin;
            float minZ = floor.Position.z - floor.Size.z * 0.5f + margin;
            float maxZ = floor.Position.z + floor.Size.z * 0.5f - margin;
            int nx = Mathf.FloorToInt((maxX - minX) / step) + 1;
            int nz = Mathf.FloorToInt((maxZ - minZ) / step) + 1;
            if (nx <= 1 || nz <= 1)
                return false;

            var blocked = new bool[nx * nz];
            var far = new bool[nx * nz];
            for (int z = 0; z < nz; z++)
            {
                for (int x = 0; x < nx; x++)
                {
                    float px = minX + x * step;
                    float pz = minZ + z * step;
                    int index = z * nx + x;
                    blocked[index] = ArenaGenerator.OverlapsSolid(room, new Vector3(px, 0.1f, pz), 0.45f);
                    far[index] = pz >= maxZ - 1.5f;
                }
            }

            int sx = Mathf.Clamp(Mathf.RoundToInt((from.x - minX) / step), 0, nx - 1);
            int sz = Mathf.Clamp(Mathf.RoundToInt((from.z - minZ) / step), 0, nz - 1);
            int start = sz * nx + sx;
            if (blocked[start])
                return false;

            var seen = new bool[blocked.Length];
            var queue = new Queue<int>();
            queue.Enqueue(start);
            seen[start] = true;
            while (queue.Count > 0)
            {
                int current = queue.Dequeue();
                if (far[current])
                    return true;

                int cx = current % nx;
                int cz = current / nx;
                Try(cx + 1, cz);
                Try(cx - 1, cz);
                Try(cx, cz + 1);
                Try(cx, cz - 1);
            }

            return false;

            void Try(int x, int z)
            {
                if (x < 0 || z < 0 || x >= nx || z >= nz)
                    return;
                int index = z * nx + x;
                if (seen[index] || blocked[index])
                    return;
                seen[index] = true;
                queue.Enqueue(index);
            }
        }

        static bool ClosedShell(ArenaRoom room)
        {
            bool north = false;
            bool south = false;
            bool east = false;
            bool west = false;
            for (int i = 0; i < room.Volumes.Length; i++)
            {
                ArenaVolume volume = room.Volumes[i];
                if (volume.Kind != VolumeKind.Wall)
                    continue;
                if (Mathf.Abs(volume.Position.z - 22f) < 0.05f && Mathf.Abs(volume.Position.x) < 0.05f && volume.Size.x >= 30f)
                    north = true;
                if (Mathf.Abs(volume.Position.z - (-18f)) < 0.05f && Mathf.Abs(volume.Position.x) < 0.05f && volume.Size.x >= 30f)
                    south = true;
                if (Mathf.Abs(volume.Position.x - 17f) < 0.05f && volume.Size.z >= 30f)
                    east = true;
                if (Mathf.Abs(volume.Position.x - (-17f)) < 0.05f && volume.Size.z >= 30f)
                    west = true;
            }

            return north && south && east && west;
        }

        static bool SameSpawns(ArenaData a, ArenaData b)
        {
            if (a == null || b == null || !Near(a.PlayerSpawn, b.PlayerSpawn))
                return false;
            if (a.EnemySpawns == null || b.EnemySpawns == null || a.EnemySpawns.Length != b.EnemySpawns.Length)
                return false;
            for (int i = 0; i < a.EnemySpawns.Length; i++)
            {
                if (!Near(a.EnemySpawns[i], b.EnemySpawns[i]))
                    return false;
            }

            return true;
        }

        static string SpawnKey(ArenaData data)
        {
            var text = new System.Text.StringBuilder();
            text.Append(Format(data.PlayerSpawn)).Append(';');
            if (data.EnemySpawns != null)
            {
                for (int i = 0; i < data.EnemySpawns.Length; i++)
                    text.Append(Format(data.EnemySpawns[i])).Append(';');
            }

            return text.ToString();
        }

        static string CoverKey(ArenaData data)
        {
            var lines = new List<string>();
            if (data.Cover == null || data.Root == null)
                return string.Empty;
            for (int i = 0; i < data.Cover.Length; i++)
            {
                if (data.Cover[i] == null)
                    continue;
                Collider col = data.Cover[i].GetComponent<Collider>();
                if (col == null)
                    continue;
                Vector3 center = data.Root.transform.InverseTransformPoint(col.bounds.center);
                Vector3 size = col.bounds.size;
                lines.Add(Format(center) + "|" + Format(size));
            }

            lines.Sort(System.StringComparer.Ordinal);
            return string.Join(";", lines);
        }

        static string Snapshot(Transform combat)
        {
            var text = new System.Text.StringBuilder();
            for (int i = 0; i < combat.childCount; i++)
            {
                Transform child = combat.GetChild(i);
                text.Append(child.name).Append('|').Append(Format(child.localPosition)).Append('|').Append(Format(child.localScale)).Append('|');
                BoxCollider box = child.GetComponent<BoxCollider>();
                if (box != null)
                    text.Append(Format(box.size)).Append('|').Append(Format(box.center)).Append('|').Append(box.isTrigger ? "t" : "s");
                text.Append(';');
            }

            return text.ToString();
        }

        static string Format(Vector3 value)
        {
            return value.x.ToString("0.###", CultureInfo.InvariantCulture)
                + ","
                + value.y.ToString("0.###", CultureInfo.InvariantCulture)
                + ","
                + value.z.ToString("0.###", CultureInfo.InvariantCulture);
        }

        static bool Near(Vector3 a, Vector3 b)
        {
            return (a - b).sqrMagnitude < 0.000001f;
        }

        static void DestroyRoot(ArenaData data)
        {
            if (data != null && data.Root != null)
                Object.DestroyImmediate(data.Root);
        }
    }
}
#endif
