using System.Collections.Generic;
using CinderConcern.Phase1;
using UnityEngine;

namespace CinderConcern.Phase2
{
    /// <summary>
    /// Built ordinary-combat room. Theme dressing is applied later and is not part of this result.
    /// </summary>
    public sealed class ArenaData
    {
        public GameObject Root;
        public Vector3 PlayerSpawn;
        public Vector3[] EnemySpawns = new Vector3[0];
        public CoverVolume[] Cover = new CoverVolume[0];
        public ArenaRoom Room;
    }

    /// <summary>
    /// Seeded rooms for ordinary combat nodes. Commander and Rival stay hand-authored.
    /// Generate(seed) fixes the layout, the cover, and the spawns. Theme is applied after that.
    /// Build still accepts alert for the older call. Alert only adds pads and cover breaks inside the shell.
    /// </summary>
    public static class ArenaGenerator
    {
        public const string GeneratedId = "Generated";
        public const string AuthoredId = "Greybox";
        public const string CommanderId = "Commander";
        public const string RivalId = "Rival";
        public const int MinCover = 4;

        const float FloorX = 0f;
        const float FloorY = -0.5f;
        const float FloorZ = 2f;
        const float FloorWidth = 34f;
        const float FloorDepth = 40f;
        const int OptionalCover = 4;

        static readonly Vector3 CrateSize = new Vector3(1.6f, 1.4f, 1.6f);

        public static bool IsGenerated(NodeType type, string arenaId)
        {
            return type == NodeType.Combat && arenaId == GeneratedId;
        }

        public static int SeedFor(int runSalt, string nodeId)
        {
            unchecked
            {
                int hash = 23;
                hash = hash * 31 + runSalt;
                if (!string.IsNullOrEmpty(nodeId))
                {
                    for (int i = 0; i < nodeId.Length; i++)
                        hash = hash * 31 + nodeId[i];
                }

                return hash == 0 ? 1 : hash;
            }
        }

        /// <summary>
        /// One seed, one ordinary combat room. Geometry only. Call ArenaBuilder.ApplyTheme after this.
        /// </summary>
        public static ArenaData Generate(int seed)
        {
            var entry = new Vector3(0f, 0.1f, -10f);
            ArenaRoom room = Build(
                NodeType.Combat,
                GeneratedId,
                null,
                null,
                0,
                seed,
                entry,
                new[] { new Vector3(0f, 0f, 12f) });
            if (room == null)
                return null;

            GameObject root = ArenaBuilder.BuildGeometry(room);
            var enemies = new List<Vector3>();
            CollectEnemyPads(room, enemies);
            return new ArenaData
            {
                Root = root,
                PlayerSpawn = room.Entry,
                EnemySpawns = enemies.ToArray(),
                Cover = root.GetComponentsInChildren<CoverVolume>(true),
                Room = room,
            };
        }

        public static ArenaRoom Build(
            NodeType type,
            string arenaId,
            ArenaThemeData theme,
            IList<SectorModifierId> modifiers,
            int alertLevel,
            int seed,
            Vector3 entry,
            Vector3[] anchors)
        {
            // Theme and modifiers are accepted so the call site can pass the live fight.
            // The plan below does not read them: a theme swap or Magnetic Storm must not move a collider.
            _ = theme;
            _ = modifiers;

            if (!IsGenerated(type, arenaId))
                return null;

            if (alertLevel < 0)
                alertLevel = 0;

            var rng = new System.Random(seed);
            var grammar = (RoomGrammar)rng.Next(4);
            bool mirror = rng.Next(2) == 1;
            int breaks = Mathf.Clamp(1 + alertLevel, 1, OptionalCover);
            int extras = Mathf.Min(alertLevel, 3);
            var order = new[] { 0, 1, 2, 3 };
            Shuffle(order, rng);
            var broken = new bool[OptionalCover];
            for (int i = 0; i < breaks; i++)
                broken[order[i]] = true;

            ArenaRoom room = Compose(grammar, mirror, breaks, broken, extras, seed, alertLevel, entry, anchors);
            if (Validate(room, out _))
                return room;

            ArenaRoom safe = Compose(RoomGrammar.OpenYard, false, breaks, broken, extras, seed, alertLevel, entry, anchors);
            safe.Repaired = true;
            Validate(room, out safe.RepairReason);
            return safe;
        }

