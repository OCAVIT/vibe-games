using TrackSystem;
using UnityEngine;

namespace BuildSystem
{
    // Заглушки окружения. Фасад смотрит на +Z, опорная точка внизу по центру фасада, корпус уходит назад по -Z.
    // Генератор ставит их фасадом к дороге. Имя префаба совпадает с именем модели, которая заменит заглушку.
    static class SceneryPrefabs
    {
        public static Scenery[] Buildings()
        {
            return new[]
            {
                Building("BuildingTower", 7f, 19f, 8f, "8FA1B3", "5E6B80", "2E3A4F", 6, null),
                Building("BuildingBlock", 11f, 8f, 8f, "D0B48C", "8C7356", "3B4252", 2, "FF8A3D"),
                Building("BuildingMid", 6.5f, 12.5f, 7f, "B48EAD", "7D6377", "2E3440", 4, null),
                Building("BuildingShop", 8f, 5.5f, 7f, "88A9A2", "5B7A74", "2E3A4F", 1, "E5484D")
            };
        }

        static Scenery Building(string name, float width, float height, float depth, string body, string trim, string glass,
            int floors, string accent)
        {
            var root = new GameObject(name);
            Parts.AddModel(root.transform, name, parent =>
            {
                Material bodyMaterial = Parts.Lit(name, Parts.Hex(body), 0.15f);
                Material trimMaterial = Parts.Lit(name + " Trim", Parts.Hex(trim), 0.15f);
                Material glassMaterial = Parts.Lit("Window Glass", Parts.Hex(glass), 0.85f, Parts.Hex("3A4A66") * 0.4f);

                Parts.Part(parent, PrimitiveType.Cube, "Body", new Vector3(0f, height / 2f, -depth / 2f), new Vector3(width, height, depth), bodyMaterial);
                Parts.Part(parent, PrimitiveType.Cube, "Roof", new Vector3(0f, height + 0.15f, -depth / 2f),
                    new Vector3(width + 0.3f, 0.3f, depth + 0.3f), trimMaterial);

                // Окна полосами по этажам: на фасаде, обращённом к дороге.
                float ground = accent != null ? 2.6f : 1.2f;
                float floor = (height - ground - 0.8f) / floors;
                for (int i = 0; i < floors; i++)
                {
                    float y = ground + floor * (i + 0.5f);
                    Parts.Part(parent, PrimitiveType.Cube, $"Windows {i + 1}", new Vector3(0f, y, 0.04f),
                        new Vector3(width * 0.78f, floor * 0.48f, 0.08f), glassMaterial, shadows: false);
                }

                if (accent == null) return;
                // Витрина первого этажа и навес над тротуаром.
                Material accentMaterial = Parts.Lit(name + " Accent", Parts.Hex(accent), 0.3f, Parts.Hex(accent) * 0.35f);
                Parts.Part(parent, PrimitiveType.Cube, "Shopfront", new Vector3(0f, 1.1f, 0.05f), new Vector3(width * 0.86f, 1.7f, 0.1f), glassMaterial, shadows: false);
                Parts.Part(parent, PrimitiveType.Cube, "Awning", new Vector3(0f, 2.3f, 0.7f), new Vector3(width * 0.9f, 0.14f, 1.4f), accentMaterial);
            });
            return Save(root, width);
        }

        public static Scenery Lamp()
        {
            var root = new GameObject("Lamp");
            Parts.AddModel(root.transform, "Lamp", parent =>
            {
                Material metal = Parts.Lit("Lamp Metal", Parts.Hex("3B4252"), 0.5f);
                Material light = Parts.Lit("Lamp Light", Parts.Hex("FFE6A8"), 0.5f, Parts.Hex("FFD27A") * 2.2f);
                Parts.Part(parent, PrimitiveType.Cylinder, "Base", new Vector3(0f, 0.15f, 0f), new Vector3(0.32f, 0.15f, 0.32f), metal);
                Parts.Part(parent, PrimitiveType.Cylinder, "Pole", new Vector3(0f, 2.25f, 0f), new Vector3(0.14f, 2.25f, 0.14f), metal);
                Parts.Part(parent, PrimitiveType.Cube, "Arm", new Vector3(0f, 4.45f, 0.62f), new Vector3(0.1f, 0.1f, 1.3f), metal);
                Parts.Part(parent, PrimitiveType.Cube, "Head", new Vector3(0f, 4.33f, 1.2f), new Vector3(0.36f, 0.14f, 0.52f), light, shadows: false);
            });
            return Save(root, 0.6f);
        }

        public static Scenery Tree()
        {
            var root = new GameObject("Tree");
            Parts.AddModel(root.transform, "Tree", parent =>
            {
                Material bark = Parts.Lit("Tree Bark", Parts.Hex("7A5C46"), 0.1f);
                Material leaves = Parts.Lit("Tree Leaves", Parts.Hex("6FA86A"), 0.1f);
                Material leavesLight = Parts.Lit("Tree Leaves Light", Parts.Hex("8CC084"), 0.1f);
                Parts.Part(parent, PrimitiveType.Cylinder, "Trunk", new Vector3(0f, 1.1f, 0f), new Vector3(0.26f, 1.1f, 0.26f), bark);
                Parts.Part(parent, PrimitiveType.Sphere, "Crown", new Vector3(0f, 2.9f, 0f), new Vector3(2.3f, 2f, 2.3f), leaves);
                Parts.Part(parent, PrimitiveType.Sphere, "Crown Top", new Vector3(0.35f, 3.8f, 0.2f), new Vector3(1.5f, 1.4f, 1.5f), leavesLight);
            });
            return Save(root, 2.3f);
        }

        // Арка над дорогой: стойки на тротуарах, табло высоко над полосами, задеть его нельзя.
        public static Scenery Arch()
        {
            var root = new GameObject("Arch");
            Parts.AddModel(root.transform, "Arch", parent =>
            {
                Material frame = Parts.Lit("Arch Frame", Parts.Hex("2E3440"), 0.4f);
                Material sign = Parts.Lit("Arch Sign", Parts.Hex("FFC83D"), 0.4f, Parts.Hex("FFB800") * 1.2f);
                Material signBack = Parts.Lit("Arch Sign Back", Parts.Hex("3B4252"), 0.3f);
                for (int side = -1; side <= 1; side += 2)
                {
                    Parts.Part(parent, PrimitiveType.Cube, side < 0 ? "Post L" : "Post R", new Vector3(side * 5.6f, 3.1f, 0f), new Vector3(0.5f, 6.2f, 0.5f), frame);
                }
                Parts.Part(parent, PrimitiveType.Cube, "Beam", new Vector3(0f, 6.35f, 0f), new Vector3(11.7f, 0.6f, 0.6f), frame);
                Parts.Part(parent, PrimitiveType.Cube, "Sign Back", new Vector3(0f, 5.35f, 0f), new Vector3(5.4f, 1.5f, 0.22f), signBack);
                Parts.Part(parent, PrimitiveType.Cube, "Sign", new Vector3(0f, 5.35f, -0.13f), new Vector3(5f, 1.1f, 0.06f), sign, shadows: false);
            });
            return Save(root, 0.6f);
        }

        static Scenery Save(GameObject root, float length)
        {
            var scenery = root.AddComponent<Scenery>();
            Parts.Set(scenery, "length", length);
            return Parts.SavePrefab(root).GetComponent<Scenery>();
        }
    }
}
