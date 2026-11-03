using System.Collections.Generic;
using UnityEngine;

namespace CinderConcern.Phase2
{
    public sealed class SectorMap
    {
        public int Sector;
        public int Seed;
        public NodeData[] Nodes;

        public NodeData Entry => Nodes != null && Nodes.Length > 0 ? Nodes[0] : null;

        public NodeData Find(string id)
        {
            if (Nodes == null || string.IsNullOrEmpty(id))
                return null;

            for (int i = 0; i < Nodes.Length; i++)
            {
                if (Nodes[i] != null && Nodes[i].NodeId == id)
                    return Nodes[i];
            }

            return null;
        }

        public NodeData[] FindMany(string[] ids)
        {
            if (ids == null || ids.Length == 0)
                return null;

            var found = new List<NodeData>();
            for (int i = 0; i < ids.Length; i++)
            {
                NodeData node = Find(ids[i]);
                if (node == null)
                    return null;
                found.Add(node);
            }

            return found.ToArray();
        }

        public NodeData[] Next(NodeData node)
        {
            if (node == null || node.Exits == null || node.Exits.Length == 0)
                return new NodeData[0];

            var list = new List<NodeData>();
            for (int i = 0; i < node.Exits.Length; i++)
            {
                NodeData next = Find(node.Exits[i].LinkedNodeId);
                if (next != null)
                    list.Add(next);
            }

            return list.ToArray();
        }

        public void DestroyAssets()
        {
            DestroyAssets(false);
        }

        public void DestroyAssets(bool immediate)
        {
            if (Nodes == null)
                return;

            for (int i = 0; i < Nodes.Length; i++)
            {
                NodeData node = Nodes[i];
                if (node == null)
                    continue;
                DestroyObject(node.Event, immediate);
                DestroyObject(node, immediate);
            }

            Nodes = null;
        }

        static void DestroyObject(UnityEngine.Object target, bool immediate)
        {
            if (target == null)
                return;
            if (immediate)
                Object.DestroyImmediate(target);
            else
                Object.Destroy(target);
        }
    }

    /// <summary>
    /// Branch count stays at 2. Sector 1 is a fixed layout. Later sectors shuffle the side types.
    /// </summary>
    public static class SectorMapGenerator
    {
        public const int BranchCount = 2;

        static readonly NodeType[] Pool =
        {
            NodeType.Combat,
            NodeType.Event,
            NodeType.Hazard,
            NodeType.FactionOutpost,
        };

        static readonly SectorModifierId[] Hazards =
        {
            SectorModifierId.MagneticStorm,
            SectorModifierId.HeightenedAggression,
            SectorModifierId.SalvageBlackout,
            SectorModifierId.HeatInterference,
            SectorModifierId.ContestedAirspace,
        };

        public static SectorMap Build(int sector, int seed)
        {
            if (sector < 1)
                sector = 1;
            if (seed == 0)
                seed = Phase2Tuning.SeedFor(sector);

            NodeType leftType;
            NodeType midType;
            NodeType rightType;
            if (sector <= 1)
            {
                leftType = NodeType.Event;
                midType = NodeType.Hazard;
                rightType = NodeType.FactionOutpost;
            }
            else
                Pick(seed, out leftType, out midType, out rightType);

            string prefix = "s" + sector + "-";
            NodeData entry = Make(prefix + "entry", "Sector Drop", NodeType.Combat, sector);
            NodeData left = Make(prefix + "left", TitleFor(leftType, sector), leftType, sector);
            NodeData mid = Make(prefix + "mid", TitleFor(midType, sector), midType, sector);
            NodeData right = Make(prefix + "right", TitleFor(rightType, sector), rightType, sector);
            NodeData merge = Make(prefix + "merge", "Chokepoint", NodeType.Combat, sector);
            NodeData end = Make(prefix + "end", "Sector Gate", NodeType.SectorEnd, sector);

            Link(entry, left, right);
            Link(left, mid);
            Link(mid, merge);
            Link(right, merge);
            Link(merge, end);

            return new SectorMap
            {
                Sector = sector,
                Seed = seed,
                Nodes = new[] { entry, left, mid, right, merge, end },
            };
        }

        public static SectorModifierId HazardFor(int sector)
        {
            int index = sector - 1;
            if (index < 0)
                index = 0;
            return Hazards[index % Hazards.Length];
        }

        static void Pick(int seed, out NodeType left, out NodeType mid, out NodeType right)
        {
            var rng = new System.Random(seed);
            left = Pool[rng.Next(Pool.Length)];
            right = Pool[rng.Next(Pool.Length)];
            if (right == left)
                right = Pool[(IndexOf(left) + 1) % Pool.Length];

            if (left != NodeType.Hazard && right != NodeType.Hazard)
                mid = NodeType.Hazard;
            else if (left != NodeType.Event && right != NodeType.Event)
                mid = NodeType.Event;
            else
                mid = NodeType.Combat;
        }

