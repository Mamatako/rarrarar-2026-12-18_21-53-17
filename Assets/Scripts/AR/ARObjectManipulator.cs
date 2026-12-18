using UnityEngine;
using UnityEngine.EventSystems;

namespace ARFurniture
{
    /// <summary>
    /// Обработка касаний экрана и мультитач-жестов:
    /// - Одиночное касание: выбор объекта или размещение нового на поверхности.
    /// - Перетаскивание одним пальцем: перемещение выбранной мебели по полу/стене с перепривязкой ARAnchor.
    /// - Щипок двумя пальцами (Pinch): масштабирование с ограничениями.
    /// - Поворот двумя пальцами (Twist): плавное вращение объекта.
    /// Также поддерживает управление мышью в Unity Editor для быстрого тестирования.
    /// </summary>
    public class ARObjectManipulator : MonoBehaviour
    {
        [SerializeField] private Camera arCamera;
        [SerializeField] private ARFurniturePlacer placer;
        [SerializeField] private ARHUDController hud;
        [SerializeField] private float rotationSensitivity = 1.25f;

        public ARFurnitureObject SelectedObject { get; private set; }

        private bool _isDraggingObject;
        private Vector2 _touchStartPos;
        private bool _movedBeyondTapThreshold;
        private float _prevPinchDistance;
        private float _prevTwistAngle;
        private float _scaleAtPinchStart;

        private void Awake()
        {
            if (arCamera == null) arCamera = Camera.main;
            if (placer == null) placer = FindObjectOfType<ARFurniturePlacer>();
            if (hud == null) hud = FindObjectOfType<ARHUDController>();
        }

        private void Update()
        {
            if (arCamera == null) arCamera = Camera.main;

            if (Input.touchCount == 1)
            {
                HandleSingleTouch(Input.GetTouch(0));
            }
            else if (Input.touchCount == 2)
            {
                HandleTwoFingerGestures(Input.GetTouch(0), Input.GetTouch(1));
            }
            else
            {
                if (_isDraggingObject)
                    FinishDragAndReanchor();

#if UNITY_EDITOR
                HandleEditorMouse();
#endif
            }
        }

        private void HandleSingleTouch(Touch touch)
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(touch.fingerId))
                return;