        public static Vector3 SpawnPosition(ArenaRoom room, SpawnRole role, int nth)
        {
            if (room == null)
                return new Vector3(0f, 0.1f, -10f);
            if (nth < 0)
                nth = 0;

            var pads = new List<Vector3>();
            Collect(room, role, pads);
            if (role != SpawnRole.Extra)
                Collect(room, SpawnRole.Extra, pads);
            if (pads.Count == 0)
                CollectEnemyPads(room, pads);
            if (pads.Count == 0)
                return room.Entry;

            Vector3 origin = pads[nth % pads.Count];
            int ring = nth / pads.Count;
            if (ring == 0 && !Blocked(room, origin, 0.8f))
                return origin;

            for (int step = 0; step < 24; step++)
            {
                int orbit = Mathf.Max(1, ring + step / 8);
                float angle = (nth * 2 + step) * 47f * Mathf.Deg2Rad;
                Vector3 at = origin + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (1.5f * orbit);
                at = ClampInside(room, at);
                if (!Blocked(room, at, 0.8f))
                    return at;
            }

            Vector3 fallback = ClampInside(room, origin);
            if (!Blocked(room, fallback, 0.8f))
                return fallback;
            if (TryNearestOpen(room, origin, out Vector3 open))
                return open;
            return fallback;
        }

        public static bool OverlapsSolid(ArenaRoom room, Vector3 point, float radius)
        {
            return Blocked(room, point, radius);
        }

        public static bool HasClearPath(ArenaRoom room)
        {
            if (room == null || !TryFloor(room, out ArenaVolume floor))
                return false;

            float farZ = floor.Position.z + floor.Size.z * 0.5f - 1.3f;
            float mid = floor.Position.x;
            float[] xs = { mid - 12f, mid - 6f, mid, mid + 6f, mid + 12f };
            for (int i = 0; i < xs.Length; i++)
            {
                var far = new Vector3(xs[i], 0.1f, farZ);
                if (!InsideShell(room, far) || Blocked(room, far, 0.45f))
                    continue;
                if (Flood(room, room.Entry, far))
                    return true;
            }

            return false;
        }

        public static bool InsidePlayable(ArenaRoom room, Vector3 point)
        {
            if (!InsideShell(room, point))
                return false;
            return !Blocked(room, point, 0.5f);
        }

        static bool InsideShell(ArenaRoom room, Vector3 point)
        {
            if (room == null || !TryFloor(room, out ArenaVolume floor))
                return false;

            const float wallHalf = 0.5f;
            float minX = floor.Position.x - floor.Size.x * 0.5f + wallHalf;
            float maxX = floor.Position.x + floor.Size.x * 0.5f - wallHalf;
            float minZ = floor.Position.z - floor.Size.z * 0.5f + wallHalf;
            float maxZ = floor.Position.z + floor.Size.z * 0.5f - wallHalf;
            return point.x > minX && point.x < maxX && point.z > minZ && point.z < maxZ;
        }

