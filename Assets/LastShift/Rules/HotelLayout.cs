using System;

namespace LastShift
{
    public readonly struct HotelPoint
    {
        public readonly float X;
        public readonly float Z;

        public HotelPoint(float x, float z)
        {
            X = x;
            Z = z;
        }
    }

    public sealed class RoomDefinition
    {
        public readonly string Name;
        public readonly float X, Z, Width, Depth;

        public RoomDefinition(string name, float x, float z, float width, float depth)
        {
            Name = name;
            X = x;
            Z = z;
            Width = width;
            Depth = depth;
        }
    }

    public sealed class WallDefinition
    {
        public readonly float X, Z, Width, Depth;

        public WallDefinition(float x, float z, float width, float depth)
        {
            X = x;
            Z = z;
            Width = width;
            Depth = depth;
        }
    }

    public enum StationKind
    {
        GuestRequest, Repair, Delivery, Security, Emergency, AccessItem, Entrance, Ritual, Rescue, Exit
    }

    public sealed class StationDefinition
    {
        public readonly int Id;
        public readonly StationKind Kind;
        public readonly string Name;
        public readonly float X, Z, Range;

        public StationDefinition(int id, StationKind kind, string name, float x, float z, float range = 1.6f)
        {
            Id = id;
            Kind = kind;
            Name = name;
            X = x;
            Z = z;
            Range = range;
        }
    }

    public static class HotelLayout
    {
        public const float CaptureRange = 2f;
        public const float SightRadius = 7.5f;

        // Distance along a unit ray to the first wall face or the edge of sight.
        public static float SightDistance(float x, float z, float dx, float dz)
        {
            float nearest = SightRadius;
            foreach (var wall in Walls)
            {
                float enter = 0, exit = nearest;
                if (ClipAxis(wall.X - x, wall.Width * 0.5f, dx, ref enter, ref exit) &&
                    ClipAxis(wall.Z - z, wall.Depth * 0.5f, dz, ref enter, ref exit))
                    nearest = enter;
            }
            return nearest;
        }

        private static bool ClipAxis(float center, float half, float dir, ref float enter, ref float exit)
        {
            if (Math.Abs(dir) < 0.00001f) return Math.Abs(center) <= half;
            float a = (center - half) / dir, b = (center + half) / dir;
            enter = Math.Max(enter, Math.Min(a, b));
            exit = Math.Min(exit, Math.Max(a, b));
            return enter <= exit;
        }

        public static bool CanSee(float x, float z, float toX, float toZ)
        {
            float dx = toX - x, dz = toZ - z;
            float distance = (float)Math.Sqrt(dx * dx + dz * dz);
            return distance < 0.001f || (distance <= SightRadius &&
                distance <= SightDistance(x, z, dx / distance, dz / distance));
        }
        public const float BelongingRange = 1.65f;
        public const int BelongingStartId = 100;
        public const int EntranceId = 8;
        public const int RitualId = 9;
        public const int RescueId = 10;
        public const int ExitId = 11;

        // The twelve ordinary work rooms are separate from the two connector
        // corridors.  The lair remains a distinct, teleport-only space.
        public static readonly RoomDefinition[] Rooms =
        {
            new RoomDefinition("Infirmary", -18, 5, 12, 6),
            new RoomDefinition("Lobby", -6, 5, 12, 6),
            new RoomDefinition("Guest Wing", 6, 5, 12, 6),
            new RoomDefinition("Security Office", 18, 5, 12, 6),
            new RoomDefinition("Laundry", -18, -5, 12, 6),
            new RoomDefinition("Service", -6, -5, 12, 6),
            new RoomDefinition("Maintenance", 6, -5, 12, 6),
            new RoomDefinition("Lounge", -18, 11, 12, 6),
            new RoomDefinition("Archives", -6, 11, 12, 6),
            new RoomDefinition("Kitchen", 6, 11, 12, 6),
            new RoomDefinition("Dining Room", 18, 11, 12, 6),
            new RoomDefinition("Storage", 0, 19, 12, 6),
            new RoomDefinition("Staff Corridor", -6, 0, 36, 4),
            new RoomDefinition("Upper Gallery Corridor", 0, 15, 48, 2),
            new RoomDefinition("Underground Lair", 21, -5, 8, 8)
        };

