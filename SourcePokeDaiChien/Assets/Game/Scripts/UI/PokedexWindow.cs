using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PokeMaster.UI
{
    /// <summary>
    /// Full-Screen Original PokéDex (Illustration) UI Window.
    /// Reproduces the exact layout, colors, frames, element badges, 6-axis Radar Hexagon,
    /// virtualized 5-column Pokémon grid, Monster/Dynamax tabs, Rarity/Element/Evolution filters,
    /// and Collection Attribute Bonus footer from the original game.
    /// </summary>
    public class PokedexWindow : MonoBehaviour
    {
#pragma warning disable CS0649
        [Serializable]
        private class PokedexDatabaseDto
        {
            public int atlasCount;
            public int[] defaultCollectedPetIds;
            public PokedexEntryDto[] monsters;
            public PokedexEntryDto[] dynamax;
        }

        [Serializable]
        private class PokedexEntryDto
        {
            public string uid;
            public int petId;
            public int pokedexOrder;
            public string name;
            public string desc;
            public string rarity;
            public string megaSuffix;
            public int evoStage;
            public string[] elements;
            public int hp;
            public int patk;
            public int pdef;
            public int spatk;
            public int spdef;
            public int speed;
            public int rHp;
            public int rPatk;
            public int rPdef;
            public int rSpatk;
            public int rSpdef;
            public int rSpeed;
            public string collectType;
            public float collectPct;
            public string[] getWays;
            public int atlasIdx;
            public int hx;
            public int hy;
            public int hw;
            public int hh;
            public string modelKey;
            public string baseTier;
        }
#pragma warning restore CS0649

        private class GridRowData
        {
            public bool isHeader;
            public string headerTitle;
            public float yTop;
            public float height;
            public readonly List<PokedexEntryDto> entries = new List<PokedexEntryDto>(5);
        }

        private class HeaderPoolItem
        {
            public GameObject go;
            public RectTransform rt;
            public Text title;
        }

        private class CardCellWidget
        {
            public GameObject go;
            public Image portraitImg;
            public Image frameImg;
            public Image badgeImg;
            public Image selectImg;
            public GameObject suffixGo;
            public Text suffixText;
            public Button btn;
            public int boundSlotIndex;
            public PokedexEntryDto boundEntry;
        }

        private class CardRowPoolItem
        {
            public GameObject go;
            public RectTransform rt;
            public readonly CardCellWidget[] cells = new CardCellWidget[5];
        }

        private static readonly string[] RarityOrder =
        {
            "Mega", "Synergy", "OverLoad", "SS", "S", "A", "B", "C"
        };

        private static readonly (string key, string label)[] ElementFilterOptions =
        {
            ("ALL", "All"),
            ("EGrass", "Grass"),
            ("EFire", "Fire"),
            ("EWater", "Water"),
            ("EElectric", "Electric"),
            ("EPoison", "Poison"),
            ("EFly", "Flying"),
            ("EInsect", "Bug"),
            ("ENormal", "Normal"),
            ("EFight", "Fighting"),
            ("EOverground", "Ground"),
            ("ERock", "Rock"),
            ("ESuperPower", "Psychic"),
            ("EIce", "Ice"),
            ("EGhost", "Ghost"),
            ("EDragon", "Dragon"),
            ("EEvil", "Dark"),
            ("ESteel", "Steel"),
            ("ESprite", "Fairy"),
        };

        private static readonly string[] LeftTabLabels =
        {
            "Att\nrib\nute",
            "Rar\nity\nRa\nnki\nng",
            "Acq\nuis\nitio\nn\nSou\nrce",
            "Com\nment\nStre\nam"
        };

        private MainGameHUDController _hud;
        private Pokedex3DStageController _stage3D;
        private Func<string, Sprite> _getSprite;
        private Font _font;

        private PokedexDatabaseDto _db;
        private Texture2D[] _headAtlases;
        private readonly Dictionary<string, Sprite> _headSpriteCache = new Dictionary<string, Sprite>(StringComparer.Ordinal);
        private static readonly HashSet<int> _collectedPetIds = new HashSet<int>();
        private static bool _collectionInitialized;

        // Filter & Tab State
        private int _modeTab = 0; // 0 = Monster, 1 = Dynamax
        private int _dynamaxSubTab = 0; // 0 = Dynamax combination, 1 = Alliance combination
        private int _leftTab = -1; // -1 = collapsed (Image 1), 0..3 = expanded full-height left drawer (Images 2..5)
        private int _attrSkillSubTab = 0; // 0 = Skill, 1 = Ability
        private bool _leftDrawerOpen = false;
        private bool _commentStreamEnabled = true;
        private bool _rarityRanking = true;
        private bool _evolutionRanking = false;
        private string _elementFilter = "ALL";
        private PokedexEntryDto _selectedEntry;
        private readonly List<string> _userComments = new List<string>();

        // UI References
        private RawImage _stageRawImage;
        private Sprite _spRightPanelBg;
        private Sprite _spRightWellBg;
        private Sprite _spInfoBoxBg;

        private readonly Image[] _leftTabImgs = new Image[4];
        private readonly GameObject[] _leftTabGos = new GameObject[4];
        private RectTransform _collapseBtnRt;
        private readonly Image[] _rightModeTabImgs = new Image[2];
        private readonly Text[] _rightModeTabLbls = new Text[2];

        private readonly Image[] _elementBadgeImgs = new Image[2];
        private Text _txtPokemonName;
        private Text _txtPokemonDesc;

        // Bottom-center Radar Hexagon (always visible like Images 1 & 6!)
        private GameObject _panelAttrRadar;
        private PokedexRadarGraphic _radarGraphic;
        private Text _txtCurrentAttrBonus;

        // Full-Height Left Slide-Out Drawer (Images 2, 3, 4, 5!)
        private GameObject _leftDrawerRoot;
        private GameObject _drawerPageAttr;
        private GameObject _drawerPageBond;
        private GameObject _drawerPageAcq;
        private GameObject _drawerPageComment;

        // Drawer Page 0 (Attribute & Skill)
        private readonly Text[] _attrStatTexts = new Text[6];
        private readonly Image[] _attrTopSkillIcons = new Image[5];
        private readonly Image[] _attrBotSkillIcons = new Image[5];
        private Image _btnSubSkillImg;
        private Image _btnSubAbilityImg;

        // Drawer Page 1 (Basic Relationship & Advanced Bonding)
        private RectTransform _basicRelGrid;
        private RectTransform _advBondGrid;

        // Drawer Page 2 (Acquisition Source)
        private Image _acqSourceIconImg;
        private Text _txtAcqSourceTitle;
        private Text _txtAcqSourceBody;
        private Text _txtCollectBtnLabel;

        // Drawer Page 3 (Comment Stream)
        private Text _txtCommentBody;
        private InputField _commentInput;
        private Text _txtCommentToggleStatus;

        // Right Panel Filter Controls & Grid
        private GameObject _monsterFilterHeaderGo;
        private GameObject _dynamaxFilterHeaderGo;
        private Image _btnDynComboImg;
        private Image _btnAllComboImg;
        private Text _txtDynSectionTitle;
        private GameObject _chkRarityTick;
        private GameObject _chkEvoTick;
        private Text _txtSortElementVal;
        private GameObject _elementPopup;
        private ScrollRect _gridScrollRect;
        private RectTransform _gridContent;

        private readonly List<GridRowData> _rows = new List<GridRowData>();
        private readonly List<HeaderPoolItem> _headerPool = new List<HeaderPoolItem>();
        private readonly List<CardRowPoolItem> _cardRowPool = new List<CardRowPoolItem>();
        private float _lastScrollNorm = -1f;

        // Footer Attribute Summary
        private readonly Text[] _footerBonusTexts = new Text[6];
        private Text _txtCollectedCount;

        // Toast
        private GameObject _toastGo;
        private Text _toastText;
        private float _toastHideTime;

        public void Initialize(
            MainGameHUDController hud,
            Pokedex3DStageController stage3D,
            Func<string, Sprite> spriteGetter,
            Font uiFont)
        {
            _hud = hud;
            _stage3D = stage3D;
            _getSprite = spriteGetter;
            _font = uiFont != null ? uiFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            LoadDatabase();
            GenerateProceduralPanelSprites();
            BuildUI();
            gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            PokeMaster.Data.AuthenticGameDataManager.OnPlayerStateChanged -= HandlePlayerStateChanged;
            PokeMaster.Data.AuthenticGameDataManager.OnPlayerStateChanged += HandlePlayerStateChanged;
        }

        private void OnDisable()
        {
            PokeMaster.Data.AuthenticGameDataManager.OnPlayerStateChanged -= HandlePlayerStateChanged;
        }

        private void HandlePlayerStateChanged()
        {
            SyncOwnedCollectionFromPlayer();
            if (gameObject.activeInHierarchy)
            {
                RefreshLeftTabPanels();
                RefreshFooterCollectionSummary();
                UpdateVisiblePool(true);
            }
        }

        private void SyncOwnedCollectionFromPlayer()
        {
            PokeMaster.Data.AuthenticGameDataManager.EnsureInitialized();
            PokeMaster.Data.AuthenticGameDataManager.SyncOwnedPetIdsFromTeam();
            _collectedPetIds.Clear();
            var player = PokeMaster.Data.AuthenticGameDataManager.Player;
            if (player != null)
            {
                foreach (int id in player.ownedPetIds)
                    _collectedPetIds.Add(id);
                if (player.team != null)
                {
                    for (int i = 0; i < player.team.Count; i++)
                    {
                        if (player.team[i] != null && player.team[i].petId > 0)
                            _collectedPetIds.Add(player.team[i].petId);
                    }
                }
            }
        }

        public void OpenPokedex()
        {
            gameObject.SetActive(true);
            _leftDrawerOpen = false;
            _leftTab = -1;
            if (_stage3D != null)
                _stage3D.SetStageActive(true);
            if (_elementPopup != null)
                _elementPopup.SetActive(false);

            SyncOwnedCollectionFromPlayer();
            RefreshRightModeTabs();
            RebuildFilteredRows(true);
            RefreshLeftTabPanels();
            RefreshFooterCollectionSummary();
        }

        public void ClosePokedex()
        {
            if (_stage3D != null)
                _stage3D.SetStageActive(false);
            gameObject.SetActive(false);
        }

        private void Update()
        {
            if (_stageRawImage != null && _stage3D != null && _stage3D.StageRenderTexture != null)
            {
                if (_stageRawImage.texture != _stage3D.StageRenderTexture)
                    _stageRawImage.texture = _stage3D.StageRenderTexture;
            }
            if (_toastGo != null && _toastGo.activeSelf && Time.unscaledTime > _toastHideTime)
                _toastGo.SetActive(false);
        }

        private void LoadDatabase()
        {
            string jsonText = null;
#if UNITY_EDITOR
            string diskPath = System.IO.Path.Combine(Application.dataPath, "Resources/Pokedex/pokedex_database.json");
            if (System.IO.File.Exists(diskPath))
                jsonText = System.IO.File.ReadAllText(diskPath);
#endif
            if (string.IsNullOrEmpty(jsonText))
            {
                var ta = Resources.Load<TextAsset>("Pokedex/pokedex_database");
                if (ta != null) jsonText = ta.text;
            }
            if (!string.IsNullOrEmpty(jsonText))
                _db = JsonUtility.FromJson<PokedexDatabaseDto>(jsonText);
            else
                _db = new PokedexDatabaseDto { monsters = Array.Empty<PokedexEntryDto>(), dynamax = Array.Empty<PokedexEntryDto>() };

            int ac = Mathf.Max(1, _db.atlasCount);
            _headAtlases = new Texture2D[ac];
            for (int i = 0; i < ac; i++)
            {
                _headAtlases[i] = Resources.Load<Texture2D>($"Pokedex/pokedex_heads_{i}");
#if UNITY_EDITOR
                if (_headAtlases[i] == null)
                    _headAtlases[i] = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Resources/Pokedex/pokedex_heads_{i}.png");
#endif
            }

            if (!_collectionInitialized)
            {
                _collectionInitialized = true;
                SyncOwnedCollectionFromPlayer();
            }
        }

        private Sprite GetHeadSprite(PokedexEntryDto e)
        {
            if (e == null || string.IsNullOrEmpty(e.uid))
                return null;
            if (_headSpriteCache.TryGetValue(e.uid, out var sp) && sp != null)
                return sp;
            if (_headAtlases == null || e.atlasIdx < 0 || e.atlasIdx >= _headAtlases.Length)
                return null;
            var tex = _headAtlases[e.atlasIdx];
            if (tex == null)
                return null;

            float x = Mathf.Clamp(e.hx, 0, tex.width - 1);
            float y = Mathf.Clamp(e.hy, 0, tex.height - 1);
            float w = Mathf.Clamp(e.hw > 0 ? e.hw : 96, 1, tex.width - x);
            float h = Mathf.Clamp(e.hh > 0 ? e.hh : 96, 1, tex.height - y);
            sp = Sprite.Create(tex, new Rect(x, y, w, h), new Vector2(0.5f, 0.5f), 100f);
            _headSpriteCache[e.uid] = sp;
            return sp;
        }

        private void GenerateProceduralPanelSprites()
        {
            _spRightPanelBg = CreateChamferFrameSprite(
                256, 384, 22,
                new Color(0.05f, 0.25f, 0.37f, 0.94f),
                new Color(0.32f, 0.90f, 1.0f, 0.98f),
                new Color(0.09f, 0.42f, 0.58f, 0.90f));
            _spRightWellBg = CreateChamferFrameSprite(
                256, 256, 10,
                new Color(0.02f, 0.14f, 0.22f, 0.96f),
                new Color(0.18f, 0.62f, 0.80f, 0.88f),
                new Color(0.03f, 0.17f, 0.26f, 0.96f));
            _spInfoBoxBg = CreateChamferFrameSprite(
                256, 180, 0,
                new Color(0.02f, 0.22f, 0.29f, 0.80f),
                new Color(0.24f, 0.78f, 0.88f, 0.65f),
                new Color(0.02f, 0.22f, 0.29f, 0.80f));
        }

        private static Sprite CreateChamferFrameSprite(int w, int h, int cut, Color fillCol, Color outerCol, Color innerCol)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int dx = Mathf.Min(x, w - 1 - x);
                    int dy = Mathf.Min(y, h - 1 - y);
                    if (cut > 0 && dx + dy < cut)
                    {
                        px[y * w + x] = Color.clear;
                        continue;
                    }
                    bool isOuter = dx < 3 || dy < 3 || (cut > 0 && dx + dy < cut + 3);
                    bool isInner = !isOuter && (dx < 6 || dy < 6 || (cut > 0 && dx + dy < cut + 6));
                    px[y * w + x] = isOuter ? outerCol : (isInner ? innerCol : fillCol);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            int b = Mathf.Max(12, cut + 6);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }

        // =========================================================================
        // BUILD FULL-SCREEN POKÉDEX UI (MATCHING REFERENCE SCREENSHOT)
        // =========================================================================
        private void BuildUI()
        {
            var rootRt = GetComponent<RectTransform>();
            if (rootRt == null) rootRt = gameObject.AddComponent<RectTransform>();
            Stretch(rootRt, 0f, 0f, 0f, 0f);

            // 1. Live 3D Holographic Space Stage Viewport + Drag-to-Rotate
            var stageGo = new GameObject("PdxLive3DStage");
            stageGo.transform.SetParent(transform, false);
            Stretch(stageGo.AddComponent<RectTransform>(), 0f, 0f, 0f, 0f);
            _stageRawImage = stageGo.AddComponent<RawImage>();

            var trigger = stageGo.AddComponent<EventTrigger>();
            var dragEntry = new EventTrigger.Entry { eventID = EventTriggerType.Drag };
            dragEntry.callback.AddListener((data) =>
            {
                if (data is PointerEventData ped && _stage3D != null)
                    _stage3D.RotateTurntable(ped.delta.x * 0.45f);
            });
            trigger.triggers.Add(dragEntry);

            // 2. Top-Center "Pok é Dex" Futuristic Header Banner
            BuildTopTitleBanner();

            // 3. Top-Right Close "X" Button
            var closeGo = new GameObject("BtnPdxCloseX");
            closeGo.transform.SetParent(transform, false);
            var closeRt = closeGo.AddComponent<RectTransform>();
            closeRt.anchorMin = new Vector2(1f, 1f);
            closeRt.anchorMax = new Vector2(1f, 1f);
            closeRt.pivot = new Vector2(1f, 1f);
            closeRt.anchoredPosition = new Vector2(-4f, -4f);
            closeRt.sizeDelta = new Vector2(78f, 76f);
            var closeImg = closeGo.AddComponent<Image>();
            closeImg.sprite = _getSprite("pdx_btn_close");
            closeImg.preserveAspect = true;
            closeImg.enabled = closeImg.sprite != null;
            closeGo.AddComponent<Button>().onClick.AddListener(ClosePokedex);

            // 4. Top-Left Pokémon Info Header (Element Pills + Cyan Name Plate + Description)
            BuildPokemonInfoHeader();

            // 5. Bottom-Center Sub-Panel (6-Axis Radar Hexagon + Current Attribute Bonus + Other Left Tabs)
            BuildBottomCenterInfoPanel();

            // 6. Far-Left Vertical Tab Bar + Collapse Button + Bottom-Left Gold Pokéball Button
            BuildLeftVerticalTabColumn();

            // 7. Right Pokédex Grid Frame + Far-Right "Monster" / "Dynamax" Tabs + Filters + Footer
            BuildRightPokedexPanel();

            // 8. Toast Notification Bar
            BuildToastBar();
        }

        private void BuildTopTitleBanner()
        {
            var hdrRt = CreateRect("TopPokedexHeader", transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(540f, 66f));

            // pdx_header_wing.png fades on the LEFT and has the solid trapezoid seam on the RIGHT.
            // WingLeft: pivot=(1,1) at center (0,0), scale=(1,1,1) -> extends -260..0
            var wingL = CreateRect("WingLeft", hdrRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(1f, 1f), new Vector2(0f, 0f), new Vector2(260f, 58f));
            var wlImg = wingL.gameObject.AddComponent<Image>();
            wlImg.sprite = _getSprite("pdx_header_wing");
            wlImg.color = new Color(0.75f, 0.95f, 1f, 0.95f);
            wlImg.enabled = wlImg.sprite != null;

            // WingRight: pivot=(1,1) at center (0,0), scale=(-1,1,1) -> mirrors cleanly to 0..+260
            var wingR = CreateRect("WingRight", hdrRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(1f, 1f), new Vector2(0f, 0f), new Vector2(260f, 58f));
            var wrImg = wingR.gameObject.AddComponent<Image>();
            wrImg.sprite = _getSprite("pdx_header_wing");
            wrImg.color = new Color(0.75f, 0.95f, 1f, 0.95f);
            wrImg.enabled = wrImg.sprite != null;
            wingR.localScale = new Vector3(-1f, 1f, 1f);

            var logoRt = CreateRect("LogoPokedex", hdrRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -28f), new Vector2(188f, 44f));
            var logoImg = logoRt.gameObject.AddComponent<Image>();
            logoImg.sprite = _getSprite("pdx_logo_pokedex");
            logoImg.preserveAspect = true;
            logoImg.enabled = logoImg.sprite != null;
        }

        private void BuildPokemonInfoHeader()
        {
            var infoRt = CreateRect("PokemonInfoHeader", transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-280f, -52f), new Vector2(510f, 200f));

            for (int i = 0; i < 2; i++)
            {
                var eleRt = CreateRect($"ElementBadge_{i}", infoRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -6f - i * 42f), new Vector2(90f, 38f));
                var img = eleRt.gameObject.AddComponent<Image>();
                img.preserveAspect = true;
                _elementBadgeImgs[i] = img;
            }

            var plateRt = CreateRect("NamePlate", infoRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(118f, -12f), new Vector2(268f, 66f));
            var plateImg = plateRt.gameObject.AddComponent<Image>();
            plateImg.sprite = _getSprite("pdx_name_plate") ?? _spRightPanelBg;
            plateImg.type = Image.Type.Sliced;

            _txtPokemonName = CreateText("TxtPokemonName", plateRt, "Mega Venusaur", 24, FontStyle.Normal, TextAnchor.MiddleCenter, Color.white);
            Stretch(_txtPokemonName.rectTransform, 14f, 4f, -14f, -4f);

            _txtPokemonDesc = CreateText("TxtPokemonDesc", infoRt, "", 20, FontStyle.Normal, TextAnchor.UpperLeft, new Color(0.95f, 0.98f, 1f, 0.96f));
            _txtPokemonDesc.rectTransform.anchorMin = new Vector2(0f, 1f);
            _txtPokemonDesc.rectTransform.anchorMax = new Vector2(0f, 1f);
            _txtPokemonDesc.rectTransform.pivot = new Vector2(0f, 1f);
            _txtPokemonDesc.rectTransform.anchoredPosition = new Vector2(0f, -94f);
            _txtPokemonDesc.rectTransform.sizeDelta = new Vector2(490f, 96f);
            _txtPokemonDesc.lineSpacing = 1.08f;
            AddSoftShadow(_txtPokemonDesc.gameObject);
        }

        private void BuildBottomCenterInfoPanel()
        {
            var boxRt = CreateRect("BottomCenterInfoBox", transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-276f, 14f), new Vector2(372f, 258f));
            var boxImg = boxRt.gameObject.AddComponent<Image>();
            boxImg.sprite = _spInfoBoxBg;
            boxImg.type = Image.Type.Sliced;

            // Always shows 6-Axis Radar Hexagon + current Attribute Bonus (exact match to Images 1 & 6!)
            _panelAttrRadar = new GameObject("SubPanel_AttrRadar");
            _panelAttrRadar.transform.SetParent(boxRt, false);
            Stretch(_panelAttrRadar.AddComponent<RectTransform>(), 0f, 0f, 0f, 0f);

            var radarBgRt = CreateRect("RadarHexBg", _panelAttrRadar.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 15f), new Vector2(288f, 226f));
            var radarBgImg = radarBgRt.gameObject.AddComponent<Image>();
            radarBgImg.sprite = _getSprite("pdx_radar_bg");
            radarBgImg.preserveAspect = true;
            radarBgImg.enabled = radarBgImg.sprite != null;
            radarBgImg.raycastTarget = false;

            var polyGo = new GameObject("RadarPolygon");
            polyGo.transform.SetParent(radarBgRt, false);
            Stretch(polyGo.AddComponent<RectTransform>(), 0f, 0f, 0f, 0f);
            _radarGraphic = polyGo.AddComponent<PokedexRadarGraphic>();
            _radarGraphic.raycastTarget = false;

            _txtCurrentAttrBonus = CreateText("TxtCurrentAttrBonus", _panelAttrRadar.transform, "current Attribute Bonus:  P.ATK1.20%", 19, FontStyle.Normal, TextAnchor.MiddleCenter, Color.white);
            _txtCurrentAttrBonus.rectTransform.anchorMin = new Vector2(0f, 0f);
            _txtCurrentAttrBonus.rectTransform.anchorMax = new Vector2(1f, 0f);
            _txtCurrentAttrBonus.rectTransform.pivot = new Vector2(0.5f, 0f);
            _txtCurrentAttrBonus.rectTransform.anchoredPosition = new Vector2(0f, 4f);
            _txtCurrentAttrBonus.rectTransform.sizeDelta = new Vector2(0f, 34f);

            // Build the Full-Height Translucent Cyan Glass Left Drawer (Images 2, 3, 4, 5!)
            BuildLeftFullHeightDrawer();
        }

        private void BuildLeftFullHeightDrawer()
        {
            var drawerRt = CreateRect("LeftFullHeightDrawer", transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(72f, -106f), new Vector2(692f, 948f));
            _leftDrawerRoot = drawerRt.gameObject;
            var drImg = drawerRt.gameObject.AddComponent<Image>();
            drImg.sprite = _spRightPanelBg;
            drImg.type = Image.Type.Sliced;
            drImg.color = new Color(0.88f, 0.96f, 1f, 0.94f);

            // === PAGE 0: ATTRIBUTE & SKILLS (Reference Image 2) ===
            _drawerPageAttr = new GameObject("DrawerPage_Attribute");
            _drawerPageAttr.transform.SetParent(drawerRt, false);
            Stretch(_drawerPageAttr.AddComponent<RectTransform>(), 16f, 16f, -16f, -16f);

            var attrTitle = CreateText("AttrHeader", _drawerPageAttr.transform, "Attribute", 28, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            attrTitle.rectTransform.anchorMin = new Vector2(0f, 1f);
            attrTitle.rectTransform.anchorMax = new Vector2(1f, 1f);
            attrTitle.rectTransform.pivot = new Vector2(0.5f, 1f);
            attrTitle.rectTransform.anchoredPosition = new Vector2(0f, -6f);
            attrTitle.rectTransform.sizeDelta = new Vector2(0f, 44f);

            var statsBoxRt = CreateRect("BaseStatsWell", _drawerPageAttr.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -56f), new Vector2(0f, 164f));
            var sbImg = statsBoxRt.gameObject.AddComponent<Image>();
            sbImg.sprite = _spRightWellBg;
            sbImg.type = Image.Type.Sliced;

            string[] statLabels = { "HP:", "Speed:", "SP. ATK:", "SP. DEF:", "P. ATK:", "P. DEF:" };
            for (int i = 0; i < 6; i++)
            {
                int row = i / 2;
                int col = i % 2;
                float xPos = col == 0 ? 54f : 352f;
                float yPos = -18f - row * 46f;
                var lbl = CreateText($"StatLbl_{i}", statsBoxRt, statLabels[i], 23, FontStyle.Normal, TextAnchor.MiddleLeft, new Color(0.86f, 0.95f, 1f));
                lbl.rectTransform.anchorMin = new Vector2(0f, 1f);
                lbl.rectTransform.anchorMax = new Vector2(0f, 1f);
                lbl.rectTransform.pivot = new Vector2(0f, 1f);
                lbl.rectTransform.anchoredPosition = new Vector2(xPos, yPos);
                lbl.rectTransform.sizeDelta = new Vector2(126f, 38f);

                var val = CreateText($"StatVal_{i}", statsBoxRt, "164", 27, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white);
                val.rectTransform.anchorMin = new Vector2(0f, 1f);
                val.rectTransform.anchorMax = new Vector2(0f, 1f);
                val.rectTransform.pivot = new Vector2(0f, 1f);
                val.rectTransform.anchoredPosition = new Vector2(xPos + 122f, yPos);
                val.rectTransform.sizeDelta = new Vector2(120f, 38f);
                _attrStatTexts[i] = val;
            }

            var skillHeader = CreateText("SkillHeader", _drawerPageAttr.transform, "Skill", 30, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            skillHeader.rectTransform.anchorMin = new Vector2(0f, 1f);
            skillHeader.rectTransform.anchorMax = new Vector2(1f, 1f);
            skillHeader.rectTransform.pivot = new Vector2(0.5f, 1f);
            skillHeader.rectTransform.anchoredPosition = new Vector2(0f, -234f);
            skillHeader.rectTransform.sizeDelta = new Vector2(0f, 44f);

            var rSkillLbl = CreateText("RSkillBadge", _drawerPageAttr.transform, "R Skill ▸", 22, FontStyle.BoldAndItalic, TextAnchor.MiddleLeft, new Color(1f, 0.72f, 0.95f));
            rSkillLbl.rectTransform.anchorMin = new Vector2(0f, 1f);
            rSkillLbl.rectTransform.anchorMax = new Vector2(0f, 1f);
            rSkillLbl.rectTransform.pivot = new Vector2(0f, 1f);
            rSkillLbl.rectTransform.anchoredPosition = new Vector2(20f, -236f);
            rSkillLbl.rectTransform.sizeDelta = new Vector2(128f, 40f);

            var topSkillWell = CreateRect("TopSkillsWell", _drawerPageAttr.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -286f), new Vector2(0f, 124f));
            var tswImg = topSkillWell.gameObject.AddComponent<Image>();
            tswImg.sprite = _spRightWellBg;
            tswImg.type = Image.Type.Sliced;

            for (int i = 0; i < 5; i++)
                _attrTopSkillIcons[i] = CreateSkillIconSlot(topSkillWell, 84f + i * 102f, -15f, i);

            // Sub-tabs: "Skill" | "Ability"
            var subSkillRt = CreateRect("BtnSubSkill", _drawerPageAttr.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -430f), new Vector2(154f, 54f));
            _btnSubSkillImg = subSkillRt.gameObject.AddComponent<Image>();
            _btnSubSkillImg.color = new Color(0.18f, 0.78f, 0.92f, 0.96f);
            subSkillRt.gameObject.AddComponent<Button>().onClick.AddListener(() => { _attrSkillSubTab = 0; RefreshAttributeSkillIcons(); });
            Stretch(CreateText("Lbl", subSkillRt, "Skill", 22, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white).rectTransform, 0f, 0f, 0f, 0f);

            var subAbilRt = CreateRect("BtnSubAbility", _drawerPageAttr.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(180f, -430f), new Vector2(154f, 54f));
            _btnSubAbilityImg = subAbilRt.gameObject.AddComponent<Image>();
            _btnSubAbilityImg.color = new Color(0.08f, 0.36f, 0.48f, 0.92f);
            subAbilRt.gameObject.AddComponent<Button>().onClick.AddListener(() => { _attrSkillSubTab = 1; RefreshAttributeSkillIcons(); });
            Stretch(CreateText("Lbl", subAbilRt, "Ability", 22, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white).rectTransform, 0f, 0f, 0f, 0f);

            var botSkillWell = CreateRect("BotSkillsWell", _drawerPageAttr.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -488f), new Vector2(0f, 124f));
            var bswImg = botSkillWell.gameObject.AddComponent<Image>();
            bswImg.sprite = _spRightWellBg;
            bswImg.type = Image.Type.Sliced;

            for (int i = 0; i < 5; i++)
                _attrBotSkillIcons[i] = CreateSkillIconSlot(botSkillWell, 84f + i * 102f, -15f, i + 5);

            var rightTri = CreateText("ArrowNext", botSkillWell, "▸", 32, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.45f, 0.96f, 1f));
            rightTri.rectTransform.anchorMin = new Vector2(1f, 0.5f);
            rightTri.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            rightTri.rectTransform.pivot = new Vector2(1f, 0.5f);
            rightTri.rectTransform.anchoredPosition = new Vector2(-12f, 0f);
            rightTri.rectTransform.sizeDelta = new Vector2(36f, 48f);

            // === PAGE 1: BASIC RELATIONSHIP & ADVANCED BONDING (Reference Image 3) ===
            _drawerPageBond = new GameObject("DrawerPage_Bonding");
            _drawerPageBond.transform.SetParent(drawerRt, false);
            Stretch(_drawerPageBond.AddComponent<RectTransform>(), 16f, 16f, -16f, -16f);

            var relHdr1 = CreateText("BasicRelHeader", _drawerPageBond.transform, "Basic Relationship", 28, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            relHdr1.rectTransform.anchorMin = new Vector2(0f, 1f);
            relHdr1.rectTransform.anchorMax = new Vector2(1f, 1f);
            relHdr1.rectTransform.pivot = new Vector2(0.5f, 1f);
            relHdr1.rectTransform.anchoredPosition = new Vector2(0f, -6f);
            relHdr1.rectTransform.sizeDelta = new Vector2(0f, 44f);

            _basicRelGrid = CreateRect("BasicRelGrid", _drawerPageBond.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -58f), new Vector2(0f, 260f));

            var relHdr2 = CreateText("AdvBondHeader", _drawerPageBond.transform, "Advanced Bonding", 28, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            relHdr2.rectTransform.anchorMin = new Vector2(0f, 1f);
            relHdr2.rectTransform.anchorMax = new Vector2(1f, 1f);
            relHdr2.rectTransform.pivot = new Vector2(0.5f, 1f);
            relHdr2.rectTransform.anchoredPosition = new Vector2(0f, -334f);
            relHdr2.rectTransform.sizeDelta = new Vector2(0f, 44f);

            _advBondGrid = CreateRect("AdvBondGrid", _drawerPageBond.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -388f), new Vector2(0f, 420f));

            // === PAGE 2: ACQUISITION SOURCE (Reference Image 4) ===
            _drawerPageAcq = new GameObject("DrawerPage_Acquisition");
            _drawerPageAcq.transform.SetParent(drawerRt, false);
            Stretch(_drawerPageAcq.AddComponent<RectTransform>(), 16f, 16f, -16f, -16f);

            var acqHdr = CreateText("AcqHeader", _drawerPageAcq.transform, "Acquisition Source", 28, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            acqHdr.rectTransform.anchorMin = new Vector2(0f, 1f);
            acqHdr.rectTransform.anchorMax = new Vector2(1f, 1f);
            acqHdr.rectTransform.pivot = new Vector2(0.5f, 1f);
            acqHdr.rectTransform.anchoredPosition = new Vector2(0f, -8f);
            acqHdr.rectTransform.sizeDelta = new Vector2(0f, 44f);

            var acqCardRt = CreateRect("AcqSourceCard", _drawerPageAcq.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(-4f, -68f), new Vector2(-16f, 164f));
            var acqCardImg = acqCardRt.gameObject.AddComponent<Image>();
            acqCardImg.sprite = _spRightWellBg;
            acqCardImg.type = Image.Type.Sliced;

            var acqIconFrame = CreateRect("AcqIconFrame", acqCardRt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(114f, 114f));
            var acqFrImg = acqIconFrame.gameObject.AddComponent<Image>();
            acqFrImg.sprite = _getSprite("pdx_frame_gold") ?? _spInfoBoxBg;
            var acqPortGo = new GameObject("Icon");
            acqPortGo.transform.SetParent(acqIconFrame, false);
            Stretch(acqPortGo.AddComponent<RectTransform>(), 6f, 6f, -6f, -6f);
            _acqSourceIconImg = acqPortGo.AddComponent<Image>();
            _acqSourceIconImg.preserveAspect = true;

            _txtAcqSourceTitle = CreateText("AcqTitle", acqCardRt, "Evolve", 24, FontStyle.Bold, TextAnchor.UpperLeft, Color.white);
            _txtAcqSourceTitle.rectTransform.anchorMin = new Vector2(0f, 1f);
            _txtAcqSourceTitle.rectTransform.anchorMax = new Vector2(1f, 1f);
            _txtAcqSourceTitle.rectTransform.pivot = new Vector2(0f, 1f);
            _txtAcqSourceTitle.rectTransform.anchoredPosition = new Vector2(152f, -24f);
            _txtAcqSourceTitle.rectTransform.sizeDelta = new Vector2(-170f, 36f);

            _txtAcqSourceBody = CreateText("AcqBody", acqCardRt, "Evolve requires...", 20, FontStyle.Normal, TextAnchor.UpperLeft, new Color(0.88f, 0.96f, 1f));
            _txtAcqSourceBody.rectTransform.anchorMin = new Vector2(0f, 1f);
            _txtAcqSourceBody.rectTransform.anchorMax = new Vector2(1f, 1f);
            _txtAcqSourceBody.rectTransform.pivot = new Vector2(0f, 1f);
            _txtAcqSourceBody.rectTransform.anchoredPosition = new Vector2(152f, -66f);
            _txtAcqSourceBody.rectTransform.sizeDelta = new Vector2(-170f, 84f);

            var colBtnRt = CreateRect("BtnCollectInSource", _drawerPageAcq.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(260f, 54f));
            var colBtnImg = colBtnRt.gameObject.AddComponent<Image>();
            colBtnImg.sprite = _getSprite("pdx_tab_wide_gold") ?? _spRightPanelBg;
            colBtnRt.gameObject.AddComponent<Button>().onClick.AddListener(ToggleSelectedCollected);
            _txtCollectBtnLabel = CreateText("Label", colBtnRt, "Activate in PokéDex", 21, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.14f, 0.08f, 0.02f));
            Stretch(_txtCollectBtnLabel.rectTransform, 6f, 2f, -6f, -2f);

            // === PAGE 3: COMMENT STREAM (Reference Image 5) ===
            _drawerPageComment = new GameObject("DrawerPage_Comments");
            _drawerPageComment.transform.SetParent(drawerRt, false);
            Stretch(_drawerPageComment.AddComponent<RectTransform>(), 16f, 16f, -16f, -16f);

            var cmtHdr = CreateText("CommentHeader", _drawerPageComment.transform, "Comment Stream", 28, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            cmtHdr.rectTransform.anchorMin = new Vector2(0f, 1f);
            cmtHdr.rectTransform.anchorMax = new Vector2(1f, 1f);
            cmtHdr.rectTransform.pivot = new Vector2(0.5f, 1f);
            cmtHdr.rectTransform.anchoredPosition = new Vector2(0f, -6f);
            cmtHdr.rectTransform.sizeDelta = new Vector2(0f, 44f);

            var cmtWellRt = CreateRect("CommentListWell", _drawerPageComment.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -58f), new Vector2(-12f, 650f));
            var cwImg = cmtWellRt.gameObject.AddComponent<Image>();
            cwImg.sprite = _spRightWellBg;
            cwImg.type = Image.Type.Sliced;

            _txtCommentBody = CreateText("CommentListTxt", cmtWellRt, "", 20, FontStyle.Normal, TextAnchor.UpperLeft, new Color(0.92f, 0.97f, 1f));
            Stretch(_txtCommentBody.rectTransform, 16f, 14f, -16f, -14f);
            _txtCommentBody.lineSpacing = 1.25f;

            var inputWellRt = CreateRect("CommentInputWell", _drawerPageComment.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 84f), new Vector2(-12f, 52f));
            var iwImg = inputWellRt.gameObject.AddComponent<Image>();
            iwImg.sprite = _spRightWellBg;
            iwImg.type = Image.Type.Sliced;

            var phTxt = CreateText("Placeholder", inputWellRt, "Enter comment...", 19, FontStyle.Italic, TextAnchor.MiddleLeft, new Color(0.60f, 0.78f, 0.88f, 0.65f));
            Stretch(phTxt.rectTransform, 14f, 4f, -14f, -4f);
            var inTxt = CreateText("Text", inputWellRt, "", 20, FontStyle.Normal, TextAnchor.MiddleLeft, Color.white);
            Stretch(inTxt.rectTransform, 14f, 4f, -14f, -4f);
            _commentInput = inputWellRt.gameObject.AddComponent<InputField>();
            _commentInput.textComponent = inTxt;
            _commentInput.placeholder = phTxt;

            // Bottom-left "Comment Stream" Toggle + Bottom-right "Send" Button (matching Image 5!)
            var toggleRt = CreateRect("BtnToggleCommentStream", _drawerPageComment.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(8f, 12f), new Vector2(180f, 58f));
            var togImg = toggleRt.gameObject.AddComponent<Image>();
            togImg.sprite = _spInfoBoxBg;
            togImg.type = Image.Type.Sliced;
            toggleRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                _commentStreamEnabled = !_commentStreamEnabled;
                if (_txtCommentToggleStatus != null)
                    _txtCommentToggleStatus.text = _commentStreamEnabled ? "Comment\nStream  ON" : "Comment\nStream  OFF";
            });
            _txtCommentToggleStatus = CreateText("Lbl", toggleRt, "Comment\nStream  ON", 17, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            Stretch(_txtCommentToggleStatus.rectTransform, 8f, 4f, -8f, -4f);

            var sendRt = CreateRect("BtnSendComment", _drawerPageComment.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-8f, 12f), new Vector2(204f, 58f));
            var sendImg = sendRt.gameObject.AddComponent<Image>();
            sendImg.sprite = Resources.Load<Sprite>("GameData/ProfileStage/profile_tab_bg") ?? _getSprite("pdx_tab_wide_blue") ?? _spRightPanelBg;
            sendRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                if (_commentInput != null && !string.IsNullOrWhiteSpace(_commentInput.text))
                {
                    _userComments.Insert(0, $"AshKetchum: \"{_commentInput.text.Trim()}\"");
                    _commentInput.text = "";
                    RefreshLeftTabPanels();
                }
            });
            var sendLbl = CreateText("Lbl", sendRt, "Send", 24, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            Stretch(sendLbl.rectTransform, 0f, 0f, 0f, 0f);

            _leftDrawerRoot.SetActive(false);
        }

        private Image CreateSkillIconSlot(RectTransform parent, float x, float y, int seedIdx)
        {
            var slotRt = CreateRect($"SkillSlot_{seedIdx}", parent, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, y), new Vector2(92f, 92f));
            var frImg = slotRt.gameObject.AddComponent<Image>();
            frImg.sprite = _getSprite(seedIdx % 2 == 0 ? "pdx_frame_gold" : "pdx_frame_zi") ?? _spInfoBoxBg;
            var icGo = new GameObject("Icon");
            icGo.transform.SetParent(slotRt, false);
            Stretch(icGo.AddComponent<RectTransform>(), 6f, 6f, -6f, -6f);
            var icImg = icGo.AddComponent<Image>();
            icImg.preserveAspect = true;
            return icImg;
        }

        private void BuildLeftVerticalTabColumn()
        {
            // Centered pivot (0.5, 0.5) so flipping localScale.x = -1 flips the arrow IN PLACE (never off-screen!)
            _collapseBtnRt = CreateRect("BtnCollapseLeftTabs", transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(34f, -142f), new Vector2(68f, 64f));
            var colImg = _collapseBtnRt.gameObject.AddComponent<Image>();
            colImg.sprite = _getSprite("pdx_btn_collapse");
            colImg.preserveAspect = true;
            colImg.enabled = colImg.sprite != null;
            _collapseBtnRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                if (_leftDrawerOpen)
                {
                    _leftDrawerOpen = false;
                    _leftTab = -1;
                }
                else
                {
                    _leftDrawerOpen = true;
                    _leftTab = 0;
                }
                RefreshLeftTabPanels();
            });

            for (int i = 0; i < 4; i++)
            {
                int captured = i;
                // pdx_tab_blue.png has ~10px transparent left padding; offset x = -10px so visible tab sits flush at x = 0
                var tabRt = CreateRect($"LeftTab_{i}", transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(-10f, -190f - i * 164f), new Vector2(80f, 154f));
                _leftTabGos[i] = tabRt.gameObject;
                var tImg = tabRt.gameObject.AddComponent<Image>();
                tImg.sprite = _getSprite("pdx_tab_blue") ?? _spRightPanelBg;
                tImg.type = Image.Type.Sliced;
                _leftTabImgs[i] = tImg;

                tabRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    if (_leftDrawerOpen && _leftTab == captured)
                    {
                        _leftDrawerOpen = false;
                        _leftTab = -1;
                    }
                    else
                    {
                        _leftDrawerOpen = true;
                        _leftTab = captured;
                    }
                    RefreshLeftTabPanels();
                });

                var lbl = CreateText("Label", tabRt, LeftTabLabels[i], 18, FontStyle.Normal, TextAnchor.MiddleLeft, Color.white);
                Stretch(lbl.rectTransform, 20f, 6f, -8f, -6f);
                lbl.lineSpacing = 0.90f;
            }

            // Bottom-left Yellow Pokéball Button fully visible inside screen
            var ballRt = CreateRect("BtnLeftPokeball", transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(6f, 14f), new Vector2(80f, 80f));
            var ballImg = ballRt.gameObject.AddComponent<Image>();
            ballImg.sprite = _getSprite("pdx_btn_pokeball_gold");
            ballImg.preserveAspect = true;
            ballImg.enabled = ballImg.sprite != null;
            ballRt.gameObject.AddComponent<Button>().onClick.AddListener(ToggleSelectedCollected);
        }

        private void BuildRightPokedexPanel()
        {
            var panelRt = CreateRect("RightPokedexFrame", transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-72f, -34f), new Vector2(556f, 886f));
            var panelImg = panelRt.gameObject.AddComponent<Image>();
            panelImg.sprite = _spRightPanelBg;
            panelImg.type = Image.Type.Sliced;

            // Far-Right Vertical Mode Tabs: "Monster" & "Dynamax"
            string[] modeLabels = { "Mo\nnst\ner", "Dy\nna\nma\nx" };
            for (int i = 0; i < 2; i++)
            {
                int captured = i;
                var mRt = CreateRect($"ModeTab_{i}", panelRt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(-2f, -84f - i * 170f), new Vector2(62f, 154f));
                var mImg = mRt.gameObject.AddComponent<Image>();
                mImg.sprite = _getSprite(i == 0 ? "pdx_tab_gold" : "pdx_tab_blue") ?? _spRightPanelBg;
                mImg.type = Image.Type.Sliced;
                _rightModeTabImgs[i] = mImg;

                mRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    if (_modeTab == captured) return;
                    _modeTab = captured;
                    RefreshRightModeTabs();
                    RebuildFilteredRows(true);
                });

                var lbl = CreateText("Label", mRt, modeLabels[i], 19, FontStyle.Normal, TextAnchor.MiddleLeft, i == 0 ? new Color(0.98f, 0.96f, 0.90f) : Color.white);
                Stretch(lbl.rectTransform, 10f, 6f, -6f, -6f);
                lbl.lineSpacing = 0.92f;
                _rightModeTabLbls[i] = lbl;
            }

            // Top Filter Area — Monster Mode Header
            _monsterFilterHeaderGo = new GameObject("MonsterFilterHeader");
            _monsterFilterHeaderGo.transform.SetParent(panelRt, false);
            var mfRt = _monsterFilterHeaderGo.AddComponent<RectTransform>();
            mfRt.anchorMin = new Vector2(0f, 1f);
            mfRt.anchorMax = new Vector2(1f, 1f);
            mfRt.pivot = new Vector2(0.5f, 1f);
            mfRt.anchoredPosition = Vector2.zero;
            mfRt.sizeDelta = new Vector2(0f, 136f);

            var lblRarity = CreateText("LblRarityRanking", mfRt, "Rarity Ranking", 19, FontStyle.Normal, TextAnchor.MiddleLeft, Color.white);
            lblRarity.rectTransform.anchorMin = new Vector2(0f, 1f);
            lblRarity.rectTransform.anchorMax = new Vector2(0f, 1f);
            lblRarity.rectTransform.pivot = new Vector2(0f, 1f);
            lblRarity.rectTransform.anchoredPosition = new Vector2(68f, -26f);
            lblRarity.rectTransform.sizeDelta = new Vector2(140f, 36f);

            var chkRarityRt = CreateRect("BtnChkRarity", mfRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(214f, -24f), new Vector2(40f, 40f));
            chkRarityRt.gameObject.AddComponent<Image>().sprite = _getSprite("pdx_checkbox_bg") ?? _spRightWellBg;
            _chkRarityTick = CreateCheckboxTick(chkRarityRt);
            _chkRarityTick.SetActive(_rarityRanking);
            chkRarityRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                _rarityRanking = !_rarityRanking;
                _chkRarityTick.SetActive(_rarityRanking);
                RebuildFilteredRows(true);
            });

            var lblSortElem = CreateText("LblSortElements", mfRt, "Sort elements", 19, FontStyle.Normal, TextAnchor.MiddleLeft, Color.white);
            lblSortElem.rectTransform.anchorMin = new Vector2(0f, 1f);
            lblSortElem.rectTransform.anchorMax = new Vector2(0f, 1f);
            lblSortElem.rectTransform.pivot = new Vector2(0f, 1f);
            lblSortElem.rectTransform.anchoredPosition = new Vector2(36f, -84f);
            lblSortElem.rectTransform.sizeDelta = new Vector2(130f, 38f);

            // Element Filter Pill + Cyan [▴] Arrow Button
            var elemPillRt = CreateRect("BtnSortElementPill", mfRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(170f, -84f), new Vector2(128f, 40f));
            var elemPillImg = elemPillRt.gameObject.AddComponent<Image>();
            elemPillImg.sprite = _spRightWellBg;
            elemPillImg.type = Image.Type.Sliced;
            elemPillRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                if (_elementPopup != null)
                    _elementPopup.SetActive(!_elementPopup.activeSelf);
            });

            _txtSortElementVal = CreateText("TxtElemFilter", elemPillRt, "", 16, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.65f, 0.96f, 1f));
            Stretch(_txtSortElementVal.rectTransform, 6f, 2f, -42f, -2f);

            var arrowRt = CreateRect("ArrowBtn", elemPillRt, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-1f, 0f), new Vector2(38f, 38f));
            var arrowImg = arrowRt.gameObject.AddComponent<Image>();
            arrowImg.sprite = _getSprite("pdx_btn_arrow_up");
            arrowImg.preserveAspect = true;
            arrowImg.enabled = arrowImg.sprite != null;

            var lblEvo = CreateText("LblEvolutionRanking", mfRt, "Evolution Ranking", 19, FontStyle.Normal, TextAnchor.MiddleLeft, Color.white);
            lblEvo.rectTransform.anchorMin = new Vector2(0f, 1f);
            lblEvo.rectTransform.anchorMax = new Vector2(0f, 1f);
            lblEvo.rectTransform.pivot = new Vector2(0f, 1f);
            lblEvo.rectTransform.anchoredPosition = new Vector2(308f, -84f);
            lblEvo.rectTransform.sizeDelta = new Vector2(166f, 38f);

            var chkEvoRt = CreateRect("BtnChkEvo", mfRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(476f, -84f), new Vector2(40f, 40f));
            chkEvoRt.gameObject.AddComponent<Image>().sprite = _getSprite("pdx_checkbox_bg") ?? _spRightWellBg;
            _chkEvoTick = CreateCheckboxTick(chkEvoRt);
            _chkEvoTick.SetActive(_evolutionRanking);
            chkEvoRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                _evolutionRanking = !_evolutionRanking;
                _chkEvoTick.SetActive(_evolutionRanking);
                RebuildFilteredRows(true);
            });

            // Top Filter Area — Dynamax Mode Header (Reference Image 6)
            _dynamaxFilterHeaderGo = new GameObject("DynamaxFilterHeader");
            _dynamaxFilterHeaderGo.transform.SetParent(panelRt, false);
            var dfRt = _dynamaxFilterHeaderGo.AddComponent<RectTransform>();
            dfRt.anchorMin = new Vector2(0f, 1f);
            dfRt.anchorMax = new Vector2(1f, 1f);
            dfRt.pivot = new Vector2(0.5f, 1f);
            dfRt.anchoredPosition = Vector2.zero;
            dfRt.sizeDelta = new Vector2(0f, 136f);

            // '?' Help Button
            var helpRt = CreateRect("BtnDynamaxHelp", dfRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -20f), new Vector2(46f, 46f));
            var helpImg = helpRt.gameObject.AddComponent<Image>();
            helpImg.sprite = _getSprite("pdx_btn_collapse") ?? _spRightWellBg;
            helpImg.color = new Color(0.28f, 0.84f, 1f, 0.96f);
            helpRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                ShowToast("Activate Dynamax & Alliance combinations to unlock bonus team stats!"));
            var helpTxt = CreateText("TxtQ", helpRt, "?", 28, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            Stretch(helpTxt.rectTransform, 0f, 0f, 0f, 0f);
            AddSoftShadow(helpTxt.gameObject);

            // "Dynamax combination" Tab (Gold when active)
            var dynTabRt = CreateRect("BtnDynCombo", dfRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(84f, -18f), new Vector2(214f, 52f));
            _btnDynComboImg = dynTabRt.gameObject.AddComponent<Image>();
            _btnDynComboImg.sprite = _getSprite("pdx_tab_wide_gold") ?? _spRightPanelBg;
            _btnDynComboImg.type = Image.Type.Sliced;
            dynTabRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                if (_dynamaxSubTab == 0) return;
                _dynamaxSubTab = 0;
                RefreshRightModeTabs();
                RebuildFilteredRows(true);
            });
            var dynTabLbl = CreateText("Lbl", dynTabRt, "Dynamax combination", 17, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            Stretch(dynTabLbl.rectTransform, 6f, 2f, -6f, -2f);
            AddSoftShadow(dynTabLbl.gameObject);

            // "Alliance combination" Tab (Cyan/Blue when inactive)
            var allTabRt = CreateRect("BtnAllCombo", dfRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(310f, -18f), new Vector2(214f, 52f));
            _btnAllComboImg = allTabRt.gameObject.AddComponent<Image>();
            _btnAllComboImg.sprite = _getSprite("pdx_tab_wide_blue") ?? _spRightPanelBg;
            _btnAllComboImg.type = Image.Type.Sliced;
            allTabRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                if (_dynamaxSubTab == 1) return;
                _dynamaxSubTab = 1;
                RefreshRightModeTabs();
                RebuildFilteredRows(true);
            });
            var allTabLbl = CreateText("Lbl", allTabRt, "Alliance combination", 17, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            Stretch(allTabLbl.rectTransform, 6f, 2f, -6f, -2f);
            AddSoftShadow(allTabLbl.gameObject);

            // Section Banner ("Unlimited Oath") with purple Dynamax emblem
            var dynSecRt = CreateRect("DynamaxSectionBar", dfRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -82f), new Vector2(506f, 44f));
            var dynSecBg = dynSecRt.gameObject.AddComponent<Image>();
            dynSecBg.sprite = _getSprite("pdx_section_bar") ?? _getSprite("pdx_section_banner") ?? _spRightWellBg;
            dynSecBg.color = new Color(0.28f, 0.85f, 1f, 0.92f);

            var dynBadgeRt = CreateRect("DynamaxEmblem", dynSecRt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(36f, 36f));
            var dynBadgeImg = dynBadgeRt.gameObject.AddComponent<Image>();
            dynBadgeImg.sprite = _getSprite("pdx_badge_dynamax");
            dynBadgeImg.preserveAspect = true;
            dynBadgeImg.enabled = dynBadgeImg.sprite != null;

            _txtDynSectionTitle = CreateText("TxtDynSection", dynSecRt, "Unlimited Oath", 22, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            Stretch(_txtDynSectionTitle.rectTransform, 48f, 2f, -48f, -2f);
            AddSoftShadow(_txtDynSectionTitle.gameObject);

            _dynamaxFilterHeaderGo.SetActive(false);

            // Inner Dark Well for 5-Column Scrollable Grid
            var wellRt = CreateRect("GridScrollWell", panelRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -138f), new Vector2(516f, 578f));
            var wellImg = wellRt.gameObject.AddComponent<Image>();
            wellImg.sprite = _spRightWellBg;
            wellImg.type = Image.Type.Sliced;

            var viewportRt = CreateRect("Viewport", wellRt, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Stretch(viewportRt, 6f, 6f, -6f, -6f);
            viewportRt.gameObject.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0.01f);
            viewportRt.gameObject.AddComponent<Mask>().showMaskGraphic = false;

            var contentRt = CreateRect("Content", viewportRt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 100f));
            _gridContent = contentRt;

            _gridScrollRect = wellRt.gameObject.AddComponent<ScrollRect>();
            _gridScrollRect.viewport = viewportRt;
            _gridScrollRect.content = contentRt;
            _gridScrollRect.horizontal = false;
            _gridScrollRect.vertical = true;
            _gridScrollRect.movementType = ScrollRect.MovementType.Clamped;
            _gridScrollRect.scrollSensitivity = 42f;
            _gridScrollRect.onValueChanged.AddListener((_) => UpdateVisiblePool());

            // Bottom Collection Attribute Summary Footer
            BuildRightFooterSummary(panelRt);

            // Element Filter Dropdown Popup (on top of scroll well)
            BuildElementFilterPopup(panelRt);
        }

        private GameObject CreateCheckboxTick(RectTransform parent)
        {
            var go = new GameObject("Tick");
            go.transform.SetParent(parent, false);
            Stretch(go.AddComponent<RectTransform>(), 3f, 4f, -3f, -4f);
            var img = go.AddComponent<Image>();
            img.sprite = _getSprite("pdx_checkbox_tick");
            img.preserveAspect = true;
            img.raycastTarget = false;
            return go;
        }

        private void BuildRightFooterSummary(RectTransform panelRt)
        {
            var footerRt = CreateRect("RightFooterBonus", panelRt, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(-36f, 148f));

            var bicepRt = CreateRect("BicepIcon", footerRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -8f), new Vector2(88f, 88f));
            var bicepImg = bicepRt.gameObject.AddComponent<Image>();
            bicepImg.sprite = _getSprite("pdx_icon_attr_bicep");
            bicepImg.preserveAspect = true;
            bicepImg.enabled = bicepImg.sprite != null;

            var attrLbl = CreateText("TxtAttrFooter", footerRt, "Attribute", 22, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(1f, 0.72f, 0.14f));
            attrLbl.rectTransform.anchorMin = new Vector2(0f, 0f);
            attrLbl.rectTransform.anchorMax = new Vector2(0f, 0f);
            attrLbl.rectTransform.pivot = new Vector2(0f, 0f);
            attrLbl.rectTransform.anchoredPosition = new Vector2(4f, 18f);
            attrLbl.rectTransform.sizeDelta = new Vector2(114f, 34f);

            Color[] colPalette =
            {
                new Color(1.0f, 0.62f, 0.22f), // HP
                new Color(0.28f, 0.92f, 0.48f), // ATK
                new Color(0.94f, 0.97f, 1.0f), // SP.ATK
                new Color(1.0f, 0.62f, 0.22f), // SPD
                new Color(0.28f, 0.92f, 0.48f), // DEF
                new Color(0.94f, 0.97f, 1.0f), // SP.DEF
            };

            for (int i = 0; i < 6; i++)
            {
                int row = i / 3;
                int col = i % 3;
                var bt = CreateText($"BonusStat_{i}", footerRt, "", 16, FontStyle.Normal, TextAnchor.MiddleLeft, colPalette[i]);
                bt.rectTransform.anchorMin = new Vector2(0f, 1f);
                bt.rectTransform.anchorMax = new Vector2(0f, 1f);
                bt.rectTransform.pivot = new Vector2(0f, 1f);
                bt.rectTransform.anchoredPosition = new Vector2(130f + col * 132f, -18f - row * 36f);
                bt.rectTransform.sizeDelta = new Vector2(130f, 30f);
                _footerBonusTexts[i] = bt;
            }

            _txtCollectedCount = CreateText("TxtCollectedCount", footerRt, "Collected:25Only", 24, FontStyle.Normal, TextAnchor.MiddleLeft, Color.white);
            _txtCollectedCount.rectTransform.anchorMin = new Vector2(0f, 0f);
            _txtCollectedCount.rectTransform.anchorMax = new Vector2(1f, 0f);
            _txtCollectedCount.rectTransform.pivot = new Vector2(0f, 0f);
            _txtCollectedCount.rectTransform.anchoredPosition = new Vector2(124f, 14f);
            _txtCollectedCount.rectTransform.sizeDelta = new Vector2(-132f, 38f);
        }

        private void BuildElementFilterPopup(RectTransform panelRt)
        {
            _elementPopup = new GameObject("ElementFilterPopup");
            _elementPopup.transform.SetParent(panelRt, false);
            var rt = _elementPopup.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(36f, -128f);
            rt.sizeDelta = new Vector2(468f, 232f);

            var bg = _elementPopup.AddComponent<Image>();
            bg.sprite = _spRightPanelBg;
            bg.type = Image.Type.Sliced;

            for (int i = 0; i < ElementFilterOptions.Length; i++)
            {
                var opt = ElementFilterOptions[i];
                int col = i % 4;
                int row = i / 4;
                var bRt = CreateRect($"Opt_{opt.key}", rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f + col * 110f, -14f - row * 42f), new Vector2(102f, 36f));
                var bImg = bRt.gameObject.AddComponent<Image>();
                if (opt.key == "ALL")
                {
                    bImg.color = new Color(0.12f, 0.45f, 0.65f, 0.96f);
                    var lbl = CreateText("Lbl", bRt, "All Types", 15, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
                    Stretch(lbl.rectTransform, 2f, 2f, -2f, -2f);
                }
                else
                {
                    var sp = _getSprite($"pdx_ele_{opt.key}");
                    if (sp != null)
                    {
                        bImg.sprite = sp;
                        bImg.preserveAspect = true;
                    }
                    else
                    {
                        bImg.color = new Color(0.15f, 0.40f, 0.58f, 0.96f);
                        var lbl = CreateText("Lbl", bRt, opt.label, 14, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
                        Stretch(lbl.rectTransform, 2f, 2f, -2f, -2f);
                    }
                }

                string capturedKey = opt.key;
                string capturedLbl = opt.label;
                bRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    _elementFilter = capturedKey;
                    _txtSortElementVal.text = capturedKey == "ALL" ? "" : capturedLbl;
                    _elementPopup.SetActive(false);
                    RebuildFilteredRows(true);
                });
            }

            _elementPopup.SetActive(false);
        }

        private void BuildToastBar()
        {
            _toastGo = new GameObject("PokedexToast");
            _toastGo.transform.SetParent(transform, false);
            var rt = _toastGo.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -72f);
            rt.sizeDelta = new Vector2(520f, 44f);
            _toastGo.AddComponent<Image>().color = new Color(0.02f, 0.14f, 0.24f, 0.92f);
            _toastText = CreateText("TxtToast", rt, "", 18, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.60f, 0.98f, 0.85f));
            Stretch(_toastText.rectTransform, 12f, 4f, -12f, -4f);
            _toastGo.SetActive(false);
        }

        private void ShowToast(string msg)
        {
            if (_toastGo == null || _toastText == null) return;
            _toastText.text = msg;
            _toastGo.SetActive(true);
            _toastHideTime = Time.unscaledTime + 2.6f;
        }

        // =========================================================================
        // FILTERING, SORTING & VIRTUALIZED 5-COLUMN GRID POPULATION
        // =========================================================================
        private void RefreshRightModeTabs()
        {
            for (int i = 0; i < 2; i++)
            {
                bool active = (i == _modeTab);
                if (_rightModeTabImgs[i] != null)
                    _rightModeTabImgs[i].sprite = _getSprite(active ? "pdx_tab_gold" : "pdx_tab_blue");
                if (_rightModeTabLbls[i] != null)
                    _rightModeTabLbls[i].color = active ? new Color(1f, 0.97f, 0.88f) : Color.white;
            }

            if (_monsterFilterHeaderGo != null)
                _monsterFilterHeaderGo.SetActive(_modeTab == 0);
            if (_dynamaxFilterHeaderGo != null)
                _dynamaxFilterHeaderGo.SetActive(_modeTab == 1);
            if (_elementPopup != null && _modeTab != 0)
                _elementPopup.SetActive(false);

            if (_btnDynComboImg != null)
                _btnDynComboImg.sprite = _getSprite(_dynamaxSubTab == 0 ? "pdx_tab_wide_gold" : "pdx_tab_wide_blue") ?? _spRightPanelBg;
            if (_btnAllComboImg != null)
                _btnAllComboImg.sprite = _getSprite(_dynamaxSubTab == 1 ? "pdx_tab_wide_gold" : "pdx_tab_wide_blue") ?? _spRightPanelBg;
            if (_txtDynSectionTitle != null)
                _txtDynSectionTitle.text = _dynamaxSubTab == 0 ? "Unlimited Oath" : "Alliance Bond";
        }

        private void RebuildFilteredRows(bool resetScrollAndSelectFirst)
        {
            _rows.Clear();
            var source = (_modeTab == 0) ? _db.monsters : _db.dynamax;
            if (source == null) source = Array.Empty<PokedexEntryDto>();

            var filtered = new List<PokedexEntryDto>(source.Length);
            for (int i = 0; i < source.Length; i++)
            {
                var e = source[i];
                if (e == null) continue;
                if (_elementFilter != "ALL")
                {
                    bool match = false;
                    if (e.elements != null)
                    {
                        for (int k = 0; k < e.elements.Length; k++)
                        {
                            if (string.Equals(e.elements[k], _elementFilter, StringComparison.OrdinalIgnoreCase))
                            {
                                match = true;
                                break;
                            }
                        }
                    }
                    if (!match) continue;
                }
                filtered.Add(e);
            }

            if (_evolutionRanking)
            {
                filtered.Sort((a, b) =>
                {
                    int c = b.evoStage.CompareTo(a.evoStage);
                    if (c != 0) return c;
                    c = (b.hp + b.patk + b.pdef + b.spatk + b.spdef + b.speed)
                        .CompareTo(a.hp + a.patk + a.pdef + a.spatk + a.spdef + a.speed);
                    return c != 0 ? c : a.pokedexOrder.CompareTo(b.pokedexOrder);
                });
            }
            else
            {
                filtered.Sort((a, b) => a.pokedexOrder.CompareTo(b.pokedexOrder));
            }

            float curY = 4f;
            if (_modeTab == 0 && _rarityRanking)
            {
                var byRarity = new Dictionary<string, List<PokedexEntryDto>>(StringComparer.OrdinalIgnoreCase);
                foreach (var r in RarityOrder)
                    byRarity[r] = new List<PokedexEntryDto>();

                foreach (var e in filtered)
                {
                    string rk = string.IsNullOrEmpty(e.rarity) ? "B" : e.rarity;
                    if (!byRarity.TryGetValue(rk, out var bucket))
                    {
                        bucket = new List<PokedexEntryDto>();
                        byRarity[rk] = bucket;
                    }
                    bucket.Add(e);
                }

                foreach (var rk in RarityOrder)
                {
                    if (!byRarity.TryGetValue(rk, out var list) || list.Count == 0)
                        continue;
                    curY = AppendSectionRows(rk, list, curY);
                }
            }
            else if (_modeTab == 1)
            {
                // Reference Image 3: "Unlimited Oath" banner is already in _dynamaxFilterHeaderGo above the scroll well
                curY = AppendSectionRows(null, filtered, curY + 8f);
            }
            else
            {
                curY = AppendSectionRows("All Monsters", filtered, curY);
            }

            _gridContent.sizeDelta = new Vector2(0f, Mathf.Max(566f, curY + 8f));
            if (resetScrollAndSelectFirst && _gridScrollRect != null)
                _gridScrollRect.verticalNormalizedPosition = 1f;

            if (resetScrollAndSelectFirst)
            {
                PokedexEntryDto first = FindFirstEntryInRows();
                if (first != null)
                    SelectEntry(first);
            }

            _lastScrollNorm = -1f;
            UpdateVisiblePool(true);
        }

        private float AppendSectionRows(string title, List<PokedexEntryDto> list, float curY)
        {
            if (!string.IsNullOrEmpty(title))
            {
                _rows.Add(new GridRowData
                {
                    isHeader = true,
                    headerTitle = title,
                    yTop = curY,
                    height = 54f,
                });
                curY += 54f;
            }

            for (int i = 0; i < list.Count; i += 5)
            {
                var row = new GridRowData
                {
                    isHeader = false,
                    yTop = curY,
                    height = 98f,
                };
                for (int c = 0; c < 5 && (i + c) < list.Count; c++)
                    row.entries.Add(list[i + c]);
                _rows.Add(row);
                curY += 98f;
            }
            return curY;
        }

        private PokedexEntryDto FindFirstEntryInRows()
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                if (!_rows[i].isHeader && _rows[i].entries.Count > 0)
                    return _rows[i].entries[0];
            }
            return null;
        }

        private void UpdateVisiblePool(bool forceRefresh = false)
        {
            if (_gridScrollRect == null || _gridContent == null) return;
            float norm = _gridScrollRect.verticalNormalizedPosition;
            if (!forceRefresh && Mathf.Abs(norm - _lastScrollNorm) < 0.0005f)
                return;
            _lastScrollNorm = norm;

            float viewH = 566f;
            float scrollY = _gridContent.anchoredPosition.y;
            float minVisY = scrollY - 120f;
            float maxVisY = scrollY + viewH + 120f;

            int usedHeaders = 0;
            int usedCardRows = 0;

            for (int i = 0; i < _rows.Count; i++)
            {
                var r = _rows[i];
                if (r.yTop + r.height < minVisY || r.yTop > maxVisY)
                    continue;

                if (r.isHeader)
                {
                    var hp = GetOrCreateHeaderPoolItem(usedHeaders++);
                    hp.go.SetActive(true);
                    hp.rt.anchoredPosition = new Vector2(0f, -r.yTop);
                    hp.title.text = r.headerTitle;
                }
                else
                {
                    var cp = GetOrCreateCardRowPoolItem(usedCardRows++);
                    cp.go.SetActive(true);
                    cp.rt.anchoredPosition = new Vector2(0f, -r.yTop);
                    for (int c = 0; c < 5; c++)
                    {
                        var cell = cp.cells[c];
                        if (c < r.entries.Count)
                        {
                            cell.go.SetActive(true);
                            BindCell(cell, r.entries[c]);
                        }
                        else
                        {
                            cell.go.SetActive(false);
                            cell.boundEntry = null;
                        }
                    }
                }
            }

            for (int i = usedHeaders; i < _headerPool.Count; i++)
                _headerPool[i].go.SetActive(false);
            for (int i = usedCardRows; i < _cardRowPool.Count; i++)
                _cardRowPool[i].go.SetActive(false);
        }

        private HeaderPoolItem GetOrCreateHeaderPoolItem(int index)
        {
            while (_headerPool.Count <= index)
            {
                var go = new GameObject($"Header_{_headerPool.Count}");
                go.transform.SetParent(_gridContent, false);
                var rt = go.AddComponent<RectTransform>();
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(0.5f, 1f);
                rt.sizeDelta = new Vector2(0f, 54f);

                var barRt = CreateRect("Banner", rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(492f, 44f));
                var barImg = barRt.gameObject.AddComponent<Image>();
                barImg.sprite = _getSprite("pdx_section_banner") ?? _spRightPanelBg;
                barImg.color = new Color(0.25f, 0.85f, 1f, 0.92f);

                var txt = CreateText("Title", barRt, "Mega", 28, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(1f, 0.86f, 0.22f));
                Stretch(txt.rectTransform, 10f, 2f, -10f, -2f);
                AddSoftShadow(txt.gameObject);

                _headerPool.Add(new HeaderPoolItem { go = go, rt = rt, title = txt });
            }
            return _headerPool[index];
        }

        private CardRowPoolItem GetOrCreateCardRowPoolItem(int index)
        {
            while (_cardRowPool.Count <= index)
            {
                var go = new GameObject($"CardRow_{_cardRowPool.Count}");
                go.transform.SetParent(_gridContent, false);
                var rt = go.AddComponent<RectTransform>();
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(0.5f, 1f);
                rt.sizeDelta = new Vector2(0f, 96f);

                var item = new CardRowPoolItem { go = go, rt = rt };
                for (int c = 0; c < 5; c++)
                {
                    var cellRt = CreateRect($"Cell_{c}", rt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f + c * 98f, 0f), new Vector2(92f, 92f));
                    var bgImg = cellRt.gameObject.AddComponent<Image>();
                    bgImg.color = new Color(0.08f, 0.11f, 0.16f, 0.96f);

                    var portRt = CreateRect("Portrait", cellRt, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                    Stretch(portRt, 5f, 5f, -5f, -5f);
                    var portImg = portRt.gameObject.AddComponent<Image>();
                    portImg.preserveAspect = true;
                    portImg.raycastTarget = false;

                    var frameRt = CreateRect("Frame", cellRt, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                    Stretch(frameRt, 0f, 0f, 0f, 0f);
                    var frameImg = frameRt.gameObject.AddComponent<Image>();
                    frameImg.raycastTarget = false;

                    var badgeRt = CreateRect("Badge", cellRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(-4f, 4f), new Vector2(38f, 38f));
                    var badgeImg = badgeRt.gameObject.AddComponent<Image>();
                    badgeImg.preserveAspect = true;
                    badgeImg.raycastTarget = false;

                    var sufRt = CreateRect("SuffixBadge", cellRt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-4f, -4f), new Vector2(22f, 22f));
                    sufRt.gameObject.AddComponent<Image>().color = new Color(0.06f, 0.08f, 0.12f, 0.85f);
                    var sufTxt = CreateText("Txt", sufRt, "X", 15, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.75f, 0.85f, 0.95f));
                    Stretch(sufTxt.rectTransform, 0f, 0f, 0f, 0f);
                    sufTxt.raycastTarget = false;

                    var selRt = CreateRect("SelectGlow", cellRt, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                    Stretch(selRt, -4f, -4f, 4f, 4f);
                    var selImg = selRt.gameObject.AddComponent<Image>();
                    selImg.sprite = _getSprite("pdx_card_select");
                    selImg.color = new Color(0.45f, 0.96f, 1f, 1f);
                    selImg.raycastTarget = false;

                    var cellWidget = new CardCellWidget
                    {
                        go = cellRt.gameObject,
                        portraitImg = portImg,
                        frameImg = frameImg,
                        badgeImg = badgeImg,
                        selectImg = selImg,
                        suffixGo = sufRt.gameObject,
                        suffixText = sufTxt,
                        btn = cellRt.gameObject.AddComponent<Button>(),
                        boundSlotIndex = c,
                    };
                    cellWidget.btn.onClick.AddListener(() =>
                    {
                        if (cellWidget.boundEntry != null)
                            SelectEntry(cellWidget.boundEntry);
                    });
                    item.cells[c] = cellWidget;
                }
                _cardRowPool.Add(item);
            }
            return _cardRowPool[index];
        }

        private void BindCell(CardCellWidget cell, PokedexEntryDto e)
        {
            cell.boundEntry = e;
            bool collected = _collectedPetIds.Contains(e.petId);
            bool selected = _selectedEntry != null && _selectedEntry.uid == e.uid;

            var spHead = GetHeadSprite(e);
            cell.portraitImg.sprite = spHead;
            cell.portraitImg.enabled = spHead != null;
            cell.portraitImg.color = collected ? Color.white : new Color(0.40f, 0.41f, 0.44f, 0.95f);

            cell.frameImg.sprite = GetRarityFrameSprite(e.rarity);
            cell.frameImg.enabled = cell.frameImg.sprite != null;
            cell.frameImg.color = collected ? Color.white : new Color(0.75f, 0.72f, 0.65f, 0.90f);

            var spBadge = GetSpecialBadgeSprite(e);
            cell.badgeImg.sprite = spBadge;
            cell.badgeImg.enabled = spBadge != null;

            bool hasSuffix = !string.IsNullOrEmpty(e.megaSuffix);
            cell.suffixGo.SetActive(hasSuffix);
            if (hasSuffix)
                cell.suffixText.text = e.megaSuffix;

            cell.selectImg.enabled = selected && cell.selectImg.sprite != null;
        }

        private Sprite GetRarityFrameSprite(string rarity)
        {
            switch (rarity)
            {
                case "Mega": return _getSprite("pdx_frame_orange") ?? _getSprite("pdx_frame_gold");
                case "Synergy": return _getSprite("pdx_frame_qicai") ?? _getSprite("pdx_frame_gold");
                case "OverLoad": return _getSprite("pdx_frame_gold");
                case "SS": return _getSprite("pdx_frame_gold");
                case "S": return _getSprite("pdx_frame_zi");
                case "A": return _getSprite("pdx_frame_blue");
                case "B": return _getSprite("pdx_frame_green");
                default: return _getSprite("pdx_frame_white");
            }
        }

        private Sprite GetSpecialBadgeSprite(PokedexEntryDto e)
        {
            if (e == null) return null;
            if (e.rarity == "Mega") return _getSprite("pdx_badge_mega");
            if (e.rarity == "Synergy") return _getSprite("pdx_badge_synergy");
            if (e.rarity == "OverLoad") return _getSprite("pdx_badge_overlord");
            if (e.rarity == "Dynamax")
                return e.baseTier == "synergy" ? _getSprite("pdx_badge_dynamax_gm") : _getSprite("pdx_badge_dynamax");
            return null;
        }

        // =========================================================================
        // SELECTION, 3D MODEL UPDATE & LEFT/FOOTER REFRESH
        // =========================================================================
        private void SelectEntry(PokedexEntryDto e)
        {
            _selectedEntry = e;
            if (e == null) return;

            if (_txtPokemonName != null)
                _txtPokemonName.text = e.name;
            if (_txtPokemonDesc != null)
                _txtPokemonDesc.text = string.IsNullOrEmpty(e.desc) ? $"{e.name} — Pokédex Entry #{e.pokedexOrder}." : e.desc;

            for (int i = 0; i < 2; i++)
            {
                if (_elementBadgeImgs[i] == null) continue;
                if (e.elements != null && i < e.elements.Length)
                {
                    var sp = _getSprite($"pdx_ele_{e.elements[i]}");
                    _elementBadgeImgs[i].sprite = sp;
                    _elementBadgeImgs[i].enabled = sp != null;
                }
                else
                {
                    _elementBadgeImgs[i].enabled = false;
                }
            }

            if (_stage3D != null)
            {
                _stage3D.ResetTurntableYaw(-24f);
                _stage3D.ShowPokemonModel(e.modelKey, e.rarity, e.elements, e.baseTier);
            }

            RefreshLeftTabPanels();
            UpdateVisiblePool(true);
        }

        private Texture2D _skillIconSheet;
        private readonly Dictionary<int, Sprite> _skillSpriteCache = new Dictionary<int, Sprite>();

        private Sprite GetAuthenticSkillIcon(int index)
        {
            int slot = ((index % 24) + 24) % 24;
            if (_skillSpriteCache.TryGetValue(slot, out var cached) && cached != null)
                return cached;

            if (_skillIconSheet == null)
            {
                _skillIconSheet = Resources.Load<Texture2D>("GameData/Atlases/game_icons_0");
#if UNITY_EDITOR
                if (_skillIconSheet == null)
                    _skillIconSheet = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/GameData/Atlases/game_icons_0.png");
#endif
            }
            if (_skillIconSheet == null)
                return null;

            float x = 2 + slot * 68;
            float y = 1982;
            if (x + 64 <= _skillIconSheet.width && y + 64 <= _skillIconSheet.height)
            {
                var sp = Sprite.Create(_skillIconSheet, new Rect(x, y, 64f, 64f), new Vector2(0.5f, 0.5f), 100f);
                _skillSpriteCache[slot] = sp;
                return sp;
            }
            return null;
        }

        private void RefreshAttributeSkillIcons()
        {
            if (_btnSubSkillImg != null)
                _btnSubSkillImg.color = _attrSkillSubTab == 0 ? new Color(0.18f, 0.78f, 0.92f, 0.96f) : new Color(0.08f, 0.36f, 0.48f, 0.92f);
            if (_btnSubAbilityImg != null)
                _btnSubAbilityImg.color = _attrSkillSubTab == 1 ? new Color(0.18f, 0.78f, 0.92f, 0.96f) : new Color(0.08f, 0.36f, 0.48f, 0.92f);

            int seed = _selectedEntry != null ? Mathf.Abs(_selectedEntry.petId) : 0;
            for (int i = 0; i < 5; i++)
            {
                if (_attrTopSkillIcons[i] != null)
                {
                    var sp = GetAuthenticSkillIcon(seed + i * 3);
                    _attrTopSkillIcons[i].sprite = sp;
                    _attrTopSkillIcons[i].enabled = sp != null;
                }
                if (_attrBotSkillIcons[i] != null)
                {
                    int offset = _attrSkillSubTab == 0 ? 5 : 13;
                    var sp = GetAuthenticSkillIcon(seed + offset + i * 2);
                    _attrBotSkillIcons[i].sprite = sp;
                    _attrBotSkillIcons[i].enabled = sp != null;
                }
            }
        }

        private void RebuildBondingGrid(RectTransform container, PokedexEntryDto current, int count, int cols, string[] bondTitles, int seedOffset)
        {
            if (container == null) return;
            for (int i = container.childCount - 1; i >= 0; i--)
                Destroy(container.GetChild(i).gameObject);

            if (_db == null || _db.monsters == null || _db.monsters.Length == 0)
                return;

            int total = _db.monsters.Length;
            int seed = (current != null ? Mathf.Abs(current.petId) : 7) + seedOffset;
            float cellW = 286f;
            float cellH = 114f;
            float gapX = 12f;
            float gapY = 12f;

            for (int i = 0; i < count; i++)
            {
                int row = i / cols;
                int col = i % cols;
                var partner = _db.monsters[(seed + i * 17 + 3) % total];
                if (partner == null) continue;

                var cardRt = CreateRect($"BondCard_{i}", container, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(col * (cellW + gapX), -row * (cellH + gapY)), new Vector2(cellW, cellH));
                var cardBg = cardRt.gameObject.AddComponent<Image>();
                cardBg.sprite = _spRightWellBg;
                cardBg.type = Image.Type.Sliced;

                var capturedPartner = partner;
                cardRt.gameObject.AddComponent<Button>().onClick.AddListener(() => SelectEntry(capturedPartner));

                var iconRt = CreateRect("IconBox", cardRt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(86f, 86f));
                iconRt.gameObject.AddComponent<Image>().color = new Color(0.06f, 0.09f, 0.14f, 0.96f);

                var portGo = new GameObject("Portrait");
                portGo.transform.SetParent(iconRt, false);
                Stretch(portGo.AddComponent<RectTransform>(), 5f, 5f, -5f, -5f);
                var pImg = portGo.AddComponent<Image>();
                pImg.sprite = GetHeadSprite(partner);
                pImg.preserveAspect = true;
                pImg.enabled = pImg.sprite != null;

                var frGo = new GameObject("Frame");
                frGo.transform.SetParent(iconRt, false);
                Stretch(frGo.AddComponent<RectTransform>(), 0f, 0f, 0f, 0f);
                var fImg = frGo.AddComponent<Image>();
                fImg.sprite = GetRarityFrameSprite(partner.rarity);
                fImg.enabled = fImg.sprite != null;

                var nameTxt = CreateText("Name", cardRt, partner.name, 19, FontStyle.Bold, TextAnchor.UpperLeft, Color.white);
                nameTxt.rectTransform.anchorMin = new Vector2(0f, 1f);
                nameTxt.rectTransform.anchorMax = new Vector2(1f, 1f);
                nameTxt.rectTransform.pivot = new Vector2(0f, 1f);
                nameTxt.rectTransform.anchoredPosition = new Vector2(108f, -16f);
                nameTxt.rectTransform.sizeDelta = new Vector2(-116f, 44f);

                string bTitle = bondTitles != null && bondTitles.Length > 0 ? bondTitles[i % bondTitles.Length] : "Advanced Fate";
                var bondTxt = CreateText("BondTitle", cardRt, bTitle, 17, FontStyle.Normal, TextAnchor.LowerLeft, new Color(0.95f, 0.86f, 0.52f));
                bondTxt.rectTransform.anchorMin = new Vector2(0f, 0f);
                bondTxt.rectTransform.anchorMax = new Vector2(1f, 0f);
                bondTxt.rectTransform.pivot = new Vector2(0f, 0f);
                bondTxt.rectTransform.anchoredPosition = new Vector2(108f, 14f);
                bondTxt.rectTransform.sizeDelta = new Vector2(-116f, 34f);
            }
        }

        private void RefreshCommentStreamBody()
        {
            if (_txtCommentBody == null || _selectedEntry == null) return;
            var e = _selectedEntry;
            var lines = new List<string>
            {
                $"<color=#6CEEFF>[Trainer Red]</color>  {e.name} has incredible presence on the battlefield!",
                $"<color=#FFD859>[Prof. Sycamore]</color>  Its {e.collectType} +{e.collectPct:0.00}% bond boosts your entire squad.",
                $"<color=#9CF2C4>[Champion Cynthia]</color>  A must-have {e.rarity} partner for high-tier League matches.",
            };
            for (int i = 0; i < _userComments.Count; i++)
                lines.Add($"<color=#FFE680>{_userComments[i]}</color>");
            _txtCommentBody.text = string.Join("\n\n", lines);
        }

        private void RefreshLeftTabPanels()
        {
            bool drawerVisible = _leftDrawerOpen && _leftTab >= 0;
            for (int i = 0; i < 4; i++)
            {
                if (_leftTabImgs[i] != null)
                    _leftTabImgs[i].sprite = _getSprite((drawerVisible && i == _leftTab) ? "pdx_tab_gold" : "pdx_tab_blue");
            }
            // pdx_btn_collapse.png naturally points RIGHT (▶) when collapsed, flip LEFT (◀) when drawer is open
            if (_collapseBtnRt != null)
                _collapseBtnRt.localScale = drawerVisible ? new Vector3(-1f, 1f, 1f) : Vector3.one;

            if (_leftDrawerRoot != null) _leftDrawerRoot.SetActive(drawerVisible);
            if (_drawerPageAttr != null) _drawerPageAttr.SetActive(drawerVisible && _leftTab == 0);
            if (_drawerPageBond != null) _drawerPageBond.SetActive(drawerVisible && _leftTab == 1);
            if (_drawerPageAcq != null) _drawerPageAcq.SetActive(drawerVisible && _leftTab == 2);
            if (_drawerPageComment != null) _drawerPageComment.SetActive(drawerVisible && _leftTab == 3);

            var e = _selectedEntry;
            if (e == null) return;

            // Bottom-center 6-axis radar stays live underneath
            if (_radarGraphic != null)
            {
                _radarGraphic.SetStatRatios(
                    e.hp / Mathf.Max(100f, e.rHp),
                    e.patk / Mathf.Max(100f, e.rPatk),
                    e.pdef / Mathf.Max(100f, e.rPdef),
                    e.speed / Mathf.Max(100f, e.rSpeed),
                    e.spdef / Mathf.Max(100f, e.rSpdef),
                    e.spatk / Mathf.Max(100f, e.rSpatk));
            }
            if (_txtCurrentAttrBonus != null)
                _txtCurrentAttrBonus.text = $"current Attribute Bonus:  {e.collectType}{e.collectPct:0.00}%";

            // Page 0: Attribute stats + 5+5 skill icons (Reference Image 2)
            if (_attrStatTexts != null && _attrStatTexts.Length >= 6)
            {
                if (_attrStatTexts[0] != null) _attrStatTexts[0].text = e.hp.ToString();
                if (_attrStatTexts[1] != null) _attrStatTexts[1].text = e.speed.ToString();
                if (_attrStatTexts[2] != null) _attrStatTexts[2].text = e.spatk.ToString();
                if (_attrStatTexts[3] != null) _attrStatTexts[3].text = e.spdef.ToString();
                if (_attrStatTexts[4] != null) _attrStatTexts[4].text = e.patk.ToString();
                if (_attrStatTexts[5] != null) _attrStatTexts[5].text = e.pdef.ToString();
            }
            RefreshAttributeSkillIcons();

            // Page 1: Basic Relationship (2x2) & Advanced Bonding (2x3) (Reference Image 3)
            if (drawerVisible && _leftTab == 1)
            {
                RebuildBondingGrid(_basicRelGrid, e, 4, 2, new[] { "Resonant Bond", "Elemental Sync", "Rival Spirit", "Ancient Oath" }, 11);
                RebuildBondingGrid(_advBondGrid, e, 6, 2, new[] { "Advanced Fate" }, 53);
            }

            // Page 2: Acquisition Source (Reference Image 4)
            if (_acqSourceIconImg != null)
            {
                var sp = GetHeadSprite(e);
                _acqSourceIconImg.sprite = sp;
                _acqSourceIconImg.enabled = sp != null;
            }
            if (_txtAcqSourceTitle != null)
                _txtAcqSourceTitle.text = e.evoStage > 1 ? "Evolve" : "Capture / Event";
            if (_txtAcqSourceBody != null)
            {
                string waysStr = (e.getWays != null && e.getWays.Length > 0)
                    ? string.Join("\n", e.getWays)
                    : $"Evolve requires {e.name} Shards & Resonance Stones.";
                _txtAcqSourceBody.text = waysStr;
            }
            if (_txtCollectBtnLabel != null)
                _txtCollectBtnLabel.text = _collectedPetIds.Contains(e.petId) ? "Owned in PokéDex" : "Not Owned Yet";

            // Page 3: Comment Stream (Reference Image 5)
            RefreshCommentStreamBody();
        }

        private void ToggleSelectedCollected()
        {
            if (_selectedEntry == null) return;
            bool owned = _collectedPetIds.Contains(_selectedEntry.petId);
            if (owned)
                ShowToast($"{_selectedEntry.name} is owned! (+{_selectedEntry.collectType} {_selectedEntry.collectPct:0.00}% active)");
            else
                ShowToast($"You don't own {_selectedEntry.name} yet. Acquire it to light up its PokéDex entry!");
        }

        private void RefreshFooterCollectionSummary()
        {
            float hp = 0f, atk = 0f, spatk = 0f, spd = 0f, def = 0f, spdef = 0f;
            var counted = new HashSet<int>();

            void Accumulate(PokedexEntryDto[] arr)
            {
                if (arr == null) return;
                for (int i = 0; i < arr.Length; i++)
                {
                    var m = arr[i];
                    if (m == null || !_collectedPetIds.Contains(m.petId) || !counted.Add(m.petId))
                        continue;
                    switch (m.collectType)
                    {
                        case "HP": hp += m.collectPct; break;
                        case "P.ATK": atk += m.collectPct; break;
                        case "SP.ATK": spatk += m.collectPct; break;
                        case "SPD": spd += m.collectPct; break;
                        case "P.DEF": def += m.collectPct; break;
                        case "SP.DEF": spdef += m.collectPct; break;
                    }
                }
            }

            if (_db != null)
            {
                Accumulate(_db.monsters);
                Accumulate(_db.dynamax);
            }

            if (_footerBonusTexts[0] != null) _footerBonusTexts[0].text = $"[HP {hp:0.00}%]";
            if (_footerBonusTexts[1] != null) _footerBonusTexts[1].text = $"[ATK {atk:0.00}%]";
            if (_footerBonusTexts[2] != null) _footerBonusTexts[2].text = $"[SP.ATK {spatk:0.00}%]";
            if (_footerBonusTexts[3] != null) _footerBonusTexts[3].text = $"[SPD {spd:0.00}%]";
            if (_footerBonusTexts[4] != null) _footerBonusTexts[4].text = $"[DEF {def:0.00}%]";
            if (_footerBonusTexts[5] != null) _footerBonusTexts[5].text = $"[SP.DEF {spdef:0.00}%]";

            if (_txtCollectedCount != null)
                _txtCollectedCount.text = $"Collected:{counted.Count}Only";
        }

        // =========================================================================
        // UI FACTORY HELPERS
        // =========================================================================
        private RectTransform CreateRect(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        private Text CreateText(string name, Transform parent, string text, int fontSize, FontStyle style, TextAnchor align, Color col)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            var t = go.AddComponent<Text>();
            t.font = _font;
            t.text = text;
            t.fontSize = fontSize;
            t.fontStyle = style;
            t.alignment = align;
            t.color = col;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        private static void Stretch(RectTransform rt, float left, float bottom, float right, float top)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(right, top);
        }

        private static void AddSoftShadow(GameObject go)
        {
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0.04f, 0.12f, 0.85f);
            sh.effectDistance = new Vector2(1.4f, -1.4f);
        }
    }
}