        public static bool Validate(ArenaRoom room, out string reason)
        {
            reason = string.Empty;
            if (room == null || room.Volumes == null || room.Volumes.Length == 0)
            {
                reason = "the room is empty.";
                return false;
            }

            if (room.RequiresJump)
            {
                reason = "the room requires jump jets.";
                return false;
            }

            if (!TryFloor(room, out ArenaVolume floor))
            {
                reason = "the room has no floor.";
                return false;
            }

            if (Count(room, VolumeKind.KillPlane) < 1)
            {
                reason = "the kill plane is missing.";
                return false;
            }

            if (!HasSpawn(room, SpawnRole.Entry, room.Entry))
            {
                reason = "the entry spawn is not on the connector.";
                return false;
            }

            int cover = Count(room, VolumeKind.Crate);
            if (cover < MinCover)
            {
                reason = "cover is below the minimum.";
                return false;
            }

            for (int i = 0; i < room.Volumes.Length; i++)
            {
                ArenaVolume volume = room.Volumes[i];
                if (volume.Kind == VolumeKind.Crate || volume.Kind == VolumeKind.Pillar || volume.Kind == VolumeKind.Wall)
                {
                    if (!OverlapsXZ(volume, floor))
                    {
                        reason = volume.Kind + " is off the floor.";
                        return false;
                    }
                }

                if (volume.Kind == VolumeKind.Crate && HitsWall(room, volume))
                {
                    reason = "a crate is buried in a wall.";
                    return false;
                }

                if (volume.Kind == VolumeKind.Gantry)
                {
                    float bottom = volume.Position.y - volume.Size.y * 0.5f;
                    if (bottom < 2.2f)
                    {
                        reason = "the gantry blocks the ground.";
                        return false;
                    }
                }
            }

            if (Blocked(room, room.Entry, 0.55f) || Blocked(room, new Vector3(0f, 0.1f, 0f), 0.55f))
            {
                reason = "the entry or the fall respawn is inside geometry.";
                return false;
            }

            if (!Flood(room, room.Entry, new Vector3(0f, 0.1f, 0f)))
            {
                reason = "the fall respawn is cut off from the entry.";
                return false;
            }

            Vector3 grabber = Vector3.zero;
            Vector3 ranged = Vector3.zero;
            Vector3 rusher = Vector3.zero;
            bool hasGrabber = false;
            bool hasRanged = false;
            bool hasRusher = false;
            for (int i = 0; i < room.Volumes.Length; i++)
            {
                ArenaVolume volume = room.Volumes[i];
                if (volume.Kind != VolumeKind.Spawn)
                    continue;
                if (Blocked(room, volume.Position, 0.8f))
                {
                    reason = volume.Role + " spawn is inside geometry.";
                    return false;
                }

                if (!Flood(room, room.Entry, volume.Position))
                {
                    reason = volume.Role + " spawn has no walk from the entry.";
                    return false;
                }

                if (volume.Role == SpawnRole.Grabber)
                {
                    grabber = volume.Position;
                    hasGrabber = true;
                }
                else if (volume.Role == SpawnRole.Ranged)
                {
                    ranged = volume.Position;
                    hasRanged = true;
                }
                else if (volume.Role == SpawnRole.Rusher)
                {
                    rusher = volume.Position;
                    hasRusher = true;
                }
            }

            if (!hasGrabber || !hasRanged || !hasRusher)
            {
                reason = "a role spawn is missing.";
                return false;
            }

            if (SegmentHits(room, grabber, room.Entry, 0.35f))
            {
                reason = "the attention grabber is not readable from the entry.";
                return false;
            }

            Vector3 laneEnd = new Vector3(ranged.x, room.Entry.y, room.Entry.z);
            if (Mathf.Abs(ranged.z - room.Entry.z) < 12f || SegmentHits(room, ranged, laneEnd, 0.35f))
            {
                reason = "the ranged lane is blocked.";
                return false;
            }

            if (!SegmentHits(room, rusher, room.Entry, 0.2f))
            {
                reason = "the rusher has a straight line to the entry.";
                return false;
            }

            if (!HasClearPath(room))
            {
                reason = "the entry has no clear path to the far side.";
                return false;
            }

            return true;
        }

        static ArenaRoom Compose(
            RoomGrammar grammar,
            bool mirror,
            int breaks,
            bool[] broken,
            int extras,
            int seed,
            int alert,
            Vector3 entry,
            Vector3[] anchors)
        {
            var volumes = new List<ArenaVolume>();
            AddShell(volumes);
            switch (grammar)
            {
                case RoomGrammar.CorridorAndPocket:
                    Corridor(volumes, broken, extras);
                    break;
                case RoomGrammar.TwoLevelGantry:
                    Gantry(volumes, broken, extras);
                    break;
                case RoomGrammar.EnclosedBay:
                    Bay(volumes, broken, extras);
                    break;
                default:
                    Yard(volumes, broken, extras);
                    break;
            }

            if (mirror)
                Mirror(volumes);

            volumes.Add(Marker(SpawnRole.Entry, entry));
            if (anchors != null)
            {
                for (int i = 0; i < anchors.Length; i++)
                    volumes.Add(Marker(SpawnRole.Connector, anchors[i]));
            }

            bool ledge = false;
            for (int i = 0; i < volumes.Count; i++)
            {
                if (volumes[i].Kind == VolumeKind.Gantry)
                    ledge = true;
            }

            return new ArenaRoom
            {
                Grammar = grammar,
                Seed = seed,
                Alert = alert,
                CoverBreaks = breaks,
                HasLedge = ledge,
                RequiresJump = false,
                Entry = entry,
                Volumes = volumes.ToArray(),
            };
        }

