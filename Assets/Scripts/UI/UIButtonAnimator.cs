using UnityEngine;
using UnityEngine.EventSystems;

namespace ARFurniture
{
    /// <summary>
    /// Обеспечивает тактильную визуальную анимацию нажатия и звуковой отклик для всех кнопок UI.
    /// </summary>
    public class UIButtonAnimator : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        [SerializeField] private float pressedScale = 0.92f;
        [SerializeField] private float animSpeed = 16f;

        private Vector3 _baseScale = Vector3.one;
        private Vector3 _targetScale = Vector3.one;

        private void Awake()
        {
            _baseScale = transform.localScale;
            _targetScale = _baseScale;
        }

        private void Update()
        {
            transform.localScale = Vector3.Lerp(transform.localScale, _targetScale, Time.unscaledDeltaTime * animSpeed);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _targetScale = _baseScale * pressedScale;
            if (ARAudioManager.Instance != null)
                ARAudioManager.Instance.PlayUIClick();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _targetScale = _baseScale;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _targetScale = _baseScale;
        }
    }
}