        static int IndexOf(NodeType type)
        {
            for (int i = 0; i < Pool.Length; i++)
            {
                if (Pool[i] == type)
                    return i;
            }

            return 0;
        }

        static string TitleFor(NodeType type, int sector)
        {
            switch (type)
            {
                case NodeType.Event:
                    return "Field Choice";
                case NodeType.Hazard:
                    SectorModifierData hazard = SectorModifierCatalog.Find(HazardFor(sector));
                    return hazard != null ? hazard.DisplayName : "Hazard";
                case NodeType.FactionOutpost:
                    return "Faction Outpost";
                case NodeType.SectorEnd:
                    return "Sector Gate";
                default:
                    return "Skirmish";
            }
        }

        static NodeData Make(string id, string title, NodeType type, int sector)
        {
            var node = ScriptableObject.CreateInstance<NodeData>();
            node.hideFlags = HideFlags.HideAndDontSave;
            node.NodeId = id;
            node.DisplayName = title;
            node.NodeType = type;
            node.ArenaId = type == NodeType.Combat ? ArenaGenerator.GeneratedId : ArenaGenerator.AuthoredId;
            node.Exits = new NodeConnector[0];
            node.Entry = new NodeConnector
            {
                ConnectorId = id + "-entry",
                LocalPosition = new Vector3(0f, 0.1f, -10f),
                LinkedNodeId = string.Empty,
            };

            if (type == NodeType.Event)
                node.Event = EventFor(sector);
            else if (type == NodeType.FactionOutpost)
                node.Event = Outpost();
            else if (type == NodeType.Hazard)
                node.HazardModifier = HazardFor(sector);

            return node;
        }

        static void Link(NodeData from, params NodeData[] next)
        {
            var exits = new NodeConnector[next.Length];
            for (int i = 0; i < next.Length; i++)
            {
                exits[i] = new NodeConnector
                {
                    ConnectorId = from.NodeId + "-exit-" + i,
                    LocalPosition = new Vector3(0f, 0f, 12f),
                    LinkedNodeId = next[i].NodeId,
                };
            }

            from.Exits = exits;
        }

        static EventData EventFor(int sector)
        {
            int slot = (sector - 1) % 3;
            if (slot == 1)
            {
                return Pair(
                    "Repair Cache",
                    "A sealed locker, still powered.",
                    "Secure the cache",
                    "The chassis regenerates for the rest of the sector.",
                    SectorModifierId.RepairCacheSecured,
                    "Strip it for salvage",
                    "Salvage drops more often for the rest of the sector.",
                    SectorModifierId.SalvageWindfall);
            }

            if (slot == 2)
            {
                return Pair(
                    "Listening Post",
                    "Someone left the channel open.",
                    "Slow the relay",
                    "Alert climbs more slowly for the rest of the sector.",
                    SectorModifierId.RelayRecovered,
                    "Secure the locker",
                    "The chassis regenerates for the rest of the sector.",
                    SectorModifierId.RepairCacheSecured);
            }

            return Pair(
                "Field Relay",
                "The relay is still warm.",
                "Strip the relay",
                "Alert climbs more slowly for the rest of the sector.",
                SectorModifierId.RelayRecovered,
                "Crack the cache",
                "Salvage drops more often for the rest of the sector.",
                SectorModifierId.SalvageWindfall);
        }

        static EventData Outpost()
        {
            // Faction reputation is Phase 4. This is only a modifier offer.
            return Pair(
                "Faction Outpost",
                "Both banners are flying. One offer stands.",
                "Compact offer",
                "Fewer ranged attackers for the rest of the sector.",
                SectorModifierId.LocalAirSuperiority,
                "Dominion offer",
                "Overdrive lasts longer and cools down faster.",
                SectorModifierId.OverdriveSurplus);
        }

        static EventData Pair(
            string title,
            string body,
            string aLabel,
            string aDetail,
            SectorModifierId a,
            string bLabel,
            string bDetail,
            SectorModifierId b)
        {
            var data = ScriptableObject.CreateInstance<EventData>();
            data.hideFlags = HideFlags.HideAndDontSave;
            data.Title = title;
            data.Body = body;
            data.Choices = new[]
            {
                new EventChoice { Label = aLabel, Detail = aDetail, Modifier = a },
                new EventChoice { Label = bLabel, Detail = bDetail, Modifier = b },
            };
            return data;
        }
    }
}
