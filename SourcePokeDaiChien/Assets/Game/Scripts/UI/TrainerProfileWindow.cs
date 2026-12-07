using System;
using System.Collections.Generic;
using PokeMaster.Data;
using PokeMaster.Network;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PokeMaster.UI
{
    /// <summary>
    /// Full-Screen Original Trainer Profile UI Window (7 Right Vertical Tabs: Overview, Title, Costume, Doll, Tech, System, Master).
    /// - Zero screenshot crops! Uses 100% real 3D Models (SkinnedMeshRenderer + Animator) rendered live via Profile3DStageController
    ///   & Profile3DCameraController into a full-screen RawImage RenderTexture, plus real extracted icons & procedural sci-fi hex frames.
    /// - Players can drag left/right on the 3D stage to rotate the 3D Trainer + Gogoat mount, 3D Costumes, or 3D Dolls in real time.
    /// </summary>
    public class TrainerProfileWindow : MonoBehaviour
    {
        public enum ProfileTab
        {
            Overview = 0,
            Title = 1,
            Costume = 2,
            Doll = 3,
            Tech = 4,
            System = 5,
            Master = 6,
            Mount = 7,
        }

        [Serializable]
        private class TitleEntry
        {
            public string titleName;
            public string detailName;
            public Color badgeColor;
            public bool acquired;
            public int hp;
            public int patk;
            public int pdef;
            public int spatk;
            public int spdef;
            public int speed;
            public string condition;
        }

        [Serializable]
        private class CostumeEntry
        {
            public string name;
            public string modelId;
            public string iconKey;
            public string category;
            public string description;
            public string statSummary;
            public int shardsHave;
            public int shardsNeed;
            public bool unlocked;
        }

        [Serializable]
        private class DollEntry
        {
            public string name;
            public string modelId;
            public string iconKey;
            public string rarity; // "Normal", "Rare", "Epic"
            public string bonusLine;
            public int shardsHave;
            public int shardsNeed;
            public bool unlocked;
        }

        [Serializable]
        private class TechEntry
        {
            public string name;
            public string iconKey;
            public string statLabel;
            public int level;
            public int bonusPctPerLv;
        }

        [Serializable]
        private class MountEntry
        {
            public int mountId;
            public string name;
            public string modelId;
            public string iconKey;
            public string category;
            public int quality;
            public int speedPct;
            public string idleClip;
            public string runClip;
            public string riderIdleClip;
            public string riderRunClip;
            public float yawOffset;
            public Vector3 posedSpan;
            public float posedMinY;
            public string description;
            public string sourceDesc;
            public bool unlocked;
        }

        private MainGameHUDController _hud;
        private Profile3DStageController _stage3D;
        private Func<string, Sprite> _getSprite;
        private Font _font;

        // Live persistent trainer state
        private static string _trainerName = "YesBrent";
        private static int _profileLevel = 20;
        private static int _profileExp = 118;
        private static int _profileExpMax = 220;
        private static int _pokemonAmount = 24;
        private static int _levelLimit = 23;
        private static string _guildName = "No Guild";
        private static string _accountCode = "v2jodo#73112669";
        private static int _masterLevel = 0;

        private ProfileTab _currentTab = ProfileTab.Overview;
        private bool _overviewPanelVisible = false;
        private int _selectedTitleIdx = 0;
        private int _titleLeftSubTab = 0;  // 0 = All Titles, 1 = Owned
        private int _titleRightSubTab = 1; // 0 = Total Attribute, 1 = Details
        private int _selectedCostumeIdx = 0;
        private int _selectedDollIdx = 0;
        private int _selectedTechIdx = 0;
        private int _selectedMountIdx = 17; // Gogoat (HT_ZQ_ZuoQiShanYang) default
        private static int _equippedMountIdx = -1; // -1 = on foot until player clicks Ride Now
        private bool _mountPlayRunAnim = false;
        private bool _mountShowRider = true;
        private bool _filterObtained = true;
        private bool _filterNotObtained = false;

        // Generated sci-fi UI procedural sprites
        private Sprite _spHexPanelBg;
        private Sprite _spHexHeaderNotch;
        private Sprite _spTabHexBlue;
        private Sprite _spTabHexGold;
        private Sprite _spCyanCloseBtn;
        private Sprite _spYellowBtn;
        private Sprite _spCyanBtn;
        private Sprite _spBlueSquareCard;

        // UI references
        private RawImage _stageRawImage;
        private RectTransform _topBarRoot;
        private Image _imgOverheadTitleBanner;
        private Text _txtTrainerName;
        private RectTransform _topRightDiamondPill;
        private Text _txtTopRightDiamond;
        private Button _btnAttributeRight;
        private RectTransform _rightTabColumnRoot;
        private readonly Image[] _tabButtonImages = new Image[7];

        // Tab 1: Overview
        private RectTransform _overviewPanel;
        private Text _txtOverviewLv;
        private Text _txtOverviewExp;
        private RectTransform _overviewExpFill;
        private Text _txtOverviewVip;
        private Text _txtOverviewAmount;
        private Text _txtOverviewLimit;
        private Text _txtOverviewGuild;

        // Tab 2: Title
        private RectTransform _titleLeftPanel;
        private RectTransform _titleRightPanel;
        private Image _btnAllTitlesTabImg;
        private Image _btnOwnedTitlesTabImg;
        private Image _btnTotalAttrTabImg;
        private Image _btnDetailsTabImg;
        private readonly List<Outline> _titleCardOutlines = new List<Outline>();
        private Text _txtTitleDetailName;
        private Text _txtTitleAcquiredStatus;
        private Text _txtTitleStatsValues;
        private Text _txtTitleCondition;

        // Tab 3: Costume
        private RectTransform _costumeOverlay;
        private readonly List<Outline> _costumeCellOutlines = new List<Outline>();
        private Text _txtCostumeSpeech;
        private Text _txtCostumeNameLock;
        private Text _txtCostumeShardCount;
        private Text _txtCostumeUnlockBtnLabel;
        private GameObject _chkObtainedTick;
        private GameObject _chkNotObtainedTick;

        // Tab 4: Doll
        private RectTransform _dollOverlay;
        private readonly List<Outline> _dollCellOutlines = new List<Outline>();
        private Text _txtDollTopName;
        private Text _txtDollSpeechBonus;
        private Text _txtDollShardCount;
        private Text _txtDollUnlockBtnLabel;

        // Tab 8: Mount Showcase Overlay
        private RectTransform _mountOverlay;
        private readonly List<Outline> _mountCellOutlines = new List<Outline>();
        private Text _txtMountTopName;
        private Text _txtMountSpeechDesc;
        private Text _txtMountSpeedSource;
        private Text _txtMountRideBtnLabel;
        private Text _txtMountAnimToggleLabel;
        private Text _txtMountRiderToggleLabel;

        // Tab 5: Tech
        private RectTransform _techRightPanel;
        private readonly List<Outline> _techRowOutlines = new List<Outline>();
        private readonly List<Text> _techLvTexts = new List<Text>();
        private readonly List<Text> _techStatTexts = new List<Text>();

        // Tab 6: System
        private RectTransform _systemCenterModal;
        private GameObject _systemSubPopup;
        private Text _txtSystemSubTitle;
        private Text _txtSystemSubBody;

        // Tab 7: Master
        private RectTransform _masterRightPanel;
        private Text _txtMasterLevel;
        private Text _txtMasterStatsCol;

        // Rename & Toast
        private GameObject _renamePopup;
        private InputField _renameInput;
        private Text _profileToastText;
        private float _toastTimer;

        private readonly TitleEntry[] _titles =
        {
            new TitleEntry
            {
                titleName = "★ Novice Trainer ★",
                detailName = "Trainee Trainer",
                badgeColor = new Color(0.75f, 0.84f, 0.96f),
                acquired = false,
                hp = 100, patk = 10, pdef = 5, spatk = 10, spdef = 5, speed = 2,
                condition = "Complete Level 20 \"Trainee Trainer\" Task"
            },
            new TitleEntry
            {
                titleName = "☾ Poké Master ☽",
                detailName = "Poké Master",
                badgeColor = new Color(0.95f, 0.82f, 0.42f),
                acquired = false,
                hp = 500, patk = 60, pdef = 40, spatk = 60, spdef = 40, speed = 15,
                condition = "Collect 150 Pokémon in the Hytac Pokédex"
            },
            new TitleEntry
            {
                titleName = "⚔ Arena Master ⚔",
                detailName = "Arena Master",
                badgeColor = new Color(0.96f, 0.62f, 0.28f),
                acquired = false,
                hp = 800, patk = 95, pdef = 65, spatk = 95, spdef = 65, speed = 25,
                condition = "Reach Rank #1 in Champions League Arena"
            },
            new TitleEntry
            {
                titleName = "♛ A World Of Friends ♛",
                detailName = "A World Of Friends",
                badgeColor = new Color(0.48f, 0.92f, 1f),
                acquired = true,
                hp = 300, patk = 30, pdef = 20, spatk = 30, spdef = 20, speed = 10,
                condition = "Add 50 Trainer Friends in Hector City"
            },
            new TitleEntry
            {
                titleName = "✦ Daily Sign-in ✦",
                detailName = "Daily Sign-in",
                badgeColor = new Color(0.55f, 0.96f, 0.62f),
                acquired = true,
                hp = 200, patk = 20, pdef = 15, spatk = 20, spdef = 15, speed = 5,
                condition = "Cumulative Check-In for 30 Days"
            },
        };

        private readonly CostumeEntry[] _costumes =
        {
            new CostumeEntry { name = "Rika Nonaka (Ruki)", modelId = "DM_ZJ_DaYuanYangQiu", iconKey = "fashion_avatar_DM_ZJ_DaYuanYangQiu", category = "Special Suits", description = "Authentic Special Suits - Ruki Nữ Chính Digimon Tamers.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Special Suits Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Special Digimon Tamer K", modelId = "DM_ZJ_K", iconKey = "fashion_avatar_DM_ZJ_K", category = "Special Suits", description = "Authentic Special Suits - Huấn Luyện Viên Đặc Biệt K.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Special Suits Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Kouji Minamoto", modelId = "DM_ZJ_KongTai", iconKey = "fashion_avatar_DM_ZJ_KongTai", category = "Special Suits", description = "Authentic Special Suits - Kouji Chiến Binh Ánh Sáng Digimon.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Special Suits Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Ryuji Sakamoto Tamer", modelId = "DM_ZJ_LongSi", iconKey = "fashion_avatar_DM_ZJ_LongSi", category = "Special Suits", description = "Authentic Special Suits - Ryuji Huấn Luyện Viên Rồng.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Special Suits Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Vehicle / Mount Tamer", modelId = "DM_ZJ_LuChe", iconKey = "fashion_avatar_DM_ZJ_LuChe", category = "Special Suits", description = "Authentic Special Suits - Người Điều Khiển Chiến Xa Digimon.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Special Suits Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Takuya Kanbara", modelId = "DM_ZJ_TuoRen", iconKey = "fashion_avatar_DM_ZJ_TuoRen", category = "Special Suits", description = "Authentic Special Suits - Takuya Thủ Lĩnh Chiến Binh Digimon.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Special Suits Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Henry Wong (Jianliang)", modelId = "DM_ZJ_XiangYu_Nan", iconKey = "fashion_avatar_DM_ZJ_XiangYu_Nan", category = "Special Suits", description = "Authentic Special Suits - Jianliang Huấn Luyện Viên Digimon.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Special Suits Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Takato Matsuki (XiaoYe)", modelId = "DM_ZJ_XiaoYe", iconKey = "fashion_avatar_DM_ZJ_XiaoYe", category = "Special Suits", description = "Authentic Special Suits - Takato Nhân Vật Chính Digimon Tamers.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Special Suits Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Yu Amano Digimon", modelId = "DM_ZJ_You", iconKey = "fashion_avatar_DM_ZJ_You", category = "Special Suits", description = "Authentic Special Suits - Yu Nhân Vật Digimon Fusion.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Special Suits Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Colress (Story)", modelId = "HT_NPC_AKeLuoMa", iconKey = "fashion_avatar_HT_NPC_AKeLuoMa", category = "Master Suit", description = "Authentic Master Suit - Colress Team Plasma.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Master Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "HT_NPC_Chao", modelId = "HT_NPC_Chao", iconKey = "fashion_avatar_HT_NPC_Chao", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Chao.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Cyrus (Story)", modelId = "HT_NPC_ChiRi", iconKey = "fashion_avatar_HT_NPC_ChiRi", category = "Master Suit", description = "Authentic Master Suit - Cyrus Team Galactic.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Master Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Maxie (Matsubusa)", modelId = "HT_NPC_ChiYanSong", iconKey = "fashion_avatar_HT_NPC_ChiYanSong", category = "Master Suit", description = "Authentic Master Suit - Thủ Lĩnh Đội Dung Nham Maxie.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Master Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Hatsune Miku (ChuYin)", modelId = "HT_NPC_ChuYin", iconKey = "fashion_avatar_HT_NPC_ChuYin", category = "Special Suits", description = "Authentic Special Suits - Hatsune Miku Crossover Anime.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Special Suits Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Professor Oak", modelId = "HT_NPC_DaMuBuoShi", iconKey = "fashion_avatar_HT_NPC_DaMuBuoShi", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Giáo Sư Oak (Đại Mộc Bác Sĩ).\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Steven Stone (Story)", modelId = "HT_NPC_DaWu", iconKey = "fashion_avatar_HT_NPC_DaWu", category = "Master Suit", description = "Authentic Event Suits - Quán quân Đại Ngô Cốt Truyện.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Event Suits Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Professor Sycamore", modelId = "HT_NPC_FaTongBoShi", iconKey = "fashion_avatar_HT_NPC_FaTongBoShi", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Giáo Sư Sycamore (Pháp Đồng Bác Sĩ).\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Tate & Liza (NPC)", modelId = "HT_NPC_Feng", iconKey = "fashion_avatar_HT_NPC_Feng", category = "Gym Leader Suit", description = "Authentic Ordinary Suit - Song Sinh Cốt Truyện.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Steel Gym Leader", modelId = "HT_NPC_GangXiGuanZhang", iconKey = "fashion_avatar_HT_NPC_GangXiGuanZhang", category = "Gym Leader Suit", description = "Authentic Ordinary Suit - Thủ Lĩnh Đạo Quán Thép Byron.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Team Magma Admin (Courtney)", modelId = "HT_NPC_GouHuo", iconKey = "fashion_avatar_HT_NPC_GouHuo", category = "Event Suits", description = "Authentic Ordinary Suit - Cán Bộ Đội Dung Nham Courtney.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Butler Steward", modelId = "HT_NPC_GuanJiaShuShu", iconKey = "fashion_avatar_HT_NPC_GuanJiaShuShu", category = "Ordinary Suit", description = "Authentic Special Suits - Quản Gia Biệt Thự Crossover.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Special Suits Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Histoire (Neptunia)", modelId = "HT_NPC_Histoire", iconKey = "fashion_avatar_HT_NPC_Histoire", category = "Special Suits", description = "Authentic Special Suits - Histoire Thần Sách Neptunia.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Special Suits Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Nurse Joy", modelId = "HT_NPC_HuShiQiaoYi", iconKey = "fashion_avatar_HT_NPC_HuShiQiaoYi", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Y Tá Joy Trung Tâm Pokémon.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "HT_NPC_HuoJianDuiMiaoMiao", modelId = "HT_NPC_HuoJianDuiMiaoMiao", iconKey = "fashion_avatar_HT_NPC_HuoJianDuiMiaoMiao", category = "Ordinary Suit", description = "Authentic Ordinary Suit - HuoJianDuiMiaoMiao.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Fire Gym Leader", modelId = "HT_NPC_HuoXiDaoZhang", iconKey = "fashion_avatar_HT_NPC_HuoXiDaoZhang", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Thủ Lĩnh Đạo Quán Lửa Blaine.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Mars (Commander NPC)", modelId = "HT_NPC_HuoXing", iconKey = "fashion_avatar_HT_NPC_HuoXing", category = "Event Suits", description = "Authentic Event Suits - Hỏa Tinh Team Galactic.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Event Suits Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Diantha (Carnet)", modelId = "HT_NPC_KaLuNai", iconKey = "fashion_avatar_HT_NPC_KaLuNai", category = "Master Suit", description = "Authentic Master Suit - Đại Minh Tinh Quán Quân Diantha.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Master Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Ghetsis (Story)", modelId = "HT_NPC_KuiQiSi", iconKey = "fashion_avatar_HT_NPC_KuiQiSi", category = "Master Suit", description = "Authentic Master Suit - Ghetsis Team Plasma.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Master Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Ram (Re:Zero)", modelId = "HT_NPC_LaMu", iconKey = "fashion_avatar_HT_NPC_LaMu", category = "Ordinary Suit", description = "Authentic Special Suits - Ram Hầu Gái Tóc Hồng Re:Zero.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Special Suits Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Rem (Re:Zero)", modelId = "HT_NPC_LeiMu", iconKey = "fashion_avatar_HT_NPC_LeiMu", category = "Ordinary Suit", description = "Authentic Special Suits - Rem Ma Hầu Gái Re:Zero.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Special Suits Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Lillie (Alola Hat)", modelId = "HT_NPC_LiLiAi", iconKey = "fashion_avatar_HT_NPC_LiLiAi", category = "Master Suit", description = "Authentic Master Suit - Lillie Nón Trắng Alola.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Master Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Lilia Anime Special", modelId = "HT_NPC_LiLiYa", iconKey = "fashion_avatar_HT_NPC_LiLiYa", category = "Ordinary Suit", description = "Authentic Special Suits - Thiếu Nữ Lilia Huyền Ảo.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Special Suits Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Luo Tianyi (Vocaloid)", modelId = "HT_NPC_LuoTianYi", iconKey = "fashion_avatar_HT_NPC_LuoTianYi", category = "Ordinary Suit", description = "Authentic Special Suits - Lạc Thiên Y Vocaloid Trung Hoa.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Special Suits Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Player's Mom", modelId = "HT_NPC_MaMa", iconKey = "fashion_avatar_HT_NPC_MaMa", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Mẹ Của Nhân Vật Chính.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "HT_NPC_MaNiuLa", modelId = "HT_NPC_MaNiuLa", iconKey = "fashion_avatar_HT_NPC_MaNiuLa", category = "Ordinary Suit", description = "Authentic Ordinary Suit - MaNiuLa.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Marnie (Story NPC)", modelId = "HT_NPC_MaRuiYin", iconKey = "fashion_avatar_HT_NPC_MaRuiYin", category = "Master Suit", description = "Authentic Master Suit - Marnie Spikemuth.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Master Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Valerie (Story NPC)", modelId = "HT_NPC_MaXiu", iconKey = "fashion_avatar_HT_NPC_MaXiu", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Valerie Đạo Quán Tiên.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Boy NPC", modelId = "HT_NPC_Nan", iconKey = "fashion_avatar_HT_NPC_Nan", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Cậu Bé NPC Thành Phố.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Gian / Takeshi Goda", modelId = "HT_NPC_PangHu", iconKey = "fashion_avatar_HT_NPC_PangHu", category = "Ordinary Suit", description = "Authentic Special Suits - Chaien (PangHu) Doraemon Crossover.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Special Suits Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Norman (Story NPC)", modelId = "HT_NPC_QianLi", iconKey = "fashion_avatar_HT_NPC_QianLi", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Norman Cha Nhân Vật Chính.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Pokemart Clerk", modelId = "HT_NPC_ShouHuoYuan", iconKey = "fashion_avatar_HT_NPC_ShouHuoYuan", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Nhân Viên Thu Ngân Cửa Hàng.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Archie (Story)", modelId = "HT_NPC_ShuiWuTong", iconKey = "fashion_avatar_HT_NPC_ShuiWuTong", category = "Master Suit", description = "Authentic Master Suit - Archie Team Aqua.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Master Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Jessie (Musashi NPC)", modelId = "HT_NPC_WuZang", iconKey = "fashion_avatar_HT_NPC_WuZang", category = "Event Suits", description = "Authentic Event Suits - Musashi Đội Hỏa Tiễn.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Event Suits Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Zinnia (Story NPC)", modelId = "HT_NPC_XiJiaNa", iconKey = "fashion_avatar_HT_NPC_XiJiaNa", category = "Event Suits", description = "Authentic Ordinary Suit - Zinnia Cốt Truyện Delta.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Clemont (Story NPC)", modelId = "HT_NPC_XiTeLong", iconKey = "fashion_avatar_HT_NPC_XiTeLong", category = "Gym Leader Suit", description = "Authentic Ordinary Suit - Clemont Nhà Sáng Chế.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "James (Kojiro NPC)", modelId = "HT_NPC_XiaoCiLang", iconKey = "fashion_avatar_HT_NPC_XiaoCiLang", category = "Event Suits", description = "Authentic Event Suits - Kojiro Đội Hỏa Tiễn.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Event Suits Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Blue (Story NPC)", modelId = "HT_NPC_XiaoMao", iconKey = "fashion_avatar_HT_NPC_XiaoMao", category = "Default Suit", description = "Authentic Master Suit - Blue Gary Oak.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Master Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Misty (Original Gym)", modelId = "HT_NPC_XiaoXia", iconKey = "fashion_avatar_HT_NPC_XiaoXia", category = "Gym Leader Suit", description = "Authentic Ordinary Suit - Thủ Lĩnh Đạo Quán Nước Misty Cerulean.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Misty (Bikini)", modelId = "HT_NPC_XiaoXia_YZ", iconKey = "fashion_avatar_HT_NPC_XiaoXia_YZ", category = "Event Suits", description = "Authentic Event Suits - Misty Đồ Bơi Mùa Hè.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Event Suits Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "HT_NPC_XiaoYao", modelId = "HT_NPC_XiaoYao", iconKey = "fashion_avatar_HT_NPC_XiaoYao", category = "Ordinary Suit", description = "Authentic Ordinary Suit - XiaoYao.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "HT_NPC_XiaoZhong", modelId = "HT_NPC_XiaoZhong", iconKey = "fashion_avatar_HT_NPC_XiaoZhong", category = "Ordinary Suit", description = "Authentic Ordinary Suit - XiaoZhong.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Team Grunt Underling", modelId = "HT_NPC_XieEZuZhiXiaoDi", iconKey = "fashion_avatar_HT_NPC_XieEZuZhiXiaoDi", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Tay Sai Tổ Chức Phản Diện.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Flannery (Story NPC)", modelId = "HT_NPC_YaSha", iconKey = "fashion_avatar_HT_NPC_YaSha", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Flannery Đạo Quán Lửa.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Lab Assistant", modelId = "HT_NPC_YanJiuSuoGongZuoRenYuan", iconKey = "fashion_avatar_HT_NPC_YanJiuSuoGongZuoRenYuan", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Nghiên Cứu Viên Viện Khoa Học.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Rin Tohsaka Special", modelId = "HT_NPC_YuanBanLin", iconKey = "fashion_avatar_HT_NPC_YuanBanLin", category = "Ordinary Suit", description = "Authentic Special Suits - Rin Phong Cách Anime Phép Thuật.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Special Suits Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Viola (Story NPC)", modelId = "HT_NPC_ZiLuoLan", iconKey = "fashion_avatar_HT_NPC_ZiLuoLan", category = "Gym Leader Suit", description = "Authentic Ordinary Suit - Viola Nhiếp Ảnh Gia.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Koga (Ninja Master)", modelId = "HT_ZJ_AJu", iconKey = "fashion_avatar_1030", category = "Gym Leader Suit", description = "Authentic Ordinary Suit - Bậc Thầy Ninja Koga.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Colress (Achroma)", modelId = "HT_ZJ_AKeLuoMa", iconKey = "fashion_avatar_1019", category = "Master Suit", description = "Authentic Master Suit - Nhà Khoa Học Colress.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Master Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Acerola", modelId = "HT_ZJ_ASaiLuoLa", iconKey = "fashion_avatar_2015", category = "Master Suit", description = "Authentic Master Suit - Đội Trưởng Thử Thách Ma Acerola.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Master Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Alain (Mega Charizard)", modelId = "HT_ZJ_AiLan", iconKey = "fashion_avatar_1033", category = "Master Suit", description = "Authentic Master Suit - Alain Quán quân Giải Đấu Kalos.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Master Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Iris (Bikini)", modelId = "HT_ZJ_AiLiSi_YongZhuang", iconKey = "fashion_avatar_2032", category = "Event Suits", description = "Authentic Event Suits - Iris Đồ Bơi Mùa Hè.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Event Suits Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Giovanni (Sakaki Boss)", modelId = "HT_ZJ_BanMuLaoDa", iconKey = "fashion_avatar_101002", category = "Master Suit", description = "Authentic Event Suits - Trùm Đội Hỏa Tiễn Giovanni.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Event Suits Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Pokemon Breeder Male", modelId = "HT_ZJ_BaoKeMengBaoYuJia_Nan", iconKey = "fashion_avatar_1008", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Nhà Nuôi Dưỡng Pokémon Nam.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "HT_ZJ_BaoYuJia_Nv", modelId = "HT_ZJ_BaoYuJia_Nv", iconKey = "fashion_avatar_2011", category = "Ordinary Suit", description = "Authentic Ordinary Suit - BaoYuJia_Nv.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Leaf / Green", modelId = "HT_ZJ_BiLan", iconKey = "fashion_avatar_2043", category = "Event Suits", description = "Authentic Event Suits - Nữ Huấn Luyện Viên Kanto Bích Lam.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Event Suits Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "HT_ZJ_BoNi", modelId = "HT_ZJ_BoNi", iconKey = "fashion_avatar_2028", category = "Ordinary Suit", description = "Authentic Ordinary Suit - BoNi.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Plumeria (Alternate)", modelId = "HT_ZJ_BuErMeiLi", iconKey = "fashion_avatar_2047", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Plumeria Biến Thể Thời Trang.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Main Female Trainer (Elaine & Eevee - HT_ZJ_ZhuJue Nữ)", modelId = "HT_ZJ_BuMei", iconKey = "fashion_avatar_2901", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Nhân Vật Chính Nữ Gốc (Elaine & Eevee).\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Main Female Trainer (White Shirt)", modelId = "HT_ZJ_BuMeiBaiChenShan", iconKey = "fashion_avatar_2909", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Nhân Vật Chính Nữ - Áo Sơ Mi Trắng Thanh Lịch.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Main Female Trainer (Leafeon Style)", modelId = "HT_ZJ_BuMeiCaoYiBu", iconKey = "fashion_avatar_2908", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Nhân Vật Chính Nữ - Thời Trang Leafeon.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Main Female Trainer (Team Rocket Black)", modelId = "HT_ZJ_BuMeiHuoJianDui", iconKey = "fashion_avatar_2903", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Nhân Vật Chính Nữ - Đồng Phục Đội Hỏa Tiễn (Đen).\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Main Female Trainer (Team Rocket White)", modelId = "HT_ZJ_BuMeiHuoJianDuiBai", iconKey = "fashion_avatar_2907", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Nhân Vật Chính Nữ - Đồng Phục Đội Hỏa Tiễn (Trắng).\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Main Female Trainer (Police Officer)", modelId = "HT_ZJ_BuMeiJingCha", iconKey = "fashion_avatar_2906", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Nhân Vật Chính Nữ - Đồng Phục Nữ Cảnh Sát.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Main Female Trainer (Camouflage)", modelId = "HT_ZJ_BuMeiMiCai", iconKey = "fashion_avatar_2904", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Nhân Vật Chính Nữ - Quân Phục Rằn Ri.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Main Female Trainer (Sailor)", modelId = "HT_ZJ_BuMeiShuiShou", iconKey = "fashion_avatar_2905", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Nhân Vật Chính Nữ - Đồng Phục Thủy Thủ.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Main Female Trainer (Formal Suit)", modelId = "HT_ZJ_BuMeiXiFu", iconKey = "fashion_avatar_2902", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Nhân Vật Chính Nữ - Âu Phục Quý Tộc.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Main Female Trainer (Eevee Outfit)", modelId = "HT_ZJ_BuMeiYiBu", iconKey = "fashion_avatar_2910", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Nhân Vật Chính Nữ - Trang Phục Eevee.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Main Female Trainer (Eevee Special)", modelId = "HT_ZJ_BuMeiYiBu02", iconKey = "fashion_avatar_2911", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Nhân Vật Chính Nữ - Trang Phục Eevee Đặc Biệt.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "HT_ZJ_Chao", modelId = "HT_ZJ_Chao", iconKey = "fashion_avatar_1015", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Chao.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Cyrus (Akagi)", modelId = "HT_ZJ_ChiRi", iconKey = "fashion_avatar_1018", category = "Master Suit", description = "Authentic Master Suit - Thủ Lĩnh Tối Cao Đội Ngân Hà Cyrus.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Master Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "HT_ZJ_ChiYanSong", modelId = "HT_ZJ_ChiYanSong", iconKey = "fashion_avatar_1017", category = "Ordinary Suit", description = "Authentic Ordinary Suit - ChiYanSong.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Red (Legendary)", modelId = "HT_ZJ_ChuanQiChiHong", iconKey = "fashion_avatar_101001", category = "Master Suit", description = "Authentic Event Suits - Huyền Thoại Trainer Red (Xích Hồng).\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Event Suits Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Steven Stone (Daigo)", modelId = "HT_ZJ_DaWu", iconKey = "fashion_avatar_1009", category = "Event Suits", description = "Authentic Event Suits - Quán quân Hoenn Steven Stone.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Event Suits Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Leon (Dande)", modelId = "HT_ZJ_DanDi", iconKey = "fashion_avatar_1034", category = "Master Suit", description = "Authentic Master Suit - Nhà Vô Địch Bất Bại Leon Galar.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Master Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "HT_ZJ_Du", modelId = "HT_ZJ_Du", iconKey = "fashion_avatar_1023", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Du.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Tate & Liza (Feng)", modelId = "HT_ZJ_Feng", iconKey = "fashion_avatar_1013", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Thủ Lĩnh Song Sinh Feng.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Lysandre (Fladari)", modelId = "HT_ZJ_FoLaDaLi", iconKey = "fashion_avatar_1028", category = "Master Suit", description = "Authentic Master Suit - Thủ Lĩnh Đội Hỏa Diễm Lysandre.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Master Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Olympia (Gojika)", modelId = "HT_ZJ_GeJiHua", iconKey = "fashion_avatar_2010", category = "Gym Leader Suit", description = "Authentic Ordinary Suit - Thủ Lĩnh Đạo Quán Huyền Bí Olympia.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Gladion", modelId = "HT_ZJ_GeLaJiOu", iconKey = "fashion_avatar_1035", category = "Event Suits", description = "Authentic Master Suit - Gladion Đối Thủ Alola.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Master Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Team Magma Courtney Battle", modelId = "HT_ZJ_GouHuo", iconKey = "fashion_avatar_2026", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Courtney Đội Dung Nham.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Agent in Black", modelId = "HT_ZJ_HeiYiRen", iconKey = "fashion_avatar_1003", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Đặc Điệp Áo Đen Thần Bí.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "HT_ZJ_HuShiQiaoYi", modelId = "HT_ZJ_HuShiQiaoYi", iconKey = "fashion_avatar_2007", category = "Ordinary Suit", description = "Authentic Ordinary Suit - HuShiQiaoYi.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Mars (Commander)", modelId = "HT_ZJ_HuoXing", iconKey = "fashion_avatar_2027", category = "Event Suits", description = "Authentic Event Suits - Chỉ Huy Hỏa Tinh Đội Ngân Hà.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Event Suits Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Masked Royal / Masked Hero", modelId = "HT_ZJ_JiaMianNan", iconKey = "fashion_avatar_1005", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Anh Hùng Mặt Nạ Đấu Vật.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "HT_ZJ_JiaMianNv", modelId = "HT_ZJ_JiaMianNv", iconKey = "fashion_avatar_2005", category = "Ordinary Suit", description = "Authentic Ordinary Suit - JiaMianNv.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "HT_ZJ_KaLuNai", modelId = "HT_ZJ_KaLuNai", iconKey = "fashion_avatar_2030", category = "Ordinary Suit", description = "Authentic Ordinary Suit - KaLuNai.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "HT_ZJ_KaQi", modelId = "HT_ZJ_KaQi", iconKey = "fashion_avatar_1037", category = "Ordinary Suit", description = "Authentic Ordinary Suit - KaQi.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Kahili", modelId = "HT_ZJ_KaXiLi", iconKey = "fashion_avatar_2023", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Tứ Đại Thiên Vương Bay Kahili Alola.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "HT_ZJ_KeErNi", modelId = "HT_ZJ_KeErNi", iconKey = "fashion_avatar_2014", category = "Ordinary Suit", description = "Authentic Ordinary Suit - KeErNi.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "HT_ZJ_KeNa", modelId = "HT_ZJ_KeNa", iconKey = "fashion_avatar_1031", category = "Ordinary Suit", description = "Authentic Ordinary Suit - KeNa.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Battle Girl Karate", modelId = "HT_ZJ_KongShouDaoShaoNv", iconKey = "fashion_avatar_2003", category = "Default Suit", description = "Authentic Ordinary Suit - Nữ Võ Sĩ Karate Quyết Đấu.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Ghetsis (G-Cis)", modelId = "HT_ZJ_KuiQiSi", iconKey = "fashion_avatar_1020", category = "Master Suit", description = "Authentic Master Suit - Thủ Lĩnh Thao Túng Ghetsis.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Master Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Karen (Karin)", modelId = "HT_ZJ_LiHua", iconKey = "fashion_avatar_2029", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Tứ Đại Thiên Vương Bóng Tối Karen.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Erika (Rika)", modelId = "HT_ZJ_LiJia", iconKey = "fashion_avatar_2041", category = "Gym Leader Suit", description = "Authentic Ordinary Suit - Thủ Lĩnh Đạo Quán Cỏ Erika.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Lillie (Z-Powered)", modelId = "HT_ZJ_LiLiAi", iconKey = "fashion_avatar_2022", category = "Event Suits", description = "Authentic Master Suit - Lillie Quyết Tâm (Z-Powered Form).\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Master Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Lillie (School)", modelId = "HT_ZJ_LiLiAi_QingQingXiaoYuan", iconKey = "fashion_avatar_2034", category = "Master Suit", description = "Authentic Master Suit - Lillie Học Đường Thanh Xuân.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Master Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "HT_ZJ_LiZi", modelId = "HT_ZJ_LiZi", iconKey = "fashion_avatar_2024", category = "Ordinary Suit", description = "Authentic Ordinary Suit - LiZi.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Lance (Wataru)", modelId = "HT_ZJ_LongKui", iconKey = "fashion_avatar_1036", category = "Master Suit", description = "Authentic Event Suits - Quán quân Rồng Kanto / Johto.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Event Suits Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Nessa (Rurina)", modelId = "HT_ZJ_LuLiNa", iconKey = "fashion_avatar_2048", category = "Master Suit", description = "Authentic Master Suit - Thủ Lĩnh Đạo Quán Nước Nessa Galar.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Master Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Lusamine (President)", modelId = "HT_ZJ_LuShaMiNai", iconKey = "fashion_avatar_2040", category = "Master Suit", description = "Authentic Event Suits - Chủ Tịch Quỹ Aether Lusamine.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Event Suits Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Roller Skater (Korrina)", modelId = "HT_ZJ_LunHuaShaoNv", iconKey = "fashion_avatar_2016", category = "Default Suit", description = "Authentic Ordinary Suit - Thiếu Nữ Trượt Patin / Korrina.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Roller Skater Male", modelId = "HT_ZJ_LunHuaXiaoZi", iconKey = "fashion_avatar_1011", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Chàng Trai Trượt Patin Năng Động.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Mallow (Bikini)", modelId = "HT_ZJ_MaAo_YongZhuang", iconKey = "fashion_avatar_2033", category = "Event Suits", description = "Authentic Event Suits - Mallow Đồ Bơi Mùa Hè.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Event Suits Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Marnie (Mary)", modelId = "HT_ZJ_MaRuiYin", iconKey = "fashion_avatar_1021", category = "Master Suit", description = "Authentic Master Suit - Thần Tượng Marnie Galar.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Master Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Valerie (Mache)", modelId = "HT_ZJ_MaXiu", iconKey = "fashion_avatar_2012", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Thủ Lĩnh Đạo Quán Tiên Valerie.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Wallace (Mikuri)", modelId = "HT_ZJ_MiKeLi", iconKey = "fashion_avatar_1029", category = "Master Suit", description = "Authentic Master Suit - Bậc Thầy Trình Diễn Quán quân Wallace.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Master Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Mini Skirt Schoolgirl", modelId = "HT_ZJ_MiNiQun", iconKey = "fashion_avatar_2008", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Nữ Sinh Đồng Phục Váy Ngắn.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Mina (Matsurika)", modelId = "HT_ZJ_MoLi", iconKey = "fashion_avatar_2039", category = "Gym Leader Suit", description = "Authentic Ordinary Suit - Đội Trưởng Thử Thách Tiên Mina.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "New Year Special (Spring)", modelId = "HT_ZJ_MoLiXinChun", iconKey = "fashion_avatar_2045", category = "Event Suits", description = "Authentic Event Suits - Thời Trang Tân Xuân Mộc Lệ.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Event Suits Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "N (Harmonia)", modelId = "HT_ZJ_N", iconKey = "fashion_avatar_1010", category = "Master Suit", description = "Authentic Master Suit - Vương Tử N Team Plasma.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Master Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Sabrina (Natsume)", modelId = "HT_ZJ_NaZi", iconKey = "fashion_avatar_2042", category = "Gym Leader Suit", description = "Authentic Event Suits - Thủ Lĩnh Đạo Quán Siêu Linh Sabrina.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Event Suits Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Classic Boy Trainer", modelId = "HT_ZJ_Nan", iconKey = "fashion_avatar_2018", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Cậu Bé Huấn Luyện Viên Truyền Thống.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Norman (Senri)", modelId = "HT_ZJ_QianLi", iconKey = "fashion_avatar_1027", category = "Gym Leader Suit", description = "Authentic Ordinary Suit - Thủ Lĩnh Đạo Quán Thường Norman.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Serena (Main Kalos Heroine)", modelId = "HT_ZJ_Serena", iconKey = "fashion_avatar_2021", category = "Event Suits", description = "Authentic Event Suits - Nữ Chính Serena (Kalos / Lễ Hội Giáng Sinh).\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Event Suits Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Team Aqua Admin (Shelly)", modelId = "HT_ZJ_ShuiJianGanBu", iconKey = "fashion_avatar_2006", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Cán Bộ Cấp Cao Đội Thủy Tề.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Lana (Suiren)", modelId = "HT_ZJ_ShuiLian", iconKey = "fashion_avatar_2038", category = "Gym Leader Suit", description = "Authentic Event Suits - Đội Trưởng Thử Thách Thủy Liên.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Event Suits Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Archie (Aogiri)", modelId = "HT_ZJ_ShuiWuTong", iconKey = "fashion_avatar_1016", category = "Master Suit", description = "Authentic Master Suit - Thủ Lĩnh Đội Thủy Tề Archie.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Master Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Drake (Genji)", modelId = "HT_ZJ_TianWangYuanZhi", iconKey = "fashion_avatar_1006", category = "Master Suit", description = "Authentic Master Suit - Tứ Đại Thiên Vương Rồng Drake.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Master Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Jessie (Musashi)", modelId = "HT_ZJ_WuZang", iconKey = "fashion_avatar_2031", category = "Event Suits", description = "Authentic Event Suits - Musashi Đội Hỏa Tiễn.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Event Suits Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Zinnia (Higana)", modelId = "HT_ZJ_XiJiaNa", iconKey = "fashion_avatar_2025", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Hậu Duệ Long Tộc Zinnia.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Clemont (Citron)", modelId = "HT_ZJ_XiTeLong", iconKey = "fashion_avatar_1007", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Thủ Lĩnh Đạo Quán Điện Clemont.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "James (Kojiro)", modelId = "HT_ZJ_XiaoCiLang", iconKey = "fashion_avatar_1022", category = "Event Suits", description = "Authentic Event Suits - Kojiro Đội Hỏa Tiễn.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Event Suits Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Elesa (Kamitsure)", modelId = "HT_ZJ_XiaoJuEr", iconKey = "fashion_avatar_2020", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Thủ Lĩnh Đạo Quán Sét Elesa.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Blue (Green / Gary)", modelId = "HT_ZJ_XiaoMao", iconKey = "fashion_avatar_1014", category = "Master Suit", description = "Authentic Master Suit - Quán quân / Đối thủ Blue Gary.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Master Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Main Male Trainer (Chase & Pikachu - HT_ZJ_ZhuJue Nam)", modelId = "HT_ZJ_XiaoQu", iconKey = "fashion_avatar_1901", category = "Gym Leader Suit", description = "Authentic Ordinary Suit - Nhân Vật Chính Nam Gốc (Chase & Pikachu).\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Main Male Trainer (White Shirt)", modelId = "HT_ZJ_XiaoQuBaiChenShan", iconKey = "fashion_avatar_1909", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Nhân Vật Chính Nam - Áo Sơ Mi Trắng Thanh Lịch.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Main Male Trainer (Leafeon Style)", modelId = "HT_ZJ_XiaoQuCaoYiBu", iconKey = "fashion_avatar_1908", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Nhân Vật Chính Nam - Thời Trang Leafeon.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Main Male Trainer (Team Rocket Black)", modelId = "HT_ZJ_XiaoQuHuoJianDui", iconKey = "fashion_avatar_1903", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Nhân Vật Chính Nam - Đồng Phục Đội Hỏa Tiễn (Đen).\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Main Male Trainer (Team Rocket White)", modelId = "HT_ZJ_XiaoQuHuoJianDuiBai", iconKey = "fashion_avatar_1907", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Nhân Vật Chính Nam - Đồng Phục Đội Hỏa Tiễn (Trắng).\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Main Male Trainer (Police Officer)", modelId = "HT_ZJ_XiaoQuJingCha", iconKey = "fashion_avatar_1906", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Nhân Vật Chính Nam - Đồng Phục Cảnh Sát Trưởng.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Main Male Trainer (Camouflage)", modelId = "HT_ZJ_XiaoQuMiCai", iconKey = "fashion_avatar_1904", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Nhân Vật Chính Nam - Quân Phục Rằn Ri.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Main Male Trainer (Sailor)", modelId = "HT_ZJ_XiaoQuShuiShou", iconKey = "fashion_avatar_1905", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Nhân Vật Chính Nam - Đồng Phục Thủy Thủ.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Main Male Trainer (Formal Suit)", modelId = "HT_ZJ_XiaoQuXiFu", iconKey = "fashion_avatar_1902", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Nhân Vật Chính Nam - Âu Phục Quý Tộc.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Main Male Trainer (Eevee Jacket)", modelId = "HT_ZJ_XiaoQuYiBu", iconKey = "fashion_avatar_1910", category = "Master Suit", description = "Authentic Master Suit - Nhân Vật Chính Nam - Trang Phục Eevee.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Master Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Main Male Trainer (Eevee Special)", modelId = "HT_ZJ_XiaoQuYiBu02", iconKey = "fashion_avatar_1911", category = "Master Suit", description = "Authentic Master Suit - Nhân Vật Chính Nam - Trang Phục Eevee Đặc Biệt.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Master Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Victor / Chase (Main Male Original)", modelId = "HT_ZJ_XiaoSheng", iconKey = "fashion_avatar_2044", category = "Master Suit", description = "Authentic Master Suit - Nhân Vật Chính Nam (Victor / Chase Trang Phục Gốc).\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Master Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Chase (Main Male Let's Go Pikachu)", modelId = "HT_ZJ_XiaoShengFangKeMeng", iconKey = "fashion_avatar_2912", category = "Master Suit", description = "Authentic Master Suit - Nhân Vật Chính Nam (Chase & Pikachu Kanto).\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Master Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Victor / Chase (Battle Tower)", modelId = "HT_ZJ_XiaoSheng_DuiZhanTa", iconKey = "fashion_avatar_2913", category = "Master Suit", description = "Authentic Master Suit - Nhân Vật Chính Nam (Trang Phục Tháp Chiến Đấu).\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Master Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Misty (Trainer Battle)", modelId = "HT_ZJ_XiaoXia", iconKey = "fashion_avatar_2017", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Misty Thi Đấu Huấn Luyện Viên.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "May (Haruka)", modelId = "HT_ZJ_XiaoYao", iconKey = "fashion_avatar_2046", category = "Event Suits", description = "Authentic Event Suits - May Nữ chính Hoenn.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Event Suits Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "May (Contest)", modelId = "HT_ZJ_XiaoYaoHuaLiDaSai", iconKey = "fashion_avatar_2035", category = "Event Suits", description = "Authentic Event Suits - May Lễ Hội Cuộc Thi Trình Diễn.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Event Suits Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Gloria / Selene (Main Female Original)", modelId = "HT_ZJ_XiaoYou", iconKey = "fashion_avatar_1032", category = "Master Suit", description = "Authentic Master Suit - Nhân Vật Chính Nữ (Gloria / Selene Trang Phục Gốc).\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Master Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Gloria / Selene (Main Female Quest)", modelId = "HT_ZJ_XiaoYouFangKeMeng", iconKey = "fashion_avatar_1912", category = "Master Suit", description = "Authentic Master Suit - Nhân Vật Chính Nữ (Gloria Trang Phục Khám Phá).\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Master Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Gloria / Selene (Battle Tower)", modelId = "HT_ZJ_XiaoYou_DuiZhanTa", iconKey = "fashion_avatar_1913", category = "Master Suit", description = "Authentic Master Suit - Nhân Vật Chính Nữ (Trang Phục Tháp Chiến Đấu).\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Master Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Lunar New Year Female", modelId = "HT_ZJ_XinNianShiZhuangNv", iconKey = "fashion_avatar_2009", category = "Event Suits", description = "Authentic Event Suits - Thời Trang Tết Nữ Giới.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Event Suits Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Flannery (Asumi)", modelId = "HT_ZJ_YaSha", iconKey = "fashion_avatar_2036", category = "Gym Leader Suit", description = "Authentic Ordinary Suit - Thủ Lĩnh Đạo Quán Lửa Flannery.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Brendan (Contest)", modelId = "HT_ZJ_YouShuHuaLiDaSai", iconKey = "fashion_avatar_1026", category = "Event Suits", description = "Authentic Event Suits - Brendan (Yuki) Cuộc Thi Trình Diễn.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Event Suits Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Siebold (Zumi)", modelId = "HT_ZJ_ZhiMi", iconKey = "fashion_avatar_1012", category = "Ordinary Suit", description = "Authentic Ordinary Suit - Tứ Đại Thiên Vương Nước Siebold.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Main Male Trainer 02 (HT_ZJ_ZhuJueNan02)", modelId = "HT_ZJ_ZhuJueNan02", iconKey = "fashion_avatar_1004", category = "Default Suit", description = "Authentic Ordinary Suit - Nhân Vật Chính Nam (Trang Phục Khởi Đầu 2).\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = true },
            new CostumeEntry { name = "Main Female Trainer 02 (HT_ZJ_ZhuJueNv02)", modelId = "HT_ZJ_ZhuJueNv02", iconKey = "fashion_avatar_2004", category = "Default Suit", description = "Authentic Ordinary Suit - Nhân Vật Chính Nữ (Trang Phục Khởi Đầu 2).\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Cynthia (Original)", modelId = "HT_ZJ_ZhuLan", iconKey = "fashion_avatar_2019", category = "Master Suit", description = "Authentic Event Suits - Quán quân Trúc Lan Trang phục gốc.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Event Suits Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Cynthia (Shirona)", modelId = "HT_ZJ_ZhuLanSDZ", iconKey = "fashion_avatar_2037", category = "Master Suit", description = "Authentic Event Suits - Quán quân Sinnoh (Trúc Lan).\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Event Suits Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Viola (Bizora)", modelId = "HT_ZJ_ZiLuoLan", iconKey = "fashion_avatar_2013", category = "Gym Leader Suit", description = "Authentic Ordinary Suit - Thủ Lĩnh Đạo Quán Bọ Viola.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Main Hero Boy (Default Male)", modelId = "HT_ZJ_ZhuJueNan", iconKey = "fashion_avatar_HT_ZJ_ZhuJueNan", category = "Default Suit", description = "Authentic Ordinary Suit - Nam Chính Mặc Định (Áo Khoác Xanh).\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = true },
            new CostumeEntry { name = "Main Hero Girl (Default Female)", modelId = "HT_ZJ_ZhuJueNv", iconKey = "fashion_avatar_HT_ZJ_ZhuJueNv", category = "Default Suit", description = "Authentic Ordinary Suit - Nữ Chính Mặc Định (Tóc Hai Búi).\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Youth Boy (Starter Male #1002)", modelId = "HT_ZJ_ShaoNian", iconKey = "fashion_avatar_HT_ZJ_ShaoNian", category = "Default Suit", description = "Authentic Ordinary Suit - Thiếu Niên Nam (Mặc Định #1002).\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = true },
            new CostumeEntry { name = "Youth Girl (Starter Female #2002)", modelId = "HT_ZJ_ShaoNv", iconKey = "fashion_avatar_HT_ZJ_ShaoNv", category = "Default Suit", description = "Authentic Ordinary Suit - Thiếu Nữ (Mặc Định #2002).\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Junior Boy (Starter Male #1001)", modelId = "HT_ZJ_ZhengTai", iconKey = "fashion_avatar_HT_ZJ_ZhengTai", category = "Default Suit", description = "Authentic Ordinary Suit - Chính Thái Nam (Mặc Định #1001).\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
            new CostumeEntry { name = "Junior Girl (Starter Female #2001)", modelId = "HT_ZJ_LuoLi", iconKey = "fashion_avatar_HT_ZJ_LuoLi", category = "Default Suit", description = "Authentic Ordinary Suit - Loli Nữ (Mặc Định #2001).\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>", statSummary = "Ordinary Suit Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = false },
        };

        private readonly DollEntry[] _dolls =
        {
            new DollEntry { name = "Pikachu Doll", modelId = "HT_WO_PiKaQiu", iconKey = "doll_avatar_14005", rarity = "Normal", bonusLine = "SP.ATK +200 , SP.DEF +100", shardsHave = 0, shardsNeed = 200 },
            new DollEntry { name = "Shiny Pikachu Doll", modelId = "HT_WO_PiKaQiu_SG", iconKey = "doll_avatar_14009", rarity = "Epic", bonusLine = "HP +5% , ATK +3% , DEF +3%", shardsHave = 0, shardsNeed = 200 },
            new DollEntry { name = "Diancie Doll", modelId = "HT_WO_DiAnXi", iconKey = "doll_avatar_14003", rarity = "Epic", bonusLine = "HP +5% , ATK +3% , DEF +3%", shardsHave = 0, shardsNeed = 200 },
            new DollEntry { name = "Diancie Special Doll 01", modelId = "HT_WO_DiAnXi01", iconKey = "doll_avatar_HT_WO_DiAnXi01", rarity = "Epic", bonusLine = "HP +5% , ATK +3% , DEF +3%", shardsHave = 0, shardsNeed = 200 },
            new DollEntry { name = "Shiny Diancie Doll", modelId = "HT_WO_DiAnXi_SG", iconKey = "doll_avatar_14004", rarity = "Epic", bonusLine = "HP +5% , ATK +3% , DEF +3%", shardsHave = 0, shardsNeed = 200 },
            new DollEntry { name = "Ho-Oh Doll", modelId = "HT_WO_FengWang", iconKey = "doll_avatar_15001", rarity = "Epic", bonusLine = "HP +5% , ATK +3% , DEF +3%", shardsHave = 0, shardsNeed = 200 },
            new DollEntry { name = "Shiny Ho-Oh Doll", modelId = "HT_WO_ShanGuangFengWang", iconKey = "doll_avatar_15002", rarity = "Epic", bonusLine = "HP +5% , ATK +3% , DEF +3%", shardsHave = 0, shardsNeed = 200 },
            new DollEntry { name = "Groudon Doll", modelId = "HT_WO_GuLaDuo", iconKey = "doll_avatar_15003", rarity = "Epic", bonusLine = "HP +5% , ATK +3% , DEF +3%", shardsHave = 0, shardsNeed = 200 },
            new DollEntry { name = "Shiny Groudon Doll", modelId = "HT_WO_GuLaDuo_SG", iconKey = "doll_avatar_15004", rarity = "Epic", bonusLine = "HP +5% , ATK +3% , DEF +3%", shardsHave = 0, shardsNeed = 200 },
            new DollEntry { name = "Palkia Doll", modelId = "HT_WO_PaLuQiYa", iconKey = "doll_avatar_15007", rarity = "Epic", bonusLine = "HP +5% , ATK +3% , DEF +3%", shardsHave = 0, shardsNeed = 200 },
            new DollEntry { name = "Shiny Palkia Doll", modelId = "HT_WO_PaLuQiYa_SG", iconKey = "doll_avatar_HT_WO_PaLuQiYa_SG", rarity = "Epic", bonusLine = "HP +5% , ATK +3% , DEF +3%", shardsHave = 0, shardsNeed = 200 },
            new DollEntry { name = "Celebi Doll", modelId = "HT_WO_XueLaBi", iconKey = "doll_avatar_15005", rarity = "Epic", bonusLine = "HP +5% , ATK +3% , DEF +3%", shardsHave = 0, shardsNeed = 200 },
            new DollEntry { name = "Shiny Celebi Doll", modelId = "HT_WO_XueLaBi_SG", iconKey = "doll_avatar_15006", rarity = "Epic", bonusLine = "HP +5% , ATK +3% , DEF +3%", shardsHave = 0, shardsNeed = 200 },
            new DollEntry { name = "Mega Charizard X Doll", modelId = "HT_WO_PenHuoLongX", iconKey = "doll_avatar_14007", rarity = "Epic", bonusLine = "HP +5% , ATK +3% , DEF +3%", shardsHave = 0, shardsNeed = 200 },
            new DollEntry { name = "Shiny Mega Charizard X", modelId = "HT_WO_PenHuoLongX_SG", iconKey = "doll_avatar_14010", rarity = "Epic", bonusLine = "HP +5% , ATK +3% , DEF +3%", shardsHave = 0, shardsNeed = 200 },
            new DollEntry { name = "Charizard Doll", modelId = "HT_WO_PenHuoLong", iconKey = "doll_avatar_13003", rarity = "Rare", bonusLine = "HP +1000 , P.DEF +200", shardsHave = 0, shardsNeed = 200 },
            new DollEntry { name = "Snorlax Doll", modelId = "HT_WO_KaBiShou", iconKey = "doll_avatar_14001", rarity = "Rare", bonusLine = "HP +1000 , P.DEF +200", shardsHave = 0, shardsNeed = 200 },
            new DollEntry { name = "Shiny Snorlax Doll", modelId = "HT_WO_KaBiShou_SG", iconKey = "doll_avatar_14002", rarity = "Epic", bonusLine = "HP +5% , ATK +3% , DEF +3%", shardsHave = 0, shardsNeed = 200 },
            new DollEntry { name = "Lapras Doll", modelId = "HT_WO_ChengLong", iconKey = "doll_avatar_13002", rarity = "Rare", bonusLine = "HP +1000 , P.DEF +200", shardsHave = 0, shardsNeed = 200 },
            new DollEntry { name = "Golden Magikarp Doll", modelId = "HT_WO_HuangJinLiYuWang", iconKey = "doll_avatar_14008", rarity = "Normal", bonusLine = "SP.ATK +200 , SP.DEF +100", shardsHave = 0, shardsNeed = 200 },
            new DollEntry { name = "Torchic Doll", modelId = "HT_WO_HuoZhiJi", iconKey = "doll_avatar_11002", rarity = "Normal", bonusLine = "SP.ATK +200 , SP.DEF +100", shardsHave = 0, shardsNeed = 200 },
            new DollEntry { name = "Mudkip Doll", modelId = "HT_WO_ShuiYueYu", iconKey = "doll_avatar_11001", rarity = "Normal", bonusLine = "SP.ATK +200 , SP.DEF +100", shardsHave = 0, shardsNeed = 200 },
            new DollEntry { name = "Chespin Doll", modelId = "HT_WO_HaLiLi", iconKey = "doll_avatar_13004", rarity = "Normal", bonusLine = "SP.ATK +200 , SP.DEF +100", shardsHave = 0, shardsNeed = 200 },
            new DollEntry { name = "Meowth Doll", modelId = "HT_WO_MiaoMiao", iconKey = "doll_avatar_14006", rarity = "Normal", bonusLine = "SP.ATK +200 , SP.DEF +100", shardsHave = 0, shardsNeed = 200 },
            new DollEntry { name = "Wailmer Doll", modelId = "HT_WO_PiPiJing", iconKey = "doll_avatar_13001", rarity = "Rare", bonusLine = "HP +1000 , P.DEF +200", shardsHave = 0, shardsNeed = 200 },
        };

        private readonly TechEntry[] _techs =
        {
            new TechEntry { name = "HP Research",      iconKey = "tech_skill_icon_00", statLabel = "HP",      level = 0, bonusPctPerLv = 2 },
            new TechEntry { name = "Power Research",   iconKey = "tech_skill_icon_01", statLabel = "P. ATK",  level = 0, bonusPctPerLv = 2 },
            new TechEntry { name = "Energy Research",  iconKey = "tech_skill_icon_02", statLabel = "SP. ATK", level = 0, bonusPctPerLv = 2 },
            new TechEntry { name = "Skin Research",    iconKey = "tech_skill_icon_03", statLabel = "P. DEF",  level = 0, bonusPctPerLv = 2 },
            new TechEntry { name = "Barrier Research", iconKey = "tech_skill_icon_04", statLabel = "SP. DEF", level = 0, bonusPctPerLv = 2 },
            new TechEntry { name = "Speed Research",   iconKey = "tech_skill_icon_05", statLabel = "Speed",   level = 0, bonusPctPerLv = 1 },
        };

        private readonly MountEntry[] _mounts =
        {
            new MountEntry { mountId = 70091, name = "Koraidon", modelId = "HT_ZQ_GuLeDun", iconKey = "mount_avatar_HT_ZQ_GuLeDun", category = "Legendary Mounts", quality = 5, speedPct = 100, idleClip = "Idle_GuLeDun", runClip = "Run_GuLeDun", riderIdleClip = "Idle_Motor", riderRunClip = "Run_Motor", yawOffset = 0.0f, posedSpan = new Vector3(2.929f, 2.921f, 4.222f), posedMinY = -0.007f, description = "Though similar in appearance to Cyclizar, it is far tougher and more ferocious. Almost nothing is known about its ecology.", sourceDesc = "Obtained by Item Exchange", unlocked = true },
            new MountEntry { mountId = 70092, name = "Miraidon", modelId = "HT_ZQ_MiLeDun", iconKey = "mount_avatar_HT_ZQ_MiLeDun", category = "Legendary Mounts", quality = 5, speedPct = 100, idleClip = "Idle_MiLeDun", runClip = "Run_MiLeDun", riderIdleClip = "Idle_Motor", riderRunClip = "Run_Motor", yawOffset = 0.0f, posedSpan = new Vector3(2.342f, 2.689f, 4.122f), posedMinY = -0.026f, description = "Little is known about it. It bears a resemblance to Cyclizar, yet far surpasses it in power and ruthlessness.", sourceDesc = "Obtained by Item Exchange", unlocked = true },
            new MountEntry { mountId = 7006, name = "Kyogre", modelId = "HT_ZQ_GaiOuKa", iconKey = "mount_avatar_HT_ZQ_GaiOuKa", category = "Legendary Mounts", quality = 5, speedPct = 80, idleClip = "Idle_GaiOuKa", runClip = "Run_GaiOuKa", riderIdleClip = "Idle_GaiOuKa", riderRunClip = "Run_GaiOuKa", yawOffset = 0.0f, posedSpan = new Vector3(5.568f, 1.244f, 4.522f), posedMinY = 0.165f, description = "A mythical Pokémon. It expanded the oceans through heavy rains and massive tsunamis. It clashed fiercely with Groudon.", sourceDesc = "Obtained via Purchase", unlocked = true },
            new MountEntry { mountId = 70061, name = "Shiny Kyogre", modelId = "HT_ZQ_ShangGuangGaiOuKa", iconKey = "mount_avatar_HT_ZQ_ShangGuangGaiOuKa", category = "Legendary Mounts", quality = 5, speedPct = 80, idleClip = "Idle_GaiOuKa", runClip = "Run_GaiOuKa", riderIdleClip = "Idle_GaiOuKa", riderRunClip = "Run_GaiOuKa", yawOffset = 0.0f, posedSpan = new Vector3(5.568f, 1.244f, 4.522f), posedMinY = 0.165f, description = "A mythical Pokémon. It expanded the oceans through heavy rains and massive tsunamis. It clashed fiercely with Groudon.", sourceDesc = "Obtained by Item Exchange", unlocked = true },
            new MountEntry { mountId = 70062, name = "Groudon", modelId = "HT_ZQ_GuLaDuo", iconKey = "mount_avatar_HT_ZQ_GuLaDuo", category = "Legendary Mounts", quality = 5, speedPct = 80, idleClip = "Idle_GuLaDuo", runClip = "Run_GuLaDuo", riderIdleClip = "Idle_GuLaDuo", riderRunClip = "Run_GuLaDuo", yawOffset = 0.0f, posedSpan = new Vector3(3.082f, 3.37f, 4.573f), posedMinY = -0.019f, description = "A legendary Pokémon that expanded the land by evaporating water with searing heat. It once waged fierce battles against Kyogre.", sourceDesc = "Obtained by Item Exchange", unlocked = true },
            new MountEntry { mountId = 70064, name = "Solgaleo", modelId = "HT_ZQ_SuoErJiaLeiOu", iconKey = "mount_avatar_HT_ZQ_SuoErJiaLeiOu", category = "Legendary Mounts", quality = 5, speedPct = 80, idleClip = "Idle_SuoErJiaLeiOu", runClip = "Run_SuoErJiaLeiOu", riderIdleClip = "Idle_SuoErJiaLeiOu", riderRunClip = "Run_SuoErJiaLeiOu", yawOffset = 0.0f, posedSpan = new Vector3(2.906f, 3.39f, 4.994f), posedMinY = -0.043f, description = "Said to hail from another world. It radiates fierce brilliance, illuminating even the darkest night like bright day.", sourceDesc = "Obtained by Item Exchange", unlocked = true },
            new MountEntry { mountId = 70063, name = "Lunala", modelId = "HT_ZQ_LuNaiYaLa", iconKey = "mount_avatar_HT_ZQ_LuNaiYaLa", category = "Flying Mounts", quality = 5, speedPct = 80, idleClip = "Idle_LuNaiYaLa", runClip = "Run_LuNaiYaLa", riderIdleClip = "Idle_LuNaiYaLa", riderRunClip = "Run_LuNaiYaLa", yawOffset = 0.0f, posedSpan = new Vector3(7.984f, 2.506f, 5.09f), posedMinY = 0.734f, description = "Said to hail from another world. It devours light ceaselessly, turning broad daylight as dark as midnight.", sourceDesc = "Obtained by Item Exchange", unlocked = true },
            new MountEntry { mountId = 70053, name = "Xerneas", modelId = "HT_ZQ_ZheErNiYaSi", iconKey = "mount_avatar_HT_ZQ_ZheErNiYaSi", category = "Legendary Mounts", quality = 5, speedPct = 80, idleClip = "Idle_ZheErNiYaSi", runClip = "Run_ZheErNiYaSi", riderIdleClip = "Idle_ZheErNiYaSi", riderRunClip = "Run_ZheErNiYaSi", yawOffset = 0.0f, posedSpan = new Vector3(4.518f, 4.71f, 3.086f), posedMinY = -0.006f, description = "Said to grant eternal life when its horn glows with prismatic light.", sourceDesc = "Obtained by Item Exchange", unlocked = true },
            new MountEntry { mountId = 70052, name = "Cresselia", modelId = "HT_ZQ_KeLeiSeLiYa", iconKey = "mount_avatar_HT_ZQ_KeLeiSeLiYa", category = "Flying Mounts", quality = 4, speedPct = 70, idleClip = "Idle_KeLeiSeLiYa", runClip = "Run_KeLeiSeLiYa", riderIdleClip = "Idle_KeLeiSeLiYa", riderRunClip = "Run_KeLeiSeLiYa", yawOffset = 0.0f, posedSpan = new Vector3(4.139f, 3.303f, 4.126f), posedMinY = 0.602f, description = "As it flies, glittering particles drift from its gossamer‑like wings. It is known as the avatar of the new moon.", sourceDesc = "Obtained by Item Exchange", unlocked = true },
            new MountEntry { mountId = 7005, name = "Latias", modelId = "HT_ZQ_LaDiYaSi", iconKey = "mount_avatar_HT_ZQ_LaDiYaSi", category = "Flying Mounts", quality = 4, speedPct = 70, idleClip = "Idle_LaDiYaSi", runClip = "Run_LaDiYaSi", riderIdleClip = "Idle_LaDiYaSi", riderRunClip = "Run_LaDiYaSi", yawOffset = 0.0f, posedSpan = new Vector3(4.156f, 2.792f, 4.745f), posedMinY = 0.902f, description = "It can sense the feelings of others with great acuity. Upon detecting hostility, it raises all its feathers and threatens foes with shrill cries.", sourceDesc = "Obtained via Purchase", unlocked = true },
            new MountEntry { mountId = 70051, name = "Shiny Latias", modelId = "HT_ZQ_ShanGuangLaDiYaSi", iconKey = "mount_avatar_HT_ZQ_ShanGuangLaDiYaSi", category = "Flying Mounts", quality = 4, speedPct = 70, idleClip = "Idle_LaDiYaSi", runClip = "Run_LaDiYaSi", riderIdleClip = "Idle_LaDiYaSi", riderRunClip = "Run_LaDiYaSi", yawOffset = 0.0f, posedSpan = new Vector3(4.156f, 2.792f, 4.745f), posedMinY = 0.902f, description = "It can sense the feelings of others with great acuity. Upon detecting hostility, it raises all its feathers and threatens foes with shrill cries.", sourceDesc = "Obtained by Item Exchange", unlocked = true },
            new MountEntry { mountId = 70065, name = "Cobalion", modelId = "HT_ZQ_GouPaLuWeng", iconKey = "mount_avatar_HT_ZQ_GouPaLuWeng", category = "Legendary Mounts", quality = 4, speedPct = 80, idleClip = "Idle_ZuoQiShanYang", runClip = "Run_ZuoQiShanYang", riderIdleClip = "Idle_ZuoQiShanYang", riderRunClip = "Run_ZuoQiShanYang", yawOffset = 0.0f, posedSpan = new Vector3(1.245f, 3.25f, 2.98f), posedMinY = -0.007f, description = "Born with natural leadership. Even ferocious Pokémon grow docile in the presence of Cobalion.", sourceDesc = "Obtained by Item Exchange", unlocked = true },
            new MountEntry { mountId = 70067, name = "Virizion", modelId = "HT_ZQ_BiLiJiWen", iconKey = "mount_avatar_HT_ZQ_BiLiJiWen", category = "Legendary Mounts", quality = 4, speedPct = 80, idleClip = "Idle_ZuoQiShanYang", runClip = "Run_ZuoQiShanYang", riderIdleClip = "Idle_ZuoQiShanYang", riderRunClip = "Run_ZuoQiShanYang", yawOffset = 0.0f, posedSpan = new Vector3(1.887f, 2.669f, 2.035f), posedMinY = -0.0f, description = "It toys with opponents like a whirlwind with its nimble agility, slashing foes mercilessly with its sharp horns.", sourceDesc = "Obtained by Item Exchange", unlocked = true },
            new MountEntry { mountId = 70066, name = "Terrakion", modelId = "HT_ZQ_DaiLaJiWeng", iconKey = "mount_avatar_HT_ZQ_DaiLaJiWeng", category = "Legendary Mounts", quality = 4, speedPct = 80, idleClip = "Idle_JDPiKaQiu", runClip = "Run_JDPiKaQiu", riderIdleClip = "Idle_JDPiKaQiu", riderRunClip = "Run_JDPiKaQiu", yawOffset = 180.0f, posedSpan = new Vector3(2.203f, 2.036f, 3.087f), posedMinY = -0.0f, description = "It possesses extraordinary strength. It beats down foes that bully weaker Pokémon until they cannot stand.", sourceDesc = "Obtained by Item Exchange", unlocked = true },
            new MountEntry { mountId = 71015, name = "Mega Tyranitar", modelId = "HT_ZQ_MegaBanJiLa", iconKey = "mount_avatar_HT_ZQ_MegaBanJiLa", category = "Land Mounts", quality = 5, speedPct = 90, idleClip = "Idle_MegaBanJiLa", runClip = "Run_MegaBanJiLa", riderIdleClip = "Idle_MegaBanJiLa", riderRunClip = "Run_MegaBanJiLa", yawOffset = 0.0f, posedSpan = new Vector3(3.582f, 3.914f, 4.011f), posedMinY = -0.022f, description = "Tyranitar awakened by the Evolve Stone, radiating overwhelming dark rock fury.", sourceDesc = "Tyranitar Mega Evolve Stone", unlocked = true },
            new MountEntry { mountId = 7004, name = "Tyranitar", modelId = "HT_ZQ_BanJiLa", iconKey = "mount_avatar_HT_ZQ_BanJiLa", category = "Land Mounts", quality = 3, speedPct = 60, idleClip = "Idle_BanJiLa", runClip = "Run_BanJiLa", riderIdleClip = "Idle_BanJiLa", riderRunClip = "Run_BanJiLa", yawOffset = 0.0f, posedSpan = new Vector3(2.439f, 3.171f, 3.603f), posedMinY = 0.006f, description = "It wields power enough to reshape the surrounding terrain with ease. It cares nothing for its surroundings and has an arrogant disposition.", sourceDesc = "Obtained via Purchase", unlocked = true },
            new MountEntry { mountId = 7002, name = "Rhyhorn", modelId = "HT_ZQ_TieJiaXiNiu", iconKey = "mount_avatar_HT_ZQ_TieJiaXiNiu", category = "Land Mounts", quality = 2, speedPct = 30, idleClip = "Idle_TieJiaXiNiu", runClip = "Run_TieJiaXiNiu", riderIdleClip = "Idle_TieJiaXiNiu", riderRunClip = "Run_TieJiaXiNiu", yawOffset = 0.0f, posedSpan = new Vector3(2.175f, 2.148f, 3.366f), posedMinY = -0.008f, description = "It smashes through anything in its path, paying no mind to whatever stands in its way.", sourceDesc = "Obtained via Purchase", unlocked = true },
            new MountEntry { mountId = 7001, name = "Gogoat", modelId = "HT_ZQ_ZuoQiShanYang", iconKey = "mount_avatar_HT_ZQ_ZuoQiShanYang", category = "Land Mounts", quality = 2, speedPct = 30, idleClip = "Idle_ZuoQiShanYang", runClip = "Run_ZuoQiShanYang", riderIdleClip = "Idle_ZuoQiShanYang", riderRunClip = "Run_ZuoQiShanYang", yawOffset = 0.0f, posedSpan = new Vector3(1.012f, 2.239f, 2.468f), posedMinY = -0.017f, description = "It can read its Trainer’s mood from subtle differences in how they grip its horns, running as one heart‑to‑heart.", sourceDesc = "Obtained from Main Story Quest", unlocked = true },
            new MountEntry { mountId = 7003, name = "Scizor", modelId = "HT_ZQ_JuQianTangLang", iconKey = "mount_avatar_HT_ZQ_JuQianTangLang", category = "Land Mounts", quality = 2, speedPct = 50, idleClip = "Idle_JuQianTangLang", runClip = "Run_JuQianTangLang", riderIdleClip = "Idle_JuQianTangLang", riderRunClip = "Run_JuQianTangLang", yawOffset = 0.0f, posedSpan = new Vector3(2.526f, 3.291f, 3.038f), posedMinY = 0.531f, description = "An evolved form of Scyther, it boasts extremely swift movements.", sourceDesc = "Obtained via Purchase", unlocked = true },
            new MountEntry { mountId = 70011, name = "Wailord", modelId = "HT_ZQ_HouJingWang", iconKey = "mount_avatar_HT_ZQ_HouJingWang", category = "Flying Mounts", quality = 3, speedPct = 50, idleClip = "Idle_HouJingWang", runClip = "Run_HouJingWang", riderIdleClip = "Idle_HouJingWang", riderRunClip = "Run_HouJingWang", yawOffset = 0.0f, posedSpan = new Vector3(1.912f, 1.431f, 3.129f), posedMinY = 0.477f, description = "It is the largest Pokémon yet discovered. The sight of it leaping across the sea in pursuit of prey is tremendously imposing.", sourceDesc = "Obtained by Item Exchange", unlocked = true },
            new MountEntry { mountId = 70021, name = "Pikachu-Dynamax", modelId = "HT_ZQ_JDPiKaQiu", iconKey = "mount_avatar_HT_ZQ_JDPiKaQiu", category = "Land Mounts", quality = 4, speedPct = 80, idleClip = "Idle_JDPiKaQiu", runClip = "Run_JDPiKaQiu", riderIdleClip = "Idle_JDPiKaQiu", riderRunClip = "Run_JDPiKaQiu", yawOffset = 0.0f, posedSpan = new Vector3(3.499f, 5.685f, 10.311f), posedMinY = -0.046f, description = "Only certain individuals can Gigantamax. Upon Gigantamaxing, Pokémon not only grow larger but also take on highly distinctive forms‑‑this Pikachu is one such example.", sourceDesc = "Obtained by Item Exchange", unlocked = true },
            new MountEntry { mountId = 71022, name = "Ghost King", modelId = "HT_ZQ_Guiwang", iconKey = "mount_avatar_HT_ZQ_Guiwang", category = "Flying Mounts", quality = 5, speedPct = 90, idleClip = "Idle_Bike", runClip = "Run_Bike", riderIdleClip = "Idle_Bike", riderRunClip = "Run_Bike", yawOffset = 0.0f, posedSpan = new Vector3(1.111f, 1.524f, 2.13f), posedMinY = -0.018f, description = "A phantom sovereign drifting out of deep shadow, carrying its rider across the night sky.", sourceDesc = "Limited Event Mount", unlocked = true },
            new MountEntry { mountId = 7007, name = "Basculegion (♀)", modelId = "HT_ZQ_YouWeiXuanYuCi", iconKey = "mount_avatar_HT_ZQ_YouWeiXuanYuCi", category = "Land Mounts", quality = 4, speedPct = 80, idleClip = "Idle_YouWeiXuanYuCi", runClip = "Run_YouWeiXuanYuCi", riderIdleClip = "Idle_LuNaiYaLa", riderRunClip = "Run_LuNaiYaLa", yawOffset = 0.0f, posedSpan = new Vector3(3.046f, 2.919f, 6.614f), posedMinY = 0.077f, description = "The souls of companions wrapped around its body become its propulsion, letting it swim through raging currents with effortless ease.", sourceDesc = "Obtained via Purchase", unlocked = true },
            new MountEntry { mountId = 70071, name = "Shiny Basculegion ♀", modelId = "HT_ZQ_ShanGuangYouWeiXuanYuCi", iconKey = "mount_avatar_HT_ZQ_ShanGuangYouWeiXuanYuCi", category = "Land Mounts", quality = 5, speedPct = 90, idleClip = "Idle_LuNaiYaLa", runClip = "Run_LuNaiYaLa", riderIdleClip = "Idle_LuNaiYaLa", riderRunClip = "Run_LuNaiYaLa", yawOffset = 0.0f, posedSpan = new Vector3(3.046f, 2.919f, 6.614f), posedMinY = 0.077f, description = "It can conjure terrifying illusions. The deeper the sorrow of its companions’ souls, the whiter its body grows.", sourceDesc = "Obtained by Item Exchange", unlocked = true },
            new MountEntry { mountId = 7008, name = "Basculegion (♂)", modelId = "HT_ZQ_YouWeiXuanYuXiong", iconKey = "mount_avatar_HT_ZQ_YouWeiXuanYuXiong", category = "Land Mounts", quality = 4, speedPct = 80, idleClip = "Idle_YouWeiXuanYuXiong", runClip = "Run_YouWeiXuanYuXiong", riderIdleClip = "Idle_LuNaiYaLa", riderRunClip = "Run_LuNaiYaLa", yawOffset = 0.0f, posedSpan = new Vector3(3.044f, 2.93f, 6.619f), posedMinY = 0.071f, description = "The souls of companions that perished on the arduous journey back to their birth‑river cling constantly to its body.", sourceDesc = "Obtained via Purchase", unlocked = true },
            new MountEntry { mountId = 70081, name = "Shiny Basculegion ♂", modelId = "HT_ZQ_ShanGuangYouWeiXuanYuXiong", iconKey = "mount_avatar_HT_ZQ_ShanGuangYouWeiXuanYuXiong", category = "Land Mounts", quality = 5, speedPct = 90, idleClip = "Idle_LuNaiYaLa", runClip = "Run_LuNaiYaLa", riderIdleClip = "Idle_LuNaiYaLa", riderRunClip = "Run_LuNaiYaLa", yawOffset = 0.0f, posedSpan = new Vector3(3.044f, 2.93f, 6.619f), posedMinY = 0.071f, description = "It possesses astounding leaping power. The rage of its departed companions has dyed its body crimson.", sourceDesc = "Obtained by Item Exchange", unlocked = true },
            new MountEntry { mountId = 71027, name = "Fighter Jet K", modelId = "HT_ZQ_FeiJi_K", iconKey = "mount_avatar_HT_ZQ_FeiJi_K", category = "Vehicle & Mecha", quality = 5, speedPct = 100, idleClip = "Idle_FeiJi", runClip = "Run_FeiJi", riderIdleClip = "Idle_Motor", riderRunClip = "Run_Motor", yawOffset = 0.0f, posedSpan = new Vector3(3.7f, 1.233f, 2.654f), posedMinY = 0.248f, description = "High-altitude supersonic fighter craft equipped with twin thrusters and armored cockpit.", sourceDesc = "Special Tech Mount", unlocked = true },
            new MountEntry { mountId = 71028, name = "Sightseeing Balloon", modelId = "HT_ZQ_GuanGuangQiu", iconKey = "mount_avatar_HT_ZQ_GuanGuangQiu", category = "Flying Mounts", quality = 4, speedPct = 70, idleClip = "Idle_Motor", runClip = "Run_Motor", riderIdleClip = "Idle_Ball", riderRunClip = "Run_Ball", yawOffset = 0.0f, posedSpan = new Vector3(2.562f, 2.51f, 2.51f), posedMinY = 0.005f, description = "A cheerful Pokémon hot-air balloon drifting gently above cities and oceans.", sourceDesc = "Festival Event Mount", unlocked = true },
            new MountEntry { mountId = 71029, name = "Battle Mech K", modelId = "HT_ZQ_JiQiRen_K", iconKey = "mount_avatar_HT_ZQ_JiQiRen_K", category = "Vehicle & Mecha", quality = 5, speedPct = 90, idleClip = "Idle_JiQiRen", runClip = "Run_JiQiRen", riderIdleClip = "Idle_ZuoQiShanYang", riderRunClip = "Run_ZuoQiShanYang", yawOffset = 0.0f, posedSpan = new Vector3(2.409f, 1.947f, 1.361f), posedMinY = 0.545f, description = "Heavy bipedal combat mecha fitted with an energy core saddle on its back.", sourceDesc = "Special Tech Mount", unlocked = true },
            new MountEntry { mountId = 7009, name = "Cyclizar", modelId = "HT_ZQ_MoTuoXi", iconKey = "mount_avatar_HT_ZQ_MoTuoXi", category = "Vehicle & Mecha", quality = 4, speedPct = 90, idleClip = "Idle_MoTuoXi", runClip = "Run_MoTuoXi", riderIdleClip = "Idle_Motor", riderRunClip = "Run_Motor", yawOffset = 0.0f, posedSpan = new Vector3(2.725f, 2.295f, 3.952f), posedMinY = -0.025f, description = "A mythical Pokémon. It expanded the oceans through heavy rains and massive tsunamis. It clashed fiercely with Groudon.", sourceDesc = "Obtained via Purchase", unlocked = true },
            new MountEntry { mountId = 71031, name = "Cyber Moto K-02", modelId = "HT_ZQ_MoTuoChe02_K", iconKey = "mount_avatar_HT_ZQ_MoTuoChe02_K", category = "Vehicle & Mecha", quality = 5, speedPct = 100, idleClip = "Idle_MoTuoChe02", runClip = "Run_MoTuoChe02", riderIdleClip = "Idle_Motor", riderRunClip = "Run_Motor", yawOffset = 0.0f, posedSpan = new Vector3(1.573f, 0.832f, 2.212f), posedMinY = 0.143f, description = "Futuristic cybernetic racing motorcycle built for extreme urban velocity.", sourceDesc = "Special Tech Mount", unlocked = true },
            new MountEntry { mountId = 71032, name = "Red Racing Moto", modelId = "HT_ZQ_Motuohong", iconKey = "mount_avatar_HT_ZQ_Motuohong", category = "Vehicle & Mecha", quality = 4, speedPct = 90, idleClip = "Idle_Motor", runClip = "Run_Motor", riderIdleClip = "Idle_Motor", riderRunClip = "Run_Motor", yawOffset = 0.0f, posedSpan = new Vector3(0.981f, 1.126f, 1.795f), posedMinY = -0.016f, description = "Sleek crimson sports motorcycle tuned for rapid overland travel.", sourceDesc = "Special Vehicle Mount", unlocked = true },
        };

        public void Initialize(
            MainGameHUDController hud,
            Profile3DStageController stage3D,
            Func<string, Sprite> spriteGetter,
            Font uiFont)
        {
            _hud = hud;
            _stage3D = stage3D;
            _getSprite = spriteGetter;
            _font = uiFont;

            if (PokeMaster.Player.PlayerMapController.HasPersistedMount)
            {
                string savedMountId = PokeMaster.Player.PlayerMapController.CurrentPersistedMount.mountModelId;
                _equippedMountIdx = -1;
                for (int i = 0; i < _mounts.Length; i++)
                {
                    if (string.Equals(_mounts[i].modelId, savedMountId, StringComparison.OrdinalIgnoreCase))
                    {
                        _equippedMountIdx = i;
                        break;
                    }
                }
            }
            else
            {
                _equippedMountIdx = -1;
            }

            GenerateSciFiHexUiSprites();
            BuildUI();
            gameObject.SetActive(false);
        }

        public void OpenProfile(ProfileTab initialTab = ProfileTab.Overview, bool showOverviewPanel = false)
        {
            gameObject.SetActive(true);
            if (_stage3D != null)
                _stage3D.SetStageActive(true);

            _overviewPanelVisible = showOverviewPanel;
            SwitchTab(initialTab, false);
        }

        public void OpenMountShowcase()
        {
            if (_equippedMountIdx >= 0)
                _selectedMountIdx = Mathf.Clamp(_equippedMountIdx, 0, _mounts.Length - 1);
            else
                _selectedMountIdx = Mathf.Clamp(_selectedMountIdx, 0, _mounts.Length - 1);
            OpenProfile(ProfileTab.Mount, false);
        }

        public void CloseProfile()
        {
            if (_stage3D != null)
                _stage3D.SetStageActive(false);
            gameObject.SetActive(false);
        }

        private void Update()
        {
            if (_stageRawImage != null && _stage3D != null && _stage3D.CameraController != null)
            {
                var rt = _stage3D.CameraController.StageRenderTexture;
                if (_stageRawImage.texture != rt)
                    _stageRawImage.texture = rt;
            }
            if (_profileToastText != null && _profileToastText.gameObject.activeSelf && Time.unscaledTime > _toastTimer)
            {
                _profileToastText.transform.parent.gameObject.SetActive(false);
            }
        }

        private void ShowProfileToast(string msg)
        {
            if (_profileToastText == null) return;
            _profileToastText.text = msg;
            _profileToastText.transform.parent.gameObject.SetActive(true);
            _profileToastText.gameObject.SetActive(true);
            _toastTimer = Time.unscaledTime + 2.8f;
        }

        // =========================================================================
        // PROCEDURAL SCI-FI HEX PANEL & BUTTON SPRITES (ZERO SCREENSHOT CROPS!)
        // =========================================================================
        private void GenerateSciFiHexUiSprites()
        {
            _spHexPanelBg = CreateHexPanelSprite(256, 384, new Color(0.03f, 0.12f, 0.21f, 0.94f), new Color(0.24f, 0.86f, 0.98f, 0.98f));
            _spHexHeaderNotch = CreateHeaderNotchSprite(256, 56);
            // Load 100% authentic Pokedaichien glossy metallic hex-grid tab button & cyan-glass X close button!
            Sprite authTab = Resources.Load<Sprite>("GameData/ProfileStage/profile_tab_bg");
            if (authTab == null)
            {
                var tex = Resources.Load<Texture2D>("GameData/ProfileStage/profile_tab_bg");
                if (tex != null) authTab = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            }
            Sprite authClose = Resources.Load<Sprite>("Pokedex/UI/pdx_btn_close");
            if (authClose == null)
            {
                var tex = Resources.Load<Texture2D>("Pokedex/UI/pdx_btn_close");
                if (tex != null) authClose = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            }
            _spTabHexBlue = authTab ?? CreateHexButtonSprite(96, 112, new Color(0.08f, 0.34f, 0.54f, 0.96f), new Color(0.32f, 0.88f, 1f, 1f));
            _spTabHexGold = authTab ?? CreateHexButtonSprite(96, 112, new Color(0.88f, 0.56f, 0.08f, 0.98f), new Color(1f, 0.92f, 0.38f, 1f));
            _spCyanCloseBtn = authClose ?? CreateCloseXButtonSprite(84, 84);
            _spYellowBtn = CreateBeveledButtonSprite(180, 72, new Color(0.95f, 0.72f, 0.22f, 1f), new Color(0.75f, 0.82f, 0.88f, 1f));
            _spCyanBtn = CreateBeveledButtonSprite(180, 72, new Color(0.12f, 0.48f, 0.68f, 0.96f), new Color(0.35f, 0.92f, 1f, 1f));
            _spBlueSquareCard = CreateBeveledButtonSprite(200, 220, new Color(0.04f, 0.28f, 0.46f, 0.96f), new Color(0.28f, 0.82f, 0.98f, 0.95f));
        }

        private static Sprite CreateHexPanelSprite(int w, int h, Color fillCol, Color borderCol)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color[w * h];
            const int cut = 18;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int dx = Mathf.Min(x, w - 1 - x);
                    int dy = Mathf.Min(y, h - 1 - y);
                    if (dx + dy < cut)
                    {
                        px[y * w + x] = Color.clear;
                        continue;
                    }

                    bool isBorder = (dx < 3 || dy < 3 || (dx + dy) < cut + 3);
                    if (isBorder)
                    {
                        px[y * w + x] = borderCol;
                        continue;
                    }

                    // Subtle hexagonal grid watermark near top & bottom of panel
                    float edgeV = Mathf.Max(0f, 1f - Mathf.Min(y, h - 1 - y) / 75f);
                    int gx = (x / 16 + (y / 14) % 2);
                    bool hexDot = ((x % 16 == 0 || y % 14 == 0) && edgeV > 0.05f);
                    Color c = fillCol;
                    if (hexDot)
                        c = Color.Lerp(c, new Color(0.20f, 0.72f, 0.92f, fillCol.a), edgeV * 0.28f);

                    px[y * w + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(22, 22, 22, 22));
        }

        private static Sprite CreateHeaderNotchSprite(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (float)y / (h - 1);
                for (int x = 0; x < w; x++)
                {
                    float u = Mathf.Abs((x - w * 0.5f) / (w * 0.5f));
                    // Trapezoid notch in the center
                    bool inNotch = (u < 0.42f + v * 0.12f);
                    if (!inNotch && y < h - 8)
                    {
                        px[y * w + x] = Color.clear;
                        continue;
                    }
                    bool isRim = (y <= 3) || (Mathf.Abs(u - (0.42f + v * 0.12f)) < 0.025f);
                    px[y * w + x] = isRim
                        ? new Color(0.38f, 0.95f, 1f, 0.98f)
                        : new Color(0.08f, 0.34f, 0.52f, 0.92f);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
        }

        private static Sprite CreateHexButtonSprite(int w, int h, Color centerCol, Color borderCol)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color[w * h];
            const int cut = 16;
            for (int y = 0; y < h; y++)
            {
                float v = (float)y / (h - 1);
                for (int x = 0; x < w; x++)
                {
                    int dx = Mathf.Min(x, w - 1 - x);
                    int dy = Mathf.Min(y, h - 1 - y);
                    if (dx + dy < cut)
                    {
                        px[y * w + x] = Color.clear;
                        continue;
                    }
                    bool border = (dx < 4 || dy < 4 || (dx + dy) < cut + 4);
                    if (border)
                    {
                        px[y * w + x] = borderCol;
                    }
                    else
                    {
                        float grad = 0.78f + 0.42f * Mathf.Sin(v * Mathf.PI);
                        px[y * w + x] = new Color(
                            Mathf.Clamp01(centerCol.r * grad),
                            Mathf.Clamp01(centerCol.g * grad),
                            Mathf.Clamp01(centerCol.b * grad),
                            centerCol.a);
                    }
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
        }

        private static Sprite CreateCloseXButtonSprite(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color[w * h];
            const int cut = 14;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int dx = Mathf.Min(x, w - 1 - x);
                    int dy = Mathf.Min(y, h - 1 - y);
                    if (dx + dy < cut)
                    {
                        px[y * w + x] = Color.clear;
                        continue;
                    }
                    bool outer = (dx < 5 || dy < 5 || (dx + dy) < cut + 5);
                    float nx = (x - w * 0.5f) / (w * 0.5f);
                    float ny = (y - h * 0.5f) / (h * 0.5f);
                    bool inX = (Mathf.Abs(nx) < 0.42f && Mathf.Abs(ny) < 0.42f) &&
                               (Mathf.Abs(nx - ny) < 0.16f || Mathf.Abs(nx + ny) < 0.16f);

                    if (inX)
                        px[y * w + x] = Color.white;
                    else if (outer)
                        px[y * w + x] = new Color(0.75f, 0.86f, 0.94f, 1f);
                    else
                        px[y * w + x] = new Color(0.18f, 0.78f, 0.86f, 0.98f);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
        }

        private static Sprite CreateBeveledButtonSprite(int w, int h, Color fillCol, Color borderCol)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color[w * h];
            const int cut = 10;
            for (int y = 0; y < h; y++)
            {
                float v = (float)y / (h - 1);
                for (int x = 0; x < w; x++)
                {
                    int dx = Mathf.Min(x, w - 1 - x);
                    int dy = Mathf.Min(y, h - 1 - y);
                    if (dx + dy < cut)
                    {
                        px[y * w + x] = Color.clear;
                        continue;
                    }
                    bool border = (dx < 4 || dy < 4 || (dx + dy) < cut + 4);
                    if (border)
                        px[y * w + x] = borderCol;
                    else
                    {
                        float grad = 0.85f + 0.25f * v;
                        px[y * w + x] = new Color(
                            Mathf.Clamp01(fillCol.r * grad),
                            Mathf.Clamp01(fillCol.g * grad),
                            Mathf.Clamp01(fillCol.b * grad),
                            fillCol.a);
                    }
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(14, 14, 14, 14));
        }

        // =========================================================================
        // BUILD FULL-SCREEN PROFILE UI
        // =========================================================================
        private void BuildUI()
        {
            var rootRt = GetComponent<RectTransform>();
            if (rootRt == null) rootRt = gameObject.AddComponent<RectTransform>();
            Stretch(rootRt, 0f, 0f, 0f, 0f);

            // 1. FULL-SCREEN LIVE 3D RENDERTEXTURE VIEWPORT (with drag-to-rotate 3D model & click-to-toggle Overview)
            var stageGo = new GameObject("Live3DStageViewport");
            stageGo.transform.SetParent(transform, false);
            var stageRt = stageGo.AddComponent<RectTransform>();
            Stretch(stageRt, 0f, 0f, 0f, 0f);
            _stageRawImage = stageGo.AddComponent<RawImage>();
            if (_stage3D != null && _stage3D.CameraController != null)
                _stageRawImage.texture = _stage3D.CameraController.StageRenderTexture;

            var trigger = stageGo.AddComponent<EventTrigger>();
            var dragEntry = new EventTrigger.Entry { eventID = EventTriggerType.Drag };
            dragEntry.callback.AddListener((data) =>
            {
                if (data is PointerEventData ped && _stage3D != null && _stage3D.CameraController != null)
                {
                    _stage3D.CameraController.RotateTurntable(ped.delta.x * 0.45f);
                }
            });
            trigger.triggers.Add(dragEntry);

            var clickEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
            clickEntry.callback.AddListener((data) =>
            {
                if (data is PointerEventData ped && !ped.dragging && _currentTab == ProfileTab.Overview)
                {
                    _overviewPanelVisible = !_overviewPanelVisible;
                    RefreshActivePanels();
                }
            });
            trigger.triggers.Add(clickEntry);

            // 2. TOP CENTER AUTHENTIC OVERHEAD TITLE BANNER + CIRCULAR SILVER AVATAR (TouXiangKuang_0) + NAME PILL (matching Reference Screenshot 2!)
            _topBarRoot = CreateRect("TopPlayerNameBar", transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-12f, -8f), new Vector2(540f, 174f));

            // Equipped Authentic Graphic Title Banner floating above/behind the nameplate (matching original screenshot)
            var titleBannerGo = new GameObject("OverheadTitleBanner");
            titleBannerGo.transform.SetParent(_topBarRoot, false);
            var tbRt = titleBannerGo.AddComponent<RectTransform>();
            tbRt.anchorMin = new Vector2(0.5f, 1f);
            tbRt.anchorMax = new Vector2(0.5f, 1f);
            tbRt.pivot = new Vector2(0.5f, 1f);
            tbRt.anchoredPosition = new Vector2(18f, 0f);
            tbRt.sizeDelta = new Vector2(410f, 108f);
            _imgOverheadTitleBanner = titleBannerGo.AddComponent<Image>();
            _imgOverheadTitleBanner.preserveAspect = true;
            _imgOverheadTitleBanner.raycastTarget = false;

            Sprite authNamePlate = Resources.Load<Sprite>("Pokedex/UI/pdx_name_plate");
            var namePillGo = CreateSlicedPanel("NamePill", _topBarRoot, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(96f, 28f), new Vector2(296f, 54f), authNamePlate ?? _spHexPanelBg, new Color(0.92f, 0.98f, 1f, 0.96f));
            namePillGo.GetComponent<RectTransform>().pivot = new Vector2(0f, 0f);
            namePillGo.AddComponent<Button>().onClick.AddListener(() =>
            {
                if (_renamePopup != null)
                {
                    _renamePopup.SetActive(true);
                    if (_renameInput != null) _renameInput.text = _trainerName;
                }
            });

            _txtTrainerName = CreateText("TxtTrainerName", namePillGo.transform, _trainerName, 27, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            Stretch(_txtTrainerName.rectTransform, 32f, 2f, -12f, -2f);
            var nameOl = _txtTrainerName.gameObject.AddComponent<Outline>();
            nameOl.effectColor = new Color(0f, 0.14f, 0.24f, 0.95f);
            nameOl.effectDistance = new Vector2(1.5f, -1.5f);

            // Clean circular silver Avatar Frame (TouXiangKuang_0 + inner circular Mask kuang_touxiang)
            var avCircleGo = new GameObject("ProfileTopAvatar");
            avCircleGo.transform.SetParent(_topBarRoot, false);
            var avCircleRt = avCircleGo.AddComponent<RectTransform>();
            avCircleRt.anchorMin = new Vector2(0f, 0f);
            avCircleRt.anchorMax = new Vector2(0f, 0f);
            avCircleRt.pivot = new Vector2(0f, 0f);
            avCircleRt.anchoredPosition = new Vector2(8f, 2f);
            avCircleRt.sizeDelta = new Vector2(114f, 114f);

            var avMaskInner = new GameObject("AvatarMask", typeof(RectTransform), typeof(Image), typeof(Mask));
            avMaskInner.transform.SetParent(avCircleGo.transform, false);
            Stretch(avMaskInner.GetComponent<RectTransform>(), 7f, 7f, -7f, -7f);
            var avMaskImg = avMaskInner.GetComponent<Image>();
            avMaskImg.sprite = _getSprite("kuang_touxiang");
            avMaskImg.raycastTarget = false;
            avMaskInner.GetComponent<Mask>().showMaskGraphic = false;

            var avPortGo = new GameObject("Portrait");
            avPortGo.transform.SetParent(avMaskInner.transform, false);
            Stretch(avPortGo.AddComponent<RectTransform>(), 0f, 0f, 0f, 0f);
            var avPortImg = avPortGo.AddComponent<Image>();
            avPortImg.sprite = _getSprite("avatar_player_ash") ?? _getSprite("icon_zhujue");
            avPortImg.preserveAspect = false;

            var avRingGo = new GameObject("SilverRing");
            avRingGo.transform.SetParent(avCircleGo.transform, false);
            Stretch(avRingGo.AddComponent<RectTransform>(), 0f, 0f, 0f, 0f);
            var avRingImg = avRingGo.AddComponent<Image>();
            var customAvFrameSp = Resources.Load<Sprite>("GameData/ProfileStage/avatar_frame_default");
            if (customAvFrameSp == null)
            {
                var tex = Resources.Load<Texture2D>("GameData/ProfileStage/avatar_frame_default");
                if (tex != null) customAvFrameSp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            }
            avRingImg.sprite = customAvFrameSp ?? _getSprite("kuang_zuoqi") ?? _getSprite("kuang_touxiang_mask");
            avRingImg.preserveAspect = true;
            avRingImg.raycastTarget = false;

            // Blue circular Info/Edit Button right next to NamePill (aligned with larger NamePill)
            var infoBtnGo = CreatePanel("BtnOverviewInfo", _topBarRoot, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(400f, 30f), new Vector2(52f, 52f), new Color(0.10f, 0.62f, 0.86f, 0.96f));
            infoBtnGo.GetComponent<RectTransform>().pivot = new Vector2(0f, 0f);
            infoBtnGo.GetComponent<Image>().sprite = _getSprite("kuang_touxiang");
            var infoTxt = CreateText("InfoIcon", infoBtnGo.transform, "i", 26, FontStyle.BoldAndItalic, TextAnchor.MiddleCenter, new Color(0.88f, 0.98f, 1f));
            Stretch(infoTxt.rectTransform, 0f, 0f, 0f, 0f);
            infoBtnGo.AddComponent<Button>().onClick.AddListener(() =>
            {
                if (_currentTab == ProfileTab.Overview)
                {
                    _overviewPanelVisible = !_overviewPanelVisible;
                    RefreshActivePanels();
                }
                else
                {
                    SwitchTab(ProfileTab.Overview, true);
                }
            });

            // 3. TOP-RIGHT AUTHENTIC GLOSSY CYAN-GLASS CLOSE "X" BUTTON (pdx_btn_close)
            var closeGo = new GameObject("BtnProfileCloseX");
            closeGo.transform.SetParent(transform, false);
            var closeRt = closeGo.AddComponent<RectTransform>();
            closeRt.anchorMin = new Vector2(1f, 1f);
            closeRt.anchorMax = new Vector2(1f, 1f);
            closeRt.pivot = new Vector2(1f, 1f);
            closeRt.anchoredPosition = new Vector2(-10f, -10f);
            closeRt.sizeDelta = new Vector2(86f, 86f);
            var closeImg = closeGo.AddComponent<Image>();
            closeImg.sprite = _spCyanCloseBtn;
            closeImg.preserveAspect = true;
            var closeBtn = closeGo.AddComponent<Button>();
            closeBtn.onClick.AddListener(() =>
            {
                if (_currentTab == ProfileTab.Costume || _currentTab == ProfileTab.Doll)
                    SwitchTab(ProfileTab.Overview, false);
                else
                    CloseProfile();
            });

            var diaPillGo = CreateSlicedPanel("TopRightDiamondPill", transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-92f, -18f), new Vector2(180f, 50f), _spHexPanelBg, Color.white);
            _topRightDiamondPill = diaPillGo.GetComponent<RectTransform>();
            _topRightDiamondPill.pivot = new Vector2(1f, 1f);

            var diaIconGo = new GameObject("DiaIcon");
            diaIconGo.transform.SetParent(_topRightDiamondPill, false);
            var diRt = diaIconGo.AddComponent<RectTransform>();
            diRt.anchorMin = new Vector2(0f, 0.5f);
            diRt.anchorMax = new Vector2(0f, 0.5f);
            diRt.pivot = new Vector2(0f, 0.5f);
            diRt.anchoredPosition = new Vector2(8f, 0f);
            diRt.sizeDelta = new Vector2(38f, 38f);
            var diImg = diaIconGo.AddComponent<Image>();
            diImg.sprite = _getSprite("icon_zuanshi");
            diImg.preserveAspect = true;

            var diaPlusGo = new GameObject("Plus");
            diaPlusGo.transform.SetParent(_topRightDiamondPill, false);
            var dpRt = diaPlusGo.AddComponent<RectTransform>();
            dpRt.anchorMin = new Vector2(0f, 0.5f);
            dpRt.anchorMax = new Vector2(0f, 0.5f);
            dpRt.pivot = new Vector2(0f, 0.5f);
            dpRt.anchoredPosition = new Vector2(34f, -8f);
            dpRt.sizeDelta = new Vector2(18f, 18f);
            diaPlusGo.AddComponent<Image>().sprite = _getSprite("plus");

            _txtTopRightDiamond = CreateText("TxtDia", _topRightDiamondPill, "5416", 22, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            Stretch(_txtTopRightDiamond.rectTransform, 50f, 2f, -8f, -2f);

            // Right-side "Attribute" Golden Button (shown in Costume & Doll tabs)
            var attrGo = new GameObject("BtnAttributeEye");
            attrGo.transform.SetParent(transform, false);
            var attrRt = attrGo.AddComponent<RectTransform>();
            attrRt.anchorMin = new Vector2(1f, 1f);
            attrRt.anchorMax = new Vector2(1f, 1f);
            attrRt.pivot = new Vector2(1f, 1f);
            attrRt.anchoredPosition = new Vector2(-14f, -140f);
            attrRt.sizeDelta = new Vector2(98f, 84f);
            var attrImg = attrGo.AddComponent<Image>();
            attrImg.sprite = _getSprite("icon_tianfu") ?? _getSprite("icon_huizhang");
            attrImg.preserveAspect = true;
            var attrLbl = CreateText("LblAttr", attrGo.transform, "Attribute", 18, FontStyle.Bold, TextAnchor.LowerCenter, new Color(1f, 0.84f, 0.28f));
            Stretch(attrLbl.rectTransform, -8f, -10f, 8f, 0f);
            _btnAttributeRight = attrGo.AddComponent<Button>();
            _btnAttributeRight.onClick.AddListener(() =>
            {
                if (_currentTab == ProfileTab.Costume)
                {
                    var c = _costumes[_selectedCostumeIdx];
                    ShowProfileToast($"Total Costume Bonus: {c.statSummary}");
                }
                else if (_currentTab == ProfileTab.Mount)
                {
                    var m = _mounts[Mathf.Clamp(_selectedMountIdx, 0, _mounts.Length - 1)];
                    ShowProfileToast($"Mount Bonus: Movement Speed +{m.speedPct}% • All Pokémon HP +1,200, SPD +{m.speedPct * 2}");
                }
                else
                {
                    var d = _dolls[_selectedDollIdx];
                    ShowProfileToast($"Total Doll Bonus: All Pokémon increase {d.bonusLine}");
                }
            });

            // 4. RIGHT VERTICAL 7-TAB BAR (Over-view, Title, Costume, Doll, Tech, Sys-tem, Master) — authentic glossy chamfered blue buttons matching Reference Screenshot 2!
            _rightTabColumnRoot = CreateRect("RightVerticalTabBar", transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-4f, -112f), new Vector2(126f, 840f));

            string[] tabLabels = { "Over\n-view", "Title", "Costume", "Doll", "Tech", "Sys\n-tem", "Master" };
            int[] tabFontSizes = { 23, 26, 20, 26, 26, 23, 21 };

            for (int i = 0; i < 7; i++)
            {
                int idx = i;
                var tabGo = new GameObject($"ProfileTab_{i}");
                tabGo.transform.SetParent(_rightTabColumnRoot, false);
                var trt = tabGo.AddComponent<RectTransform>();
                trt.anchorMin = new Vector2(1f, 1f);
                trt.anchorMax = new Vector2(1f, 1f);
                trt.pivot = new Vector2(1f, 1f);
                trt.anchoredPosition = new Vector2(0f, -i * 116f);
                trt.sizeDelta = new Vector2(118f, 106f);

                var tImg = tabGo.AddComponent<Image>();
                tImg.sprite = _spTabHexBlue;
                tImg.preserveAspect = false;
                _tabButtonImages[i] = tImg;

                var tBtn = tabGo.AddComponent<Button>();
                tBtn.onClick.AddListener(() => OnTabClicked((ProfileTab)idx));

                var tLbl = CreateText("Label", tabGo.transform, tabLabels[i], tabFontSizes[i], FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
                Stretch(tLbl.rectTransform, 6f, 6f, -6f, -6f);
                var tOl = tLbl.gameObject.AddComponent<Outline>();
                tOl.effectColor = new Color(0f, 0.14f, 0.24f, 0.95f);
                tOl.effectDistance = new Vector2(1.5f, -1.5f);

                if (i == (int)ProfileTab.Costume)
                {
                    var dotGo = new GameObject("RedDot");
                    dotGo.transform.SetParent(tabGo.transform, false);
                    var drt = dotGo.AddComponent<RectTransform>();
                    drt.anchorMin = new Vector2(1f, 1f);
                    drt.anchorMax = new Vector2(1f, 1f);
                    drt.pivot = new Vector2(1f, 1f);
                    drt.anchoredPosition = new Vector2(2f, 2f);
                    drt.sizeDelta = new Vector2(26f, 26f);
                    var dImg = dotGo.AddComponent<Image>();
                    dImg.sprite = _getSprite("icon_redpoint");
                    dImg.raycastTarget = false;
                }
            }

            // Build all Tab Panels from scratch using real data & procedural hex frames
            BuildOverviewPanel();
            BuildTitlePanels();
            BuildCostumeOverlay();
            BuildDollOverlay();
            BuildMountOverlay();
            BuildTechPanel();
            BuildSystemModal();
            BuildMasterPanel();
            BuildRenamePopup();
            BuildToastBar();
        }

        private void OnTabClicked(ProfileTab tab)
        {
            if (tab == ProfileTab.Overview && _currentTab == ProfileTab.Overview)
            {
                _overviewPanelVisible = !_overviewPanelVisible;
                RefreshActivePanels();
                return;
            }
            if (tab == ProfileTab.Overview)
                _overviewPanelVisible = true;
            SwitchTab(tab, true);
        }

        private void SwitchTab(ProfileTab tab, bool fromTabClick)
        {
            _currentTab = tab;
            if (tab == ProfileTab.Overview && fromTabClick)
                _overviewPanelVisible = true;
            RefreshActivePanels();
        }

        private void RefreshActivePanels()
        {
            // 1. Update 3D Stage Model & 3D Camera Framing
            if (_stage3D != null && _stage3D.CharacterManager != null && _stage3D.CameraController != null)
            {
                if (_currentTab == ProfileTab.Costume)
                {
                    var c = _costumes[Mathf.Clamp(_selectedCostumeIdx, 0, _costumes.Length - 1)];
                    _stage3D.CharacterManager.ShowSingleModel(c.modelId, false);
                    _stage3D.CameraController.SetViewMode(Profile3DCameraController.CameraViewMode.CostumeCharacter);
                }
                else if (_currentTab == ProfileTab.Doll)
                {
                    var d = _dolls[Mathf.Clamp(_selectedDollIdx, 0, _dolls.Length - 1)];
                    _stage3D.CharacterManager.ShowSingleModel(d.modelId, true);
                    _stage3D.CameraController.SetViewMode(Profile3DCameraController.CameraViewMode.PokemonDoll);
                }
                else if (_currentTab == ProfileTab.Mount)
                {
                    var m = _mounts[Mathf.Clamp(_selectedMountIdx, 0, _mounts.Length - 1)];
                    _stage3D.CharacterManager.ShowMountShowcase(
                        m.modelId,
                        m.idleClip,
                        m.runClip,
                        m.riderIdleClip,
                        m.riderRunClip,
                        m.yawOffset,
                        m.posedSpan,
                        m.posedMinY,
                        _mountPlayRunAnim,
                        _mountShowRider);
                    _stage3D.CameraController.SetViewMode(Profile3DCameraController.CameraViewMode.MountShowcase);
                }
                else
                {
                    _stage3D.CharacterManager.ShowMountedTrainer();
                    _stage3D.CameraController.SetViewMode(Profile3DCameraController.CameraViewMode.MountAndTrainer);
                }
            }

            bool isShowcaseMode = (_currentTab == ProfileTab.Costume || _currentTab == ProfileTab.Doll || _currentTab == ProfileTab.Mount);

            if (_topBarRoot != null)
                _topBarRoot.gameObject.SetActive(!isShowcaseMode && _currentTab != ProfileTab.System);
            if (_topRightDiamondPill != null)
            {
                _topRightDiamondPill.gameObject.SetActive(isShowcaseMode);
                if (_txtTopRightDiamond != null && _hud != null)
                    _txtTopRightDiamond.text = _hud.GetDiamonds().ToString();
            }
            if (_btnAttributeRight != null)
                _btnAttributeRight.gameObject.SetActive(isShowcaseMode);
            if (_rightTabColumnRoot != null)
                _rightTabColumnRoot.gameObject.SetActive(!isShowcaseMode);

            for (int i = 0; i < 7; i++)
            {
                bool active = (i == (int)_currentTab);
                if (i == (int)ProfileTab.Overview && !_overviewPanelVisible)
                    active = false;
                if (_tabButtonImages[i] != null)
                {
                    _tabButtonImages[i].sprite = active ? _spTabHexGold : _spTabHexBlue;
                    _tabButtonImages[i].color = active ? new Color(1.05f, 1.08f, 1.12f, 1f) : new Color(0.76f, 0.86f, 0.96f, 0.92f);
                }
            }

            if (_overviewPanel != null)
                _overviewPanel.gameObject.SetActive(_currentTab == ProfileTab.Overview && _overviewPanelVisible);
            if (_titleLeftPanel != null)
                _titleLeftPanel.gameObject.SetActive(_currentTab == ProfileTab.Title);
            if (_titleRightPanel != null)
                _titleRightPanel.gameObject.SetActive(_currentTab == ProfileTab.Title);
            if (_costumeOverlay != null)
                _costumeOverlay.gameObject.SetActive(_currentTab == ProfileTab.Costume);
            if (_dollOverlay != null)
                _dollOverlay.gameObject.SetActive(_currentTab == ProfileTab.Doll);
            if (_mountOverlay != null)
                _mountOverlay.gameObject.SetActive(_currentTab == ProfileTab.Mount);
            if (_techRightPanel != null)
                _techRightPanel.gameObject.SetActive(_currentTab == ProfileTab.Tech);
            if (_systemCenterModal != null)
                _systemCenterModal.gameObject.SetActive(_currentTab == ProfileTab.System);
            if (_masterRightPanel != null)
                _masterRightPanel.gameObject.SetActive(_currentTab == ProfileTab.Master);

            RefreshOverviewValues();
            RefreshTitleValues();
            RefreshCostumeValues();
            RefreshDollValues();
            RefreshMountValues();
            RefreshTechValues();
        }

        // =========================================================================
        // TAB 1: OVERVIEW ("Overall Preview" Right Hex Panel)
        // =========================================================================
        private void BuildOverviewPanel()
        {
            _overviewPanel = CreateRightHexFrame("OverviewPanel", "Overall\nPreview");

            var innerBox = CreatePanel("InnerBox", _overviewPanel, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -148f), new Vector2(-32f, 520f), new Color(0.02f, 0.08f, 0.15f, 0.72f));
            innerBox.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 1f);

            _txtOverviewLv = CreateText("TxtLv", _overviewPanel, $"LV. {_profileLevel}", 28, FontStyle.Normal, TextAnchor.MiddleCenter, Color.white);
            SetTopAnchored(_txtOverviewLv.rectTransform, 0f, -92f, 320f, 44f);

            var lblNext = CreateText("LblNext", innerBox.transform, "NEXT", 24, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white);
            SetTopLeftAnchored(lblNext.rectTransform, 18f, -18f, 160f, 36f);

            var barBg = CreatePanel("ExpBarBg", innerBox.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -66f), new Vector2(334f, 38f), new Color(0.05f, 0.16f, 0.28f, 0.96f));
            barBg.GetComponent<RectTransform>().pivot = new Vector2(0f, 1f);
            AddCyanOutline(barBg, new Color(0.28f, 0.82f, 0.96f, 0.9f), 1.5f);

            var fillGo = CreatePanel("ExpBarFill", barBg.transform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(2f, 0f), new Vector2(180f, -4f), new Color(0.45f, 0.96f, 0.48f, 0.96f));
            _overviewExpFill = fillGo.GetComponent<RectTransform>();
            _overviewExpFill.pivot = new Vector2(0f, 0.5f);

            _txtOverviewExp = CreateText("TxtExp", barBg.transform, $"{_profileExp}/{_profileExpMax}", 21, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            Stretch(_txtOverviewExp.rectTransform, 0f, 0f, 0f, 0f);

            // Clickable EXP bar to test gaining EXP & leveling up
            var expBtn = barBg.AddComponent<Button>();
            expBtn.onClick.AddListener(() =>
            {
                _profileExp += 55;
                if (_profileExp >= _profileExpMax)
                {
                    _profileExp -= _profileExpMax;
                    _profileLevel++;
                    _levelLimit = _profileLevel + 3;
                    ShowProfileToast($"Level Up! Reached LV. {_profileLevel}!");
                }
                RefreshOverviewValues();
            });

            _txtOverviewVip = CreateText("TxtVip", innerBox.transform, "VIP Level : 0", 22, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white);
            SetTopLeftAnchored(_txtOverviewVip.rectTransform, 18f, -138f, 320f, 36f);

            _txtOverviewAmount = CreateText("TxtAmount", innerBox.transform, $"Amount:        {_pokemonAmount}", 20, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white);
            SetTopLeftAnchored(_txtOverviewAmount.rectTransform, 28f, -198f, 320f, 34f);

            _txtOverviewLimit = CreateText("TxtLimit", innerBox.transform, $"Level Limit <size=26>{_levelLimit}</size>", 26, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white);
            SetTopLeftAnchored(_txtOverviewLimit.rectTransform, 22f, -254f, 320f, 40f);

            _txtOverviewGuild = CreateText("TxtGuild", innerBox.transform, $"Belonged Guild :  {_guildName}", 19, FontStyle.Normal, TextAnchor.MiddleLeft, Color.white);
            SetTopLeftAnchored(_txtOverviewGuild.rectTransform, 18f, -318f, 330f, 34f);
        }

        private void RefreshOverviewValues()
        {
            AuthenticGameDataManager.EnsureInitialized();
            var p = AuthenticGameDataManager.Player;
            _trainerName = p.trainerName;
            _profileLevel = p.level;
            _profileExp = p.exp;
            _profileExpMax = p.expMax;
            _guildName = p.guildName;
            _masterLevel = p.masterLevel;

            if (_txtTrainerName != null) _txtTrainerName.text = _trainerName;
            if (_txtOverviewLv != null) _txtOverviewLv.text = $"LV. {_profileLevel}";
            if (_txtOverviewExp != null) _txtOverviewExp.text = $"{_profileExp}/{_profileExpMax}";
            if (_overviewExpFill != null)
            {
                float pct = Mathf.Clamp01((float)_profileExp / Mathf.Max(1, _profileExpMax));
                _overviewExpFill.sizeDelta = new Vector2(330f * pct, -4f);
            }
            if (_txtOverviewVip != null) _txtOverviewVip.text = $"VIP Level : {p.vipLevel}";
            if (_txtOverviewAmount != null) _txtOverviewAmount.text = $"Amount:        {Mathf.Max(_pokemonAmount, p.team.Count)}";
            if (_txtOverviewLimit != null) _txtOverviewLimit.text = $"Level Limit {Mathf.Max(_levelLimit, p.level + 5)}";
            if (_txtOverviewGuild != null) _txtOverviewGuild.text = $"Belonged Guild :  {_guildName}";
            if (_txtTopRightDiamond != null) _txtTopRightDiamond.text = p.diamonds.ToString("N0");

            // Update authentic overhead graphic Title Banner (chenghao_*.png) above the Trainer's head!
            if (_imgOverheadTitleBanner != null)
            {
                Sprite bannerSp = null;
                var authTitles = AuthenticGameDataManager.CharacterExtra?.titles;
                if (authTitles != null && authTitles.Length > 0)
                {
                    for (int i = 0; i < authTitles.Length; i++)
                    {
                        if (authTitles[i].id == p.equippedTitleId)
                        {
                            bannerSp = AuthenticGameDataManager.GetSprite(authTitles[i].bannerKey);
                            break;
                        }
                    }
                    if (bannerSp == null)
                        bannerSp = AuthenticGameDataManager.GetSprite(authTitles[0].bannerKey);
                }
                _imgOverheadTitleBanner.sprite = bannerSp;
                _imgOverheadTitleBanner.enabled = bannerSp != null;
            }
        }

        // =========================================================================
        // TAB 2: TITLE (76 Authentic UPK Titles + Graphic Banners chenghao_*.png)
        // =========================================================================
        private readonly List<GameObject> _titleCardGos = new List<GameObject>();
        private RectTransform _titleScrollContent;

        private void BuildTitlePanels()
        {
            AuthenticGameDataManager.EnsureInitialized();
            var authTitles = AuthenticGameDataManager.CharacterExtra.titles;

            // Left Panel
            var leftGo = CreateSlicedPanel("TitleLeftPanel", transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(88f, -124f), new Vector2(406f, 890f), _spHexPanelBg, Color.white);
            _titleLeftPanel = leftGo.GetComponent<RectTransform>();
            _titleLeftPanel.pivot = new Vector2(0f, 1f);

            Sprite spAllUp = AuthenticGameDataManager.GetSprite("button_quanbuup") ?? _spCyanBtn;
            Sprite spOwnUp = AuthenticGameDataManager.GetSprite("button_yiyongyouup") ?? _spCyanBtn;

            var btnAllGo = CreateSlicedPanel("BtnAllTitles", _titleLeftPanel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -18f), new Vector2(178f, 58f), spAllUp, Color.white);
            btnAllGo.GetComponent<RectTransform>().pivot = new Vector2(0f, 1f);
            _btnAllTitlesTabImg = btnAllGo.GetComponent<Image>();
            if (AuthenticGameDataManager.GetSprite("button_quanbuup") == null)
            {
                var lblAll = CreateText("Lbl", btnAllGo.transform, "All Titles", 19, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
                Stretch(lblAll.rectTransform, 4f, 2f, -4f, -2f);
            }
            btnAllGo.AddComponent<Button>().onClick.AddListener(() =>
            {
                _titleLeftSubTab = 0;
                RefreshTitleValues();
            });

            var btnOwnGo = CreateSlicedPanel("BtnOwnedTitles", _titleLeftPanel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(206f, -18f), new Vector2(178f, 58f), spOwnUp, new Color(0.65f, 0.80f, 0.95f, 0.8f));
            btnOwnGo.GetComponent<RectTransform>().pivot = new Vector2(0f, 1f);
            _btnOwnedTitlesTabImg = btnOwnGo.GetComponent<Image>();
            if (AuthenticGameDataManager.GetSprite("button_yiyongyouup") == null)
            {
                var lblOwn = CreateText("Lbl", btnOwnGo.transform, "Owned", 20, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
                Stretch(lblOwn.rectTransform, 4f, 2f, -4f, -2f);
            }
            btnOwnGo.AddComponent<Button>().onClick.AddListener(() =>
            {
                _titleLeftSubTab = 1;
                RefreshTitleValues();
            });

            // Scrollable Viewport for all 76 Authentic Titles
            var scrollGo = new GameObject("TitleScrollView");
            scrollGo.transform.SetParent(_titleLeftPanel, false);
            var scrollRt = scrollGo.AddComponent<RectTransform>();
            scrollRt.anchorMin = Vector2.zero;
            scrollRt.anchorMax = Vector2.one;
            scrollRt.offsetMin = new Vector2(16f, 18f);
            scrollRt.offsetMax = new Vector2(-16f, -88f);
            scrollGo.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.01f);
            scrollGo.AddComponent<RectMask2D>();

            var contentGo = new GameObject("TitleContent");
            contentGo.transform.SetParent(scrollGo.transform, false);
            _titleScrollContent = contentGo.AddComponent<RectTransform>();
            _titleScrollContent.anchorMin = new Vector2(0f, 1f);
            _titleScrollContent.anchorMax = new Vector2(1f, 1f);
            _titleScrollContent.pivot = new Vector2(0.5f, 1f);
            _titleScrollContent.anchoredPosition = Vector2.zero;

            var sr = scrollGo.AddComponent<ScrollRect>();
            sr.viewport = scrollRt;
            sr.content = _titleScrollContent;
            sr.horizontal = false;
            sr.vertical = true;
            sr.scrollSensitivity = 36f;

            _titleCardOutlines.Clear();
            _titleCardGos.Clear();
            int count = (authTitles != null && authTitles.Length > 0) ? authTitles.Length : _titles.Length;

            for (int i = 0; i < count; i++)
            {
                int idx = i;
                var cardGo = CreatePanel($"TitleCard_{i}", _titleScrollContent, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(6f, -6f - i * 116f), new Vector2(360f, 106f), new Color(0.04f, 0.20f, 0.34f, 0.95f));
                cardGo.GetComponent<RectTransform>().pivot = new Vector2(0f, 1f);
                _titleCardGos.Add(cardGo);

                var ol = cardGo.AddComponent<Outline>();
                ol.effectColor = new Color(0.38f, 0.95f, 1f, 1f);
                ol.effectDistance = new Vector2(2.5f, -2.5f);
                ol.enabled = (i == 0);
                _titleCardOutlines.Add(ol);

                Sprite bannerSp = (authTitles != null && i < authTitles.Length)
                    ? AuthenticGameDataManager.GetSprite(authTitles[i].bannerKey)
                    : null;

                if (bannerSp != null)
                {
                    var bGo = new GameObject("GraphicBanner");
                    bGo.transform.SetParent(cardGo.transform, false);
                    var brt = bGo.AddComponent<RectTransform>();
                    Stretch(brt, 16f, 26f, -16f, -8f);
                    var bImg = bGo.AddComponent<Image>();
                    bImg.sprite = bannerSp;
                    bImg.preserveAspect = true;

                    var capLbl = CreateText("SubName", cardGo.transform, authTitles[i].name, 15, FontStyle.Bold, TextAnchor.LowerCenter, new Color(0.88f, 0.96f, 1f));
                    Stretch(capLbl.rectTransform, 8f, 4f, -8f, -72f);
                }
                else
                {
                    string fallbackNm = (authTitles != null && i < authTitles.Length) ? authTitles[i].name : _titles[i % _titles.Length].detailName;
                    var badgeTxt = CreateText("TxtTitleBadge", cardGo.transform, fallbackNm, 21, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(1f, 0.88f, 0.42f));
                    Stretch(badgeTxt.rectTransform, 10f, 8f, -10f, -8f);
                }

                cardGo.AddComponent<Button>().onClick.AddListener(() =>
                {
                    _selectedTitleIdx = idx;
                    RefreshTitleValues();
                });
            }

            // Right Panel
            var rightGo = CreateSlicedPanel("TitleRightPanel", transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-124f, -124f), new Vector2(406f, 890f), _spHexPanelBg, Color.white);
            _titleRightPanel = rightGo.GetComponent<RectTransform>();
            _titleRightPanel.pivot = new Vector2(1f, 1f);

            var btnTotGo = CreateSlicedPanel("BtnTotalAttr", _titleRightPanel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -18f), new Vector2(178f, 58f), _spCyanBtn, new Color(0.55f, 0.75f, 0.90f, 0.65f));
            btnTotGo.GetComponent<RectTransform>().pivot = new Vector2(0f, 1f);
            _btnTotalAttrTabImg = btnTotGo.GetComponent<Image>();
            var lblTot = CreateText("Lbl", btnTotGo.transform, "Total\nAttribute", 19, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.75f, 0.92f, 1f));
            Stretch(lblTot.rectTransform, 4f, 2f, -4f, -2f);
            btnTotGo.AddComponent<Button>().onClick.AddListener(() =>
            {
                _titleRightSubTab = 0;
                RefreshTitleValues();
            });

            var btnDetGo = CreateSlicedPanel("BtnDetails", _titleRightPanel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(206f, -18f), new Vector2(178f, 58f), _spCyanBtn, Color.white);
            btnDetGo.GetComponent<RectTransform>().pivot = new Vector2(0f, 1f);
            _btnDetailsTabImg = btnDetGo.GetComponent<Image>();
            var lblDet = CreateText("Lbl", btnDetGo.transform, "Details", 22, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            Stretch(lblDet.rectTransform, 4f, 2f, -4f, -2f);
            btnDetGo.AddComponent<Button>().onClick.AddListener(() =>
            {
                _titleRightSubTab = 1;
                RefreshTitleValues();
            });

            var nameBox = CreatePanel("TitleDetailNameBox", _titleRightPanel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -110f), new Vector2(246f, 58f), new Color(0.03f, 0.11f, 0.19f, 0.95f));
            nameBox.GetComponent<RectTransform>().pivot = new Vector2(0f, 1f);
            _txtTitleDetailName = CreateText("TxtTitleDetailName", nameBox.transform, "", 20, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white);
            Stretch(_txtTitleDetailName.rectTransform, 14f, 2f, -8f, -2f);

            _txtTitleAcquiredStatus = CreateText("TxtStatus", _titleRightPanel, "Not acquired", 17, FontStyle.Normal, TextAnchor.MiddleRight, new Color(1f, 0.28f, 0.24f));
            SetTopLeftAnchored(_txtTitleAcquiredStatus.rectTransform, 266f, -122f, 122f, 34f);

            var lblTeamBonus = CreateText("LblTeamBonus", _titleRightPanel, "Team attribute bonuses", 19, FontStyle.Normal, TextAnchor.MiddleLeft, new Color(0.85f, 0.94f, 1f));
            SetTopLeftAnchored(lblTeamBonus.rectTransform, 24f, -188f, 340f, 32f);

            var statsBox = CreatePanel("StatsBox", _titleRightPanel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -228f), new Vector2(362f, 336f), new Color(0.03f, 0.11f, 0.19f, 0.95f));
            statsBox.GetComponent<RectTransform>().pivot = new Vector2(0f, 1f);

            var lblStatNames = CreateText("LblStatNames", statsBox.transform, "HP\nP.ATK\nP.DEF\nSP.ATK\nSP.DEF\nSpeed", 21, FontStyle.Normal, TextAnchor.UpperLeft, new Color(0.75f, 0.92f, 1f));
            lblStatNames.lineSpacing = 1.40f;
            Stretch(lblStatNames.rectTransform, 18f, 14f, -180f, -16f);

            _txtTitleStatsValues = CreateText("TxtStatVals", statsBox.transform, "", 21, FontStyle.Normal, TextAnchor.UpperLeft, new Color(0.78f, 0.95f, 1f));
            _txtTitleStatsValues.lineSpacing = 1.40f;
            Stretch(_txtTitleStatsValues.rectTransform, 182f, 14f, -12f, -16f);

            var lblCondHdr = CreateText("LblCondHdr", _titleRightPanel, "Acquisition conditions:", 19, FontStyle.Normal, TextAnchor.MiddleLeft, new Color(0.55f, 0.86f, 0.98f));
            SetTopLeftAnchored(lblCondHdr.rectTransform, 24f, -580f, 340f, 30f);

            _txtTitleCondition = CreateText("TxtCondition", _titleRightPanel, "", 18, FontStyle.Normal, TextAnchor.UpperLeft, new Color(0.62f, 0.90f, 1f));
            SetTopLeftAnchored(_txtTitleCondition.rectTransform, 24f, -616f, 358f, 120f);

            CreateActionButton("BtnEquipOrUnlockTitle", _titleRightPanel, "Equip / Unlock Title", new Vector2(68f, 28f), new Vector2(270f, 54f), _spYellowBtn, () =>
            {
                var arr = AuthenticGameDataManager.CharacterExtra.titles;
                if (arr == null || arr.Length == 0) return;
                var sel = arr[Mathf.Clamp(_selectedTitleIdx, 0, arr.Length - 1)];
                var p = AuthenticGameDataManager.Player;
                if (!p.unlockedTitles.Contains(sel.id))
                {
                    p.unlockedTitles.Add(sel.id);
                    p.equippedTitleId = sel.id;
                    AuthenticGameDataManager.NotifyPlayerStateChanged();
                    GameServerClient.Instance?.SyncPlayerToServer();
                    ShowProfileToast($"Unlocked & Equipped Title: [{sel.name}]!");
                }
                else
                {
                    p.equippedTitleId = sel.id;
                    AuthenticGameDataManager.NotifyPlayerStateChanged();
                    ShowProfileToast($"Equipped Title: [{sel.name}]!");
                }
                RefreshTitleValues();
            });
        }

        private void RefreshTitleValues()
        {
            var authTitles = AuthenticGameDataManager.CharacterExtra.titles;
            var p = AuthenticGameDataManager.Player;

            if (_btnAllTitlesTabImg != null)
                _btnAllTitlesTabImg.color = (_titleLeftSubTab == 0) ? Color.white : new Color(0.55f, 0.75f, 0.90f, 0.65f);
            if (_btnOwnedTitlesTabImg != null)
                _btnOwnedTitlesTabImg.color = (_titleLeftSubTab == 1) ? Color.white : new Color(0.55f, 0.75f, 0.90f, 0.65f);
            if (_btnTotalAttrTabImg != null)
                _btnTotalAttrTabImg.color = (_titleRightSubTab == 0) ? Color.white : new Color(0.55f, 0.75f, 0.90f, 0.65f);
            if (_btnDetailsTabImg != null)
                _btnDetailsTabImg.color = (_titleRightSubTab == 1) ? Color.white : new Color(0.55f, 0.75f, 0.90f, 0.65f);

            if (authTitles == null || authTitles.Length == 0)
                return;

            // Layout visible cards dynamically (All 76 vs Owned only)
            int visIdx = 0;
            for (int i = 0; i < _titleCardGos.Count && i < authTitles.Length; i++)
            {
                bool isOwned = p.unlockedTitles.Contains(authTitles[i].id);
                bool show = (_titleLeftSubTab == 0) || isOwned;
                if (_titleCardGos[i] != null)
                {
                    _titleCardGos[i].SetActive(show);
                    if (show)
                    {
                        _titleCardGos[i].GetComponent<RectTransform>().anchoredPosition = new Vector2(6f, -6f - visIdx * 116f);
                        visIdx++;
                    }
                }
                if (i < _titleCardOutlines.Count && _titleCardOutlines[i] != null)
                    _titleCardOutlines[i].enabled = (i == _selectedTitleIdx);
            }
            if (_titleScrollContent != null)
                _titleScrollContent.sizeDelta = new Vector2(0f, Mathf.Max(780f, visIdx * 116f + 16f));

            var t = authTitles[Mathf.Clamp(_selectedTitleIdx, 0, authTitles.Length - 1)];
            bool ownedSel = p.unlockedTitles.Contains(t.id);

            string FormatStat(int flat, float pct)
            {
                if (flat > 0 && pct > 0f) return $"+{flat} (+{pct:0.#}%)";
                if (pct > 0f) return $"+{pct:0.#}%";
                return $"+{flat}";
            }

            if (_titleRightSubTab == 0)
            {
                int sumHp = 0, sumAtk = 0, sumDef = 0, sumSpa = 0, sumSpd = 0, sumSpe = 0;
                float pHp = 0f, pAtk = 0f, pDef = 0f, pSpa = 0f, pSpd = 0f, pSpe = 0f;
                foreach (var at in authTitles)
                {
                    if (!p.unlockedTitles.Contains(at.id)) continue;
                    sumHp += at.upHp; sumAtk += at.upAtk; sumDef += at.upDef; sumSpa += at.upSpatk; sumSpd += at.upSpdef; sumSpe += at.upSpd;
                    pHp += at.perHp; pAtk += at.perAtk; pDef += at.perDef; pSpa += at.perSpatk; pSpd += at.perSpdef; pSpe += at.perSpd;
                }
                if (_txtTitleDetailName != null) _txtTitleDetailName.text = "Total Attributes";
                if (_txtTitleAcquiredStatus != null)
                {
                    _txtTitleAcquiredStatus.text = $"Owned ({p.unlockedTitles.Count}/{authTitles.Length})";
                    _txtTitleAcquiredStatus.color = new Color(0.35f, 1f, 0.52f);
                }
                if (_txtTitleStatsValues != null)
                    _txtTitleStatsValues.text = $"{FormatStat(sumHp, pHp)}\n{FormatStat(sumAtk, pAtk)}\n{FormatStat(sumDef, pDef)}\n{FormatStat(sumSpa, pSpa)}\n{FormatStat(sumSpd, pSpd)}\n{FormatStat(sumSpe, pSpe)}";
                if (_txtTitleCondition != null)
                    _txtTitleCondition.text = "All owned titles stack passive attribute bonuses permanently.";
            }
            else
            {
                if (_txtTitleDetailName != null) _txtTitleDetailName.text = t.name;
                if (_txtTitleAcquiredStatus != null)
                {
                    _txtTitleAcquiredStatus.text = ownedSel ? (p.equippedTitleId == t.id ? "Equipped" : "Acquired") : "Not acquired";
                    _txtTitleAcquiredStatus.color = ownedSel ? new Color(0.35f, 1f, 0.52f) : new Color(1f, 0.28f, 0.24f);
                }
                if (_txtTitleStatsValues != null)
                    _txtTitleStatsValues.text = $"{FormatStat(t.upHp, t.perHp)}\n{FormatStat(t.upAtk, t.perAtk)}\n{FormatStat(t.upDef, t.perDef)}\n{FormatStat(t.upSpatk, t.perSpatk)}\n{FormatStat(t.upSpdef, t.perSpdef)}\n{FormatStat(t.upSpd, t.perSpd)}";
                if (_txtTitleCondition != null)
                    _txtTitleCondition.text = string.IsNullOrEmpty(t.desc) ? "Complete in-game ranking or event milestone." : t.desc;
            }
        }

        // =========================================================================
        // TAB 3: COSTUME (Left Panel 4x4 Grid + Live 3D Costume Character + Speech Box + Unlock Button)
        // =========================================================================
        private void BuildCostumeOverlay()
        {
            _costumeOverlay = CreateRect("CostumeTabOverlay", transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Stretch(_costumeOverlay, 0f, 0f, 0f, 0f);

            var leftPanel = CreateSlicedPanel("CostumeLeftPanel", _costumeOverlay, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(76f, -20f), new Vector2(568f, 1036f), _spHexPanelBg, Color.white);
            var lpRt = leftPanel.GetComponent<RectTransform>();
            lpRt.pivot = new Vector2(0f, 1f);

            var lblCostumes = CreateText("LblCostumes", lpRt, "Costumes", 28, FontStyle.Normal, TextAnchor.MiddleLeft, Color.white);
            SetTopLeftAnchored(lblCostumes.rectTransform, 26f, -34f, 180f, 44f);

            // "Obtained" Checkbox
            var chk1 = CreatePanel("ChkObtained", lpRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(208f, -28f), new Vector2(40f, 40f), new Color(0.08f, 0.28f, 0.44f, 1f));
            chk1.GetComponent<RectTransform>().pivot = new Vector2(0f, 1f);
            var tick1 = CreateText("Tick", chk1.transform, "✔", 24, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.25f, 1f, 0.45f));
            Stretch(tick1.rectTransform, 0f, 0f, 0f, 0f);
            _chkObtainedTick = tick1.gameObject;
            var lblObt = CreateText("LblObt", lpRt, "Obtained", 19, FontStyle.Normal, TextAnchor.MiddleLeft, Color.white);
            SetTopLeftAnchored(lblObt.rectTransform, 256f, -34f, 120f, 36f);
            chk1.AddComponent<Button>().onClick.AddListener(() =>
            {
                _filterObtained = !_filterObtained;
                _chkObtainedTick.SetActive(_filterObtained);
            });

            // "Not Obtained" Checkbox
            var chk2 = CreatePanel("ChkNotObtained", lpRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(488f, -28f), new Vector2(40f, 40f), new Color(0.08f, 0.28f, 0.44f, 1f));
            chk2.GetComponent<RectTransform>().pivot = new Vector2(0f, 1f);
            var lblNotObt = CreateText("LblNotObt", lpRt, "Not Obtai\nned", 17, FontStyle.Normal, TextAnchor.MiddleLeft, Color.white);
            SetTopLeftAnchored(lblNotObt.rectTransform, 384f, -32f, 100f, 46f);
            var tick2 = CreateText("Tick", chk2.transform, "✔", 24, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.25f, 1f, 0.45f));
            Stretch(tick2.rectTransform, 0f, 0f, 0f, 0f);
            _chkNotObtainedTick = tick2.gameObject;
            _chkNotObtainedTick.SetActive(false);
            chk2.AddComponent<Button>().onClick.AddListener(() =>
            {
                _filterNotObtained = !_filterNotObtained;
                _chkNotObtainedTick.SetActive(_filterNotObtained);
            });

            // Scrollable Viewport & Container for ALL 172 Costumes divided into 6 Categories
            var scrollGo = new GameObject("CostumeScrollView");
            scrollGo.transform.SetParent(lpRt, false);
            var scrollRt = scrollGo.AddComponent<RectTransform>();
            scrollRt.anchorMin = new Vector2(0f, 0f);
            scrollRt.anchorMax = new Vector2(1f, 1f);
            scrollRt.offsetMin = new Vector2(16f, 80f);
            scrollRt.offsetMax = new Vector2(-16f, -92f);

            var scrollMaskImg = scrollGo.AddComponent<Image>();
            scrollMaskImg.color = Color.white;
            var scrollMask = scrollGo.AddComponent<Mask>();
            scrollMask.showMaskGraphic = false;

            var scrollRect = scrollGo.AddComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Elastic;
            scrollRect.elasticity = 0.1f;
            scrollRect.scrollSensitivity = 35f;
            scrollRect.viewport = scrollRt;

            var contentGo = new GameObject("CostumeContent");
            contentGo.transform.SetParent(scrollGo.transform, false);
            var contentRt = contentGo.AddComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0f, 1f);
            contentRt.anchoredPosition = Vector2.zero;

            // 6 Categories required by user:
            // 1. Event Suits
            // 2. Special Suits
            // 3. Master Suit
            // 4. Gym Leader Suit
            // 5. Ordinary Suit
            // 6. Default Suit
            string[] suitCategories = new string[]
            {
                "Event Suits",
                "Special Suits",
                "Master Suit",
                "Gym Leader Suit",
                "Ordinary Suit",
                "Default Suit"
            };

            _costumeCellOutlines.Clear();
            for (int i = 0; i < _costumes.Length; i++)
                _costumeCellOutlines.Add(null);

            float curY = -6f;

            foreach (var catName in suitCategories)
            {
                var indices = new List<int>();
                for (int i = 0; i < _costumes.Length; i++)
                {
                    if (string.Equals(_costumes[i].category, catName, StringComparison.OrdinalIgnoreCase))
                        indices.Add(i);
                }

                if (indices.Count == 0) continue;

                Color bannerCol;
                Color frameCol;
                switch (catName)
                {
                    case "Event Suits":
                        bannerCol = new Color(0.48f, 0.30f, 0.05f, 0.90f);
                        frameCol = new Color(0.96f, 0.72f, 0.22f, 1f);
                        break;
                    case "Special Suits":
                        bannerCol = new Color(0.38f, 0.12f, 0.52f, 0.90f);
                        frameCol = new Color(0.84f, 0.38f, 0.98f, 1f);
                        break;
                    case "Master Suit":
                        bannerCol = new Color(0.48f, 0.10f, 0.16f, 0.90f);
                        frameCol = new Color(0.98f, 0.28f, 0.40f, 1f);
                        break;
                    case "Gym Leader Suit":
                        bannerCol = new Color(0.06f, 0.30f, 0.48f, 0.90f);
                        frameCol = new Color(0.24f, 0.72f, 0.98f, 1f);
                        break;
                    case "Ordinary Suit":
                        bannerCol = new Color(0.08f, 0.38f, 0.22f, 0.90f);
                        frameCol = new Color(0.32f, 0.88f, 0.48f, 1f);
                        break;
                    default: // "Default Suit"
                        bannerCol = new Color(0.16f, 0.26f, 0.38f, 0.90f);
                        frameCol = new Color(0.55f, 0.82f, 0.98f, 1f);
                        break;
                }

                // Section Banner
                var bannerGo = CreatePanel($"Banner_{catName}", contentRt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, curY), new Vector2(-16f, 48f), bannerCol);
                bannerGo.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 1f);
                var lbl = CreateText("Lbl", bannerGo.transform, catName, 26, FontStyle.Normal, TextAnchor.MiddleCenter, Color.white);
                Stretch(lbl.rectTransform, 0f, 0f, 0f, 0f);

                curY -= (48f + 14f);

                for (int k = 0; k < indices.Count; k++)
                {
                    int idx = indices[k];
                    int col = k % 4;
                    int row = k / 4;
                    var c = _costumes[idx];

                    Vector2 pos = new Vector2(18f + col * 128f, curY - row * 144f);
                    var cellGo = CreatePanel($"CostumeCell_{idx}", contentRt, new Vector2(0f, 1f), new Vector2(0f, 1f), pos, new Vector2(106f, 118f), frameCol);
                    cellGo.GetComponent<RectTransform>().pivot = new Vector2(0f, 1f);

                    var innerGo = CreatePanel("Inner", cellGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.12f, 0.16f, 0.24f, 1f));
                    Stretch(innerGo.GetComponent<RectTransform>(), 4f, 4f, -4f, -4f);

                    var iconGo = new GameObject("Portrait");
                    iconGo.transform.SetParent(innerGo.transform, false);
                    Stretch(iconGo.AddComponent<RectTransform>(), 0f, 0f, 0f, 0f);
                    var iconImg = iconGo.AddComponent<Image>();
                    iconImg.sprite = _getSprite(c.iconKey) ?? _getSprite("avatar_player_ash");
                    iconImg.preserveAspect = false;

                    var selOutline = cellGo.AddComponent<Outline>();
                    selOutline.effectColor = new Color(0.38f, 0.96f, 1f, 1f);
                    selOutline.effectDistance = new Vector2(4f, -4f);
                    selOutline.enabled = (idx == _selectedCostumeIdx);
                    if (idx >= 0 && idx < _costumeCellOutlines.Count)
                        _costumeCellOutlines[idx] = selOutline;

                    cellGo.AddComponent<Button>().onClick.AddListener(() =>
                    {
                        _selectedCostumeIdx = Mathf.Clamp(idx, 0, _costumes.Length - 1);
                        RefreshActivePanels();
                    });
                }

                int totalRows = (indices.Count + 3) / 4;
                curY -= totalRows * 144f + 16f;
            }

            float totalContentH = Mathf.Abs(curY) + 20f;
            contentRt.sizeDelta = new Vector2(0f, totalContentH);
            scrollRect.content = contentRt;

            var footerTxt = CreateText("Footer", lpRt, "Owning Costumes can get Attribute Bonus even when not equipped.", 19, FontStyle.Normal, TextAnchor.UpperLeft, new Color(0.82f, 0.94f, 1f));
            SetTopLeftAnchored(footerTxt.rectTransform, 20f, -936f, 528f, 70f);

            // Floating Speech Info Bubble above 3D Costume Character's Head (positioned at Y = -58, height = 248 so it never overlaps the 3D character's head!)
            var speechGo = CreateSlicedPanel("CostumeSpeechBox", _costumeOverlay, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(315f, -58f), new Vector2(356f, 248f), _spHexPanelBg, new Color(1f, 1f, 1f, 0.92f));
            speechGo.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 1f);
            _txtCostumeSpeech = CreateText("TxtSpeech", speechGo.transform, "", 19, FontStyle.Normal, TextAnchor.MiddleCenter, Color.white);
            _txtCostumeSpeech.lineSpacing = 1.16f;
            Stretch(_txtCostumeSpeech.rectTransform, 16f, 14f, -16f, -14f);

            // Lock + Name + Shard Cost + Yellow Unlock Button below 3D Pedestal
            _txtCostumeNameLock = CreateText("TxtCostumeNameLock", _costumeOverlay, "<color=#FFF04D>Cynthia</color>", 26, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            SetBottomCentered(_txtCostumeNameLock.rectTransform, 315f, 232f, 280f, 42f);

            var shardRow = CreateRect("ShardRow", _costumeOverlay, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(315f, 174f), new Vector2(220f, 48f));
            var shardIconGo = new GameObject("ShardIcon");
            shardIconGo.transform.SetParent(shardRow, false);
            var siRt = shardIconGo.AddComponent<RectTransform>();
            siRt.anchorMin = new Vector2(0f, 0.5f);
            siRt.anchorMax = new Vector2(0f, 0.5f);
            siRt.pivot = new Vector2(0f, 0.5f);
            siRt.anchoredPosition = new Vector2(20f, 0f);
            siRt.sizeDelta = new Vector2(44f, 44f);
            shardIconGo.AddComponent<Image>().sprite = _getSprite("icon_TupoKa") ?? _getSprite("icon_suipian");

            _txtCostumeShardCount = CreateText("TxtShardCount", shardRow, "0/200", 24, FontStyle.Bold, TextAnchor.MiddleLeft, new Color(1f, 0.36f, 0.22f));
            Stretch(_txtCostumeShardCount.rectTransform, 74f, 0f, 0f, 0f);

            var unlockBtnGo = CreateSlicedPanel("BtnUnlockCostume", _costumeOverlay, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(315f, 68f), new Vector2(182f, 88f), _spYellowBtn, Color.white);
            unlockBtnGo.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 0f);
            _txtCostumeUnlockBtnLabel = CreateText("Lbl", unlockBtnGo.transform, "Unlock", 23, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.52f, 0.34f, 0.08f));
            Stretch(_txtCostumeUnlockBtnLabel.rectTransform, 6f, 6f, -6f, -6f);
            unlockBtnGo.AddComponent<Button>().onClick.AddListener(() =>
            {
                var c = _costumes[_selectedCostumeIdx];
                if (c.unlocked)
                {
                    ShowProfileToast($"Equipped 3D Costume: {c.name}!");
                    return;
                }
                c.shardsHave = Mathf.Min(c.shardsNeed, c.shardsHave + 50);
                if (c.shardsHave >= c.shardsNeed)
                {
                    c.unlocked = true;
                    ShowProfileToast($"Unlocked 3D Costume: {c.name}!");
                }
                else
                {
                    ShowProfileToast($"Added +50 {c.name} Shards ({c.shardsHave}/{c.shardsNeed})");
                }
                RefreshCostumeValues();
            });
        }

        private void RefreshCostumeValues()
        {
            _selectedCostumeIdx = Mathf.Clamp(_selectedCostumeIdx, 0, _costumes.Length - 1);
            var c = _costumes[_selectedCostumeIdx];
            for (int i = 0; i < _costumeCellOutlines.Count; i++)
            {
                if (_costumeCellOutlines[i] != null)
                    _costumeCellOutlines[i].enabled = (i == _selectedCostumeIdx);
            }

            if (_txtCostumeSpeech != null)
                _txtCostumeSpeech.text = c.description;
            if (_txtCostumeNameLock != null)
                _txtCostumeNameLock.text = (c.unlocked ? "[Owned] " : "[Locked] ") + $"<color=#FFF04D>{c.name}</color>";
            if (_txtCostumeShardCount != null)
            {
                _txtCostumeShardCount.text = $"{c.shardsHave}/{c.shardsNeed}";
                _txtCostumeShardCount.color = c.unlocked ? new Color(0.42f, 1f, 0.52f) : new Color(1f, 0.36f, 0.22f);
            }
            if (_txtCostumeUnlockBtnLabel != null)
                _txtCostumeUnlockBtnLabel.text = c.unlocked ? "Equip" : "Unlock";
        }

        // =========================================================================
        // TAB 4: DOLL (Left Panel Normal/Rare/Epic + Live 3D Pokémon Doll + Top Pill + Bonus Box + Unlock Button)
        // =========================================================================
        private void BuildDollOverlay()
        {
            _dollOverlay = CreateRect("DollTabOverlay", transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Stretch(_dollOverlay, 0f, 0f, 0f, 0f);

            var leftPanel = CreateSlicedPanel("DollLeftPanel", _dollOverlay, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(76f, -20f), new Vector2(568f, 1036f), _spHexPanelBg, Color.white);
            var lpRt = leftPanel.GetComponent<RectTransform>();
            lpRt.pivot = new Vector2(0f, 1f);

            var lblAllDolls = CreateText("LblAllDolls", lpRt, "All Dolls", 28, FontStyle.Normal, TextAnchor.MiddleCenter, Color.white);
            SetTopAnchored(lblAllDolls.rectTransform, 0f, -28f, 400f, 44f);

            // Scrollable Viewport & Container for ALL Dolls across Normal / Rare / Epic sections
            var scrollGo = new GameObject("DollScrollView");
            scrollGo.transform.SetParent(lpRt, false);
            var scrollRt = scrollGo.AddComponent<RectTransform>();
            scrollRt.anchorMin = new Vector2(0f, 0f);
            scrollRt.anchorMax = new Vector2(1f, 1f);
            scrollRt.offsetMin = new Vector2(16f, 80f);
            scrollRt.offsetMax = new Vector2(-16f, -76f);

            var scrollMaskImg = scrollGo.AddComponent<Image>();
            scrollMaskImg.color = Color.white;
            var scrollMask = scrollGo.AddComponent<Mask>();
            scrollMask.showMaskGraphic = false;

            var scrollRect = scrollGo.AddComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Elastic;
            scrollRect.elasticity = 0.1f;
            scrollRect.scrollSensitivity = 35f;
            scrollRect.viewport = scrollRt;
            scrollRect.viewport = scrollRt;

            var contentGo = new GameObject("DollContent");
            contentGo.transform.SetParent(scrollGo.transform, false);
            var contentRt = contentGo.AddComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0f, 1f);
            contentRt.anchoredPosition = Vector2.zero;

            // Group dolls by category: Normal, Rare, Epic
            var normalIndices = new List<int>();
            var rareIndices = new List<int>();
            var epicIndices = new List<int>();
            for (int i = 0; i < _dolls.Length; i++)
            {
                if (_dolls[i].rarity == "Normal") normalIndices.Add(i);
                else if (_dolls[i].rarity == "Rare") rareIndices.Add(i);
                else epicIndices.Add(i);
            }

            _dollCellOutlines.Clear();
            for (int i = 0; i < _dolls.Length; i++)
            {
                _dollCellOutlines.Add(null);
            }

            float curY = -6f;

            void LayoutDollSection(string title, List<int> indices)
            {
                if (indices.Count == 0) return;

                var bannerGo = CreatePanel($"Banner_{title}", contentRt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, curY), new Vector2(-16f, 48f), new Color(0.06f, 0.32f, 0.48f, 0.85f));
                bannerGo.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 1f);
                var lbl = CreateText("Lbl", bannerGo.transform, title, 26, FontStyle.Normal, TextAnchor.MiddleCenter, Color.white);
                Stretch(lbl.rectTransform, 0f, 0f, 0f, 0f);

                curY -= (48f + 14f);

                for (int k = 0; k < indices.Count; k++)
                {
                    int idx = indices[k];
                    int col = k % 4;
                    int row = k / 4;
                    var d = _dolls[idx];

                    Color frameCol = d.rarity == "Epic"
                        ? new Color(0.86f, 0.36f, 0.96f, 1f)
                        : (d.rarity == "Rare" ? new Color(0.28f, 0.68f, 0.98f, 1f) : new Color(0.58f, 0.86f, 0.24f, 1f));

                    Vector2 pos = new Vector2(18f + col * 128f, curY - row * 144f);

                    var cellGo = CreatePanel($"DollCell_{idx}", contentRt, new Vector2(0f, 1f), new Vector2(0f, 1f), pos, new Vector2(106f, 126f), frameCol);
                    cellGo.GetComponent<RectTransform>().pivot = new Vector2(0f, 1f);

                    var innerGo = CreatePanel("Inner", cellGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.14f, 0.18f, 0.24f, 1f));
                    Stretch(innerGo.GetComponent<RectTransform>(), 4f, 4f, -4f, -4f);

                    var iconGo = new GameObject("DollIcon");
                    iconGo.transform.SetParent(innerGo.transform, false);
                    Stretch(iconGo.AddComponent<RectTransform>(), 0f, 0f, 0f, 0f);
                    var iconImg = iconGo.AddComponent<Image>();
                    iconImg.sprite = _getSprite(d.iconKey) ?? _getSprite("doll_avatar_11001");
                    iconImg.preserveAspect = false;

                    var selOutline = cellGo.AddComponent<Outline>();
                    selOutline.effectColor = new Color(0.42f, 0.98f, 1f, 1f);
                    selOutline.effectDistance = new Vector2(4f, -4f);
                    selOutline.enabled = (idx == _selectedDollIdx);
                    if (idx >= 0 && idx < _dollCellOutlines.Count)
                        _dollCellOutlines[idx] = selOutline;

                    cellGo.AddComponent<Button>().onClick.AddListener(() =>
                    {
                        _selectedDollIdx = Mathf.Clamp(idx, 0, _dolls.Length - 1);
                        RefreshActivePanels();
                    });
                }

                int totalRows = (indices.Count + 3) / 4;
                curY -= totalRows * 144f + 16f;
            }

            LayoutDollSection("Normal", normalIndices);
            LayoutDollSection("Rare", rareIndices);
            LayoutDollSection("Epic", epicIndices);

            float totalContentH = Mathf.Abs(curY) + 20f;
            contentRt.sizeDelta = new Vector2(0f, totalContentH);
            scrollRect.content = contentRt;

            var footerTxt = CreateText("Footer", lpRt, "Dolls not in use can also grant stat bonuses.", 20, FontStyle.Normal, TextAnchor.MiddleLeft, new Color(0.82f, 0.94f, 1f));
            SetTopLeftAnchored(footerTxt.rectTransform, 20f, -956f, 528f, 50f);

            // Top Name Pill above 3D Doll
            var topPillGo = CreateSlicedPanel("DollTopNamePill", _dollOverlay, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(315f, -135f), new Vector2(246f, 68f), _spHexPanelBg, Color.white);
            topPillGo.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 1f);
            _txtDollTopName = CreateText("TxtDollName", topPillGo.transform, "Pikachu Doll", 22, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            Stretch(_txtDollTopName.rectTransform, 10f, 4f, -10f, -4f);

            // Floating Stat Bonus Box above 3D Doll
            var bonusBoxGo = CreateSlicedPanel("DollBonusSpeechBox", _dollOverlay, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(315f, -230f), new Vector2(465f, 158f), _spHexPanelBg, new Color(1f, 1f, 1f, 0.92f));
            bonusBoxGo.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 1f);
            _txtDollSpeechBonus = CreateText("TxtBonus", bonusBoxGo.transform, "", 21, FontStyle.Normal, TextAnchor.MiddleCenter, Color.white);
            _txtDollSpeechBonus.lineSpacing = 1.25f;
            Stretch(_txtDollSpeechBonus.rectTransform, 16f, 12f, -16f, -12f);

            // Coupon Shard Cost + Yellow Unlock Button + Bottom Hint
            var shardRow = CreateRect("DollShardRow", _dollOverlay, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(315f, 178f), new Vector2(220f, 48f));
            var shardIconGo = new GameObject("CouponIcon");
            shardIconGo.transform.SetParent(shardRow, false);
            var siRt = shardIconGo.AddComponent<RectTransform>();
            siRt.anchorMin = new Vector2(0f, 0.5f);
            siRt.anchorMax = new Vector2(0f, 0.5f);
            siRt.pivot = new Vector2(0f, 0.5f);
            siRt.anchoredPosition = new Vector2(20f, 0f);
            siRt.sizeDelta = new Vector2(44f, 44f);
            shardIconGo.AddComponent<Image>().sprite = _getSprite("icon_tiaozhanquan") ?? _getSprite("icon_suipian");

            _txtDollShardCount = CreateText("TxtDollShard", shardRow, "0/200", 24, FontStyle.Bold, TextAnchor.MiddleLeft, new Color(1f, 0.36f, 0.22f));
            Stretch(_txtDollShardCount.rectTransform, 74f, 0f, 0f, 0f);

            var unlockBtnGo = CreateSlicedPanel("BtnUnlockDoll", _dollOverlay, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(315f, 72f), new Vector2(182f, 88f), _spYellowBtn, Color.white);
            unlockBtnGo.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 0f);
            _txtDollUnlockBtnLabel = CreateText("Lbl", unlockBtnGo.transform, "Unlock", 23, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.52f, 0.34f, 0.08f));
            Stretch(_txtDollUnlockBtnLabel.rectTransform, 6f, 6f, -6f, -6f);
            unlockBtnGo.AddComponent<Button>().onClick.AddListener(() =>
            {
                var d = _dolls[_selectedDollIdx];
                if (d.unlocked)
                {
                    ShowProfileToast($"Redeemed 3D Following Pet: {d.name}!");
                    return;
                }
                d.shardsHave = Mathf.Min(d.shardsNeed, d.shardsHave + 50);
                if (d.shardsHave >= d.shardsNeed)
                {
                    d.unlocked = true;
                    ShowProfileToast($"Unlocked 3D {d.name}! All Pokémon increase {d.bonusLine}!");
                }
                else
                {
                    ShowProfileToast($"Added +50 {d.name} Coupons ({d.shardsHave}/{d.shardsNeed})");
                }
                RefreshDollValues();
            });

            var hintTxt = CreateText("HintBottom", _dollOverlay, "Unlock Doll can be used to redeem for following pet", 19, FontStyle.Normal, TextAnchor.MiddleCenter, new Color(0.85f, 0.94f, 1f));
            SetBottomCentered(hintTxt.rectTransform, 315f, 22f, 520f, 34f);
        }

        private void CreateCategoryBanner(RectTransform parent, string title, float yPos)
        {
            var bannerGo = CreatePanel($"Banner_{title}", parent, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, yPos), new Vector2(-24f, 52f), new Color(0.06f, 0.32f, 0.48f, 0.85f));
            bannerGo.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 1f);
            var lbl = CreateText("Lbl", bannerGo.transform, title, 26, FontStyle.Normal, TextAnchor.MiddleCenter, Color.white);
            Stretch(lbl.rectTransform, 0f, 0f, 0f, 0f);
        }

        private void RefreshDollValues()
        {
            _selectedDollIdx = Mathf.Clamp(_selectedDollIdx, 0, _dolls.Length - 1);
            var d = _dolls[_selectedDollIdx];
            for (int i = 0; i < _dollCellOutlines.Count; i++)
            {
                if (_dollCellOutlines[i] != null)
                    _dollCellOutlines[i].enabled = (i == _selectedDollIdx);
            }

            if (_txtDollTopName != null) _txtDollTopName.text = d.name;
            if (_txtDollSpeechBonus != null)
                _txtDollSpeechBonus.text = $"All Pokémon increase\n<color=#4CE6FF>{d.bonusLine}</color>";
            if (_txtDollShardCount != null)
            {
                _txtDollShardCount.text = $"{d.shardsHave}/{d.shardsNeed}";
                _txtDollShardCount.color = d.unlocked ? new Color(0.42f, 1f, 0.52f) : new Color(1f, 0.36f, 0.22f);
            }
            if (_txtDollUnlockBtnLabel != null)
                _txtDollUnlockBtnLabel.text = d.unlocked ? "Follow" : "Unlock";
        }

        // =========================================================================
        // TAB 8: MOUNT SHOWCASE (32 Original 3D Mounts + Rider + Idle/Run + Hologram Stage)
        // =========================================================================
        private void BuildMountOverlay()
        {
            _mountOverlay = CreateRect("MountTabOverlay", transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Stretch(_mountOverlay, 0f, 0f, 0f, 0f);

            var leftPanel = CreateSlicedPanel("MountLeftPanel", _mountOverlay, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(76f, -20f), new Vector2(568f, 1036f), _spHexPanelBg, Color.white);
            var lpRt = leftPanel.GetComponent<RectTransform>();
            lpRt.pivot = new Vector2(0f, 1f);

            var lblTitle = CreateText("LblAllMounts", lpRt, $"All Mounts ({_mounts.Length})", 28, FontStyle.Normal, TextAnchor.MiddleCenter, Color.white);
            SetTopAnchored(lblTitle.rectTransform, 0f, -24f, 400f, 42f);

            // Toggle buttons for Idle/Move animation and Rider visibility
            var animBtnGo = CreateSlicedPanel("BtnToggleMountAnim", lpRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -72f), new Vector2(248f, 42f), _spCyanBtn, Color.white);
            animBtnGo.GetComponent<RectTransform>().pivot = new Vector2(0f, 1f);
            _txtMountAnimToggleLabel = CreateText("Lbl", animBtnGo.transform, "Anim: Idle", 19, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            Stretch(_txtMountAnimToggleLabel.rectTransform, 4f, 2f, -4f, -2f);
            animBtnGo.AddComponent<Button>().onClick.AddListener(() =>
            {
                _mountPlayRunAnim = !_mountPlayRunAnim;
                RefreshActivePanels();
            });

            var riderBtnGo = CreateSlicedPanel("BtnToggleMountRider", lpRt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -72f), new Vector2(248f, 42f), _spCyanBtn, Color.white);
            riderBtnGo.GetComponent<RectTransform>().pivot = new Vector2(1f, 1f);
            _txtMountRiderToggleLabel = CreateText("Lbl", riderBtnGo.transform, "Rider: ON", 19, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            Stretch(_txtMountRiderToggleLabel.rectTransform, 4f, 2f, -4f, -2f);
            riderBtnGo.AddComponent<Button>().onClick.AddListener(() =>
            {
                _mountShowRider = !_mountShowRider;
                RefreshActivePanels();
            });

            // Scrollable Viewport & Container for all 32 Mounts
            var scrollGo = new GameObject("MountScrollView");
            scrollGo.transform.SetParent(lpRt, false);
            var scrollRt = scrollGo.AddComponent<RectTransform>();
            scrollRt.anchorMin = new Vector2(0f, 0f);
            scrollRt.anchorMax = new Vector2(1f, 1f);
            scrollRt.offsetMin = new Vector2(16f, 76f);
            scrollRt.offsetMax = new Vector2(-16f, -124f);

            var scrollMaskImg = scrollGo.AddComponent<Image>();
            scrollMaskImg.color = Color.white;
            var scrollMask = scrollGo.AddComponent<Mask>();
            scrollMask.showMaskGraphic = false;

            var scrollRect = scrollGo.AddComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Elastic;
            scrollRect.elasticity = 0.1f;
            scrollRect.scrollSensitivity = 35f;
            scrollRect.viewport = scrollRt;

            var contentGo = new GameObject("MountContent");
            contentGo.transform.SetParent(scrollGo.transform, false);
            var contentRt = contentGo.AddComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0f, 1f);
            contentRt.anchoredPosition = Vector2.zero;

            _mountCellOutlines.Clear();
            for (int i = 0; i < _mounts.Length; i++)
                _mountCellOutlines.Add(null);

            string[] mountCategories = { "Legendary Mounts", "Flying Mounts", "Land Mounts", "Vehicle & Mecha" };
            float curY = -6f;

            foreach (var catName in mountCategories)
            {
                var indices = new List<int>();
                for (int i = 0; i < _mounts.Length; i++)
                {
                    if (string.Equals(_mounts[i].category, catName, StringComparison.OrdinalIgnoreCase))
                        indices.Add(i);
                }
                if (indices.Count == 0) continue;

                Color bannerCol;
                switch (catName)
                {
                    case "Legendary Mounts": bannerCol = new Color(0.48f, 0.26f, 0.05f, 0.90f); break;
                    case "Flying Mounts":    bannerCol = new Color(0.30f, 0.14f, 0.48f, 0.90f); break;
                    case "Vehicle & Mecha":  bannerCol = new Color(0.06f, 0.36f, 0.44f, 0.90f); break;
                    default:                 bannerCol = new Color(0.08f, 0.34f, 0.20f, 0.90f); break;
                }

                var bannerGo = CreatePanel($"Banner_{catName}", contentRt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, curY), new Vector2(-16f, 46f), bannerCol);
                bannerGo.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 1f);
                var lbl = CreateText("Lbl", bannerGo.transform, catName, 24, FontStyle.Normal, TextAnchor.MiddleCenter, Color.white);
                Stretch(lbl.rectTransform, 0f, 0f, 0f, 0f);

                curY -= (46f + 12f);

                for (int k = 0; k < indices.Count; k++)
                {
                    int idx = indices[k];
                    int col = k % 4;
                    int row = k / 4;
                    var m = _mounts[idx];

                    Color frameCol = m.quality >= 5
                        ? new Color(0.98f, 0.68f, 0.18f, 1f)
                        : (m.quality == 4
                            ? new Color(0.84f, 0.38f, 0.96f, 1f)
                            : (m.quality == 3 ? new Color(0.28f, 0.68f, 0.98f, 1f) : new Color(0.46f, 0.86f, 0.32f, 1f)));

                    Vector2 pos = new Vector2(18f + col * 128f, curY - row * 144f);
                    var cellGo = CreatePanel($"MountCell_{idx}", contentRt, new Vector2(0f, 1f), new Vector2(0f, 1f), pos, new Vector2(106f, 126f), frameCol);
                    cellGo.GetComponent<RectTransform>().pivot = new Vector2(0f, 1f);

                    var innerGo = CreatePanel("Inner", cellGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.10f, 0.15f, 0.22f, 1f));
                    Stretch(innerGo.GetComponent<RectTransform>(), 4f, 4f, -4f, -4f);

                    var iconGo = new GameObject("MountIcon");
                    iconGo.transform.SetParent(innerGo.transform, false);
                    Stretch(iconGo.AddComponent<RectTransform>(), 0f, 20f, 0f, 0f);
                    var iconImg = iconGo.AddComponent<Image>();
                    iconImg.sprite = _getSprite(m.iconKey) ?? _getSprite("mount_avatar_HT_ZQ_ZuoQiShanYang") ?? _getSprite("icon_jingling");
                    iconImg.preserveAspect = true;

                    var nameStrip = CreateText("NameLbl", innerGo.transform, m.name, 12, FontStyle.Bold, TextAnchor.LowerCenter, new Color(0.92f, 0.97f, 1f));
                    Stretch(nameStrip.rectTransform, 2f, 2f, -2f, -92f);

                    var selOutline = cellGo.AddComponent<Outline>();
                    selOutline.effectColor = new Color(0.42f, 0.98f, 1f, 1f);
                    selOutline.effectDistance = new Vector2(4f, -4f);
                    selOutline.enabled = (idx == _selectedMountIdx);
                    if (idx >= 0 && idx < _mountCellOutlines.Count)
                        _mountCellOutlines[idx] = selOutline;

                    cellGo.AddComponent<Button>().onClick.AddListener(() =>
                    {
                        _selectedMountIdx = Mathf.Clamp(idx, 0, _mounts.Length - 1);
                        RefreshActivePanels();
                    });
                }

                int totalRows = (indices.Count + 3) / 4;
                curY -= totalRows * 144f + 16f;
            }

            contentRt.sizeDelta = new Vector2(0f, Mathf.Abs(curY) + 20f);
            scrollRect.content = contentRt;

            var footerTxt = CreateText("Footer", lpRt, "Drag stage to rotate 3D Mount • Click Ride Now to equip.", 18, FontStyle.Normal, TextAnchor.MiddleLeft, new Color(0.82f, 0.94f, 1f));
            SetTopLeftAnchored(footerTxt.rectTransform, 20f, -962f, 528f, 44f);

            // Top Name Pill above 3D Mount
            var topPillGo = CreateSlicedPanel("MountTopNamePill", _mountOverlay, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(315f, -54f), new Vector2(330f, 64f), _spHexPanelBg, Color.white);
            topPillGo.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 1f);
            _txtMountTopName = CreateText("TxtMountName", topPillGo.transform, "Gogoat", 22, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(1f, 0.92f, 0.38f));
            Stretch(_txtMountTopName.rectTransform, 10f, 4f, -10f, -4f);

            // Floating Info Box above 3D Mount
            var speechGo = CreateSlicedPanel("MountSpeechBox", _mountOverlay, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(315f, -128f), new Vector2(480f, 152f), _spHexPanelBg, new Color(1f, 1f, 1f, 0.92f));
            speechGo.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 1f);
            _txtMountSpeechDesc = CreateText("TxtDesc", speechGo.transform, "", 18, FontStyle.Normal, TextAnchor.MiddleCenter, Color.white);
            _txtMountSpeechDesc.lineSpacing = 1.18f;
            Stretch(_txtMountSpeechDesc.rectTransform, 16f, 10f, -16f, -10f);

            // Bottom Speed Info + Yellow Ride Button below 3D Pedestal
            _txtMountSpeedSource = CreateText("TxtMountSpeed", _mountOverlay, "Speed +30%", 20, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.36f, 0.96f, 1f));
            SetBottomCentered(_txtMountSpeedSource.rectTransform, 315f, 162f, 640f, 48f);

            var rideBtnGo = CreateSlicedPanel("BtnRideMount", _mountOverlay, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(315f, 66f), new Vector2(204f, 84f), _spYellowBtn, Color.white);
            rideBtnGo.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 0f);
            _txtMountRideBtnLabel = CreateText("Lbl", rideBtnGo.transform, "Ride Now", 23, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.52f, 0.34f, 0.08f));
            Stretch(_txtMountRideBtnLabel.rectTransform, 6f, 6f, -6f, -6f);
            rideBtnGo.AddComponent<Button>().onClick.AddListener(() =>
            {
                _selectedMountIdx = Mathf.Clamp(_selectedMountIdx, 0, _mounts.Length - 1);
                var m = _mounts[_selectedMountIdx];
                if (_equippedMountIdx == _selectedMountIdx)
                {
                    // Dismount: return trainer to normal standing pose
                    _equippedMountIdx = -1;
                    _mountShowRider = false;
                    if (_stage3D != null && _stage3D.CharacterManager != null)
                        _stage3D.CharacterManager.ClearEquippedMount();
                    if (_hud != null)
                        _hud.DismountOnMap();
                    ShowProfileToast($"Dismounted {m.name}! Trainer returned to standing pose.");
                }
                else
                {
                    // Mount: equip mount and show 3D trainer seated on mount with riding animation
                    _equippedMountIdx = _selectedMountIdx;
                    _mountShowRider = true;
                    if (_stage3D != null && _stage3D.CharacterManager != null)
                    {
                        _stage3D.CharacterManager.SetEquippedMount(
                            m.modelId, m.idleClip, m.runClip, m.riderIdleClip, m.riderRunClip,
                            m.yawOffset, m.posedSpan, m.posedMinY);
                    }
                    if (_hud != null)
                        _hud.EquipMountOnMap(
                            m.modelId, m.idleClip, m.runClip, m.riderIdleClip, m.riderRunClip,
                            m.yawOffset, m.posedSpan, m.posedMinY, m.speedPct, m.iconKey);
                    ShowProfileToast($"Mounted {m.name}! Movement Speed +{m.speedPct}%!");
                }
                RefreshActivePanels();
            });
        }

        private void RefreshMountValues()
        {
            if (_mounts == null || _mounts.Length == 0) return;
            _selectedMountIdx = Mathf.Clamp(_selectedMountIdx, 0, _mounts.Length - 1);
            var m = _mounts[_selectedMountIdx];

            for (int i = 0; i < _mountCellOutlines.Count; i++)
            {
                if (_mountCellOutlines[i] != null)
                    _mountCellOutlines[i].enabled = (i == _selectedMountIdx);
            }

            if (_txtMountTopName != null)
                _txtMountTopName.text = $"{m.name}  ({new string('★', Mathf.Clamp(m.quality, 1, 5))})";
            if (_txtMountSpeechDesc != null)
            {
                string clipActive = _mountPlayRunAnim ? m.runClip : m.idleClip;
                _txtMountSpeechDesc.text = $"{m.description}\n<color=#4CE6FF>{m.sourceDesc} • Clip: {clipActive}</color>";
            }
            if (_txtMountSpeedSource != null)
                _txtMountSpeedSource.text = $"Movement Speed +{m.speedPct}%  •  Model: {m.modelId}";
            if (_txtMountRideBtnLabel != null)
                _txtMountRideBtnLabel.text = (_equippedMountIdx == _selectedMountIdx) ? "Mounted" : "Ride Now";
            if (_txtMountAnimToggleLabel != null)
                _txtMountAnimToggleLabel.text = _mountPlayRunAnim ? "Anim: Move" : "Anim: Idle";
            if (_txtMountRiderToggleLabel != null)
                _txtMountRiderToggleLabel.text = _mountShowRider ? "Rider: ON" : "Rider: OFF";
        }

        // =========================================================================
        // TAB 5: TECH ("Guild Tech" Right Hex Panel + 4 Skill Rows + "Learn" Button)
        // =========================================================================
        private void BuildTechPanel()
        {
            _techRightPanel = CreateRightHexFrame("GuildTechPanel", "Guild\nTech");

            _techRowOutlines.Clear();
            _techLvTexts.Clear();
            _techStatTexts.Clear();

            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                var tc = _techs[i];
                var rowGo = CreatePanel($"TechRow_{i}", _techRightPanel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -108f - i * 144f), new Vector2(358f, 132f), new Color(0.03f, 0.14f, 0.24f, 0.94f));
                rowGo.GetComponent<RectTransform>().pivot = new Vector2(0f, 1f);

                var ol = rowGo.AddComponent<Outline>();
                ol.effectColor = new Color(0.35f, 0.94f, 1f, 1f);
                ol.effectDistance = new Vector2(2.2f, -2.2f);
                ol.enabled = (i == 0);
                _techRowOutlines.Add(ol);

                // Purple-framed skill icon on left of row
                var iconFrame = CreatePanel("IconFrame", rowGo.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(96f, 96f), new Color(0.68f, 0.28f, 0.88f, 1f));
                iconFrame.GetComponent<RectTransform>().pivot = new Vector2(0f, 0.5f);
                var iconGo = new GameObject("Icon");
                iconGo.transform.SetParent(iconFrame.transform, false);
                Stretch(iconGo.AddComponent<RectTransform>(), 4f, 4f, -4f, -4f);
                var iconImg = iconGo.AddComponent<Image>();
                iconImg.sprite = _getSprite(tc.iconKey) ?? _getSprite("icon_jinengshengji");
                iconImg.preserveAspect = true;

                var nmTxt = CreateText("TxtTechName", rowGo.transform, tc.name, 20, FontStyle.Normal, TextAnchor.UpperLeft, Color.white);
                SetTopLeftAnchored(nmTxt.rectTransform, 118f, -18f, 190f, 34f);

                var lvTxt = CreateText("TxtTechLv", rowGo.transform, tc.level.ToString(), 22, FontStyle.Bold, TextAnchor.UpperRight, Color.white);
                SetTopLeftAnchored(lvTxt.rectTransform, 286f, -18f, 56f, 34f);
                _techLvTexts.Add(lvTxt);

                var stTxt = CreateText("TxtTechStat", rowGo.transform, $"{tc.statLabel}: +{tc.level * tc.bonusPctPerLv}%", 18, FontStyle.Normal, TextAnchor.LowerLeft, new Color(0.45f, 0.98f, 0.48f));
                SetTopLeftAnchored(stTxt.rectTransform, 118f, -72f, 224f, 36f);
                _techStatTexts.Add(stTxt);

                rowGo.AddComponent<Button>().onClick.AddListener(() =>
                {
                    _selectedTechIdx = idx;
                    RefreshTechValues();
                });
            }

            // Bottom Cyan "Learn" Button
            var learnBtnGo = CreateSlicedPanel("BtnLearnTech", _techRightPanel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 38f), new Vector2(168f, 76f), _spCyanBtn, Color.white);
            learnBtnGo.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 0f);
            var learnLbl = CreateText("Lbl", learnBtnGo.transform, "Learn", 22, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            Stretch(learnLbl.rectTransform, 4f, 4f, -4f, -4f);
            learnBtnGo.AddComponent<Button>().onClick.AddListener(() =>
            {
                var tc = _techs[_selectedTechIdx];
                tc.level++;
                RefreshTechValues();
                ShowProfileToast($"Learned {tc.name} Lv.{tc.level}! ({tc.statLabel}: +{tc.level * tc.bonusPctPerLv}%)");
            });
        }

        private void RefreshTechValues()
        {
            for (int i = 0; i < _techRowOutlines.Count; i++)
            {
                if (_techRowOutlines[i] != null)
                    _techRowOutlines[i].enabled = (i == _selectedTechIdx);
                var tc = _techs[i];
                if (i < _techLvTexts.Count && _techLvTexts[i] != null)
                    _techLvTexts[i].text = tc.level.ToString();
                if (i < _techStatTexts.Count && _techStatTexts[i] != null)
                    _techStatTexts[i].text = $"{tc.statLabel}: +{tc.level * tc.bonusPctPerLv}%";
            }
        }

        // =========================================================================
        // TAB 6: SYSTEM (Centered Large Hex Modal with 4 Blue Cards + Copy Account ID)
        // =========================================================================
        private void BuildSystemModal()
        {
            var sysGo = CreateSlicedPanel("SystemCenterModal", transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-42f, -12f), new Vector2(1260f, 940f), _spHexPanelBg, Color.white);
            _systemCenterModal = sysGo.GetComponent<RectTransform>();
            _systemCenterModal.pivot = new Vector2(0.5f, 0.5f);

            // Top Notch Header "System"
            var notchGo = new GameObject("HeaderNotch");
            notchGo.transform.SetParent(_systemCenterModal, false);
            var nRt = notchGo.AddComponent<RectTransform>();
            nRt.anchorMin = new Vector2(0.5f, 1f);
            nRt.anchorMax = new Vector2(0.5f, 1f);
            nRt.pivot = new Vector2(0.5f, 1f);
            nRt.anchoredPosition = new Vector2(0f, -8f);
            nRt.sizeDelta = new Vector2(360f, 64f);
            notchGo.AddComponent<Image>().sprite = _spHexHeaderNotch;
            var hdrTxt = CreateText("TxtHdr", notchGo.transform, "System", 24, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            Stretch(hdrTxt.rectTransform, 0f, 0f, 0f, 0f);

            // System Modal's own Top-Right Cyan "X" Close Button
            var sysCloseGo = new GameObject("BtnSystemCloseX");
            sysCloseGo.transform.SetParent(_systemCenterModal, false);
            var scRt = sysCloseGo.AddComponent<RectTransform>();
            scRt.anchorMin = new Vector2(1f, 1f);
            scRt.anchorMax = new Vector2(1f, 1f);
            scRt.pivot = new Vector2(1f, 1f);
            scRt.anchoredPosition = new Vector2(6f, 22f);
            scRt.sizeDelta = new Vector2(88f, 92f);
            sysCloseGo.AddComponent<Image>().sprite = _spCyanCloseBtn;
            sysCloseGo.AddComponent<Button>().onClick.AddListener(() =>
            {
                SwitchTab(ProfileTab.Overview, false);
            });

            // Inner Dark Workspace Area
            var innerArea = CreatePanel("InnerWorkspace", _systemCenterModal, new Vector2(0f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero, new Color(0.02f, 0.08f, 0.14f, 0.86f));
            Stretch(innerArea.GetComponent<RectTransform>(), 38f, 94f, -38f, -108f);

            // 4 Big Blue Square Cards with Golden Icons (Settings, Notification Setting, Adaptive Bangs, Code)
            (string title, string iconSymbol, int fontSize, Action action)[] cards =
            {
                ("Settings",             "⚙",  86, () => OpenSystemSubPopup("SETTINGS — GAME, AUDIO & MAP TELEPORT", "• Background Music (BGM): ON (100%)\n• Sound Effects (SFX): ON (100%)\n• High Frame Rate (60 FPS): ENABLED\n• Use the quick teleport buttons below to switch between Neo Town (Research Lab) and Hector City (Center City).")),
                ("Notification\nSetting","📢", 78, () => OpenSystemSubPopup("NOTIFICATION SETTING", "• 12:00 & 18:00 Stamina Feast Reminder: ON\n• World Boss & Monster Riot Alert: ON\n• Champions League Defense Notice: ON\n• Guild War & Auction Push Notification: ON")),
                ("Adaptive Bangs",       "📱", 78, () => OpenSystemSubPopup("ADAPTIVE BANGS (FULL-SCREEN NOTCH ADAPTATION)", "• Screen Safe Area Adaptation: AUTO (16:9 / 19.5:9 / 20:9)\n• Left & Right UI Margin Offset: 0 px\n• Android & PC Fullscreen Scaling: Match Width/Height (0.5)")),
                ("Code",                 "🎁", 82, () =>
                {
                    if (_hud != null) _hud.AddDiamondsAndGold(500, 50000);
                    ShowProfileToast("Redeemed Gift Code 'POKEMASTER2026': +500 Diamonds & +50,000 Gold!");
                }),
            };

            for (int i = 0; i < cards.Length; i++)
            {
                var c = cards[i];
                var cardGo = CreateSlicedPanel($"SystemCard_{i}", innerArea.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f + i * 288f, -24f), new Vector2(264f, 310f), _spBlueSquareCard, Color.white);
                cardGo.GetComponent<RectTransform>().pivot = new Vector2(0f, 1f);

                var icTxt = CreateText("GoldIcon", cardGo.transform, c.iconSymbol, c.fontSize, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(1f, 0.82f, 0.24f));
                SetTopAnchored(icTxt.rectTransform, 0f, -34f, 200f, 150f);

                var lblTxt = CreateText("CardTitle", cardGo.transform, c.title, i == 3 ? 30 : (i == 0 ? 24 : 18), FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
                SetBottomCentered(lblTxt.rectTransform, 0f, 24f, 240f, 64f);

                cardGo.AddComponent<Button>().onClick.AddListener(() => c.action?.Invoke());
            }

            // Bottom Account ID "v2jodo#73112669" + Yellow "Copy" Button
            var txtAccId = CreateText("TxtAccountId", _systemCenterModal, _accountCode, 26, FontStyle.Bold, TextAnchor.MiddleRight, Color.white);
            SetBottomCentered(txtAccId.rectTransform, -45f, 24f, 340f, 52f);

            var copyBtnGo = CreateSlicedPanel("BtnCopyAccountId", _systemCenterModal, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(215f, 18f), new Vector2(132f, 64f), _spYellowBtn, Color.white);
            copyBtnGo.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 0f);
            var copyLbl = CreateText("Lbl", copyBtnGo.transform, "Copy", 23, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.52f, 0.34f, 0.08f));
            Stretch(copyLbl.rectTransform, 4f, 4f, -4f, -4f);
            copyBtnGo.AddComponent<Button>().onClick.AddListener(() =>
            {
                GUIUtility.systemCopyBuffer = _accountCode;
                ShowProfileToast($"Copied Account ID '{_accountCode}' to clipboard!");
            });

            // Sub-Popup inside System Modal
            _systemSubPopup = CreateSlicedPanel("SystemSubPopup", _systemCenterModal, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -120f), new Vector2(960f, 380f), _spHexPanelBg, Color.white);
            _systemSubPopup.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 0.5f);

            _txtSystemSubTitle = CreateText("SubTitle", _systemSubPopup.transform, "SETTINGS", 24, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(1f, 0.88f, 0.32f));
            SetTopAnchored(_txtSystemSubTitle.rectTransform, 0f, -18f, 860f, 40f);

            _txtSystemSubBody = CreateText("SubBody", _systemSubPopup.transform, "", 20, FontStyle.Normal, TextAnchor.UpperLeft, Color.white);
            _txtSystemSubBody.lineSpacing = 1.28f;
            Stretch(_txtSystemSubBody.rectTransform, 36f, 92f, -36f, -72f);

            CreateActionButton("BtnTeleportLab", _systemSubPopup.transform, "Teleport: Research Lab (201)", new Vector2(40f, 22f), new Vector2(280f, 54f), _spCyanBtn, () =>
            {
                PokeMaster.Map.MapSceneLoader.LoadMap("ResearchLab");
            });
            CreateActionButton("BtnTeleportCity", _systemSubPopup.transform, "Teleport: Center City (202)", new Vector2(340f, 22f), new Vector2(280f, 54f), _spCyanBtn, () =>
            {
                PokeMaster.Map.MapSceneLoader.LoadMap("CenterCity");
            });
            CreateActionButton("BtnCloseSub", _systemSubPopup.transform, "OK / Close", new Vector2(720f, 22f), new Vector2(200f, 54f), _spYellowBtn, () =>
            {
                _systemSubPopup.SetActive(false);
            });

            _systemSubPopup.SetActive(false);
        }

        private void OpenSystemSubPopup(string title, string body)
        {
            if (_systemSubPopup == null) return;
            _txtSystemSubTitle.text = title;
            _txtSystemSubBody.text = body;
            _systemSubPopup.SetActive(true);
        }

        // =========================================================================
        // TAB 7: MASTER ("Overall Preview" M. 0 Right Hex Panel)
        // =========================================================================
        private void BuildMasterPanel()
        {
            _masterRightPanel = CreateRightHexFrame("MasterRightPanel", "Overall\nPreview");

            var innerBox = CreatePanel("InnerBox", _masterRightPanel, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -148f), new Vector2(-32f, 515f), new Color(0.02f, 0.08f, 0.15f, 0.72f));
            innerBox.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 1f);

            _txtMasterLevel = CreateText("TxtMasterLv", _masterRightPanel, $"M. {_masterLevel}", 28, FontStyle.Normal, TextAnchor.MiddleCenter, Color.white);
            SetTopAnchored(_txtMasterLevel.rectTransform, 0f, -92f, 320f, 44f);

            var lblNext = CreateText("LblNext", innerBox.transform, "NEXT", 24, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white);
            SetTopLeftAnchored(lblNext.rectTransform, 18f, -18f, 160f, 36f);

            var nextBox = CreatePanel("NextUpgradeBox", innerBox.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -66f), new Vector2(334f, 44f), new Color(0.04f, 0.14f, 0.24f, 0.96f));
            nextBox.GetComponent<RectTransform>().pivot = new Vector2(0f, 1f);
            AddCyanOutline(nextBox, new Color(0.28f, 0.82f, 0.96f, 0.85f), 1.5f);
            var txtReachMax = CreateText("TxtReachMax", nextBox.transform, "Reach the max level to upgrade", 18, FontStyle.Normal, TextAnchor.MiddleCenter, Color.white);
            Stretch(txtReachMax.rectTransform, 6f, 2f, -6f, -2f);

            var lblStatNames = CreateText("LblMasterStats", innerBox.transform, "<size=25>HP</size>\nP. ATK\nP. DEF\nSP. ATK\nSP. DEF\nSpeed:", 20, FontStyle.Bold, TextAnchor.UpperLeft, Color.white);
            lblStatNames.lineSpacing = 1.62f;
            SetTopLeftAnchored(lblStatNames.rectTransform, 26f, -142f, 160f, 340f);

            _txtMasterStatsCol = CreateText("TxtMasterVals", innerBox.transform, "0\n0\n0\n0\n0\n0", 22, FontStyle.Bold, TextAnchor.UpperLeft, Color.white);
            _txtMasterStatsCol.lineSpacing = 1.52f;
            SetTopLeftAnchored(_txtMasterStatsCol.rectTransform, 166f, -142f, 140f, 340f);

            var tipTxt = CreateText("TxtMasterTip", _masterRightPanel, "Tip: After players reach the max level, PVE EXP will be used to upgrade master's level.", 18, FontStyle.Normal, TextAnchor.UpperLeft, Color.white);
            tipTxt.lineSpacing = 1.18f;
            SetTopLeftAnchored(tipTxt.rectTransform, 16f, -686f, 366f, 90f);
        }

        // =========================================================================
        // RENAME POPUP & TOAST BAR
        // =========================================================================
        private void BuildRenamePopup()
        {
            _renamePopup = CreateSlicedPanel("RenameModalPopup", transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(620f, 300f), _spHexPanelBg, Color.white);
            _renamePopup.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 0.5f);

            var title = CreateText("Title", _renamePopup.transform, "CHANGE TRAINER NAME", 24, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(1f, 0.88f, 0.32f));
            SetTopAnchored(title.rectTransform, 0f, -20f, 540f, 40f);

            var inputBg = CreatePanel("InputBox", _renamePopup.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 15f), new Vector2(460f, 62f), new Color(0.03f, 0.09f, 0.16f, 0.98f));
            inputBg.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 0.5f);
            AddCyanOutline(inputBg, new Color(0.28f, 0.82f, 0.96f, 0.9f), 1.5f);

            var inputTxt = CreateText("InputText", inputBg.transform, _trainerName, 26, FontStyle.Normal, TextAnchor.MiddleCenter, Color.white);
            Stretch(inputTxt.rectTransform, 14f, 4f, -14f, -4f);

            _renameInput = inputBg.AddComponent<InputField>();
            _renameInput.textComponent = inputTxt;
            _renameInput.text = _trainerName;
            _renameInput.characterLimit = 14;

            CreateActionButton("BtnConfirmName", _renamePopup.transform, "Confirm", new Vector2(95f, 24f), new Vector2(190f, 54f), _spYellowBtn, () =>
            {
                if (!string.IsNullOrWhiteSpace(_renameInput.text))
                {
                    _trainerName = _renameInput.text.Trim();
                    AuthenticGameDataManager.Player.trainerName = _trainerName;
                    AuthenticGameDataManager.NotifyPlayerStateChanged();
                    GameServerClient.Instance?.SyncPlayerToServer();
                    RefreshOverviewValues();
                    ShowProfileToast($"Trainer name changed to '{_trainerName}'!");
                }
                _renamePopup.SetActive(false);
            });

            CreateActionButton("BtnCancelName", _renamePopup.transform, "Cancel", new Vector2(335f, 24f), new Vector2(190f, 54f), _spCyanBtn, () =>
            {
                _renamePopup.SetActive(false);
            });

            _renamePopup.SetActive(false);
        }

        private void BuildToastBar()
        {
            var toastBg = CreateSlicedPanel("ProfileToastBanner", transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(880f, 50f), _spHexPanelBg, Color.white);
            toastBg.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 0f);

            _profileToastText = CreateText("TxtProfileToast", toastBg.transform, "", 20, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.45f, 1f, 0.62f));
            Stretch(_profileToastText.rectTransform, 16f, 2f, -16f, -2f);
            toastBg.SetActive(false);
        }

        // =========================================================================
        // UI HELPERS
        // =========================================================================
        private RectTransform CreateRightHexFrame(string name, string notchTitle)
        {
            var panelGo = CreateSlicedPanel(name, transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-124f, -160f), new Vector2(398f, 864f), _spHexPanelBg, Color.white);
            var rt = panelGo.GetComponent<RectTransform>();
            rt.pivot = new Vector2(1f, 1f);

            var notchGo = new GameObject("HeaderNotch");
            notchGo.transform.SetParent(rt, false);
            var nRt = notchGo.AddComponent<RectTransform>();
            nRt.anchorMin = new Vector2(0.5f, 1f);
            nRt.anchorMax = new Vector2(0.5f, 1f);
            nRt.pivot = new Vector2(0.5f, 1f);
            nRt.anchoredPosition = new Vector2(0f, -6f);
            nRt.sizeDelta = new Vector2(260f, 58f);
            notchGo.AddComponent<Image>().sprite = _spHexHeaderNotch;

            var hdrTxt = CreateText("TxtHeader", notchGo.transform, notchTitle, 17, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            Stretch(hdrTxt.rectTransform, 0f, 0f, 0f, 0f);
            return rt;
        }

        private Button CreateActionButton(string name, Transform parent, string label, Vector2 bottomLeftPos, Vector2 size, Sprite bgSprite, Action onClick)
        {
            var go = CreateSlicedPanel(name, parent, new Vector2(0f, 0f), new Vector2(0f, 0f), bottomLeftPos, size, bgSprite, Color.white);
            go.GetComponent<RectTransform>().pivot = new Vector2(0f, 0f);
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());
            var txt = CreateText("Lbl", go.transform, label, 19, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            Stretch(txt.rectTransform, 6f, 2f, -6f, -2f);
            return btn;
        }

        private static GameObject CreateSlicedPanel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 size, Sprite sprite, Color color)
        {
            var go = CreatePanel(name, parent, anchorMin, anchorMax, anchoredPos, size, color);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            return go;
        }

        private static RectTransform CreateRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            return rt;
        }

        private static GameObject CreatePanel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 size, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(anchorMax.x, anchorMax.y);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.color = color;
            return go;
        }

        private Text CreateText(string name, Transform parent, string content, int fontSize, FontStyle style, TextAnchor align, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            var txt = go.AddComponent<Text>();
            txt.font = _font;
            txt.text = content;
            txt.fontSize = fontSize;
            txt.fontStyle = style;
            txt.alignment = align;
            txt.color = color;
            txt.supportRichText = true;
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
            sh.effectDistance = new Vector2(1.2f, -1.2f);
            return txt;
        }

        private static void SetTopLeftAnchored(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        private static void SetTopAnchored(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        private static void SetBottomCentered(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        private static void AddCyanOutline(GameObject go, Color color, float dist)
        {
            var ol = go.AddComponent<Outline>();
            ol.effectColor = color;
            ol.effectDistance = new Vector2(dist, -dist);
        }

        private static void Stretch(RectTransform rt, float left, float bottom, float right, float top)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(right, top);
        }
    }
}
