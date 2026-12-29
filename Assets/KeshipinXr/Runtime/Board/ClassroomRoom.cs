using UnityEngine;

namespace KeshipinXr
{
    /// <summary>A Heisei-style classroom around the play desk. Sizes follow the PC classroom.</summary>
    public static class ClassroomRoom
    {
        const float RoomHalfX = 3.5f;
        const float RoomHalfZ = 4.5f;
        const float RoomHeight = 3f;
        const float Shell = 0.12f;

        public static GameObject Build(Transform parent, ClassroomLook look)
        {
            var room = new GameObject("VrClassroom");
            room.transform.SetParent(parent, false);

            Box(room.transform, "Floor", new Vector3(0f, -0.04f, 0f), new Vector3(RoomHalfX * 2f + Shell * 2f, 0.08f, RoomHalfZ * 2f + Shell * 2f), look.Floor);
            Box(room.transform, "Ceiling", new Vector3(0f, RoomHeight + 0.04f, 0f), new Vector3(RoomHalfX * 2f + Shell * 2f, 0.08f, RoomHalfZ * 2f + Shell * 2f), look.Wall);
            Box(room.transform, "Wall_Front", new Vector3(0f, RoomHeight * 0.5f, RoomHalfZ + Shell * 0.5f), new Vector3(RoomHalfX * 2f + Shell * 2f, RoomHeight + 0.08f, Shell), look.Wall);
            Box(room.transform, "Wall_Back", new Vector3(0f, RoomHeight * 0.5f, -RoomHalfZ - Shell * 0.5f), new Vector3(RoomHalfX * 2f + Shell * 2f, RoomHeight + 0.08f, Shell), look.Wall);

            BuildWindows(room.transform, look);
            BuildCorridor(room.transform, look);
            BuildChalkboard(room.transform, look);
            BuildBackWall(room.transform, look);
            BuildFurniture(room.transform, look);
            BuildYard(room.transform, look);
            return room;
        }

        static void BuildWindows(Transform room, ClassroomLook look)
        {
            const int bays = 4;
            const float pillar = 0.35f;
            var bay = (RoomHalfZ * 2f - (bays + 1) * pillar) / bays;
            var step = bay + pillar;
            Box(room, "Wall_Window_Sill", new Vector3(-RoomHalfX - Shell * 0.5f, 0.45f, 0f), new Vector3(Shell, 0.9f, RoomHalfZ * 2f), look.Wall);
            Box(room, "Wall_Window_Header", new Vector3(-RoomHalfX - Shell * 0.5f, 2.75f, 0f), new Vector3(Shell, 0.5f, RoomHalfZ * 2f), look.Wall);

            for (var i = 0; i <= bays; i++)
            {
                var z = -RoomHalfZ + i * step + pillar * 0.5f;
                Box(room, "Wall_Window_Pillar", new Vector3(-RoomHalfX - Shell * 0.5f, 1.7f, z), new Vector3(Shell, 1.6f, pillar), look.Wall);
            }

            for (var j = 0; j < bays; j++)
            {
                var zMin = -RoomHalfZ + pillar + j * step;
                var zMax = zMin + bay;
                var zc = (zMin + zMax) * 0.5f;
                Box(room, "WinFrame_Sill", new Vector3(-RoomHalfX + 0.02f, 0.92f, zc), new Vector3(0.08f, 0.04f, bay), look.Frame);
                Box(room, "WinFrame_Head", new Vector3(-RoomHalfX + 0.02f, 2.48f, zc), new Vector3(0.08f, 0.04f, bay), look.Frame);
                Box(room, "Glass", new Vector3(-RoomHalfX - 0.01f, 1.7f, zc), new Vector3(0.02f, 1.52f, bay - 0.04f), look.Glass);
                Box(room, "Curtain_L", new Vector3(-RoomHalfX + 0.1f, 1.6f, zMin + 0.16f), new Vector3(0.05f, 2.3f, 0.32f), look.Curtain);
                Box(room, "Curtain_R", new Vector3(-RoomHalfX + 0.1f, 1.6f, zMax - 0.16f), new Vector3(0.05f, 2.3f, 0.32f), look.Curtain);
            }
        }

        static void BuildCorridor(Transform room, ClassroomLook look)
        {
            Box(room, "Wall_Corridor_Lower", new Vector3(RoomHalfX + Shell * 0.5f, 0.6f, 0f), new Vector3(Shell, 1.2f, 5.1f), look.Wall);
            Box(room, "Wall_Corridor_Upper", new Vector3(RoomHalfX + Shell * 0.5f, 2.7f, 0f), new Vector3(Shell, 0.6f, RoomHalfZ * 2f), look.Wall);
            Box(room, "Wall_Corridor_Front", new Vector3(RoomHalfX + Shell * 0.5f, 1.5f, 4.05f), new Vector3(Shell, 3f, 0.9f), look.Wall);
            Box(room, "Wall_Corridor_Back", new Vector3(RoomHalfX + Shell * 0.5f, 1.5f, -4.05f), new Vector3(Shell, 3f, 0.9f), look.Wall);
            Box(room, "Door_Front", new Vector3(RoomHalfX + 0.02f, 1f, 3.45f), new Vector3(0.04f, 2f, 1.7f), look.Door);
            Box(room, "Door_Back", new Vector3(RoomHalfX + 0.02f, 1f, -3.45f), new Vector3(0.04f, 2f, 1.7f), look.Door);
            Box(room, "CorrGlass", new Vector3(RoomHalfX - 0.01f, 1.8f, 0f), new Vector3(0.02f, 1.1f, 4.6f), look.Glass);
            Box(room, "CorridorFloor", new Vector3(RoomHalfX + 1.2f, -0.04f, 0f), new Vector3(2.2f, 0.08f, 9.2f), look.Floor);
            Box(room, "Wall_CorridorFar", new Vector3(RoomHalfX + 2.3f, 1.5f, 0f), new Vector3(Shell, 3f, 9.2f), look.Wall);
        }

