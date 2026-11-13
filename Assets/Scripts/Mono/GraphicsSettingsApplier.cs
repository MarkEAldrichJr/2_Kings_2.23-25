using UnityEngine;
using UnityEngine.Rendering;

namespace Mono
{
    /// <summary>
    /// Applies the graphics options to this scene: shadows on the listed lights and the
    /// post-processing volume. Lives in the game scene.
    /// </summary>
    public class GraphicsSettingsApplier : MonoBehaviour
    {
        [SerializeField] private Light[] shadowLights;
        [SerializeField] private Volume postProcessingVolume;

        private LightShadows[] _originalShadows;

        private void Awake()
        {
            _originalShadows = new LightShadows[shadowLights.Length];
            for (var i = 0; i < shadowLights.Length; i++)
                _originalShadows[i] = shadowLights[i] ? shadowLights[i].shadows : LightShadows.None;
        }

        private void OnEnable()
        {
            GameSettings.Changed += Apply;
            Apply();
        }

        private void OnDisable() => GameSettings.Changed -= Apply;

        private void Apply()
        {
            for (var i = 0; i < shadowLights.Length; i++)
            {
                if (!shadowLights[i]) continue;
                shadowLights[i].shadows = GameSettings.ShadowsEnabled ? _originalShadows[i] : LightShadows.None;
            }

            if (postProcessingVolume)
                postProcessingVolume.enabled = GameSettings.PostProcessingEnabled;
        }
    }
}
