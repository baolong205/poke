using System;
using System.Collections.Generic;
using PokeMaster.Data;
using PokeMaster.Network;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using UnityEngine.UI;

namespace PokeMaster.UI
{
    /// <summary>
    /// 1:1 Authentic 7-Days Gift (Claim Mew) Window reconstructed directly from Pokedaichien:
    /// Giao_Dien_Misc/3494723567.png, UI_HT_huodong1_android (yuanhua_qiridenglugai, bg_jianglidizuo,
    /// button_lingquanniu, jiantou_new1), UI_HT_XieDaiEffect_android (anjinkuang_FX_00..20 blue flame),
    /// and authentic checkin7Day rewards synced live with MongoDB & Web Admin.
    /// </summary>
    public class AuthenticSevenDayGiftWindow : MonoBehaviour
    {
        [Serializable]
        public class SevenDayRewardDto
        {
            public int rewardType;
            public int rewardId;
            public string name;
            public int num;
            public int quality;
            public string iconKey;
            public bool hasBlueFlame;
        }

        [Serializable]
        public class SevenDayEntryDto
        {
            public int day;
            public string label;
            public SevenDayRewardDto[] rewards;
        }

        [Serializable]
        public class SevenDayDbDto
        {
            public SevenDayEntryDto[] days;
        }

        private MainGameHUDController _hud;
        private Func<string, Sprite> _getHudSprite;
        private Font _font;

        private class SparkleEntry
        {
            public Image img;
            public RectTransform rt;
            public Vector2 basePos;
            public float phase;
            public float speed;
            public float minScale;
            public float maxScale;
            public float driftY;
            public Color baseColor;
        }

        private class FlameEntry
        {
            public Image img;
            public int frameOffset;
        }

        private SevenDayDbDto _db;
        private readonly Dictionary<string, Sprite> _sprites = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
        private Sprite[] _blueFlameFrames;
        private Sprite _sparkleStarSprite;
        private Material _uiAdditiveMat;

        private GameObject _rootOverlay;
        private RectTransform _carouselContent;
        private ScrollRect _carouselScroll;
        private readonly List<FlameEntry> _blueFlameEntries = new List<FlameEntry>();
        private readonly List<SparkleEntry> _pedestalSparkles = new List<SparkleEntry>();
        private readonly List<SparkleEntry> _staticSparkles = new List<SparkleEntry>();

        public bool IsOpen => _rootOverlay != null && _rootOverlay.activeSelf;

        public void Initialize(MainGameHUDController hud, Func<string, Sprite> hudSpriteLookup, Font uiFont)
        {
            _hud = hud;
            _getHudSprite = hudSpriteLookup;
            _font = uiFont != null ? uiFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            LoadDatabase();
            LoadSprites();
            BuildUI();
            AuthenticGameDataManager.OnServerDataSynced += OnServerSynced;
            Close();
        }

        private void OnDestroy()
        {
            AuthenticGameDataManager.OnServerDataSynced -= OnServerSynced;
        }

        private void OnServerSynced()
        {
            LoadDatabase();
            if (IsOpen)
                RebuildDayPedestals();
        }

        private void LoadDatabase()
        {
            if (!string.IsNullOrEmpty(AuthenticGameDataManager.LiveSevenDayGiftJson))
            {
                try
                {
                    var live = JsonUtility.FromJson<SevenDayDbDto>(AuthenticGameDataManager.LiveSevenDayGiftJson);
                    if (live != null && live.days != null && live.days.Length > 0)
                    {
                        _db = live;
                        return;
                    }
                }
                catch { }
            }

            var ta = Resources.Load<TextAsset>("GameData/seven_day_gift_database");
            if (ta != null && !string.IsNullOrEmpty(ta.text))
                _db = JsonUtility.FromJson<SevenDayDbDto>(ta.text);
            if (_db == null)
                _db = new SevenDayDbDto { days = Array.Empty<SevenDayEntryDto>() };
        }

