using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace PokeMaster.Data
{
    #region JSON DTOs (100% Authentic Pokedaichien Schemas)

    [Serializable]
    public class AtlasEntryDto
    {
        public string key;
        public bool isBanner;
        public int a;
        public int x;
        public int y;
        public int w;
        public int h;
    }

    [Serializable]
    public class AtlasManifestDto
    {
        public int iconSheetCount;
        public int bannerSheetCount;
        public AtlasEntryDto[] entries;
    }

    [Serializable]
    public class AuthenticTitleDto
    {
        public int id;
        public string name;
        public string desc;
        public string bannerKey;
        public int timeLimit;
        public int zhanli;
        public int upHp;
        public int upAtk;
        public int upDef;
        public int upSpatk;
        public int upSpdef;
        public int upSpd;
        public float perHp;
        public float perAtk;
        public float perDef;
        public float perSpatk;
        public float perSpdef;
        public float perSpd;
    }

    [Serializable]
    public class TechTreeDto
    {
        public int id;
        public string name;
        public int primaryBranch;
        public string iconKey;
    }

    [Serializable]
    public class TechNodeDto
    {
        public int id;
        public int branch;
        public int stage;
        public string name;
        public string desc;
        public string iconKey;
        public int maxRank;
        public int preId;
        public int preRank;
        public int maxCost;
        public string propName;
        public int maxVal;
    }

    [Serializable]
    public class TrainerMedalDto
    {
        public int id;
        public string name;
        public string desc;
        public int rarity;
        public string iconKey;
        public int shardId;
        public int attrExt;
        public int skillExt;
    }

    [Serializable]
    public class MasterLevelDto
    {
        public int id;
        public int exp;
        public int rewardId;
        public int rewardNum;
        public int hp;
        public int patk;
        public int satk;
        public int pdef;
        public int sdef;
        public int spd;
    }

    [Serializable]
    public class CharacterExtraDbDto
    {
        public AuthenticTitleDto[] titles;
        public TechTreeDto[] techTrees;
        public TechNodeDto[] techNodes;
        public TrainerMedalDto[] medals;
        public MasterLevelDto[] masterLevels;
    }

    [Serializable]
    public class StickerShardItemDto
    {
        public int id;
        public string category; // ba_chu, manh_thuong, cong_huong, cu_dai_hoa
        public string name;
        public string shortName;
        public string desc;
        public int quality;
        public string rarity;
        public int needShards;
        public int exchangeRate;
        public string[] elements;
        public string iconKey;
    }

    [Serializable]
    public class StickersDbDto
    {
        public StickerShardItemDto[] items;
    }

    [Serializable]
    public class BagItemDto
    {
        public string uid;
        public int id;
        public string bagTab; // Item, Gift, Hidden Skill Machine, Other
        public string category;
        public string name;
        public string desc;
        public int quality;
        public int maxStack;
        public string usageType;
        public int attr1;
        public string iconKey;
    }

    [Serializable]
    public class ChestDropItemDto
    {
        public int itemId;
        public string name;
        public int count;
        public int weight;
    }

    [Serializable]
    public class ChestPoolDto
    {
        public int id;
        public int itemCount;
        public ChestDropItemDto[] drops;
    }

    [Serializable]
    public class BagDbDto
    {
        public BagItemDto[] items;
        public ChestPoolDto[] chests;
    }

    [Serializable]
    public class MizhuanSkillDto
    {
        public int id;
        public string name;
        public string desc;
        public int quality;
        public string romaLabel;
        public string tierGroup;
        public int skillId;
        public string iconKey;
    }

    [Serializable]
    public class ProTierDto
    {
        public int rank;
        public int texingId;
        public string name;
        public string desc;
        public int quality;
        public float zhanLiExt;
    }

    [Serializable]
    public class ProFamilyDto
    {
        public int id;
        public bool isDream;
        public string name;
        public string note;
        public string rangeLabel;
        public string iconKey;
        public ProTierDto[] tiers;
    }

    [Serializable]
    public class NatureDto
    {
        public int id;
        public string name;
        public float atk;
        public float def;
        public float spatk;
        public float spdef;
        public float spd;
    }

    [Serializable]
    public class EquipItemDto
    {
        public string id;
        public int rawId;
        public string cat;
        public string catLabel;
        public string sub;
        public string name;
        public int quality;
        public int reqLv;
        public string desc;
        public string iconKey;
    }

    [Serializable]
    public class PetMoveSlotDto
    {
        public int slot;
        public int skillId;
        public string name;
        public string element;
        public string skillType;
        public int power;
        public int unlockAffinity;
        public string desc;
        public string iconKey;
    }

    [Serializable]
    public class PetSkillSetDto
    {
        public int petId;
        public string name;
        public string rarity;
        public int esSkillCount;
        public string iconKey;
        public PetMoveSlotDto[] moves;
    }

    [Serializable]
    public class SkillsProDbDto
    {
        public MizhuanSkillDto[] mizhuan;
        public ProFamilyDto[] proFamilies;
        public NatureDto[] natures;
        public EquipItemDto[] equips;
        public PetSkillSetDto[] petSkills;
    }

    [Serializable]
    public class StoryChapterDto
    {
        public int id;
        public int chapterNum;
        public string name;
        public string zone;
        public int unlockLevel;
        public int totalStages;
        public int normalCount;
        public int eliteCount;
        public int masterCount;
        public int rewardRmb;
        public string rewardPetName;
    }

    [Serializable]
    public class LegendTripDto
    {
        public int id;
        public int chapterNum;
        public string name;
        public string desc;
    }

    [Serializable]
    public class LegendBossDto
    {
        public int id;
        public string name;
        public string iconKey;
        public string rewardSummary;
    }

    [Serializable]
    public class StoryQuestDto
    {
        public int id;
        public string questType; // Main, Branch, Daily, Loop
        public string questName;
        public int chapterNum;
        public int requireLevel;
        public string questDesc;
        public string goalDesc;
        public int startMapId;
        public int startNpcId;
        public string startNpcName;
        public int endNpcId;
        public string endNpcName;
        public string npcAcceptLine;
        public string playerAcceptLine;
        public string npcFinishLine;
        public string unfinishedLine;
        public int exp;
        public int gold;
        public int rmb;
        public string rewardSummary;
    }

    [Serializable]
    public class AchievementDto
    {
        public int id;
        public string type;
        public string subClass;
        public string name;
        public string desc;
        public string progress;
        public int gold;
        public int rmb;
    }

    [Serializable]
    public class CityNpcDto
    {
        public int id;
        public string name;
        public string defaultDialogue;
        public string city;
        public string meshName;
        public string iconKey;
        public int[] questIds;
    }

    [Serializable]
    public class StoryQuestsDbDto
    {
        public StoryChapterDto[] chapters;
        public LegendTripDto[] legendTrips;
        public LegendBossDto[] legendBosses;
        public StoryQuestDto[] quests;
        public AchievementDto[] achievements;
        public CityNpcDto[] npcs;
    }

    [Serializable]
    public class RankingCfgDto { public int id; public string type; public string cls; public string unit; public int cross; }
    [Serializable]
    public class RechargeCfgDto { public int id; public string type; public int gain; public int extra; public string price; public string desc; public string extraDesc; public string iconKey; }
    [Serializable]
    public class VipCfgDto { public int id; public int rmb; public int sweep; public int zhaocai; public int vitBuy; public int pvpMax; public int skillMax; }
    [Serializable]
    public class VipPackDto { public int id; public int vip; public int price; public int orig; public string desc; public string iconKey; }
    [Serializable]
    public class CheckinMonthDto { public int id; public int itemId; public string name; public int num; public int vipDouble; public string iconKey; }
    [Serializable]
    public class Checkin7RewardDto { public string name; public int num; public string iconKey; }
    [Serializable]
    public class Checkin7DayDto { public int day; public Checkin7RewardDto[] rewards; }
    [Serializable]
    public class AuctionLotDto { public int id; public int itemId; public string name; public string desc; public int num; public int price; public int step; public int lv; public string iconKey; }
    [Serializable]
    public class GrowthFundTierDto { public int id; public int lv; public int diamond; }
    [Serializable]
    public class WheelSlotDto { public int id; public string name; public int num; public int weight; public int big; public string iconKey; }
    [Serializable]
    public class LabaSlotDto { public int id; public string name; public int num; public int w; public string iconKey; }
    [Serializable]
    public class GoldfishTierDto { public int id; public int cost; public int @float; }
    [Serializable]
    public class LilyAiTierDto { public int id; public string price; public int lv; public string name; public int num; public string iconKey; }
    [Serializable]
    public class FlashExchangeDto { public int id; public string name; public int diamond; public int flashCoin; public string iconKey; }
    [Serializable]
    public class LotteryTypeDto { public int id; public string name; public int coin; public int diamond; public string desc; }
    [Serializable]
    public class LotteryDropDto { public string name; public int num; public int w; public string iconKey; }
    [Serializable]
    public class ShopTypeCfgDto { public int id; public string type; public string tip; }
    [Serializable]
    public class ShopGoodDto { public int id; public int itemId; public string name; public int coin; public int rmb; public int pvp; public int guild; public string iconKey; }
    [Serializable]
    public class MailCfgDto { public int rewardExp; public int id; public string title; public string sender; public string content; public string attSummary; public int rewardDiamonds; public int rewardGold; public string serverId; public int rewardPetId; public string rewardPetName; }
    [Serializable]
    public class EventCfgDto { public string serverId; public int id; public string name; public string desc; public string type; public string bannerType; public int rewardDiamonds; public int rewardGold; public int rewardStamina; public string rewardItemName; public int rewardItemCount; public string startTime; public string endTime; public bool isActive; }
    [Serializable]
    public class ActionCfgDto { public int id; public string name; public string desc; }
    [Serializable]
    public class CultivationCfgDto { public int id; public string title; public string sub; public string func; }
    [Serializable]
    public class GymSkillCfgDto { public int id; public int skillId; public int rank; public int hp; public int atk; public int def; public int spatk; public int spdef; public int spd; public int coin; }
    [Serializable]
    public class ChampAwardDto { public int id; public int rank; public string desc; }
    [Serializable]
    public class ExchangeFormulaDto { public int id; public string name; public string desc; }

    [Serializable]
    public class MenuDbDto
    {
        public RankingCfgDto[] rankings;
        public RechargeCfgDto[] recharges;
        public VipCfgDto[] vips;
        public VipPackDto[] vipPacks;
        public CheckinMonthDto[] checkinMonth;
        public Checkin7DayDto[] checkin7Day;
        public AuctionLotDto[] auctions;
        public GrowthFundTierDto[] growthFund;
        public WheelSlotDto[] wheelPool;
        public LabaSlotDto[] labaPool;
        public GoldfishTierDto[] goldfish;
        public LilyAiTierDto[] lilyai;
        public FlashExchangeDto[] flashList;
        public LotteryTypeDto[] lotteryTypes;
        public LotteryDropDto[] lotteryNormal;
        public LotteryDropDto[] lotteryAdv;
        public ShopTypeCfgDto[] shops;
        public ShopGoodDto[] shopGoods;
        public MailCfgDto[] mails;
        public EventCfgDto[] events;
        public ActionCfgDto[] actions;
        public CultivationCfgDto[] cultivations;
        public GymSkillCfgDto[] gymSkills;
        public ChampAwardDto[] champAwards;
        public ExchangeFormulaDto[] exchanges;
    }

    #endregion

    #region Live Player & Server Synced Models

    [Serializable]
    public class OwnedMonsterSlot
    {
        public int petId;
        public string name;
        public string rarity;
        public string iconKey;
        public int level = 30;
        public int stars = 5;
        public int natureId = 1004; // Adamant / Timid
        public string equippedItemId = "";
        public int esotericSkillId;
        public int proFamilyId;
        public int proRank = 1;
        public int baseHp = 110;
        public int baseAtk = 125;
        public int baseDef = 95;
        public int baseSpatk = 120;
        public int baseSpdef = 95;
        public int baseSpd = 115;
    }

    [Serializable]
    public class LiveAnnouncementDto
    {
        public string _id;
        public string title;
        public string content;
        public string priority;
        public bool active;
        public string updatedAt;
    }

    [Serializable]
    public class LiveLeaderboardEntryDto
    {
        public int rank;
        public string trainerName;
        public int level;
        public int vipLevel;
        public int combatPower;
        public int pokedexCount;
        public string guildName;
        public string signaturePokemon;
    }

    [Serializable]
    public class LiveChatMessageDto
    {
        public string _id;
        public string channel; // World, Guild, System
        public string senderName;
        public int senderLevel;
        public int senderVip;
        public string message;
        public string createdAt;
    }

    public class PlayerSessionState
    {
        public string playerId = "";
        public string accountCode = "PM#73112669";
        public string trainerName = "AshKetchum";
        public int level = 30;
        public int exp = 1180;
        public int expMax = 2200;
        public int vipLevel = 0;
        public int vipExp = 0;
        public int diamonds = 10435;
        public int gold = 47420;
        public int stamina = 189;
        public int maxStamina = 89;
        public int arenaCoins = 650;
        public int guildCoins = 1200;
        public int flashCoins = 450;
        public int universalShards = 60;
        public string guildName = "Hector League";
        public int equippedTitleId = 1023;
        public int masterLevel = 5;
        public bool monthlyCardActive;
        public bool supremeCardActive;
        public bool growthFundPurchased;

        public readonly Dictionary<string, int> bagCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<int, int> stickerCounts = new Dictionary<int, int>();
        public readonly Dictionary<int, int> techRanks = new Dictionary<int, int>();
        public readonly Dictionary<int, int> medalRanks = new Dictionary<int, int>();
        public readonly HashSet<int> unlockedTitles = new HashSet<int>();
        public readonly HashSet<int> ownedPetIds = new HashSet<int>();
        public readonly HashSet<string> claimedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public readonly List<OwnedMonsterSlot> team = new List<OwnedMonsterSlot>();

        // Live server-synced collections (populated from Node.js + Express + MongoDB!)
        public bool isServerConnected;
        public readonly List<EventCfgDto> liveServerEvents = new List<EventCfgDto>();
        public readonly List<LiveAnnouncementDto> liveAnnouncements = new List<LiveAnnouncementDto>();
        public readonly List<MailCfgDto> liveServerMails = new List<MailCfgDto>();
        public readonly List<ShopGoodDto> liveServerShopGoods = new List<ShopGoodDto>();
        public readonly List<LiveLeaderboardEntryDto> liveLeaderboard = new List<LiveLeaderboardEntryDto>();
        public readonly List<LiveChatMessageDto> liveChatMessages = new List<LiveChatMessageDto>();

        public int ComputeTotalCombatPower()
        {
            int cp = level * 420 + masterLevel * 350;
            for (int i = 0; i < team.Count; i++)
            {
                var m = team[i];
                int bst = m.baseHp + m.baseAtk + m.baseDef + m.baseSpatk + m.baseSpdef + m.baseSpd;
                cp += bst * (12 + m.level * 2 + m.stars * 8) + m.proRank * 1450 + (m.esotericSkillId > 0 ? 1800 : 0) + (!string.IsNullOrEmpty(m.equippedItemId) ? 1600 : 0);
            }
            cp += techRanks.Count * 650 + unlockedTitles.Count * 900;
            return cp;
        }
    }

    #endregion

    /// <summary>
    /// Central singleton loader for all authentic Pokedaichien databases, sprite atlases, UI frames,
    /// and unified PlayerSessionState (synced with GameServerClient).
    /// </summary>
    public static class AuthenticGameDataManager
    {
        private static bool _initialized;

        public static CharacterExtraDbDto CharacterExtra { get; private set; }
        public static StickersDbDto Stickers { get; private set; }
        public static BagDbDto Bag { get; private set; }
        public static SkillsProDbDto SkillsPro { get; private set; }
        public static StoryQuestsDbDto StoryQuests { get; private set; }
        public static MenuDbDto Menu { get; private set; }

        public static PlayerSessionState Player { get; private set; } = new PlayerSessionState();

        public static event Action OnPlayerStateChanged;
        public static event Action OnServerDataSynced;
        public static string LiveActivitiesJson { get; set; }
        public static string LiveSevenDayGiftJson { get; set; }

        private static Texture2D[] _iconSheets;
        private static Texture2D[] _bannerSheets;
        private static readonly Dictionary<string, AtlasEntryDto> _atlasRects = new Dictionary<string, AtlasEntryDto>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Sprite> _spriteCache = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<int, BagItemDto> _bagById = new Dictionary<int, BagItemDto>();
        private static readonly Dictionary<string, BagItemDto> _bagByUid = new Dictionary<string, BagItemDto>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<int, ChestPoolDto> _chestById = new Dictionary<int, ChestPoolDto>();
        private static readonly Dictionary<int, PetSkillSetDto> _petSkillById = new Dictionary<int, PetSkillSetDto>();
        private static readonly Dictionary<int, NatureDto> _natureById = new Dictionary<int, NatureDto>();
        private static readonly Dictionary<string, EquipItemDto> _equipById = new Dictionary<string, EquipItemDto>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<int, ProFamilyDto> _proById = new Dictionary<int, ProFamilyDto>();
        private static readonly Dictionary<int, MizhuanSkillDto> _mizhuanById = new Dictionary<int, MizhuanSkillDto>();
        private static readonly Dictionary<int, CityNpcDto> _npcById = new Dictionary<int, CityNpcDto>();
        private static readonly Dictionary<int, StoryQuestDto> _questById = new Dictionary<int, StoryQuestDto>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _initialized = false;
            _spriteCache.Clear();
            _atlasRects.Clear();
            _bagById.Clear();
            _bagByUid.Clear();
            _chestById.Clear();
            _petSkillById.Clear();
            _natureById.Clear();
            _equipById.Clear();
            _proById.Clear();
            _mizhuanById.Clear();
            _npcById.Clear();
            _questById.Clear();
            Player = new PlayerSessionState();
            OnPlayerStateChanged = null;
            OnServerDataSynced = null;
        }

        public static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            LoadAtlases();

            CharacterExtra = LoadJson<CharacterExtraDbDto>("GameData/character_extra_database") ?? new CharacterExtraDbDto
            {
                titles = Array.Empty<AuthenticTitleDto>(),
                techTrees = Array.Empty<TechTreeDto>(),
                techNodes = Array.Empty<TechNodeDto>(),
                medals = Array.Empty<TrainerMedalDto>(),
                masterLevels = Array.Empty<MasterLevelDto>()
            };

            Stickers = LoadJson<StickersDbDto>("GameData/stickers_database") ?? new StickersDbDto { items = Array.Empty<StickerShardItemDto>() };
            Bag = LoadJson<BagDbDto>("GameData/bag_database") ?? new BagDbDto { items = Array.Empty<BagItemDto>(), chests = Array.Empty<ChestPoolDto>() };
            SkillsPro = LoadJson<SkillsProDbDto>("GameData/skills_pro_database") ?? new SkillsProDbDto
            {
                mizhuan = Array.Empty<MizhuanSkillDto>(),
                proFamilies = Array.Empty<ProFamilyDto>(),
                natures = Array.Empty<NatureDto>(),
                equips = Array.Empty<EquipItemDto>(),
                petSkills = Array.Empty<PetSkillSetDto>()
            };
            StoryQuests = LoadJson<StoryQuestsDbDto>("GameData/story_quests_database") ?? new StoryQuestsDbDto
            {
                chapters = Array.Empty<StoryChapterDto>(),
                legendTrips = Array.Empty<LegendTripDto>(),
                legendBosses = Array.Empty<LegendBossDto>(),
                quests = Array.Empty<StoryQuestDto>(),
                achievements = Array.Empty<AchievementDto>(),
                npcs = Array.Empty<CityNpcDto>()
            };
            Menu = LoadJson<MenuDbDto>("GameData/menu_database") ?? new MenuDbDto();

            // Build O(1) lookup indices
            if (Bag.items != null)
            {
                foreach (var it in Bag.items)
                {
                    if (it == null) continue;
                    if (!string.IsNullOrEmpty(it.uid)) _bagByUid[it.uid] = it;
                    if (it.id > 0 && !_bagById.ContainsKey(it.id)) _bagById[it.id] = it;
                }
            }
            if (Bag.chests != null)
            {
                foreach (var ch in Bag.chests)
                    if (ch != null && ch.id > 0) _chestById[ch.id] = ch;
            }
            if (SkillsPro.petSkills != null)
            {
                foreach (var ps in SkillsPro.petSkills)
                    if (ps != null && ps.petId > 0) _petSkillById[ps.petId] = ps;
            }
            if (SkillsPro.natures != null)
            {
                foreach (var nt in SkillsPro.natures)
                    if (nt != null && nt.id > 0) _natureById[nt.id] = nt;
            }
            if (SkillsPro.equips != null)
            {
                foreach (var eq in SkillsPro.equips)
                    if (eq != null && !string.IsNullOrEmpty(eq.id)) _equipById[eq.id] = eq;
            }
            if (SkillsPro.proFamilies != null)
            {
                foreach (var pf in SkillsPro.proFamilies)
                    if (pf != null && pf.id > 0) _proById[pf.id] = pf;
            }
            if (SkillsPro.mizhuan != null)
            {
                foreach (var mz in SkillsPro.mizhuan)
                    if (mz != null && mz.id > 0) _mizhuanById[mz.id] = mz;
            }
            if (StoryQuests.npcs != null)
            {
                foreach (var npc in StoryQuests.npcs)
                    if (npc != null && npc.id > 0) _npcById[npc.id] = npc;
            }
            if (StoryQuests.quests != null)
            {
                foreach (var q in StoryQuests.quests)
                    if (q != null && q.id > 0) _questById[q.id] = q;
            }

            SeedStarterPlayerState();
        }

        private static void SeedStarterPlayerState()
        {
            if (Player.team.Count > 0) return;

            // Give authentic starter items from Bag (Exp Shards, Evolution Stones, Chests, Esoteric Discs)
            if (Bag.items != null)
            {
                int countItem = 0, countGift = 0, countSkill = 0, countOther = 0;
                for (int i = 0; i < Bag.items.Length; i++)
                {
                    var it = Bag.items[i];
                    if (it == null || string.IsNullOrEmpty(it.iconKey)) continue;
                    if (it.bagTab == "Item" && countItem < 24)
                    {
                        Player.bagCounts[it.uid] = (it.quality <= 2) ? 45 : 12;
                        countItem++;
                    }
                    else if (it.bagTab == "Gift" && countGift < 18)
                    {
                        Player.bagCounts[it.uid] = 3;
                        countGift++;
                    }
                    else if (it.bagTab == "Hidden Skill Machine" && countSkill < 24)
                    {
                        Player.bagCounts[it.uid] = 2;
                        countSkill++;
                    }
                    else if (countOther < 24)
                    {
                        Player.bagCounts[it.uid] = 30;
                        countOther++;
                    }
                    if (countItem >= 24 && countGift >= 18 && countSkill >= 24 && countOther >= 24)
                        break;
                }
            }

            // Seed initial shard/sticker progress on iconic Pokémon
            if (Stickers.items != null)
            {
                for (int i = 0; i < Mathf.Min(18, Stickers.items.Length); i++)
                {
                    var st = Stickers.items[i];
                    int need = st.needShards > 0 ? st.needShards : 100;
                    Player.stickerCounts[st.id] = (i % 3 == 0) ? need : (need * 3 / 5);
                }
            }

            // Seed 2 unlocked authentic titles
            if (CharacterExtra.titles != null && CharacterExtra.titles.Length > 0)
            {
                Player.unlockedTitles.Add(CharacterExtra.titles[0].id);
                Player.equippedTitleId = CharacterExtra.titles[0].id;
                if (CharacterExtra.titles.Length > 3)
                    Player.unlockedTitles.Add(CharacterExtra.titles[3].id);
            }

            // Seed 3 initial Tech Node ranks & 2 Medal levels
            if (CharacterExtra.techNodes != null)
            {
                for (int i = 0; i < Mathf.Min(4, CharacterExtra.techNodes.Length); i++)
                    Player.techRanks[CharacterExtra.techNodes[i].id] = 5 - i;
            }
            if (CharacterExtra.medals != null && CharacterExtra.medals.Length > 0)
            {
                Player.medalRanks[CharacterExtra.medals[0].id] = 3;
            }

            // Build authentic 6-Pokémon Active Battle Team from PetSkills
            int[] starterTargets = { 20464, 20053, 20394, 20374, 20384, 20454 }; // Mega Charizard X, Overlord Ho-Oh, Rayquaza, Kyogre, Groudon, Mega Venusaur
            string defaultEquip = (SkillsPro.equips != null && SkillsPro.equips.Length > 0) ? SkillsPro.equips[0].id : "";
            int defaultMizhuan = (SkillsPro.mizhuan != null && SkillsPro.mizhuan.Length > 0) ? SkillsPro.mizhuan[0].id : 0;
            int defaultPro = (SkillsPro.proFamilies != null && SkillsPro.proFamilies.Length > 0) ? SkillsPro.proFamilies[0].id : 0;
            int defaultNature = (SkillsPro.natures != null && SkillsPro.natures.Length > 3) ? SkillsPro.natures[3].id : 1001;

            foreach (int tid in starterTargets)
            {
                if (_petSkillById.TryGetValue(tid, out var ps))
                {
                    Player.team.Add(new OwnedMonsterSlot
                    {
                        petId = ps.petId,
                        name = ps.name,
                        rarity = string.IsNullOrEmpty(ps.rarity) ? "SS" : ps.rarity,
                        iconKey = ps.iconKey,
                        level = 30,
                        stars = 5,
                        natureId = defaultNature,
                        equippedItemId = defaultEquip,
                        esotericSkillId = defaultMizhuan,
                        proFamilyId = defaultPro,
                        proRank = 3,
                        baseHp = 115,
                        baseAtk = 135,
                        baseDef = 105,
                        baseSpatk = 135,
                        baseSpdef = 105,
                        baseSpd = 120
                    });
                }
            }

            if (Player.team.Count < 6 && SkillsPro.petSkills != null)
            {
                for (int i = 0; i < SkillsPro.petSkills.Length && Player.team.Count < 6; i++)
                {
                    var ps = SkillsPro.petSkills[i];
                    if (ps == null || string.IsNullOrEmpty(ps.iconKey)) continue;
                    if (Player.team.Exists(x => x.petId == ps.petId)) continue;
                    if (ps.rarity == "SS" || ps.rarity == "Mega" || ps.rarity == "OverLoad" || ps.rarity == "Synergy" || ps.rarity == "S")
                    {
                        Player.team.Add(new OwnedMonsterSlot
                        {
                            petId = ps.petId,
                            name = ps.name,
                            rarity = ps.rarity,
                            iconKey = ps.iconKey,
                            level = 30,
                            stars = 5,
                            natureId = defaultNature,
                            equippedItemId = defaultEquip,
                            esotericSkillId = defaultMizhuan,
                            proFamilyId = defaultPro,
                            proRank = 2
                        });
                    }
                }
            }

            SyncOwnedPetIdsFromTeam();
        }

        public static void SyncOwnedPetIdsFromTeam()
        {
            if (Player == null || Player.team == null) return;
            for (int i = 0; i < Player.team.Count; i++)
            {
                if (Player.team[i] != null && Player.team[i].petId > 0)
                    Player.ownedPetIds.Add(Player.team[i].petId);
            }
        }

        public static bool UnlockOwnedPokemon(int petId)
        {
            if (Player == null || petId <= 0) return false;
            bool added = Player.ownedPetIds.Add(petId);
            if (added) NotifyPlayerStateChanged();
            return added;
        }

        public static bool HasOwnedPokemon(int petId)
        {
            if (Player == null || petId <= 0) return false;
            if (Player.ownedPetIds.Contains(petId)) return true;
            if (Player.team != null)
            {
                for (int i = 0; i < Player.team.Count; i++)
                    if (Player.team[i] != null && Player.team[i].petId == petId) return true;
            }
            return false;
        }

        public static void NotifyPlayerStateChanged()
        {
            SyncOwnedPetIdsFromTeam();
            OnPlayerStateChanged?.Invoke();
        }

        public static void NotifyServerDataSynced()
        {
            SyncOwnedPetIdsFromTeam();
            OnServerDataSynced?.Invoke();
            OnPlayerStateChanged?.Invoke();
        }

        public static BagItemDto GetBagItem(int id) => _bagById.TryGetValue(id, out var v) ? v : null;
        public static BagItemDto GetBagItemByUid(string uid) => (!string.IsNullOrEmpty(uid) && _bagByUid.TryGetValue(uid, out var v)) ? v : null;
        public static ChestPoolDto GetChestPool(int id) => _chestById.TryGetValue(id, out var v) ? v : null;
        public static PetSkillSetDto GetPetSkillSet(int petId) => _petSkillById.TryGetValue(petId, out var v) ? v : null;
        public static NatureDto GetNature(int id) => _natureById.TryGetValue(id, out var v) ? v : null;
        public static EquipItemDto GetEquip(string id) => (!string.IsNullOrEmpty(id) && _equipById.TryGetValue(id, out var v)) ? v : null;
        public static ProFamilyDto GetProFamily(int id) => _proById.TryGetValue(id, out var v) ? v : null;
        public static MizhuanSkillDto GetMizhuan(int id) => _mizhuanById.TryGetValue(id, out var v) ? v : null;
        public static CityNpcDto GetNpc(int npcId) => _npcById.TryGetValue(npcId, out var v) ? v : null;
        public static StoryQuestDto GetQuest(int questId) => _questById.TryGetValue(questId, out var v) ? v : null;

        public static CityNpcDto FindNpcByMeshOrId(int npcId, string meshName)
        {
            EnsureInitialized();
            if (npcId > 0 && _npcById.TryGetValue(npcId, out var exact))
                return exact;
            if (!string.IsNullOrEmpty(meshName) && StoryQuests.npcs != null)
            {
                for (int i = 0; i < StoryQuests.npcs.Length; i++)
                {
                    var n = StoryQuests.npcs[i];
                    if (n != null && !string.IsNullOrEmpty(n.meshName) &&
                        meshName.IndexOf(n.meshName.Replace("HT_", ""), StringComparison.OrdinalIgnoreCase) >= 0)
                        return n;
                }
            }
            return null;
        }

        public static Sprite GetSprite(string key)
        {
            EnsureInitialized();
            if (string.IsNullOrEmpty(key)) return null;
            if (_spriteCache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            // 1. Check packed icon & title banner atlases
            if (_atlasRects.TryGetValue(key, out var rect))
            {
                Texture2D sheet = rect.isBanner
                    ? (_bannerSheets != null && rect.a >= 0 && rect.a < _bannerSheets.Length ? _bannerSheets[rect.a] : null)
                    : (_iconSheets != null && rect.a >= 0 && rect.a < _iconSheets.Length ? _iconSheets[rect.a] : null);
                if (sheet != null && rect.x + rect.w <= sheet.width && rect.y + rect.h <= sheet.height)
                {
                    var sp = Sprite.Create(sheet, new Rect(rect.x, rect.y, rect.w, rect.h), new Vector2(0.5f, 0.5f), 100f);
                    _spriteCache[key] = sp;
                    return sp;
                }
            }

            // 2. Check GameData/UI sprites (daojukuang_1..6, kuang_*, bazhusuipian, button_quanbu*, etc.)
            string cleanStem = Path.GetFileNameWithoutExtension(key);
            Texture2D uiTex = LoadTexture($"GameData/UI/{cleanStem}");
            if (uiTex != null)
            {
                var sp = Sprite.Create(uiTex, new Rect(0f, 0f, uiTex.width, uiTex.height), new Vector2(0.5f, 0.5f), 100f);
                _spriteCache[key] = sp;
                return sp;
            }

            return null;
        }

        public static Sprite GetQualityFrameSprite(int quality)
        {
            int q = Mathf.Clamp(quality, 1, 6);
            return GetSprite($"daojukuang_{q}") ?? GetSprite("kuang_blue");
        }

        private static void LoadAtlases()
        {
            var manifest = LoadJson<AtlasManifestDto>("GameData/Atlases/atlas_manifest");
            if (manifest == null) return;

            int icCnt = Mathf.Max(1, manifest.iconSheetCount);
            _iconSheets = new Texture2D[icCnt];
            for (int i = 0; i < icCnt; i++)
                _iconSheets[i] = LoadTexture($"GameData/Atlases/game_icons_{i}");

            int bnCnt = Mathf.Max(1, manifest.bannerSheetCount);
            _bannerSheets = new Texture2D[bnCnt];
            for (int i = 0; i < bnCnt; i++)
                _bannerSheets[i] = LoadTexture($"GameData/Atlases/title_banners_{i}");

            if (manifest.entries != null)
            {
                for (int i = 0; i < manifest.entries.Length; i++)
                {
                    var e = manifest.entries[i];
                    if (e != null && !string.IsNullOrEmpty(e.key))
                        _atlasRects[e.key] = e;
                }
            }
        }

        private static T LoadJson<T>(string resourcePath) where T : class
        {
            string json = null;
#if UNITY_EDITOR
            string diskPath = Path.Combine(Application.dataPath, $"Resources/{resourcePath}.json");
            if (File.Exists(diskPath))
                json = File.ReadAllText(diskPath);
#endif
            if (string.IsNullOrEmpty(json))
            {
                var ta = Resources.Load<TextAsset>(resourcePath);
                if (ta != null) json = ta.text;
            }
            if (string.IsNullOrEmpty(json))
                return null;
            try
            {
                return JsonUtility.FromJson<T>(json);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[AuthenticGameData] Failed parsing {resourcePath}: {ex.Message}");
                return null;
            }
        }

        private static Texture2D LoadTexture(string resourcePath)
        {
            var tex = Resources.Load<Texture2D>(resourcePath);
#if UNITY_EDITOR
            if (tex == null)
            {
                string diskPath = Path.Combine(Application.dataPath, $"Resources/{resourcePath}.png");
                if (File.Exists(diskPath))
                {
                    byte[] bytes = File.ReadAllBytes(diskPath);
                    var diskTex = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                    {
                        name = Path.GetFileNameWithoutExtension(resourcePath),
                        filterMode = FilterMode.Bilinear,
                        wrapMode = TextureWrapMode.Clamp,
                        hideFlags = HideFlags.DontUnloadUnusedAsset
                    };
                    if (diskTex.LoadImage(bytes, false))
                        return diskTex;
                    UnityEngine.Object.DestroyImmediate(diskTex);
                }
            }
#endif
            return tex;
        }
    }
}
