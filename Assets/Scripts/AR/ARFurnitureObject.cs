using System;
using System.Collections;
using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace ARFurniture
{
    /// <summary>
    /// Компонент размещённого в AR-пространстве предмета мебели.
    /// Отвечает за закрепление анкором (ARAnchor), анимации взаимодействия,
    /// проверку физической коллизии с полом, отображение габаритов и реакцию на свет/наклон камеры.
    /// </summary>
    public class ARFurnitureObject : MonoBehaviour
    {
        private static int _globalAnchorCounter = 0;

        public FurnitureItemData Data { get; private set; }
        public bool IsSelected { get; private set; }
        public bool IsAnchored => _anchorComponent != null;
        public int AnchorId { get; private set; }
        public float CurrentScaleFactor { get; private set; } = 1f;
        public bool IsPhysicsTesting { get; private set; }

        private BoxCollider _boxCollider;
        private Rigidbody _rigidbody;
        private GameObject _selectionRing;
        private GameObject _blueprintOutline;
        private TextMesh _worldInfoTag;
        private Light _lampLight;
        private Renderer _lampShadeRenderer;

        private GameObject _anchorHost;
        private ARAnchor _anchorComponent;
        private Coroutine _animCoroutine;
        private Coroutine _physicsCoroutine;
        private float _lastAmbientBrightness = 0.8f;
        private bool _topDownBlueprintActive;

        public void Initialize(
            FurnitureItemData data,
            BoxCollider boxCollider,
            Rigidbody rb,
            GameObject selectionRing,
            GameObject blueprintOutline,
            TextMesh worldInfoTag,
            Light lampLight,
            Renderer lampShadeRenderer)
        {
            Data = data;
            _boxCollider = boxCollider;
            _rigidbody = rb;
            _selectionRing = selectionRing;
            _blueprintOutline = blueprintOutline;
            _worldInfoTag = worldInfoTag;
            _lampLight = lampLight;
            _lampShadeRenderer = lampShadeRenderer;
            CurrentScaleFactor = 1f;
        }

        public void SetSelected(bool selected)
        {
            IsSelected = selected;
            if (_selectionRing != null)
                _selectionRing.SetActive(selected);

            if (selected)
                PlayTapFeedback();
        }

        public void SetScaleFactor(float scale)
        {
            if (Data == null) return;
            CurrentScaleFactor = Mathf.Clamp(scale, Data.minScale, Data.maxScale);
            transform.localScale = Vector3.one * CurrentScaleFactor;
        }

        public void ResetScale()
        {
            SetScaleFactor(1f);
            PlayTapFeedback();
        }

        public Vector3 GetCurrentDimensions()
        {
            return Data != null ? Data.realDimensionsMeters * CurrentScaleFactor : Vector3.one;
        }

        /// <summary>
        /// Закрепляет мебель в мировом AR-пространстве с помощью компонента ARAnchor.
        /// Совместимо с AR Foundation 5.x и 6.x.
        /// </summary>
        public void AttachOrRefreshAnchor()
        {
            DetachAnchorForMove();

            _globalAnchorCounter++;
            AnchorId = _globalAnchorCounter;

            _anchorHost = new GameObject($"ARAnchor_{AnchorId}_{(Data != null ? Data.id : "item")}");
            _anchorHost.transform.SetPositionAndRotation(transform.position, transform.rotation);

            // Добавление компонента ARAnchor напрямую регистрирует якорь в ARAnchorManager в ARF 5.x и 6.x
            _anchorComponent = _anchorHost.AddComponent<ARAnchor>();

            transform.SetParent(_anchorHost.transform, true);
        }

        public void DetachAnchorForMove()
        {
            if (transform.parent != null && transform.parent.gameObject == _anchorHost)
            {
                transform.SetParent(null, true);
            }

            if (_anchorHost != null)
            {
                Destroy(_anchorHost);
                _anchorHost = null;
                _anchorComponent = null;
            }
        }

        public void PlaySpawnAnimation()
        {
            if (_animCoroutine != null) StopCoroutine(_animCoroutine);
            _animCoroutine = StartCoroutine(SpawnBounceRoutine());
        }

        public void PlayTapFeedback()
        {
            if (_animCoroutine != null) StopCoroutine(_animCoroutine);
            _animCoroutine = StartCoroutine(TapPulseRoutine());
        }

        public void PlayDeleteAnimationAndDestroy(Action onFinished = null)
        {
            if (_animCoroutine != null) StopCoroutine(_animCoroutine);
            StartCoroutine(DeleteShrinkRoutine(onFinished));
        }

        /// <summary>
        /// Демонстрация физической основы поверхностей:
        /// приподнимает мебель на 35 см и отпускает под действием гравитации,
        /// показывая, что объект падает на обнаруженный пол (MeshCollider) и не проваливается сквозь него.
        /// </summary>
        public void RunPhysicsDropTest(Action<string> onStatusMessage = null)
        {
            if (Data != null && Data.placementType == SurfacePlacementType.Wall)
            {
                onStatusMessage?.Invoke("Тест падения доступен только для напольной мебели");
                if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayError();
                return;
            }

            if (IsPhysicsTesting) return;
            if (_physicsCoroutine != null) StopCoroutine(_physicsCoroutine);
            _physicsCoroutine = StartCoroutine(PhysicsDropRoutine(onStatusMessage));
        }

        /// <summary>
        /// Реакция на освещение комнаты и угол наклона устройства (вызывается из ARLightAndDeviceReaction).
        /// </summary>
        public void UpdateEnvironmentReaction(float normalizedBrightness, float cameraPitchDegrees, Transform cameraTransform)
        {
            _lastAmbientBrightness = normalizedBrightness;

            // 1. Торшер автоматически включает тёплую подсветку при снижении освещённости в комнате
            if (_lampLight != null)
            {
                float autoIntensity = Mathf.Lerp(2.4f, 0.35f, Mathf.Clamp01(normalizedBrightness));
                _lampLight.intensity = autoIntensity;

                if (_lampShadeRenderer != null && _lampShadeRenderer.material != null && _lampShadeRenderer.material.HasProperty("_EmissionColor"))
                {
                    float glow = Mathf.Lerp(0.95f, 0.12f, Mathf.Clamp01(normalizedBrightness));
                    _lampShadeRenderer.material.SetColor("_EmissionColor", new Color(1.0f, 0.72f, 0.32f) * glow);
                }
            }

            // 2. При наклоне телефона вниз (режим плана комнаты, угол > 50°) включается контур планировки
            bool shouldShowBlueprint = cameraPitchDegrees > 50f;
            if (shouldShowBlueprint != _topDownBlueprintActive)
            {
                _topDownBlueprintActive = shouldShowBlueprint;
                if (_blueprintOutline != null)
                    _blueprintOutline.SetActive(_topDownBlueprintActive);
            }

            // 3. Обновление 3D-инфоплашки: поворачивается к пользователю и раскрывает детали при приближении
            if (_worldInfoTag != null && cameraTransform != null && Data != null)
            {
                float dist = Vector3.Distance(cameraTransform.position, transform.position);
                bool showTag = IsSelected || dist < 1.35f || _topDownBlueprintActive;
                _worldInfoTag.gameObject.SetActive(showTag);

                if (showTag)
                {
                    Vector3 lookDir = _worldInfoTag.transform.position - cameraTransform.position;
                    lookDir.y = 0f;
                    if (lookDir.sqrMagnitude > 0.001f)
                        _worldInfoTag.transform.rotation = Quaternion.LookRotation(lookDir);

                    Vector3 dims = GetCurrentDimensions();
                    if (dist < 1.35f || IsSelected)
                    {
                        string anchorText = IsAnchored ? $"Анкор #{AnchorId}" : "Перемещение...";
                        _worldInfoTag.text = $"{Data.displayName}\n{dims.x:F2}×{dims.y:F2}×{dims.z:F2} м | {dist:F2} м\n[{anchorText}]";
                    }
                    else
                    {
                        _worldInfoTag.text = $"{Data.displayName} ({dist:F1} м)";
                    }
                }
            }
        }

        private IEnumerator SpawnBounceRoutine()
        {
            float target = CurrentScaleFactor;
            float elapsed = 0f;
            const float duration = 0.34f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                // Пружинный эффект (overshoot)
                float s = target * (1f + Mathf.Sin(t * Mathf.PI) * 0.16f) * Mathf.SmoothStep(0.15f, 1f, Mathf.Min(1f, t * 1.4f));
                transform.localScale = Vector3.one * s;
                yield return null;
            }
            transform.localScale = Vector3.one * target;
            _animCoroutine = null;
        }

        private IEnumerator TapPulseRoutine()
        {
            float baseScale = CurrentScaleFactor;
            float elapsed = 0f;
            const float duration = 0.20f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float pulse = 1f + Mathf.Sin(t * Mathf.PI) * 0.08f;
                transform.localScale = Vector3.one * (baseScale * pulse);
                yield return null;
            }
            transform.localScale = Vector3.one * baseScale;
            _animCoroutine = null;
        }

        private IEnumerator DeleteShrinkRoutine(Action onFinished)
        {
            float startScale = CurrentScaleFactor;
            float elapsed = 0f;
            const float duration = 0.24f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                transform.localScale = Vector3.one * Mathf.Lerp(startScale, 0.01f, t * t);
                transform.Rotate(Vector3.up, 320f * Time.deltaTime, Space.World);
                yield return null;
            }

            DetachAnchorForMove();
            onFinished?.Invoke();
            Destroy(gameObject);
        }

        private IEnumerator PhysicsDropRoutine(Action<string> onStatusMessage)
        {
            IsPhysicsTesting = true;
            Vector3 originalPos = transform.position;
            DetachAnchorForMove();

            // Поднимаем предмет на 35 см над полом и включаем физику
            transform.position = originalPos + Vector3.up * 0.35f;
            if (_rigidbody != null)
            {
                _rigidbody.isKinematic = false;
                _rigidbody.useGravity = true;
                #if UNITY_6000_0_OR_NEWER
                _rigidbody.linearVelocity = Vector3.zero;
#else
                _rigidbody.velocity = Vector3.zero;
#endif
                _rigidbody.angularVelocity = Vector3.zero;
            }

            onStatusMessage?.Invoke("Тест физики: объект падает на коллайдер пола...");

            float timer = 0f;
            bool landed = false;
            while (timer < 2.2f)
            {
                timer += Time.deltaTime;
                // Страховка на случай, если под объектом ещё нет MeshCollider
                if (transform.position.y < originalPos.y - 0.5f)
                {
                    transform.position = originalPos;
                    break;
                }
                if (timer > 0.35f && _rigidbody != null && GetLinearVelocityMagnitude(_rigidbody) < 0.03f)
                {
                    landed = true;
                    break;
                }
                yield return null;
            }

            if (_rigidbody != null)
            {
                #if UNITY_6000_0_OR_NEWER
                _rigidbody.linearVelocity = Vector3.zero;
#else
                _rigidbody.velocity = Vector3.zero;
#endif
                _rigidbody.angularVelocity = Vector3.zero;
                _rigidbody.isKinematic = true;
            }

            AttachOrRefreshAnchor();
            if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayPlace();

            onStatusMessage?.Invoke(landed
                ? $"Физика подтверждена: объект остался на полу (Анкор #{AnchorId})"
                : $"Тест завершён, объект закреплён (Анкор #{AnchorId})");

            IsPhysicsTesting = false;
            _physicsCoroutine = null;
        }


        private static float GetLinearVelocityMagnitude(Rigidbody rb)
        {
#if UNITY_6000_0_OR_NEWER
            return rb.linearVelocity.magnitude;
#else
            return rb.velocity.magnitude;
#endif
        }

        private void OnDestroy()
        {
            if (_anchorHost != null)
                Destroy(_anchorHost);
        }
    }
}