        static void BuildChalkboard(Transform room, ClassroomLook look)
        {
            Box(room, "ChalkFrame", new Vector3(0f, 1.55f, RoomHalfZ - 0.02f), new Vector3(3.8f, 1.4f, 0.04f), look.Trim);
            Box(room, "Chalkboard", new Vector3(0f, 1.55f, RoomHalfZ - 0.04f), new Vector3(3.6f, 1.3f, 0.04f), look.Chalk);
            Box(room, "ChalkLedge", new Vector3(0f, 0.86f, RoomHalfZ - 0.11f), new Vector3(3.7f, 0.05f, 0.14f), look.Trim);
            Disc(room, "ClockRim", new Vector3(2.2f, 2.65f, RoomHalfZ - 0.02f), 0.18f, 0.03f, look.Trim);
            Disc(room, "Clock", new Vector3(2.2f, 2.65f, RoomHalfZ - 0.04f), 0.16f, 0.03f, look.Clock);
            PlaceTeacherDesk(room, look);
        }

        static void BuildBackWall(Transform room, ClassroomLook look)
        {
            Box(room, "Bulletin", new Vector3(0f, 1.9f, -RoomHalfZ + 0.03f), new Vector3(2.4f, 1.2f, 0.04f), look.Cork);
            Box(room, "Locker", new Vector3(2.6f, 0.9f, -RoomHalfZ + 0.24f), new Vector3(0.9f, 1.8f, 0.45f), look.Frame);
        }

        static void BuildFurniture(Transform room, ClassroomLook look)
        {
            var spots = new[]
            {
                new Vector3(-1.6f, 0f, -2.6f),
                new Vector3(1.6f, 0f, -2.6f),
                new Vector3(-1.6f, 0f, 1.8f),
                new Vector3(1.6f, 0f, 1.8f),
                new Vector3(-1.6f, 0f, -3.6f),
                new Vector3(1.6f, 0f, -3.6f)
            };
            for (var i = 0; i < spots.Length; i++)
            {
                PlacePropDesk(room, spots[i], look);
            }
        }

        static void PlacePropDesk(Transform room, Vector3 origin, ClassroomLook look)
        {
            var desk = new GameObject("PropDesk");
            desk.transform.SetParent(room, false);
            desk.transform.localPosition = origin + new Vector3(0f, RoundedDesk.TopAboveFloor - RoundedDesk.Thickness * 0.5f, 0f);
            Box(desk.transform, "Top", Vector3.zero, new Vector3(0.58f, 0.04f, 0.42f), look.Desk);
            Box(desk.transform, "Tray", new Vector3(0f, -0.1f, 0.02f), new Vector3(0.48f, 0.02f, 0.34f), look.Leg);
            foreach (var xz in new[] { new Vector2(-0.24f, -0.16f), new Vector2(0.24f, -0.16f), new Vector2(-0.24f, 0.16f), new Vector2(0.24f, 0.16f) })
            {
                Box(desk.transform, "Leg", new Vector3(xz.x, -0.365f, xz.y), new Vector3(0.035f, 0.69f, 0.035f), look.Leg);
            }
        }

        static void BuildYard(Transform room, ClassroomLook look)
        {
            var yard = GameObject.CreatePrimitive(PrimitiveType.Quad);
            yard.name = "SchoolyardView";
            yard.transform.SetParent(room, false);
            yard.transform.localPosition = new Vector3(-10f, 3.4f, 0f);
            yard.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
            yard.transform.localScale = new Vector3(26f, 8f, 1f);
            Object.Destroy(yard.GetComponent<Collider>());
            yard.GetComponent<Renderer>().sharedMaterial = look.Yard;

            var ground = GameObject.CreatePrimitive(PrimitiveType.Quad);
            ground.name = "YardGround";
            ground.transform.SetParent(room, false);
            ground.transform.localPosition = new Vector3(-RoomHalfX - 3.2f, -0.02f, 0f);
            ground.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ground.transform.localScale = new Vector3(6.4f, 18f, 1f);
            Object.Destroy(ground.GetComponent<Collider>());
            ground.GetComponent<Renderer>().sharedMaterial = look.YardGround;
        }

        static void PlaceTeacherDesk(Transform room, ClassroomLook look)
        {
            var desk = new GameObject("TeacherDesk");
            desk.transform.SetParent(room, false);
            desk.transform.localPosition = new Vector3(1.4f, 0.74f, RoomHalfZ - 1.5f);
            Box(desk.transform, "Top", Vector3.zero, new Vector3(1.0f, 0.04f, 0.5f), look.Desk);
            foreach (var xz in new[] { new Vector2(-0.44f, -0.2f), new Vector2(0.44f, -0.2f), new Vector2(-0.44f, 0.2f), new Vector2(0.44f, 0.2f) })
            {
                Box(desk.transform, "Leg", new Vector3(xz.x, -0.37f, xz.y), new Vector3(0.04f, 0.70f, 0.04f), look.Leg);
            }
        }

        static void Disc(Transform parent, string name, Vector3 localPosition, float radius, float depth, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(radius * 2f, depth * 0.5f, radius * 2f);
            Object.Destroy(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = material;
        }

        static void Box(Transform parent, string name, Vector3 localPosition, Vector3 size, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = size;
            Object.Destroy(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = material;
        }
    }
}
