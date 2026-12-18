#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.XR.ARSubsystems;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using Unity.XR.CoreUtils;

namespace ARFurniture.Editor
{
    /// <summary>
    /// Автоматический сборщик проекта «AR-Мебельщик».
    /// Запускается из верхнего меню Unity: AR Мебельщик -> 1. Собрать весь проект автоматически.
    /// Создаёт каталог мебели, библиотеку AR-маркеров, префаб плоскости, сцены MainMenu и ARFurnitureScene,
    /// подключает звуки, UI и настраивает Build Settings.
    /// </summary>
    public static class ARFurnitureProjectSetup
    {
        private const string DataFolder = "Assets/Data";
        private const string PrefabsFolder = "Assets/Prefabs";
        private const string MaterialsFolder = "Assets/Materials";
        private const string ScenesFolder = "Assets/Scenes";
        private const string MarkersFolder = "Assets/ARMarkers";
        private const string AudioFolder = "Assets/Audio";
        private const string TexturesFolder = "Assets/Textures";

        [MenuItem("AR Мебельщик/1. Собрать весь проект автоматически")]
        public static void BuildEntireProject()
        {
            EnsureFolder(DataFolder);
            EnsureFolder(PrefabsFolder);
            EnsureFolder(MaterialsFolder);
            EnsureFolder(ScenesFolder);

            ConfigureTextureImporters();

            FurnitureCatalog catalog = CreateCatalogAssets();
            XRReferenceImageLibrary markerLibrary = CreateMarkerLibrary();
            GameObject planePrefab = CreateARPlanePrefab();

            string mainMenuPath = BuildMainMenuScene();
            string arScenePath = BuildARScene(catalog, markerLibrary, planePrefab);

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(mainMenuPath, true),
                new EditorBuildSettingsScene(arScenePath, true)
            };

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            EditorSceneManager.OpenScene(mainMenuPath);
            EditorUtility.DisplayDialog(
                "AR-Мебельщик собран!",
                "Все ассеты, каталог мебели, библиотека AR-маркеров и обе сцены (MainMenu и ARFurnitureScene) успешно созданы и добавлены в Build Settings.\n\n" +
                "Можно сразу нажать Play для проверки в редакторе или выполнить пункт меню:\n" +
                "«AR Мебельщик -> 2. Настроить Android Build (ARCore)».",
                "Отлично"
            );
        }