        private void LoadSprites()
        {
            string[] names =
            {
                "sdg_window_bg",
                "sdg_mewtwo",
                "sdg_pedestal_full",
                "sdg_btn_claim",
                "sdg_arrow_right",
                "sdg_btn_close"
            };
            foreach (var n in names)
            {
                var sp = Resources.Load<Sprite>($"GameData/SevenDayGift/UI/{n}");
                if (sp == null)
                {
                    var tex = Resources.Load<Texture2D>($"GameData/SevenDayGift/UI/{n}");
                    if (tex != null)
                        sp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                }
                if (sp != null)
                    _sprites[n] = sp;
            }

            var addShader = Shader.Find("PokeMaster/UIAdditive");
            if (addShader != null)
                _uiAdditiveMat = new Material(addShader);

            // Authentic 4-point sparkle glint sprite from Pokedaichien VFX (same authentic sprite pack as Event)
            _sparkleStarSprite = Resources.Load<Sprite>("GameData/Activities/VFX/act_vfx_star");
            if (_sparkleStarSprite == null)
            {
                var starTex = Resources.Load<Texture2D>("GameData/Activities/VFX/act_vfx_star");
                if (starTex != null)
                    _sparkleStarSprite = Sprite.Create(starTex, new Rect(0f, 0f, starTex.width, starTex.height), new Vector2(0.5f, 0.5f), 100f);
            }

            // Slice authentic 24-frame 6x4 hollow-center rising flame sheet (biankuang01_fx_sheet, exact same Event VFX!)
            var sheetTex = Resources.Load<Texture2D>("GameData/Activities/VFX/biankuang01_fx_sheet");
            if (sheetTex != null && sheetTex.width >= 6 && sheetTex.height >= 4)
            {
                const int cols = 6;
                const int rows = 4;
                int cw = sheetTex.width / cols;
                int ch = sheetTex.height / rows;
                _blueFlameFrames = new Sprite[cols * rows];
                for (int i = 0; i < cols * rows; i++)
                {
                    int col = i % cols;
                    int rowFromTop = i / cols;
                    _blueFlameFrames[i] = Sprite.Create(
                        sheetTex,
                        new Rect(col * cw, (rows - 1 - rowFromTop) * ch, cw, ch),
                        new Vector2(0.5f, 0.5f),
                        100f);
                }
            }
        }

        private Sprite GetSdgSprite(string key)
        {
            if (_sprites.TryGetValue(key, out var sp) && sp != null) return sp;
            return _getHudSprite != null ? _getHudSprite(key) : null;
        }

        public void Open()
        {
            if (_rootOverlay == null) return;
            _rootOverlay.SetActive(true);
            transform.SetAsLastSibling();
            RebuildDayPedestals();
            if (_carouselScroll != null)
                _carouselScroll.horizontalNormalizedPosition = 0f;
        }

        public void Close()
        {
            if (_rootOverlay != null)
                _rootOverlay.SetActive(false);
        }

        private void Update()
        {
            if (!IsOpen) return;
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                Close();
                return;
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                Close();
                return;
            }
#endif
            float t = Time.unscaledTime;
            if (_blueFlameFrames != null && _blueFlameFrames.Length > 0 && _blueFlameEntries.Count > 0)
            {
                int baseFrame = Mathf.FloorToInt(t * 18f);
                int count = _blueFlameFrames.Length;
                for (int i = 0; i < _blueFlameEntries.Count; i++)
                {
                    var e = _blueFlameEntries[i];
                    if (e.img != null)
                        e.img.sprite = _blueFlameFrames[(baseFrame + e.frameOffset) % count];
                }
            }

            AnimateSparkles(_staticSparkles, t);
            AnimateSparkles(_pedestalSparkles, t);
        }

