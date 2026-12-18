using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace ARFurniture
{
    /// <summary>
    /// Отслеживает маркеры из печатного каталога мебели через ARTrackedImageManager.
    /// При обнаружении маркера отображает вращающуюся 3D-миниатюру прямо над страницей каталога
    /// и автоматически выбирает этот предмет для полноразмерного размещения на полу или стене.
    /// Использует кросс-версионный обход trackables (работает одинаково в AR Foundation 5.x и 6.x).
    /// </summary>
    public class ARImageCatalogTracker : MonoBehaviour
    {
        [SerializeField] private ARTrackedImageManager trackedImageManager;
        [SerializeField] private FurnitureCatalog catalog;
        [SerializeField] private ARFurniturePlacer placer;
        [SerializeField] private ARHUDController hud;
        [SerializeField] private float miniPreviewScale = 0.08f;
        [SerializeField] private float rotateSpeedDeg = 42f;

        private readonly Dictionary<TrackableId, GameObject> _spawnedMiniatures = new Dictionary<TrackableId, GameObject>();
        private readonly HashSet<TrackableId> _announcedMarkers = new HashSet<TrackableId>();

        private void Awake()
        {
            if (trackedImageManager == null) trackedImageManager = FindObjectOfType<ARTrackedImageManager>();
            if (placer == null) placer = FindObjectOfType<ARFurniturePlacer>();
            if (hud == null) hud = FindObjectOfType<ARHUDController>();
        }

        private void Update()
        {
            if (trackedImageManager == null || catalog == null) return;

            foreach (ARTrackedImage trackedImage in trackedImageManager.trackables)
            {
                TrackableId tid = trackedImage.trackableId;
                bool isActivelyTracked = trackedImage.trackingState == TrackingState.Tracking;

                if (isActivelyTracked)
                {
                    if (!_spawnedMiniatures.TryGetValue(tid, out GameObject mini) || mini == null)
                    {
                        string imgName = trackedImage.referenceImage.name;
                        FurnitureItemData item = catalog.GetByMarkerName(imgName);
                        if (item != null)
                        {
                            mini = CreateCatalogMiniature(item, trackedImage.transform);
                            _spawnedMiniatures[tid] = mini;

                            if (!_announcedMarkers.Contains(tid))
                            {
                                _announcedMarkers.Add(tid);
                                if (ARAudioManager.Instance != null)
                                    ARAudioManager.Instance.PlayMarkerDetected();

                                if (placer != null)
                                    placer.SelectCatalogItem(item, true);

                                if (hud != null)
                                    hud.ShowToast($"Маркер каталога распознан: {item.displayName}! Нажмите на {item.GetSurfaceHint().ToLower()} для размещения");
                            }
                        }
                    }

                    if (mini != null)
                    {
                        mini.SetActive(true);
                        mini.transform.position = trackedImage.transform.position + trackedImage.transform.up * 0.025f;
                        mini.transform.Rotate(Vector3.up, rotateSpeedDeg * Time.deltaTime, Space.Self);
                    }
                }
                else
                {
                    if (_spawnedMiniatures.TryGetValue(tid, out GameObject mini) && mini != null)
                    {
                        mini.SetActive(false);
                    }
                }
            }
        }

        private GameObject CreateCatalogMiniature(FurnitureItemData item, Transform parent)
        {
            GameObject holder = new GameObject($"CatalogMini_{item.id}");
            holder.transform.SetParent(parent, false);
            holder.transform.localPosition = new Vector3(0f, 0.025f, 0f);

            GameObject model = ProceduralFurnitureFactory.CreateFurnitureInstance(item, false);
            // Отключаем скрипт ARFurnitureObject и физику у миниатюры над маркером
            ARFurnitureObject fObj = model.GetComponent<ARFurnitureObject>();
            if (fObj != null) Destroy(fObj);
            Rigidbody rb = model.GetComponent<Rigidbody>();
            if (rb != null) Destroy(rb);
            Collider col = model.GetComponent<Collider>();
            if (col != null) Destroy(col);

            model.transform.SetParent(holder.transform, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localScale = Vector3.one * miniPreviewScale;
            return holder;
        }
    }
}
