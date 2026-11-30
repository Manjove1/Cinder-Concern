using System;
using UnityEngine;

namespace CinderConcern.Phase2
{
    public enum EffectType
    {
        AddSalvage = 1,
        ApplySectorModifier = 2,
        HealFlat = 3,
    }

    [Serializable]
    public struct EventEffect
    {
        public EffectType type;
        public int amount;
        public string modifierId;
    }

    [Serializable]
    public struct EventChoice
    {
        public string label;
        public EventEffect effect;
    }

    [CreateAssetMenu(fileName = "Event", menuName = "Cinder Concern/Event Data")]
    public sealed class EventData : ScriptableObject
    {
        public string id;
        public string prompt;
        public EventChoice choiceA;
        public EventChoice choiceB;
    }
}
