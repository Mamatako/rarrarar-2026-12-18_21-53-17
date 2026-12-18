using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace ARFurniture
{
    /// <summary>
    /// Главный контроллер пользовательского интерфейса AR-сцены:
    /// - Верхняя панель статуса AR, освещения и наклона.
    /// - Кнопки управления (Меню, Сетка поверхностей, Occlusion, Звук, Музыка, Очистить).
    /// - Нижняя лента каталога мебели.
    /// - Контекстная панель управления выбранным предметом (Поворот, Масштаб, Анкор, Тест физики, Удалить).
    /// - Всплывающие уведомления (Toast).
    /// </summary>
    public class ARHUDController : MonoBehaviour
    {
        [Header("Ссылки на системы")]
        [SerializeField] private FurnitureCatalog catalog;
        [SerializeField] private ARFurniturePlacer placer;
        [SerializeField] private ARObjectManipulator manipulator;
        [SerializeField] private AROcclusionController occlusionController;
        [SerializeField] private ARLightAndDeviceReaction lightReaction;
        [SerializeField] private ARSessionBootstrap sessionBootstrap;
        [SerializeField] private ARPlaneManager planeManager;

        [Header("Верхняя панель")]
        [SerializeField] private Text statusText;
        [SerializeField] private Text telemetryText;
        [SerializeField] private Button menuButton;
        [SerializeField] private Button togglePlanesButton;
        [SerializeField] private Text togglePlanesLabel;
        [SerializeField] private Button toggleOcclusionButton;
        [SerializeField] private Text toggleOcclusionLabel;
        [SerializeField] private Button toggleSfxButton;
        [SerializeField] private Text toggleSfxLabel;
        [SerializeField] private Button toggleMusicButton;
        [SerializeField] private Text toggleMusicLabel;
        [SerializeField] private Button clearAllButton;

        [Header("Лента каталога")]
        [SerializeField] private Transform catalogButtonContainer;

        [Header("Панель выбранного объекта")]
        [SerializeField] private GameObject selectedPanel;
        [SerializeField] private Text selectedTitleText;
        [SerializeField] private Text selectedDetailsText;
        [SerializeField] private Button rotateLeftButton;
        [SerializeField] private Button rotateRightButton;
        [SerializeField] private Button resetScaleButton;
        [SerializeField] private Button reanchorButton;
        [SerializeField] private Button physicsTestButton;
        [SerializeField] private Button deleteButton;

        [Header("Уведомления (Toast)")]
        [SerializeField] private GameObject toastPanel;
        [SerializeField] private Text toastText;

        private readonly Dictionary<string, Image> _catalogButtonBgs = new Dictionary<string, Image>();
        private readonly Color _normalCardColor = new Color(0.12f, 0.16f, 0.24f, 0.92f);
        private readonly Color _activeCardColor = new Color(0.06f, 0.48f, 0.72f, 0.98f);
        private Coroutine _toastCoroutine;
        private float _lastTelemetryUpdate;

        private void Awake()
        {
            if (placer == null) placer = FindObjectOfType<ARFurniturePlacer>();
            if (manipulator == null) manipulator = FindObjectOfType<ARObjectManipulator>();
            if (occlusionController == null) occlusionController = FindObjectOfType<AROcclusionController>();
            if (lightReaction == null) lightReaction = FindObjectOfType<ARLightAndDeviceReaction>();
            if (sessionBootstrap == null) sessionBootstrap = FindObjectOfType<ARSessionBootstrap>();
            if (planeManager == null) planeManager = FindObjectOfType<ARPlaneManager>();
        }

        private void Start()
        {
            BindToolbarButtons();
            BindSelectedPanelButtons();
            BuildCatalogStrip();
            RefreshSelectedPanel(null);
            RefreshToggleLabels();

            if (toastPanel != null)
                toastPanel.SetActive(false);
        }

        private void Update()
        {
            if (Time.unscaledTime - _lastTelemetryUpdate < 0.25f) return;
            _lastTelemetryUpdate = Time.unscaledTime;

            if (statusText != null)
            {
                int floorCount = 0;
                int wallCount = 0;
                if (planeManager != null)
                {
                    foreach (ARPlane p in planeManager.trackables)
                    {
                        if (p.alignment == PlaneAlignment.Vertical) wallCount++;
                        else floorCount++;
                    }
                }
                string baseState = sessionBootstrap != null ? sessionBootstrap.CurrentTrackingStateLabel : "AR активен";
                statusText.text = $"{baseState}  |  Пол: {floorCount}  Стены: {wallCount}";
            }

            if (telemetryText != null && lightReaction != null)
            {
                telemetryText.text = lightReaction.GetTelemetryString();
            }
        }

        private void BindToolbarButtons()
        {
            if (menuButton != null)
                menuButton.onClick.AddListener(SceneLoader.LoadMainMenu);

            if (togglePlanesButton != null)
            {
                togglePlanesButton.onClick.AddListener(() =>
                {
                    ARPlaneVisualizer.ShowPlaneVisuals = !ARPlaneVisualizer.ShowPlaneVisuals;
                    RefreshToggleLabels();
                    ShowToast(ARPlaneVisualizer.ShowPlaneVisuals ? "Сетка поверхностей включена" : "Сетка скрыта (физика пола остаётся активной)");
                });
            }

            if (toggleOcclusionButton != null)
            {
                toggleOcclusionButton.onClick.AddListener(() =>
                {
                    if (occlusionController != null)
                    {
                        bool enabled = occlusionController.ToggleOcclusion();
                        RefreshToggleLabels();
                        ShowToast(enabled
                            ? "Occlusion ВКЛ: реальные предметы перекрывают виртуальную мебель"
                            : "Occlusion ВЫКЛ: мебель всегда рисуется поверх видеопотока");
                    }
                });
            }

            if (toggleSfxButton != null)
            {
                toggleSfxButton.onClick.AddListener(() =>
                {
                    if (ARAudioManager.Instance != null)
                    {
                        ARAudioManager.Instance.ToggleSfxMute();
                        RefreshToggleLabels();
                    }
                });
            }

            if (toggleMusicButton != null)
            {
                toggleMusicButton.onClick.AddListener(() =>
                {
                    if (ARAudioManager.Instance != null)
                    {
                        ARAudioManager.Instance.ToggleMusic();
                        RefreshToggleLabels();
                    }
                });
            }

            if (clearAllButton != null)
            {
                clearAllButton.onClick.AddListener(() =>
                {
                    if (manipulator != null) manipulator.DeselectCurrent();
                    if (placer != null) placer.ClearAllPlacedFurniture();
                    ShowToast("Все предметы удалены со сцены");
                });
            }
        }

        private void BindSelectedPanelButtons()
        {
            if (rotateLeftButton != null)
                rotateLeftButton.onClick.AddListener(() => manipulator?.RotateSelectedBy(-45f));

            if (rotateRightButton != null)
                rotateRightButton.onClick.AddListener(() => manipulator?.RotateSelectedBy(45f));

            if (resetScaleButton != null)
                resetScaleButton.onClick.AddListener(() => manipulator?.ResetSelectedScale());

            if (reanchorButton != null)
                reanchorButton.onClick.AddListener(() => manipulator?.ReanchorSelected());

            if (physicsTestButton != null)
                physicsTestButton.onClick.AddListener(() => manipulator?.TestPhysicsOnSelected());

            if (deleteButton != null)
                deleteButton.onClick.AddListener(() => manipulator?.DeleteSelected());
        }

        private void BuildCatalogStrip()
        {
            if (catalog == null || catalogButtonContainer == null) return;

            for (int i = catalogButtonContainer.childCount - 1; i >= 0; i--)
                Destroy(catalogButtonContainer.GetChild(i).gameObject);

            _catalogButtonBgs.Clear();
            Font uiFont = GetDefaultUIFont();

            for (int i = 0; i < catalog.items.Count; i++)
            {
                FurnitureItemData item = catalog.items[i];
                if (item == null) continue;

                GameObject card = new GameObject($"CatalogBtn_{item.id}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement), typeof(UIButtonAnimator));
                card.transform.SetParent(catalogButtonContainer, false);

                LayoutElement le = card.GetComponent<LayoutElement>();
                le.preferredWidth = 195f;
                le.preferredHeight = 115f;
                le.flexibleWidth = 1f;

                Image bg = card.GetComponent<Image>();
                bg.color = _normalCardColor;
                _catalogButtonBgs[item.id] = bg;

                GameObject labelGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
                labelGo.transform.SetParent(card.transform, false);
                RectTransform lrt = labelGo.GetComponent<RectTransform>();
                lrt.anchorMin = Vector2.zero;
                lrt.anchorMax = Vector2.one;
                lrt.offsetMin = new Vector2(8f, 8f);
                lrt.offsetMax = new Vector2(-8f, -8f);

                Text txt = labelGo.GetComponent<Text>();
                txt.font = uiFont;
                txt.fontSize = 22;
                txt.alignment = TextAnchor.MiddleCenter;
                txt.color = Color.white;
                string surfaceShort = item.placementType == SurfacePlacementType.Wall ? "Стена" : "Пол";
                txt.text = $"<b>{item.displayName}</b>\n<size=18><color=#94A3B8>{surfaceShort} • {item.priceLabel}</color></size>";

                FurnitureItemData captured = item;
                card.GetComponent<Button>().onClick.AddListener(() =>
                {
                    if (placer != null) placer.SelectCatalogItem(captured, false);
                });
            }

            if (catalog.items.Count > 0 && catalog.items[0] != null)
                HighlightCatalogItem(catalog.items[0].id);
        }

        public void HighlightCatalogItem(string itemId)
        {
            foreach (var kvp in _catalogButtonBgs)
            {
                if (kvp.Value != null)
                    kvp.Value.color = kvp.Key == itemId ? _activeCardColor : _normalCardColor;
            }
        }

        public void RefreshSelectedPanel(ARFurnitureObject obj)
        {
            if (selectedPanel == null) return;

            bool hasSelection = obj != null && obj.Data != null;
            selectedPanel.SetActive(hasSelection);
            if (!hasSelection) return;

            if (selectedTitleText != null)
                selectedTitleText.text = $"{obj.Data.displayName}  —  {obj.Data.priceLabel}";

            if (selectedDetailsText != null)
            {
                Vector3 dims = obj.GetCurrentDimensions();
                string anchorInfo = obj.IsAnchored ? $"Закреплён: Анкор #{obj.AnchorId}" : "Анкор обновляется...";
                selectedDetailsText.text = $"Габариты: {dims.x:F2}×{dims.y:F2}×{dims.z:F2} м (×{obj.CurrentScaleFactor:F2})  |  {anchorInfo}";
            }
        }

        public void RefreshToggleLabels()
        {
            if (togglePlanesLabel != null)
                togglePlanesLabel.text = ARPlaneVisualizer.ShowPlaneVisuals ? "Сетка: ВКЛ" : "Сетка: ВЫКЛ";

            if (toggleOcclusionLabel != null && occlusionController != null)
                toggleOcclusionLabel.text = occlusionController.GetStatusLabel();

            if (toggleSfxLabel != null && ARAudioManager.Instance != null)
                toggleSfxLabel.text = ARAudioManager.Instance.IsSfxMuted ? "Звук: ВЫКЛ" : "Звук: ВКЛ";

            if (toggleMusicLabel != null && ARAudioManager.Instance != null)
                toggleMusicLabel.text = ARAudioManager.Instance.IsMusicEnabled ? "Музыка: ВКЛ" : "Музыка: ВЫКЛ";
        }

        public void ShowToast(string message, float duration = 2.8f)
        {
            if (toastPanel == null || toastText == null) return;
            toastText.text = message;
            toastPanel.SetActive(true);
            if (_toastCoroutine != null) StopCoroutine(_toastCoroutine);
            _toastCoroutine = StartCoroutine(HideToastAfter(duration));
        }

        private IEnumerator HideToastAfter(float seconds)
        {
            yield return new WaitForSecondsRealtime(seconds);
            if (toastPanel != null) toastPanel.SetActive(false);
            _toastCoroutine = null;
        }

        private static Font GetDefaultUIFont()
        {
            Font f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (f == null) f = Resources.GetBuiltinResource<Font>("Arial.ttf");
            return f;
        }
    }
}
