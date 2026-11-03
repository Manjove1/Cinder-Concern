using System;
using UnityEngine;

namespace CinderConcern.Phase2
{
    [Serializable]
    public struct VolumeLook
    {
        public Mesh Mesh;
        public Color Color;
        public Vector3 VisualScale;
    }

    /// <summary>
    /// Maps room volumes to dressing. Collider sizes stay on the room.
    /// </summary>
    [CreateAssetMenu(fileName = "ArenaTheme", menuName = "Cinder Concern/Arena Theme")]
    public sealed class ArenaThemeData : ScriptableObject
    {
        public string ThemeId;
        public string DisplayName;
        public VolumeLook Floor;
        public VolumeLook Wall;
        public VolumeLook Pillar;
        public VolumeLook Crate;
        public VolumeLook Gantry;
        public GameObject HazardPrefab;
    }

    public static class ArenaThemeCatalog
    {
        static ArenaThemeData compact;
        static ArenaThemeData dominion;

        public static ArenaThemeData CompactIndustrial => compact != null ? compact : compact = Build(
            "compact",
            "Compact industrial",
            new Color(0.16f, 0.15f, 0.14f),
            new Color(0.30f, 0.26f, 0.22f),
            new Color(0.42f, 0.24f, 0.16f),
            1.25f,
            new Color(0.72f, 0.38f, 0.12f),
            1.08f,
            new Color(0.45f, 0.32f, 0.18f));

        public static ArenaThemeData DominionAgile => dominion != null ? dominion : dominion = Build(
            "dominion",
            "Dominion agile",
            new Color(0.12f, 0.16f, 0.22f),
            new Color(0.62f, 0.72f, 0.78f),
            new Color(0.75f, 0.86f, 0.92f),
            0.7f,
            new Color(0.25f, 0.62f, 0.74f),
            0.88f,
            new Color(0.55f, 0.78f, 0.86f));

        public static ArenaThemeData ForSector(int sector)
        {
            return sector % 2 == 0 ? DominionAgile : CompactIndustrial;
        }

        public static VolumeLook LookFor(ArenaThemeData theme, VolumeKind kind)
        {
            if (theme == null)
                theme = CompactIndustrial;

            switch (kind)
            {
                case VolumeKind.Floor:
                    return theme.Floor;
                case VolumeKind.Wall:
                    return theme.Wall;
                case VolumeKind.Pillar:
                    return theme.Pillar;
                case VolumeKind.Crate:
                    return theme.Crate;
                case VolumeKind.Gantry:
                    return theme.Gantry;
                default:
                    return theme.Floor;
            }
        }

        static ArenaThemeData Build(
            string id,
            string name,
            Color floor,
            Color wall,
            Color pillar,
            float pillarScale,
            Color crate,
            float crateScale,
            Color gantry)
        {
            var theme = ScriptableObject.CreateInstance<ArenaThemeData>();
            theme.hideFlags = HideFlags.HideAndDontSave;
            theme.ThemeId = id;
            theme.DisplayName = name;
            theme.Floor = Look(floor, 1f);
            theme.Wall = Look(wall, 1f);
            theme.Pillar = Look(pillar, pillarScale);
            theme.Crate = Look(crate, crateScale);
            theme.Gantry = Look(gantry, 1f);
            return theme;
        }

        static VolumeLook Look(Color color, float scale)
        {
            return new VolumeLook
            {
                Color = color,
                VisualScale = new Vector3(scale, 1f, scale),
            };
        }
    }
}