        public static readonly WallDefinition[] Walls =
        {
            // Above-ground perimeter.  The staff corridor intentionally ends
            // at Maintenance, so it cannot overlap the legacy lair volume.
            new WallDefinition(-6, -8, 36, 0.26f),
            new WallDefinition(-24, 4, 0.26f, 24),
            new WallDefinition(12, -5, 0.26f, 6),
            new WallDefinition(12, 0, 0.26f, 4),
            new WallDefinition(24, 9, 0.26f, 14),
            new WallDefinition(-15, 16, 18, 0.26f),
            new WallDefinition(15, 16, 18, 0.26f),
            new WallDefinition(-6, 19, 0.26f, 6),
            new WallDefinition(6, 19, 0.26f, 6),
            new WallDefinition(0, 22, 12, 0.26f),

            // Doors between the staff corridor and its six neighbour rooms.
            new WallDefinition(-21.7f, -2, 4.6f, 0.25f),
            new WallDefinition(-12, -2, 9.2f, 0.25f),
            new WallDefinition(0, -2, 9.2f, 0.25f),
            new WallDefinition(9.7f, -2, 4.6f, 0.25f),
            new WallDefinition(-21.7f, 2, 4.6f, 0.25f),
            new WallDefinition(-12, 2, 9.2f, 0.25f),
            new WallDefinition(0, 2, 9.2f, 0.25f),
            new WallDefinition(15.7f, 2, 16.6f, 0.25f),

            // Doors between the north / upper room rows and the gallery.
            new WallDefinition(-21.7f, 8, 4.6f, 0.25f),
            new WallDefinition(-12, 8, 9.2f, 0.25f),
            new WallDefinition(0, 8, 9.2f, 0.25f),
            new WallDefinition(12, 8, 9.2f, 0.25f),
            new WallDefinition(21.7f, 8, 4.6f, 0.25f),
            new WallDefinition(-21.7f, 14, 4.6f, 0.25f),
            new WallDefinition(-12, 14, 9.2f, 0.25f),
            new WallDefinition(0, 14, 9.2f, 0.25f),
            new WallDefinition(12, 14, 9.2f, 0.25f),
            new WallDefinition(21.7f, 14, 4.6f, 0.25f),

            // Vertical room partitions, each with a 2.8-unit centred door.
            new WallDefinition(-12, -7.2f, 0.25f, 1.6f),
            new WallDefinition(-12, -2.8f, 0.25f, 1.6f),
            new WallDefinition(0, -7.2f, 0.25f, 1.6f),
            new WallDefinition(0, -2.8f, 0.25f, 1.6f),
            new WallDefinition(-12, 2.8f, 0.25f, 1.6f),
            new WallDefinition(-12, 7.2f, 0.25f, 1.6f),
            new WallDefinition(0, 2.8f, 0.25f, 1.6f),
            new WallDefinition(0, 7.2f, 0.25f, 1.6f),
            new WallDefinition(12, 2.8f, 0.25f, 1.6f),
            new WallDefinition(12, 7.2f, 0.25f, 1.6f),
            new WallDefinition(-12, 8.8f, 0.25f, 1.6f),
            new WallDefinition(-12, 13.2f, 0.25f, 1.6f),
            new WallDefinition(0, 8.8f, 0.25f, 1.6f),
            new WallDefinition(0, 13.2f, 0.25f, 1.6f),
            new WallDefinition(12, 8.8f, 0.25f, 1.6f),
            new WallDefinition(12, 13.2f, 0.25f, 1.6f),

            // The underground lair remains unchanged and physically isolated.
            new WallDefinition(21, -9, 8, 0.26f),
            new WallDefinition(21, -1, 8, 0.26f),
            new WallDefinition(17, -5, 0.26f, 8),
            new WallDefinition(25, -5, 0.26f, 8)
        };

        public static readonly StationDefinition[] Stations =
        {
            new StationDefinition(1, StationKind.GuestRequest, "Guest requests", -7, 5),
            new StationDefinition(2, StationKind.Repair, "Fuse panel", 7, -6.6f),
            new StationDefinition(3, StationKind.Delivery, "Delivery cart", -7, -5),
            new StationDefinition(4, StationKind.Security, "Keycard terminal", 8, 5.5f),
            new StationDefinition(5, StationKind.Emergency, "Lobby emergency", -9, 3.5f),
            new StationDefinition(6, StationKind.Emergency, "Maintenance emergency", 8.5f, -4),
            new StationDefinition(7, StationKind.AccessItem, "Service override key", 3, -4.5f),
            new StationDefinition(8, StationKind.Entrance, "Concealed stair", 10, -6),
            new StationDefinition(9, StationKind.Ritual, "Ritual station", 23, -5),
            new StationDefinition(10, StationKind.Rescue, "Captive seal", 22, -6.6f),
            new StationDefinition(11, StationKind.Exit, "Exit stair", 18.5f, -5),
            new StationDefinition(12, StationKind.GuestRequest, "Infirmary call bell", -18, 5),
            new StationDefinition(13, StationKind.Security, "Security camera console", 18, 5),
            new StationDefinition(14, StationKind.Delivery, "Laundry chute", -18, -5),
            new StationDefinition(15, StationKind.GuestRequest, "Lounge call bell", -18, 11),
            new StationDefinition(16, StationKind.Security, "Archive records", -6, 11),
            new StationDefinition(17, StationKind.Delivery, "Kitchen service pass", 6, 11),
            new StationDefinition(18, StationKind.GuestRequest, "Dining order bell", 18, 11),
            new StationDefinition(19, StationKind.Repair, "Storage fuse rack", 0, 19)
        };

