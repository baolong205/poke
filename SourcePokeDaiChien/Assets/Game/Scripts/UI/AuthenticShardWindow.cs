using System;
using System.Collections.Generic;
using PokeMaster.Data;
using PokeMaster.Network;
using UnityEngine;
using UnityEngine.UI;

namespace PokeMaster.UI
{
    /// <summary>
    /// 1:1 Authentic Shard (Zhaohuan / Pokémon Shard Summon) Window reconstructed strictly from Pokedaichien source:
    /// - Top metallic bar: '?' Help, Universal Shard count (101), Exchange button, 'Shard' center title,
    ///   'AllAttribute' element filter dropdown, Close 'X'.
    /// - Left Info Panel: Selected Pokémon name, Total Self Value bar, 6-axis hexagonal radar (Current vs Limit),
    ///   Refresh button (rerolls Self Value, Personality & Ability), 5 Skill icons, Ability icon & description.
    /// - Right 3-column x 2-row paginated Shard Card Grid: authentic portraits, Element pills, shard icon + 0/200..0/300,
    ///   Summon button (unlocks Pokémon into PokéDex & Team!), golden selection border.
    /// - Bottom Pagination: Previous, Page X/Y, Next page, Last page + daily 5:00AM refresh notice.
    /// </summary>
    public class AuthenticShardWindow : MonoBehaviour
    {
        private const int CardsPerPage = 12; // 3 columns x 4 scrollable rows per page (~25 pages, matching 1/25 & Reference Image!)

        private static readonly (string key, string label)[] ElementFilters =
        {
            ("ALL", "AllAttribute"),
            ("EFire", "Fire"), ("EWater", "Water"), ("EGrass", "Grass"), ("EElectric", "Electric"),
            ("EPoison", "Poison"), ("EFly", "Flying"), ("EInsect", "Bug"), ("ENormal", "Normal"),
            ("EFight", "Fighting"), ("EOverground", "Ground"), ("ERock", "Rock"), ("ESuperPower", "Psychic"),
            ("EIce", "Ice"), ("EGhost", "Ghost"), ("EDragon", "Dragon"), ("EEvil", "Dark"),
            ("ESteel", "Steel"), ("ESprite", "Fairy"),
        };

        private static readonly (string name, string bonus1, string bonus2)[] Personalities =
        {
            ("Calm",    "SP.ATK+10%", "SPD-10%"),
            ("Adamant", "P.ATK+10%",  "SP.ATK-10%"),
            ("Timid",   "SPD+10%",    "P.ATK-10%"),
            ("Modest",  "SP.ATK+10%", "P.ATK-10%"),
            ("Jolly",   "SPD+10%",    "SP.ATK-10%"),
            ("Bold",    "P.DEF+10%",  "P.ATK-10%"),
            ("Careful", "SP.DEF+10%", "SP.ATK-10%"),
            ("Impish",  "P.DEF+10%",  "SP.ATK-10%"),
        };

        private static readonly (string title, string desc)[] Abilities =
        {
            ("Struggle I",   "Increase physical and special attack by 10%, Decrease physical and special defense by 20%"),
            ("Pressure II",  "Reduces enemy Speed by 12% on entry and increases SP.ATK by 8% for 3 turns."),
            ("Multiscale I", "Reduces incoming damage by 25% when HP is above 80%."),
            ("Intimidate",   "Lowers opposing Pokémon's P.ATK by 15% when entering battle."),
            ("Inner Focus",  "Prevents flinching and boosts Critical Hit rate by 12%."),
            ("Swift Surge",  "Increases Speed by 15% and restores 6% HP at the end of each round."),
        };

#pragma warning disable 0649
        [Serializable]
        private class PdxEntryLite
        {
            public string uid;
            public int petId;
            public int pokedexOrder;
            public string name;
            public string rarity;
            public string[] elements;
            public int hp, patk, pdef, spatk, spdef, speed;
            public int rHp, rPatk, rPdef, rSpatk, rSpdef, rSpeed;
            public int atlasIdx, hx, hy, hw, hh;
        }

        [Serializable]
        private class PdxDbLite
        {
            public int atlasCount;
            public PdxEntryLite[] monsters;
        }
#pragma warning restore 0649

        private class RolledSelfState
        {
            public float[] currentRatios = new float[6];
            public int currentTotal;
            public int personalityIdx;
            public int abilityIdx;
        }

        private class ShardCardSlot
        {
            public GameObject go;
            public GameObject selectGoldGo;
            public Image portraitImg;
            public Image[] eleImgs = new Image[2];
            public Image shardIconImg;
            public Text txtShardCount;
            public Image summonBtnImg;
            public Text txtSummonLbl;
            public Button cardBtn;
            public Button summonBtn;
            public PdxEntryLite boundEntry;
        }

        private Func<string, Sprite> _getHudSprite;
        private Font _font;

        private readonly Dictionary<string, Sprite> _spriteCache = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
        private readonly List<PdxEntryLite> _allEntries = new List<PdxEntryLite>();
        private readonly List<PdxEntryLite> _filteredEntries = new List<PdxEntryLite>();
        private readonly Dictionary<int, RolledSelfState> _rolledByPetId = new Dictionary<int, RolledSelfState>();
        private Texture2D[] _headAtlases;
        private Texture2D _skillIconSheet;
        private readonly Dictionary<int, Sprite> _headCache = new Dictionary<int, Sprite>();
        private readonly Dictionary<int, Sprite> _skillCache = new Dictionary<int, Sprite>();

        private string _elementFilter = "ALL";
        private int _currentPage = 0;
        private int _totalPages = 1;
        private PdxEntryLite _selectedEntry;

        // Top Bar UI
        private Text _txtUniversalShards;
        private Text _txtAttrFilterVal;
        private GameObject _attrPopupGo;

        // Left Info Panel UI
        private Text _txtSelName;
        private Image _imgSelfValueFill;
        private Text _txtSelfValueRatio;
        private PokedexRadarGraphic _radarLimit;
        private PokedexRadarGraphic _radarCurrent;
        private Text _txtPersonalityName;
        private Text _txtPersonalityMods;
        private readonly Image[] _skillIcons = new Image[5];
        private Image _imgAbilityIcon;
        private Text _txtAbilityTitle;
        private Text _txtAbilityDesc;

        // Right 3-Column Scrollable Card Grid + Pagination
        private ScrollRect _gridScrollRect;
        private RectTransform _gridContentRt;
        private readonly ShardCardSlot[] _cardSlots = new ShardCardSlot[CardsPerPage];
        private Image _btnPrevImg;
        private Button _btnPrev;
        private Text _txtPageIndicator;
        private Image _btnNextImg;
        private Button _btnNext;
        private Button _btnLast;

        // Exchange Modal & Toast
        private GameObject _exchangePopupGo;
        private Text _txtExchangeDesc;
        private GameObject _toastGo;
        private Text _toastTxt;
        private float _toastHideAt;

        public void Initialize(Func<string, Sprite> getHudSprite, Font font)
        {
            _getHudSprite = getHudSprite;
            _font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            LoadDatabase();
            BuildUI();
            gameObject.SetActive(false);
        }

        public void OpenShardWindow()
        {
            gameObject.SetActive(true);
            AuthenticGameDataManager.EnsureInitialized();
            if (AuthenticGameDataManager.Player.universalShards <= 0)
                AuthenticGameDataManager.Player.universalShards = 101;

            if (_attrPopupGo != null) _attrPopupGo.SetActive(false);
            if (_exchangePopupGo != null) _exchangePopupGo.SetActive(false);

            ApplyFilterAndRebuild(true);
        }

        public void CloseShardWindow()
        {
            gameObject.SetActive(false);
        }

        private void Update()
        {
            if (_toastGo != null && _toastGo.activeSelf && Time.unscaledTime > _toastHideAt)
                _toastGo.SetActive(false);
        }

