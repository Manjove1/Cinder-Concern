using System;
using CinderConcern.Phase0;
using CinderConcern.Phase1;
using UnityEngine;

namespace CinderConcern.Phase2
{
    public static class Phase2Encounter
    {
        static readonly Vector3[] Cover =
        {
            new Vector3(-8f, 1.25f, 8f),
            new Vector3(7f, 1.25f, 12f),
            new Vector3(-3f, 1.25f, 18f),
            new Vector3(14f, 1.25f, 16f),
            new Vector3(-16f, 1.25f, 14f),
        };

        public static GameObject SpawnCombat(
            MechHealth player,
            SpawnBill bill,
            float statMultiplier,
            float aggressionDamage,
            float fireRate,
            Action<MechHealth> onDown)
        {
            return SpawnCombat(player, bill, statMultiplier, aggressionDamage, fireRate, onDown, null);
        }

        public static GameObject SpawnCombat(
            MechHealth player,
            SpawnBill bill,
            float statMultiplier,
            float aggressionDamage,
            float fireRate,
            Action<MechHealth> onDown,
            ArenaRoom room)
        {
            var root = new GameObject("Encounter");
            if (room == null)
                SpawnCover(root.transform);
            int index = 0;
            index = PlaceRole(root.transform, player, EnemyArchetype.Rusher, bill.Rushers, index, statMultiplier, aggressionDamage, fireRate, onDown, room);
            index = PlaceRole(root.transform, player, EnemyArchetype.RangedAttacker, bill.Ranged, index, statMultiplier, aggressionDamage, fireRate, onDown, room);
            PlaceRole(root.transform, player, EnemyArchetype.AttentionGrabber, bill.Grabbers, index, statMultiplier, aggressionDamage, fireRate, onDown, room);
            return root;
        }

        public static GameObject SpawnHazardVolume()
        {
            var root = new GameObject("Encounter");
            GameObject plate = Greybox.Cube(
                "Hazard",
                new Vector3(0f, 0.08f, 4f),
                new Vector3(16f, 0.12f, 16f),
                new Color(0.75f, 0.16f, 0.12f));
            Collider collider = plate.GetComponent<Collider>();
            if (collider != null)
                UnityEngine.Object.DestroyImmediate(collider);
            plate.transform.SetParent(root.transform, true);
            return root;
        }

        static void SpawnCover(Transform parent)
        {
            for (int i = 0; i < Cover.Length; i++)
            {
                GameObject block = Greybox.Cube(
                    "Cover",
                    Cover[i],
                    new Vector3(2.4f, 2.5f, 1.1f),
                    new Color(0.32f, 0.36f, 0.34f));
                CoverVolume.Mark(block);
                block.transform.SetParent(parent, true);
            }
        }

        static int PlaceRole(
            Transform parent,
            MechHealth player,
            EnemyArchetype archetype,
            int count,
            int index,
            float statMultiplier,
            float aggressionDamage,
            float fireRate,
            Action<MechHealth> onDown,
            ArenaRoom room)
        {
            Profile profile = ProfileFor(archetype);
            float rate = fireRate > 0f ? fireRate : 1f;
            float stat = statMultiplier > 0f ? statMultiplier : 1f;
            float aggression = aggressionDamage > 0f ? aggressionDamage : 1f;
            for (int i = 0; i < count; i++)
            {
                Vector3 at = room == null ? Slot(index) : ArenaGenerator.SpawnPosition(room, RoleOf(archetype), i);
                EnemyMechController enemy = Phase1Bootstrap.SpawnEnemy(
                    at,
                    player,
                    index % 2 == 0 ? 1 : -1,
                    archetype,
                    CombatTuning.EnemyHp * profile.Hp * stat,
                    profile.Damage * stat * aggression,
                    profile.Interval / rate,
                    profile.Speed,
                    profile.Sensed);
                enemy.transform.SetParent(parent, true);
                if (onDown != null && enemy.Health != null)
                    enemy.Health.OnMechDestroyed += onDown;
                index++;
            }

            return index;
        }

        static SpawnRole RoleOf(EnemyArchetype archetype)
        {
            switch (archetype)
            {
                case EnemyArchetype.RangedAttacker:
                    return SpawnRole.Ranged;
                case EnemyArchetype.AttentionGrabber:
                    return SpawnRole.Grabber;
                default:
                    return SpawnRole.Rusher;
            }
        }

        static Vector3 Slot(int index)
        {
            const int cols = 5;
            // North and side walls have inner faces at ±29.5. The grabber capsule
            // radius is 0.75, so 28.5 keeps that collider off the wall. Rows that
            // already sit at z <= 24 are unchanged.
            const float inside = 28.5f;
            int col = index % cols;
            int row = index / cols;
            float x = Mathf.Lerp(-16f, 16f, col / (float)(cols - 1));
            float z = 10f + row * 7f;
            return new Vector3(
                Mathf.Clamp(x, -inside, inside),
                0.1f,
                Mathf.Clamp(z, -inside, inside));
        }

        struct Profile
        {
            public float Hp;
            public float Damage;
            public float Speed;
            public float Interval;
            public float Sensed;
        }

        static Profile ProfileFor(EnemyArchetype archetype)
        {
            switch (archetype)
            {
                case EnemyArchetype.Rusher:
                    return new Profile
                    {
                        Hp = Phase2Tuning.RusherHp,
                        Damage = Phase2Tuning.RusherDamage,
                        Speed = Phase2Tuning.RusherSpeed,
                        Interval = Phase2Tuning.RusherFireInterval,
                        Sensed = Phase2Tuning.RusherSensedDistance,
                    };
                case EnemyArchetype.RangedAttacker:
                    return new Profile
                    {
                        Hp = Phase2Tuning.RangedHp,
                        Damage = Phase2Tuning.RangedDamage,
                        Speed = Phase2Tuning.RangedSpeed,
                        Interval = Phase2Tuning.RangedFireInterval,
                        Sensed = Phase2Tuning.RangedSensedDistance,
                    };
                case EnemyArchetype.AttentionGrabber:
                    return new Profile
                    {
                        Hp = Phase2Tuning.GrabberHp,
                        Damage = Phase2Tuning.GrabberDamage,
                        Speed = Phase2Tuning.GrabberSpeed,
                        Interval = Phase2Tuning.GrabberFireInterval,
                        Sensed = Phase2Tuning.GrabberSensedDistance,
                    };
                default:
                    return new Profile { Hp = 1f, Damage = 1f, Speed = 1f, Interval = 1f, Sensed = 1f };
            }
        }
    }
}