        // Direct doorway neighbours only.  The lair deliberately has no pair.
        private static readonly string[][] RoomAdjacencies =
        {
            new[] { "Staff Corridor", "Infirmary" },
            new[] { "Staff Corridor", "Lobby" },
            new[] { "Staff Corridor", "Guest Wing" },
            new[] { "Staff Corridor", "Laundry" },
            new[] { "Staff Corridor", "Service" },
            new[] { "Staff Corridor", "Maintenance" },
            new[] { "Upper Gallery Corridor", "Lounge" },
            new[] { "Upper Gallery Corridor", "Archives" },
            new[] { "Upper Gallery Corridor", "Kitchen" },
            new[] { "Upper Gallery Corridor", "Dining Room" },
            new[] { "Upper Gallery Corridor", "Storage" },
            new[] { "Infirmary", "Lobby" },
            new[] { "Lobby", "Guest Wing" },
            new[] { "Guest Wing", "Security Office" },
            new[] { "Laundry", "Service" },
            new[] { "Service", "Maintenance" },
            new[] { "Infirmary", "Lounge" },
            new[] { "Lobby", "Archives" },
            new[] { "Guest Wing", "Kitchen" },
            new[] { "Security Office", "Dining Room" },
            new[] { "Lounge", "Archives" },
            new[] { "Archives", "Kitchen" },
            new[] { "Kitchen", "Dining Room" }
        };

        public static readonly HotelPoint[] SpawnPoints =
        {
            new HotelPoint(-7.5f, -0.7f), new HotelPoint(-5.5f, -0.7f),
            new HotelPoint(-3.5f, -0.7f), new HotelPoint(-1.5f, -0.7f),
            new HotelPoint(-7.5f, 0.7f), new HotelPoint(-5.5f, 0.7f),
            new HotelPoint(-3.5f, 0.7f), new HotelPoint(-1.5f, 0.7f)
        };

        public static readonly string[] QuickChats =
        {
            "Where were you?", "Check the keycard log.", "I found a belonging.",
            "I can take the next job.", "We need the override key.", "Let's investigate together."
        };

        public static readonly string[] DistressClues =
        {
            "The floor vibrates beneath me.", "I can hear pipes behind the wall.",
            "The emergency is covering the noise."
        };

        public static StationDefinition FindStation(int id)
        {
            return id >= 1 && id <= Stations.Length ? Stations[id - 1] : null;
        }

        public static bool IsLair(float x, float z) => x >= 17 && x <= 25 && z >= -9 && z <= -1;

        public static string RoomAt(float x, float z)
        {
            if (IsLair(x, z))
                return "Underground Lair";
            foreach (var room in Rooms)
                if (room.Name != "Underground Lair" && Contains(room, x, z))
                    return room.Name;
            return "Unknown room";
        }

        public static bool AreAdjacentRooms(float sourceX, float sourceZ, float listenerX, float listenerZ)
        {
            var source = RoomAt(sourceX, sourceZ);
            var listener = RoomAt(listenerX, listenerZ);
            if (source == listener || source == "Unknown room" || listener == "Unknown room" ||
                source == "Underground Lair" || listener == "Underground Lair")
                return false;

            // Corridors are large connectors, not all-to-all audio zones.  A
            // cue crosses a corridor doorway only while both players are local.
            if ((IsCorridor(source) || IsCorridor(listener)) &&
                DistanceSquared(sourceX, sourceZ, listenerX, listenerZ) > 64f)
                return false;

            foreach (var pair in RoomAdjacencies)
                if ((pair[0] == source && pair[1] == listener) || (pair[0] == listener && pair[1] == source))
                    return true;
            return false;
        }

        internal static bool CanStand(float x, float z)
        {
            const float radius = 0.22f;
            if (!IsAboveGround(x, z) && !IsLair(x, z))
                return false;

            foreach (var wall in Walls)
                if (Math.Abs(wall.X - x) < wall.Width / 2 + radius &&
                    Math.Abs(wall.Z - z) < wall.Depth / 2 + radius)
                    return false;
            return true;
        }

        private static bool IsAboveGround(float x, float z)
        {
            foreach (var room in Rooms)
                if (room.Name != "Underground Lair" && Contains(room, x, z))
                    return true;
            return false;
        }

        private static bool IsCorridor(string room) =>
            room == "Staff Corridor" || room == "Upper Gallery Corridor";

        private static bool Contains(RoomDefinition room, float x, float z) =>
            Math.Abs(room.X - x) <= room.Width / 2 && Math.Abs(room.Z - z) <= room.Depth / 2;

        private static float DistanceSquared(float x1, float z1, float x2, float z2)
        {
            var x = x2 - x1;
            var z = z2 - z1;
            return x * x + z * z;
        }

        internal static bool CanReach(float fromX, float fromZ, float toX, float toZ, float range)
        {
            var x = toX - fromX;
            var z = toZ - fromZ;
            if (x * x + z * z > range * range)
                return false;

            var steps = (int)Math.Ceiling(range / 0.15f);
            for (var index = 1; index < steps; index++)
            {
                var portion = (float)index / steps;
                if (!CanStand(fromX + x * portion, fromZ + z * portion))
                    return false;
            }
            return true;
        }
    }
}