            switch (touch.phase)
            {
                case TouchPhase.Began:
                    _touchStartPos = touch.position;
                    _movedBeyondTapThreshold = false;

                    ARFurnitureObject hitObj = RaycastFurniture(touch.position);
                    if (hitObj != null)
                    {
                        SelectObject(hitObj);
                        _isDraggingObject = true;
                        hitObj.DetachAnchorForMove();
                    }
                    else
                    {
                        _isDraggingObject = false;
                    }
                    break;

                case TouchPhase.Moved:
                    if (Vector2.Distance(touch.position, _touchStartPos) > 14f)
                        _movedBeyondTapThreshold = true;

                    if (_isDraggingObject && SelectedObject != null && _movedBeyondTapThreshold && !SelectedObject.IsPhysicsTesting)
                    {
                        MoveSelectedToScreenPoint(touch.position);
                    }
                    break;

                case TouchPhase.Ended:
                case TouchPhase.Canceled:
                    if (_isDraggingObject)
                    {
                        FinishDragAndReanchor();
                    }
                    else if (!_movedBeyondTapThreshold)
                    {
                        // Короткий тап по свободной поверхности -> размещение новой мебели
                        if (placer != null)
                        {
                            ARFurnitureObject placed = placer.TryPlaceAtScreenPoint(touch.position);
                            if (placed != null)
                                SelectObject(placed);
                        }
                    }
                    break;
            }
        }

        private void HandleTwoFingerGestures(Touch t0, Touch t1)
        {
            if (SelectedObject == null || SelectedObject.IsPhysicsTesting) return;

            if (_isDraggingObject)
                FinishDragAndReanchor();

            Vector2 diff = t1.position - t0.position;
            float currentDist = diff.magnitude;
            float currentAngle = Mathf.Atan2(diff.y, diff.x) * Mathf.Rad2Deg;

            if (t0.phase == TouchPhase.Began || t1.phase == TouchPhase.Began)
            {
                _prevPinchDistance = Mathf.Max(1f, currentDist);
                _prevTwistAngle = currentAngle;
                _scaleAtPinchStart = SelectedObject.CurrentScaleFactor;
                return;
            }

            if (t0.phase == TouchPhase.Moved || t1.phase == TouchPhase.Moved)
            {
                // 1. Масштабирование (Pinch)
                if (_prevPinchDistance > 1f)
                {
                    float ratio = currentDist / _prevPinchDistance;
                    float newScale = _scaleAtPinchStart * ratio;
                    if (Mathf.Abs(newScale - SelectedObject.CurrentScaleFactor) > 0.015f)
                    {
                        SelectedObject.SetScaleFactor(newScale);
                        if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayTransformTick();
                        if (hud != null) hud.RefreshSelectedPanel(SelectedObject);
                    }
                }

                // 2. Вращение (Twist)
                float deltaAngle = Mathf.DeltaAngle(_prevTwistAngle, currentAngle);
                if (Mathf.Abs(deltaAngle) > 0.4f)
                {
                    RotateObjectInternal(SelectedObject, -deltaAngle * rotationSensitivity);
                    _prevTwistAngle = currentAngle;
                    if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayTransformTick();
                }
            }
        }

        private void MoveSelectedToScreenPoint(Vector2 screenPoint)
        {
            if (SelectedObject == null || placer == null || SelectedObject.Data == null) return;

            if (placer.TryGetSurfacePose(screenPoint, SelectedObject.Data.placementType, out Pose pose, out bool matchesRule) && matchesRule)
            {
                SelectedObject.transform.position = Vector3.Lerp(SelectedObject.transform.position, pose.position, Time.deltaTime * 18f);
                if (SelectedObject.Data.placementType == SurfacePlacementType.Wall)
                {
                    SelectedObject.transform.rotation = Quaternion.Slerp(SelectedObject.transform.rotation, pose.rotation, Time.deltaTime * 14f);
                }
            }
        }

        private void FinishDragAndReanchor()
        {
            _isDraggingObject = false;
            if (SelectedObject != null)
            {
                SelectedObject.AttachOrRefreshAnchor();
                if (_movedBeyondTapThreshold)
                {
                    if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayPlace();
                    if (hud != null)
                    {
                        hud.RefreshSelectedPanel(SelectedObject);
                        hud.ShowToast($"Положение обновлено (Анкор #{SelectedObject.AnchorId})");
                    }
                }
            }
        }

        private ARFurnitureObject RaycastFurniture(Vector2 screenPoint)
        {
            if (arCamera == null) return null;
            Ray ray = arCamera.ScreenPointToRay(screenPoint);
            if (Physics.Raycast(ray, out RaycastHit hit, 30f))
            {
                return hit.collider.GetComponentInParent<ARFurnitureObject>();
            }
            return null;
        }

        public void SelectObject(ARFurnitureObject obj)
        {
            if (SelectedObject != null && SelectedObject != obj)
                SelectedObject.SetSelected(false);

            SelectedObject = obj;
            if (SelectedObject != null)
            {
                SelectedObject.SetSelected(true);
                if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlaySelect();
            }

            if (hud != null)
                hud.RefreshSelectedPanel(SelectedObject);
        }

        public void DeselectCurrent()
        {
            if (SelectedObject != null)
            {
                SelectedObject.SetSelected(false);
                SelectedObject = null;
            }
            if (hud != null)
                hud.RefreshSelectedPanel(null);
        }

        // --- Методы для кнопок контекстной панели HUD ---

        public void RotateSelectedBy(float degrees)
        {
            if (SelectedObject == null) return;
            RotateObjectInternal(SelectedObject, degrees);
            SelectedObject.PlayTapFeedback();
            if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayTransformTick();
        }

        private void RotateObjectInternal(ARFurnitureObject obj, float degrees)
        {
            if (obj.Data != null && obj.Data.placementType == SurfacePlacementType.Wall)
                obj.transform.Rotate(Vector3.forward, degrees, Space.Self);
            else
                obj.transform.Rotate(Vector3.up, degrees, Space.World);
        }

        public void ResetSelectedScale()
        {
            if (SelectedObject == null) return;
            SelectedObject.ResetScale();
            if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayUIClick();
            if (hud != null)
            {
                hud.RefreshSelectedPanel(SelectedObject);
                hud.ShowToast("Масштаб сброшен до реального (1:1)");
            }
        }

        public void ReanchorSelected()
        {
            if (SelectedObject == null) return;
            SelectedObject.AttachOrRefreshAnchor();
            SelectedObject.PlayTapFeedback();
            if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayPlace();
            if (hud != null)
            {
                hud.RefreshSelectedPanel(SelectedObject);
                hud.ShowToast($"Объект перезакреплён в пространстве (Анкор #{SelectedObject.AnchorId})");
            }
        }

        public void TestPhysicsOnSelected()
        {
            if (SelectedObject == null) return;
            SelectedObject.RunPhysicsDropTest(msg =>
            {
                if (hud != null)
                {
                    hud.ShowToast(msg);
                    hud.RefreshSelectedPanel(SelectedObject);
                }
            });
        }

        public void DeleteSelected()
        {
            if (SelectedObject == null) return;
            ARFurnitureObject toDelete = SelectedObject;
            SelectedObject = null;
            if (placer != null) placer.RemoveObjectRecord(toDelete);
            if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayDelete();

            string nameLabel = toDelete.Data != null ? toDelete.Data.displayName : "Объект";
            toDelete.PlayDeleteAnimationAndDestroy();

            if (hud != null)
            {
                hud.RefreshSelectedPanel(null);
                hud.ShowToast($"Удалено: {nameLabel}");
            }
        }

#if UNITY_EDITOR
        private void HandleEditorMouse()
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return;

            if (Input.GetMouseButtonDown(0))
            {
                _touchStartPos = Input.mousePosition;
                _movedBeyondTapThreshold = false;
                ARFurnitureObject hitObj = RaycastFurniture(Input.mousePosition);
                if (hitObj != null)
                {
                    SelectObject(hitObj);
                    _isDraggingObject = true;
                    hitObj.DetachAnchorForMove();
                }
            }
            else if (Input.GetMouseButton(0) && _isDraggingObject && SelectedObject != null)
            {
                if (Vector2.Distance((Vector2)Input.mousePosition, _touchStartPos) > 8f)
                {
                    _movedBeyondTapThreshold = true;
                    MoveSelectedToScreenPoint(Input.mousePosition);
                }
            }
            else if (Input.GetMouseButtonUp(0))
            {
                if (_isDraggingObject)
                {
                    FinishDragAndReanchor();
                }
                else if (!_movedBeyondTapThreshold && placer != null)
                {
                    ARFurnitureObject placed = placer.TryPlaceAtScreenPoint(Input.mousePosition);
                    if (placed != null) SelectObject(placed);
                }
            }

            // Колесо мыши в Editor: масштабирование выбранной мебели
            float scroll = Input.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) > 0.01f && SelectedObject != null)
            {
                SelectedObject.SetScaleFactor(SelectedObject.CurrentScaleFactor + scroll * 0.08f);
                if (hud != null) hud.RefreshSelectedPanel(SelectedObject);
            }
        }
#endif
    }
}
