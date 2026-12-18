using UnityEngine;

namespace ARFurniture
{
    /// <summary>
    /// Процедурная фабрика 3D-моделей мебели с корректными реальными габаритами,
    /// коллайдерами, физикой, кольцом выделения, контуром планировки и 3D-меткой расстояния.
    /// Позволяет запускать проект «из коробки» без загрузки внешних 3D-ассетов.
    /// </summary>
    public static class ProceduralFurnitureFactory
    {
        public static GameObject CreateFurnitureInstance(FurnitureItemData data, bool isPreview = false)
        {
            GameObject root = new GameObject(isPreview ? $"Preview_{data.id}" : $"Furniture_{data.id}");

            GameObject visualRoot = new GameObject("VisualModel");
            visualRoot.transform.SetParent(root.transform, false);

            Light lampLight = null;
            Renderer lampShadeRenderer = null;

            if (data.customPrefab != null)
            {
                GameObject custom = Object.Instantiate(data.customPrefab, visualRoot.transform);
                custom.transform.localPosition = Vector3.zero;
                custom.transform.localRotation = Quaternion.identity;
            }
            else
            {
                switch (data.proceduralType)
                {
                    case ProceduralModelType.Sofa:
                        BuildSofa(visualRoot.transform, data);
                        break;
                    case ProceduralModelType.CoffeeTable:
                        BuildCoffeeTable(visualRoot.transform, data);
                        break;
                    case ProceduralModelType.Wardrobe:
                        BuildWardrobe(visualRoot.transform, data);
                        break;
                    case ProceduralModelType.FloorLamp:
                        BuildFloorLamp(visualRoot.transform, data, out lampLight, out lampShadeRenderer);
                        break;
                    case ProceduralModelType.WallPainting:
                        BuildWallPainting(visualRoot.transform, data);
                        break;
                }
            }

            // Удаляем лишние дочерние коллайдеры у примитивов, чтобы физика работала единым BoxCollider
            foreach (Collider col in visualRoot.GetComponentsInChildren<Collider>())
            {
                Object.Destroy(col);
            }

            if (isPreview)
            {
                ApplyPreviewMaterial(visualRoot, new Color(0.15f, 0.85f, 0.45f, 0.48f));
                if (lampLight != null) lampLight.enabled = false;
                return root;
            }

            // Единый физический коллайдер по реальным габаритам мебели
            BoxCollider box = root.AddComponent<BoxCollider>();
            Vector3 dim = data.realDimensionsMeters;
            if (data.placementType == SurfacePlacementType.Wall)
            {
                // Для настенной картины опора по задней стенке Z = 0, модель выступает в +Z
                box.size = new Vector3(dim.x, dim.y, Mathf.Max(0.06f, dim.z));
                box.center = new Vector3(0f, 0f, box.size.z * 0.5f);
            }
            else
            {
                // Для напольной мебели опора строго по Y = 0
                box.size = dim;
                box.center = new Vector3(0f, dim.y * 0.5f, 0f);
            }

            // Физическая основа (Rigidbody) — по умолчанию Kinematic, при «Тесте физики» падает на пол под гравитацией
            Rigidbody rb = root.AddComponent<Rigidbody>();
            rb.mass = Mathf.Clamp(dim.x * dim.y * dim.z * 25f, 5f, 60f);
            rb.isKinematic = true;
            rb.useGravity = true;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;

            // Кольцо/рамка выделения
            GameObject selectionRing = CreateOutlineFrame(
                root.transform,
                "SelectionIndicator",
                data.placementType == SurfacePlacementType.Wall ? new Vector2(dim.x + 0.08f, dim.y + 0.08f) : new Vector2(dim.x + 0.14f, dim.z + 0.14f),
                data.placementType == SurfacePlacementType.Wall,
                new Color(0.22f, 0.74f, 0.97f, 0.9f),
                0.025f
            );
            selectionRing.SetActive(false);

            // Контур планировки (активируется при наклоне камеры сверху вниз)
            GameObject blueprintOutline = CreateOutlineFrame(
                root.transform,
                "BlueprintOutline",
                data.placementType == SurfacePlacementType.Wall ? new Vector2(dim.x + 0.16f, dim.y + 0.16f) : new Vector2(dim.x + 0.24f, dim.z + 0.24f),
                data.placementType == SurfacePlacementType.Wall,
                new Color(0.98f, 0.75f, 0.14f, 0.95f),
                0.03f
            );
            blueprintOutline.SetActive(false);

            // 3D-инфоплашка (всегда поворачивается к пользователю, показывает расстояние и габариты)
            TextMesh infoTag = CreateWorldInfoTag(root.transform, data);

            // Основной скрипт AR-мебели
            ARFurnitureObject furnitureObj = root.AddComponent<ARFurnitureObject>();
            furnitureObj.Initialize(data, box, rb, selectionRing, blueprintOutline, infoTag, lampLight, lampShadeRenderer);

            return root;
        }