        // =========================================================================
        // DATA LOADING & AUTHENTIC SPRITE HELPERS
        // =========================================================================
        private void LoadDatabase()
        {
            string json = null;
#if UNITY_EDITOR
            string p = System.IO.Path.Combine(Application.dataPath, "Resources/Pokedex/pokedex_database.json");
            if (System.IO.File.Exists(p)) json = System.IO.File.ReadAllText(p);
#endif
            if (string.IsNullOrEmpty(json))
            {
                var ta = Resources.Load<TextAsset>("Pokedex/pokedex_database");
                if (ta != null) json = ta.text;
            }
            if (string.IsNullOrEmpty(json)) return;

            var db = JsonUtility.FromJson<PdxDbLite>(json);
            if (db == null) return;

            int ac = Mathf.Max(1, db.atlasCount);
            _headAtlases = new Texture2D[ac];
            for (int i = 0; i < ac; i++)
            {
                _headAtlases[i] = Resources.Load<Texture2D>($"Pokedex/pokedex_heads_{i}");
#if UNITY_EDITOR
                if (_headAtlases[i] == null)
                    _headAtlases[i] = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Resources/Pokedex/pokedex_heads_{i}.png");
#endif
            }

            _allEntries.Clear();
            if (db.monsters != null)
            {
                // Order high-tier collectible Shard Pokémon first (SS/OverLoad/Synergy/S/A/B) like Reference Image
                var list = new List<PdxEntryLite>();
                for (int i = 0; i < db.monsters.Length; i++)
                {
                    var m = db.monsters[i];
                    if (m != null && m.petId > 0) list.Add(m);
                }
                list.Sort((a, b) =>
                {
                    int ra = RaritySortWeight(a.rarity);
                    int rb = RaritySortWeight(b.rarity);
                    if (ra != rb) return rb.CompareTo(ra);
                    return b.petId.CompareTo(a.petId);
                });
                _allEntries.AddRange(list);
            }
        }

        private static int RaritySortWeight(string r)
        {
            switch (r)
            {
                case "SS": return 6;
                case "OverLoad": return 5;
                case "Synergy": return 4;
                case "Mega": return 3;
                case "S": return 2;
                case "A": return 1;
                default: return 0;
            }
        }

        private static int GetRequiredShards(PdxEntryLite e)
        {
            if (e == null) return 200;
            switch (e.rarity)
            {
                case "OverLoad":
                case "Synergy":
                case "Mega": return 300;
                case "SS": return 200;
                case "S": return 160;
                case "A": return 80;
                default: return 60;
            }
        }

        private int GetOwnedShardsFor(int petId)
        {
            string key = $"shard_{petId}";
            return AuthenticGameDataManager.Player.bagCounts.TryGetValue(key, out int cnt) ? cnt : 0;
        }

        private void AddOwnedShardsFor(int petId, int delta)
        {
            string key = $"shard_{petId}";
            int cur = GetOwnedShardsFor(petId);
            AuthenticGameDataManager.Player.bagCounts[key] = Mathf.Max(0, cur + delta);
        }

        private RolledSelfState GetOrCreateSelfState(PdxEntryLite e)
        {
            if (_rolledByPetId.TryGetValue(e.petId, out var st))
                return st;

            int seed = Mathf.Abs(e.petId * 31 + 17);
            st = RollNewSelfState(e, seed);
            _rolledByPetId[e.petId] = st;
            return st;
        }

        private RolledSelfState RollNewSelfState(PdxEntryLite e, int seed)
        {
            var rng = new System.Random(seed);
            var st = new RolledSelfState
            {
                personalityIdx = rng.Next(0, Personalities.Length),
                abilityIdx = rng.Next(0, Abilities.Length),
            };
            int maxSum = Mathf.Max(100, e.hp + e.patk + e.pdef + e.spatk + e.spdef + e.speed);
            float fracSum = 0f;
            for (int i = 0; i < 6; i++)
            {
                float f = 0.22f + (float)rng.NextDouble() * 0.52f;
                st.currentRatios[i] = f;
                fracSum += f;
            }
            st.currentTotal = Mathf.Clamp(Mathf.RoundToInt(maxSum * (fracSum / 6f)), 60, maxSum);
            return st;
        }

        private Sprite GetShardSprite(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (_spriteCache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            Sprite sp = Resources.Load<Sprite>($"GameData/Shard/{key}");
            if (sp == null)
            {
                var tex = Resources.Load<Texture2D>($"GameData/Shard/{key}");
#if UNITY_EDITOR
                if (tex == null)
                    tex = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Resources/GameData/Shard/{key}.png");
#endif
                if (tex != null)
                    sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            }
            if (sp == null)
            {
                var tex2 = Resources.Load<Texture2D>($"GameData/Team/{key}");
#if UNITY_EDITOR
                if (tex2 == null)
                    tex2 = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Resources/GameData/Team/{key}.png");
#endif
                if (tex2 != null)
                    sp = Sprite.Create(tex2, new Rect(0, 0, tex2.width, tex2.height), new Vector2(0.5f, 0.5f), 100f);
            }
            if (sp == null && _getHudSprite != null)
                sp = _getHudSprite(key);

            if (sp != null) _spriteCache[key] = sp;
            return sp;
        }

        private Sprite GetHeadSprite(PdxEntryLite e)
        {
            if (e == null || _headAtlases == null) return null;
            if (_headCache.TryGetValue(e.petId, out var cached) && cached != null) return cached;
            if (e.atlasIdx < 0 || e.atlasIdx >= _headAtlases.Length) return null;
            var tex = _headAtlases[e.atlasIdx];
            if (tex == null) return null;
            float x = Mathf.Clamp(e.hx, 0, tex.width - 1);
            float y = Mathf.Clamp(e.hy, 0, tex.height - 1);
            float w = Mathf.Clamp(e.hw, 1, tex.width - x);
            float h = Mathf.Clamp(e.hh, 1, tex.height - y);
            var sp = Sprite.Create(tex, new Rect(x, y, w, h), new Vector2(0.5f, 0.5f), 100f);
            _headCache[e.petId] = sp;
            return sp;
        }

        private Sprite GetAuthenticSkillIcon(int index)
        {
            int slot = ((index % 24) + 24) % 24;
            if (_skillCache.TryGetValue(slot, out var cached) && cached != null) return cached;
            if (_skillIconSheet == null)
            {
                _skillIconSheet = Resources.Load<Texture2D>("GameData/Atlases/game_icons_0");
#if UNITY_EDITOR
                if (_skillIconSheet == null)
                    _skillIconSheet = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/GameData/Atlases/game_icons_0.png");
#endif
            }
            if (_skillIconSheet == null) return null;
            float x = 2 + slot * 68;
            float y = 1982;
            if (x + 64 <= _skillIconSheet.width && y + 64 <= _skillIconSheet.height)
            {
                var sp = Sprite.Create(_skillIconSheet, new Rect(x, y, 64f, 64f), new Vector2(0.5f, 0.5f), 100f);
                _skillCache[slot] = sp;
                return sp;
            }
            return null;
        }

        private Sprite GetUniversalShardSprite()
        {
            return AuthenticGameDataManager.GetSprite("Giai_Ma_Sticker_Manh/Manh_Thuong_Pokemon/80116_Poke_Shard.png")
                ?? AuthenticGameDataManager.GetSprite("Giai_Ma_Sticker_Manh/Manh_Thuong_Pokemon/80115_Rare_monster_shards.png")
                ?? GetShardSprite("pdx_btn_pokeball_gold");
        }

        // =========================================================================
        // BUILD 1:1 AUTHENTIC SHARD UI (MATCHING REFERENCE SCREENSHOT)
        // =========================================================================
        private void BuildUI()
        {
            var rootRt = GetComponent<RectTransform>();
            if (rootRt == null) rootRt = gameObject.AddComponent<RectTransform>();
            Stretch(rootRt, 0f, 0f, 0f, 0f);

            // 1. Full-screen Authentic Dark Futuristic Grid Backdrop
            var bgGo = new GameObject("ShardBackdrop");
            bgGo.transform.SetParent(transform, false);
            Stretch(bgGo.AddComponent<RectTransform>(), 0f, 0f, 0f, 0f);
            var bgImg = bgGo.AddComponent<Image>();
            bgImg.sprite = GetShardSprite("team_stage_grid_bg");
            bgImg.color = new Color(0.58f, 0.72f, 0.80f, 1f);

            // 2. Top Metallic Header Bar (Help, Shard Count, Exchange, "Shard", AllAttribute, Close X)
            BuildTopHeaderBar();

            // 3. Left Selected Pokémon Info Panel (Self Value, Radar, Refresh, Personality, Skills, Ability)
            BuildLeftInfoPanel();

            // 4. Right 3x2 Paginated Shard Card Grid
            BuildRightCardGrid();

            // 5. Bottom Pagination Bar + Daily 5:00AM Notice
            BuildBottomPaginationBar();

            // 6. Popups (AllAttribute Filter Popup + Universal Shard Exchange Popup + Toast)
            BuildAttributeFilterPopup();
            BuildExchangePopup();
            BuildToastBar();
        }

        private void BuildTopHeaderBar()
        {
            var topRt = CreateRect("TopMetallicHeader", transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 118f));
            var topBg = topRt.gameObject.AddComponent<Image>();
            topBg.color = new Color(0.28f, 0.36f, 0.42f, 0.96f);

            // Center Dark Metallic Title Plate ("Shard")
            var titleBoxRt = CreateRect("TitlePlate", topRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), new Vector2(590f, 88f));
            var tbImg = titleBoxRt.gameObject.AddComponent<Image>();
            tbImg.sprite = GetShardSprite("shard_bg_top");
            tbImg.color = new Color(0.18f, 0.36f, 0.44f, 0.98f);
            var titleTxt = CreateText("TxtTitle", titleBoxRt, "Shard", 34, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.86f, 0.98f, 1f));
            Stretch(titleTxt.rectTransform, 10f, 4f, -10f, -4f);
            AddShadow(titleTxt.gameObject);

