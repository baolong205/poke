using UnityEngine;
using UnityEngine.UI;

namespace PokeMaster.UI
{
    /// <summary>
    /// Renders the live 6-axis emerald-cyan filled stat polygon + bright rim outline
    /// directly over the original PokéDex radar chart texture (leidatu.png).
    /// Axes clockwise from top:
    ///   0: HP (90 deg, top)
    ///   1: P. ATK (30 deg, upper-right)
    ///   2: P. DEF (-30 deg, lower-right)
    ///   3: Speed (-90 deg, bottom)
    ///   4: SP. DEF (-150 deg, lower-left)
    ///   5: SP. ATK (150 deg, upper-left)
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class PokedexRadarGraphic : MaskableGraphic
    {
        private readonly float[] _ratios = { 0.62f, 0.52f, 0.64f, 0.45f, 0.62f, 0.65f };

        public Color FillColor = new Color(0.08f, 0.84f, 0.56f, 0.76f);
        public Color CenterColor = new Color(0.16f, 0.94f, 0.68f, 0.84f);
        public Color OutlineColor = new Color(0.45f, 1.0f, 0.82f, 0.96f);
        public float OutlineThickness = 2.0f;

        // Normalized center offset & outer radius calibrated to leidatu.png (244x192)
        public Vector2 NormalizedCenter = new Vector2(0.50f, 0.50f);
        public float MaxRadiusFraction = 0.355f;

        private static readonly float[] AxisAnglesDeg = { 90f, 30f, -30f, -90f, -150f, 150f };

        public void SetStatRatios(float hp, float patk, float pdef, float speed, float spdef, float spatk)
        {
            _ratios[0] = Mathf.Clamp(hp, 0.12f, 1f);
            _ratios[1] = Mathf.Clamp(patk, 0.12f, 1f);
            _ratios[2] = Mathf.Clamp(pdef, 0.12f, 1f);
            _ratios[3] = Mathf.Clamp(speed, 0.12f, 1f);
            _ratios[4] = Mathf.Clamp(spdef, 0.12f, 1f);
            _ratios[5] = Mathf.Clamp(spatk, 0.12f, 1f);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            if (r.width <= 4f || r.height <= 4f)
                return;

            Vector2 center = new Vector2(
                r.xMin + r.width * NormalizedCenter.x,
                r.yMin + r.height * NormalizedCenter.y);
            float maxR = Mathf.Min(r.width, r.height) * MaxRadiusFraction;

            Vector2[] pts = new Vector2[6];
            for (int i = 0; i < 6; i++)
            {
                float rad = AxisAnglesDeg[i] * Mathf.Deg2Rad;
                float dist = maxR * _ratios[i];
                pts[i] = center + new Vector2(Mathf.Cos(rad) * dist, Mathf.Sin(rad) * dist);
            }

            // 1. Filled 6-triangle fan from center
            UIVertex vCenter = UIVertex.simpleVert;
            vCenter.position = center;
            vCenter.color = CenterColor;
            vh.AddVert(vCenter);

            for (int i = 0; i < 6; i++)
            {
                UIVertex v = UIVertex.simpleVert;
                v.position = pts[i];
                v.color = FillColor;
                vh.AddVert(v);
            }

            for (int i = 0; i < 6; i++)
            {
                int i0 = 1 + i;
                int i1 = 1 + ((i + 1) % 6);
                vh.AddTriangle(0, i0, i1);
            }

            // 2. Crisp glowing perimeter outline around polygon
            float halfT = OutlineThickness * 0.5f;
            for (int i = 0; i < 6; i++)
            {
                Vector2 a = pts[i];
                Vector2 b = pts[(i + 1) % 6];
                Vector2 dir = (b - a);
                float len = dir.magnitude;
                if (len < 0.001f) continue;
                Vector2 n = new Vector2(-dir.y / len, dir.x / len) * halfT;

                int baseIdx = vh.currentVertCount;
                AddQuadVert(vh, a - n, OutlineColor);
                AddQuadVert(vh, a + n, OutlineColor);
                AddQuadVert(vh, b + n, OutlineColor);
                AddQuadVert(vh, b - n, OutlineColor);

                vh.AddTriangle(baseIdx + 0, baseIdx + 1, baseIdx + 2);
                vh.AddTriangle(baseIdx + 0, baseIdx + 2, baseIdx + 3);
            }
        }

        private static void AddQuadVert(VertexHelper vh, Vector2 pos, Color32 col)
        {
            UIVertex v = UIVertex.simpleVert;
            v.position = pos;
            v.color = col;
            vh.AddVert(v);
        }
    }
}
