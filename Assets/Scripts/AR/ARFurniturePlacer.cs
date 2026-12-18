using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace ARFurniture
{
    /// <summary>
    /// Управляет выбором предмета из каталога, отображением полупрозрачного превью-призрака
    /// на подходящих поверхностях (пол / стена) и размещением мебели с закреплением ARAnchor.
    /// </summary>
    public class ARFurniturePlacer : MonoBehaviour
    {
        [SerializeField] private ARRaycastManager raycastManager;
        [SerializeField] private ARPlaneManager planeManager;
        [SerializeField] private Camera arCamera;
        [SerializeField] private FurnitureCatalog catalog;
        [SerializeField] private ARHUDController hud;

        public FurnitureItemData ActiveItem { get; private set; }
        public bool IsPlacementPreviewActive { get; private set; } = true;
        public List<ARFurnitureObject> PlacedObjects { get; } = new List<ARFurnitureObject>();

        private static readonly List<ARRaycastHit> RaycastHits = new List<ARRaycastHit>();
        private GameObject _previewGhost;
        private bool _previewHasValidSurface;
        private Pose _lastValidPose;
        private Color _validColor = new Color(0.16f, 0.85f, 0.45f, 0.48f);
        private Color _invalidColor = new Color(0.95f, 0.25f, 0.25f, 0.48f);
        private bool _lastColorWasValid = true;

        private void Awake()
        {
            if (raycastManager == null) raycastManager = FindObjectOfType<ARRaycastManager>();
            if (planeManager == null) planeManager = FindObjectOfType<ARPlaneManager>();
            if (arCamera == null) arCamera = Camera.main;
            if (hud == null) hud = FindObjectOfType<ARHUDController>();
        }

        private void Start()
        {
            if (catalog != null && catalog.items.Count > 0)
            {
                SelectCatalogItem(catalog.items[0], false);
            }
        }

        public void SelectCatalogItem(FurnitureItemData item, bool fromMarker)
        {
            if (item == null) return;
            ActiveItem = item;
            IsPlacementPreviewActive = true;
            RebuildPreviewGhost();

            if (hud != null)
            {
                hud.HighlightCatalogItem(item.id);
                if (!fromMarker)
                    hud.ShowToast($"Выбрано: {item.displayName} ({item.GetSurfaceHint()})");
            }
        }

        public void SetPlacementPreviewVisible(bool visible)
        {
            IsPlacementPreviewActive = visible;
            if (_previewGhost != null && !visible)
                _previewGhost.SetActive(false);
        }

        private void RebuildPreviewGhost()
        {
            if (_previewGhost != null)
                Destroy(_previewGhost);

            if (ActiveItem == null) return;
            _previewGhost = ProceduralFurnitureFactory.CreateFurnitureInstance(ActiveItem, true);
            _previewGhost.SetActive(false);
            _lastColorWasValid = true;
        }

        private void Update()
        {
            if (!IsPlacementPreviewActive || ActiveItem == null || _previewGhost == null)
                return;

            Vector2 screenCenter = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            if (TryGetSurfacePose(screenCenter, ActiveItem.placementType, out Pose pose, out bool surfaceMatchesRule))
            {
                _previewGhost.SetActive(true);
                _previewGhost.transform.SetPositionAndRotation(pose.position, pose.rotation);
                _previewHasValidSurface = surfaceMatchesRule;
                _lastValidPose = pose;

                if (_lastColorWasValid != surfaceMatchesRule)
                {
                    _lastColorWasValid = surfaceMatchesRule;
                    ProceduralFurnitureFactory.ApplyPreviewMaterial(_previewGhost, surfaceMatchesRule ? _validColor : _invalidColor);
                }
            }
            else
            {
                _previewHasValidSurface = false;
                _previewGhost.SetActive(false);
            }
        }

        /// <summary>
        /// Пытается разместить активный предмет мебели в точке касания экрана.
        /// </summary>
        public ARFurnitureObject TryPlaceAtScreenPoint(Vector2 screenPoint)
        {
            if (ActiveItem == null) return null;

            if (!TryGetSurfacePose(screenPoint, ActiveItem.placementType, out Pose pose, out bool surfaceMatchesRule))
            {
                if (_previewHasValidSurface)
                {
                    pose = _lastValidPose;
                    surfaceMatchesRule = true;
                }
                else
                {
                    if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayError();
                    if (hud != null) hud.ShowToast("Поверхность не найдена. Медленно поведите камерой по полу или стене.");
                    return null;
                }
            }

            if (!surfaceMatchesRule)
            {
                if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayError();
                if (hud != null) hud.ShowToast($"Неподходящая поверхность! Для «{ActiveItem.displayName}» требуется: {ActiveItem.GetSurfaceHint()}");
                return null;
            }

            GameObject instance = ProceduralFurnitureFactory.CreateFurnitureInstance(ActiveItem, false);
            instance.transform.SetPositionAndRotation(pose.position, pose.rotation);

            ARFurnitureObject furniture = instance.GetComponent<ARFurnitureObject>();
            if (furniture != null)
            {
                furniture.AttachOrRefreshAnchor();
                furniture.PlaySpawnAnimation();
                PlacedObjects.Add(furniture);
            }

            if (ARAudioManager.Instance != null)
                ARAudioManager.Instance.PlayPlace();

            if (hud != null)
                hud.ShowToast($"Размещено: {ActiveItem.displayName} (Анкор #{furniture.AnchorId})");

            return furniture;
        }

        /// <summary>
        /// Выполняет AR Raycast (на мобильном устройстве) или Physics Raycast (в Unity Editor)
        /// и проверяет соответствие типа поверхности (пол / стена).
        /// </summary>
        public bool TryGetSurfacePose(Vector2 screenPoint, SurfacePlacementType requiredSurface, out Pose resultPose, out bool matchesRule)
        {
            resultPose = Pose.identity;
            matchesRule = false;

            if (raycastManager != null && raycastManager.Raycast(screenPoint, RaycastHits, TrackableType.PlaneWithinPolygon))
            {
                ARRaycastHit hit = RaycastHits[0];
                ARPlane plane = planeManager != null ? planeManager.GetPlane(hit.trackableId) : null;
                bool isVertical = plane != null && plane.alignment == PlaneAlignment.Vertical;

                matchesRule = IsSurfaceCompatible(requiredSurface, isVertical);
                resultPose = ComputeAlignedPose(hit.pose.position, hit.pose.up, isVertical);
                return true;
            }

#if UNITY_EDITOR
            // Удобный тест-режим в Unity Editor: raycast по тестовому полу и стене
            if (arCamera == null) arCamera = Camera.main;
            if (arCamera != null)
            {
                Ray ray = arCamera.ScreenPointToRay(screenPoint);
                if (Physics.Raycast(ray, out RaycastHit physHit, 25f))
                {
                    if (physHit.collider.GetComponentInParent<ARFurnitureObject>() == null)
                    {
                        bool isVertical = Mathf.Abs(physHit.normal.y) < 0.45f;
                        matchesRule = IsSurfaceCompatible(requiredSurface, isVertical);
                        resultPose = ComputeAlignedPose(physHit.point, physHit.normal, isVertical);
                        return true;
                    }
                }
            }
#endif
            return false;
        }

        private bool IsSurfaceCompatible(SurfacePlacementType required, bool surfaceIsVertical)
        {
            if (required == SurfacePlacementType.Both) return true;
            if (required == SurfacePlacementType.Wall) return surfaceIsVertical;
            return !surfaceIsVertical; // Floor
        }

        private Pose ComputeAlignedPose(Vector3 hitPos, Vector3 surfaceNormal, bool isVertical)
        {
            if (isVertical)
            {
                // Настенный предмет: спинка строго прижата к стене, «лицо» смотрит по нормали стены в комнату
                Quaternion wallRot = Quaternion.LookRotation(surfaceNormal, Vector3.up);
                return new Pose(hitPos, wallRot);
            }
            else
            {
                // Напольный предмет: стоит ровно вертикально и обращён фасадом к пользователю
                Vector3 forward = Vector3.forward;
                if (arCamera != null)
                {
                    forward = arCamera.transform.position - hitPos;
                    forward.y = 0f;
                    if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
                }
                Quaternion floorRot = Quaternion.LookRotation(forward.normalized, Vector3.up);
                return new Pose(hitPos, floorRot);
            }
        }

        public void RemoveObjectRecord(ARFurnitureObject obj)
        {
            if (obj != null) PlacedObjects.Remove(obj);
        }

        public void ClearAllPlacedFurniture()
        {
            for (int i = PlacedObjects.Count - 1; i >= 0; i--)
            {
                if (PlacedObjects[i] != null)
                    PlacedObjects[i].PlayDeleteAnimationAndDestroy();
            }
            PlacedObjects.Clear();
            if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayDelete();
        }
    }
}
