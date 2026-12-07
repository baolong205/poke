using System;
using UnityEngine;

namespace PokeMaster.Map
{
    /// <summary>
    /// Rotates and pulses the original UE3 portal & MiJing (Secret Realm) light/vortex VFX layers:
    /// - ResearchLab Portal (P_FX_chuansongmen_01): rotating cyan vortex + inner/outer C-rings + pulsing core + point light.
    /// - CenterCity MiJing Tunnel (P_FX_mijing): dual counter-rotating spiral energy cones (S_FX_luoxuan) + scrolling energy UV + core glow + point light.
    /// </summary>
    public class PortalGlowEffect : MonoBehaviour
    {
        [Serializable]
        public struct LayerAnim
        {
            public Transform target;
            public Renderer renderer;
            public Vector3 eulerSpeed;
            public Vector2 uvScrollSpeed;
            public Vector3 baseScale;
            public float pulseAmplitude;
            public float pulseFrequency;
            public float pulsePhase;
        }

        [SerializeField] private LayerAnim[] layers;
        [SerializeField] private Light portalLight;
        [SerializeField] private float baseLightIntensity = 3.2f;
        [SerializeField] private float lightPulseAmplitude = 0.6f;
        [SerializeField] private float lightPulseFrequency = 2.2f;

        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private Vector2[] _uvOffsets;

        public void Configure(LayerAnim[] animLayers, Light lightComp, float lightIntensity, float lightAmp = 0.6f, float lightFreq = 2.2f)
        {
            layers = animLayers;
            portalLight = lightComp;
            baseLightIntensity = lightIntensity;
            lightPulseAmplitude = lightAmp;
            lightPulseFrequency = lightFreq;
        }

        private void Awake()
        {
            if (layers != null)
                _uvOffsets = new Vector2[layers.Length];
        }

        private void Update()
        {
            float t = Time.time;
            float dt = Time.deltaTime;

            if (layers != null)
            {
                if (_uvOffsets == null || _uvOffsets.Length != layers.Length)
                    _uvOffsets = new Vector2[layers.Length];

                for (int i = 0; i < layers.Length; i++)
                {
                    var l = layers[i];
                    if (l.target == null)
                        continue;

                    if (l.eulerSpeed.sqrMagnitude > 0.001f)
                        l.target.Rotate(l.eulerSpeed * dt, Space.Self);

                    if (l.pulseAmplitude > 0.0001f)
                    {
                        float s = 1f + Mathf.Sin(t * l.pulseFrequency + l.pulsePhase) * l.pulseAmplitude;
                        l.target.localScale = l.baseScale * s;
                    }

                    if (l.renderer != null && l.uvScrollSpeed.sqrMagnitude > 0.00001f)
                    {
                        _uvOffsets[i] += l.uvScrollSpeed * dt;
                        _uvOffsets[i].x %= 1f;
                        _uvOffsets[i].y %= 1f;
                        var mat = l.renderer.material;
                        if (mat != null)
                        {
                            if (mat.HasProperty(BaseMapId))
                                mat.SetTextureOffset(BaseMapId, _uvOffsets[i]);
                            else if (mat.HasProperty(MainTexId))
                                mat.SetTextureOffset(MainTexId, _uvOffsets[i]);
                        }
                    }
                }
            }

            if (portalLight != null)
            {
                portalLight.intensity = baseLightIntensity + Mathf.Sin(t * lightPulseFrequency) * lightPulseAmplitude;
            }
        }
    }
}
