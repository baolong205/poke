using System;
using System.Collections.Generic;
using PokeMaster.Data;
using PokeMaster.Network;
using UnityEngine;
using UnityEngine.UI;

namespace PokeMaster.UI
{
    /// <summary>
    /// 1:1 Authentic Team Window (DuiWu / Formation) reconstructed strictly from Pokedaichien source:
    /// - Reference Image 1: 3-pedestal 3D showcase, top-left radial dock (Medals/Fence/Berry/Field),
    ///   Element button, top-center Team 1(In Battle) curved hexagonal selector, Total Power, right '>' pager.
    /// - Reference Image 2: Clicking any pedestal / '+ Add' illuminates it with golden vertical beams & sparkles
    ///   and opens the authentic bottom selection tray (AllAttribute filter, horizontal owned roster, Back button).
    /// - Reference Image 3: Clicking 'Element' opens the authentic 20-type Effectiveness Chart dialog
    ///   with all 20 horizontal pills, golden selection frame, 20 vertical pills, and ATK/DEF 2x / 1/2 / 0 cells.
    /// </summary>
    public class AuthenticTeamWindow : MonoBehaviour
    {
        private static readonly string[] ElementNames =
        {
            "Normal", "Fighting", "Flying", "Poison", "Ground",
            "Rock", "BUG", "Ghost", "Steel", "Fire",
            "Water", "Grass", "Electric", "Psychic", "Ice",
            "Dragon", "Dark", "Fairy", "Non-Type", "Full-Property"
        };

        private static readonly string[] VerticalElementSprites =
        {
            "team_liebiao_yiban", "team_liebiao_gedou", "team_liebiao_feixing", "team_liebiao_du", "team_liebiao_dishang",
            "team_liebiao_yanshi", "team_liebiao_chong", "team_liebiao_youling", "team_liebiao_gang", "team_liebiao_huo",
            "team_liebiao_shui", "team_liebiao_cao", "team_liebiao_dian", "team_liebiao_chaonengli", "team_liebiao_bing",
            "team_liebiao_long", "team_liebiao_e", "team_liebiao_yaojing", "team_liebiao_wenhao", "team_liebiao_quanshuxing"
        };

        // 20x20 Pokémon Type Chart (atkIdx -> defIdx): 2 = Super Effective, 1 = Normal, 0 = Immune (0x), -1 = Not Very Effective (1/2)
        private static readonly int[,] TypeChart = BuildTypeChart();

        private static int[,] BuildTypeChart()
        {
            var m = new int[20, 20];
            for (int i = 0; i < 20; i++)
                for (int j = 0; j < 20; j++)
                    m[i, j] = 1;

            void S(int a, int d, int v) { m[a, d] = v; }
            // 0 Normal
            S(0, 5, -1); S(0, 7, 0); S(0, 8, -1);
            // 1 Fighting
            S(1, 0, 2); S(1, 2, -1); S(1, 3, -1); S(1, 5, 2); S(1, 6, -1); S(1, 7, 0); S(1, 8, 2); S(1, 13, -1); S(1, 14, 2); S(1, 16, 2); S(1, 17, -1);
            // 2 Flying
            S(2, 1, 2); S(2, 5, -1); S(2, 6, 2); S(2, 8, -1); S(2, 11, 2); S(2, 12, -1);
            // 3 Poison
            S(3, 3, -1); S(3, 4, -1); S(3, 5, -1); S(3, 7, -1); S(3, 8, 0); S(3, 11, 2); S(3, 17, 2);
            // 4 Ground
            S(4, 2, 0); S(4, 3, 2); S(4, 5, 2); S(4, 6, -1); S(4, 8, 2); S(4, 9, 2); S(4, 11, -1); S(4, 12, 2);
            // 5 Rock
            S(5, 1, -1); S(5, 2, 2); S(5, 4, -1); S(5, 6, 2); S(5, 8, -1); S(5, 9, 2); S(5, 14, 2);
            // 6 Bug
            S(6, 1, -1); S(6, 2, -1); S(6, 3, -1); S(6, 7, -1); S(6, 8, -1); S(6, 9, -1); S(6, 11, 2); S(6, 13, 2); S(6, 16, 2); S(6, 17, -1);
            // 7 Ghost
            S(7, 0, 0); S(7, 7, 2); S(7, 13, 2); S(7, 16, -1);
            // 8 Steel
            S(8, 5, 2); S(8, 8, -1); S(8, 9, -1); S(8, 10, -1); S(8, 12, -1); S(8, 14, 2); S(8, 17, 2);
            // 9 Fire
            S(9, 5, -1); S(9, 6, 2); S(9, 8, 2); S(9, 9, -1); S(9, 10, -1); S(9, 11, 2); S(9, 14, 2); S(9, 15, -1);
            // 10 Water
            S(10, 4, 2); S(10, 5, 2); S(10, 9, 2); S(10, 10, -1); S(10, 11, -1); S(10, 15, -1);
            // 11 Grass
            S(11, 2, -1); S(11, 3, -1); S(11, 4, 2); S(11, 5, 2); S(11, 6, -1); S(11, 8, -1); S(11, 9, -1); S(11, 10, 2); S(11, 11, -1); S(11, 15, -1);
            // 12 Electric
            S(12, 2, 2); S(12, 4, 0); S(12, 10, 2); S(12, 11, -1); S(12, 12, -1); S(12, 15, -1);
            // 13 Psychic
            S(13, 1, 2); S(13, 3, 2); S(13, 8, -1); S(13, 13, -1); S(13, 16, 0);
            // 14 Ice
            S(14, 2, 2); S(14, 4, 2); S(14, 8, -1); S(14, 9, -1); S(14, 10, -1); S(14, 11, 2); S(14, 14, -1); S(14, 15, 2);
            // 15 Dragon
            S(15, 8, -1); S(15, 15, 2); S(15, 17, 0);
            // 16 Dark
            S(16, 1, -1); S(16, 7, 2); S(16, 13, 2); S(16, 16, -1); S(16, 17, -1);
            // 17 Fairy
            S(17, 1, 2); S(17, 3, -1); S(17, 8, -1); S(17, 9, -1); S(17, 15, 2); S(17, 16, 2);
            // 19 Full-Property (∞): deals 2x against Normal..Fairy? In Pokedaichien Ref Image 3: Normal DEF vs ∞ is 2x!
            for (int d = 0; d < 18; d++) S(19, d, 2);
            return m;
        }

#pragma warning disable 0649
        [Serializable]
        private class PdxEntryLite
        {
            public string uid;
            public int petId;
            public string name;
            public string rarity;
            public string[] elements;
            public int hp, patk, pdef, spatk, spdef, speed;
            public int atlasIdx, hx, hy, hw, hh;
            public string modelKey;
        }

        [Serializable]
        private class PdxDbLite
        {
            public int atlasCount;
            public PdxEntryLite[] monsters;
            public PdxEntryLite[] dynamax;
        }
#pragma warning restore 0649

        private Func<string, Sprite> _getHudSprite;
        private Font _font;
        private Team3DStageController _stage3D;
        private RawImage _stageRawImage;

        private readonly Dictionary<string, Sprite> _teamSpriteCache = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<int, PdxEntryLite> _pdxByPetId = new Dictionary<int, PdxEntryLite>();
        private Texture2D[] _headAtlases;
        private readonly Dictionary<int, Sprite> _headCache = new Dictionary<int, Sprite>();

