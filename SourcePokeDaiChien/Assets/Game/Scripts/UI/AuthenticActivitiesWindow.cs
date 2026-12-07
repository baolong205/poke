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
    /// 1:1 Authentic Exciting Activities (Event) Window reconstructed directly from
    /// Pokedaichien UI_HT_fuli_android, UI_HT_RGB4_4_android (font_jingcaihd),
    /// Giao_Dien_Misc/2194294428.png, and HT_OA_CONFIG_List + HT_OA_REWARD_CONFIG_List.
    /// </summary>
    public class AuthenticActivitiesWindow : MonoBehaviour
    {
        [Serializable]
        public class ActivityRewardDto
        {
            public int rewardType;
            public int rewardId;
            public string name;
            public int num;
            public int quality;
            public string iconKey;
        }

        [Serializable]
        public class ActivityTaskDto
        {
            public int taskId;
            public string title;
            public int cond1;
            public int cond2;
            public int target;
            public ActivityRewardDto[] rewards;
        }

        [Serializable]
        public class ActivityCategoryDto
        {
            public int id;
            public string type;
            public string name;
            public string desc;
            public string bannerKey;
            public bool isPermanent;
            public int spanMinutes;
            public ActivityTaskDto[] tasks;
        }

        [Serializable]
        public class ActivitiesDbDto
        {
            public ActivityCategoryDto[] activities;
        }

        private MainGameHUDController _hud;
        private Func<string, Sprite> _getHudSprite;
        private Font _font;

        private ActivitiesDbDto _db;
        private readonly Dictionary<string, Sprite> _actSprites = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);

        private GameObject _rootOverlay;
        private Text _countdownValueText;
        private Image _customBannerImage;
        private Text _bannerDescText;
        private readonly Dictionary<string, Sprite> _bannerCache = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
        private RectTransform _leftTabContent;
        private RectTransform _rightTaskContent;
        private ScrollRect _rightScrollRect;

        private int _selectedIndex;
        private float _sessionStartUnscaledTime;
        private readonly List<Button> _tabButtons = new List<Button>();
        private readonly List<Image> _tabBgImages = new List<Image>();
        private readonly List<Text> _tabLabelTexts = new List<Text>();
        private readonly List<GameObject> _tabRedDots = new List<GameObject>();
        private readonly List<GameObject> _tabSelectionVfx = new List<GameObject>();

        private struct RewardSlotVfxEntry
        {
            public Image fxImg;
            public int frameOffset;
        }

        private readonly List<RewardSlotVfxEntry> _rewardVfx = new List<RewardSlotVfxEntry>();
        private Sprite[] _biankuang01Frames;
        private Material _uiAdditiveMat;
        private readonly List<Image> _claimablePulseImages = new List<Image>();

        private struct TabSquareEntry
        {
            public Image img;
            public float phase;
        }

        private readonly List<TabSquareEntry> _tabSquares = new List<TabSquareEntry>();

        public bool IsOpen => _rootOverlay != null && _rootOverlay.activeSelf;

        public void Initialize(MainGameHUDController hud, Func<string, Sprite> hudSpriteLookup, Font uiFont)
        {
            _hud = hud;
            _getHudSprite = hudSpriteLookup;
            _font = uiFont != null ? uiFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _sessionStartUnscaledTime = Time.unscaledTime;

            LoadDatabase();
            LoadActivitiesSprites();
            BuildUI();
            AuthenticGameDataManager.OnServerDataSynced += OnServerActivitiesSynced;
            Close();
        }

        private void OnDestroy()
        {
            AuthenticGameDataManager.OnServerDataSynced -= OnServerActivitiesSynced;
        }

        private void OnServerActivitiesSynced()
        {
            LoadDatabase();
            if (IsOpen)
            {
                RebuildLeftTabs();
                SelectCategory(_selectedIndex);
            }
        }

        private void LoadDatabase()
        {
            if (!string.IsNullOrEmpty(AuthenticGameDataManager.LiveActivitiesJson))
            {
                try
                {
                    var live = JsonUtility.FromJson<ActivitiesDbDto>(AuthenticGameDataManager.LiveActivitiesJson);
                    if (live != null && live.activities != null && live.activities.Length > 0)
                    {
                        _db = live;
                        return;
                    }
                }
                catch { }
            }

            var ta = Resources.Load<TextAsset>("GameData/activities_database");
            if (ta != null && !string.IsNullOrEmpty(ta.text))
                _db = JsonUtility.FromJson<ActivitiesDbDto>(ta.text);
            if (_db == null)
                _db = new ActivitiesDbDto { activities = Array.Empty<ActivityCategoryDto>() };
        }

        private void LoadActivitiesSprites()
        {
            string[] names =
            {
                "act_window_bg",
                "act_header_logo",
                "act_countdown_label",
                "act_tab_selected",
                "act_tab_normal",
                "act_btn_claim",
                "act_btn_close",
                "act_row_bg"
            };
            foreach (var n in names)
            {
                var sp = Resources.Load<Sprite>($"GameData/Activities/UI/{n}");
                if (sp == null)
                {
                    var tex = Resources.Load<Texture2D>($"GameData/Activities/UI/{n}");
                    if (tex != null)
                        sp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                }
                if (sp != null)
                    _actSprites[n] = sp;
            }

            string[] vfxNames =
            {
                "act_vfx_star",
                "act_vfx_aura_ring",
                "act_vfx_halo",
                "act_vfx_glow_frame",
                "act_vfx_sheen",
                "act_vfx_corner"
            };
            foreach (var vn in vfxNames)
            {
                var sp = Resources.Load<Sprite>($"GameData/Activities/VFX/{vn}");
                if (sp == null)
                {
                    var tex = Resources.Load<Texture2D>($"GameData/Activities/VFX/{vn}");
                    if (tex != null)
                        sp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                }
                if (sp != null)
                    _actSprites[vn] = sp;
            }

            // Create crisp Additive UI material (Blend SrcAlpha One + RectMask2D support) so flame VFX glows cleanly without dark muddy halo
            var addShader = Shader.Find("PokeMaster/UIAdditive");
            if (addShader != null)
                _uiAdditiveMat = new Material(addShader);

            // Slice authentic 24-frame 6x4 biankuang01_FX flipbook dynamically with integer floor (never overflows texture bounds!)
            var sheetTex = Resources.Load<Texture2D>("GameData/Activities/VFX/biankuang01_fx_sheet");
            if (sheetTex != null && sheetTex.width >= 6 && sheetTex.height >= 4)
            {
                const int cols = 6;
                const int rows = 4;
                int cellW = sheetTex.width / cols;
                int cellH = sheetTex.height / rows;
                _biankuang01Frames = new Sprite[cols * rows];
                for (int i = 0; i < cols * rows; i++)
                {
                    int col = i % cols;
                    int rowFromTop = i / cols;
                    int x = col * cellW;
                    int y = (rows - 1 - rowFromTop) * cellH;
                    _biankuang01Frames[i] = Sprite.Create(
                        sheetTex,
                        new Rect(x, y, cellW, cellH),
                        new Vector2(0.5f, 0.5f),
                        100f);
                }
            }
        }

        private Sprite GetActSprite(string key)
        {
            if (_actSprites.TryGetValue(key, out var sp) && sp != null) return sp;
            return _getHudSprite != null ? _getHudSprite(key) : null;
        }

        public void Open(int initialIndex = -1)
        {
            if (_rootOverlay == null) return;
            _rootOverlay.SetActive(true);
            transform.SetAsLastSibling();

            if (initialIndex >= 0 && _db.activities != null && initialIndex < _db.activities.Length)
            {
                _selectedIndex = initialIndex;
            }
            else if (_db.activities != null && _db.activities.Length > 0 && _selectedIndex >= _db.activities.Length)
            {
                _selectedIndex = 0;
            }

            RebuildLeftTabs();
            SelectCategory(_selectedIndex);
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
            UpdateCountdownDisplay();
            AnimateEventVfx();
        }

        private void AnimateEventVfx()
        {
            float t = Time.unscaledTime;

            // 1. Authentic 24-frame biankuang01_FX flipbook (from UI_HT_QinMiDuEffect_android) at 18 FPS
            if (_biankuang01Frames != null && _biankuang01Frames.Length > 0)
            {
                int baseFrame = Mathf.FloorToInt(t * 18f);
                int count = _biankuang01Frames.Length;
                for (int i = 0; i < _rewardVfx.Count; i++)
                {
                    var v = _rewardVfx[i];
                    if (v.fxImg == null) continue;
                    v.fxImg.sprite = _biankuang01Frames[(baseFrame + v.frameOffset) % count];
                }
            }

            // 2. Authentic selected-tab shimmer: pale yellow translucent squares fading in and out on the left edge
            for (int i = 0; i < _tabSquares.Count; i++)
            {
                var sq = _tabSquares[i];
                if (sq.img == null || !sq.img.gameObject.activeInHierarchy) continue;
                float p = 0.5f + 0.5f * Mathf.Sin(t * 1.7f + sq.phase);
                sq.img.color = new Color(1f, 0.93f, 0.55f, Mathf.Lerp(0.20f, 0.80f, p));
            }
        }

        private void BuildUI()
        {
            var rootRt = GetComponent<RectTransform>();
            if (rootRt == null) rootRt = gameObject.AddComponent<RectTransform>();
            Stretch(rootRt, 0f, 0f, 0f, 0f);

            // Dimmed fullscreen backdrop
            _rootOverlay = new GameObject("ExcitingActivitiesOverlay", typeof(RectTransform), typeof(Image));
            _rootOverlay.transform.SetParent(transform, false);
            Stretch(_rootOverlay.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
            var dimImg = _rootOverlay.GetComponent<Image>();
            dimImg.color = new Color(0f, 0f, 0f, 0.48f);

            // Outer cream-gold border + authentic 852x527 terracotta window background (scaled 1.63x -> 1390x860)
            var frameGo = new GameObject("WindowFrame", typeof(RectTransform), typeof(Image));
            frameGo.transform.SetParent(_rootOverlay.transform, false);
            var frameRt = frameGo.GetComponent<RectTransform>();
            frameRt.anchorMin = new Vector2(0.5f, 0.5f);
            frameRt.anchorMax = new Vector2(0.5f, 0.5f);
            frameRt.pivot = new Vector2(0.5f, 0.5f);
            frameRt.anchoredPosition = new Vector2(0f, -44f);
            frameRt.sizeDelta = new Vector2(1390f, 860f);

            var frameImg = frameGo.GetComponent<Image>();
            var bgSp = GetActSprite("act_window_bg");
            frameImg.sprite = bgSp;
            frameImg.color = bgSp != null ? Color.white : new Color(0.82f, 0.38f, 0.22f, 1f);
            frameImg.preserveAspect = false;

            var outerLine = frameGo.AddComponent<Outline>();
            outerLine.effectColor = new Color(0.96f, 0.88f, 0.72f, 0.95f);
            outerLine.effectDistance = new Vector2(3f, -3f);

            // Top-Left Authentic "Exciting activities" Header Logo overlapping top-left corner (unclipped!)
            var logoGo = new GameObject("HeaderLogo", typeof(RectTransform), typeof(Image));
            logoGo.transform.SetParent(frameGo.transform, false);
            var logoRt = logoGo.GetComponent<RectTransform>();
            logoRt.anchorMin = new Vector2(0f, 1f);
            logoRt.anchorMax = new Vector2(0f, 1f);
            logoRt.pivot = new Vector2(0f, 1f);
            logoRt.anchoredPosition = new Vector2(-42f, 64f);
            logoRt.sizeDelta = new Vector2(430f, 186f);
            var logoImg = logoGo.GetComponent<Image>();
            logoImg.sprite = GetActSprite("act_header_logo");
            logoImg.preserveAspect = true;
            logoImg.raycastTarget = false;

            // Top Countdown Bar directly above the window frame, right of Exciting activities logo
            var cdBarGo = new GameObject("CountdownBar", typeof(RectTransform));
            cdBarGo.transform.SetParent(frameGo.transform, false);
            var cdBarRt = cdBarGo.GetComponent<RectTransform>();
            cdBarRt.anchorMin = new Vector2(0f, 1f);
            cdBarRt.anchorMax = new Vector2(0f, 1f);
            cdBarRt.pivot = new Vector2(0f, 0f);
            cdBarRt.anchoredPosition = new Vector2(394f, 6f);
            cdBarRt.sizeDelta = new Vector2(560f, 42f);

            var cdLblGo = new GameObject("CountdownLabelImg", typeof(RectTransform), typeof(Image));
            cdLblGo.transform.SetParent(cdBarGo.transform, false);
            var cdLblRt = cdLblGo.GetComponent<RectTransform>();
            cdLblRt.anchorMin = new Vector2(0f, 0.5f);
            cdLblRt.anchorMax = new Vector2(0f, 0.5f);
            cdLblRt.pivot = new Vector2(0f, 0.5f);
            cdLblRt.anchoredPosition = Vector2.zero;
            cdLblRt.sizeDelta = new Vector2(158f, 34f);
            var cdLblImg = cdLblGo.GetComponent<Image>();
            var cdSp = GetActSprite("act_countdown_label");
            cdLblImg.sprite = cdSp;
            cdLblImg.preserveAspect = true;
            cdLblImg.raycastTarget = false;
            cdLblImg.enabled = cdSp != null;

            _countdownValueText = CreateText("CountdownValue", cdBarGo.transform, 27, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white);
            var cdValRt = _countdownValueText.rectTransform;
            cdValRt.anchorMin = new Vector2(0f, 0f);
            cdValRt.anchorMax = new Vector2(1f, 1f);
            cdValRt.offsetMin = new Vector2(cdSp != null ? 164f : 0f, 0f);
            cdValRt.offsetMax = Vector2.zero;
            AddOutline(_countdownValueText.gameObject, Color.black, 1.8f);

            // Top-Right Yellow "X" Close Button
            var closeGo = new GameObject("BtnClose", typeof(RectTransform), typeof(Image), typeof(Button));
            closeGo.transform.SetParent(frameGo.transform, false);
            var closeRt = closeGo.GetComponent<RectTransform>();
            closeRt.anchorMin = new Vector2(1f, 1f);
            closeRt.anchorMax = new Vector2(1f, 1f);
            closeRt.pivot = new Vector2(0.5f, 0.5f);
            closeRt.anchoredPosition = new Vector2(-4f, 4f);
            closeRt.sizeDelta = new Vector2(64f, 64f);
            var closeImg = closeGo.GetComponent<Image>();
            closeImg.sprite = GetActSprite("act_btn_close");
            closeImg.color = new Color(1f, 0.94f, 0.45f, 1f);
            closeImg.preserveAspect = true;
            var closeBtn = closeGo.GetComponent<Button>();
            closeBtn.onClick.AddListener(Close);

            // Left Category Tabs Panel (x: 18..366, y: 20..774)
            var leftPanelGo = new GameObject("LeftCategoryViewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            leftPanelGo.transform.SetParent(frameGo.transform, false);
            var lpRt = leftPanelGo.GetComponent<RectTransform>();
            lpRt.anchorMin = new Vector2(0f, 0f);
            lpRt.anchorMax = new Vector2(0f, 1f);
            lpRt.pivot = new Vector2(0f, 1f);
            lpRt.offsetMin = new Vector2(16f, 16f);
            lpRt.offsetMax = new Vector2(350f, -110f);
            leftPanelGo.GetComponent<Image>().color = new Color(0.55f, 0.22f, 0.11f, 0.22f);

            var leftContentGo = new GameObject("LeftTabContent", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            leftContentGo.transform.SetParent(leftPanelGo.transform, false);
            _leftTabContent = leftContentGo.GetComponent<RectTransform>();
            _leftTabContent.anchorMin = new Vector2(0f, 1f);
            _leftTabContent.anchorMax = new Vector2(1f, 1f);
            _leftTabContent.pivot = new Vector2(0.5f, 1f);
            _leftTabContent.anchoredPosition = Vector2.zero;
            _leftTabContent.sizeDelta = new Vector2(0f, 0f);

            var lvlg = leftContentGo.GetComponent<VerticalLayoutGroup>();
            lvlg.padding = new RectOffset(8, 8, 8, 12);
            lvlg.spacing = 8f;
            lvlg.childControlWidth = true;
            lvlg.childControlHeight = true;
            lvlg.childForceExpandWidth = true;
            lvlg.childForceExpandHeight = false;
            leftContentGo.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var leftScroll = leftPanelGo.GetComponent<ScrollRect>();
            leftScroll.content = _leftTabContent;
            leftScroll.viewport = lpRt;
            leftScroll.horizontal = false;
            leftScroll.vertical = true;
            leftScroll.scrollSensitivity = 36f;

            // Optional Custom Banner Image (only enabled when Web Admin selects a non-default bannerKey!)
            var cBanGo = new GameObject("CustomBannerImage", typeof(RectTransform), typeof(Image));
            cBanGo.transform.SetParent(frameGo.transform, false);
            var cBanRt = cBanGo.GetComponent<RectTransform>();
            cBanRt.anchorMin = new Vector2(0f, 1f);
            cBanRt.anchorMax = new Vector2(1f, 1f);
            cBanRt.pivot = new Vector2(0.5f, 1f);
            cBanRt.offsetMin = new Vector2(364f, -196f);
            cBanRt.offsetMax = new Vector2(-18f, -18f);
            _customBannerImage = cBanGo.GetComponent<Image>();
            _customBannerImage.preserveAspect = false;
            _customBannerImage.raycastTarget = false;
            _customBannerImage.enabled = false;

            // Right Top Starry Banner Description Text (aligned inside the starry banner of act_window_bg.png!)
            _bannerDescText = CreateText("BannerDescText", frameGo.transform, 24, FontStyle.Bold, TextAnchor.UpperLeft, Color.white);
            var bDescRt = _bannerDescText.rectTransform;
            bDescRt.anchorMin = new Vector2(0f, 1f);
            bDescRt.anchorMax = new Vector2(1f, 1f);
            bDescRt.pivot = new Vector2(0f, 1f);
            bDescRt.offsetMin = new Vector2(660f, -178f);
            bDescRt.offsetMax = new Vector2(-34f, -30f);
            _bannerDescText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _bannerDescText.verticalOverflow = VerticalWrapMode.Truncate;
            AddShadow(_bannerDescText.gameObject, new Color(0f, 0f, 0f, 0.9f), 1.6f);

            // Right Reward Milestones Scrollable Area (below the Bulbasaur/Charmander/Squirtle banner)
            var rightViewGo = new GameObject("RightTasksViewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            rightViewGo.transform.SetParent(frameGo.transform, false);
            var rvRt = rightViewGo.GetComponent<RectTransform>();
            rvRt.anchorMin = new Vector2(0f, 0f);
            rvRt.anchorMax = new Vector2(1f, 1f);
            rvRt.offsetMin = new Vector2(362f, 16f);
            rvRt.offsetMax = new Vector2(-18f, -204f);
            rightViewGo.GetComponent<Image>().color = new Color(0.50f, 0.18f, 0.08f, 0.25f);

            var rightContentGo = new GameObject("RightTasksContent", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            rightContentGo.transform.SetParent(rightViewGo.transform, false);
            _rightTaskContent = rightContentGo.GetComponent<RectTransform>();
            _rightTaskContent.anchorMin = new Vector2(0f, 1f);
            _rightTaskContent.anchorMax = new Vector2(1f, 1f);
            _rightTaskContent.pivot = new Vector2(0.5f, 1f);
            _rightTaskContent.anchoredPosition = Vector2.zero;
            _rightTaskContent.sizeDelta = new Vector2(0f, 0f);

            var rvlg = rightContentGo.GetComponent<VerticalLayoutGroup>();
            rvlg.padding = new RectOffset(0, 0, 2, 14);
            rvlg.spacing = 4f;
            rvlg.childControlWidth = true;
            rvlg.childControlHeight = true;
            rvlg.childForceExpandWidth = true;
            rvlg.childForceExpandHeight = false;
            rightContentGo.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _rightScrollRect = rightViewGo.GetComponent<ScrollRect>();
            _rightScrollRect.content = _rightTaskContent;
            _rightScrollRect.viewport = rvRt;
            _rightScrollRect.horizontal = false;
            _rightScrollRect.vertical = true;
            _rightScrollRect.scrollSensitivity = 40f;

            // Ensure Exciting activities logo & Close X stay on top of everything
            logoGo.transform.SetAsLastSibling();
            closeGo.transform.SetAsLastSibling();
        }

        private void AddTabSquare(Transform parent, Sprite sp, Vector2 anchor, Vector2 pos, float size, float phase)
        {
            var go = new GameObject("TabSquare", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(size, size);
            var img = go.GetComponent<Image>();
            img.sprite = sp;
            img.color = new Color(1f, 0.93f, 0.55f, 0.6f);
            img.raycastTarget = false;
            _tabSquares.Add(new TabSquareEntry { img = img, phase = phase });
        }

        private void RebuildLeftTabs()
        {
            ClearChildren(_leftTabContent);
            _tabButtons.Clear();
            _tabBgImages.Clear();
            _tabLabelTexts.Clear();
            _tabRedDots.Clear();
            _tabSelectionVfx.Clear();
            _tabSquares.Clear();

            if (_db == null || _db.activities == null) return;

            var normalSp = GetActSprite("act_tab_normal");
            var dotSp = _getHudSprite != null ? _getHudSprite("icon_redpoint") : null;

            for (int i = 0; i < _db.activities.Length; i++)
            {
                int idx = i;
                var act = _db.activities[i];

                var tabGo = new GameObject($"Tab_{act.id}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
                tabGo.transform.SetParent(_leftTabContent, false);
                var le = tabGo.GetComponent<LayoutElement>();
                le.preferredHeight = 104f;
                le.minHeight = 104f;

                var bgImg = tabGo.GetComponent<Image>();
                bgImg.sprite = normalSp;
                bgImg.type = Image.Type.Simple;
                bgImg.color = Color.white;

                var btn = tabGo.GetComponent<Button>();
                btn.targetGraphic = bgImg;
                btn.onClick.AddListener(() => SelectCategory(idx));

                var lbl = CreateText("Label", tabGo.transform, 21, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.11f, 0.34f, 0.56f, 1f));
                lbl.text = act.name;
                lbl.horizontalOverflow = HorizontalWrapMode.Wrap;
                Stretch(lbl.rectTransform, 14f, 8f, -14f, -8f);

                GameObject dotGo = null;
                if (dotSp != null)
                {
                    dotGo = new GameObject("RedDot", typeof(RectTransform), typeof(Image));
                    dotGo.transform.SetParent(tabGo.transform, false);
                    var drt = dotGo.GetComponent<RectTransform>();
                    drt.anchorMin = new Vector2(0f, 1f);
                    drt.anchorMax = new Vector2(0f, 1f);
                    drt.pivot = new Vector2(0f, 1f);
                    drt.anchoredPosition = new Vector2(4f, -2f);
                    drt.sizeDelta = new Vector2(34f, 30f);
                    var dImg = dotGo.GetComponent<Image>();
                    dImg.sprite = dotSp;
                    dImg.raycastTarget = false;
                    dotGo.SetActive(HasClaimableTask(act));
                }

                // Authentic pale-yellow translucent squares on the selected tab (top-left and bottom-left corners)
                var selGlowGo = new GameObject("SelectedTabShimmer", typeof(RectTransform));
                selGlowGo.transform.SetParent(tabGo.transform, false);
                var sgRt = selGlowGo.GetComponent<RectTransform>();
                sgRt.anchorMin = Vector2.zero;
                sgRt.anchorMax = Vector2.one;
                sgRt.offsetMin = Vector2.zero;
                sgRt.offsetMax = Vector2.zero;
                var sqSp = GetActSprite("act_vfx_tab_square");
                if (sqSp != null)
                {
                    AddTabSquare(selGlowGo.transform, sqSp, new Vector2(0f, 1f), new Vector2(40f, -24f), 40f, 0.0f);
                    AddTabSquare(selGlowGo.transform, sqSp, new Vector2(0f, 1f), new Vector2(22f, -42f), 30f, 1.3f);
                    AddTabSquare(selGlowGo.transform, sqSp, new Vector2(0f, 0f), new Vector2(26f, 24f), 24f, 2.4f);
                }
                selGlowGo.SetActive(false);

                _tabButtons.Add(btn);
                _tabBgImages.Add(bgImg);
                _tabLabelTexts.Add(lbl);
                _tabRedDots.Add(dotGo);
                _tabSelectionVfx.Add(selGlowGo);
            }
        }

        private void SelectCategory(int index)
        {
            if (_db == null || _db.activities == null || _db.activities.Length == 0) return;
            _selectedIndex = Mathf.Clamp(index, 0, _db.activities.Length - 1);

            var selSp = GetActSprite("act_tab_selected");
            var normSp = GetActSprite("act_tab_normal");

            for (int i = 0; i < _tabBgImages.Count; i++)
            {
                bool active = i == _selectedIndex;
                _tabBgImages[i].sprite = active ? (selSp ?? normSp) : normSp;
                _tabLabelTexts[i].color = active
                    ? new Color(0.56f, 0.24f, 0.05f, 1f)
                    : new Color(0.11f, 0.34f, 0.56f, 1f);
                if (i < _tabRedDots.Count && _tabRedDots[i] != null && i < _db.activities.Length)
                    _tabRedDots[i].SetActive(HasClaimableTask(_db.activities[i]));
                if (i < _tabSelectionVfx.Count && _tabSelectionVfx[i] != null)
                    _tabSelectionVfx[i].SetActive(active);
            }

            var act = _db.activities[_selectedIndex];
            if (_bannerDescText != null)
                _bannerDescText.text = string.IsNullOrEmpty(act.desc) ? act.name : act.desc;

            if (_customBannerImage != null)
            {
                string bKey = string.IsNullOrEmpty(act.bannerKey) ? "default" : act.bannerKey;
                if (string.Equals(bKey, "default", StringComparison.OrdinalIgnoreCase))
                {
                    _customBannerImage.enabled = false;
                }
                else
                {
                    if (!_bannerCache.TryGetValue(bKey, out var bSp))
                    {
                        bSp = Resources.Load<Sprite>($"GameData/Activities/Banners/{bKey}");
                        if (bSp == null)
                        {
                            var tex = Resources.Load<Texture2D>($"GameData/Activities/Banners/{bKey}");
                            if (tex != null)
                                bSp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                        }
                        _bannerCache[bKey] = bSp;
                    }
                    _customBannerImage.sprite = bSp;
                    _customBannerImage.enabled = bSp != null;
                }
            }

            UpdateCountdownDisplay();
            RebuildTaskRows(act);
            if (_rightScrollRect != null)
                _rightScrollRect.verticalNormalizedPosition = 1f;
        }

        private void UpdateCountdownDisplay()
        {
            if (_countdownValueText == null || _db == null || _db.activities == null || _db.activities.Length == 0)
                return;
            var act = _db.activities[Mathf.Clamp(_selectedIndex, 0, _db.activities.Length - 1)];
            if (act.isPermanent || act.spanMinutes <= 0)
            {
                _countdownValueText.text = ": Permanent";
            }
            else
            {
                int totalSec = Mathf.Max(0, act.spanMinutes * 60 - Mathf.FloorToInt(Time.unscaledTime - _sessionStartUnscaledTime));
                int days = totalSec / 86400;
                int hrs = (totalSec % 86400) / 3600;
                int mins = (totalSec % 3600) / 60;
                int secs = totalSec % 60;
                _countdownValueText.text = $": {days}Day {hrs:00}:{mins:00}:{secs:00}";
            }
        }

        private void RebuildTaskRows(ActivityCategoryDto act)
        {
            ClearChildren(_rightTaskContent);
            _rewardVfx.Clear();
            _claimablePulseImages.Clear();
            if (act == null || act.tasks == null) return;

            var claimSp = GetActSprite("act_btn_claim");

            for (int i = 0; i < act.tasks.Length; i++)
            {
                var task = act.tasks[i];
                int progress = EvaluateTaskProgress(act, task);
                int target = Mathf.Max(1, task.target);
                string claimKey = $"OA_{act.id}_{task.taskId}";
                bool claimed = AuthenticGameDataManager.Player.claimedKeys.Contains(claimKey);
                bool canClaim = !claimed && progress >= target;

                var rowGo = new GameObject($"TaskRow_{task.taskId}", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                rowGo.transform.SetParent(_rightTaskContent, false);
                var rowRt = rowGo.GetComponent<RectTransform>();
                rowRt.sizeDelta = new Vector2(0f, 158f);
                var le = rowGo.GetComponent<LayoutElement>();
                le.preferredHeight = 158f;
                le.minHeight = 158f;

                var rowBg = rowGo.GetComponent<Image>();
                rowBg.color = (i % 2 == 0)
                    ? new Color(0.74f, 0.34f, 0.16f, 0.62f)
                    : new Color(0.66f, 0.28f, 0.13f, 0.62f);

                // Subtle bottom separator line
                var sepGo = new GameObject("Sep", typeof(RectTransform), typeof(Image));
                sepGo.transform.SetParent(rowGo.transform, false);
                var sepRt = sepGo.GetComponent<RectTransform>();
                sepRt.anchorMin = new Vector2(0f, 0f);
                sepRt.anchorMax = new Vector2(1f, 0f);
                sepRt.pivot = new Vector2(0.5f, 0f);
                sepRt.sizeDelta = new Vector2(0f, 2f);
                sepGo.GetComponent<Image>().color = new Color(0.95f, 0.65f, 0.42f, 0.45f);

                // Task Title (top-left)
                var titleTxt = CreateText("TaskTitle", rowGo.transform, 24, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white);
                titleTxt.text = task.title;
                var trt = titleTxt.rectTransform;
                trt.anchorMin = new Vector2(0f, 1f);
                trt.anchorMax = new Vector2(0f, 1f);
                trt.pivot = new Vector2(0f, 1f);
                trt.anchoredPosition = new Vector2(18f, -6f);
                trt.sizeDelta = new Vector2(560f, 34f);
                AddShadow(titleTxt.gameObject, new Color(0f, 0f, 0f, 0.85f), 1.4f);

                // Progress Fraction (top-center-right, matching Screenshot 1 & 2!)
                var progTxt = CreateText("Progress", rowGo.transform, 24, FontStyle.Bold, TextAnchor.MiddleRight, Color.white);
                progTxt.text = $"{Mathf.Min(progress, target)}/{target}";
                var prt = progTxt.rectTransform;
                prt.anchorMin = new Vector2(0f, 1f);
                prt.anchorMax = new Vector2(0f, 1f);
                prt.pivot = new Vector2(1f, 1f);
                prt.anchoredPosition = new Vector2(745f, -6f);
                prt.sizeDelta = new Vector2(190f, 34f);
                AddShadow(progTxt.gameObject, new Color(0f, 0f, 0f, 0.85f), 1.4f);

                // Authentic Reward Item Icons Row (bottom-left)
                if (task.rewards != null)
                {
                    for (int r = 0; r < task.rewards.Length && r < 6; r++)
                    {
                        CreateRewardSlot(rowGo.transform, task.rewards[r], 22f + r * 108f, 12f);
                    }
                }

                // Authentic Hexagonal "Claim" Button (right side)
                var claimGo = new GameObject("BtnClaim", typeof(RectTransform), typeof(Image), typeof(Button));
                claimGo.transform.SetParent(rowGo.transform, false);
                var crt = claimGo.GetComponent<RectTransform>();
                crt.anchorMin = new Vector2(1f, 0.5f);
                crt.anchorMax = new Vector2(1f, 0.5f);
                crt.pivot = new Vector2(1f, 0.5f);
                crt.anchoredPosition = new Vector2(-34f, 0f);
                crt.sizeDelta = new Vector2(182f, 74f);

                var cImg = claimGo.GetComponent<Image>();
                cImg.sprite = claimSp;
                cImg.preserveAspect = false;
                if (claimed)
                    cImg.color = new Color(0.36f, 0.36f, 0.36f, 0.92f);
                else if (canClaim)
                    cImg.color = new Color(1f, 0.92f, 0.36f, 1f);
                else
                    cImg.color = new Color(0.45f, 0.45f, 0.45f, 0.96f);

                var cTxt = CreateText("ClaimLabel", claimGo.transform, 24, FontStyle.Bold, TextAnchor.MiddleCenter,
                    canClaim ? Color.white : new Color(0.16f, 0.16f, 0.16f, 0.95f));
                cTxt.text = claimed ? "Claimed" : "Claim";
                Stretch(cTxt.rectTransform, 6f, 4f, -6f, -4f);
                if (canClaim)
                    AddOutline(cTxt.gameObject, new Color(0.35f, 0.14f, 0.02f, 1f), 1.5f);

                var cBtn = claimGo.GetComponent<Button>();
                cBtn.interactable = canClaim;
                if (canClaim)
                {
                    var capturedAct = act;
                    var capturedTask = task;
                    cBtn.onClick.AddListener(() => ClaimTaskRewards(capturedAct, capturedTask));
                }
            }
        }

        private void CreateRewardSlot(Transform parent, ActivityRewardDto rw, float x, float y)
        {
            var slotGo = new GameObject($"Reward_{rw.rewardId}", typeof(RectTransform), typeof(Image));
            slotGo.transform.SetParent(parent, false);
            var srt = slotGo.GetComponent<RectTransform>();
            srt.anchorMin = new Vector2(0f, 0f);
            srt.anchorMax = new Vector2(0f, 0f);
            srt.pivot = new Vector2(0f, 0f);
            srt.anchoredPosition = new Vector2(x, y);
            srt.sizeDelta = new Vector2(92f, 92f);

            var bgImg = slotGo.GetComponent<Image>();
            bgImg.color = new Color(0.08f, 0.12f, 0.22f, 0.92f);

            // 1. Authentic item icon
            var icGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            icGo.transform.SetParent(slotGo.transform, false);
            Stretch(icGo.GetComponent<RectTransform>(), 6f, 6f, -6f, -6f);
            var icImg = icGo.GetComponent<Image>();
            var itemSp = ResolveRewardSprite(rw);
            icImg.sprite = itemSp;
            icImg.preserveAspect = true;
            icImg.raycastTarget = false;

            // 2. Authentic quality frame (pdx_frame_gold / pdx_frame_zi / pdx_frame_blue / etc.)
            string frameKey = rw.quality >= 5 ? "pdx_frame_orange"
                : rw.quality == 4 ? "pdx_frame_zi"
                : rw.quality == 3 ? "pdx_frame_gold"
                : rw.quality == 2 ? "pdx_frame_blue"
                : "pdx_frame_white";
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

            // 3. Authentic 24-frame biankuang01_FX flame + sparkle flipbook (played on Gold/Orange & Diamond rewards, matching reference 1:1!)
            bool showAuthenticFlameFx = rw.quality == 3 || rw.quality >= 5 || (rw.rewardType == 2 && rw.rewardId == 1);
            if (showAuthenticFlameFx && _biankuang01Frames != null && _biankuang01Frames.Length > 0)
            {
                var fxGo = new GameObject("BianKuang01FX", typeof(RectTransform), typeof(Image));
                fxGo.transform.SetParent(slotGo.transform, false);
                var fxRt = fxGo.GetComponent<RectTransform>();
                fxRt.anchorMin = new Vector2(0.5f, 0.5f);
                fxRt.anchorMax = new Vector2(0.5f, 0.5f);
                fxRt.pivot = new Vector2(0.5f, 0.5f);
                // Exact mathematical alignment: inner 88x88 flame ridge at (56..144) in 200x200 frame -> 209x209 at (0,0) hugs 92x92 gold border 1:1!
                fxRt.anchoredPosition = Vector2.zero;
                fxRt.sizeDelta = new Vector2(209f, 209f);

                var fxImg = fxGo.GetComponent<Image>();
                fxImg.sprite = _biankuang01Frames[0];
                fxImg.color = Color.white;
                if (_uiAdditiveMat != null)
                    fxImg.material = _uiAdditiveMat;
                fxImg.preserveAspect = true;
                fxImg.raycastTarget = false;

                _rewardVfx.Add(new RewardSlotVfxEntry
                {
                    fxImg = fxImg,
                    frameOffset = 0
                });
            }

            // 4. Crisp white bold outlined quantity number at bottom-center (100, 10, 200, 1250...)
            var numTxt = CreateText("Count", slotGo.transform, 24, FontStyle.Bold, TextAnchor.LowerCenter, Color.white);
            numTxt.text = rw.num.ToString();
            Stretch(numTxt.rectTransform, 2f, 2f, -2f, -2f);
            AddOutline(numTxt.gameObject, Color.black, 1.8f);
        }

        private Sprite ResolveRewardSprite(ActivityRewardDto rw)
        {
            if (rw == null) return null;
            if (!string.IsNullOrEmpty(rw.iconKey))
            {
                var sp = _getHudSprite != null ? _getHudSprite(rw.iconKey) : null;
                if (sp != null) return sp;
                sp = AuthenticGameDataManager.GetSprite(rw.iconKey);
                if (sp != null) return sp;
            }
            return _getHudSprite != null ? _getHudSprite("icon_zuanshi") : null;
        }

        private int EvaluateTaskProgress(ActivityCategoryDto act, ActivityTaskDto task)
        {
            AuthenticGameDataManager.EnsureInitialized();
            var p = AuthenticGameDataManager.Player;
            switch (act.type)
            {
                case "ELevels":
                    return p.level;
                case "EVipmianfei":
                case "EVIPPackage":
                    return p.vipLevel >= task.cond1 ? Mathf.Max(1, task.target) : p.vipLevel;
                case "Epikaqiu":
                case "EGrowthFund":
                    return 1;
                default:
                    return 0;
            }
        }

        private bool HasClaimableTask(ActivityCategoryDto act)
        {
            if (act == null || act.tasks == null) return false;
            var claimed = AuthenticGameDataManager.Player.claimedKeys;
            for (int i = 0; i < act.tasks.Length; i++)
            {
                var t = act.tasks[i];
                if (claimed.Contains($"OA_{act.id}_{t.taskId}")) continue;
                if (EvaluateTaskProgress(act, t) >= Mathf.Max(1, t.target))
                    return true;
            }
            return false;
        }

        private void ClaimTaskRewards(ActivityCategoryDto act, ActivityTaskDto task)
        {
            string claimKey = $"OA_{act.id}_{task.taskId}";
            var p = AuthenticGameDataManager.Player;
            if (p.claimedKeys.Contains(claimKey)) return;

            p.claimedKeys.Add(claimKey);
            if (task.rewards != null)
            {
                foreach (var rw in task.rewards)
                {
                    if (rw.rewardType == 2)
                    {
                        if (rw.rewardId == 1) p.diamonds += rw.num;
                        else if (rw.rewardId == 2) p.gold += rw.num;
                        else if (rw.rewardId == 6) p.stamina += rw.num;
                    }
                    else if (rw.rewardType == 4 && rw.rewardId > 0)
                    {
                        p.unlockedTitles.Add(rw.rewardId);
                    }
                    else if (rw.rewardType == 0 && rw.rewardId > 0)
                    {
                        string key = rw.rewardId.ToString();
                        p.bagCounts[key] = (p.bagCounts.TryGetValue(key, out int cur) ? cur : 0) + rw.num;
                    }
                }
            }

            AuthenticGameDataManager.NotifyPlayerStateChanged();
            GameServerClient.Instance?.SyncPlayerToServer();
            SelectCategory(_selectedIndex);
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

        private static void AddShadow(GameObject go, Color color, float dist)
        {
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = color;
            sh.effectDistance = new Vector2(dist, -dist);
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
