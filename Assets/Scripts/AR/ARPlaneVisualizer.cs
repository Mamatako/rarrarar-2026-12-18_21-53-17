using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace ARFurniture
{
    /// <summary>
    /// Визуализирует обнаруженные горизонтальные (пол — синяя сетка) и вертикальные (стены — оранжевая сетка)
    /// поверхности и синхронизирует MeshCollider для физической основы объектов.
    /// </summary>
    [RequireComponent(typeof(ARPlane))]
    [RequireComponent(typeof(MeshFilter))]
    [RequireComponent(typeof(MeshRenderer))]
    public class ARPlaneVisualizer : MonoBehaviour
    {
        public static bool ShowPlaneVisuals { get; set; } = true;

        [Header("Материалы сетки")]
        [SerializeField] private Material floorGridMaterial;
        [SerializeField] private Material wallGridMaterial;

        private ARPlane _arPlane;
        private MeshFilter _meshFilter;
        private MeshRenderer _meshRenderer;
        private MeshCollider _meshCollider;
        private LineRenderer _lineRenderer;
        private bool _lastVisualState = true;

        private void Awake()
        {
            _arPlane = GetComponent<ARPlane>();
            _meshFilter = GetComponent<MeshFilter>();
            _meshRenderer = GetComponent<MeshRenderer>();
            _meshCollider = GetComponent<MeshCollider>();
            _lineRenderer = GetComponent<LineRenderer>();

            if (_meshCollider == null)
                _meshCollider = gameObject.AddComponent<MeshCollider>();

            // Создаём резервные прозрачные материалы, если они не заданы в инспекторе
            if (floorGridMaterial == null)
                floorGridMaterial = MaterialHelper.CreateTransparentMaterial(new Color(0.15f, 0.72f, 0.96f, 0.28f));
            if (wallGridMaterial == null)
                wallGridMaterial = MaterialHelper.CreateTransparentMaterial(new Color(0.98f, 0.56f, 0.20f, 0.28f));
        }

        private void OnEnable()
        {
            if (_arPlane != null)
                _arPlane.boundaryChanged += OnBoundaryChanged;

            ApplyVisualStyle();
            SyncPhysicsCollider();
        }

        private void OnDisable()
        {
            if (_arPlane != null)
                _arPlane.boundaryChanged -= OnBoundaryChanged;
        }

        private void Update()
        {
            if (_lastVisualState != ShowPlaneVisuals)
            {
                _lastVisualState = ShowPlaneVisuals;
                ApplyVisualVisibility();
            }
        }

        private void OnBoundaryChanged(ARPlaneBoundaryChangedEventArgs args)
        {
            ApplyVisualStyle();
            SyncPhysicsCollider();
        }

        private void ApplyVisualStyle()
        {
            if (_arPlane == null || _meshRenderer == null) return;

            bool isVertical = _arPlane.alignment == PlaneAlignment.Vertical;
            _meshRenderer.sharedMaterial = isVertical ? wallGridMaterial : floorGridMaterial;

            if (_lineRenderer != null)
            {
                Color borderColor = isVertical
                    ? new Color(0.98f, 0.57f, 0.24f, 0.85f)
                    : new Color(0.22f, 0.74f, 0.97f, 0.85f);
                _lineRenderer.startColor = borderColor;
                _lineRenderer.endColor = borderColor;
            }

            ApplyVisualVisibility();
        }

        private void ApplyVisualVisibility()
        {
            if (_meshRenderer != null)
                _meshRenderer.enabled = ShowPlaneVisuals;
            if (_lineRenderer != null)
                _lineRenderer.enabled = ShowPlaneVisuals;

            // Физический коллайдер остаётся активным даже при скрытии визуальной сетки!
            if (_meshCollider != null)
                _meshCollider.enabled = true;
        }

        private void SyncPhysicsCollider()
        {
            if (_meshCollider != null && _meshFilter != null && _meshFilter.sharedMesh != null && _meshFilter.sharedMesh.vertexCount >= 3)
            {
                _meshCollider.sharedMesh = null;
                _meshCollider.sharedMesh = _meshFilter.sharedMesh;
            }
        }
    }
}