        // 4 preset teams, each with 6 slots (0..2 = Fight Page 0, 3..5 = Support Page 1)
        private readonly int[][] _teamPresetPetIds = new int[4][];
        private int _activeTeamIdx = 0; // 0 = Team 1 (In Battle)
        private int _pageIdx = 0;       // 0 = Slots 0..2, 1 = Slots 3..5
        private int _editingLocalSlot = -1; // -1 = tray closed (Image 1), 0..2 = tray open highlighting slot (Image 2)
        private int _selectedElementIdx = 0; // 0 = Normal in Element popup (Image 3)
        private int _trayElementFilterIdx = -1; // -1 = AllAttribute

        // UI References
        private Image _imgTeamNumBadge;
        private Text _txtTeamHeaderTitle;
        private GameObject _teamDropdownPopup;
        private Text _txtTotalPower;
        private GameObject _btnPageRight;
        private GameObject _btnPageLeft;

        // 3 Pedestal Slot UI Overlays
        private readonly GameObject[] _slotAddGroups = new GameObject[3];
        private readonly GameObject[] _slotInfoGroups = new GameObject[3];
        private readonly GameObject[] _slotChangeBtnGos = new GameObject[3];
        private readonly Text[] _slotPowerTexts = new Text[3];
        private readonly Text[] _slotNameTexts = new Text[3];
        private readonly Text[] _slotLvTexts = new Text[3];
        private readonly Image[,] _slotEleImgs = new Image[3, 2];
        private readonly Image[] _slotItemIcons = new Image[3];
        private readonly Text[] _slotItemPlusTexts = new Text[3];

        // Bottom Add/Swap Selection Tray (Image 2)
        private GameObject _bottomTrayGo;
        private RectTransform _trayRosterContent;
        private Text _txtTrayFilterLbl;

        // Element Effectiveness Chart Popup (Image 3)
        private GameObject _elementPopupGo;
        private RectTransform _eleHighlightRt;
        private readonly RectTransform[] _eleButtonRts = new RectTransform[20];
        private Text _txtSelectedEleTitle;
        private readonly Image[] _atkRowBadges = new Image[20];
        private readonly Image[] _defRowBadges = new Image[20];

        // Toast
        private GameObject _toastGo;
        private Text _toastTxt;
        private float _toastHideAt;

        public void Initialize(Func<string, Sprite> getHudSprite, Font font)
        {
            _getHudSprite = getHudSprite;
            _font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            for (int t = 0; t < 4; t++)
                _teamPresetPetIds[t] = new int[6];

            LoadPokedexLookup();

            var stageGo = new GameObject("Team3DStageController");
            stageGo.transform.SetParent(transform.parent, false);
            _stage3D = stageGo.AddComponent<Team3DStageController>();
            _stage3D.Initialize();

            BuildUI();
            gameObject.SetActive(false);
        }

        public void OpenTeam()
        {
            gameObject.SetActive(true);
            SyncPresetsFromPlayerTeam();
            _pageIdx = 0;
            _editingLocalSlot = -1;
            if (_stage3D != null)
            {
                _stage3D.SetStageActive(true);
                _stage3D.SetHighlightedSlot(-1);
            }
            if (_bottomTrayGo != null) _bottomTrayGo.SetActive(false);
            if (_elementPopupGo != null) _elementPopupGo.SetActive(false);
            if (_teamDropdownPopup != null) _teamDropdownPopup.SetActive(false);

            RefreshAllUI();
        }

        public void CloseTeam()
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
            if (_toastGo != null && _toastGo.activeSelf && Time.unscaledTime > _toastHideAt)
                _toastGo.SetActive(false);
        }

        // =========================================================================
        // DATA SYNC & AUTHENTIC SPRITE LOADING
        // =========================================================================
        private void LoadPokedexLookup()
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

