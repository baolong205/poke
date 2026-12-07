using UnityEngine;

namespace PokeMaster.Map
{
    /// <summary>
    /// Scrolls _BaseMap UVs on URP water materials for dual-layer UE3 water motion:
    /// Submesh 0 (HT_ZhuCheng_Water01_Mat sky-blue base) scrolls at (0.025, -0.045),
    /// Submesh 1 (HT_ZhuCheng_Water02_Mat foam/caustic overlay 5cm above) cross-scrolls at (-0.04, 0.025).
    /// </summary>
    [RequireComponent(typeof(Renderer))]
    public class WaterUVScroller : MonoBehaviour
    {
        [SerializeField] private Vector2 baseLayerSpeed = new Vector2(0.025f, -0.045f);
        [SerializeField] private Vector2 causticLayerSpeed = new Vector2(-0.04f, 0.025f);

        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private Renderer _renderer;
        private Vector2 _offsetBase;
        private Vector2 _offsetCaustic;

        private void Awake()
        {
            _renderer = GetComponent<Renderer>();
        }

        private void Update()
        {
            if (_renderer == null)
                return;

            _offsetBase += baseLayerSpeed * Time.deltaTime;
            _offsetBase.x %= 1f;
            _offsetBase.y %= 1f;

            _offsetCaustic += causticLayerSpeed * Time.deltaTime;
            _offsetCaustic.x %= 1f;
            _offsetCaustic.y %= 1f;

            var mats = _renderer.materials;
            for (int i = 0; i < mats.Length; i++)
            {
                var mat = mats[i];
                if (mat == null || !mat.HasProperty(BaseMapId))
                    continue;
                bool isTopLayer = i > 0 || mat.name.IndexOf("Water02", System.StringComparison.OrdinalIgnoreCase) >= 0;
                mat.SetTextureOffset(BaseMapId, isTopLayer ? _offsetCaustic : _offsetBase);
            }
        }
    }
}
