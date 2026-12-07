using System;
using UnityEngine;

namespace CinderConcern.Phase2
{
    public enum NodeType
    {
        Combat,
        Event,
        Hazard,
        FactionOutpost,
        SectorEnd,
    }

    public enum NodeMarker
    {
        None,
        Elite,
        Siege,
    }

    [Serializable]
    public struct NodeConnector
    {
        public string ConnectorId;
        public Vector3 LocalPosition;
        public string LinkedNodeId;
    }

    [CreateAssetMenu(fileName = "Node", menuName = "Cinder Concern/Node Data")]
    public sealed class NodeData : ScriptableObject
    {
        public string NodeId;
        public string DisplayName;
        public NodeType NodeType;
        public NodeMarker Marker;
        public bool PassiveChoice;
        public string ArenaId;
        public EventData Event;
        public NodeConnector Entry;
        public NodeConnector[] Exits;
        public SectorModifierId HazardModifier;
    }
}
