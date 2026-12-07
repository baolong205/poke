using System;
using System.Collections.Generic;
using PokeMaster.CameraSystem;
using PokeMaster.Data;
using PokeMaster.Map;
using PokeMaster.Network;
using PokeMaster.Player;
using UnityEngine;
using UnityEngine.UI;

namespace PokeMaster.UI
{
    /// <summary>
    /// Complete Main City HUD & Authentic Functional Window System reproducing
    /// the original Pokedaichien (2723450440.upk / UI_HT_zhujiemian_android) interface 1:1.
    /// Connected to AuthenticGameDataManager, StoryNpcDialogueUI, and live GameServerClient (REST + WebSocket).
    /// </summary>
    public class MainGameHUDController : MonoBehaviour
    {
        [Serializable]
        public class FeatureIconEntry
        {
            public string featureId;
            public string titleEn;
            public string titleVi;
            public string category;
            public Button button;
            public Sprite iconSprite;
            public GameObject redDot;
        }

        [Header("Scene References")]
        [SerializeField] private string currentMapDisplayName = "Trung Tâm Chủ Thành";
        [SerializeField] private OriginalGameCamera gameCamera;
        [SerializeField] private PlayerMapController playerController;

        [Header("Top-Left Player & Currency HUD")]
        [SerializeField] private Text txtPlayerLevel;
        [SerializeField] private Text txtVipLevel;
        [SerializeField] private Text txtDiamond;
        [SerializeField] private Text txtGold;
        [SerializeField] private Text txtStamina;
        [SerializeField] private Button btnAvatar;
        [SerializeField] private Button btnVipBadge;
        [SerializeField] private Button btnAddDiamond;
        [SerializeField] private Button btnAddGold;
        [SerializeField] private Button btnAddStamina;
        [SerializeField] private Button btnMount;

        [Header("Collapsible Panels")]
        [SerializeField] private RectTransform topActivityRowsRoot;
        [SerializeField] private RectTransform questTrackerPanel;
        [SerializeField] private Button btnQuestCollapseToggle;
        [SerializeField] private RectTransform bottomTrayIconsRoot;
        [SerializeField] private Button btnBottomPlusToggle;
        [SerializeField] private RectTransform extraMenuDrawer;

        [Header("Registered Feature Icons")]
        [SerializeField] private List<FeatureIconEntry> featureIcons = new List<FeatureIconEntry>();

        [Header("Modal Window References")]
        [SerializeField] private GameObject modalOverlay;
        [SerializeField] private Image modalHeaderIcon;
        [SerializeField] private Text modalTitleText;
        [SerializeField] private Text modalSubtitleText;
        [SerializeField] private Text modalToastText;
        [SerializeField] private RectTransform modalTabBar;
        [SerializeField] private RectTransform modalContentArea;
        [SerializeField] private Button modalCloseButton;
        [SerializeField] private Button modalBackdropButton;

        [Header("Cached Sprites for Dynamic Content")]
        [SerializeField] private List<string> spriteKeys = new List<string>();
        [SerializeField] private List<Sprite> spriteValues = new List<Sprite>();

        [Header("3D Profile Stage Models (Mount, Costumes & Dolls)")]
        [SerializeField] private GameObject fallbackProtag3DPrefab;
        [SerializeField] private List<Profile3DCharacterManager.ModelPrefabEntry> profile3DModels = new List<Profile3DCharacterManager.ModelPrefabEntry>();

        private Dictionary<string, Sprite> _spriteLookup;
        private Font _uiFont;
        private Profile3DStageController _profile3DStage;
        private TrainerProfileWindow _trainerProfileWindow;
        private Pokedex3DStageController _pokedex3DStage;
        private PokedexWindow _pokedexWindow;
        private AuthenticActivitiesWindow _activitiesWindow;
        private AuthenticSevenDayGiftWindow _sevenDayGiftWindow;
        private AuthenticTeamWindow _teamWindow;
        private AuthenticShardWindow _shardWindow;
        private AuthenticFeatureWindowBuilder _authenticBuilder;
        private StoryNpcDialogueUI _npcDialogueUI;

        private AuthenticBottomPlusTray _bottomPlusTray;
        private bool _questCollapsed;
        private bool _extraDrawerOpen;
        internal void RefreshMailboxIfOpen()
        {
            if (_activeFeatureId == "Mailbox" && modalOverlay != null && modalOverlay.activeSelf) OpenFeatureWindow("Mailbox", _activeTabIndex);
        }
        private string _activeFeatureId = "";
        private int _activeTabIndex;
        private float _toastHideTime;

        public int GetDiamonds()
        {
            AuthenticGameDataManager.EnsureInitialized();
            return AuthenticGameDataManager.Player.diamonds;
        }

        public void UpdateMountButtonAvatar(string iconKey)
        {
            if (btnMount == null || string.IsNullOrEmpty(iconKey)) return;
            EnsureMountPortraitCircularMask();
            var portrait = btnMount.transform.Find("MountPortraitMask/MountPortrait") ?? btnMount.transform.Find("MountPortrait");
            if (portrait != null)
            {
                var img = portrait.GetComponent<Image>();
                var sp = GetSprite(iconKey);
                if (img != null && sp != null)
                {
                    img.sprite = sp;
                    img.preserveAspect = false;
                }
            }
        }

        private void EnsurePlayerAvatarFrameAuthentic()
        {
            if (btnAvatar == null) return;

            // Load 100% authentic default Custom Avatar Frame (TouXiangKuang_0.png) & silver oval Level Badge (TouXiangKuang_lv_0.png)
            Sprite customFrameSp = Resources.Load<Sprite>("GameData/ProfileStage/avatar_frame_default");
            if (customFrameSp == null)
            {
                var tex = Resources.Load<Texture2D>("GameData/ProfileStage/avatar_frame_default");
                if (tex != null) customFrameSp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            }
            Sprite customLvSp = Resources.Load<Sprite>("GameData/ProfileStage/avatar_lv_default");
            if (customLvSp == null)
            {
                var tex = Resources.Load<Texture2D>("GameData/ProfileStage/avatar_lv_default");
                if (tex != null) customLvSp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            }

            // 1:1 exact match to trimmed TouXiangKuang_0.png (196x194) & Reference Image!
            var rootRt = btnAvatar.GetComponent<RectTransform>();
            if (rootRt != null)
            {
                rootRt.anchoredPosition = new Vector2(10f, -8f);
                rootRt.sizeDelta = new Vector2(158f, 156f);
            }
            // Render Avatar frame cleanly ON TOP of the left edge of the VIP 0 cyan pill!
            btnAvatar.transform.SetAsLastSibling();

            // Root button Image is only for raycast target
            var baseImg = btnAvatar.GetComponent<Image>();
            if (baseImg != null)
            {
                baseImg.sprite = null;
                baseImg.color = new Color(0f, 0f, 0f, 0f);
            }

            // Ensure AvatarRing renders the authentic symmetrical metallic Custom Avatar Frame (TouXiangKuang_0)
            var ringTf = btnAvatar.transform.Find("AvatarRing");
            if (ringTf != null)
            {
                var ringRt = ringTf.GetComponent<RectTransform>();
                if (ringRt != null)
                {
                    ringRt.anchorMin = Vector2.zero;
                    ringRt.anchorMax = Vector2.one;
                    ringRt.offsetMin = Vector2.zero;
                    ringRt.offsetMax = Vector2.zero;
                }
                var ringImg = ringTf.GetComponent<Image>();
                var bezelSp = customFrameSp ?? GetSprite("kuang_touxiang_mask");
                if (ringImg != null && bezelSp != null)
                {
                    ringImg.sprite = bezelSp;
                    ringImg.color = Color.white;
                    ringImg.preserveAspect = true;
                    ringImg.raycastTarget = false;
                }
            }

            // Mask AvatarPortrait strictly inside the circular opening of TouXiangKuang_0
            var maskTf = btnAvatar.transform.Find("AvatarPortraitMask");
            var portraitTf = btnAvatar.transform.Find("AvatarPortraitMask/AvatarPortrait") ?? btnAvatar.transform.Find("AvatarPortrait");
            if (maskTf == null && portraitTf != null)
            {
                var maskGo = new GameObject("AvatarPortraitMask", typeof(RectTransform), typeof(Image), typeof(Mask));
                maskGo.transform.SetParent(btnAvatar.transform, false);
                maskGo.transform.SetSiblingIndex(0);
                maskTf = maskGo.transform;

                var mImg = maskGo.GetComponent<Image>();
                mImg.sprite = GetSprite("kuang_touxiang");
                mImg.raycastTarget = false;
                var mask = maskGo.GetComponent<Mask>();
                mask.showMaskGraphic = false;

                portraitTf.SetParent(maskTf, false);
            }

            if (maskTf != null)
            {
                var mRt = maskTf.GetComponent<RectTransform>();
                mRt.anchorMin = new Vector2(0.095f, 0.095f);
                mRt.anchorMax = new Vector2(0.905f, 0.905f);
                mRt.offsetMin = Vector2.zero;
                mRt.offsetMax = Vector2.zero;
            }
            if (portraitTf != null)
            {
                var pRt = portraitTf.GetComponent<RectTransform>();
                pRt.anchorMin = Vector2.zero;
                pRt.anchorMax = Vector2.one;
                pRt.offsetMin = Vector2.zero;
                pRt.offsetMax = Vector2.zero;
                var pImg = portraitTf.GetComponent<Image>();
                if (pImg != null)
                {
                    pImg.preserveAspect = false;
                    pImg.raycastTarget = false;
                }
            }

            // Authentic oval metallic silver Level Badge (TouXiangKuang_lv_0.png) at 7:30 rim, matching Reference Image 1:1!
            var lvTf = btnAvatar.transform.Find("LevelBadge");
            if (lvTf != null)
            {
                var lvRt = lvTf.GetComponent<RectTransform>();
                lvRt.anchorMin = new Vector2(0f, 0f);
                lvRt.anchorMax = new Vector2(0f, 0f);
                lvRt.pivot = new Vector2(0.5f, 0.5f);
                lvRt.anchoredPosition = new Vector2(28f, 18f);
                lvRt.sizeDelta = new Vector2(76f, 50f);
                lvRt.localScale = Vector3.one;
                lvTf.SetAsLastSibling();

                var lvImg = lvTf.GetComponent<Image>();
                if (lvImg != null)
                {
                    lvImg.enabled = customLvSp != null;
                    lvImg.sprite = customLvSp;
                    lvImg.type = Image.Type.Simple;
                    lvImg.color = Color.white;
                    lvImg.preserveAspect = false;
                    lvImg.raycastTarget = false;
                }
                if (txtPlayerLevel != null)
                {
                    var tRt = txtPlayerLevel.rectTransform;
                    tRt.anchorMin = Vector2.zero;
                    tRt.anchorMax = Vector2.one;
                    tRt.offsetMin = new Vector2(4f, 2f);
                    tRt.offsetMax = new Vector2(-4f, -2f);
                    txtPlayerLevel.fontSize = 25;
                    txtPlayerLevel.fontStyle = FontStyle.Bold;
                    txtPlayerLevel.alignment = TextAnchor.MiddleCenter;
                    txtPlayerLevel.color = Color.white;
                    txtPlayerLevel.raycastTarget = false;
                    var ol = txtPlayerLevel.GetComponent<Outline>() ?? txtPlayerLevel.gameObject.AddComponent<Outline>();
                    ol.effectColor = Color.black;
                    ol.effectDistance = new Vector2(2.0f, -2.0f);
                }
            }

            // Align AvatarRedDot cleanly at 1:30 rim matching Reference Image 1:1
            var dotTf = btnAvatar.transform.Find("AvatarRedDot");
            if (dotTf != null)
            {
                var drt = dotTf.GetComponent<RectTransform>();
                drt.anchorMin = new Vector2(1f, 1f);
                drt.anchorMax = new Vector2(1f, 1f);
                drt.pivot = new Vector2(0.5f, 0.5f);
                drt.anchoredPosition = new Vector2(-30f, -14f);
                drt.sizeDelta = new Vector2(32f, 36f);
                dotTf.SetAsLastSibling();
            }
        }