        public static void ApplyPreviewMaterial(GameObject target, Color tint)
        {
            Material ghostMat = MaterialHelper.CreateTransparentMaterial(tint);
            foreach (Renderer r in target.GetComponentsInChildren<Renderer>())
            {
                r.sharedMaterial = ghostMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private static GameObject AddPart(Transform parent, PrimitiveType type, string name, Vector3 localPos, Vector3 localScale, Material mat, Vector3 localEuler = default)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPos;
            part.transform.localScale = localScale;
            part.transform.localRotation = Quaternion.Euler(localEuler);
            Renderer rend = part.GetComponent<Renderer>();
            if (rend != null && mat != null)
                rend.sharedMaterial = mat;
            return part;
        }

        private static void BuildSofa(Transform parent, FurnitureItemData data)
        {
            Material fabric = MaterialHelper.CreateLitMaterial(data.primaryColor, 0.12f);
            Material pillowMat = MaterialHelper.CreateLitMaterial(Color.Lerp(data.primaryColor, Color.white, 0.45f), 0.1f);
            Material wood = MaterialHelper.CreateLitMaterial(data.secondaryColor, 0.35f);

            float w = data.realDimensionsMeters.x;
            float h = data.realDimensionsMeters.y;
            float d = data.realDimensionsMeters.z;

            // Ножки (4 шт.)
            float legH = 0.12f;
            float lx = w * 0.44f;
            float lz = d * 0.38f;
            AddPart(parent, PrimitiveType.Cube, "LegFL", new Vector3(-lx, legH * 0.5f, lz), new Vector3(0.06f, legH, 0.06f), wood);
            AddPart(parent, PrimitiveType.Cube, "LegFR", new Vector3(lx, legH * 0.5f, lz), new Vector3(0.06f, legH, 0.06f), wood);
            AddPart(parent, PrimitiveType.Cube, "LegBL", new Vector3(-lx, legH * 0.5f, -lz), new Vector3(0.06f, legH, 0.06f), wood);
            AddPart(parent, PrimitiveType.Cube, "LegBR", new Vector3(lx, legH * 0.5f, -lz), new Vector3(0.06f, legH, 0.06f), wood);

            // Каркас основания
            AddPart(parent, PrimitiveType.Cube, "BaseFrame", new Vector3(0f, legH + 0.07f, 0f), new Vector3(w, 0.14f, d * 0.94f), wood);

            // Две мягкие подушки сиденья
            float seatY = legH + 0.14f + 0.09f;
            float cushionW = (w - 0.34f) * 0.49f;
            AddPart(parent, PrimitiveType.Cube, "SeatLeft", new Vector3(-cushionW * 0.51f, seatY, 0.04f), new Vector3(cushionW, 0.18f, d * 0.78f), fabric);
            AddPart(parent, PrimitiveType.Cube, "SeatRight", new Vector3(cushionW * 0.51f, seatY, 0.04f), new Vector3(cushionW, 0.18f, d * 0.78f), fabric);

            // Спинка
            float backH = h - (legH + 0.14f);
            AddPart(parent, PrimitiveType.Cube, "Backrest", new Vector3(0f, legH + 0.14f + backH * 0.5f, -d * 0.39f), new Vector3(w - 0.06f, backH, 0.18f), fabric);

            // Подлокотники
            float armH = 0.36f;
            AddPart(parent, PrimitiveType.Cube, "ArmLeft", new Vector3(-(w * 0.5f - 0.08f), legH + 0.14f + armH * 0.5f, 0.02f), new Vector3(0.16f, armH, d * 0.92f), fabric);
            AddPart(parent, PrimitiveType.Cube, "ArmRight", new Vector3(w * 0.5f - 0.08f, legH + 0.14f + armH * 0.5f, 0.02f), new Vector3(0.16f, armH, d * 0.92f), fabric);

            // Декоративные подушки
            AddPart(parent, PrimitiveType.Cube, "PillowL", new Vector3(-w * 0.32f, seatY + 0.20f, -d * 0.22f), new Vector3(0.32f, 0.28f, 0.11f), pillowMat, new Vector3(-12f, 18f, 5f));
            AddPart(parent, PrimitiveType.Cube, "PillowR", new Vector3(w * 0.32f, seatY + 0.20f, -d * 0.22f), new Vector3(0.32f, 0.28f, 0.11f), pillowMat, new Vector3(-12f, -18f, -5f));
        }

        private static void BuildCoffeeTable(Transform parent, FurnitureItemData data)
        {
            Material oak = MaterialHelper.CreateLitMaterial(data.primaryColor, 0.42f);
            Material metal = MaterialHelper.CreateLitMaterial(data.secondaryColor, 0.65f, 0.6f);
            Material bookCover = MaterialHelper.CreateLitMaterial(new Color(0.15f, 0.45f, 0.62f), 0.2f);
            Material ceramic = MaterialHelper.CreateLitMaterial(new Color(0.94f, 0.92f, 0.88f), 0.75f);

            float w = data.realDimensionsMeters.x;
            float h = data.realDimensionsMeters.y;
            float d = data.realDimensionsMeters.z;

            // Столешница
            AddPart(parent, PrimitiveType.Cube, "TableTop", new Vector3(0f, h - 0.025f, 0f), new Vector3(w, 0.05f, d), oak);

            // Нижняя полка
            AddPart(parent, PrimitiveType.Cube, "LowerShelf", new Vector3(0f, h * 0.36f, 0f), new Vector3(w * 0.84f, 0.025f, d * 0.76f), oak);

            // 4 металлические ножки
            float lx = w * 0.43f;
            float lz = d * 0.40f;
            float legH = h - 0.05f;
            AddPart(parent, PrimitiveType.Cylinder, "Leg1", new Vector3(-lx, legH * 0.5f, lz), new Vector3(0.04f, legH * 0.5f, 0.04f), metal);
            AddPart(parent, PrimitiveType.Cylinder, "Leg2", new Vector3(lx, legH * 0.5f, lz), new Vector3(0.04f, legH * 0.5f, 0.04f), metal);
            AddPart(parent, PrimitiveType.Cylinder, "Leg3", new Vector3(-lx, legH * 0.5f, -lz), new Vector3(0.04f, legH * 0.5f, 0.04f), metal);
            AddPart(parent, PrimitiveType.Cylinder, "Leg4", new Vector3(lx, legH * 0.5f, -lz), new Vector3(0.04f, legH * 0.5f, 0.04f), metal);

            // Декор на столе (книга и кружка для масштаба)
            AddPart(parent, PrimitiveType.Cube, "DecorBook", new Vector3(-w * 0.20f, h + 0.015f, 0.04f), new Vector3(0.24f, 0.03f, 0.17f), bookCover, new Vector3(0f, 14f, 0f));
            AddPart(parent, PrimitiveType.Cylinder, "DecorMug", new Vector3(w * 0.18f, h + 0.045f, -0.05f), new Vector3(0.08f, 0.045f, 0.08f), ceramic);
        }

        private static void BuildWardrobe(Transform parent, FurnitureItemData data)
        {
            Material bodyMat = MaterialHelper.CreateLitMaterial(data.primaryColor, 0.30f);
            Material doorMat = MaterialHelper.CreateLitMaterial(Color.Lerp(data.primaryColor, Color.white, 0.18f), 0.35f);
            Material handleMat = MaterialHelper.CreateLitMaterial(new Color(0.82f, 0.84f, 0.87f), 0.8f, 0.85f);

            float w = data.realDimensionsMeters.x;
            float h = data.realDimensionsMeters.y;
            float d = data.realDimensionsMeters.z;

            // Цоколь
            AddPart(parent, PrimitiveType.Cube, "Plinth", new Vector3(0f, 0.04f, 0f), new Vector3(w * 0.96f, 0.08f, d * 0.92f), bodyMat);

            // Основной корпус
            AddPart(parent, PrimitiveType.Cube, "Body", new Vector3(0f, 0.08f + (h - 0.12f) * 0.5f, -0.02f), new Vector3(w, h - 0.12f, d - 0.04f), bodyMat);

            // Карниз
            AddPart(parent, PrimitiveType.Cube, "Crown", new Vector3(0f, h - 0.02f, 0.01f), new Vector3(w + 0.04f, 0.04f, d + 0.03f), bodyMat);

            // Две створки дверей
            float doorW = w * 0.47f;
            float doorH = h - 0.16f;
            float doorY = 0.08f + doorH * 0.5f;
            float doorZ = d * 0.5f - 0.015f;
            AddPart(parent, PrimitiveType.Cube, "DoorLeft", new Vector3(-w * 0.245f, doorY, doorZ), new Vector3(doorW, doorH, 0.03f), doorMat);
            AddPart(parent, PrimitiveType.Cube, "DoorRight", new Vector3(w * 0.245f, doorY, doorZ), new Vector3(doorW, doorH, 0.03f), doorMat);

            // Ручки
            AddPart(parent, PrimitiveType.Capsule, "HandleLeft", new Vector3(-0.045f, h * 0.52f, doorZ + 0.03f), new Vector3(0.02f, 0.08f, 0.02f), handleMat);
            AddPart(parent, PrimitiveType.Capsule, "HandleRight", new Vector3(0.045f, h * 0.52f, doorZ + 0.03f), new Vector3(0.02f, 0.08f, 0.02f), handleMat);
        }

        private static void BuildFloorLamp(Transform parent, FurnitureItemData data, out Light lampLight, out Renderer shadeRenderer)
        {
            Material baseMat = MaterialHelper.CreateLitMaterial(data.secondaryColor, 0.7f, 0.75f);
            Material shadeMat = MaterialHelper.CreateLitMaterial(data.primaryColor, 0.15f, 0f, true, new Color(0.35f, 0.22f, 0.08f));

            float h = data.realDimensionsMeters.y;

            // Устойчивое основание
            AddPart(parent, PrimitiveType.Cylinder, "LampBase", new Vector3(0f, 0.02f, 0f), new Vector3(0.36f, 0.02f, 0.36f), baseMat);

            // Стойка
            float poleH = h - 0.32f;
            AddPart(parent, PrimitiveType.Cylinder, "LampPole", new Vector3(0f, 0.04f + poleH * 0.5f, 0f), new Vector3(0.035f, poleH * 0.5f, 0.035f), baseMat);

            // Абажур
            GameObject shade = AddPart(parent, PrimitiveType.Cylinder, "LampShade", new Vector3(0f, h - 0.17f, 0f), new Vector3(0.42f, 0.17f, 0.42f), shadeMat);
            shadeRenderer = shade.GetComponent<Renderer>();

            // Внутренний источник света (автоматически усиливается в тёмном помещении по Light Estimation!)
            GameObject lightGo = new GameObject("LampPointLight");
            lightGo.transform.SetParent(parent, false);
            lightGo.transform.localPosition = new Vector3(0f, h - 0.24f, 0f);
            lampLight = lightGo.AddComponent<Light>();
            lampLight.type = LightType.Point;
            lampLight.color = new Color(1.0f, 0.85f, 0.58f);
            lampLight.range = 3.2f;
            lampLight.intensity = 1.2f;
        }

        private static void BuildWallPainting(Transform parent, FurnitureItemData data)
        {
            Material frameMat = MaterialHelper.CreateLitMaterial(data.secondaryColor, 0.35f);
            Material canvasMat = MaterialHelper.CreateLitMaterial(new Color(0.97f, 0.97f, 0.95f), 0.1f);
            Material art1 = MaterialHelper.CreateLitMaterial(data.primaryColor, 0.2f);
            Material art2 = MaterialHelper.CreateLitMaterial(new Color(0.18f, 0.68f, 0.88f), 0.2f);
            Material sunMat = MaterialHelper.CreateLitMaterial(new Color(0.96f, 0.62f, 0.08f), 0.2f);

            float w = data.realDimensionsMeters.x;
            float h = data.realDimensionsMeters.y;
            float depth = Mathf.Max(0.04f, data.realDimensionsMeters.z);

            // Рамка (выступает от стены z = 0 в сторону +Z)
            AddPart(parent, PrimitiveType.Cube, "FrameBack", new Vector3(0f, 0f, depth * 0.4f), new Vector3(w, h, depth * 0.8f), frameMat);
            AddPart(parent, PrimitiveType.Cube, "Canvas", new Vector3(0f, 0f, depth * 0.82f), new Vector3(w - 0.10f, h - 0.10f, 0.01f), canvasMat);

            // Абстрактная объёмная композиция внутри рамки
            AddPart(parent, PrimitiveType.Cube, "ArtBlock1", new Vector3(-w * 0.16f, -h * 0.08f, depth * 0.90f), new Vector3(w * 0.36f, h * 0.44f, 0.012f), art1, new Vector3(0f, 0f, 12f));
            AddPart(parent, PrimitiveType.Cube, "ArtBlock2", new Vector3(w * 0.15f, -h * 0.14f, depth * 0.94f), new Vector3(w * 0.34f, h * 0.32f, 0.012f), art2, new Vector3(0f, 0f, -8f));
            AddPart(parent, PrimitiveType.Sphere, "ArtSun", new Vector3(w * 0.22f, h * 0.20f, depth * 0.95f), new Vector3(0.16f, 0.16f, 0.02f), sunMat);
        }

        private static GameObject CreateOutlineFrame(Transform parent, string name, Vector2 size, bool verticalWall, Color color, float thickness)
        {
            GameObject holder = new GameObject(name);
            holder.transform.SetParent(parent, false);
            Material mat = MaterialHelper.CreateTransparentMaterial(color);

            float halfX = size.x * 0.5f;
            float halfY = size.y * 0.5f;

            if (!verticalWall)
            {
                float y = 0.012f;
                AddBar(holder.transform, new Vector3(0f, y, halfY), new Vector3(size.x, 0.008f, thickness), mat);
                AddBar(holder.transform, new Vector3(0f, y, -halfY), new Vector3(size.x, 0.008f, thickness), mat);
                AddBar(holder.transform, new Vector3(halfX, y, 0f), new Vector3(thickness, 0.008f, size.y), mat);
                AddBar(holder.transform, new Vector3(-halfX, y, 0f), new Vector3(thickness, 0.008f, size.y), mat);
            }
            else
            {
                float z = 0.015f;
                AddBar(holder.transform, new Vector3(0f, halfY, z), new Vector3(size.x, thickness, 0.008f), mat);
                AddBar(holder.transform, new Vector3(0f, -halfY, z), new Vector3(size.x, thickness, 0.008f), mat);
                AddBar(holder.transform, new Vector3(halfX, 0f, z), new Vector3(thickness, size.y, 0.008f), mat);
                AddBar(holder.transform, new Vector3(-halfX, 0f, z), new Vector3(thickness, size.y, 0.008f), mat);
            }

            return holder;
        }

        private static void AddBar(Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bar.transform.SetParent(parent, false);
            bar.transform.localPosition = pos;
            bar.transform.localScale = scale;
            Collider c = bar.GetComponent<Collider>();
            if (c != null) Object.Destroy(c);
            Renderer r = bar.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private static TextMesh CreateWorldInfoTag(Transform parent, FurnitureItemData data)
        {
            GameObject tagGo = new GameObject("WorldInfoTag");
            tagGo.transform.SetParent(parent, false);
            float yOffset = data.placementType == SurfacePlacementType.Wall
                ? (data.realDimensionsMeters.y * 0.5f + 0.14f)
                : (data.realDimensionsMeters.y + 0.18f);
            tagGo.transform.localPosition = new Vector3(0f, yOffset, 0f);

            TextMesh tm = tagGo.AddComponent<TextMesh>();
            tm.text = data.displayName;
            tm.fontSize = 42;
            tm.characterSize = 0.022f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = Color.white;
            tagGo.SetActive(false);
            return tm;
        }
    }
}
