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

    [Serializable]
    public struct NodeConnector
    {
        public string ConnectorId;
        public Vector3 LocalPosition;
        public string LinkedNodeId;
    }

    [Serializable]
    public struct EventChoice
    {
        public string Label;
        public string Detail;
        public SectorModifierId Modifier;
    }

    [CreateAssetMenu(fileName = "Event", menuName = "Cinder Concern/Event Data")]
    public sealed class EventData : ScriptableObject
    {
        public string Title;
        public string Body;
        public EventChoice[] Choices;
    }

    [CreateAssetMenu(fileName = "Node", menuName = "Cinder Concern/Node Data")]
    public sealed class NodeData : ScriptableObject
    {
        public string NodeId;
        public string DisplayName;
        public NodeType NodeType;
        public string ArenaId;
        public EventData Event;
        public NodeConnector Entry;
        public NodeConnector[] Exits;
        public SectorModifierId HazardModifier;
    }
}