        /// <summary>
        /// Aligns Main City HUD spacing, proportions, currency pills, bottom horizontal bar
        /// (Mailbox, Illustration, Inherit, Flash, Shard, Monster + "+"), joystick, and quest tracker
        /// 1:1 with the original Pokedaichien game layout.
        /// </summary>
        private void NormalizeMainHudLayoutToReference()
        {
            // 1. Top-Left VIP Badge & 3 Currency Pills (tight, angled cyan glass pills tucked cleanly behind right rim of Avatar frame!)
            if (btnVipBadge != null)
            {
                var vipRt = btnVipBadge.GetComponent<RectTransform>();
                if (vipRt != null)
                {
                    vipRt.anchoredPosition = new Vector2(138f, -14f);
                    vipRt.sizeDelta = new Vector2(182f, 48f);
                }
            }

            Transform topLeftRoot = btnAvatar != null ? btnAvatar.transform.parent : null;
            if (topLeftRoot != null)
            {
                NormalizeCurrencyPill(topLeftRoot.Find("Pill_Diamond"), 340f, 208f);
                NormalizeCurrencyPill(topLeftRoot.Find("Pill_Gold"), 560f, 212f);
                NormalizeCurrencyPill(topLeftRoot.Find("Pill_Stamina"), 784f, 216f);
            }

            if (btnMount != null)
            {
                var mtRt = btnMount.GetComponent<RectTransform>();
                if (mtRt != null)
                {
                    mtRt.anchoredPosition = new Vector2(18f, -182f);
                    mtRt.sizeDelta = new Vector2(136f, 136f);
                }
            }

            // 2. Top-Left Activity Rows: 1:1 Reference Screenshot 2 (27 authentic icons in 4 rows: 8 + 8 + 8 + 3)
            RebuildTopActivityGridToReference();

            // Hide any redundant SubCaption text under all feature icons (authentic PNG icons already have baked-in labels)
            if (featureIcons != null)
            {
                for (int i = 0; i < featureIcons.Count; i++)
                {
                    var btn = featureIcons[i]?.button;
                    if (btn == null) continue;
                    var cap = btn.transform.Find("SubCaption");
                    if (cap != null)
                        cap.gameObject.SetActive(false);
                }
            }

            // 3. Left Sidebar (Capsule, Backpack, Store, Housekeeper) + Bottom-Left Chat Button
            var leftSidebar = transform.Find("LeftSidebar_Icons") as RectTransform;
            if (leftSidebar != null)
            {
                leftSidebar.anchoredPosition = new Vector2(14f, -338f);
                leftSidebar.sizeDelta = new Vector2(124f, 520f);
                EnsureLeftSidebarIcon(leftSidebar, "Housekeeper", "Housekeeper", "Quản Gia Pikachu", "hud_housekeeper", "hud_housekeeper_touch", "ActiveQuest");
                for (int i = 0; i < leftSidebar.childCount; i++)
                {
                    var cr = leftSidebar.GetChild(i) as RectTransform;
                    if (cr == null) continue;
                    cr.anchoredPosition = new Vector2(0f, -i * 116f);
                    cr.sizeDelta = new Vector2(110f, 110f);
                }
            }

            var chatBtn = transform.Find("Btn_Chat") as RectTransform;
            if (chatBtn != null)
            {
                chatBtn.anchoredPosition = new Vector2(12f, 12f);
                chatBtn.sizeDelta = new Vector2(108f, 108f);
                var cImg = chatBtn.GetComponent<Image>();
                var chatSp = LoadRefHudSprite("hud_chat");
                if (cImg != null && chatSp != null)
                {
                    cImg.sprite = chatSp;
                    cImg.preserveAspect = true;
                }
                var cChildIcon = chatBtn.Find("Icon") as RectTransform;
                if (cChildIcon != null)
                {
                    cChildIcon.anchorMin = Vector2.zero;
                    cChildIcon.anchorMax = Vector2.one;
                    cChildIcon.offsetMin = Vector2.zero;
                    cChildIcon.offsetMax = Vector2.zero;
                }
            }

            var joyRt = transform.Find("VirtualJoystick") as RectTransform;
            if (joyRt != null)
            {
                joyRt.anchoredPosition = new Vector2(146f, 24f);
                joyRt.sizeDelta = new Vector2(132f, 132f);
            }

            // 4. Top-Right Battle Modes: exact Reference Screenshot 2 (Event [icon_shijian], Trial, Adventure)
            var topRight = transform.Find("TopRight_BattleModes") as RectTransform;
            if (topRight != null)
            {
                topRight.anchoredPosition = new Vector2(-12f, -8f);
                float[] xs = { -264f, -132f, 0f };
                for (int i = 0; i < topRight.childCount && i < xs.Length; i++)
                {
                    var cr = topRight.GetChild(i) as RectTransform;
                    if (cr == null) continue;
                    cr.anchoredPosition = new Vector2(xs[i], 0f);
                    cr.sizeDelta = new Vector2(124f, 124f);

                    if (i == 0)
                    {
                        var evSp = LoadRefHudSprite("hud_topright_event");
                        var evTouch = LoadRefHudSprite("hud_topright_event_touch");
                        var img = cr.GetComponent<Image>();
                        if (img != null && evSp != null)
                        {
                            img.sprite = evSp;
                            img.preserveAspect = true;
                        }
                        var b = cr.GetComponent<Button>();
                        if (b != null)
                        {
                            if (evSp != null && evTouch != null)
                            {
                                b.transition = Selectable.Transition.SpriteSwap;
                                b.spriteState = new SpriteState { highlightedSprite = evTouch, pressedSprite = evTouch, selectedSprite = evSp };
                            }
                            if (Application.isPlaying)
                            {
                                b.onClick.RemoveAllListeners();
                                b.onClick.AddListener(() => OpenFeatureWindow("Event"));
                            }
                        }
                    }
                }
            }

            // 5. Right-Middle Quest Tracker
            if (btnQuestCollapseToggle != null)
            {
                var qtRt = btnQuestCollapseToggle.GetComponent<RectTransform>();
                if (qtRt != null)
                {
                    qtRt.anchoredPosition = new Vector2(-10f, -190f);
                    qtRt.sizeDelta = new Vector2(44f, 44f);
                }
            }
            if (questTrackerPanel != null)
            {
                questTrackerPanel.anchoredPosition = new Vector2(-10f, -242f);
                questTrackerPanel.sizeDelta = new Vector2(330f, 336f);
                var qHdr = questTrackerPanel.Find("QuestHeaderBar");
                if (qHdr != null)
                {
                    var hdrImg = qHdr.GetComponent<Image>();
                    var blueBar = GetSprite("button_blue01");
                    if (hdrImg != null && blueBar != null)
                    {
                        hdrImg.sprite = blueBar;
                        hdrImg.color = Color.white;
                    }
                }
            }

            // 6. Bottom-Right System Tray & 8-Icon Bottom Horizontal Bar (Poké Ball, Mailbox, Illustration, Assist, Inherit, Flash, Shard, Monster + "+")
            var bottomRightRoot = transform.Find("BottomRight_SystemTray") as RectTransform;
            if (bottomRightRoot != null)
            {
                bottomRightRoot.sizeDelta = new Vector2(1140f, 420f);
                var cs = bottomRightRoot.Find("Btn_CrossServer") as RectTransform;
                if (cs != null) { cs.anchoredPosition = new Vector2(-12f, 266f); cs.sizeDelta = new Vector2(116f, 116f); }
                var cult = bottomRightRoot.Find("Btn_Cultivation") as RectTransform;
                if (cult != null) { cult.anchoredPosition = new Vector2(-132f, 142f); cult.sizeDelta = new Vector2(114f, 114f); }
                var team = bottomRightRoot.Find("Btn_Team") as RectTransform;
                if (team != null) { team.anchoredPosition = new Vector2(-12f, 142f); team.sizeDelta = new Vector2(114f, 114f); }
            }

            if (btnBottomPlusToggle != null && _bottomPlusTray == null)
            {
                var pmRt = btnBottomPlusToggle.GetComponent<RectTransform>();
                if (pmRt != null)
                {
                    pmRt.anchoredPosition = new Vector2(-12f, 10f);
                    pmRt.sizeDelta = new Vector2(122f, 122f);
                }
            }

            if (bottomTrayIconsRoot != null)
            {
                bottomTrayIconsRoot.anchoredPosition = new Vector2(-142f, 10f);
                bottomTrayIconsRoot.sizeDelta = new Vector2(960f, 120f);

                // Ensure authentic Inherit, Flash, Assist, and Poké Ball buttons exist in bottom bar (exact Reference Screenshot 2!)
                EnsureBottomTrayIcon("Inherit", "Inherit", "Kế Thừa Pokémon", "icon_chuancheng", "icon_chuanchengtouch", "Evolution", false);
                EnsureBottomTrayIcon("Flash", "Flash", "Đổi Pokémon Shiny", "icon_shanguangduihuan", "icon_shanguangduihuantouch", "MiracleExchange", false);
                EnsureBottomTrayIcon("Assist", "Assist", "Trợ Chiến", "hud_assist", "hud_assist_touch", "Team", true);
                EnsureBottomTrayIcon("PokeBall", "Poké Ball", "Bóng Pokémon", "hud_pokeball", "hud_pokeball_touch", "Backpack", true);

                string[] orderedIds = { "Btn_Monster", "Btn_Shard", "Btn_Flash", "Btn_Inherit", "Btn_Assist", "Btn_Illustration", "Btn_Mailbox", "Btn_PokeBall" };
                const float botStep = 114f;
                Vector2 botSz = new Vector2(110f, 110f);
                int slot = 0;
                for (int i = 0; i < orderedIds.Length; i++)
                {
                    var rt = bottomTrayIconsRoot.Find(orderedIds[i]) as RectTransform;
                    if (rt == null) continue;
                    rt.anchorMin = new Vector2(1f, 0f);
                    rt.anchorMax = new Vector2(1f, 0f);
                    rt.pivot = new Vector2(1f, 0f);
                    rt.anchoredPosition = new Vector2(-slot * botStep, 0f);
                    rt.sizeDelta = botSz;
                    slot++;
                }
            }
        }