        static void AddShell(List<ArenaVolume> volumes)
        {
            volumes.Add(Block(VolumeKind.Floor, new Vector3(FloorX, FloorY, FloorZ), new Vector3(FloorWidth, 1f, FloorDepth)));
            float north = FloorZ + FloorDepth * 0.5f;
            float south = FloorZ - FloorDepth * 0.5f;
            volumes.Add(Block(VolumeKind.Wall, new Vector3(0f, 2f, north), new Vector3(FloorWidth, 4f, 1f)));
            volumes.Add(Block(VolumeKind.Wall, new Vector3(0f, 2f, south), new Vector3(FloorWidth, 4f, 1f)));
            volumes.Add(Block(VolumeKind.Wall, new Vector3(FloorWidth * 0.5f, 2f, FloorZ), new Vector3(1f, 4f, FloorDepth)));
            volumes.Add(Block(VolumeKind.Wall, new Vector3(-FloorWidth * 0.5f, 2f, FloorZ), new Vector3(1f, 4f, FloorDepth)));
            volumes.Add(Block(VolumeKind.KillPlane, new Vector3(0f, -12f, FloorZ), new Vector3(FloorWidth + 8f, 1f, FloorDepth + 8f)));
        }

        static void Corridor(List<ArenaVolume> volumes, bool[] broken, int extras)
        {
            volumes.Add(Block(VolumeKind.Wall, new Vector3(6f, 2f, 4f), new Vector3(4f, 4f, 2f)));
            volumes.Add(Block(VolumeKind.Pillar, new Vector3(12f, 2.5f, 10f), new Vector3(1.2f, 5f, 1.2f)));
            Crates(volumes, broken, new[]
            {
                new Vector3(6f, 0.7f, 8f),
                new Vector3(4f, 0.7f, 12f),
                new Vector3(8f, 0.7f, 0f),
                new Vector3(-4f, 0.7f, 4f),
                new Vector3(10f, 0.7f, 6f),
                new Vector3(-6f, 0.7f, 12f),
                new Vector3(2f, 0.7f, 16f),
                new Vector3(12f, 0.7f, -4f),
            });
            volumes.Add(Marker(SpawnRole.Grabber, new Vector3(0f, 0.1f, 8f)));
            volumes.Add(Marker(SpawnRole.Ranged, new Vector3(-10f, 0.1f, 16f)));
            volumes.Add(Marker(SpawnRole.Rusher, new Vector3(10f, 0.1f, 14f)));
            Extras(volumes, extras, new[]
            {
                new Vector3(10f, 0.1f, -6f),
                new Vector3(-10f, 0.1f, 4f),
                new Vector3(4f, 0.1f, -8f),
            });
        }

        static void Yard(List<ArenaVolume> volumes, bool[] broken, int extras)
        {
            volumes.Add(Block(VolumeKind.Pillar, new Vector3(6f, 2.5f, 2f), new Vector3(2f, 5f, 2f)));
            volumes.Add(Block(VolumeKind.Pillar, new Vector3(-6f, 2.5f, 8f), new Vector3(1.6f, 5f, 1.6f)));
            volumes.Add(Block(VolumeKind.Pillar, new Vector3(10f, 2.5f, 8f), new Vector3(1.6f, 5f, 1.6f)));
            volumes.Add(Block(VolumeKind.Pillar, new Vector3(-4f, 2.5f, -4f), new Vector3(1.6f, 5f, 1.6f)));
            Crates(volumes, broken, new[]
            {
                new Vector3(4f, 0.7f, 8f),
                new Vector3(8f, 0.7f, -2f),
                new Vector3(-8f, 0.7f, 4f),
                new Vector3(2f, 0.7f, 14f),
                new Vector3(12f, 0.7f, 4f),
                new Vector3(-2f, 0.7f, 6f),
                new Vector3(6f, 0.7f, 12f),
                new Vector3(-10f, 0.7f, -6f),
            });
            volumes.Add(Marker(SpawnRole.Grabber, new Vector3(0f, 0.1f, 10f)));
            volumes.Add(Marker(SpawnRole.Ranged, new Vector3(-12f, 0.1f, 16f)));
            volumes.Add(Marker(SpawnRole.Rusher, new Vector3(12f, 0.1f, 14f)));
            Extras(volumes, extras, new[]
            {
                new Vector3(8f, 0.1f, 16f),
                new Vector3(-8f, 0.1f, -8f),
                new Vector3(12f, 0.1f, -4f),
            });
        }