        [MenuItem("AR Мебельщик/2. Настроить Android Build (ARCore)")]
        public static void ConfigureAndroidARCore()
        {
            PlayerSettings.companyName = "MIREA_KB9";
            PlayerSettings.productName = "AR-Мебельщик";
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.mirea.kb9.arfurniture");
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;

            // ARCore требует OpenGLES3 (Vulkan может вызывать чёрный экран камеры на ряде устройств)
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });

            EditorUtility.DisplayDialog(
                "Настройки Android применены",
                "Установлено:\n" +
                "• Package Name: com.mirea.kb9.arfurniture\n" +
                "• Minimum API Level: 24 (Android 7.0+)\n" +
                "• Scripting Backend: IL2CPP (ARM64)\n" +
                "• Graphics API: OpenGLES3\n\n" +
                "Важно: откройте Edit -> Project Settings -> XR Plug-in Management -> вкладка Android и поставьте галочку «Google ARCore» (а в Player -> Active Input Handling выберите «Both»).",
                "Понятно"
            );
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace("\\", "/");
            string name = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }

        private static void ConfigureTextureImporters()
        {
            string[] markerFiles = { "marker_sofa.png", "marker_table.png", "marker_wardrobe.png", "marker_lamp.png", "marker_painting.png" };
            foreach (string f in markerFiles)
            {
                string path = $"{MarkersFolder}/{f}";
                TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti != null)
                {
                    ti.textureType = TextureImporterType.Default;
                    ti.isReadable = true;
                    ti.mipmapEnabled = false;
                    ti.SaveAndReimport();
                }
            }

            string[] gridFiles = { "grid_floor.png", "grid_wall.png" };
            foreach (string f in gridFiles)
            {
                string path = $"{TexturesFolder}/{f}";
                TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti != null)
                {
                    ti.textureType = TextureImporterType.Default;
                    ti.alphaIsTransparency = true;
                    ti.wrapMode = TextureWrapMode.Repeat;
                    ti.SaveAndReimport();
                }
            }
        }

        private static FurnitureCatalog CreateCatalogAssets()
        {
            var items = new List<FurnitureItemData>
            {
                CreateItem("sofa_loft", "Диван «Лофт»", "marker_sofa",
                    "Трёхместный тканевый диван. Отлично демонстрирует Occlusion за реальным столом.",
                    "49 900 ₽", SurfacePlacementType.Floor, ProceduralModelType.Sofa,
                    new Vector3(1.85f, 0.82f, 0.86f), new Color(0.18f, 0.34f, 0.62f), new Color(0.15f, 0.14f, 0.14f)),

                CreateItem("table_scandi", "Столик «Сканди»", "marker_table",
                    "Журнальный столик из массива дуба с нижней полкой и металлическими ножками.",
                    "14 500 ₽", SurfacePlacementType.Floor, ProceduralModelType.CoffeeTable,
                    new Vector3(1.05f, 0.45f, 0.60f), new Color(0.58f, 0.36f, 0.18f), new Color(0.16f, 0.18f, 0.22f)),

                CreateItem("wardrobe_nord", "Шкаф-стеллаж", "marker_wardrobe",
                    "Двухстворчатый шкаф-стеллаж с фурнитурой для прихожей или спальни.",
                    "36 200 ₽", SurfacePlacementType.Floor, ProceduralModelType.Wardrobe,
                    new Vector3(1.15f, 1.95f, 0.54f), new Color(0.20f, 0.44f, 0.32f), new Color(0.15f, 0.20f, 0.18f)),

                CreateItem("lamp_nord", "Торшер «Норд»", "marker_lamp",
                    "Умный напольный торшер: автоматически усиливает свет при снижении освещённости в комнате.",
                    "9 800 ₽", SurfacePlacementType.Floor, ProceduralModelType.FloorLamp,
                    new Vector3(0.42f, 1.62f, 0.42f), new Color(0.84f, 0.52f, 0.20f), new Color(0.14f, 0.16f, 0.20f)),

                CreateItem("painting_modern", "Картина «Модерн»", "marker_painting",
                    "Настенная картина в раме. Размещается строго на вертикальных поверхностях (стенах).",
                    "7 400 ₽", SurfacePlacementType.Wall, ProceduralModelType.WallPainting,
                    new Vector3(1.05f, 0.72f, 0.05f), new Color(0.48f, 0.22f, 0.68f), new Color(0.12f, 0.14f, 0.18f)),
            };

            string catPath = $"{DataFolder}/FurnitureCatalog.asset";
            FurnitureCatalog catalog = AssetDatabase.LoadAssetAtPath<FurnitureCatalog>(catPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<FurnitureCatalog>();
                AssetDatabase.CreateAsset(catalog, catPath);
            }
            catalog.items = items;
            EditorUtility.SetDirty(catalog);
            return catalog;
        }

        private static FurnitureItemData CreateItem(
            string id, string displayName, string markerName, string description, string price,
            SurfacePlacementType surface, ProceduralModelType modelType,
            Vector3 dims, Color primary, Color secondary)
        {
            string path = $"{DataFolder}/Item_{id}.asset";
            FurnitureItemData item = AssetDatabase.LoadAssetAtPath<FurnitureItemData>(path);
            if (item == null)
            {
                item = ScriptableObject.CreateInstance<FurnitureItemData>();
                AssetDatabase.CreateAsset(item, path);
            }
            item.id = id;
            item.displayName = displayName;
            item.markerName = markerName;
            item.description = description;
            item.priceLabel = price;
            item.placementType = surface;
            item.proceduralType = modelType;
            item.realDimensionsMeters = dims;
            item.primaryColor = primary;
            item.secondaryColor = secondary;
            EditorUtility.SetDirty(item);
            return item;
        }

        private static XRReferenceImageLibrary CreateMarkerLibrary()
        {
            string libPath = $"{MarkersFolder}/FurnitureMarkerLibrary.asset";
            if (File.Exists(libPath))
                AssetDatabase.DeleteAsset(libPath);

            XRReferenceImageLibrary lib = ScriptableObject.CreateInstance<XRReferenceImageLibrary>();
            AssetDatabase.CreateAsset(lib, libPath);

            string[] markerNames = { "marker_sofa", "marker_table", "marker_wardrobe", "marker_lamp", "marker_painting" };
            for (int i = 0; i < markerNames.Length; i++)
            {
                Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{MarkersFolder}/{markerNames[i]}.png");
                if (tex == null) continue;
                int idx = lib.count;
                lib.Add();
                lib.SetName(idx, markerNames[i]);
                lib.SetTexture(idx, tex, false);
                lib.SetSpecifySize(idx, true);
                lib.SetSize(idx, new Vector2(0.10f, 0.10f)); // 10 x 10 см
            }

            EditorUtility.SetDirty(lib);
            return lib;
        }

        private static GameObject CreateARPlanePrefab()
        {
            Texture2D floorTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexturesFolder}/grid_floor.png");
            Texture2D wallTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexturesFolder}/grid_wall.png");

            Material floorMat = MaterialHelper.CreateTransparentMaterial(new Color(1f, 1f, 1f, 0.65f), floorTex, new Vector2(2f, 2f));
            Material wallMat = MaterialHelper.CreateTransparentMaterial(new Color(1f, 1f, 1f, 0.65f), wallTex, new Vector2(2f, 2f));

            string floorMatPath = $"{MaterialsFolder}/ARPlaneFloorGrid.mat";
            string wallMatPath = $"{MaterialsFolder}/ARPlaneWallGrid.mat";
            AssetDatabase.DeleteAsset(floorMatPath);
            AssetDatabase.DeleteAsset(wallMatPath);
            AssetDatabase.CreateAsset(floorMat, floorMatPath);
            AssetDatabase.CreateAsset(wallMat, wallMatPath);

            GameObject temp = new GameObject("ARPlanePrefab");
            temp.AddComponent<ARPlane>();
            temp.AddComponent<ARPlaneMeshVisualizer>();
            temp.AddComponent<MeshFilter>();
            MeshRenderer mr = temp.AddComponent<MeshRenderer>();
            mr.sharedMaterial = floorMat;
            temp.AddComponent<MeshCollider>();

            LineRenderer lr = temp.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.startWidth = 0.008f;
            lr.endWidth = 0.008f;
            lr.sharedMaterial = floorMat;

            ARPlaneVisualizer vis = temp.AddComponent<ARPlaneVisualizer>();
            SerializedObject so = new SerializedObject(vis);
            so.FindProperty("floorGridMaterial").objectReferenceValue = floorMat;
            so.FindProperty("wallGridMaterial").objectReferenceValue = wallMat;
            so.ApplyModifiedPropertiesWithoutUndo();

            string prefabPath = $"{PrefabsFolder}/ARPlanePrefab.prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(temp, prefabPath);
            UnityEngine.Object.DestroyImmediate(temp);
            return prefab;
        }

        private static string BuildMainMenuScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject camGo = new GameObject("Main Camera");
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.06f, 0.09f, 0.16f, 1f);
            camGo.tag = "MainCamera";
            camGo.AddComponent<AudioListener>();

            CreateAudioManagerInScene();
            CreateEventSystemInScene();

            Canvas canvas = CreateMobileCanvas("MainMenuCanvas");
            Font uiFont = GetDefaultFont();

            // Фоновая панель
            GameObject bg = CreatePanel(canvas.transform, "Background", new Color(0.06f, 0.09f, 0.16f, 1f));
            StretchFull(bg.GetComponent<RectTransform>());

            // Центральная карточка меню
            GameObject card = CreatePanel(bg.transform, "MenuCard", new Color(0.11f, 0.15f, 0.24f, 0.96f));
            RectTransform cardRt = card.GetComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.08f, 0.16f);
            cardRt.anchorMax = new Vector2(0.92f, 0.84f);
            cardRt.offsetMin = Vector2.zero;
            cardRt.offsetMax = Vector2.zero;

            VerticalLayoutGroup vlg = card.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(48, 48, 64, 64);
            vlg.spacing = 28;
            vlg.childAlignment = TextAnchor.MiddleCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;

            CreateText(card.transform, "Badge", "AR FOUNDATION • MOBILE", uiFont, 24, new Color(0.22f, 0.74f, 0.97f), 40);
            CreateText(card.transform, "Title", "<b>AR-МЕБЕЛЬЩИК</b>", uiFont, 64, Color.white, 86);
            CreateText(card.transform, "Subtitle",
                "Примерка 3D-мебели в реальном интерьере:\nмаркеры каталога • пол и стены • анкоры • occlusion",
                uiFont, 26, new Color(0.76f, 0.82f, 0.90f), 96);

            Button startBtn = CreateStyledButton(card.transform, "StartButton", "НАЧАТЬ AR-СЕССИЮ", uiFont, 34, new Color(0.06f, 0.56f, 0.82f), 110);
            Button helpBtn = CreateStyledButton(card.transform, "HelpButton", "ИНСТРУКЦИЯ И УПРАВЛЕНИЕ", uiFont, 30, new Color(0.19f, 0.25f, 0.36f), 95);
            Button quitBtn = CreateStyledButton(card.transform, "QuitButton", "ВЫХОД", uiFont, 30, new Color(0.62f, 0.18f, 0.22f), 95);

            // Модальное окно инструкции
            GameObject helpModal = CreatePanel(bg.transform, "HelpModal", new Color(0.04f, 0.06f, 0.12f, 0.96f));
            StretchFull(helpModal.GetComponent<RectTransform>());
            GameObject helpBox = CreatePanel(helpModal.transform, "HelpBox", new Color(0.12f, 0.16f, 0.26f, 1f));
            RectTransform hrt = helpBox.GetComponent<RectTransform>();
            hrt.anchorMin = new Vector2(0.06f, 0.12f);
            hrt.anchorMax = new Vector2(0.94f, 0.88f);
            hrt.offsetMin = Vector2.zero;
            hrt.offsetMax = Vector2.zero;

            VerticalLayoutGroup hvlg = helpBox.AddComponent<VerticalLayoutGroup>();
            hvlg.padding = new RectOffset(40, 40, 48, 40);
            hvlg.spacing = 22;
            hvlg.childControlWidth = true;
            hvlg.childControlHeight = false;

            CreateText(helpBox.transform, "HelpHeader", "<b>КАК ПОЛЬЗОВАТЬСЯ ПРИЛОЖЕНИЕМ</b>", uiFont, 36, new Color(0.22f, 0.74f, 0.97f), 58);
            Text helpBody = CreateText(helpBox.transform, "HelpBody",
                "1. Наведите камеру на маркер из каталога мебели — над ним появится вращающаяся 3D-модель (или выберите предмет внизу).\n\n" +
                "2. Просканируйте пол (синяя сетка) или стену (оранжевая сетка) и коснитесь экрана для размещения.\n\n" +
                "3. Жесты управления:\n" +
                "   • 1 палец — выбор и перетаскивание по поверхности\n" +
                "   • 2 пальца (щипок) — масштабирование\n" +
                "   • 2 пальца (поворот) — вращение мебели\n\n" +
                "4. Каждый объект закрепляется в пространстве анкором (ARAnchor), перекрывается реальной мебелью (Occlusion) и реагирует на свет и наклон устройства.",
                uiFont, 25, new Color(0.88f, 0.91f, 0.95f), 640);
            helpBody.alignment = TextAnchor.UpperLeft;

            Button closeHelpBtn = CreateStyledButton(helpBox.transform, "CloseHelpButton", "ПОНЯТНО", uiFont, 32, new Color(0.06f, 0.56f, 0.82f), 96);
            helpModal.SetActive(false);

            MainMenuController ctrl = canvas.gameObject.AddComponent<MainMenuController>();
            SerializedObject so = new SerializedObject(ctrl);
            so.FindProperty("startButton").objectReferenceValue = startBtn;
            so.FindProperty("helpButton").objectReferenceValue = helpBtn;
            so.FindProperty("quitButton").objectReferenceValue = quitBtn;
            so.FindProperty("closeHelpButton").objectReferenceValue = closeHelpBtn;
            so.FindProperty("helpModalPanel").objectReferenceValue = helpModal;
            so.ApplyModifiedPropertiesWithoutUndo();

            string scenePath = $"{ScenesFolder}/MainMenu.unity";
            EditorSceneManager.SaveScene(scene, scenePath);
            return scenePath;
        }

        private static string BuildARScene(FurnitureCatalog catalog, XRReferenceImageLibrary markerLibrary, GameObject planePrefab)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Directional Light (управляется через Light Estimation)
            GameObject lightGo = new GameObject("Directional Light");
            Light dirLight = lightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.intensity = 1.15f;
            dirLight.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            // 2. ARSession
            GameObject arSessionGo = new GameObject("AR Session");
            ARSession arSession = arSessionGo.AddComponent<ARSession>();
            arSessionGo.AddComponent<ARInputManager>();

            // 3. XR Origin + Main Camera + AR Managers
            GameObject xrOriginGo = new GameObject("XR Origin");
            XROrigin xrOrigin = xrOriginGo.AddComponent<XROrigin>();

            GameObject camOffsetGo = new GameObject("Camera Offset");
            camOffsetGo.transform.SetParent(xrOriginGo.transform, false);

            GameObject arCamGo = new GameObject("Main Camera");
            arCamGo.tag = "MainCamera";
            arCamGo.transform.SetParent(camOffsetGo.transform, false);
            arCamGo.transform.localPosition = new Vector3(0f, 1.45f, -2.6f);
            arCamGo.transform.localRotation = Quaternion.Euler(18f, 0f, 0f);

            Camera arCam = arCamGo.AddComponent<Camera>();
            arCam.nearClipPlane = 0.08f;
            arCam.farClipPlane = 40f;
            arCam.clearFlags = CameraClearFlags.SolidColor;
            arCam.backgroundColor = new Color(0.10f, 0.13f, 0.19f, 1f);
            arCamGo.AddComponent<AudioListener>();

            ARCameraManager arCamMgr = arCamGo.AddComponent<ARCameraManager>();
            arCamGo.AddComponent<ARCameraBackground>();
            AROcclusionManager occlusionMgr = arCamGo.AddComponent<AROcclusionManager>();
            TryAddTrackedPoseDriver(arCamGo);

            xrOrigin.CameraFloorOffsetObject = camOffsetGo;
            xrOrigin.Camera = arCam;

            ARPlaneManager planeMgr = xrOriginGo.AddComponent<ARPlaneManager>();
            planeMgr.planePrefab = planePrefab;
            planeMgr.requestedDetectionMode = PlaneDetectionMode.Horizontal | PlaneDetectionMode.Vertical;

            ARRaycastManager raycastMgr = xrOriginGo.AddComponent<ARRaycastManager>();
            xrOriginGo.AddComponent<ARAnchorManager>();

            ARTrackedImageManager trackedImgMgr = xrOriginGo.AddComponent<ARTrackedImageManager>();
            trackedImgMgr.referenceLibrary = markerLibrary;
            trackedImgMgr.requestedMaxNumberOfMovingImages = 3;

            // 4. AudioManager & EventSystem
            CreateAudioManagerInScene();
            CreateEventSystemInScene();

            // 5. Тестовая комната только для Unity Editor (автоудаляется на телефоне)
            CreateEditorTestRoom();

            // 6. Контейнер контроллеров приложения
            GameObject appGo = new GameObject("ARFurnitureSystems");
            ARSessionBootstrap bootstrap = appGo.AddComponent<ARSessionBootstrap>();
            AROcclusionController occlusionCtrl = appGo.AddComponent<AROcclusionController>();
            ARLightAndDeviceReaction lightReaction = appGo.AddComponent<ARLightAndDeviceReaction>();
            ARFurniturePlacer placer = appGo.AddComponent<ARFurniturePlacer>();
            ARObjectManipulator manipulator = appGo.AddComponent<ARObjectManipulator>();
            ARImageCatalogTracker markerTracker = appGo.AddComponent<ARImageCatalogTracker>();

            // 7. HUD Canvas
            Canvas hudCanvas = CreateMobileCanvas("ARHUDCanvas");
            ARHUDController hud = BuildARHUD(hudCanvas, catalog, placer, manipulator, occlusionCtrl, lightReaction, bootstrap, planeMgr);

            // 8. Связывание ссылок через SerializedObject
            WireProperty(bootstrap, "arSession", arSession);
            WireProperty(bootstrap, "planeManager", planeMgr);

            WireProperty(occlusionCtrl, "occlusionManager", occlusionMgr);

            WireProperty(lightReaction, "arCameraManager", arCamMgr);
            WireProperty(lightReaction, "sceneDirectionalLight", dirLight);
            WireProperty(lightReaction, "arCamera", arCam);

            WireProperty(placer, "raycastManager", raycastMgr);
            WireProperty(placer, "planeManager", planeMgr);
            WireProperty(placer, "arCamera", arCam);
            WireProperty(placer, "catalog", catalog);
            WireProperty(placer, "hud", hud);

            WireProperty(manipulator, "arCamera", arCam);
            WireProperty(manipulator, "placer", placer);
            WireProperty(manipulator, "hud", hud);

            WireProperty(markerTracker, "trackedImageManager", trackedImgMgr);
            WireProperty(markerTracker, "catalog", catalog);
            WireProperty(markerTracker, "placer", placer);
            WireProperty(markerTracker, "hud", hud);

            string scenePath = $"{ScenesFolder}/ARFurnitureScene.unity";
            EditorSceneManager.SaveScene(scene, scenePath);
            return scenePath;
        }

        private static ARHUDController BuildARHUD(
            Canvas canvas,
            FurnitureCatalog catalog,
            ARFurniturePlacer placer,
            ARObjectManipulator manipulator,
            AROcclusionController occlusionCtrl,
            ARLightAndDeviceReaction lightReaction,
            ARSessionBootstrap bootstrap,
            ARPlaneManager planeMgr)
        {
            Font uiFont = GetDefaultFont();

            // --- ВЕРХНЯЯ ПАНЕЛЬ СТАТУСА И ИНСТРУМЕНТОВ ---
            GameObject topBar = CreatePanel(canvas.transform, "TopPanel", new Color(0.06f, 0.09f, 0.16f, 0.84f));
            RectTransform topRt = topBar.GetComponent<RectTransform>();
            topRt.anchorMin = new Vector2(0f, 1f);
            topRt.anchorMax = new Vector2(1f, 1f);
            topRt.pivot = new Vector2(0.5f, 1f);
            topRt.sizeDelta = new Vector2(0f, 235f);
            topRt.anchoredPosition = Vector2.zero;

            VerticalLayoutGroup topVlg = topBar.AddComponent<VerticalLayoutGroup>();
            topVlg.padding = new RectOffset(24, 24, 42, 16);
            topVlg.spacing = 10;
            topVlg.childControlWidth = true;
            topVlg.childControlHeight = false;

            Text statusTxt = CreateText(topBar.transform, "StatusText", "Сканирование поверхностей...", uiFont, 24, Color.white, 34);
            Text telemetryTxt = CreateText(topBar.transform, "TelemetryText", "Свет: 80% | Наклон: 0°", uiFont, 20, new Color(0.58f, 0.78f, 0.96f), 28);

            // Ряд кнопок верхней панели
            GameObject toolbarRow = new GameObject("ToolbarRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            toolbarRow.transform.SetParent(topBar.transform, false);
            toolbarRow.GetComponent<LayoutElement>().preferredHeight = 76f;
            HorizontalLayoutGroup hlg = toolbarRow.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;

            Button menuBtn = CreateStyledButton(toolbarRow.transform, "MenuBtn", "Меню", uiFont, 22, new Color(0.20f, 0.25f, 0.34f), 72);
            Button planesBtn = CreateStyledButton(toolbarRow.transform, "PlanesBtn", "Сетка: ВКЛ", uiFont, 20, new Color(0.11f, 0.44f, 0.62f), 72);
            Button occBtn = CreateStyledButton(toolbarRow.transform, "OcclusionBtn", "Occlusion: ВКЛ", uiFont, 19, new Color(0.14f, 0.50f, 0.38f), 72);
            Button sfxBtn = CreateStyledButton(toolbarRow.transform, "SfxBtn", "Звук: ВКЛ", uiFont, 20, new Color(0.24f, 0.28f, 0.38f), 72);
            Button musicBtn = CreateStyledButton(toolbarRow.transform, "MusicBtn", "Музыка: ВКЛ", uiFont, 19, new Color(0.24f, 0.28f, 0.38f), 72);
            Button clearBtn = CreateStyledButton(toolbarRow.transform, "ClearBtn", "Очистить", uiFont, 20, new Color(0.58f, 0.18f, 0.22f), 72);

            // --- ВСПЛЫВАЮЩЕЕ УВЕДОМЛЕНИЕ (TOAST) ---
            GameObject toastPanel = CreatePanel(canvas.transform, "ToastPanel", new Color(0.06f, 0.45f, 0.68f, 0.95f));
            RectTransform toastRt = toastPanel.GetComponent<RectTransform>();
            toastRt.anchorMin = new Vector2(0.05f, 1f);
            toastRt.anchorMax = new Vector2(0.95f, 1f);
            toastRt.pivot = new Vector2(0.5f, 1f);
            toastRt.sizeDelta = new Vector2(0f, 84f);
            toastRt.anchoredPosition = new Vector2(0f, -252f);
            Text toastTxt = CreateText(toastPanel.transform, "ToastText", "", uiFont, 23, Color.white, 76);
            StretchFull(toastTxt.GetComponent<RectTransform>(), 18f);

            // --- ПАНЕЛЬ ВЫБРАННОГО ОБЪЕКТА (НАД КАТАЛОГОМ) ---
            GameObject selPanel = CreatePanel(canvas.transform, "SelectedObjectPanel", new Color(0.08f, 0.11f, 0.19f, 0.92f));
            RectTransform selRt = selPanel.GetComponent<RectTransform>();
            selRt.anchorMin = new Vector2(0.03f, 0f);
            selRt.anchorMax = new Vector2(0.97f, 0f);
            selRt.pivot = new Vector2(0.5f, 0f);
            selRt.sizeDelta = new Vector2(0f, 225f);
            selRt.anchoredPosition = new Vector2(0f, 190f);

            VerticalLayoutGroup selVlg = selPanel.AddComponent<VerticalLayoutGroup>();
            selVlg.padding = new RectOffset(20, 20, 14, 16);
            selVlg.spacing = 10;
            selVlg.childControlWidth = true;
            selVlg.childControlHeight = false;

            Text selTitle = CreateText(selPanel.transform, "SelectedTitle", "Диван «Лофт»", uiFont, 26, Color.white, 34);
            Text selDetails = CreateText(selPanel.transform, "SelectedDetails", "Габариты • Анкор", uiFont, 20, new Color(0.70f, 0.80f, 0.90f), 30);

            GameObject selRow = new GameObject("ActionRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            selRow.transform.SetParent(selPanel.transform, false);
            selRow.GetComponent<LayoutElement>().preferredHeight = 96f;
            HorizontalLayoutGroup selHlg = selRow.GetComponent<HorizontalLayoutGroup>();
            selHlg.spacing = 10;
            selHlg.childControlWidth = true;
            selHlg.childControlHeight = true;
            selHlg.childForceExpandWidth = true;

            Button rotLBtn = CreateStyledButton(selRow.transform, "RotLeftBtn", "↺ -45°", uiFont, 22, new Color(0.20f, 0.27f, 0.38f), 88);
            Button rotRBtn = CreateStyledButton(selRow.transform, "RotRightBtn", "↻ +45°", uiFont, 22, new Color(0.20f, 0.27f, 0.38f), 88);
            Button scaleBtn = CreateStyledButton(selRow.transform, "ResetScaleBtn", "Масштаб\n1:1", uiFont, 20, new Color(0.20f, 0.27f, 0.38f), 88);
            Button anchorBtn = CreateStyledButton(selRow.transform, "ReanchorBtn", "Закрепить\nАнкор", uiFont, 20, new Color(0.11f, 0.45f, 0.68f), 88);
            Button physBtn = CreateStyledButton(selRow.transform, "PhysicsBtn", "Тест\nфизики", uiFont, 20, new Color(0.68f, 0.42f, 0.10f), 88);
            Button delBtn = CreateStyledButton(selRow.transform, "DeleteBtn", "Удалить", uiFont, 22, new Color(0.72f, 0.18f, 0.22f), 88);

            // --- НИЖНЯЯ ЛЕНТА КАТАЛОГА МЕБЕЛИ ---
            GameObject bottomBar = CreatePanel(canvas.transform, "CatalogPanel", new Color(0.06f, 0.09f, 0.16f, 0.92f));
            RectTransform botRt = bottomBar.GetComponent<RectTransform>();
            botRt.anchorMin = new Vector2(0f, 0f);
            botRt.anchorMax = new Vector2(1f, 0f);
            botRt.pivot = new Vector2(0.5f, 0f);
            botRt.sizeDelta = new Vector2(0f, 175f);
            botRt.anchoredPosition = Vector2.zero;

            HorizontalLayoutGroup catHlg = bottomBar.AddComponent<HorizontalLayoutGroup>();
            catHlg.padding = new RectOffset(16, 16, 20, 28);
            catHlg.spacing = 12;
            catHlg.childControlWidth = true;
            catHlg.childControlHeight = true;
            catHlg.childForceExpandWidth = true;

            ARHUDController hud = canvas.gameObject.AddComponent<ARHUDController>();
            SerializedObject so = new SerializedObject(hud);
            so.FindProperty("catalog").objectReferenceValue = catalog;
            so.FindProperty("placer").objectReferenceValue = placer;
            so.FindProperty("manipulator").objectReferenceValue = manipulator;
            so.FindProperty("occlusionController").objectReferenceValue = occlusionCtrl;
            so.FindProperty("lightReaction").objectReferenceValue = lightReaction;
            so.FindProperty("sessionBootstrap").objectReferenceValue = bootstrap;
            so.FindProperty("planeManager").objectReferenceValue = planeMgr;

            so.FindProperty("statusText").objectReferenceValue = statusTxt;
            so.FindProperty("telemetryText").objectReferenceValue = telemetryTxt;
            so.FindProperty("menuButton").objectReferenceValue = menuBtn;
            so.FindProperty("togglePlanesButton").objectReferenceValue = planesBtn;
            so.FindProperty("togglePlanesLabel").objectReferenceValue = planesBtn.GetComponentInChildren<Text>();
            so.FindProperty("toggleOcclusionButton").objectReferenceValue = occBtn;
            so.FindProperty("toggleOcclusionLabel").objectReferenceValue = occBtn.GetComponentInChildren<Text>();
            so.FindProperty("toggleSfxButton").objectReferenceValue = sfxBtn;
            so.FindProperty("toggleSfxLabel").objectReferenceValue = sfxBtn.GetComponentInChildren<Text>();
            so.FindProperty("toggleMusicButton").objectReferenceValue = musicBtn;
            so.FindProperty("toggleMusicLabel").objectReferenceValue = musicBtn.GetComponentInChildren<Text>();
            so.FindProperty("clearAllButton").objectReferenceValue = clearBtn;

            so.FindProperty("catalogButtonContainer").objectReferenceValue = bottomBar.transform;

            so.FindProperty("selectedPanel").objectReferenceValue = selPanel;
            so.FindProperty("selectedTitleText").objectReferenceValue = selTitle;
            so.FindProperty("selectedDetailsText").objectReferenceValue = selDetails;
            so.FindProperty("rotateLeftButton").objectReferenceValue = rotLBtn;
            so.FindProperty("rotateRightButton").objectReferenceValue = rotRBtn;
            so.FindProperty("resetScaleButton").objectReferenceValue = scaleBtn;
            so.FindProperty("reanchorButton").objectReferenceValue = anchorBtn;
            so.FindProperty("physicsTestButton").objectReferenceValue = physBtn;
            so.FindProperty("deleteButton").objectReferenceValue = delBtn;

            so.FindProperty("toastPanel").objectReferenceValue = toastPanel;
            so.FindProperty("toastText").objectReferenceValue = toastTxt;
            so.ApplyModifiedPropertiesWithoutUndo();

            return hud;
        }

        private static void CreateAudioManagerInScene()
        {
            GameObject go = new GameObject("ARAudioManager");
            ARAudioManager mgr = go.AddComponent<ARAudioManager>();

            SerializedObject so = new SerializedObject(mgr);
            so.FindProperty("placeClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioFolder}/sfx_place.wav");
            so.FindProperty("markerDetectedClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioFolder}/sfx_marker_detected.wav");
            so.FindProperty("selectClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioFolder}/sfx_select.wav");
            so.FindProperty("transformClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioFolder}/sfx_transform.wav");
            so.FindProperty("deleteClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioFolder}/sfx_delete.wav");
            so.FindProperty("errorClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioFolder}/sfx_error.wav");
            so.FindProperty("uiClickClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioFolder}/sfx_ui_click.wav");
            so.FindProperty("ambientMusicClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioFolder}/bgm_ambient_loop.wav");
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CreateEventSystemInScene()
        {
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }

        private static void CreateEditorTestRoom()
        {
            GameObject room = new GameObject("EditorTestRoom (Автоудаляется на телефоне)");
            room.AddComponent<EditorTestRoom>();

            Material floorMat = MaterialHelper.CreateLitMaterial(new Color(0.78f, 0.75f, 0.70f), 0.25f);
            Material wallMat = MaterialHelper.CreateLitMaterial(new Color(0.88f, 0.89f, 0.92f), 0.15f);

            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "EditorFloor";
            floor.transform.SetParent(room.transform, false);
            floor.transform.position = new Vector3(0f, -0.05f, 0f);
            floor.transform.localScale = new Vector3(8f, 0.1f, 8f);
            floor.GetComponent<Renderer>().sharedMaterial = floorMat;

            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "EditorBackWall";
            wall.transform.SetParent(room.transform, false);
            wall.transform.position = new Vector3(0f, 1.5f, 2.4f);
            wall.transform.localScale = new Vector3(8f, 3.0f, 0.1f);
            wall.GetComponent<Renderer>().sharedMaterial = wallMat;
        }

        private static void TryAddTrackedPoseDriver(GameObject camGo)
        {
            Type t = Type.GetType("UnityEngine.InputSystem.XR.TrackedPoseDriver, Unity.InputSystem");
            if (t == null)
                t = Type.GetType("UnityEngine.SpatialTracking.TrackedPoseDriver, UnityEngine.SpatialTracking");
            if (t != null)
                camGo.AddComponent(t);
        }

        private static Canvas CreateMobileCanvas(string name)
        {
            GameObject go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas c = go.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler cs = go.GetComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1080f, 1920f);
            cs.matchWidthOrHeight = 0.5f;
            return c;
        }

        private static GameObject CreatePanel(Transform parent, string name, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = color;
            return go;
        }

        private static Text CreateText(Transform parent, string name, string content, Font font, int fontSize, Color color, float preferredHeight)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            go.GetComponent<LayoutElement>().preferredHeight = preferredHeight;
            Text txt = go.GetComponent<Text>();
            txt.font = font;
            txt.fontSize = fontSize;
            txt.color = color;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.text = content;
            txt.supportRichText = true;
            return txt;
        }

        private static Button CreateStyledButton(Transform parent, string name, string label, Font font, int fontSize, Color bgColor, float height)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement), typeof(UIButtonAnimator));
            go.transform.SetParent(parent, false);
            go.GetComponent<LayoutElement>().preferredHeight = height;
            go.GetComponent<Image>().color = bgColor;

            GameObject txtGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
            txtGo.transform.SetParent(go.transform, false);
            StretchFull(txtGo.GetComponent<RectTransform>(), 6f);
            Text txt = txtGo.GetComponent<Text>();
            txt.font = font;
            txt.fontSize = fontSize;
            txt.color = Color.white;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.text = label;
            txt.supportRichText = true;

            return go.GetComponent<Button>();
        }

        private static void StretchFull(RectTransform rt, float padding = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padding, padding);
            rt.offsetMax = new Vector2(-padding, -padding);
        }

        private static void WireProperty(UnityEngine.Object target, string propName, UnityEngine.Object value)
        {
            if (target == null) return;
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null)
            {
                prop.objectReferenceValue = value;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static Font GetDefaultFont()
        {
            Font f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (f == null) f = Resources.GetBuiltinResource<Font>("Arial.ttf");
            return f;
        }
    }
}
#endif
