using System;
using System.Collections.Generic;
using CinderConcern.Phase1;
using CinderConcern.Save;
using UnityEngine;

namespace CinderConcern.Phase2
{
    /// <summary>
    /// Presents one event as a prompt and two labels. A choice applies one effect, then marks the node complete.
    /// </summary>
    public sealed class EventResolver
    {
        readonly SaveData save;
        readonly MechHealth health;
        readonly List<SectorModifierId> modifiers;
        EventData current;

        public EventResolver(SaveData save, MechHealth health, List<SectorModifierId> modifiers)
        {
            this.save = save;
            this.health = health;
            this.modifiers = modifiers;
        }

        public bool NodeComplete { get; private set; }

        public bool IsPresented => current != null;

        public string Prompt => current != null ? current.prompt : string.Empty;

        public string LabelA => current != null ? current.choiceA.label : string.Empty;

        public string LabelB => current != null ? current.choiceB.label : string.Empty;

        public static EventData Load(EventData data)
        {
            if (data == null)
            {
                Debug.LogError("Cinder Concern event failed to load.");
                return null;
            }

            if (IsAllowed(data.choiceA.effect) && IsAllowed(data.choiceB.effect))
                return data;

            Debug.LogError("Cinder Concern event " + data.id + " failed to load.");
            return null;
        }

        public static EventData LoadResource(string resourcePath)
        {
            return Load(Resources.Load<EventData>(resourcePath));
        }

        public static bool IsAllowed(EventEffect effect)
        {
            switch (effect.type)
            {
                case EffectType.AddSalvage:
                case EffectType.HealFlat:
                    return effect.amount > 0;
                case EffectType.ApplySectorModifier:
                    SectorModifierId id;
                    return TryResolveModifier(effect.modifierId, out id);
                default:
                    return false;
            }
        }

        public static bool TryResolveModifier(string modifierId, out SectorModifierId id)
        {
            id = SectorModifierId.None;
            if (string.IsNullOrWhiteSpace(modifierId))
                return false;
            if (!Enum.TryParse(modifierId, false, out id) || id == SectorModifierId.None)
                return false;
            return SectorModifierCatalog.Find(id) != null;
        }

        public bool Present(EventData data)
        {
            NodeComplete = false;
            current = null;
            EventData loaded = Load(data);
            if (loaded == null)
                return false;

            current = loaded;
            return true;
        }

        public bool Choose(int index)
        {
            if (NodeComplete || current == null || (index != 0 && index != 1))
                return false;

            EventEffect effect = index == 0 ? current.choiceA.effect : current.choiceB.effect;
            if (!Apply(effect))
                return false;

            NodeComplete = true;
            return true;
        }

        public bool Apply(EventEffect effect)
        {
            switch (effect.type)
            {
                case EffectType.AddSalvage:
                    if (save == null || effect.amount <= 0)
                        return false;
                    save.salvage += effect.amount;
                    return true;
                case EffectType.ApplySectorModifier:
                    SectorModifierId id;
                    if (!TryResolveModifier(effect.modifierId, out id))
                        return false;
                    return SectorRules.TryAdd(modifiers, id);
                case EffectType.HealFlat:
                    if (health == null || !health.Alive || effect.amount <= 0)
                        return false;
                    health.Restore(effect.amount);
                    return true;
                default:
                    return false;
            }
        }
    }
}