        static void Gantry(List<ArenaVolume> volumes, bool[] broken, int extras)
        {
            volumes.Add(Block(VolumeKind.Pillar, new Vector3(5f, 2.5f, 6f), new Vector3(2f, 5f, 2f)));
            volumes.Add(Block(VolumeKind.Gantry, new Vector3(-10f, 3.2f, 8f), new Vector3(8f, 0.4f, 6f)));
            Crates(volumes, broken, new[]
            {
                new Vector3(4f, 0.7f, 10f),
                new Vector3(8f, 0.7f, 2f),
                new Vector3(-4f, 0.7f, -2f),
                new Vector3(2f, 0.7f, 14f),
                new Vector3(10f, 0.7f, 8f),
                new Vector3(6f, 0.7f, -6f),
                new Vector3(-6f, 0.7f, 14f),
                new Vector3(12f, 0.7f, -2f),
            });
            volumes.Add(Marker(SpawnRole.Grabber, new Vector3(0f, 0.1f, 4f)));
            volumes.Add(Marker(SpawnRole.Ranged, new Vector3(-12f, 0.1f, 12f)));
            volumes.Add(Marker(SpawnRole.Rusher, new Vector3(8f, 0.1f, 16f)));
            Extras(volumes, extras, new[]
            {
                new Vector3(10f, 0.1f, 14f),
                new Vector3(-8f, 0.1f, -6f),
                new Vector3(4f, 0.1f, -8f),
            });
        }

        static void Bay(List<ArenaVolume> volumes, bool[] broken, int extras)
        {
            volumes.Add(Block(VolumeKind.Wall, new Vector3(-12f, 2f, 8f), new Vector3(10f, 4f, 1f)));
            volumes.Add(Block(VolumeKind.Wall, new Vector3(0f, 2f, 8f), new Vector3(6f, 4f, 1f)));
            volumes.Add(Block(VolumeKind.Wall, new Vector3(12f, 2f, 8f), new Vector3(10f, 4f, 1f)));
            Crates(volumes, broken, new[]
            {
                new Vector3(12f, 0.7f, 4f),
                new Vector3(-12f, 0.7f, 4f),
                new Vector3(8f, 0.7f, 14f),
                new Vector3(-12f, 0.7f, 14f),
                new Vector3(12f, 0.7f, 12f),
                new Vector3(-14f, 0.7f, 0f),
                new Vector3(0f, 0.7f, 16f),
                new Vector3(14f, 0.7f, -6f),
            });
            volumes.Add(Marker(SpawnRole.Grabber, new Vector3(0f, 0.1f, 2f)));
            volumes.Add(Marker(SpawnRole.Ranged, new Vector3(-5f, 0.1f, 16f)));
            volumes.Add(Marker(SpawnRole.Rusher, new Vector3(12f, 0.1f, 16f)));
            Extras(volumes, extras, new[]
            {
                new Vector3(12f, 0.1f, 2f),
                new Vector3(-12f, 0.1f, 2f),
                new Vector3(5f, 0.1f, 16f),
            });
        }

        static void Crates(List<ArenaVolume> volumes, bool[] broken, Vector3[] slots)
        {
            int optional = 0;
            for (int i = 0; i < slots.Length; i++)
            {
                bool required = i < slots.Length - OptionalCover;
                if (!required)
                {
                    if (broken != null && optional < broken.Length && broken[optional])
                    {
                        optional++;
                        continue;
                    }

                    optional++;
                }

                volumes.Add(Block(VolumeKind.Crate, slots[i], CrateSize));
            }
        }

        static void Extras(List<ArenaVolume> volumes, int count, Vector3[] slots)
        {
            int n = Mathf.Clamp(count, 0, slots.Length);
            for (int i = 0; i < n; i++)
                volumes.Add(Marker(SpawnRole.Extra, slots[i]));
        }

