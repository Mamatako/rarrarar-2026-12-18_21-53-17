using UnityEngine;

namespace ARFurniture
{
    /// <summary>
    /// Тестовая комната (пол + стена), активная ТОЛЬКО в редакторе Unity Editor
    /// для мгновенной проверки размещения мебели, физики и UI до сборки APK на смартфон.
    /// На мобильном устройстве (Android/iOS) автоматически удаляется при старте.
    /// </summary>
    public class EditorTestRoom : MonoBehaviour
    {
        private void Awake()
        {
#if !UNITY_EDITOR
            Destroy(gameObject);
#endif
        }
    }
}