            // Far-Left '?' Help Button
            var helpRt = CreateRect("BtnHelp", topRt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 4f), new Vector2(72f, 72f));
            var helpBg = helpRt.gameObject.AddComponent<Image>();
            helpBg.sprite = GetShardSprite("team_bg_xiangke");
            helpBg.color = new Color(0.28f, 0.92f, 0.88f, 1f);
            helpRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                ShowToast("Collect Pokémon Shards or exchange Universal Shards to Summon Pokémon!"));
            var qRt = CreateRect("Q", helpRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(28f, 46f));
            var qImg = qRt.gameObject.AddComponent<Image>();
            qImg.sprite = GetShardSprite("shard_font_wenhao");
            qImg.preserveAspect = true;
            qImg.raycastTarget = false;

            // Universal Shard Count Pill (101)
            var resRt = CreateRect("UniversalShardPill", topRt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(96f, 4f), new Vector2(214f, 56f));
            resRt.gameObject.AddComponent<Image>().color = new Color(0.06f, 0.12f, 0.17f, 0.94f);
            var uIcRt = CreateRect("Icon", resRt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(54f, 54f));
            var uIcImg = uIcRt.gameObject.AddComponent<Image>();
            uIcImg.sprite = GetUniversalShardSprite();
            uIcImg.preserveAspect = true;
            _txtUniversalShards = CreateText("TxtCount", resRt, "101", 28, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white);
            Stretch(_txtUniversalShards.rectTransform, 68f, 0f, -8f, 0f);

            // Exchange Button
            var exRt = CreateRect("BtnExchange", topRt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(336f, 4f), new Vector2(88f, 78f));
            var exImg = exRt.gameObject.AddComponent<Image>();
            exImg.sprite = GetShardSprite("shard_youhua_button_yellow_1");
            exImg.preserveAspect = true;
            exRt.gameObject.AddComponent<Button>().onClick.AddListener(OpenExchangePopup);
            var exLbl = CreateText("Lbl", exRt, "Exch\n-ange", 18, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(1f, 0.94f, 0.72f));
            Stretch(exLbl.rectTransform, 0f, 0f, 0f, 0f);
            AddShadow(exLbl.gameObject);

            // Top-Right 'AllAttribute' Dropdown Filter
            var attrRt = CreateRect("BtnAllAttribute", topRt, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-228f, 4f), new Vector2(270f, 64f));
            attrRt.gameObject.AddComponent<Image>().color = new Color(0.08f, 0.12f, 0.16f, 0.96f);
            attrRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                if (_attrPopupGo != null)
                {
                    bool next = !_attrPopupGo.activeSelf;
                    _attrPopupGo.SetActive(next);
                    if (next) _attrPopupGo.transform.SetAsLastSibling();
                }
            });
            _txtAttrFilterVal = CreateText("TxtFilter", attrRt, "AllAttribute", 26, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            Stretch(_txtAttrFilterVal.rectTransform, 10f, 4f, -68f, -4f);

            var arrBoxRt = CreateRect("ArrowBtn", attrRt, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-4f, 0f), new Vector2(56f, 56f));
            arrBoxRt.gameObject.AddComponent<Image>().sprite = GetShardSprite("pdx_btn_arrow_down") ?? GetShardSprite("team_duiwu_button");

            // Far-Right Close 'X' Button
            var closeRt = CreateRect("BtnShardCloseX", topRt, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-12f, 4f), new Vector2(92f, 88f));
            var closeImg = closeRt.gameObject.AddComponent<Image>();
            closeImg.sprite = GetShardSprite("pdx_btn_close") ?? GetShardSprite("team_button_closeup");
            closeImg.preserveAspect = true;
            closeRt.gameObject.AddComponent<Button>().onClick.AddListener(CloseShardWindow);
        }

        private void BuildLeftInfoPanel()
        {
            var leftRt = CreateRect("LeftInfoPanel", transform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(168f, -54f), new Vector2(544f, -124f));

            // Authentic mirrored cyan-bordered hexagonal left panel (shard_bg_left.png is left half!)
            var bgL = CreateRect("BgLeftHalf", leftRt, new Vector2(0f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
            bgL.offsetMin = Vector2.zero; bgL.offsetMax = Vector2.zero;
            bgL.gameObject.AddComponent<Image>().sprite = GetShardSprite("shard_bg_left");

            var bgR = CreateRect("BgRightHalf", leftRt, new Vector2(0.5f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            bgR.offsetMin = Vector2.zero; bgR.offsetMax = Vector2.zero;
            bgR.gameObject.AddComponent<Image>().sprite = GetShardSprite("shard_bg_left");
            bgR.localScale = new Vector3(-1f, 1f, 1f);

            // 1. Selected Pokémon Name + Cyan Tech Accent Line
            _txtSelName = CreateText("TxtSelName", leftRt, "Duraludon", 30, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            _txtSelName.rectTransform.anchorMin = new Vector2(0f, 1f);
            _txtSelName.rectTransform.anchorMax = new Vector2(1f, 1f);
            _txtSelName.rectTransform.pivot = new Vector2(0.5f, 1f);
            _txtSelName.rectTransform.anchoredPosition = new Vector2(0f, -16f);
            _txtSelName.rectTransform.sizeDelta = new Vector2(-24f, 44f);
            AddShadow(_txtSelName.gameObject);

            var divRt = CreateRect("NameDivider", leftRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -62f), new Vector2(488f, 14f));
            var divImg = divRt.gameObject.AddComponent<Image>();
            divImg.sprite = GetShardSprite("shard_zhaohuan_title");

            // 2. "Total Self Value" + Progress Bar ("203/659")
            var tsvLbl = CreateText("LblSelfValue", leftRt, "Total Self Value", 25, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white);
            tsvLbl.rectTransform.anchorMin = new Vector2(0f, 1f);
            tsvLbl.rectTransform.anchorMax = new Vector2(1f, 1f);
            tsvLbl.rectTransform.pivot = new Vector2(0f, 1f);
            tsvLbl.rectTransform.anchoredPosition = new Vector2(28f, -78f);
            tsvLbl.rectTransform.sizeDelta = new Vector2(-56f, 36f);

            var barBgRt = CreateRect("SelfValueBarBg", leftRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -122f), new Vector2(476f, 34f));
            barBgRt.gameObject.AddComponent<Image>().color = new Color(0.08f, 0.18f, 0.34f, 0.95f);
            var barOut = barBgRt.gameObject.AddComponent<Outline>();
            barOut.effectColor = new Color(0.85f, 0.78f, 0.42f, 0.95f);
            barOut.effectDistance = new Vector2(2f, -2f);

            var fillRt = CreateRect("Fill", barBgRt, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
            fillRt.offsetMin = new Vector2(3f, 3f); fillRt.offsetMax = new Vector2(-3f, -3f);
            _imgSelfValueFill = fillRt.gameObject.AddComponent<Image>();
            _imgSelfValueFill.color = new Color(1f, 0.88f, 0.32f, 1f);
            _imgSelfValueFill.type = Image.Type.Filled;
            _imgSelfValueFill.fillMethod = Image.FillMethod.Horizontal;
            _imgSelfValueFill.fillAmount = 0.35f;

            _txtSelfValueRatio = CreateText("TxtRatio", barBgRt, "203/659", 23, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            Stretch(_txtSelfValueRatio.rectTransform, 0f, 0f, 0f, 0f);
            AddShadow(_txtSelfValueRatio.gameObject);

            // 3. Authentic 6-Axis Hexagonal Radar (shard_leidatu.png) + Limit (Teal) & Current (Gold) polygons
            var radarBgRt = CreateRect("RadarHexBg", leftRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-10f, -160f), new Vector2(364f, 276f));
            var rBgImg = radarBgRt.gameObject.AddComponent<Image>();
            rBgImg.sprite = GetShardSprite("shard_leidatu");
            rBgImg.preserveAspect = true;

            // Outer Teal "Limit" Polygon
            var limGo = new GameObject("RadarLimitPoly");
            limGo.transform.SetParent(radarBgRt, false);
            var limRt = limGo.AddComponent<RectTransform>();
            limRt.anchorMin = new Vector2(0.5f, 0.5f); limRt.anchorMax = new Vector2(0.5f, 0.5f);
            limRt.pivot = new Vector2(0.5f, 0.5f);
            limRt.anchoredPosition = new Vector2(0f, -4f);
            limRt.sizeDelta = new Vector2(168f, 168f);
            _radarLimit = limGo.AddComponent<PokedexRadarGraphic>();
            _radarLimit.color = new Color(0.10f, 0.72f, 0.58f, 0.72f);

            // Inner Gold "Current" Polygon
            var curGo = new GameObject("RadarCurrentPoly");
            curGo.transform.SetParent(radarBgRt, false);
            var curRt = curGo.AddComponent<RectTransform>();
            curRt.anchorMin = new Vector2(0.5f, 0.5f); curRt.anchorMax = new Vector2(0.5f, 0.5f);
            curRt.pivot = new Vector2(0.5f, 0.5f);
            curRt.anchoredPosition = new Vector2(0f, -4f);
            curRt.sizeDelta = new Vector2(168f, 168f);
            _radarCurrent = curGo.AddComponent<PokedexRadarGraphic>();
            _radarCurrent.color = new Color(0.95f, 0.86f, 0.34f, 0.85f);

            // 4. Authentic Hexagonal Yellow "Refresh" Button (bottom-left of radar)
            var refRt = CreateRect("BtnRefresh", leftRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -396f), new Vector2(138f, 70f));
            refRt.gameObject.AddComponent<Image>().sprite = GetShardSprite("shard_button_quedingup");
            refRt.gameObject.AddComponent<Button>().onClick.AddListener(OnRefreshSelectedClicked);
            var refLbl = CreateText("Lbl", refRt, "Refresh", 24, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.32f, 0.16f, 0.02f));
            Stretch(refLbl.rectTransform, 4f, 2f, -4f, -2f);

            // Legend: Current (gold box) / Limit (teal box)
            var curLeg = CreateText("LblCur", leftRt, "Current", 22, FontStyle.Bold, TextAnchor.MiddleRight, new Color(1f, 0.92f, 0.58f));
            curLeg.rectTransform.anchorMin = new Vector2(1f, 1f); curLeg.rectTransform.anchorMax = new Vector2(1f, 1f);
            curLeg.rectTransform.pivot = new Vector2(1f, 1f);
            curLeg.rectTransform.anchoredPosition = new Vector2(-74f, -392f);
            curLeg.rectTransform.sizeDelta = new Vector2(120f, 32f);
            var curBox = CreateRect("CurSwatch", leftRt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-36f, -396f), new Vector2(28f, 24f));
            curBox.gameObject.AddComponent<Image>().color = new Color(0.76f, 0.70f, 0.42f, 1f);

            var limLeg = CreateText("LblLim", leftRt, "Limit", 22, FontStyle.Bold, TextAnchor.MiddleRight, new Color(0.28f, 0.86f, 0.72f));
            limLeg.rectTransform.anchorMin = new Vector2(1f, 1f); limLeg.rectTransform.anchorMax = new Vector2(1f, 1f);
            limLeg.rectTransform.pivot = new Vector2(1f, 1f);
            limLeg.rectTransform.anchoredPosition = new Vector2(-74f, -428f);
            limLeg.rectTransform.sizeDelta = new Vector2(120f, 32f);
            var limBox = CreateRect("LimSwatch", leftRt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-36f, -432f), new Vector2(28f, 24f));
            limBox.gameObject.AddComponent<Image>().color = new Color(0.10f, 0.72f, 0.58f, 1f);

            // 5. Personality Row
            var persLbl = CreateText("LblPers", leftRt, "Personality", 22, FontStyle.Normal, TextAnchor.MiddleLeft, Color.white);
            persLbl.rectTransform.anchorMin = new Vector2(0f, 1f); persLbl.rectTransform.anchorMax = new Vector2(0f, 1f);
            persLbl.rectTransform.pivot = new Vector2(0f, 1f);
            persLbl.rectTransform.anchoredPosition = new Vector2(28f, -482f);
            persLbl.rectTransform.sizeDelta = new Vector2(138f, 34f);

            _txtPersonalityName = CreateText("TxtPersName", leftRt, "Calm", 22, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white);
            _txtPersonalityName.rectTransform.anchorMin = new Vector2(0f, 1f); _txtPersonalityName.rectTransform.anchorMax = new Vector2(0f, 1f);
            _txtPersonalityName.rectTransform.pivot = new Vector2(0f, 1f);
            _txtPersonalityName.rectTransform.anchoredPosition = new Vector2(174f, -482f);
            _txtPersonalityName.rectTransform.sizeDelta = new Vector2(118f, 34f);

            _txtPersonalityMods = CreateText("TxtPersMods", leftRt, "SP.ATK+10%\nSPD-10%", 20, FontStyle.Bold, TextAnchor.MiddleLeft, new Color(0.50f, 1f, 0.36f));
            _txtPersonalityMods.rectTransform.anchorMin = new Vector2(0f, 1f); _txtPersonalityMods.rectTransform.anchorMax = new Vector2(1f, 1f);
            _txtPersonalityMods.rectTransform.pivot = new Vector2(0f, 1f);
            _txtPersonalityMods.rectTransform.anchoredPosition = new Vector2(296f, -470f);
            _txtPersonalityMods.rectTransform.sizeDelta = new Vector2(-310f, 58f);

            // 6. Skill Section (5 authentic UI_Icon.skill slots)
            var skHdr = CreateText("LblSkill", leftRt, "Skill", 26, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white);
            skHdr.rectTransform.anchorMin = new Vector2(0f, 1f); skHdr.rectTransform.anchorMax = new Vector2(1f, 1f);
            skHdr.rectTransform.pivot = new Vector2(0f, 1f);
            skHdr.rectTransform.anchoredPosition = new Vector2(28f, -540f);
            skHdr.rectTransform.sizeDelta = new Vector2(-56f, 38f);

            var skWell = CreateRect("SkillWell", leftRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -584f), new Vector2(496f, 106f));
            skWell.gameObject.AddComponent<Image>().color = new Color(0.04f, 0.14f, 0.24f, 0.85f);

            for (int i = 0; i < 5; i++)
            {
                var sRt = CreateRect($"SkillSlot_{i}", skWell, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f + i * 96f, 0f), new Vector2(88f, 88f));
                sRt.gameObject.AddComponent<Image>().sprite = GetShardSprite(i == 0 ? "pdx_frame_zi" : "pdx_frame_blue");
                var icGo = new GameObject("Icon");
                icGo.transform.SetParent(sRt, false);
                Stretch(icGo.AddComponent<RectTransform>(), 5f, 5f, -5f, -5f);
                _skillIcons[i] = icGo.AddComponent<Image>();
                _skillIcons[i].preserveAspect = true;
                int capturedIdx = i;
                sRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                    ShowToast($"{(_selectedEntry != null ? _selectedEntry.name : "Pokémon")} — Signature Skill #{capturedIdx + 1}"));
            }

            // 7. Ability Section (Icon + Title + Description)
            var abHdr = CreateText("LblAbility", leftRt, "Ability", 26, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white);
            abHdr.rectTransform.anchorMin = new Vector2(0f, 1f); abHdr.rectTransform.anchorMax = new Vector2(1f, 1f);
            abHdr.rectTransform.pivot = new Vector2(0f, 1f);
            abHdr.rectTransform.anchoredPosition = new Vector2(28f, -700f);
            abHdr.rectTransform.sizeDelta = new Vector2(-56f, 38f);

            var abWell = CreateRect("AbilityWell", leftRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -744f), new Vector2(496f, 146f));
            abWell.gameObject.AddComponent<Image>().color = new Color(0.04f, 0.14f, 0.24f, 0.85f);

            var abFrRt = CreateRect("AbilityIconFrame", abWell, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(96f, 96f));
            abFrRt.gameObject.AddComponent<Image>().sprite = GetShardSprite("pdx_frame_gold");
            var abIcGo = new GameObject("Icon");
            abIcGo.transform.SetParent(abFrRt, false);
            Stretch(abIcGo.AddComponent<RectTransform>(), 6f, 6f, -6f, -6f);
            _imgAbilityIcon = abIcGo.AddComponent<Image>();
            _imgAbilityIcon.preserveAspect = true;

            _txtAbilityTitle = CreateText("TxtAbilityTitle", abWell, "Struggle I", 23, FontStyle.Bold, TextAnchor.UpperLeft, Color.white);
            _txtAbilityTitle.rectTransform.anchorMin = new Vector2(0f, 1f); _txtAbilityTitle.rectTransform.anchorMax = new Vector2(1f, 1f);
            _txtAbilityTitle.rectTransform.pivot = new Vector2(0f, 1f);
            _txtAbilityTitle.rectTransform.anchoredPosition = new Vector2(124f, -12f);
            _txtAbilityTitle.rectTransform.sizeDelta = new Vector2(-136f, 34f);

            _txtAbilityDesc = CreateText("TxtAbilityDesc", abWell, "", 19, FontStyle.Normal, TextAnchor.UpperLeft, new Color(0.88f, 0.96f, 1f));
            _txtAbilityDesc.rectTransform.anchorMin = new Vector2(0f, 1f); _txtAbilityDesc.rectTransform.anchorMax = new Vector2(1f, 1f);
            _txtAbilityDesc.rectTransform.pivot = new Vector2(0f, 1f);
            _txtAbilityDesc.rectTransform.anchoredPosition = new Vector2(124f, -46f);
            _txtAbilityDesc.rectTransform.sizeDelta = new Vector2(-136f, 94f);
            _txtAbilityDesc.lineSpacing = 1.05f;
        }

        private void BuildRightCardGrid()
        {
            // Clipped vertical ScrollRect viewport matching Reference Image (x=736..1756, y=-118..+116)
            var viewRt = CreateRect("RightShardViewport", transform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(736f, 0f), new Vector2(1024f, 0f));
            viewRt.offsetMin = new Vector2(736f, 118f);
            viewRt.offsetMax = new Vector2(1760f, -118f);
            viewRt.gameObject.AddComponent<Image>().color = Color.clear; // Raycast target for drag-scrolling
            viewRt.gameObject.AddComponent<RectMask2D>();

            float cardW = 298f;
            float cardH = 474f; // Exact 172:274 authentic aspect ratio of shard_zhaohuan_kuang_S.png!
            float gapX = 42f;
            float gapY = 24f;
            float padX = 22f;
            float padTop = 18f;
            float padBot = 24f;

            _gridContentRt = CreateRect("GridContent", viewRt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, padTop + 4 * (cardH + gapY) + padBot));

            _gridScrollRect = viewRt.gameObject.AddComponent<ScrollRect>();
            _gridScrollRect.viewport = viewRt;
            _gridScrollRect.content = _gridContentRt;
            _gridScrollRect.horizontal = false;
            _gridScrollRect.vertical = true;
            _gridScrollRect.movementType = ScrollRect.MovementType.Elastic;
            _gridScrollRect.elasticity = 0.08f;
            _gridScrollRect.inertia = true;
            _gridScrollRect.decelerationRate = 0.12f;
            _gridScrollRect.scrollSensitivity = 48f;

            for (int i = 0; i < CardsPerPage; i++)
            {
                int row = i / 3;
                int col = i % 3;
                var cardRt = CreateRect($"ShardCard_{i}", _gridContentRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(padX + col * (cardW + gapX), -padTop - row * (cardH + gapY)), new Vector2(cardW, cardH));

                // Dark inner card background
                cardRt.gameObject.AddComponent<Image>().color = new Color(0.06f, 0.10f, 0.16f, 0.96f);

                // Pokémon Portrait filling tall upper card area
                var portRt = CreateRect("Portrait", cardRt, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                portRt.offsetMin = new Vector2(16f, 128f);
                portRt.offsetMax = new Vector2(-16f, -22f);
                var portImg = portRt.gameObject.AddComponent<Image>();
                portImg.preserveAspect = true;
                portImg.raycastTarget = false;

                // Authentic mirrored metallic card frame (shard_zhaohuan_kuang_S.png exact 172:274 proportion!)
                BuildMirroredFrame(cardRt, "CardMetallicFrame", "shard_zhaohuan_kuang_S", 0f);

                // Authentic mirrored glowing golden selection border (shard_zhaohuan_kuang_select.png)
                var selGo = BuildMirroredFrame(cardRt, "GoldenSelectFrame", "shard_zhaohuan_kuang_select", 8f);
                selGo.SetActive(false);

                // Top-Right 1 or 2 stacked Element pills
                var eleArr = new Image[2];
                for (int e = 0; e < 2; e++)
                {
                    var eRt = CreateRect($"Ele_{e}", cardRt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-16f, -20f - e * 38f), new Vector2(88f, 34f));
                    eleArr[e] = eRt.gameObject.AddComponent<Image>();
                    eleArr[e].preserveAspect = true;
                    eleArr[e].raycastTarget = false;
                }

                // Shard Icon + "0/200" count bar right above the metallic footer
                var shRowRt = CreateRect("ShardCountRow", cardRt, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 124f), new Vector2(-28f, 54f));
                shRowRt.gameObject.AddComponent<Image>().color = new Color(0.02f, 0.04f, 0.08f, 0.65f);
                var shIcRt = CreateRect("ShardIcon", shRowRt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(46f, 46f));
                var shIcImg = shIcRt.gameObject.AddComponent<Image>();
                shIcImg.sprite = GetUniversalShardSprite();
                shIcImg.preserveAspect = true;
                shIcImg.raycastTarget = false;

                var shTxt = CreateText("TxtShardCount", shRowRt, "0/200", 28, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white);
                Stretch(shTxt.rectTransform, 64f, 0f, -8f, 0f);
                AddShadow(shTxt.gameObject);

                // Bottom "Summon" Button inside metallic footer
                var sumRt = CreateRect("BtnSummon", cardRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(194f, 66f));
                var sumImg = sumRt.gameObject.AddComponent<Image>();
                sumImg.sprite = GetShardSprite("shard_button_gray");
                var sumBtn = sumRt.gameObject.AddComponent<Button>();
                var sumLbl = CreateText("Lbl", sumRt, "Summon", 25, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.26f, 0.30f, 0.34f));
                Stretch(sumLbl.rectTransform, 4f, 2f, -4f, -2f);

                var cardBtn = cardRt.gameObject.AddComponent<Button>();
                cardBtn.transition = Selectable.Transition.None;

                var slot = new ShardCardSlot
                {
                    go = cardRt.gameObject,
                    selectGoldGo = selGo,
                    portraitImg = portImg,
                    eleImgs = eleArr,
                    shardIconImg = shIcImg,
                    txtShardCount = shTxt,
                    summonBtnImg = sumImg,
                    txtSummonLbl = sumLbl,
                    cardBtn = cardBtn,
                    summonBtn = sumBtn,
                };
                cardBtn.onClick.AddListener(() => { if (slot.boundEntry != null) SelectEntry(slot.boundEntry); });
                sumBtn.onClick.AddListener(() => { if (slot.boundEntry != null) OnSummonClicked(slot.boundEntry); });
                _cardSlots[i] = slot;
            }
        }

        private GameObject BuildMirroredFrame(RectTransform parent, string name, string spriteKey, float expand)
        {
            var holder = new GameObject(name);
            holder.transform.SetParent(parent, false);
            var hRt = holder.AddComponent<RectTransform>();
            Stretch(hRt, -expand, -expand, expand, expand);

            var sp = GetShardSprite(spriteKey);

            var lRt = CreateRect("L", hRt, new Vector2(0f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
            lRt.offsetMin = Vector2.zero; lRt.offsetMax = Vector2.zero;
            var lImg = lRt.gameObject.AddComponent<Image>();
            lImg.sprite = sp;
            lImg.raycastTarget = false;

            var rRt = CreateRect("R", hRt, new Vector2(0.5f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            rRt.offsetMin = Vector2.zero; rRt.offsetMax = Vector2.zero;
            var rImg = rRt.gameObject.AddComponent<Image>();
            rImg.sprite = sp;
            rImg.raycastTarget = false;
            rRt.localScale = new Vector3(-1f, 1f, 1f);

            return holder;
        }

        private void BuildBottomPaginationBar()
        {
            var barRt = CreateRect("BottomPaginationBar", transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(260f, 44f), new Vector2(-600f, 76f));

            // Previous
            var prevRt = CreateRect("BtnPrevious", barRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-196f, 0f), new Vector2(168f, 68f));
            _btnPrevImg = prevRt.gameObject.AddComponent<Image>();
            _btnPrevImg.sprite = GetShardSprite("shard_button_gray");
            _btnPrev = prevRt.gameObject.AddComponent<Button>();
            _btnPrev.onClick.AddListener(() => { if (_currentPage > 0) { _currentPage--; RefreshPageGrid(true); } });
            var prevLbl = CreateText("Lbl", prevRt, "Previous", 24, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            Stretch(prevLbl.rectTransform, 4f, 2f, -4f, -2f);

            // Page X/Y
            _txtPageIndicator = CreateText("TxtPage", barRt, "1/25", 28, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            _txtPageIndicator.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            _txtPageIndicator.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            _txtPageIndicator.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _txtPageIndicator.rectTransform.anchoredPosition = new Vector2(-24f, 0f);
            _txtPageIndicator.rectTransform.sizeDelta = new Vector2(148f, 48f);

            // Next page (glossy cyan)
            var nextRt = CreateRect("BtnNextPage", barRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(150f, 0f), new Vector2(174f, 70f));
            _btnNextImg = nextRt.gameObject.AddComponent<Image>();
            _btnNextImg.sprite = GetShardSprite("shard_button_blue");
            _btnNext = nextRt.gameObject.AddComponent<Button>();
            _btnNext.onClick.AddListener(() => { if (_currentPage < _totalPages - 1) { _currentPage++; RefreshPageGrid(true); } });
            var nextLbl = CreateText("Lbl", nextRt, "Next page", 24, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.06f, 0.20f, 0.28f));
            Stretch(nextLbl.rectTransform, 4f, 2f, -4f, -2f);

            // Last page (glossy yellow-gold)
            var lastRt = CreateRect("BtnLastPage", barRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(342f, 0f), new Vector2(174f, 70f));
            lastRt.gameObject.AddComponent<Image>().sprite = GetShardSprite("shard_button_quedingup");
            _btnLast = lastRt.gameObject.AddComponent<Button>();
            _btnLast.onClick.AddListener(() => { _currentPage = Mathf.Max(0, _totalPages - 1); RefreshPageGrid(true); });
            var lastLbl = CreateText("Lbl", lastRt, "Last page", 24, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.32f, 0.16f, 0.02f));
            Stretch(lastLbl.rectTransform, 4f, 2f, -4f, -2f);

            // Bottom Daily 5:00AM Notice
            var notice = CreateText("TxtDailyNotice", transform, "Self value, personality and ability will be refreshed at daily 5:00AM", 24, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            notice.rectTransform.anchorMin = new Vector2(0f, 0f);
            notice.rectTransform.anchorMax = new Vector2(1f, 0f);
            notice.rectTransform.pivot = new Vector2(0.5f, 0f);
            notice.rectTransform.anchoredPosition = new Vector2(0f, 4f);
            notice.rectTransform.sizeDelta = new Vector2(0f, 34f);
            AddShadow(notice.gameObject);
        }

        private void BuildAttributeFilterPopup()
        {
            _attrPopupGo = new GameObject("ShardAttrFilterPopup");
            _attrPopupGo.transform.SetParent(transform, false);
            var rt = _attrPopupGo.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-120f, -108f);
            rt.sizeDelta = new Vector2(540f, 340f);
            _attrPopupGo.AddComponent<Image>().color = new Color(0.05f, 0.14f, 0.24f, 0.97f);

            for (int i = 0; i < ElementFilters.Length; i++)
            {
                var f = ElementFilters[i];
                int row = i / 4;
                int col = i % 4;
                var bRt = CreateRect($"Opt_{f.key}", rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(16f + col * 128f, -16f - row * 62f), new Vector2(118f, 50f));
                var bImg = bRt.gameObject.AddComponent<Image>();
                if (f.key == "ALL")
                {
                    bImg.color = new Color(0.14f, 0.56f, 0.78f, 0.96f);
                    var lbl = CreateText("Lbl", bRt, "All", 22, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
                    Stretch(lbl.rectTransform, 2f, 2f, -2f, -2f);
                }
                else
                {
                    var sp = GetShardSprite($"pdx_ele_{f.key}");
                    if (sp != null) { bImg.sprite = sp; bImg.preserveAspect = true; }
                    else
                    {
                        bImg.color = new Color(0.12f, 0.36f, 0.54f, 0.96f);
                        var lbl = CreateText("Lbl", bRt, f.label, 18, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
                        Stretch(lbl.rectTransform, 2f, 2f, -2f, -2f);
                    }
                }

                string capturedKey = f.key;
                string capturedLbl = f.label;
                bRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    _elementFilter = capturedKey;
                    if (_txtAttrFilterVal != null) _txtAttrFilterVal.text = capturedLbl;
                    _attrPopupGo.SetActive(false);
                    ApplyFilterAndRebuild(true);
                });
            }
            _attrPopupGo.SetActive(false);
        }

        private void BuildExchangePopup()
        {
            _exchangePopupGo = new GameObject("UniversalShardExchangePopup");
            _exchangePopupGo.transform.SetParent(transform, false);
            Stretch(_exchangePopupGo.AddComponent<RectTransform>(), 0f, 0f, 0f, 0f);
            _exchangePopupGo.AddComponent<Image>().color = new Color(0f, 0.02f, 0.06f, 0.65f);
            _exchangePopupGo.AddComponent<Button>().onClick.AddListener(() => _exchangePopupGo.SetActive(false));

            var dlgRt = CreateRect("ExchangeDlg", _exchangePopupGo.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(680f, 360f));
            dlgRt.gameObject.AddComponent<Image>().color = new Color(0.06f, 0.16f, 0.28f, 0.98f);
            dlgRt.gameObject.AddComponent<Button>().transition = Selectable.Transition.None;

            var hdr = CreateText("Hdr", dlgRt, "Universal Shard Exchange", 28, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(1f, 0.90f, 0.42f));
            hdr.rectTransform.anchorMin = new Vector2(0f, 1f); hdr.rectTransform.anchorMax = new Vector2(1f, 1f);
            hdr.rectTransform.pivot = new Vector2(0.5f, 1f); hdr.rectTransform.anchoredPosition = new Vector2(0f, -18f); hdr.rectTransform.sizeDelta = new Vector2(0f, 44f);

            _txtExchangeDesc = CreateText("Desc", dlgRt, "", 22, FontStyle.Normal, TextAnchor.MiddleCenter, Color.white);
            Stretch(_txtExchangeDesc.rectTransform, 32f, 110f, -32f, -72f);

            // Exchange +10 button
            var ex10Rt = CreateRect("BtnEx10", dlgRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-120f, 30f), new Vector2(200f, 66f));
            ex10Rt.gameObject.AddComponent<Image>().sprite = GetShardSprite("shard_button_blue");
            ex10Rt.gameObject.AddComponent<Button>().onClick.AddListener(() => DoExchangeUniversal(10));
            var l10 = CreateText("Lbl", ex10Rt, "Exchange 10", 22, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            Stretch(l10.rectTransform, 4f, 2f, -4f, -2f);

            // Exchange All Needed button
            var exMaxRt = CreateRect("BtnExMax", dlgRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(120f, 30f), new Vector2(200f, 66f));
            exMaxRt.gameObject.AddComponent<Image>().sprite = GetShardSprite("shard_button_quedingup");
            exMaxRt.gameObject.AddComponent<Button>().onClick.AddListener(() => DoExchangeUniversal(999));
            var lMax = CreateText("Lbl", exMaxRt, "Exchange Max", 22, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.32f, 0.16f, 0.02f));
            Stretch(lMax.rectTransform, 4f, 2f, -4f, -2f);

            _exchangePopupGo.SetActive(false);
        }

        private void BuildToastBar()
        {
            _toastGo = new GameObject("ShardToast");
            _toastGo.transform.SetParent(transform, false);
            var rt = _toastGo.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f); rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -124f);
            rt.sizeDelta = new Vector2(620f, 48f);
            _toastGo.AddComponent<Image>().color = new Color(0.02f, 0.14f, 0.24f, 0.94f);
            _toastTxt = CreateText("Txt", rt, "", 20, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.65f, 0.98f, 0.88f));
            Stretch(_toastTxt.rectTransform, 10f, 4f, -10f, -4f);
            _toastGo.SetActive(false);
        }

        private void ShowToast(string msg)
        {
            if (_toastGo == null || _toastTxt == null) return;
            _toastTxt.text = msg;
            _toastGo.SetActive(true);
            _toastGo.transform.SetAsLastSibling();
            _toastHideAt = Time.unscaledTime + 2.6f;
        }

        // =========================================================================
        // INTERACTIVE LOGIC (FILTER, PAGINATION, REFRESH, EXCHANGE, SUMMON)
        // =========================================================================
        private void ApplyFilterAndRebuild(bool resetPage)
        {
            _filteredEntries.Clear();
            for (int i = 0; i < _allEntries.Count; i++)
            {
                var e = _allEntries[i];
                if (_elementFilter != "ALL")
                {
                    bool match = false;
                    if (e.elements != null)
                    {
                        for (int k = 0; k < e.elements.Length; k++)
                            if (string.Equals(e.elements[k], _elementFilter, StringComparison.OrdinalIgnoreCase))
                            { match = true; break; }
                    }
                    if (!match) continue;
                }
                _filteredEntries.Add(e);
            }

            _totalPages = Mathf.Max(1, Mathf.CeilToInt(_filteredEntries.Count / (float)CardsPerPage));
            if (resetPage) _currentPage = 0;
            _currentPage = Mathf.Clamp(_currentPage, 0, _totalPages - 1);

            RefreshPageGrid(true);
        }

        private void RefreshPageGrid(bool selectFirstOnPage)
        {
            if (_txtUniversalShards != null)
                _txtUniversalShards.text = AuthenticGameDataManager.Player.universalShards.ToString();

            int startIdx = _currentPage * CardsPerPage;
            PdxEntryLite firstOnPage = null;

            int visibleCount = 0;
            for (int i = 0; i < CardsPerPage; i++)
            {
                var slot = _cardSlots[i];
                int dataIdx = startIdx + i;
                if (dataIdx < _filteredEntries.Count)
                {
                    visibleCount++;
                    var e = _filteredEntries[dataIdx];
                    if (firstOnPage == null) firstOnPage = e;
                    slot.go.SetActive(true);
                    slot.boundEntry = e;

                    slot.portraitImg.sprite = GetHeadSprite(e);
                    slot.portraitImg.enabled = slot.portraitImg.sprite != null;

                    int eleCount = e.elements != null ? Mathf.Min(2, e.elements.Length) : 0;
                    for (int k = 0; k < 2; k++)
                    {
                        if (k < eleCount)
                        {
                            slot.eleImgs[k].sprite = GetShardSprite($"pdx_ele_{e.elements[k]}");
                            slot.eleImgs[k].enabled = slot.eleImgs[k].sprite != null;
                        }
                        else slot.eleImgs[k].enabled = false;
                    }

                    int owned = GetOwnedShardsFor(e.petId);
                    int req = GetRequiredShards(e);
                    bool canSummon = owned >= req;
                    slot.txtShardCount.text = $"{owned}/{req}";
                    slot.txtShardCount.color = canSummon ? new Color(0.45f, 1f, 0.55f) : Color.white;
                    slot.summonBtnImg.sprite = GetShardSprite(canSummon ? "shard_button_green" : "shard_button_gray");
                    slot.txtSummonLbl.color = canSummon ? Color.white : new Color(0.28f, 0.32f, 0.36f);
                }
                else
                {
                    slot.go.SetActive(false);
                    slot.boundEntry = null;
                }
            }

            if (_gridContentRt != null)
            {
                int rows = Mathf.Max(1, Mathf.CeilToInt(visibleCount / 3f));
                _gridContentRt.sizeDelta = new Vector2(0f, Mathf.Max(844f, 18f + rows * (474f + 24f) + 24f));
            }
            if (selectFirstOnPage && _gridScrollRect != null)
                _gridScrollRect.verticalNormalizedPosition = 1f;

            if (selectFirstOnPage && firstOnPage != null)
                SelectEntry(firstOnPage);
            else
                UpdateCardSelectionHighlight();

            // Pagination state
            if (_txtPageIndicator != null)
                _txtPageIndicator.text = $"{_currentPage + 1}/{_totalPages}";
            if (_btnPrevImg != null)
                _btnPrevImg.sprite = GetShardSprite(_currentPage > 0 ? "shard_button_blue" : "shard_button_gray");
            if (_btnNextImg != null)
                _btnNextImg.sprite = GetShardSprite(_currentPage < _totalPages - 1 ? "shard_button_blue" : "shard_button_gray");
        }

        private void SelectEntry(PdxEntryLite e)
        {
            _selectedEntry = e;
            UpdateCardSelectionHighlight();
            RefreshLeftInfoPanel();
        }

        private void UpdateCardSelectionHighlight()
        {
            for (int i = 0; i < CardsPerPage; i++)
            {
                var slot = _cardSlots[i];
                bool sel = slot.go.activeSelf && slot.boundEntry != null && _selectedEntry != null && slot.boundEntry.petId == _selectedEntry.petId;
                slot.selectGoldGo.SetActive(sel);
            }
        }

        private void RefreshLeftInfoPanel()
        {
            var e = _selectedEntry;
            if (e == null) return;

            var st = GetOrCreateSelfState(e);
            int maxTotal = Mathf.Max(100, e.hp + e.patk + e.pdef + e.spatk + e.spdef + e.speed);

            if (_txtSelName != null) _txtSelName.text = e.name;
            if (_txtSelfValueRatio != null) _txtSelfValueRatio.text = $"{st.currentTotal}/{maxTotal}";
            if (_imgSelfValueFill != null) _imgSelfValueFill.fillAmount = Mathf.Clamp01(st.currentTotal / (float)maxTotal);

            // Outer Limit Radar
            if (_radarLimit != null)
            {
                _radarLimit.SetStatRatios(
                    e.hp / Mathf.Max(100f, e.rHp),
                    e.patk / Mathf.Max(100f, e.rPatk),
                    e.pdef / Mathf.Max(100f, e.rPdef),
                    e.speed / Mathf.Max(100f, e.rSpeed),
                    e.spdef / Mathf.Max(100f, e.rSpdef),
                    e.spatk / Mathf.Max(100f, e.rSpatk));
            }
            // Inner Current Radar
            if (_radarCurrent != null)
            {
                _radarCurrent.SetStatRatios(
                    (e.hp / Mathf.Max(100f, e.rHp)) * st.currentRatios[0],
                    (e.patk / Mathf.Max(100f, e.rPatk)) * st.currentRatios[1],
                    (e.pdef / Mathf.Max(100f, e.rPdef)) * st.currentRatios[2],
                    (e.speed / Mathf.Max(100f, e.rSpeed)) * st.currentRatios[3],
                    (e.spdef / Mathf.Max(100f, e.rSpdef)) * st.currentRatios[4],
                    (e.spatk / Mathf.Max(100f, e.rSpatk)) * st.currentRatios[5]);
            }

            var pers = Personalities[st.personalityIdx % Personalities.Length];
            if (_txtPersonalityName != null) _txtPersonalityName.text = pers.name;
            if (_txtPersonalityMods != null) _txtPersonalityMods.text = $"{pers.bonus1}\n{pers.bonus2}";

            int seed = Mathf.Abs(e.petId);
            for (int i = 0; i < 5; i++)
            {
                if (_skillIcons[i] != null)
                {
                    _skillIcons[i].sprite = GetAuthenticSkillIcon(seed + i * 3);
                    _skillIcons[i].enabled = _skillIcons[i].sprite != null;
                }
            }

            var ab = Abilities[st.abilityIdx % Abilities.Length];
            if (_imgAbilityIcon != null)
            {
                _imgAbilityIcon.sprite = GetAuthenticSkillIcon(seed + 15 + st.abilityIdx);
                _imgAbilityIcon.enabled = _imgAbilityIcon.sprite != null;
            }
            if (_txtAbilityTitle != null) _txtAbilityTitle.text = ab.title;
            if (_txtAbilityDesc != null) _txtAbilityDesc.text = ab.desc;
        }

        private void OnRefreshSelectedClicked()
        {
            if (_selectedEntry == null) return;
            int seed = Environment.TickCount ^ (_selectedEntry.petId * 997);
            _rolledByPetId[_selectedEntry.petId] = RollNewSelfState(_selectedEntry, seed);
            RefreshLeftInfoPanel();
            ShowToast($"Refreshed {_selectedEntry.name}'s Self Value, Personality & Ability!");
        }

        private void OpenExchangePopup()
        {
            if (_selectedEntry == null || _exchangePopupGo == null) return;
            int uni = AuthenticGameDataManager.Player.universalShards;
            int owned = GetOwnedShardsFor(_selectedEntry.petId);
            int req = GetRequiredShards(_selectedEntry);
            _txtExchangeDesc.text =
                $"Convert Universal Shards (You have: <color=#FFD859>{uni}</color>)\n" +
                $"into <color=#6CEEFF>{_selectedEntry.name}</color> Shards ({owned}/{req}) at 1:1 rate.";
            _exchangePopupGo.SetActive(true);
            _exchangePopupGo.transform.SetAsLastSibling();
        }

        private void DoExchangeUniversal(int requested)
        {
            if (_selectedEntry == null) return;
            var p = AuthenticGameDataManager.Player;
            int owned = GetOwnedShardsFor(_selectedEntry.petId);
            int req = GetRequiredShards(_selectedEntry);
            int need = Mathf.Max(0, req - owned);
            int amt = Mathf.Min(requested, Mathf.Min(p.universalShards, Mathf.Max(1, need)));
            if (amt <= 0 || p.universalShards <= 0)
            {
                ShowToast("Not enough Universal Shards!");
                return;
            }
            p.universalShards -= amt;
            AddOwnedShardsFor(_selectedEntry.petId, amt);
            AuthenticGameDataManager.NotifyPlayerStateChanged();
            GameServerClient.Instance?.SyncPlayerToServer();
            _exchangePopupGo.SetActive(false);
            RefreshPageGrid(false);
            ShowToast($"Exchanged {amt} Universal Shards → {_selectedEntry.name} Shards!");
        }

        private void OnSummonClicked(PdxEntryLite e)
        {
            int owned = GetOwnedShardsFor(e.petId);
            int req = GetRequiredShards(e);
            if (owned < req)
            {
                SelectEntry(e);
                ShowToast($"Need {req - owned} more {e.name} Shards to Summon! (Use Exchange to convert Universal Shards)");
                return;
            }

            AddOwnedShardsFor(e.petId, -req);
            AuthenticGameDataManager.UnlockOwnedPokemon(e.petId);
            GameServerClient.Instance?.SyncPlayerToServer();
            RefreshPageGrid(false);
            ShowToast($"Summoned {e.name}! Unlocked in PokéDex & available in Team!");
        }

        // =========================================================================
        // UI HELPERS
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

        private Text CreateText(string name, Transform parent, string text, int size, FontStyle style, TextAnchor align, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            var t = go.AddComponent<Text>();
            t.font = _font;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = style;
            t.alignment = align;
            t.color = color;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        private static void Stretch(RectTransform rt, float l, float b, float r, float t)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(l, b);
            rt.offsetMax = new Vector2(r, t);
        }

        private static void AddShadow(GameObject go)
        {
            var s = go.AddComponent<Shadow>();
            s.effectColor = new Color(0f, 0.04f, 0.12f, 0.90f);
            s.effectDistance = new Vector2(1.4f, -1.4f);
        }
    }
}