        private static void AnimateSparkles(List<SparkleEntry> list, float t)
        {
            for (int i = 0; i < list.Count; i++)
            {
                var s = list[i];
                if (s.img == null || s.rt == null) continue;
                float wave = 0.5f + 0.5f * Mathf.Sin(t * s.speed + s.phase);
                float sharp = wave * wave; // Crisp star twinkle curve
                float sc = Mathf.Lerp(s.minScale, s.maxScale, sharp);
                s.rt.localScale = new Vector3(sc, sc, 1f);
                s.rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 0.9f + s.phase) * 14f);
                if (s.driftY != 0f)
                {
                    float cycle = Mathf.Repeat(t * (s.speed * 0.16f) + s.phase * 0.31f, 1f);
                    s.rt.anchoredPosition = new Vector2(s.basePos.x, s.basePos.y + cycle * s.driftY);
                    float edgeFade = Mathf.Sin(cycle * Mathf.PI);
                    sharp *= edgeFade;
                }
                s.img.color = new Color(s.baseColor.r, s.baseColor.g, s.baseColor.b, Mathf.Lerp(0.10f, s.baseColor.a, sharp));
            }
        }

        private void BuildUI()
        {
            var rootRt = GetComponent<RectTransform>();
            if (rootRt == null) rootRt = gameObject.AddComponent<RectTransform>();
            Stretch(rootRt, 0f, 0f, 0f, 0f);

            _rootOverlay = new GameObject("SevenDayGiftOverlay", typeof(RectTransform), typeof(Image));
            _rootOverlay.transform.SetParent(transform, false);
            Stretch(_rootOverlay.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
            _rootOverlay.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.48f);

            // Main Window Frame (exact 844x559 ratio -> 1410x934)
            var frameGo = new GameObject("SevenDayFrame", typeof(RectTransform), typeof(Image));
            frameGo.transform.SetParent(_rootOverlay.transform, false);
            var frameRt = frameGo.GetComponent<RectTransform>();
            frameRt.anchorMin = new Vector2(0.5f, 0.5f);
            frameRt.anchorMax = new Vector2(0.5f, 0.5f);
            frameRt.pivot = new Vector2(0.5f, 0.5f);
            frameRt.anchoredPosition = new Vector2(18f, -10f);
            frameRt.sizeDelta = new Vector2(1410f, 934f);

            var frameImg = frameGo.GetComponent<Image>();
            frameImg.sprite = GetSdgSprite("sdg_window_bg");
            frameImg.color = Color.white;
            frameImg.preserveAspect = false;

            // Left Mewtwo Artwork overlapping the left edge of the window (behind pedestals so Day icons remain crisp!)
            var mewtwoGo = new GameObject("MewtwoArt", typeof(RectTransform), typeof(Image));
            mewtwoGo.transform.SetParent(frameGo.transform, false);
            var mRt = mewtwoGo.GetComponent<RectTransform>();
            mRt.anchorMin = new Vector2(0f, 0.5f);
            mRt.anchorMax = new Vector2(0f, 0.5f);
            mRt.pivot = new Vector2(0.5f, 0.5f);
            mRt.anchoredPosition = new Vector2(52f, 118f);
            mRt.sizeDelta = new Vector2(640f, 728f);
            var mImg = mewtwoGo.GetComponent<Image>();
            mImg.sprite = GetSdgSprite("sdg_mewtwo");
            mImg.preserveAspect = true;
            mImg.raycastTarget = false;

            // Horizontal Scrollable Pedestal Carousel (Day 1..Day 7)
            var viewGo = new GameObject("PedestalViewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            viewGo.transform.SetParent(frameGo.transform, false);
            var vRt = viewGo.GetComponent<RectTransform>();
            vRt.anchorMin = Vector2.zero;
            vRt.anchorMax = Vector2.one;
            vRt.offsetMin = new Vector2(22f, 22f);
            vRt.offsetMax = new Vector2(-22f, -210f);
            viewGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0f);

            var contentGo = new GameObject("PedestalContent", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(viewGo.transform, false);
            _carouselContent = contentGo.GetComponent<RectTransform>();
            _carouselContent.anchorMin = new Vector2(0f, 0f);
            _carouselContent.anchorMax = new Vector2(0f, 1f);
            _carouselContent.pivot = new Vector2(0f, 0.5f);
            _carouselContent.anchoredPosition = Vector2.zero;
            _carouselContent.sizeDelta = new Vector2(0f, 0f);

            var hlg = contentGo.GetComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(20, 20, 0, 0);
            hlg.spacing = 24f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = true;
            contentGo.GetComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

            _carouselScroll = viewGo.GetComponent<ScrollRect>();
            _carouselScroll.content = _carouselContent;
            _carouselScroll.viewport = vRt;
            _carouselScroll.horizontal = true;
            _carouselScroll.vertical = false;
            _carouselScroll.scrollSensitivity = 48f;

            // Left & Right Navigation Arrows (sdg_arrow_right)
            var arrowSp = GetSdgSprite("sdg_arrow_right");
            if (arrowSp != null)
            {
                var leftArrowGo = new GameObject("BtnScrollLeft", typeof(RectTransform), typeof(Image), typeof(Button));
                leftArrowGo.transform.SetParent(frameGo.transform, false);
                var laRt = leftArrowGo.GetComponent<RectTransform>();
                laRt.anchorMin = new Vector2(0f, 0.36f);
                laRt.anchorMax = new Vector2(0f, 0.36f);
                laRt.pivot = new Vector2(0.5f, 0.5f);
                laRt.anchoredPosition = new Vector2(26f, 0f);
                laRt.sizeDelta = new Vector2(54f, 70f);
                laRt.localScale = new Vector3(-1f, 1f, 1f);
                leftArrowGo.GetComponent<Image>().sprite = arrowSp;
                leftArrowGo.GetComponent<Button>().onClick.AddListener(() => ScrollCarousel(-0.34f));

                var rightArrowGo = new GameObject("BtnScrollRight", typeof(RectTransform), typeof(Image), typeof(Button));
                rightArrowGo.transform.SetParent(frameGo.transform, false);
                var raRt = rightArrowGo.GetComponent<RectTransform>();
                raRt.anchorMin = new Vector2(1f, 0.36f);
                raRt.anchorMax = new Vector2(1f, 0.36f);
                raRt.pivot = new Vector2(0.5f, 0.5f);
                raRt.anchoredPosition = new Vector2(-26f, 0f);
                raRt.sizeDelta = new Vector2(54f, 70f);
                rightArrowGo.GetComponent<Image>().sprite = arrowSp;
                rightArrowGo.GetComponent<Button>().onClick.AddListener(() => ScrollCarousel(0.34f));
            }

            // Top-Right Yellow "X" Close Button
            var closeGo = new GameObject("BtnClose", typeof(RectTransform), typeof(Image), typeof(Button));
            closeGo.transform.SetParent(frameGo.transform, false);
            var cRt = closeGo.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(1f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(0.5f, 0.5f);
            cRt.anchoredPosition = new Vector2(-34f, -38f);
            cRt.sizeDelta = new Vector2(58f, 58f);
            var cImg = closeGo.GetComponent<Image>();
            cImg.sprite = GetSdgSprite("sdg_btn_close");
            cImg.color = new Color(1f, 0.94f, 0.42f, 1f);
            cImg.preserveAspect = true;
            closeGo.GetComponent<Button>().onClick.AddListener(Close);

            // Authentic 4-point star glints (act_vfx_star + UIAdditive) on "7-Days Gift" title, banner & diamond piles
            if (_sparkleStarSprite != null)
            {
                _staticSparkles.Clear();
                Color goldWhite = new Color(1f, 0.96f, 0.78f, 0.95f);
                Color iceCyan = new Color(0.75f, 0.95f, 1f, 0.95f);
                // Top title & subtitle glints (anchored relative to frame center)
                SpawnSparkle(frameGo.transform, _staticSparkles, new Vector2(-235f, 355f), 54f, 0.45f, 1.15f, 2.3f, 0.0f, 0f, goldWhite);
                SpawnSparkle(frameGo.transform, _staticSparkles, new Vector2( 220f, 385f), 46f, 0.40f, 1.05f, 2.7f, 1.3f, 0f, goldWhite);
                SpawnSparkle(frameGo.transform, _staticSparkles, new Vector2( 485f, 250f), 42f, 0.35f, 1.00f, 2.5f, 2.4f, 0f, goldWhite);
                SpawnSparkle(frameGo.transform, _staticSparkles, new Vector2( 360f, 330f), 36f, 0.35f, 0.95f, 3.1f, 3.6f, 0f, iceCyan);
                // Bottom-left & bottom-right diamond piles glints
                SpawnSparkle(frameGo.transform, _staticSparkles, new Vector2(-635f, -435f), 44f, 0.35f, 1.05f, 2.6f, 0.8f, 0f, iceCyan);
                SpawnSparkle(frameGo.transform, _staticSparkles, new Vector2(-560f, -455f), 34f, 0.30f, 0.95f, 3.2f, 2.1f, 0f, Color.white);
                SpawnSparkle(frameGo.transform, _staticSparkles, new Vector2( 660f, -445f), 40f, 0.35f, 1.00f, 2.8f, 4.2f, 0f, iceCyan);
            }
        }

        private void SpawnSparkle(
            Transform parent,
            List<SparkleEntry> targetList,
            Vector2 pos,
            float size,
            float minScale,
            float maxScale,
            float speed,
            float phase,
            float driftY,
            Color tint,
            Vector2? anchor = null)
        {
            if (_sparkleStarSprite == null) return;
            var go = new GameObject("SparkleStarFX", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            var anc = anchor ?? new Vector2(0.5f, 0.5f);
            rt.anchorMin = anc;
            rt.anchorMax = anc;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(size, size);
            var img = go.GetComponent<Image>();
            img.sprite = _sparkleStarSprite;
            img.color = tint;
            if (_uiAdditiveMat != null)
                img.material = _uiAdditiveMat;
            img.preserveAspect = true;
            img.raycastTarget = false;
            targetList.Add(new SparkleEntry
            {
                img = img,
                rt = rt,
                basePos = pos,
                phase = phase,
                speed = speed,
                minScale = minScale,
                maxScale = maxScale,
                driftY = driftY,
                baseColor = tint
            });
        }

        private void ScrollCarousel(float delta)
        {
            if (_carouselScroll == null) return;
            _carouselScroll.horizontalNormalizedPosition = Mathf.Clamp01(_carouselScroll.horizontalNormalizedPosition + delta);
        }

        private void RebuildDayPedestals()
        {
            ClearChildren(_carouselContent);
            _blueFlameEntries.Clear();
            _pedestalSparkles.Clear();
            if (_db == null || _db.days == null) return;

            var pedSp = GetSdgSprite("sdg_pedestal_full");
            var claimSp = GetSdgSprite("sdg_btn_claim");

            for (int i = 0; i < _db.days.Length; i++)
            {
                var entry = _db.days[i];
                string claimKey = $"SDG_Day_{entry.day}";
                bool claimed = AuthenticGameDataManager.Player.claimedKeys.Contains(claimKey);

                var cardGo = new GameObject($"DayCard_{entry.day}", typeof(RectTransform), typeof(LayoutElement));
                cardGo.transform.SetParent(_carouselContent, false);
                var le = cardGo.GetComponent<LayoutElement>();
                le.preferredWidth = 490f;
                le.minWidth = 490f;

                // 1. Symmetrical Glowing Pedestal + Purple Light Beam
                var pedGo = new GameObject("Pedestal", typeof(RectTransform), typeof(Image));
                pedGo.transform.SetParent(cardGo.transform, false);
                var pRt = pedGo.GetComponent<RectTransform>();
                pRt.anchorMin = new Vector2(0.5f, 0f);
                pRt.anchorMax = new Vector2(0.5f, 0f);
                pRt.pivot = new Vector2(0.5f, 0f);
                pRt.anchoredPosition = new Vector2(0f, 118f);
                pRt.sizeDelta = new Vector2(468f, 490f);
                var pImg = pedGo.GetComponent<Image>();
                pImg.sprite = pedSp;
                pImg.preserveAspect = true;
                pImg.raycastTarget = false;

                // 2. "Day X" text centered on the pedestal front rim badge
                var dayTxt = CreateText("DayLabel", pedGo.transform, 31, FontStyle.BoldAndItalic, TextAnchor.MiddleCenter, Color.white);
                dayTxt.text = string.IsNullOrEmpty(entry.label) ? $"Day {entry.day}" : entry.label;
                var dRt = dayTxt.rectTransform;
                dRt.anchorMin = new Vector2(0.5f, 0f);
                dRt.anchorMax = new Vector2(0.5f, 0f);
                dRt.pivot = new Vector2(0.5f, 0f);
                dRt.anchoredPosition = new Vector2(0f, 8f);
                dRt.sizeDelta = new Vector2(210f, 44f);
                AddOutline(dayTxt.gameObject, new Color(0.16f, 0.04f, 0.28f, 1f), 2.0f);

                // 3. 2x2 Grid of 4 Authentic Reward Icons floating inside the purple light beam
                if (entry.rewards != null)
                {
                    Vector2[] gridPos =
                    {
                        new Vector2(-72f, 368f), // Top-Left
                        new Vector2( 72f, 368f), // Top-Right
                        new Vector2(-72f, 232f), // Bottom-Left
                        new Vector2( 72f, 232f), // Bottom-Right
                    };
                    for (int r = 0; r < entry.rewards.Length && r < 4; r++)
                    {
                        CreatePedestalRewardSlot(pedGo.transform, entry.rewards[r], gridPos[r]);
                    }
                }

                // 3b. Authentic rising/twinkling star glints inside the pedestal purple light beam (act_vfx_star + UIAdditive)
                if (_sparkleStarSprite != null)
                {
                    var ancBot = new Vector2(0.5f, 0f);
                    Color beamGold = new Color(1f, 0.94f, 0.72f, 0.92f);
                    Color beamPink = new Color(1f, 0.80f, 0.98f, 0.88f);
                    float daySeed = i * 1.73f;
                    SpawnSparkle(pedGo.transform, _pedestalSparkles, new Vector2(-148f, 185f), 26f, 0.35f, 1.00f, 2.4f, daySeed + 0.2f, 75f, beamGold, ancBot);
                    SpawnSparkle(pedGo.transform, _pedestalSparkles, new Vector2( 152f, 200f), 24f, 0.35f, 0.95f, 2.7f, daySeed + 1.4f, 80f, beamGold, ancBot);
                    SpawnSparkle(pedGo.transform, _pedestalSparkles, new Vector2(-128f, 300f), 20f, 0.30f, 0.90f, 3.1f, daySeed + 2.6f, 65f, beamPink, ancBot);
                    SpawnSparkle(pedGo.transform, _pedestalSparkles, new Vector2( 134f, 315f), 22f, 0.30f, 0.92f, 2.9f, daySeed + 3.8f, 70f, beamGold, ancBot);
                    SpawnSparkle(pedGo.transform, _pedestalSparkles, new Vector2(   0f, 285f), 24f, 0.25f, 0.88f, 2.2f, daySeed + 4.9f, 60f, Color.white, ancBot);
                }

                // 4. Authentic Hexagonal Claim / Claimed Button below the pedestal
                var btnGo = new GameObject("BtnClaim", typeof(RectTransform), typeof(Image), typeof(Button));
                btnGo.transform.SetParent(cardGo.transform, false);
                var bRt = btnGo.GetComponent<RectTransform>();
                bRt.anchorMin = new Vector2(0.5f, 0f);
                bRt.anchorMax = new Vector2(0.5f, 0f);
                bRt.pivot = new Vector2(0.5f, 0f);
                bRt.anchoredPosition = new Vector2(0f, 16f);
                bRt.sizeDelta = new Vector2(246f, 82f);

                var bImg = btnGo.GetComponent<Image>();
                bImg.sprite = claimSp;
                bImg.color = claimed ? new Color(0.46f, 0.46f, 0.48f, 0.96f) : Color.white;
                bImg.preserveAspect = false;

                var bTxt = CreateText("Label", btnGo.transform, 27, FontStyle.Bold, TextAnchor.MiddleCenter,
                    claimed ? new Color(0.14f, 0.14f, 0.16f, 0.95f) : Color.white);
                bTxt.text = claimed ? "Claimed" : "Claim";
                Stretch(bTxt.rectTransform, 6f, 4f, -6f, -4f);
                if (!claimed)
                    AddOutline(bTxt.gameObject, new Color(0.38f, 0.16f, 0.02f, 1f), 1.8f);

                var btn = btnGo.GetComponent<Button>();
                btn.interactable = !claimed;
                if (!claimed)
                {
                    var captured = entry;
                    btn.onClick.AddListener(() => ClaimDay(captured));
                }
            }
        }

        private void CreatePedestalRewardSlot(Transform parent, SevenDayRewardDto rw, Vector2 pos)
        {
            var slotGo = new GameObject($"Reward_{rw.rewardId}", typeof(RectTransform), typeof(Image));
            slotGo.transform.SetParent(parent, false);
            var srt = slotGo.GetComponent<RectTransform>();
            srt.anchorMin = new Vector2(0.5f, 0f);
            srt.anchorMax = new Vector2(0.5f, 0f);
            srt.pivot = new Vector2(0.5f, 0.5f);
            srt.anchoredPosition = pos;
            srt.sizeDelta = new Vector2(106f, 106f);
            slotGo.GetComponent<Image>().color = new Color(0.08f, 0.12f, 0.22f, 0.94f);

            // 1. Authentic item / Pokémon sprite
            var icGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            icGo.transform.SetParent(slotGo.transform, false);
            Stretch(icGo.GetComponent<RectTransform>(), 6f, 6f, -6f, -6f);
            var icImg = icGo.GetComponent<Image>();
            icImg.sprite = ResolveRewardSprite(rw);
            icImg.preserveAspect = true;
            icImg.raycastTarget = false;

            // 2. Authentic quality border
            string frameKey = rw.quality >= 5 ? "pdx_frame_white"
                : rw.quality == 4 ? "pdx_frame_zi"
                : rw.quality == 3 ? "pdx_frame_gold"
                : "pdx_frame_green";
            var frameSp = _getHudSprite != null ? _getHudSprite(frameKey) : null;
            if (frameSp != null)
            {
                var frGo = new GameObject("QualityFrame", typeof(RectTransform), typeof(Image));
                frGo.transform.SetParent(slotGo.transform, false);
                Stretch(frGo.GetComponent<RectTransform>(), -2f, -2f, 2f, 2f);
                var frImg = frGo.GetComponent<Image>();
                frImg.sprite = frameSp;
                frImg.raycastTarget = false;
            }

            // 3. Authentic Rising Electric-Blue Flame + Sparkle VFX (EXACT Event biankuang01_FX hollow-center additive overlay on top of border!)
            if (rw.hasBlueFlame && _blueFlameFrames != null && _blueFlameFrames.Length > 0)
            {
                var fxGo = new GameObject("BlueFlameFX", typeof(RectTransform), typeof(Image));
                fxGo.transform.SetParent(slotGo.transform, false);
                var fxRt = fxGo.GetComponent<RectTransform>();
                fxRt.anchorMin = new Vector2(0.5f, 0.5f);
                fxRt.anchorMax = new Vector2(0.5f, 0.5f);
                fxRt.pivot = new Vector2(0.5f, 0.5f);
                fxRt.anchoredPosition = Vector2.zero;
                // Exact mathematical fit: 106 / 88 * 200 = 241px -> hollow center keeps Pikachu/Mew 100% crisp while flames & sparkles shine over border!
                fxRt.sizeDelta = new Vector2(242f, 242f);
                var fxImg = fxGo.GetComponent<Image>();
                fxImg.sprite = _blueFlameFrames[0];
                fxImg.color = new Color(0.32f, 0.78f, 1f, 1f);
                if (_uiAdditiveMat != null)
                    fxImg.material = _uiAdditiveMat;
                fxImg.preserveAspect = true;
                fxImg.raycastTarget = false;
                int offset = (_blueFlameEntries.Count * 5) % _blueFlameFrames.Length;
                _blueFlameEntries.Add(new FlameEntry { img = fxImg, frameOffset = offset });

                // Authentic 4-point sparkling glints on the glowing border corners (act_vfx_star + UIAdditive)
                if (_sparkleStarSprite != null)
                {
                    float sPhase = _blueFlameEntries.Count * 1.45f;
                    Color brightCyan = new Color(0.76f, 0.96f, 1f, 1f);
                    SpawnSparkle(slotGo.transform, _pedestalSparkles, new Vector2(-46f,  48f), 34f, 0.35f, 1.10f, 3.0f, sPhase,        0f, brightCyan);
                    SpawnSparkle(slotGo.transform, _pedestalSparkles, new Vector2( 46f, -44f), 28f, 0.30f, 1.00f, 3.4f, sPhase + 2.1f, 0f, Color.white);
                }
            }

            // 4. Crisp white outlined quantity number (always on top of VFX so count stays 100% legible)
            if (rw.num > 1 || rw.rewardType != 1)
            {
                var numTxt = CreateText("Count", slotGo.transform, 25, FontStyle.Bold, TextAnchor.LowerRight, Color.white);
                numTxt.text = rw.num.ToString();
                Stretch(numTxt.rectTransform, 4f, 4f, -8f, -4f);
                AddOutline(numTxt.gameObject, Color.black, 1.9f);
            }
        }

        private Sprite ResolveRewardSprite(SevenDayRewardDto rw)
        {
            if (rw != null && !string.IsNullOrEmpty(rw.iconKey))
            {
                var sp = _getHudSprite != null ? _getHudSprite(rw.iconKey) : null;
                if (sp != null) return sp;
                sp = AuthenticGameDataManager.GetSprite(rw.iconKey);
                if (sp != null) return sp;
            }
            return _getHudSprite != null ? _getHudSprite("icon_zuanshi") : null;
        }

        private void ClaimDay(SevenDayEntryDto entry)
        {
            string claimKey = $"SDG_Day_{entry.day}";
            var p = AuthenticGameDataManager.Player;
            if (p.claimedKeys.Contains(claimKey)) return;

            p.claimedKeys.Add(claimKey);
            if (entry.rewards != null)
            {
                foreach (var rw in entry.rewards)
                {
                    if (rw.rewardType == 2)
                    {
                        if (rw.rewardId == 1) p.diamonds += rw.num;
                        else if (rw.rewardId == 2) p.gold += rw.num;
                        else if (rw.rewardId == 6) p.stamina += rw.num;
                    }
                    else if (rw.rewardType == 1 && rw.rewardId > 0)
                    {
                        AuthenticGameDataManager.UnlockOwnedPokemon(rw.rewardId);
                    }
                    else if (rw.rewardId > 0)
                    {
                        string key = rw.rewardId.ToString();
                        p.bagCounts[key] = (p.bagCounts.TryGetValue(key, out int cur) ? cur : 0) + rw.num;
                    }
                }
            }

            AuthenticGameDataManager.NotifyPlayerStateChanged();
            GameServerClient.Instance?.SyncPlayerToServer();
            RebuildDayPedestals();
        }

        private Text CreateText(string name, Transform parent, int size, FontStyle style, TextAnchor align, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = _font;
            t.fontSize = size;
            t.fontStyle = style;
            t.alignment = align;
            t.color = color;
            t.raycastTarget = false;
            return t;
        }

        private static void AddOutline(GameObject go, Color color, float dist)
        {
            var ol = go.AddComponent<Outline>();
            ol.effectColor = color;
            ol.effectDistance = new Vector2(dist, -dist);
        }

        private static void ClearChildren(Transform t)
        {
            if (t == null) return;
            for (int i = t.childCount - 1; i >= 0; i--)
                Destroy(t.GetChild(i).gameObject);
        }

        private static void Stretch(RectTransform rt, float l, float b, float r, float t)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(l, b);
            rt.offsetMax = new Vector2(r, t);
        }
    }
}
