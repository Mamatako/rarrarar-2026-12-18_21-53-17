using System.Collections;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace ARFurniture
{
    /// <summary>
    /// Инициализирует AR-сессию, проверяет поддержку ARCore/ARKit на мобильном устройстве
    /// и активирует одновременное распознавание горизонтальных и вертикальных поверхностей.
    /// </summary>
    public class ARSessionBootstrap : MonoBehaviour
    {
        [SerializeField] private ARSession arSession;
        [SerializeField] private ARPlaneManager planeManager;

        public string CurrentTrackingStateLabel { get; private set; } = "Инициализация AR...";
        public bool IsSessionReady { get; private set; }

        private IEnumerator Start()
        {
            if (arSession == null)
                arSession = FindObjectOfType<ARSession>();
            if (planeManager == null)
                planeManager = FindObjectOfType<ARPlaneManager>();

            if (planeManager != null)
            {
                planeManager.requestedDetectionMode = PlaneDetectionMode.Horizontal | PlaneDetectionMode.Vertical;
            }

#if UNITY_EDITOR
            CurrentTrackingStateLabel = "Режим предпросмотра (Unity Editor)";
            IsSessionReady = true;
            yield break;
#else
            if (ARSession.state == ARSessionState.None || ARSession.state == ARSessionState.CheckingAvailability)
            {
                yield return ARSession.CheckAvailability();
            }

            if (ARSession.state == ARSessionState.Unsupported)
            {
                CurrentTrackingStateLabel = "AR не поддерживается на этом устройстве";
                IsSessionReady = false;
            }
            else
            {
                if (arSession != null)
                    arSession.enabled = true;
                IsSessionReady = true;
            }
#endif
        }

        private void Update()
        {
#if !UNITY_EDITOR
            switch (ARSession.state)
            {
                case ARSessionState.SessionTracking:
                    CurrentTrackingStateLabel = "AR активен: наведите камеру на пол, стену или маркер";
                    break;
                case ARSessionState.SessionInitializing:
                    CurrentTrackingStateLabel = "Сканирование пространства... Медленно двигайте телефоном";
                    break;
                case ARSessionState.NeedsInstall:
                    CurrentTrackingStateLabel = "Требуется установка ARCore / ARKit";
                    break;
                case ARSessionState.Unsupported:
                    CurrentTrackingStateLabel = "Устройство не поддерживает AR";
                    break;
                default:
                    CurrentTrackingStateLabel = "Подготовка AR-сессии...";
                    break;
            }
#endif
        }
    }
}
