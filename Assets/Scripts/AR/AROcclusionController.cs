using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace ARFurniture
{
    /// <summary>
    /// Управляет реалистичным перекрытием (Occlusion) через AROcclusionManager:
    /// реальные предметы интерьера (стол, кресло, рука пользователя) корректно закрывают виртуальную мебель за ними.
    /// </summary>
    public class AROcclusionController : MonoBehaviour
    {
        [SerializeField] private AROcclusionManager occlusionManager;
        [SerializeField] private bool enableOnStart = true;

        public bool IsOcclusionEnabled { get; private set; }

        private void Start()
        {
            if (occlusionManager == null)
                occlusionManager = FindObjectOfType<AROcclusionManager>();

            SetOcclusionEnabled(enableOnStart);
        }

        public bool ToggleOcclusion()
        {
            SetOcclusionEnabled(!IsOcclusionEnabled);
            return IsOcclusionEnabled;
        }

        public void SetOcclusionEnabled(bool enabled)
        {
            IsOcclusionEnabled = enabled;
            if (occlusionManager == null) return;

            if (enabled)
            {
                occlusionManager.requestedEnvironmentDepthMode = EnvironmentDepthMode.Medium;
                occlusionManager.requestedHumanStencilMode = HumanSegmentationStencilMode.Fastest;
                occlusionManager.requestedHumanDepthMode = HumanSegmentationDepthMode.Fastest;
                occlusionManager.requestedOcclusionPreferenceMode = OcclusionPreferenceMode.PreferEnvironmentOcclusion;
            }
            else
            {
                occlusionManager.requestedEnvironmentDepthMode = EnvironmentDepthMode.Disabled;
                occlusionManager.requestedHumanStencilMode = HumanSegmentationStencilMode.Disabled;
                occlusionManager.requestedHumanDepthMode = HumanSegmentationDepthMode.Disabled;
                occlusionManager.requestedOcclusionPreferenceMode = OcclusionPreferenceMode.NoOcclusion;
            }
        }

        public string GetStatusLabel()
        {
            if (!IsOcclusionEnabled) return "Occlusion: ВЫКЛ";

            if (occlusionManager != null && occlusionManager.descriptor != null)
            {
                bool depthSupported = occlusionManager.descriptor.environmentDepthImageSupported != Supported.Unsupported;
                return depthSupported ? "Occlusion: ВКЛ (Depth)" : "Occlusion: ВКЛ (Базовый)";
            }

            return "Occlusion: ВКЛ";
        }
    }
}
