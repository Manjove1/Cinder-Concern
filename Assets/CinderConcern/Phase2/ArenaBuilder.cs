using CinderConcern.Phase0;
using UnityEngine;

namespace CinderConcern.Phase2
{
    /// <summary>
    /// Builds a room as two siblings. Combat holds colliders. Dressing holds the theme.
    /// </summary>
    public static class ArenaBuilder
    {
        public static GameObject Build(ArenaRoom room, ArenaThemeData theme)
        {
            var root = new GameObject(room != null ? "GeneratedArena-" + room.Grammar : "GeneratedArena");
            var combat = new GameObject("Combat");
            var dressing = new GameObject("Dressing");
            combat.transform.SetParent(root.transform, false);
            dressing.transform.SetParent(root.transform, false);
            if (room == null)
                return root;

            BuildCombat(combat.transform, room);
            BuildDressing(dressing.transform, room, theme);
            return root;
        }

        public static void ApplyTheme(GameObject arena, ArenaRoom room, ArenaThemeData theme)
        {
            if (arena == null || room == null)
                return;

            Transform dressing = arena.transform.Find("Dressing");
            if (dressing == null)
            {
                var created = new GameObject("Dressing");
                created.transform.SetParent(arena.transform, false);
                dressing = created.transform;
            }

            for (int i = dressing.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(dressing.GetChild(i).gameObject);

            BuildDressing(dressing, room, theme);
        }

        static void BuildCombat(Transform parent, ArenaRoom room)
        {
            ArenaVolume[] volumes = room.Volumes;
            for (int i = 0; i < volumes.Length; i++)
            {
                ArenaVolume volume = volumes[i];
                if (volume.Kind == VolumeKind.Spawn)
                {
                    var marker = new GameObject("Spawn-" + volume.Role);
                    marker.transform.SetParent(parent, false);
                    marker.transform.position = volume.Position;
                    continue;
                }

                if (volume.Kind == VolumeKind.KillPlane)
                {
                    var plane = new GameObject("KillPlane");
                    plane.transform.SetParent(parent, false);
                    plane.transform.position = volume.Position;
                    BoxCollider box = plane.AddComponent<BoxCollider>();
                    box.size = volume.Size;
                    box.isTrigger = true;
                    continue;
                }

                GameObject block = Greybox.Cube(volume.Kind.ToString(), volume.Position, volume.Size, Color.gray);
                block.transform.SetParent(parent, true);
                Renderer renderer = block.GetComponent<Renderer>();
                if (renderer != null)
                    renderer.enabled = false;
            }
        }

        static void BuildDressing(Transform parent, ArenaRoom room, ArenaThemeData theme)
        {
            if (theme == null)
                theme = ArenaThemeCatalog.CompactIndustrial;

            ArenaVolume[] volumes = room.Volumes;
            for (int i = 0; i < volumes.Length; i++)
            {
                ArenaVolume volume = volumes[i];
                if (volume.Kind == VolumeKind.Spawn || volume.Kind == VolumeKind.KillPlane)
                    continue;

                VolumeLook look = ArenaThemeCatalog.LookFor(theme, volume.Kind);
                Vector3 scale = VisualScale(look.VisualScale, volume.Size);
                GameObject visual = Greybox.Cube(volume.Kind.ToString(), volume.Position, scale, look.Color);
                visual.transform.SetParent(parent, true);
                StripCollider(visual);
                if (look.Mesh != null)
                {
                    MeshFilter filter = visual.GetComponent<MeshFilter>();
                    if (filter != null)
                        filter.sharedMesh = look.Mesh;
                }
            }

            if (theme.HazardPrefab == null)
                return;

            GameObject hazard = Object.Instantiate(theme.HazardPrefab, parent);
            hazard.name = "HazardDressing";
            hazard.transform.position = new Vector3(14f, 0.2f, -14f);
            Collider[] colliders = hazard.GetComponentsInChildren<Collider>();
            for (int i = 0; i < colliders.Length; i++)
                Object.DestroyImmediate(colliders[i]);
        }

        static Vector3 VisualScale(Vector3 look, Vector3 size)
        {
            float x = look.x > 0.01f ? look.x : 1f;
            float y = look.y > 0.01f ? look.y : 1f;
            float z = look.z > 0.01f ? look.z : 1f;
            return new Vector3(size.x * x, size.y * y, size.z * z);
        }

        static void StripCollider(GameObject go)
        {
            Collider collider = go.GetComponent<Collider>();
            if (collider != null)
                Object.DestroyImmediate(collider);
        }
    }
}
