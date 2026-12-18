using UnityEngine;

namespace ARFurniture
{
    public enum SurfacePlacementType
    {
        Floor,
        Wall,
        Both
    }

    public enum ProceduralModelType
    {
        Sofa,
        CoffeeTable,
        Wardrobe,
        FloorLamp,
        WallPainting
    }

    /// <summary>
    /// Описание одного предмета мебели в каталоге (ScriptableObject).
    /// Поддерживает как встроенную процедурную 3D-модель, так и замену на любой внешний FBX/GLB префаб.
    /// </summary>
    [CreateAssetMenu(fileName = "FurnitureItem", menuName = "AR Мебельщик/Предмет мебели")]
    public class FurnitureItemData : ScriptableObject
    {
        [Header("Идентификация и каталог")]
        public string id = "sofa_loft";
        public string displayName = "Диван «Лофт»";
        public string markerName = "marker_sofa";
        [TextArea(2, 4)]
        public string description = "Трёхместный мягкий диван с подлокотниками. Поддерживает Occlusion за реальной мебелью.";
        public string priceLabel = "49 900 ₽";

        [Header("Правила размещения и габариты (в метрах)")]
        public SurfacePlacementType placementType = SurfacePlacementType.Floor;
        public ProceduralModelType proceduralType = ProceduralModelType.Sofa;
        public Vector3 realDimensionsMeters = new Vector3(1.80f, 0.82f, 0.85f);
        public float minScale = 0.45f;
        public float maxScale = 1.85f;

        [Header("Внешний вид")]
        public Color primaryColor = new Color(0.18f, 0.32f, 0.56f);
        public Color secondaryColor = new Color(0.14f, 0.16f, 0.20f);

        [Header("Пользовательский 3D-префаб (опционально)")]
        [Tooltip("Если указать свой префаб (FBX/GLB), приложение использует его вместо встроенной 3D-модели.")]
        public GameObject customPrefab;

        public string GetSurfaceHint()
        {
            switch (placementType)
            {
                case SurfacePlacementType.Floor: return "Пол (горизонтальная)";
                case SurfacePlacementType.Wall: return "Стена (вертикальная)";
                default: return "Пол или стена";
            }
        }
    }
}