        static void Mirror(List<ArenaVolume> volumes)
        {
            for (int i = 0; i < volumes.Count; i++)
            {
                ArenaVolume volume = volumes[i];
                volume.Position.x = -volume.Position.x;
                volumes[i] = volume;
            }
        }

        static ArenaVolume Block(VolumeKind kind, Vector3 position, Vector3 size)
        {
            return new ArenaVolume { Kind = kind, Position = position, Size = size };
        }

        static ArenaVolume Marker(SpawnRole role, Vector3 position)
        {
            position.y = 0.1f;
            return new ArenaVolume
            {
                Kind = VolumeKind.Spawn,
                Role = role,
                Position = position,
                Size = new Vector3(1.2f, 0.2f, 1.2f),
            };
        }

        static void Shuffle(int[] values, System.Random rng)
        {
            for (int i = values.Length - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                int tmp = values[i];
                values[i] = values[j];
                values[j] = tmp;
            }
        }

        static void Collect(ArenaRoom room, SpawnRole role, List<Vector3> pads)
        {
            for (int i = 0; i < room.Volumes.Length; i++)
            {
                ArenaVolume volume = room.Volumes[i];
                if (volume.Kind == VolumeKind.Spawn && volume.Role == role)
                    pads.Add(volume.Position);
            }
        }

        static void CollectEnemyPads(ArenaRoom room, List<Vector3> pads)
        {
            for (int i = 0; i < room.Volumes.Length; i++)
            {
                ArenaVolume volume = room.Volumes[i];
                if (volume.Kind != VolumeKind.Spawn)
                    continue;
                if (volume.Role == SpawnRole.Entry || volume.Role == SpawnRole.Connector)
                    continue;
                pads.Add(volume.Position);
            }
        }

        static Vector3 ClampInside(ArenaRoom room, Vector3 point)
        {
            if (!TryFloor(room, out ArenaVolume floor))
                return point;

            float inset = 1.4f;
            float minX = floor.Position.x - floor.Size.x * 0.5f + inset;
            float maxX = floor.Position.x + floor.Size.x * 0.5f - inset;
            float minZ = floor.Position.z - floor.Size.z * 0.5f + inset;
            float maxZ = floor.Position.z + floor.Size.z * 0.5f - inset;
            point.x = Mathf.Clamp(point.x, minX, maxX);
            point.z = Mathf.Clamp(point.z, minZ, maxZ);
            point.y = 0.1f;
            return point;
        }

        static bool TryNearestOpen(ArenaRoom room, Vector3 near, out Vector3 found)
        {
            found = near;
            if (!TryFloor(room, out ArenaVolume floor))
                return false;

            const float step = 1f;
            const float inset = 1.4f;
            float minX = floor.Position.x - floor.Size.x * 0.5f + inset;
            float maxX = floor.Position.x + floor.Size.x * 0.5f - inset;
            float minZ = floor.Position.z - floor.Size.z * 0.5f + inset;
            float maxZ = floor.Position.z + floor.Size.z * 0.5f - inset;
            float best = float.MaxValue;
            bool any = false;
            for (float z = minZ; z <= maxZ + 0.01f; z += step)
            {
                for (float x = minX; x <= maxX + 0.01f; x += step)
                {
                    var point = new Vector3(x, 0.1f, z);
                    if (!InsideShell(room, point) || Blocked(room, point, 0.8f))
                        continue;
                    float score = (point - near).sqrMagnitude;
                    if (score >= best)
                        continue;
                    best = score;
                    found = point;
                    any = true;
                }
            }

            return any;
        }

        static bool HasSpawn(ArenaRoom room, SpawnRole role, Vector3 at)
        {
            for (int i = 0; i < room.Volumes.Length; i++)
            {
                ArenaVolume volume = room.Volumes[i];
                if (volume.Kind != VolumeKind.Spawn || volume.Role != role)
                    continue;
                Vector3 delta = volume.Position - at;
                delta.y = 0f;
                if (delta.sqrMagnitude < 0.001f)
                    return true;
            }

            return false;
        }

        static int Count(ArenaRoom room, VolumeKind kind)
        {
            int count = 0;
            for (int i = 0; i < room.Volumes.Length; i++)
            {
                if (room.Volumes[i].Kind == kind)
                    count++;
            }

            return count;
        }

