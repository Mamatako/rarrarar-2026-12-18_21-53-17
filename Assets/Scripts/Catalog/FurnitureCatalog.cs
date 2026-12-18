using System.Collections.Generic;
using UnityEngine;

namespace ARFurniture
{
    /// <summary>
    /// Контейнер каталога мебели, связывающий UI-каталог и библиотеку AR-маркеров.
    /// </summary>
    [CreateAssetMenu(fileName = "FurnitureCatalog", menuName = "AR Мебельщик/Каталог мебели")]
    public class FurnitureCatalog : ScriptableObject
    {
        public List<FurnitureItemData> items = new List<FurnitureItemData>();

        public FurnitureItemData GetByMarkerName(string markerName)
        {
            if (string.IsNullOrEmpty(markerName)) return null;
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] != null && string.Equals(items[i].markerName, markerName, System.StringComparison.OrdinalIgnoreCase))
                    return items[i];
            }
            return null;
        }

        public FurnitureItemData GetById(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] != null && items[i].id == id)
                    return items[i];
            }
            return null;
        }
    }
}
