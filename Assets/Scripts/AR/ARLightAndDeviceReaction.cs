using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace ARFurniture
{
    /// <summary>
    /// Демонстрация продвинутых возможностей AR SDK:
    /// 1) Light Estimation — адаптация освещения виртуальной мебели под реальную комнату.
    /// 2) Реакция на угол наклона и движение устройства — включение контуров планировки при взгляде сверху вниз
    ///    и автоматическое включение торшера при недостаточном освещении.
    /// </summary>
    public class ARLightAndDeviceReaction : MonoBehaviour
    {
        [SerializeField] private ARCameraManager arCameraManager;
        [SerializeField] private Light sceneDirectionalLight;
        [SerializeField] private Camera arCamera;

        public float NormalizedBrightness { get; private set; } = 0.78f;
        public float EstimatedColorTempK { get; private set; } = 5600f;
        public float CameraPitchDegrees { get; private set; }
        public bool IsTopDownBlueprintMode => CameraPitchDegrees > 50f;

        private float _targetIntensity = 1.15f;
        private Color _targetLightColor = Color.white;
        private float _lastBroadcastTime;

        private void Awake()
        {
            if (arCameraManager == null) arCameraManager = FindObjectOfType<ARCameraManager>();
            if (arCamera == null) arCamera = Camera.main;
            if (sceneDirectionalLight == null) sceneDirectionalLight = FindObjectOfType<Light>();
        }

        private void OnEnable()
        {
            if (arCameraManager != null)
                arCameraManager.frameReceived += OnCameraFrameReceived;
        }

        private void OnDisable()
        {
            if (arCameraManager != null)
                arCameraManager.frameReceived -= OnCameraFrameReceived;
        }

        private void OnCameraFrameReceived(ARCameraFrameEventArgs args)
        {
            ARLightEstimationData le = args.lightEstimation;

            if (le.averageBrightness.HasValue)
            {
                NormalizedBrightness = Mathf.Clamp01(le.averageBrightness.Value);
                _targetIntensity = Mathf.Lerp(0.35f, 1.55f, NormalizedBrightness);
            }
            else if (le.mainLightIntensityLumens.HasValue)
            {
                NormalizedBrightness = Mathf.Clamp01(le.mainLightIntensityLumens.Value / 1000f);
                _targetIntensity = Mathf.Lerp(0.35f, 1.55f, NormalizedBrightness);
            }

            if (le.averageColorTemperature.HasValue)
            {
                EstimatedColorTempK = Mathf.Clamp(le.averageColorTemperature.Value, 2200f, 9000f);
                _targetLightColor = Mathf.CorrelatedColorTemperatureToRGB(EstimatedColorTempK);
            }
            else if (le.colorCorrection.HasValue)
            {
                _targetLightColor = le.colorCorrection.Value;
            }

            if (le.mainLightDirection.HasValue && sceneDirectionalLight != null)
            {
                sceneDirectionalLight.transform.rotation = Quaternion.LookRotation(le.mainLightDirection.Value);
            }
        }

        private void Update()
        {
            if (sceneDirectionalLight != null)
            {
                sceneDirectionalLight.intensity = Mathf.Lerp(sceneDirectionalLight.intensity, _targetIntensity, Time.deltaTime * 4f);
                sceneDirectionalLight.color = Color.Lerp(sceneDirectionalLight.color, _targetLightColor, Time.deltaTime * 4f);
            }

            if (arCamera == null) arCamera = Camera.main;
            if (arCamera != null)
            {
                // Вычисляем угол наклона камеры вниз (0° — горизонт, 90° — строго вниз на пол)
                float forwardY = Mathf.Clamp(arCamera.transform.forward.y, -1f, 1f);
                CameraPitchDegrees = Mathf.Asin(-forwardY) * Mathf.Rad2Deg;
            }

            // Передаём состояние среды всем размещённым предметам мебели (15 Гц достаточно и экономит батарею)
            if (Time.time - _lastBroadcastTime >= 0.065f)
            {
                _lastBroadcastTime = Time.time;
                ARFurnitureObject[] items = FindObjectsOfType<ARFurnitureObject>();
                Transform camT = arCamera != null ? arCamera.transform : null;
                for (int i = 0; i < items.Length; i++)
                {
                    items[i].UpdateEnvironmentReaction(NormalizedBrightness, CameraPitchDegrees, camT);
                }
            }
        }

        public string GetTelemetryString()
        {
            string mode = IsTopDownBlueprintMode ? "План сверху" : "Обычный обзор";
            return $"Свет: {Mathf.RoundToInt(NormalizedBrightness * 100f)}% ({Mathf.RoundToInt(EstimatedColorTempK)}K) | Наклон: {Mathf.RoundToInt(CameraPitchDegrees)}° ({mode})";
        }
    }
}