        static bool TryFloor(ArenaRoom room, out ArenaVolume floor)
        {
            for (int i = 0; i < room.Volumes.Length; i++)
            {
                if (room.Volumes[i].Kind == VolumeKind.Floor)
                {
                    floor = room.Volumes[i];
                    return true;
                }
            }

            floor = default;
            return false;
        }

        static bool HitsWall(ArenaRoom room, ArenaVolume crate)
        {
            for (int i = 0; i < room.Volumes.Length; i++)
            {
                ArenaVolume wall = room.Volumes[i];
                if (wall.Kind == VolumeKind.Wall && OverlapsXZ(crate, wall))
                    return true;
            }

            return false;
        }

        static bool OverlapsXZ(ArenaVolume a, ArenaVolume b)
        {
            float dx = Mathf.Abs(a.Position.x - b.Position.x);
            float dz = Mathf.Abs(a.Position.z - b.Position.z);
            return dx <= a.Size.x * 0.5f + b.Size.x * 0.5f && dz <= a.Size.z * 0.5f + b.Size.z * 0.5f;
        }

        static bool Blocked(ArenaRoom room, Vector3 point, float radius)
        {
            for (int i = 0; i < room.Volumes.Length; i++)
            {
                ArenaVolume volume = room.Volumes[i];
                if (!GroundSolid(volume))
                    continue;

                float dx = Mathf.Abs(point.x - volume.Position.x);
                float dz = Mathf.Abs(point.z - volume.Position.z);
                if (dx <= volume.Size.x * 0.5f + radius && dz <= volume.Size.z * 0.5f + radius)
                    return true;
            }

            return false;
        }

        static bool GroundSolid(ArenaVolume volume)
        {
            if (volume.Kind == VolumeKind.Wall || volume.Kind == VolumeKind.Pillar || volume.Kind == VolumeKind.Crate)
                return true;
            if (volume.Kind != VolumeKind.Gantry)
                return false;
            return volume.Position.y - volume.Size.y * 0.5f < 1.5f;
        }

        static bool SegmentHits(ArenaRoom room, Vector3 a, Vector3 b, float radius)
        {
            float dist = Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
            int steps = Mathf.Max(1, Mathf.CeilToInt(dist / 0.35f));
            for (int i = 0; i <= steps; i++)
            {
                Vector3 point = Vector3.Lerp(a, b, i / (float)steps);
                if (Blocked(room, point, radius))
                    return true;
            }

            return false;
        }

        static bool Flood(ArenaRoom room, Vector3 from, Vector3 to)
        {
            if (!TryFloor(room, out ArenaVolume floor))
                return false;

            const float step = 1f;
            const float margin = 0.6f;
            float minX = floor.Position.x - floor.Size.x * 0.5f + margin;
            float maxX = floor.Position.x + floor.Size.x * 0.5f - margin;
            float minZ = floor.Position.z - floor.Size.z * 0.5f + margin;
            float maxZ = floor.Position.z + floor.Size.z * 0.5f - margin;
            int nx = Mathf.FloorToInt((maxX - minX) / step) + 1;
            int nz = Mathf.FloorToInt((maxZ - minZ) / step) + 1;
            if (nx <= 1 || nz <= 1 || nx * nz > 4000)
                return false;

            var blocked = new bool[nx * nz];
            for (int z = 0; z < nz; z++)
            {
                for (int x = 0; x < nx; x++)
                {
                    var point = new Vector3(minX + x * step, 0.1f, minZ + z * step);
                    blocked[z * nx + x] = Blocked(room, point, 0.45f);
                }
            }

            int Cell(Vector3 point)
            {
                int x = Mathf.Clamp(Mathf.RoundToInt((point.x - minX) / step), 0, nx - 1);
                int z = Mathf.Clamp(Mathf.RoundToInt((point.z - minZ) / step), 0, nz - 1);
                return z * nx + x;
            }

            int start = Cell(from);
            int goal = Cell(to);
            if (blocked[start] || blocked[goal])
                return false;

            var seen = new bool[blocked.Length];
            var queue = new Queue<int>();
            queue.Enqueue(start);
            seen[start] = true;
            while (queue.Count > 0)
            {
                int current = queue.Dequeue();
                if (current == goal)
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
    }
}