        private readonly Dictionary<string, Sprite> _refHudSpriteCache = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
        private readonly List<(RectTransform rt, float speed, float phase)> _hudSunbursts = new List<(RectTransform, float, float)>();
        private readonly List<(Image img, int offset)> _hudXingXingOverlays = new List<(Image, int)>();
        private Sprite[] _hudXingXingFrames;

        private Sprite LoadRefHudSprite(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (_refHudSpriteCache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            var sp = Resources.Load<Sprite>($"GameData/MainHUD_Ref/{key}");
            if (sp == null)
            {
                var tex = Resources.Load<Texture2D>($"GameData/MainHUD_Ref/{key}");
                if (tex != null)
                    sp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            }
            if (sp == null)
                sp = GetSprite(key);
            if (sp != null)
                _refHudSpriteCache[key] = sp;
            return sp;
        }

        private void RebuildTopActivityGridToReference()
        {
            if (topActivityRowsRoot == null) return;

            // Exact 27 icons in exact 4-row order & exact red '!' badges from Reference Screenshot 2 (8 + 8 + 8 + 3)
            var defs = new (string id, string spriteKey, string targetFeature, bool hasRedDot, bool hasBlueGlow)[]
            {
                // Row 1 (8)
                ("Ranking",        "icon_paihang",           "Ranking",             false, false),
                ("Recharge",       "icon_chongzhi",          "Recharge",            false, false),
                ("Event",          "icon_fuli",              "Event",               true,  true),
                ("ActiveQuest",    "hud_active_quest",       "ActiveQuest",         true,  false),
                ("CheckIn",        "icon_qiandao",           "CheckIn",             true,  false),
                ("Auction",        "icon_paimaihang",        "Auction",             false, false),
                ("GrowthFund",     "hud_growth_fund",        "GrowthFund",          false, false),
                ("MCard",          "hud_mcard",              "MCard",               false, false),
                // Row 2 (8)
                ("ClaimMew",       "icon_qitiansong",        "ClaimMew",            true,  false),
                ("Welfare",        "icon_vipfuli",           "Welfare",             false, false),
                ("HappyWheel",     "icon_zhuanzhuanle",      "HappyWheel",          false, false),
                ("HammerJoy",      "hud_hammer_joy",         "LuckyCup",            false, false),
                ("HappyExchange",  "icon_duiduile",          "HappyExchange",       false, false),
                ("GoldenCarp",     "hud_golden_carp",        "GoldenCarp",          false, false),
                ("CrossRecharge",  "hud_cross_recharge",     "Recharge",            true,  false),
                ("CrossConsume",   "hud_cross_consumption",  "Event",               true,  false),
                // Row 3 (8)
                ("APConsumption",  "hud_ap_consumption",     "Event",               false, false),
                ("NatureReset",    "hud_nature_reset",       "NatureReset",         false, false),
                ("LuckyLot",       "hud_lucky_lot",          "LuckyLot",            true,  false),
                ("SurpriseChest",  "hud_surprise_chest",     "Event",               false, true),
                ("LuckyTreasure",  "hud_lucky_treasure",     "LuckyLot",            true,  false),
                ("RetrieveRes",    "hud_retrieve_resources", "Welfare",             true,  false),
                ("TreasureRaid",   "hud_treasure_raid",      "TreasureRaid",        true,  false),
                ("Bingo",          "hud_bingo",              "Event",               true,  false),
                // Row 4 (3)
                ("MiracleExch",    "hud_miracle_exchange",   "MiracleExchange",     false, false),
                ("WarToken",       "hud_war_token",          "PokemonWarToken",     false, false),
                ("Monopoly",       "hud_monopoly",           "HappyWheel",          true,  false),
            };

            for (int i = topActivityRowsRoot.childCount - 1; i >= 0; i--)
            {
                if (Application.isPlaying)
                    Destroy(topActivityRowsRoot.GetChild(i).gameObject);
                else
                    DestroyImmediate(topActivityRowsRoot.GetChild(i).gameObject);
            }

            topActivityRowsRoot.anchorMin = new Vector2(0f, 1f);
            topActivityRowsRoot.anchorMax = new Vector2(0f, 1f);
            topActivityRowsRoot.pivot = new Vector2(0f, 1f);
            topActivityRowsRoot.anchoredPosition = new Vector2(194f, -66f);
            topActivityRowsRoot.sizeDelta = new Vector2(850f, 430f);

            const float stepX = 100f;
            const float stepY = 100f;
            Vector2 iconSz = new Vector2(96f, 96f);
            Sprite redDotSp = LoadRefHudSprite("hud_redpoint");
            Sprite sunburstSp = LoadRefHudSprite("hud_fx_sunburst");
            Shader addSh = Shader.Find("PokeMaster/UIAdditive");
            Material addMat = addSh != null ? new Material(addSh) : null;

            // Slice authentic 10-frame xingxinghuodong_FX_00..09 diamond sparkle sheet (5x2)
            if (_hudXingXingFrames == null)
            {
                var xTex = Resources.Load<Texture2D>("GameData/MainHUD_Ref/hud_fx_xingxing_sheet");
                if (xTex != null && xTex.width >= 5 && xTex.height >= 2)
                {
                    const int cols = 5, rows = 2;
                    int cw = xTex.width / cols;
                    int ch = xTex.height / rows;
                    _hudXingXingFrames = new Sprite[cols * rows];
                    for (int k = 0; k < cols * rows; k++)
                    {
                        int c = k % cols;
                        int rFromTop = k / cols;
                        _hudXingXingFrames[k] = Sprite.Create(
                            xTex,
                            new Rect(c * cw, (rows - 1 - rFromTop) * ch, cw, ch),
                            new Vector2(0.5f, 0.5f),
                            100f);
                    }
                }
            }

            _hudSunbursts.Clear();
            _hudXingXingOverlays.Clear();

            for (int i = 0; i < defs.Length; i++)
            {
                var d = defs[i];
                int row = i / 8;
                int col = i % 8;

                var go = new GameObject($"Btn_{d.id}", typeof(RectTransform), typeof(Image), typeof(Button));
                go.transform.SetParent(topActivityRowsRoot, false);
                var rt = go.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(col * stepX, -row * stepY);
                rt.sizeDelta = iconSz;

                var img = go.GetComponent<Image>();
                var sp = LoadRefHudSprite(d.spriteKey);
                if (sp != null) img.sprite = sp;
                img.preserveAspect = true;

                // Authentic spinning bright cyan sunburst (fangsheguang_00019) + 10-frame xingxinghuodong_FX sparkles on Event & Surprise Chest!
                if (d.hasBlueGlow && sunburstSp != null)
                {
                    Vector2 centerPos = new Vector2(col * stepX + iconSz.x * 0.5f, -row * stepY - iconSz.y * 0.5f);

                    var sun1Go = new GameObject($"SunburstOuter_{d.id}", typeof(RectTransform), typeof(Image));
                    sun1Go.transform.SetParent(topActivityRowsRoot, false);
                    sun1Go.transform.SetSiblingIndex(0);
                    var s1Rt = sun1Go.GetComponent<RectTransform>();
                    s1Rt.anchorMin = new Vector2(0f, 1f);
                    s1Rt.anchorMax = new Vector2(0f, 1f);
                    s1Rt.pivot = new Vector2(0.5f, 0.5f);
                    s1Rt.anchoredPosition = centerPos;
                    s1Rt.sizeDelta = new Vector2(152f, 152f);
                    var s1Img = sun1Go.GetComponent<Image>();
                    s1Img.sprite = sunburstSp;
                    s1Img.color = new Color(0.05f, 0.90f, 1f, 1f);
                    if (addMat != null) s1Img.material = addMat;
                    s1Img.preserveAspect = true;
                    s1Img.raycastTarget = false;
                    _hudSunbursts.Add((s1Rt, 34f, i * 1.1f));

                    var sun2Go = new GameObject($"SunburstInner_{d.id}", typeof(RectTransform), typeof(Image));
                    sun2Go.transform.SetParent(topActivityRowsRoot, false);
                    sun2Go.transform.SetSiblingIndex(1);
                    var s2Rt = sun2Go.GetComponent<RectTransform>();
                    s2Rt.anchorMin = new Vector2(0f, 1f);
                    s2Rt.anchorMax = new Vector2(0f, 1f);
                    s2Rt.pivot = new Vector2(0.5f, 0.5f);
                    s2Rt.anchoredPosition = centerPos;
                    s2Rt.sizeDelta = new Vector2(126f, 126f);
                    var s2Img = sun2Go.GetComponent<Image>();
                    s2Img.sprite = sunburstSp;
                    s2Img.color = new Color(0.55f, 0.98f, 1f, 0.92f);
                    if (addMat != null) s2Img.material = addMat;
                    s2Img.preserveAspect = true;
                    s2Img.raycastTarget = false;
                    _hudSunbursts.Add((s2Rt, -24f, i * 1.7f + 0.8f));

                    if (_hudXingXingFrames != null && _hudXingXingFrames.Length > 0)
                    {
                        var xxGo = new GameObject("XingXingSparkleFX", typeof(RectTransform), typeof(Image));
                        xxGo.transform.SetParent(go.transform, false);
                        var xxRt = xxGo.GetComponent<RectTransform>();
                        xxRt.anchorMin = new Vector2(0.5f, 0.5f);
                        xxRt.anchorMax = new Vector2(0.5f, 0.5f);
                        xxRt.pivot = new Vector2(0.5f, 0.5f);
                        xxRt.anchoredPosition = Vector2.zero;
                        xxRt.sizeDelta = new Vector2(114f, 114f);
                        var xxImg = xxGo.GetComponent<Image>();
                        xxImg.sprite = _hudXingXingFrames[0];
                        xxImg.color = Color.white;
                        if (addMat != null) xxImg.material = addMat;
                        xxImg.preserveAspect = true;
                        xxImg.raycastTarget = false;
                        _hudXingXingOverlays.Add((xxImg, _hudXingXingOverlays.Count * 4));
                    }
                }

                GameObject dotGo = null;
                if (d.hasRedDot && redDotSp != null)
                {
                    dotGo = new GameObject("RedPoint", typeof(RectTransform), typeof(Image));
                    dotGo.transform.SetParent(go.transform, false);
                    var drt = dotGo.GetComponent<RectTransform>();
                    drt.anchorMin = new Vector2(1f, 1f);
                    drt.anchorMax = new Vector2(1f, 1f);
                    drt.pivot = new Vector2(0.5f, 0.5f);
                    drt.anchoredPosition = new Vector2(-10f, -10f);
                    drt.sizeDelta = new Vector2(26f, 28f);
                    var dImg = dotGo.GetComponent<Image>();
                    dImg.sprite = redDotSp;
                    dImg.preserveAspect = true;
                    dImg.raycastTarget = false;
                }

                var btn = go.GetComponent<Button>();
                btn.targetGraphic = img;
                if (Application.isPlaying)
                {
                    string capturedTarget = d.targetFeature;
                    GameObject capturedDot = dotGo;
                    btn.onClick.AddListener(() =>
                    {
                        if (capturedDot != null) capturedDot.SetActive(false);
                        OpenFeatureWindow(capturedTarget);
                    });
                }
            }
        }

        private void EnsureLeftSidebarIcon(RectTransform parent, string id, string titleEn, string titleVi, string spriteKey, string touchKey, string targetFeatureId)
        {
            if (parent == null || parent.Find($"Btn_{id}") != null) return;
            var normSp = LoadRefHudSprite(spriteKey);
            if (normSp == null) return;

            var go = new GameObject($"Btn_{id}", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            var img = go.GetComponent<Image>();
            img.sprite = normSp;
            img.preserveAspect = true;

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            var touchSp = LoadRefHudSprite(touchKey);
            if (touchSp != null)
            {
                btn.transition = Selectable.Transition.SpriteSwap;
                btn.spriteState = new SpriteState { highlightedSprite = touchSp, pressedSprite = touchSp, selectedSprite = normSp };
            }
            if (Application.isPlaying)
                btn.onClick.AddListener(() => OpenFeatureWindow(targetFeatureId));
        }

        private void NormalizeCurrencyPill(Transform pillTf, float xPos, float width)
        {
            if (pillTf == null) return;
            var prt = pillTf as RectTransform;
            if (prt != null)
            {
                prt.anchoredPosition = new Vector2(xPos, -12f);
                prt.sizeDelta = new Vector2(width, 48f);
            }

            var icTf = pillTf.Find("CurrencyIcon") as RectTransform;
            if (icTf != null)
            {
                icTf.anchoredPosition = new Vector2(6f, 0f);
                icTf.sizeDelta = new Vector2(40f, 40f);
            }

            // Place '+' at bottom-right corner of currency icon just like the original game
            var plusTf = pillTf.Find("PlusBtn") as RectTransform;
            if (plusTf != null)
            {
                plusTf.anchoredPosition = new Vector2(32f, -10f);
                plusTf.sizeDelta = new Vector2(20f, 20f);
                var plImg = plusTf.GetComponent<Image>();
                if (plImg != null)
                    plImg.color = new Color(0.45f, 1f, 0.55f, 1f);
            }

            var valTf = pillTf.Find("ValText") as RectTransform;
            if (valTf != null)
            {
                valTf.offsetMin = new Vector2(58f, 2f);
                valTf.offsetMax = new Vector2(-8f, -2f);
                var vt = valTf.GetComponent<Text>();
                if (vt != null) vt.fontSize = 22;
            }
        }

        private void EnsureBottomTrayIcon(string id, string titleEn, string titleVi, string spriteStem, string touchStem, string targetFeatureId, bool useRefHud = false)
        {
            if (bottomTrayIconsRoot == null) return;
            if (bottomTrayIconsRoot.Find($"Btn_{id}") != null) return;

            var normSp = useRefHud ? LoadRefHudSprite(spriteStem) : GetSprite(spriteStem);
            if (normSp == null) return;

            var go = new GameObject($"Btn_{id}", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(bottomTrayIconsRoot, false);
            var img = go.GetComponent<Image>();
            img.sprite = normSp;
            img.preserveAspect = true;

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            var touchSp = useRefHud ? LoadRefHudSprite(touchStem) : GetSprite(touchStem);
            if (touchSp != null)
            {
                btn.transition = Selectable.Transition.SpriteSwap;
                btn.spriteState = new SpriteState
                {
                    highlightedSprite = touchSp,
                    pressedSprite = touchSp,
                    selectedSprite = normSp
                };
            }

            if (Application.isPlaying)
                btn.onClick.AddListener(() => OpenFeatureWindow(targetFeatureId));

            featureIcons.Add(new FeatureIconEntry
            {
                featureId = id,
                titleEn = titleEn,
                titleVi = titleVi,
                category = "BottomBar",
                button = btn,
                iconSprite = normSp,
                redDot = null
            });
        }

        private void AttachPlayerOverheadTitle()
        {
            if (playerController == null)
                playerController = FindAnyObjectByType<PlayerMapController>();
            if (playerController == null) return;

            var overhead = playerController.GetComponent<PlayerOverheadTitleUI>();
            if (overhead == null)
                overhead = playerController.gameObject.AddComponent<PlayerOverheadTitleUI>();
            overhead.Initialize(_uiFont);
        }

        private void EnsureMountPortraitCircularMask()
        {
            if (btnMount == null) return;

            // Root button Image is transparent raycast area only — never show dark kuang_touxiang behind kuang_zuoqi!
            var rootImg = btnMount.GetComponent<Image>();
            if (rootImg != null)
            {
                rootImg.sprite = null;
                rootImg.color = new Color(0f, 0f, 0f, 0f);
            }

            var ringTf = btnMount.transform.Find("MountRing");
            if (ringTf != null)
            {
                var ringImg = ringTf.GetComponent<Image>();
                var zuoqiFrame = GetSprite("kuang_zuoqi");
                if (ringImg != null && zuoqiFrame != null)
                {
                    ringImg.sprite = zuoqiFrame;
                    ringImg.color = Color.white;
                    ringImg.preserveAspect = true;
                    ringImg.raycastTarget = false;
                }
            }

            if (btnMount.transform.Find("MountPortraitMask") != null) return;

            var portrait = btnMount.transform.Find("MountPortrait");
            if (portrait == null) return;

            var maskSprite = GetSprite("kuang_touxiang");
            if (maskSprite == null)
            {
                var baseImg = btnMount.GetComponent<Image>();
                if (baseImg != null) maskSprite = baseImg.sprite;
            }
            if (maskSprite == null) return;

            var maskGo = new GameObject("MountPortraitMask", typeof(RectTransform), typeof(Image), typeof(Mask));
            maskGo.transform.SetParent(btnMount.transform, false);
            maskGo.transform.SetSiblingIndex(portrait.GetSiblingIndex());

            var maskRt = maskGo.GetComponent<RectTransform>();
            maskRt.anchorMin = Vector2.zero;
            maskRt.anchorMax = Vector2.one;
            maskRt.offsetMin = new Vector2(12f, 12f);
            maskRt.offsetMax = new Vector2(-12f, -12f);

            var maskImg = maskGo.GetComponent<Image>();
            maskImg.sprite = maskSprite;
            maskImg.raycastTarget = false;

            var mask = maskGo.GetComponent<Mask>();
            mask.showMaskGraphic = false;

            portrait.SetParent(maskGo.transform, false);
            var portRt = portrait.GetComponent<RectTransform>();
            if (portRt != null)
            {
                portRt.anchorMin = Vector2.zero;
                portRt.anchorMax = Vector2.one;
                portRt.offsetMin = Vector2.zero;
                portRt.offsetMax = Vector2.zero;
            }
        }

        public void EquipMountOnMap(
            string mountModelId,
            string mountIdleClip,
            string mountRunClip,
            string riderIdleClip,
            string riderRunClip,
            float yawOffset,
            Vector3 posedSpan,
            float posedMinY,
            int speedPct,
            string iconKey)
        {
            UpdateMountButtonAvatar(iconKey);
            PlayerMapController.SetPersistedMountIcon(iconKey);
            if (playerController == null)
                playerController = FindAnyObjectByType<PlayerMapController>();
            if (playerController == null || _profile3DStage == null || _profile3DStage.CharacterManager == null)
                return;

            var mountPrefab = _profile3DStage.CharacterManager.GetModelPrefab(mountModelId);
            var riderPrefab = _profile3DStage.CharacterManager.GetModelPrefab("HT_ZJ_ZhuJueNan_Profile")
                              ?? _profile3DStage.CharacterManager.GetModelPrefab("HT_ZJ_ZhuJueNan");
            playerController.EquipMount(
                mountModelId, mountIdleClip, mountRunClip, riderIdleClip, riderRunClip,
                yawOffset, posedSpan, posedMinY, speedPct, mountPrefab, riderPrefab);
        }

        public void DismountOnMap()
        {
            if (playerController == null)
                playerController = FindAnyObjectByType<PlayerMapController>();
            if (playerController != null)
                playerController.Dismount();
            UpdateMountButtonAvatar(PlayerMapController.CurrentOrLastMountIconKey);
        }

        public void AddDiamondsAndGold(int addDia, int addGold)
        {
            AuthenticGameDataManager.EnsureInitialized();
            AuthenticGameDataManager.Player.diamonds += addDia;
            AuthenticGameDataManager.Player.gold += addGold;
            AuthenticGameDataManager.NotifyPlayerStateChanged();
            GameServerClient.Instance?.SyncPlayerToServer();
        }

        public void SetReferences(
            string mapName,
            OriginalGameCamera cam,
            PlayerMapController player,
            Text levelTxt,
            Text vipTxt,
            Text diamondTxt,
            Text goldTxt,
            Text staminaTxt,
            Button avatarBtn,
            Button vipBtn,
            Button addDiaBtn,
            Button addGoldBtn,
            Button addStaBtn,
            Button mountBtn,
            RectTransform topRows,
            RectTransform questPanel,
            Button questToggleBtn,
            RectTransform bottomIcons,
            Button bottomPlusBtn,
            RectTransform extraDrawer,
            GameObject modalRoot,
            Image hdrIcon,
            Text hdrTitle,
            Text hdrSub,
            Text toastTxt,
            RectTransform tabBar,
            RectTransform contentArea,
            Button closeBtn,
            Button backdropBtn,
            List<FeatureIconEntry> icons,
            List<string> sKeys,
            List<Sprite> sVals,
            GameObject protag3DPrefab = null,
            List<Profile3DCharacterManager.ModelPrefabEntry> p3dModels = null)
        {
            currentMapDisplayName = mapName;
            gameCamera = cam;
            playerController = player;
            txtPlayerLevel = levelTxt;
            txtVipLevel = vipTxt;
            txtDiamond = diamondTxt;
            txtGold = goldTxt;
            txtStamina = staminaTxt;
            btnAvatar = avatarBtn;
            btnVipBadge = vipBtn;
            btnAddDiamond = addDiaBtn;
            btnAddGold = addGoldBtn;
            btnAddStamina = addStaBtn;
            btnMount = mountBtn;
            topActivityRowsRoot = topRows;
            questTrackerPanel = questPanel;
            btnQuestCollapseToggle = questToggleBtn;
            bottomTrayIconsRoot = bottomIcons;
            btnBottomPlusToggle = bottomPlusBtn;
            extraMenuDrawer = extraDrawer;
            modalOverlay = modalRoot;
            modalHeaderIcon = hdrIcon;
            modalTitleText = hdrTitle;
            modalSubtitleText = hdrSub;
            modalToastText = toastTxt;
            modalTabBar = tabBar;
            modalContentArea = contentArea;
            modalCloseButton = closeBtn;
            modalBackdropButton = backdropBtn;
            featureIcons = icons;
            spriteKeys = sKeys;
            spriteValues = sVals;
            fallbackProtag3DPrefab = protag3DPrefab;
            if (p3dModels != null)
                profile3DModels = p3dModels;
        }

        private void Awake()
        {
            AuthenticGameDataManager.EnsureInitialized();

            _uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_uiFont == null)
                _uiFont = Font.CreateDynamicFontFromOSFont("Arial", 16);

            _spriteLookup = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < Mathf.Min(spriteKeys.Count, spriteValues.Count); i++)
            {
                if (!string.IsNullOrEmpty(spriteKeys[i]) && spriteValues[i] != null)
                    _spriteLookup[spriteKeys[i]] = spriteValues[i];
            }

            _authenticBuilder = new AuthenticFeatureWindowBuilder(this, _uiFont);

            foreach (var entry in featureIcons)
            {
                if (entry == null || entry.button == null) continue;
                var captured = entry;
                entry.button.onClick.AddListener(() => OpenFeatureWindow(captured.featureId));
            }

            if (btnAvatar != null)
                btnAvatar.onClick.AddListener(() => OpenFeatureWindow("PlayerProfile"));
            if (btnVipBadge != null)
                btnVipBadge.onClick.AddListener(() => OpenFeatureWindow("Welfare", 1));
            if (btnAddDiamond != null)
                btnAddDiamond.onClick.AddListener(() => OpenFeatureWindow("Recharge"));
            if (btnAddGold != null)
                btnAddGold.onClick.AddListener(() => OpenFeatureWindow("GoldenCarp"));
            if (btnAddStamina != null)
                btnAddStamina.onClick.AddListener(() =>
                {
                    var p = AuthenticGameDataManager.Player;
                    if (p.diamonds >= 50)
                    {
                        p.diamonds -= 50;
                        p.stamina += 60;
                        AuthenticGameDataManager.NotifyPlayerStateChanged();
                        GameServerClient.Instance?.SyncPlayerToServer();
                        ShowToast("Purchased +60 VIT Stamina (-50 Diamonds).");
                    }
                    else
                    {
                        OpenFeatureWindow("Recharge");
                    }
                });
            if (btnMount != null)
                btnMount.onClick.AddListener(() => OpenFeatureWindow("Mount"));

            if (btnQuestCollapseToggle != null)
                btnQuestCollapseToggle.onClick.AddListener(ToggleQuestPanel);

            if (btnBottomPlusToggle != null)
                btnBottomPlusToggle.onClick.AddListener(ToggleExtraDrawer);

            if (modalCloseButton != null)
                modalCloseButton.onClick.AddListener(CloseModalWindow);
            if (modalBackdropButton != null)
                modalBackdropButton.onClick.AddListener(CloseModalWindow);

            if (modalOverlay != null)
                modalOverlay.SetActive(false);
            if (extraMenuDrawer != null)
                extraMenuDrawer.gameObject.SetActive(false);

            // 1. 3D Profile Stage & TrainerProfileWindow (Overview, 76 Titles, 172 Costumes, 24 Dolls, Tech, System, Master, 32 Mounts)
            var stage3DGo = new GameObject("Profile3DStageManager");
            stage3DGo.transform.SetParent(transform, false);
            _profile3DStage = stage3DGo.AddComponent<Profile3DStageController>();
            _profile3DStage.Initialize(profile3DModels, fallbackProtag3DPrefab, GetSprite);

            var profileGo = new GameObject("TrainerProfileFullScreenOverlay");
            profileGo.transform.SetParent(transform, false);
            _trainerProfileWindow = profileGo.AddComponent<TrainerProfileWindow>();
            _trainerProfileWindow.Initialize(this, _profile3DStage, GetSprite, _uiFont);

            // 2. 3D PokéDex Stage & PokedexWindow (942 Monsters + 50 Dynamax + Authentic UPK VFX)
            var pdxStageGo = new GameObject("Pokedex3DStageManager");
            pdxStageGo.transform.SetParent(transform, false);
            _pokedex3DStage = pdxStageGo.AddComponent<Pokedex3DStageController>();
            _pokedex3DStage.Initialize();

            var pdxWinGo = new GameObject("PokedexFullScreenOverlay");
            pdxWinGo.transform.SetParent(transform, false);
            _pokedexWindow = pdxWinGo.AddComponent<PokedexWindow>();
            _pokedexWindow.Initialize(this, _pokedex3DStage, GetSprite, _uiFont);

            // 2b. Authentic Exciting Activities (Event) Window
            var actWinGo = new GameObject("ExcitingActivitiesOverlayRoot");
            actWinGo.transform.SetParent(transform, false);
            _activitiesWindow = actWinGo.AddComponent<AuthenticActivitiesWindow>();
            _activitiesWindow.Initialize(this, GetSprite, _uiFont);

            // 2c. Authentic 7-Days Gift (Claim Mew) Window
            var sdgWinGo = new GameObject("SevenDayGiftOverlayRoot");
            sdgWinGo.transform.SetParent(transform, false);
            _sevenDayGiftWindow = sdgWinGo.AddComponent<AuthenticSevenDayGiftWindow>();
            _sevenDayGiftWindow.Initialize(this, GetSprite, _uiFont);

            // 2d. 1:1 Authentic Team (DuiWu) 3-Pedestal 3D Showcase Window
            var teamWinGo = new GameObject("AuthenticTeamOverlayRoot");
            teamWinGo.transform.SetParent(transform, false);
            _teamWindow = teamWinGo.AddComponent<AuthenticTeamWindow>();
            _teamWindow.Initialize(GetSprite, _uiFont);

            // 2e. 1:1 Authentic Shard (Zhaohuan) Summon Window
            var shardWinGo = new GameObject("AuthenticShardOverlayRoot");
            shardWinGo.transform.SetParent(transform, false);
            _shardWindow = shardWinGo.AddComponent<AuthenticShardWindow>();
            _shardWindow.Initialize(GetSprite, _uiFont);

            // 3. Interactive 3D Map Story NPC Dialogue Overlay
            var npcUiGo = new GameObject("StoryNpcDialogueManager");
            npcUiGo.transform.SetParent(transform, false);
            var npcUiRt = npcUiGo.AddComponent<RectTransform>();
            Stretch(npcUiRt, 0f, 0f, 0f, 0f);
            _npcDialogueUI = npcUiGo.AddComponent<StoryNpcDialogueUI>();
            _npcDialogueUI.Initialize(this, _uiFont);

            // Restore persisted Mount on map & authentic Player Avatar bezel + 1:1 Reference HUD Layout
            EnsurePlayerAvatarFrameAuthentic();
            EnsureMountPortraitCircularMask();
            NormalizeMainHudLayoutToReference();
            AttachPlayerOverheadTitle();

            // Authentic Bottom-Right '+' Expandable Menu Tray (Team, Computer, Enhance, Berry, Base, Guild, Friends, Achievement, Mission)
            if (btnBottomPlusToggle != null)
            {
                var trayGo = new GameObject("AuthenticBottomPlusTrayManager");
                trayGo.transform.SetParent(transform, false);
                _bottomPlusTray = trayGo.AddComponent<AuthenticBottomPlusTray>();
                _bottomPlusTray.Initialize(this, btnBottomPlusToggle, bottomTrayIconsRoot);
            }
            if (PlayerMapController.HasPersistedMount)
            {
                var pm = PlayerMapController.CurrentPersistedMount;
                if (_profile3DStage != null && _profile3DStage.CharacterManager != null)
                {
                    _profile3DStage.CharacterManager.SetEquippedMount(
                        pm.mountModelId, pm.mountIdleClip, pm.mountRunClip, pm.riderIdleClip, pm.riderRunClip,
                        pm.yawOffset, pm.posedSpan, pm.posedMinY);
                }
                EquipMountOnMap(
                    pm.mountModelId, pm.mountIdleClip, pm.mountRunClip, pm.riderIdleClip, pm.riderRunClip,
                    pm.yawOffset, pm.posedSpan, pm.posedMinY, pm.speedPct, pm.iconKey);
            }
            else
            {
                if (playerController == null)
                    playerController = FindAnyObjectByType<PlayerMapController>();
                if (playerController != null)
                    playerController.EnsureUnmountedVisuals();
                UpdateMountButtonAvatar(PlayerMapController.CurrentOrLastMountIconKey);
            }

            AuthenticGameDataManager.OnPlayerStateChanged += OnGlobalStateUpdated;
            AuthenticGameDataManager.OnServerDataSynced += OnServerSyncedLive;

            RefreshTopCurrencyBar();
            RefreshRightQuestTracker();
        }

        private void OnDestroy()
        {
            AuthenticGameDataManager.OnPlayerStateChanged -= OnGlobalStateUpdated;
            AuthenticGameDataManager.OnServerDataSynced -= OnServerSyncedLive;
        }

        private void OnGlobalStateUpdated()
        {
            RefreshTopCurrencyBar();
            RefreshRightQuestTracker();
        }

        private void OnServerSyncedLive()
        {
            RefreshTopCurrencyBar();
            RefreshRightQuestTracker();

            if (GameServerClient.Instance != null)
            {
                GameServerClient.Instance.OnServerToastNotification -= ShowToast;
                GameServerClient.Instance.OnServerToastNotification += ShowToast;
            }

            // If a server-driven modal is currently open, hot-refresh its view immediately!
            if (modalOverlay != null && modalOverlay.activeSelf && !string.IsNullOrEmpty(_activeFeatureId))
            {
                if (_activeFeatureId == "Event" || _activeFeatureId == "HolidayEvent" ||
                    _activeFeatureId == "Mailbox" || _activeFeatureId == "Store" ||
                    _activeFeatureId == "Ranking" || _activeFeatureId == "Chat")
                {
                    OpenFeatureWindow(_activeFeatureId, _activeTabIndex);
                }
            }
        }

#if UNITY_EDITOR
        public bool SyncEditorHUDState()
        {
            bool changed = false;
            if (modalOverlay != null && modalOverlay.activeSelf)
            {
                modalOverlay.SetActive(false);
                changed = true;
            }
            if (extraMenuDrawer != null && extraMenuDrawer.gameObject.activeSelf)
            {
                extraMenuDrawer.gameObject.SetActive(false);
                changed = true;
            }
            if (btnAvatar != null)
            {
                EnsurePlayerAvatarFrameAuthentic();
            }
            NormalizeMainHudLayoutToReference();
            if (btnMount != null)
            {
                EnsureMountPortraitCircularMask();
                var portrait = btnMount.transform.Find("MountPortraitMask/MountPortrait") ?? btnMount.transform.Find("MountPortrait");
                if (portrait != null)
                {
                    var img = portrait.GetComponent<Image>();
                    var targetSp = GetSprite(PlayerMapController.CurrentOrLastMountIconKey);
                    if (img != null && targetSp != null && img.sprite != targetSp)
                    {
                        img.sprite = targetSp;
                        img.preserveAspect = false;
                        UnityEditor.EditorUtility.SetDirty(img);
                        changed = true;
                    }
                }
            }
            RefreshTopCurrencyBar();
            return changed;
        }
#endif

        private void Update()
        {
            float t = Time.unscaledTime;
            if (modalToastText != null && modalToastText.gameObject.activeSelf && t > _toastHideTime)
            {
                modalToastText.gameObject.SetActive(false);
            }

            // Animate authentic cyan sunbursts behind Event & Surprise Chest
            for (int i = 0; i < _hudSunbursts.Count; i++)
            {
                var s = _hudSunbursts[i];
                if (s.rt == null) continue;
                s.rt.localRotation = Quaternion.Euler(0f, 0f, t * s.speed);
                float pulse = 0.94f + 0.14f * (0.5f + 0.5f * Mathf.Sin(t * 3.2f + s.phase));
                s.rt.localScale = new Vector3(pulse, pulse, 1f);
            }

            // Animate authentic 10-frame xingxinghuodong_FX diamond sparkles at 12 FPS
            if (_hudXingXingFrames != null && _hudXingXingFrames.Length > 0 && _hudXingXingOverlays.Count > 0)
            {
                int baseFrame = Mathf.FloorToInt(t * 12f);
                int cnt = _hudXingXingFrames.Length;
                for (int i = 0; i < _hudXingXingOverlays.Count; i++)
                {
                    var x = _hudXingXingOverlays[i];
                    if (x.img != null)
                        x.img.sprite = _hudXingXingFrames[(baseFrame + x.offset) % cnt];
                }
            }
        }

        public Sprite GetSprite(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (_spriteLookup != null)
            {
                if (_spriteLookup.TryGetValue(key, out var sp) && sp != null) return sp;
                if (_spriteLookup.TryGetValue(key + ".png", out sp) && sp != null) return sp;
            }

            var authSp = AuthenticGameDataManager.GetSprite(key);
            if (authSp != null)
            {
                if (_spriteLookup != null) _spriteLookup[key] = authSp;
                return authSp;
            }

            var resSp = Resources.Load<Sprite>($"Pokedex/UI/{key}");
            if (resSp != null)
            {
                if (_spriteLookup != null) _spriteLookup[key] = resSp;
                return resSp;
            }

            var resTex = Resources.Load<Texture2D>($"Pokedex/UI/{key}");
            if (resTex != null)
            {
                var created = Sprite.Create(resTex, new Rect(0f, 0f, resTex.width, resTex.height), new Vector2(0.5f, 0.5f), 100f);
                if (_spriteLookup != null) _spriteLookup[key] = created;
                return created;
            }

#if UNITY_EDITOR
            string[] searchPaths =
            {
                $"Assets/Game/UI/MainHUD/{key}.png",
                $"Assets/Resources/Pokedex/UI/{key}.png",
                $"Assets/Resources/GameData/UI/{key}.png",
                $"Assets/Game/UI/Profile/{key}.png",
                $"Assets/Game/UI/Textures/{key}.png"
            };
            foreach (var p in searchPaths)
            {
                var loaded = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(p);
                if (loaded != null)
                {
                    if (_spriteLookup != null) _spriteLookup[key] = loaded;
                    return loaded;
                }
                var loadedTex = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(p);
                if (loadedTex != null)
                {
                    var created = Sprite.Create(loadedTex, new Rect(0f, 0f, loadedTex.width, loadedTex.height), new Vector2(0.5f, 0.5f), 100f);
                    if (_spriteLookup != null) _spriteLookup[key] = created;
                    return created;
                }
            }
#endif
            return null;
        }

        private void RefreshTopCurrencyBar()
        {
            AuthenticGameDataManager.EnsureInitialized();
            var p = AuthenticGameDataManager.Player;
            if (txtPlayerLevel != null) txtPlayerLevel.text = p.level.ToString();
            if (txtVipLevel != null) txtVipLevel.text = p.vipLevel.ToString();
            if (txtDiamond != null) txtDiamond.text = p.diamonds.ToString();
            if (txtGold != null) txtGold.text = p.gold.ToString();
            if (txtStamina != null) txtStamina.text = $"<color=#38FF5A>{p.stamina}</color>/{p.maxStamina}";
        }

        private void RefreshRightQuestTracker()
        {
            if (questTrackerPanel == null) return;
            var allQuests = AuthenticGameDataManager.StoryQuests?.quests;
            if (allQuests == null || allQuests.Length == 0) return;

            var p = AuthenticGameDataManager.Player;
            var activeThree = new List<StoryQuestDto>(3);
            // Pick 1 uncompleted Main quest + 2 uncompleted Branch/Daily quests matching original tracker layout
            for (int i = 0; i < allQuests.Length && activeThree.Count < 1; i++)
            {
                var q = allQuests[i];
                if (q != null && q.questType == "Main" && !p.claimedKeys.Contains($"Quest_{q.id}"))
                    activeThree.Add(q);
            }
            for (int i = 0; i < allQuests.Length && activeThree.Count < 3; i++)
            {
                var q = allQuests[i];
                if (q != null && q.questType != "Main" && !p.claimedKeys.Contains($"Quest_{q.id}"))
                    activeThree.Add(q);
            }

            for (int idx = 0; idx < activeThree.Count; idx++)
            {
                Transform cardTf = questTrackerPanel.Find($"QuestItem_{idx}");
                if (cardTf == null) continue;
                var q = activeThree[idx];
                var titleTf = cardTf.Find("Title");
                var goalTf = cardTf.Find("Goal");
                if (titleTf != null && titleTf.GetComponent<Text>() != null)
                    titleTf.GetComponent<Text>().text = $"<color=#FFD94D>{q.questName}</color>";
                if (goalTf != null && goalTf.GetComponent<Text>() != null)
                    goalTf.GetComponent<Text>().text = string.IsNullOrEmpty(q.goalDesc) ? q.questDesc : q.goalDesc;
            }
        }

        private void ToggleQuestPanel()
        {
            _questCollapsed = !_questCollapsed;
            if (questTrackerPanel != null)
                questTrackerPanel.gameObject.SetActive(!_questCollapsed);
        }

        private void ToggleExtraDrawer()
        {
            if (_bottomPlusTray != null)
            {
                _bottomPlusTray.Toggle();
                _extraDrawerOpen = _bottomPlusTray.IsOpen;
                if (extraMenuDrawer != null)
                    extraMenuDrawer.gameObject.SetActive(false);
                return;
            }
            _extraDrawerOpen = !_extraDrawerOpen;
            if (extraMenuDrawer != null)
                extraMenuDrawer.gameObject.SetActive(_extraDrawerOpen);
        }

        public void CloseModalWindow()
        {
            if (modalOverlay != null)
                modalOverlay.SetActive(false);
            _activeFeatureId = "";
        }

        public void ShowToastMsg(string msg) => ShowToast(msg);

        private void ShowToast(string msg)
        {
            if (modalToastText == null) return;
            modalToastText.text = msg;
            modalToastText.gameObject.SetActive(true);
            _toastHideTime = Time.unscaledTime + 3.2f;
        }

        public void OpenFeatureWindow(string featureId, int tabIdx = 0)
        {
            if (string.Equals(featureId, "PlayerProfile", StringComparison.OrdinalIgnoreCase) && _trainerProfileWindow != null)
            {
                if (modalOverlay != null) modalOverlay.SetActive(false);
                _trainerProfileWindow.OpenProfile(TrainerProfileWindow.ProfileTab.Overview, false);
                return;
            }
            if (string.Equals(featureId, "Title", StringComparison.OrdinalIgnoreCase) && _trainerProfileWindow != null)
            {
                if (modalOverlay != null) modalOverlay.SetActive(false);
                _trainerProfileWindow.OpenProfile(TrainerProfileWindow.ProfileTab.Title, false);
                return;
            }
            if (string.Equals(featureId, "Mount", StringComparison.OrdinalIgnoreCase) && _trainerProfileWindow != null)
            {
                if (modalOverlay != null) modalOverlay.SetActive(false);
                _trainerProfileWindow.OpenMountShowcase();
                return;
            }
            if ((string.Equals(featureId, "ClaimMew", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(featureId, "SevenDayGift", StringComparison.OrdinalIgnoreCase)) && _sevenDayGiftWindow != null)
            {
                if (modalOverlay != null) modalOverlay.SetActive(false);
                var cmEntry = featureIcons.Find(e => string.Equals(e.featureId, featureId, StringComparison.OrdinalIgnoreCase));
                if (cmEntry != null && cmEntry.redDot != null)
                    cmEntry.redDot.SetActive(false);
                _sevenDayGiftWindow.Open();
                return;
            }
            if ((string.Equals(featureId, "Event", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(featureId, "HolidayEvent", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(featureId, "Activities", StringComparison.OrdinalIgnoreCase)) && _activitiesWindow != null)
            {
                if (modalOverlay != null) modalOverlay.SetActive(false);
                var evEntry = featureIcons.Find(e => string.Equals(e.featureId, featureId, StringComparison.OrdinalIgnoreCase));
                if (evEntry != null && evEntry.redDot != null)
                    evEntry.redDot.SetActive(false);
                _activitiesWindow.Open();
                return;
            }
            if ((string.Equals(featureId, "Illustration", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(featureId, "Pokedex", StringComparison.OrdinalIgnoreCase)) && _pokedexWindow != null)
            {
                if (modalOverlay != null) modalOverlay.SetActive(false);
                var pdxEntry = featureIcons.Find(e => string.Equals(e.featureId, featureId, StringComparison.OrdinalIgnoreCase));
                if (pdxEntry != null && pdxEntry.redDot != null)
                    pdxEntry.redDot.SetActive(false);
                _pokedexWindow.OpenPokedex();
                return;
            }
            if (string.Equals(featureId, "Team", StringComparison.OrdinalIgnoreCase) && _teamWindow != null)
            {
                if (modalOverlay != null) modalOverlay.SetActive(false);
                var teamEntry = featureIcons.Find(e => string.Equals(e.featureId, featureId, StringComparison.OrdinalIgnoreCase));
                if (teamEntry != null && teamEntry.redDot != null)
                    teamEntry.redDot.SetActive(false);
                _teamWindow.OpenTeam();
                return;
            }
            if (string.Equals(featureId, "Shard", StringComparison.OrdinalIgnoreCase) && _shardWindow != null)
            {
                if (modalOverlay != null) modalOverlay.SetActive(false);
                var shardEntry = featureIcons.Find(e => string.Equals(e.featureId, featureId, StringComparison.OrdinalIgnoreCase));
                if (shardEntry != null && shardEntry.redDot != null)
                    shardEntry.redDot.SetActive(false);
                _shardWindow.OpenShardWindow();
                return;
            }

            if (modalOverlay == null) return;
            _activeFeatureId = featureId;
            _activeTabIndex = tabIdx;
            modalOverlay.SetActive(true);

            var entry = featureIcons.Find(e => string.Equals(e.featureId, featureId, StringComparison.OrdinalIgnoreCase));
            if (entry != null && entry.redDot != null)
                entry.redDot.SetActive(false);

            if (modalHeaderIcon != null)
            {
                Sprite hdrSp = entry != null && entry.iconSprite != null ? entry.iconSprite : GetSprite("icon_huodong");
                modalHeaderIcon.sprite = hdrSp;
                modalHeaderIcon.enabled = hdrSp != null;
            }

            PopulateFeatureModal(featureId, entry, tabIdx);
        }

        private void ClearChildren(RectTransform rt)
        {
            if (rt == null) return;
            for (int i = rt.childCount - 1; i >= 0; i--)
                Destroy(rt.GetChild(i).gameObject);
        }

        private void BuildTabs(string[] tabs, int selectedIdx)
        {
            ClearChildren(modalTabBar);
            if (tabs == null || tabs.Length == 0) return;

            float w = Mathf.Min(230f, (1320f - (tabs.Length - 1) * 10f) / tabs.Length);
            Sprite tabBg = GetSprite("button_blue01");
            Sprite tabActiveBg = GetSprite("button_blue02");

            for (int i = 0; i < tabs.Length; i++)
            {
                int capturedIdx = i;
                bool active = i == selectedIdx;
                var tabGo = new GameObject($"Tab_{i}");
                tabGo.transform.SetParent(modalTabBar, false);
                var rt = tabGo.AddComponent<RectTransform>();
                rt.anchorMin = new Vector2(0f, 0.5f);
                rt.anchorMax = new Vector2(0f, 0.5f);
                rt.pivot = new Vector2(0f, 0.5f);
                rt.anchoredPosition = new Vector2(i * (w + 10f), 0f);
                rt.sizeDelta = new Vector2(w, 46f);

                var img = tabGo.AddComponent<Image>();
                img.sprite = active ? (tabActiveBg != null ? tabActiveBg : tabBg) : tabBg;
                img.color = active ? new Color(1f, 0.90f, 0.42f, 1f) : new Color(0.75f, 0.88f, 1f, 0.92f);

                var btn = tabGo.AddComponent<Button>();
                btn.onClick.AddListener(() => OpenFeatureWindow(_activeFeatureId, capturedIdx));

                var txt = CreateLabel(tabGo.transform, tabs[i], 16, FontStyle.Bold, TextAnchor.MiddleCenter, active ? new Color(0.12f, 0.08f, 0.02f) : Color.white);
                Stretch(txt.rectTransform, 6f, 2f, -6f, -2f);
            }
        }

        private void PopulateFeatureModal(string featureId, FeatureIconEntry entry, int tabIdx)
        {
            ClearChildren(modalContentArea);

            var p = AuthenticGameDataManager.Player;
            string titleEn = entry != null ? entry.titleEn.Replace("\n", " ") : featureId;
            string titleVi = entry != null ? entry.titleVi : "Hệ Thống Gốc";

            if (modalTitleText != null)
                modalTitleText.text = $"{titleEn.ToUpperInvariant()}   <size=19><color=#7EE787>—  {titleVi}</color></size>";

            if (modalSubtitleText != null)
            {
                string netBadge = p.isServerConnected ? "<color=#58FF88>[Server Online]</color>" : "<color=#FFD94D>[Local Cache]</color>";
                modalSubtitleText.text = $"{netBadge}  Trainer: {p.trainerName} (Lv.{p.level} • VIP {p.vipLevel})   |   Diamonds: {p.diamonds:N0}   |   Gold: {p.gold:N0}   |   VIT: {p.stamina}/{p.maxStamina}";
            }

            if (_authenticBuilder == null)
                _authenticBuilder = new AuthenticFeatureWindowBuilder(this, _uiFont);

            string[] tabs = _authenticBuilder.GetTabsForFeature(featureId);
            int clampedTab = (tabs != null && tabs.Length > 0) ? Mathf.Clamp(tabIdx, 0, tabs.Length - 1) : 0;
            BuildTabs(tabs, clampedTab);
            _authenticBuilder.BuildFeatureContent(featureId, clampedTab, modalContentArea, gameCamera, playerController, currentMapDisplayName);
        }

        private Text CreateLabel(Transform parent, string text, int size, FontStyle style, TextAnchor align, Color color)
        {
            var go = new GameObject("Label");
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            var txt = go.AddComponent<Text>();
            txt.font = _uiFont;
            txt.text = text;
            txt.fontSize = size;
            txt.fontStyle = style;
            txt.alignment = align;
            txt.color = color;
            txt.supportRichText = true;
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
            sh.effectDistance = new Vector2(1.2f, -1.2f);
            return txt;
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