            if (db.monsters != null)
            {
                for (int i = 0; i < db.monsters.Length; i++)
                {
                    var m = db.monsters[i];
                    if (m != null && m.petId > 0 && !_pdxByPetId.ContainsKey(m.petId))
                        _pdxByPetId[m.petId] = m;
                }
            }
            if (db.dynamax != null)
            {
                for (int i = 0; i < db.dynamax.Length; i++)
                {
                    var m = db.dynamax[i];
                    if (m != null && m.petId > 0 && !_pdxByPetId.ContainsKey(m.petId))
                        _pdxByPetId[m.petId] = m;
                }
            }
        }

        private void SyncPresetsFromPlayerTeam()
        {
            AuthenticGameDataManager.EnsureInitialized();
            AuthenticGameDataManager.SyncOwnedPetIdsFromTeam();
            var team = AuthenticGameDataManager.Player.team;
            int writeIdx = 0;
            for (int i = 0; i < 6; i++) _teamPresetPetIds[0][i] = 0;

            if (team != null)
            {
                for (int i = 0; i < team.Count && writeIdx < 6; i++)
                {
                    if (team[i] != null && team[i].petId > 0 && _pdxByPetId.ContainsKey(team[i].petId))
                        _teamPresetPetIds[0][writeIdx++] = team[i].petId;
                }
            }
            // Fallback: if fewer than 3 valid PokéDex entries in starter team, fill from Mega Charizard X / Mega Venusaur / Pikachu
            int[] fallbackStarterIds = { 20464, 20454, 20053 };
            for (int i = 0; i < fallbackStarterIds.Length && writeIdx < 3; i++)
            {
                int fid = fallbackStarterIds[i];
                if (_pdxByPetId.ContainsKey(fid) && Array.IndexOf(_teamPresetPetIds[0], fid) < 0)
                {
                    _teamPresetPetIds[0][writeIdx++] = fid;
                    AuthenticGameDataManager.Player.ownedPetIds.Add(fid);
                }
            }
        }

        private void PushActivePresetToPlayerTeam()
        {
            if (_activeTeamIdx != 0) return;
            var p = AuthenticGameDataManager.Player;
            var existingById = new Dictionary<int, OwnedMonsterSlot>();
            for (int i = 0; i < p.team.Count; i++)
                if (p.team[i] != null && !existingById.ContainsKey(p.team[i].petId))
                    existingById[p.team[i].petId] = p.team[i];

            p.team.Clear();
            for (int i = 0; i < 6; i++)
            {
                int pid = _teamPresetPetIds[0][i];
                if (pid <= 0) continue;
                if (existingById.TryGetValue(pid, out var slot))
                {
                    p.team.Add(slot);
                }
                else
                {
                    _pdxByPetId.TryGetValue(pid, out var pdx);
                    p.team.Add(new OwnedMonsterSlot
                    {
                        petId = pid,
                        name = pdx != null ? pdx.name : $"Pokémon #{pid}",
                        rarity = pdx != null ? pdx.rarity : "SS",
                        level = 30,
                        stars = 5,
                        baseHp = pdx != null ? pdx.hp : 110,
                        baseAtk = pdx != null ? pdx.patk : 120,
                        baseDef = pdx != null ? pdx.pdef : 95,
                        baseSpatk = pdx != null ? pdx.spatk : 120,
                        baseSpdef = pdx != null ? pdx.spdef : 95,
                        baseSpd = pdx != null ? pdx.speed : 110
                    });
                }
            }
            AuthenticGameDataManager.NotifyPlayerStateChanged();
            GameServerClient.Instance?.SyncPlayerToServer();
        }

        private Sprite GetTeamSprite(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (_teamSpriteCache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            Sprite sp = Resources.Load<Sprite>($"GameData/Team/{key}");
            if (sp == null)
            {
                var tex = Resources.Load<Texture2D>($"GameData/Team/{key}");
#if UNITY_EDITOR
                if (tex == null)
                    tex = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Resources/GameData/Team/{key}.png");
#endif
                if (tex != null)
                    sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            }
            if (sp == null && _getHudSprite != null)
                sp = _getHudSprite(key);

            if (sp != null) _teamSpriteCache[key] = sp;
            return sp;
        }

        private Sprite GetHeadSprite(int petId)
        {
            if (petId <= 0) return null;
            if (_headCache.TryGetValue(petId, out var cached) && cached != null) return cached;
            if (!_pdxByPetId.TryGetValue(petId, out var e) || _headAtlases == null) return null;
            if (e.atlasIdx < 0 || e.atlasIdx >= _headAtlases.Length) return null;
            var tex = _headAtlases[e.atlasIdx];
            if (tex == null) return null;

            float x = Mathf.Clamp(e.hx, 0, tex.width - 1);
            float y = Mathf.Clamp(e.hy, 0, tex.height - 1);
            float w = Mathf.Clamp(e.hw, 1, tex.width - x);
            float h = Mathf.Clamp(e.hh, 1, tex.height - y);
            var sp = Sprite.Create(tex, new Rect(x, y, w, h), new Vector2(0.5f, 0.5f), 100f);
            _headCache[petId] = sp;
            return sp;
        }

        // =========================================================================
        // BUILD 1:1 AUTHENTIC TEAM UI (MATCHING REFERENCE IMAGES 1, 2, 3)
        // =========================================================================
        private void BuildUI()
        {
            var rootRt = GetComponent<RectTransform>();
            if (rootRt == null) rootRt = gameObject.AddComponent<RectTransform>();
            Stretch(rootRt, 0f, 0f, 0f, 0f);

            // 1. Live 3D Stage RawImage
            var stageGo = new GameObject("TeamLive3DStage");
            stageGo.transform.SetParent(transform, false);
            Stretch(stageGo.AddComponent<RectTransform>(), 0f, 0f, 0f, 0f);
            _stageRawImage = stageGo.AddComponent<RawImage>();

            // 2. Top-Left Radial Dock (Medals, Fence, Berry, Field — Reference Image 1)
            BuildTopLeftRadialDock();

            // 3. Top-Left 'Element' Button (Reference Image 1)
            var eleBtnRt = CreateRect("BtnElementChart", transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(214f, -6f), new Vector2(168f, 66f));
            var eleBtnImg = eleBtnRt.gameObject.AddComponent<Image>();
            eleBtnImg.sprite = GetTeamSprite("team_button_small");
            eleBtnImg.type = Image.Type.Simple;
            eleBtnRt.gameObject.AddComponent<Button>().onClick.AddListener(OpenElementPopup);
            var eleLbl = CreateText("Lbl", eleBtnRt, "Element", 28, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.86f, 0.98f, 1f));
            Stretch(eleLbl.rectTransform, 6f, 4f, -6f, -4f);
            AddShadow(eleLbl.gameObject);

            // 4. Top-Center Curved Hexagonal Team Selector (Reference Image 1)
            BuildTopCenterTeamHeader();

            // 5. Top-Right Support Card Frame + Close 'X' + Total Power (Reference Image)
            BuildTopRightSupportCard();

            var closeRt = CreateRect("BtnTeamCloseX", transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-10f, -6f), new Vector2(88f, 84f));
            var closeImg = closeRt.gameObject.AddComponent<Image>();
            closeImg.sprite = GetTeamSprite("pdx_btn_close") ?? GetTeamSprite("team_button_closeup");
            closeImg.preserveAspect = true;
            closeRt.gameObject.AddComponent<Button>().onClick.AddListener(CloseTeam);

            var tpLbl = CreateText("LblTotalPower", transform, "Total Power", 24, FontStyle.BoldAndItalic, TextAnchor.MiddleRight, new Color(1f, 0.65f, 0.20f));
            tpLbl.rectTransform.anchorMin = new Vector2(1f, 1f);
            tpLbl.rectTransform.anchorMax = new Vector2(1f, 1f);
            tpLbl.rectTransform.pivot = new Vector2(1f, 1f);
            tpLbl.rectTransform.anchoredPosition = new Vector2(-18f, -158f);
            tpLbl.rectTransform.sizeDelta = new Vector2(220f, 34f);
            AddShadow(tpLbl.gameObject);

            _txtTotalPower = CreateText("TxtTotalPower", transform, "0", 40, FontStyle.BoldAndItalic, TextAnchor.MiddleRight, new Color(1f, 0.96f, 0.80f));
            _txtTotalPower.rectTransform.anchorMin = new Vector2(1f, 1f);
            _txtTotalPower.rectTransform.anchorMax = new Vector2(1f, 1f);
            _txtTotalPower.rectTransform.pivot = new Vector2(1f, 1f);
            _txtTotalPower.rectTransform.anchoredPosition = new Vector2(-18f, -194f);
            _txtTotalPower.rectTransform.sizeDelta = new Vector2(260f, 48f);
            AddShadow(_txtTotalPower.gameObject);

            // 6. 3 Interactive Pedestal Overlays (+ Add / Pokémon Info)
            BuildThreePedestalOverlays();

            // 7. Right '>' & Left '<' Paging Arrows (centered pivot so localScale.x = -1 flips IN PLACE on right edge!)
            var rightArrRt = CreateRect("BtnPageRight", transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-42f, -20f), new Vector2(64f, 92f));
            var rArrImg = rightArrRt.gameObject.AddComponent<Image>();
            rArrImg.sprite = GetTeamSprite("team_jiantou_left");
            rArrImg.preserveAspect = true;
            rightArrRt.localScale = new Vector3(-1f, 1f, 1f); // Mirror '<' to '>' in place!
            rightArrRt.gameObject.AddComponent<Button>().onClick.AddListener(() => { _pageIdx = 1; CloseBottomTray(); RefreshAllUI(); });
            _btnPageRight = rightArrRt.gameObject;

            var leftArrRt = CreateRect("BtnPageLeft", transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(42f, -20f), new Vector2(64f, 92f));
            var lArrImg = leftArrRt.gameObject.AddComponent<Image>();
            lArrImg.sprite = GetTeamSprite("team_jiantou_left");
            lArrImg.preserveAspect = true;
            leftArrRt.gameObject.AddComponent<Button>().onClick.AddListener(() => { _pageIdx = 0; CloseBottomTray(); RefreshAllUI(); });
            _btnPageLeft = leftArrRt.gameObject;

            // 8. Bottom Metallic Pokémon Selection Tray (Reference Image 2)
            BuildBottomSelectionTray();

            // 9. Element Effectiveness Chart Popup (Reference Image 3)
            BuildElementChartPopup();

            // 10. Toast Bar
            BuildToastBar();
        }

        private void BuildTopLeftRadialDock()
        {
            var dockRt = CreateRect("TopLeftRadialDock", transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(190f, 390f));

            // Glowing blue semicircle hub on left edge
            var hubRt = CreateRect("RadialHub", dockRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(4f, -196f), new Vector2(168f, 168f));
            var hubImg = hubRt.gameObject.AddComponent<Image>();
            hubImg.sprite = GetTeamSprite("team_bg_xiangke");
            hubImg.preserveAspect = true;

            (string label, Vector2 pos, Color col, int state)[] nodes =
            {
                ("Medals", new Vector2(8f, -16f),   new Color(0.45f, 1f, 0.52f), 2), // Unlocked emblem
                ("Fence",  new Vector2(82f, -94f),  new Color(0.55f, 0.90f, 1f), 1), // '+' add slot
                ("Berry",  new Vector2(82f, -220f), new Color(0.95f, 0.58f, 0.95f), 0), // Locked
                ("Field",  new Vector2(8f, -296f),  new Color(1f, 0.85f, 0.35f), 0), // Locked
            };

            foreach (var n in nodes)
            {
                var tileRt = CreateRect($"Dock_{n.label}", dockRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), n.pos, new Vector2(76f, 84f));
                var bgImg = tileRt.gameObject.AddComponent<Image>();
                bgImg.sprite = GetTeamSprite("team_duiwu_cube_1");
                bgImg.color = n.state == 2 ? new Color(0.45f, 0.85f, 0.45f, 0.95f) : new Color(0.28f, 0.42f, 0.55f, 0.88f);

                // Authentic icon / '+' / padlock overlay matching Reference Image 1
                var icRt = CreateRect("Icon", tileRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(36f, 38f));
                var icImg = icRt.gameObject.AddComponent<Image>();
                icImg.sprite = n.state == 0 ? GetTeamSprite("team_lock_01")
                    : (n.state == 1 ? GetTeamSprite("team_plus") : GetTeamSprite("team_button_smalllight"));
                icImg.preserveAspect = true;

                var lbl = CreateText("Lbl", tileRt, n.label, 19, FontStyle.Bold, TextAnchor.LowerCenter, n.col);
                Stretch(lbl.rectTransform, -4f, -2f, 4f, 0f);
                AddShadow(lbl.gameObject);

                string captured = n.label;
                tileRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                    ShowToast($"{captured} — Team Support Slot"));
            }
        }

        private void BuildTopCenterTeamHeader()
        {
            var hdrRt = CreateRect("TopTeamSelector", transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-42f, 4f), new Vector2(468f, 162f));
            var hdrImg = hdrRt.gameObject.AddComponent<Image>();
            hdrImg.sprite = GetTeamSprite("team_duiwu_cube_4");
            hdrImg.preserveAspect = false;

            // Left '[1]' Team Number Badge
            var numRt = CreateRect("TeamNumBadge", hdrRt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(40f, -6f), new Vector2(56f, 56f));
            _imgTeamNumBadge = numRt.gameObject.AddComponent<Image>();
            _imgTeamNumBadge.sprite = GetTeamSprite("team_team_1");
            _imgTeamNumBadge.preserveAspect = true;

            // Center "Team 1(In Battle)" label
            _txtTeamHeaderTitle = CreateText("TxtTeamTitle", hdrRt, "Team 1(In Battle)", 24, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.92f, 0.99f, 1f));
            _txtTeamHeaderTitle.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            _txtTeamHeaderTitle.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            _txtTeamHeaderTitle.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _txtTeamHeaderTitle.rectTransform.anchoredPosition = new Vector2(-4f, -6f);
            _txtTeamHeaderTitle.rectTransform.sizeDelta = new Vector2(-190f, 44f);
            AddShadow(_txtTeamHeaderTitle.gameObject);

            // Right cyan 'v' dropdown button
            var dropRt = CreateRect("BtnTeamDropdown", hdrRt, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-50f, -6f), new Vector2(62f, 66f));
            var dropImg = dropRt.gameObject.AddComponent<Image>();
            dropImg.sprite = GetTeamSprite("team_duiwu_button");
            dropImg.preserveAspect = true;
            dropRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                if (_teamDropdownPopup != null)
                {
                    bool next = !_teamDropdownPopup.activeSelf;
                    _teamDropdownPopup.SetActive(next);
                    if (next) _teamDropdownPopup.transform.SetAsLastSibling();
                }
            });

            // Dropdown list for Team 1..4 — parented to root transform so PedestalHitZone NEVER blocks Team 3 & Team 4!
            _teamDropdownPopup = new GameObject("TeamDropdownPopup");
            _teamDropdownPopup.transform.SetParent(transform, false);
            var dpRt = _teamDropdownPopup.AddComponent<RectTransform>();
            dpRt.anchorMin = new Vector2(0.5f, 1f);
            dpRt.anchorMax = new Vector2(0.5f, 1f);
            dpRt.pivot = new Vector2(0.5f, 1f);
            dpRt.anchoredPosition = new Vector2(-42f, -152f);
            dpRt.sizeDelta = new Vector2(360f, 220f);
            var dpBg = _teamDropdownPopup.AddComponent<Image>();
            dpBg.sprite = GetTeamSprite("team_bg_bottom");
            dpBg.color = new Color(0.95f, 0.98f, 1f, 0.96f);

            for (int t = 0; t < 4; t++)
            {
                int captured = t;
                var rowRt = CreateRect($"OptTeam_{t}", dpRt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f - t * 50f), new Vector2(-20f, 44f));
                rowRt.gameObject.AddComponent<Image>().color = t == 0 ? new Color(0.14f, 0.52f, 0.72f, 0.85f) : new Color(0.06f, 0.18f, 0.30f, 0.85f);
                rowRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    _activeTeamIdx = captured;
                    _teamDropdownPopup.SetActive(false);
                    CloseBottomTray();
                    RefreshAllUI();
                });
                string tLabel = t == 0 ? "Team 1 (In Battle)" : $"Team {t + 1}";
                var tTxt = CreateText("Lbl", rowRt, tLabel, 22, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
                Stretch(tTxt.rectTransform, 8f, 0f, -8f, 0f);
                tTxt.raycastTarget = false;
            }
            _teamDropdownPopup.SetActive(false);
        }

        private void BuildTopRightSupportCard()
        {
            var supRt = CreateRect("TopRightSupportCard", transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-282f, -4f), new Vector2(186f, 248f));
            var supBg = supRt.gameObject.AddComponent<Image>();
            supBg.sprite = GetTeamSprite("team_bg_bottom");
            supBg.color = new Color(0.88f, 0.96f, 1f, 0.94f);
            supRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                _pageIdx = 1;
                CloseBottomTray();
                RefreshAllUI();
                ShowToast("Support Formation (Slots 4–6)");
            });

            // Inner dark box with cyan '+' and 'Support' label
            var innerRt = CreateRect("InnerBox", supRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -46f), new Vector2(138f, 134f));
            innerRt.gameObject.AddComponent<Image>().color = new Color(0.04f, 0.12f, 0.17f, 0.92f);

            var plusRt = CreateRect("SupPlus", innerRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(46f, 46f));
            var plusImg = plusRt.gameObject.AddComponent<Image>();
            plusImg.sprite = GetTeamSprite("team_plus");
            plusImg.preserveAspect = true;
            plusImg.raycastTarget = false;

            var supLbl = CreateText("TxtSupport", supRt, "Support", 22, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.88f, 0.96f, 1f));
            supLbl.rectTransform.anchorMin = new Vector2(0f, 0f);
            supLbl.rectTransform.anchorMax = new Vector2(1f, 0f);
            supLbl.rectTransform.pivot = new Vector2(0.5f, 0f);
            supLbl.rectTransform.anchoredPosition = new Vector2(0f, 18f);
            supLbl.rectTransform.sizeDelta = new Vector2(0f, 34f);
            supLbl.raycastTarget = false;
            AddShadow(supLbl.gameObject);
        }

        private void BuildThreePedestalOverlays()
        {
            float[] xOffsets = { -585f, 0f, 585f };
            for (int i = 0; i < 3; i++)
            {
                int captured = i;
                var zoneRt = CreateRect($"PedestalHitZone_{i}", transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(xOffsets[i], -62f), new Vector2(520f, 700f));
                var hitImg = zoneRt.gameObject.AddComponent<Image>();
                hitImg.color = new Color(1f, 1f, 1f, 0.004f); // Invisible raycast target
                zoneRt.gameObject.AddComponent<Button>().onClick.AddListener(() => OpenBottomTrayForSlot(captured));

                // Empty State: authentic cyan '+' + 'Add' on subtle dark bar (Reference Image 1)
                var addGo = new GameObject("AddGroup");
                addGo.transform.SetParent(zoneRt, false);
                var addRt = addGo.AddComponent<RectTransform>();
                addRt.anchorMin = new Vector2(0.5f, 0.5f);
                addRt.anchorMax = new Vector2(0.5f, 0.5f);
                addRt.pivot = new Vector2(0.5f, 0.5f);
                addRt.anchoredPosition = new Vector2(0f, 80f);
                addRt.sizeDelta = new Vector2(220f, 120f);
                _slotAddGroups[i] = addGo;

                var plusRt = CreateRect("PlusIcon", addRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(44f, 44f));
                var plusImg = plusRt.gameObject.AddComponent<Image>();
                plusImg.sprite = GetTeamSprite("team_plus");
                plusImg.preserveAspect = true;
                plusImg.raycastTarget = false;

                var addBarRt = CreateRect("AddDarkBar", addRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(210f, 52f));
                var addBarImg = addBarRt.gameObject.AddComponent<Image>();
                addBarImg.color = new Color(0.01f, 0.04f, 0.09f, 0.72f);
                addBarImg.raycastTarget = false;

                var addTxt = CreateText("TxtAdd", addBarRt, "Add", 36, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
                Stretch(addTxt.rectTransform, 0f, 0f, 0f, 0f);
                addTxt.raycastTarget = false;
                AddShadow(addTxt.gameObject);

                // Occupied State (Exact 1:1 Match to Reference Screenshot: Power + Element/Lv/NamePlate/Item + Change Button!)
                var infoGo = new GameObject("OccupiedInfo");
                infoGo.transform.SetParent(zoneRt, false);
                var infoRt = infoGo.AddComponent<RectTransform>();
                infoRt.anchorMin = new Vector2(0.5f, 0f);
                infoRt.anchorMax = new Vector2(0.5f, 0f);
                infoRt.pivot = new Vector2(0.5f, 0f);
                infoRt.anchoredPosition = new Vector2(0f, 4f);
                infoRt.sizeDelta = new Vector2(520f, 250f);
                _slotInfoGroups[i] = infoGo;

                // 1. "Power 111127" right across the front rim of the pedestal
                _slotPowerTexts[i] = CreateText("TxtPower", infoRt, "<color=#FFBE3B>Power</color> 111127", 30, FontStyle.BoldAndItalic, TextAnchor.MiddleCenter, new Color(1f, 0.98f, 0.88f));
                _slotPowerTexts[i].supportRichText = true;
                _slotPowerTexts[i].rectTransform.anchorMin = new Vector2(0.5f, 1f);
                _slotPowerTexts[i].rectTransform.anchorMax = new Vector2(0.5f, 1f);
                _slotPowerTexts[i].rectTransform.pivot = new Vector2(0.5f, 1f);
                _slotPowerTexts[i].rectTransform.anchoredPosition = new Vector2(0f, -6f);
                _slotPowerTexts[i].rectTransform.sizeDelta = new Vector2(400f, 42f);
                _slotPowerTexts[i].raycastTarget = false;
                var pOl = _slotPowerTexts[i].gameObject.AddComponent<Outline>();
                pOl.effectColor = new Color(0f, 0.04f, 0.12f, 0.95f);
                pOl.effectDistance = new Vector2(1.8f, -1.8f);

                // 2. Horizontal Info Bar directly underneath pedestal: Element Pills | Lv.30 | Name Plate | Carry Item Slot
                var barRt = CreateRect("InfoBarRow", infoRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -62f), new Vector2(496f, 68f));
                var barBg = barRt.gameObject.AddComponent<Image>();
                barBg.sprite = GetTeamSprite("team_di_zhanli");
                barBg.color = new Color(0.85f, 0.96f, 1f, 0.88f);
                barBg.raycastTarget = false;

                // 2a. 1 or 2 stacked Element pills on far-left
                for (int eIdx = 0; eIdx < 2; eIdx++)
                {
                    var eRt = CreateRect($"Ele_{eIdx}", barRt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(4f, eIdx == 0 ? 15f : -15f), new Vector2(82f, 30f));
                    var eImg = eRt.gameObject.AddComponent<Image>();
                    eImg.preserveAspect = true;
                    eImg.raycastTarget = false;
                    _slotEleImgs[i, eIdx] = eImg;
                }

                // 2b. "Lv.30" silver-white badge
                var lvRt = CreateRect("LvBadge", barRt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(88f, 0f), new Vector2(78f, 44f));
                var lvBg = lvRt.gameObject.AddComponent<Image>();
                lvBg.color = new Color(0.84f, 0.90f, 0.96f, 0.95f);
                lvBg.raycastTarget = false;
                _slotLvTexts[i] = CreateText("TxtLv", lvRt, "Lv.30", 22, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.16f, 0.22f, 0.30f));
                Stretch(_slotLvTexts[i].rectTransform, 2f, 2f, -2f, -2f);
                _slotLvTexts[i].raycastTarget = false;

                // 2c. Cyan Name Plate ("Charizard +9", "Psyduck", "Elekid")
                var nameRt = CreateRect("NamePlate", barRt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(168f, 0f), new Vector2(246f, 50f));
                var nameImg = nameRt.gameObject.AddComponent<Image>();
                nameImg.sprite = GetTeamSprite("pdx_name_plate") ?? GetTeamSprite("team_duiwu_cube_1");
                nameImg.raycastTarget = false;
                _slotNameTexts[i] = CreateText("TxtName", nameRt, "Charizard", 23, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
                Stretch(_slotNameTexts[i].rectTransform, 8f, 2f, -8f, -2f);
                _slotNameTexts[i].raycastTarget = false;
                AddShadow(_slotNameTexts[i].gameObject);

                // 2d. Far-right Held Item / Carry Prop hexagon slot with "+5" green badge
                var itemRt = CreateRect("CarryItemSlot", barRt, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(4f, 0f), new Vector2(78f, 78f));
                var itemFr = itemRt.gameObject.AddComponent<Image>();
                itemFr.sprite = GetTeamSprite("pdx_frame_gold") ?? GetTeamSprite("team_duiwu_cube_1");
                itemFr.raycastTarget = false;

                var itemIcGo = new GameObject("Icon");
                itemIcGo.transform.SetParent(itemRt, false);
                Stretch(itemIcGo.AddComponent<RectTransform>(), 8f, 8f, -8f, -8f);
                _slotItemIcons[i] = itemIcGo.AddComponent<Image>();
                _slotItemIcons[i].preserveAspect = true;
                _slotItemIcons[i].raycastTarget = false;

                _slotItemPlusTexts[i] = CreateText("TxtPlus", itemRt, "+3", 20, FontStyle.Bold, TextAnchor.UpperRight, new Color(0.55f, 1f, 0.40f));
                Stretch(_slotItemPlusTexts[i].rectTransform, 0f, 0f, -4f, -2f);
                _slotItemPlusTexts[i].raycastTarget = false;
                var plOl = _slotItemPlusTexts[i].gameObject.AddComponent<Outline>();
                plOl.effectColor = new Color(0f, 0.12f, 0.02f, 0.95f);
                plOl.effectDistance = new Vector2(1.4f, -1.4f);

                // 3. Authentic Cyan Hexagonal "Change" Button directly below the Info Bar
                var chgRt = CreateRect("BtnChange", infoRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(194f, 68f));
                var chgImg = chgRt.gameObject.AddComponent<Image>();
                chgImg.sprite = GetTeamSprite("team_button_small");
                chgRt.gameObject.AddComponent<Button>().onClick.AddListener(() => OpenBottomTrayForSlot(captured));
                var chgLbl = CreateText("Lbl", chgRt, "Change", 26, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
                Stretch(chgLbl.rectTransform, 6f, 4f, -6f, -4f);
                AddShadow(chgLbl.gameObject);
                _slotChangeBtnGos[i] = chgRt.gameObject;
            }
        }

        private void BuildBottomSelectionTray()
        {
            _bottomTrayGo = new GameObject("BottomSelectionTray");
            _bottomTrayGo.transform.SetParent(transform, false);
            var trayRt = _bottomTrayGo.AddComponent<RectTransform>();
            trayRt.anchorMin = new Vector2(0f, 0f);
            trayRt.anchorMax = new Vector2(1f, 0f);
            trayRt.pivot = new Vector2(0.5f, 0f);
            trayRt.anchoredPosition = Vector2.zero;
            trayRt.sizeDelta = new Vector2(0f, 152f);

            var bgImg = _bottomTrayGo.AddComponent<Image>();
            bgImg.sprite = GetTeamSprite("team_bg_bottom");
            bgImg.color = new Color(0.96f, 0.98f, 1f, 0.98f);

            // Bottom-Left: Cyan '▸' + 'AllAttribute' filter button (Reference Image 2)
            var filterRt = CreateRect("BtnAllAttribute", trayRt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, -4f), new Vector2(218f, 68f));
            filterRt.gameObject.AddComponent<Image>().color = new Color(0.08f, 0.14f, 0.20f, 0.94f);
            filterRt.gameObject.AddComponent<Button>().onClick.AddListener(CycleTrayElementFilter);

            var triRt = CreateRect("TriBox", filterRt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(48f, 56f));
            triRt.gameObject.AddComponent<Image>().sprite = GetTeamSprite("pdx_btn_collapse");

            _txtTrayFilterLbl = CreateText("TxtFilter", filterRt, "AllAttribute", 22, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            Stretch(_txtTrayFilterLbl.rectTransform, 58f, 4f, -6f, -4f);

            // Center Horizontal Scrollable Roster of Owned Pokémon
            var scrollRt = CreateRect("RosterScroll", trayRt, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            scrollRt.offsetMin = new Vector2(246f, 14f);
            scrollRt.offsetMax = new Vector2(-246f, -14f);
            scrollRt.gameObject.AddComponent<Image>().color = new Color(0.02f, 0.05f, 0.09f, 0.72f);
            scrollRt.gameObject.AddComponent<Mask>().showMaskGraphic = true;

            _trayRosterContent = CreateRect("Content", scrollRt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(400f, 118f));
            var sr = scrollRt.gameObject.AddComponent<ScrollRect>();
            sr.viewport = scrollRt;
            sr.content = _trayRosterContent;
            sr.horizontal = true;
            sr.vertical = false;
            sr.movementType = ScrollRect.MovementType.Clamped;

            // Bottom-Right: Authentic Glossy Cyan 'Back' Button (Reference Image 2)
            var backRt = CreateRect("BtnTrayBack", trayRt, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-16f, -2f), new Vector2(204f, 100f));
            var backImg = backRt.gameObject.AddComponent<Image>();
            backImg.sprite = GetTeamSprite("team_button_blue");
            backImg.preserveAspect = true;
            backRt.gameObject.AddComponent<Button>().onClick.AddListener(CloseBottomTray);

            var backLbl = CreateText("Lbl", backRt, "Back", 30, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.95f, 1f, 1f));
            Stretch(backLbl.rectTransform, 6f, 6f, -6f, -6f);
            AddShadow(backLbl.gameObject);

            _bottomTrayGo.SetActive(false);
        }

        private void BuildElementChartPopup()
        {
            _elementPopupGo = new GameObject("ElementChartPopup");
            _elementPopupGo.transform.SetParent(transform, false);
            Stretch(_elementPopupGo.AddComponent<RectTransform>(), 0f, 0f, 0f, 0f);

            // Dimmed backdrop
            var dimImg = _elementPopupGo.AddComponent<Image>();
            dimImg.color = new Color(0f, 0.02f, 0.06f, 0.65f);
            _elementPopupGo.AddComponent<Button>().onClick.AddListener(() => _elementPopupGo.SetActive(false));

            // Main Dialog Box matching Reference Image 3
            var dlgRt = CreateRect("ElementDialogFrame", _elementPopupGo.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-24f, 0f), new Vector2(1180f, 896f));
            var dlgBg = dlgRt.gameObject.AddComponent<Image>();
            dlgBg.sprite = GetTeamSprite("team_bg_bottom");
            dlgBg.color = new Color(0.95f, 0.98f, 1f, 0.99f);
            // Swallow clicks inside dialog
            dlgRt.gameObject.AddComponent<Button>().transition = Selectable.Transition.None;

            // Golden 'X' Close button top-right
            var xRt = CreateRect("BtnCloseEle", dlgRt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20f, -20f), new Vector2(58f, 58f));
            var xImg = xRt.gameObject.AddComponent<Image>();
            xImg.sprite = GetTeamSprite("team_close_01");
            xImg.color = new Color(1f, 0.92f, 0.45f, 1f);
            xImg.preserveAspect = true;
            xRt.gameObject.AddComponent<Button>().onClick.AddListener(() => _elementPopupGo.SetActive(false));

            // Top 4x5 Grid of all 20 Authentic Horizontal Element Pills
            float startX = 186f;
            float startY = -98f;
            float stepX = 162f;
            float stepY = 82f;
            for (int i = 0; i < 20; i++)
            {
                int row = i / 5;
                int col = i % 5;
                int captured = i;
                var pillRt = CreateRect($"ElePill_{i}", dlgRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                    new Vector2(startX + col * stepX, startY - row * stepY), new Vector2(150f, 66f));
                var pImg = pillRt.gameObject.AddComponent<Image>();
                pImg.sprite = GetTeamSprite($"team_button_ele_{i + 1}");
                pImg.preserveAspect = true;
                pillRt.gameObject.AddComponent<Button>().onClick.AddListener(() => SelectElementInChart(captured));
                _eleButtonRts[i] = pillRt;
            }

            // Golden selection highlight frame (team_shuxing_xuanzhongkuang)
            _eleHighlightRt = CreateRect("SelectedEleHighlight", dlgRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                _eleButtonRts[0].anchoredPosition, new Vector2(166f, 80f));
            var hlImg = _eleHighlightRt.gameObject.AddComponent<Image>();
            hlImg.sprite = GetTeamSprite("team_shuxing_xuanzhongkuang");
            hlImg.preserveAspect = false;
            hlImg.raycastTarget = false;

            // Bottom ATK / DEF Effectiveness Table Box
            var tblRt = CreateRect("EffectivenessTable", dlgRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(1136f, 444f));
            tblRt.gameObject.AddComponent<Image>().color = new Color(0.05f, 0.16f, 0.25f, 0.94f);

            // Selected Element Header Strip ("Normal")
            var hdrStrip = CreateRect("SelectedEleBar", tblRt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 54f));
            hdrStrip.gameObject.AddComponent<Image>().color = new Color(0.42f, 0.56f, 0.44f, 0.85f);
            _txtSelectedEleTitle = CreateText("TxtEleTitle", hdrStrip, "Normal", 30, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            Stretch(_txtSelectedEleTitle.rectTransform, 0f, 0f, 0f, 0f);
            AddShadow(_txtSelectedEleTitle.gameObject);

            // Left Labels: ATK & DEF
            var atkLbl = CreateText("LblATK", tblRt, "AT\nK", 26, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            atkLbl.rectTransform.anchorMin = new Vector2(0f, 1f);
            atkLbl.rectTransform.anchorMax = new Vector2(0f, 1f);
            atkLbl.rectTransform.pivot = new Vector2(0f, 1f);
            atkLbl.rectTransform.anchoredPosition = new Vector2(6f, -190f);
            atkLbl.rectTransform.sizeDelta = new Vector2(62f, 118f);

            var defLbl = CreateText("LblDEF", tblRt, "DE\nF", 26, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            defLbl.rectTransform.anchorMin = new Vector2(0f, 1f);
            defLbl.rectTransform.anchorMax = new Vector2(0f, 1f);
            defLbl.rectTransform.pivot = new Vector2(0f, 1f);
            defLbl.rectTransform.anchoredPosition = new Vector2(6f, -314f);
            defLbl.rectTransform.sizeDelta = new Vector2(62f, 118f);

            // 20 Columns: Vertical rotated element pill + ATK cell + DEF cell
            float colStartX = 76f;
            float colStep = 52.5f;
            for (int c = 0; c < 20; c++)
            {
                float cx = colStartX + c * colStep;
                // Alternating subtle column shading
                if (c % 2 == 1)
                {
                    var stripe = CreateRect($"ColShade_{c}", tblRt, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(cx - 2f, -27f), new Vector2(51f, -54f));
                    stripe.gameObject.AddComponent<Image>().color = new Color(0.28f, 0.62f, 0.72f, 0.16f);
                }

                // Vertical rotated pill
                var vPillRt = CreateRect($"VPill_{c}", tblRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(cx, -62f), new Vector2(46f, 122f));
                var vpImg = vPillRt.gameObject.AddComponent<Image>();
                vpImg.sprite = GetTeamSprite(VerticalElementSprites[c]);
                vpImg.preserveAspect = true;

                // ATK Badge cell
                var atkRt = CreateRect($"AtkCell_{c}", tblRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(cx, -190f), new Vector2(46f, 116f));
                _atkRowBadges[c] = atkRt.gameObject.AddComponent<Image>();
                _atkRowBadges[c].preserveAspect = false;
                _atkRowBadges[c].enabled = false;

                // DEF Badge cell
                var defRt = CreateRect($"DefCell_{c}", tblRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(cx, -314f), new Vector2(46f, 116f));
                _defRowBadges[c] = defRt.gameObject.AddComponent<Image>();
                _defRowBadges[c].preserveAspect = false;
                _defRowBadges[c].enabled = false;
            }

            _elementPopupGo.SetActive(false);
        }

        private void BuildToastBar()
        {
            _toastGo = new GameObject("TeamToast");
            _toastGo.transform.SetParent(transform, false);
            var rt = _toastGo.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -152f);
            rt.sizeDelta = new Vector2(540f, 46f);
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
            _toastHideAt = Time.unscaledTime + 2.4f;
        }

        // =========================================================================
        // INTERACTIONS & LIVE REFRESH
        // =========================================================================
        private void OpenBottomTrayForSlot(int localSlotIdx)
        {
            _editingLocalSlot = localSlotIdx;
            if (_stage3D != null) _stage3D.SetHighlightedSlot(localSlotIdx);
            if (_bottomTrayGo != null) _bottomTrayGo.SetActive(true);
            if (_teamDropdownPopup != null) _teamDropdownPopup.SetActive(false);
            RefreshAllUI();
            RebuildTrayRoster();
        }

        private void CloseBottomTray()
        {
            _editingLocalSlot = -1;
            if (_stage3D != null) _stage3D.SetHighlightedSlot(-1);
            if (_bottomTrayGo != null) _bottomTrayGo.SetActive(false);
            RefreshAllUI();
        }

        private void CycleTrayElementFilter()
        {
            _trayElementFilterIdx++;
            if (_trayElementFilterIdx >= 18) _trayElementFilterIdx = -1;
            if (_txtTrayFilterLbl != null)
                _txtTrayFilterLbl.text = _trayElementFilterIdx < 0 ? "AllAttribute" : ElementNames[_trayElementFilterIdx];
            RebuildTrayRoster();
        }

        private void OpenElementPopup()
        {
            if (_elementPopupGo == null) return;
            _elementPopupGo.SetActive(true);
            SelectElementInChart(_selectedElementIdx);
        }

        private void SelectElementInChart(int eleIdx)
        {
            _selectedElementIdx = Mathf.Clamp(eleIdx, 0, 19);
            if (_eleHighlightRt != null && _eleButtonRts[_selectedElementIdx] != null)
                _eleHighlightRt.anchoredPosition = _eleButtonRts[_selectedElementIdx].anchoredPosition;
            if (_txtSelectedEleTitle != null)
                _txtSelectedEleTitle.text = ElementNames[_selectedElementIdx];

            var sp2x = GetTeamSprite("team_liebiao_2bei");
            var spHalf = GetTeamSprite("team_liebiao_jianban");
            var spZero = GetTeamSprite("team_liebiao_wuxiao");

            for (int col = 0; col < 20; col++)
            {
                int atkVal = TypeChart[_selectedElementIdx, col];
                BindEffectCell(_atkRowBadges[col], atkVal, sp2x, spHalf, spZero);

                int defVal = TypeChart[col, _selectedElementIdx];
                BindEffectCell(_defRowBadges[col], defVal, sp2x, spHalf, spZero);
            }
        }

        private static void BindEffectCell(Image img, int mult, Sprite sp2x, Sprite spHalf, Sprite spZero)
        {
            if (img == null) return;
            if (mult == 2) { img.sprite = sp2x; img.enabled = sp2x != null; }
            else if (mult == -1) { img.sprite = spHalf; img.enabled = spHalf != null; }
            else if (mult == 0) { img.sprite = spZero; img.enabled = spZero != null; }
            else { img.enabled = false; }
        }

        private void RefreshAllUI()
        {
            var preset = _teamPresetPetIds[_activeTeamIdx];

            // Header badge & title
            if (_imgTeamNumBadge != null)
                _imgTeamNumBadge.sprite = GetTeamSprite($"team_team_{_activeTeamIdx + 1}");
            if (_txtTeamHeaderTitle != null)
                _txtTeamHeaderTitle.text = _activeTeamIdx == 0 ? "Team 1(In Battle)" : $"Team {_activeTeamIdx + 1}";

            // Paging arrows
            if (_btnPageRight != null) _btnPageRight.SetActive(_pageIdx == 0);
            if (_btnPageLeft != null) _btnPageLeft.SetActive(_pageIdx == 1);

            // Compute Total Power of active preset
            long totalPower = 0;
            for (int s = 0; s < 6; s++)
            {
                int pid = preset[s];
                if (pid <= 0) continue;
                totalPower += ComputePetPower(pid);
            }
            if (_txtTotalPower != null)
                _txtTotalPower.text = totalPower.ToString("N0");

            // Update 3 visible pedestals & 3D models (Exact 1:1 Reference Layout: Power + Element/Lv/Name/Item + Change)
            bool trayOpen = _editingLocalSlot >= 0;
            for (int local = 0; local < 3; local++)
            {
                int globalSlot = _pageIdx * 3 + local;
                int pid = preset[globalSlot];
                bool occupied = pid > 0;

                if (_slotAddGroups[local] != null) _slotAddGroups[local].SetActive(!occupied);
                if (_slotInfoGroups[local] != null) _slotInfoGroups[local].SetActive(occupied);
                if (_slotChangeBtnGos[local] != null) _slotChangeBtnGos[local].SetActive(occupied && !trayOpen);

                if (occupied)
                {
                    _pdxByPetId.TryGetValue(pid, out var pdx);
                    long pwr = ComputePetPower(pid);
                    var teamSlot = AuthenticGameDataManager.Player?.team?.Find(x => x != null && x.petId == pid);
                    int lv = teamSlot != null ? teamSlot.level : 30;
                    int plusRank = teamSlot != null ? Mathf.Max(3, teamSlot.proRank + 2) : 3;

                    if (_slotPowerTexts[local] != null)
                        _slotPowerTexts[local].text = $"<color=#FFBE3B>Power</color> {pwr}";
                    if (_slotLvTexts[local] != null)
                        _slotLvTexts[local].text = $"Lv.{lv}";
                    if (_slotNameTexts[local] != null)
                        _slotNameTexts[local].text = pdx != null ? pdx.name : $"Pokémon #{pid}";

                    // Element pills (1 centered or 2 stacked)
                    int eleCount = (pdx != null && pdx.elements != null) ? Mathf.Min(2, pdx.elements.Length) : 0;
                    for (int eIdx = 0; eIdx < 2; eIdx++)
                    {
                        var eImg = _slotEleImgs[local, eIdx];
                        if (eImg == null) continue;
                        if (eIdx < eleCount)
                        {
                            var spEle = GetTeamSprite($"pdx_ele_{pdx.elements[eIdx]}");
                            eImg.sprite = spEle;
                            eImg.enabled = spEle != null;
                            eImg.rectTransform.anchoredPosition = new Vector2(4f, eleCount == 1 ? 0f : (eIdx == 0 ? 15f : -15f));
                        }
                        else
                        {
                            eImg.enabled = false;
                        }
                    }

                    // Carry Item icon + "+N" badge
                    if (_slotItemIcons[local] != null)
                    {
                        Sprite eqSp = null;
                        if (teamSlot != null && !string.IsNullOrEmpty(teamSlot.equippedItemId))
                        {
                            var eq = AuthenticGameDataManager.GetEquip(teamSlot.equippedItemId);
                            if (eq != null && !string.IsNullOrEmpty(eq.iconKey))
                                eqSp = AuthenticGameDataManager.GetSprite(eq.iconKey);
                        }
                        if (eqSp == null && AuthenticGameDataManager.SkillsPro?.equips != null && AuthenticGameDataManager.SkillsPro.equips.Length > 0)
                        {
                            var eq = AuthenticGameDataManager.SkillsPro.equips[local % AuthenticGameDataManager.SkillsPro.equips.Length];
                            if (eq != null && !string.IsNullOrEmpty(eq.iconKey))
                                eqSp = AuthenticGameDataManager.GetSprite(eq.iconKey);
                        }
                        _slotItemIcons[local].sprite = eqSp ?? GetTeamSprite("pdx_btn_pokeball_gold");
                        _slotItemIcons[local].enabled = _slotItemIcons[local].sprite != null;
                    }
                    if (_slotItemPlusTexts[local] != null)
                        _slotItemPlusTexts[local].text = $"+{plusRank}";

                    if (_stage3D != null)
                        _stage3D.SetSlotModel(local, pdx != null ? pdx.modelKey : null, pdx != null ? pdx.rarity : "", pdx != null ? pdx.elements : null);
                }
                else
                {
                    if (_stage3D != null)
                        _stage3D.SetSlotModel(local, null);
                }
            }
        }

        private void RebuildTrayRoster()
        {
            if (_trayRosterContent == null) return;
            for (int i = _trayRosterContent.childCount - 1; i >= 0; i--)
                Destroy(_trayRosterContent.GetChild(i).gameObject);

            AuthenticGameDataManager.EnsureInitialized();
            AuthenticGameDataManager.SyncOwnedPetIdsFromTeam();
            var ownedIds = new List<int>(AuthenticGameDataManager.Player.ownedPetIds);
            var preset = _teamPresetPetIds[_activeTeamIdx];
            int targetGlobalSlot = _pageIdx * 3 + Mathf.Max(0, _editingLocalSlot);
            int curSlotPid = preset[targetGlobalSlot];

            float x = 12f;
            float cardW = 104f;
            float gap = 12f;

            // If current pedestal already has a Pokémon, show a 'Remove' card first
            if (curSlotPid > 0)
            {
                var remRt = CreateRect("Card_Remove", _trayRosterContent, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(x, 0f), new Vector2(cardW, 104f));
                remRt.gameObject.AddComponent<Image>().color = new Color(0.45f, 0.12f, 0.14f, 0.94f);
                remRt.gameObject.AddComponent<Button>().onClick.AddListener(() => AssignPetToEditingSlot(0));
                var rLbl = CreateText("Lbl", remRt, "Remove\nSlot", 20, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
                Stretch(rLbl.rectTransform, 4f, 4f, -4f, -4f);
                x += cardW + gap;
            }

            var spFight = GetTeamSprite("team_duiwu_cube_6");
            var spSupport = GetTeamSprite("team_duiwu_cube_7");

            for (int i = 0; i < ownedIds.Count; i++)
            {
                int pid = ownedIds[i];
                _pdxByPetId.TryGetValue(pid, out var pdx);

                var cardRt = CreateRect($"Roster_{pid}", _trayRosterContent, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(x, 0f), new Vector2(cardW, 104f));
                cardRt.gameObject.AddComponent<Image>().color = new Color(0.08f, 0.13f, 0.20f, 0.96f);

                var portGo = new GameObject("Portrait");
                portGo.transform.SetParent(cardRt, false);
                Stretch(portGo.AddComponent<RectTransform>(), 5f, 5f, -5f, -5f);
                var pImg = portGo.AddComponent<Image>();
                pImg.sprite = GetHeadSprite(pid);
                pImg.preserveAspect = true;
                pImg.enabled = pImg.sprite != null;

                var frGo = new GameObject("Frame");
                frGo.transform.SetParent(cardRt, false);
                Stretch(frGo.AddComponent<RectTransform>(), 0f, 0f, 0f, 0f);
                var frImg = frGo.AddComponent<Image>();
                frImg.sprite = GetTeamSprite("pdx_frame_gold") ?? GetTeamSprite("team_duiwu_cube_1");

                // Show Fight/Support badge if already in active team
                int inSlot = Array.IndexOf(preset, pid);
                if (inSlot >= 0)
                {
                    var ribRt = CreateRect("Ribbon", cardRt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(46f, 46f));
                    var ribImg = ribRt.gameObject.AddComponent<Image>();
                    ribImg.sprite = inSlot < 3 ? spFight : spSupport;
                    ribImg.preserveAspect = true;
                }

                int capturedPid = pid;
                cardRt.gameObject.AddComponent<Button>().onClick.AddListener(() => AssignPetToEditingSlot(capturedPid));
                x += cardW + gap;
            }

            _trayRosterContent.sizeDelta = new Vector2(Mathf.Max(400f, x + 12f), 118f);
        }

        private void AssignPetToEditingSlot(int pid)
        {
            if (_editingLocalSlot < 0) return;
            int globalSlot = _pageIdx * 3 + _editingLocalSlot;
            var preset = _teamPresetPetIds[_activeTeamIdx];

            if (pid > 0)
            {
                // If already in another slot of this team, swap slots cleanly!
                int prevIdx = Array.IndexOf(preset, pid);
                if (prevIdx >= 0 && prevIdx != globalSlot)
                    preset[prevIdx] = preset[globalSlot];
            }
            preset[globalSlot] = pid;

            PushActivePresetToPlayerTeam();
            RefreshAllUI();
            RebuildTrayRoster();
        }

        private long ComputePetPower(int petId)
        {
            if (_pdxByPetId.TryGetValue(petId, out var e))
            {
                int bst = e.hp + e.patk + e.pdef + e.spatk + e.spdef + e.speed;
                return bst * 85L + 12400L;
            }
            return 42800L;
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
            s.effectDistance = new Vector2(1.5f, -1.5f);
        }
    }
}
