const mongoose = require('mongoose');

const PlayerSchema = new mongoose.Schema(
  {
    accountCode: { type: String, required: true, unique: true, index: true },
    trainerName: { type: String, default: 'AshKetchum', index: true },
    level: { type: Number, default: 30 },
    vipLevel: { type: Number, default: 0 },
    diamonds: { type: Number, default: 10435 },
    gold: { type: Number, default: 47420 },
    stamina: { type: Number, default: 189 },
    maxStamina: { type: Number, default: 89 },
    arenaCoins: { type: Number, default: 650 },
    guildCoins: { type: Number, default: 1200 },
    flashCoins: { type: Number, default: 450 },
    combatPower: { type: Number, default: 284650, index: true },
    pokedexCount: { type: Number, default: 25 },
    guildName: { type: String, default: 'Hector League' },
    signaturePokemon: { type: String, default: 'Mega Charizard X' },
    isBanned: { type: Boolean, default: false },
    claimedKeys: { type: [String], default: [] },
    exp: { type: Number, default: 1180 },
    expMax: { type: Number, default: 2200 },
    expRevision: { type: Number, default: 0 },
    expMailReceipts: { type: [String], default: [] },
    giftedPetIds: { type: [Number], default: [] },
    petMailReceipts: { type: [String], default: [] },
  },
  { timestamps: true }
);

const GameEventSchema = new mongoose.Schema(
  {
    id: { type: Number, default: 0 },
    name: { type: String, required: true },
    desc: { type: String, default: '' },
    type: { type: String, default: 'ECarnival' },
    bannerType: { type: String, default: 'Festival' },
    rewardDiamonds: { type: Number, default: 300 },
    rewardGold: { type: Number, default: 50000 },
    rewardStamina: { type: Number, default: 60 },
    rewardItemName: { type: String, default: '' },
    rewardItemCount: { type: Number, default: 0 },
    startTime: { type: String, default: '' },
    endTime: { type: String, default: '' },
    isActive: { type: Boolean, default: true, index: true },
  },
  { timestamps: true }
);

const AnnouncementSchema = new mongoose.Schema(
  {
    title: { type: String, required: true },
    content: { type: String, required: true },
    priority: { type: String, default: 'Important' },
    active: { type: Boolean, default: true, index: true },
  },
  { timestamps: true }
);

const ServerMailSchema = new mongoose.Schema(
  {
    id: { type: Number, default: 0 },
    targetAccountCode: { type: String, default: 'ALL', index: true },
    title: { type: String, required: true },
    sender: { type: String, default: 'Dr.Syca' },
    content: { type: String, required: true },
    attSummary: { type: String, default: '' },
    rewardExp: { type: Number, default: 0 },
    rewardPetId: { type: Number, default: 0 },
    rewardPetName: { type: String, default: '' },
    rewardDiamonds: { type: Number, default: 200 },
    rewardGold: { type: Number, default: 25000 },
  },
  { timestamps: true }
);

const ShopGoodSchema = new mongoose.Schema(
  {
    id: { type: Number, default: 0 },
    itemId: { type: Number, default: 10001 },
    name: { type: String, required: true },
    coin: { type: Number, default: 0 },
    rmb: { type: Number, default: 50 },
    pvp: { type: Number, default: 0 },
    guild: { type: Number, default: 0 },
    iconKey: { type: String, default: '' },
    isActive: { type: Boolean, default: true },
  },
  { timestamps: true }
);

const ChatMessageSchema = new mongoose.Schema(
  {
    accountCode: { type: String, default: '' },
    channel: { type: String, default: 'World', index: true },
    senderName: { type: String, required: true },
    senderLevel: { type: Number, default: 30 },
    senderVip: { type: Number, default: 0 },
    message: { type: String, required: true },
  },
  { timestamps: true }
);

const ActivityRewardSubSchema = new mongoose.Schema(
  {
    rewardType: { type: Number, default: 2 }, // 2=Currency, 0=Item, 4=Title
    rewardId: { type: Number, default: 1 },
    name: { type: String, default: 'Diamonds' },
    num: { type: Number, default: 100 },
    quality: { type: Number, default: 4 },
    iconKey: { type: String, default: 'icon_zuanshi' },
  },
  { _id: false }
);

const ActivityTaskSubSchema = new mongoose.Schema(
  {
    taskId: { type: Number, default: 1 },
    title: { type: String, required: true },
    cond1: { type: Number, default: 0 },
    cond2: { type: Number, default: 0 },
    target: { type: Number, default: 1 },
    rewards: { type: [ActivityRewardSubSchema], default: [] },
  },
  { _id: false }
);

const ActivityCategorySchema = new mongoose.Schema(
  {
    id: { type: Number, default: 0, index: true },
    type: { type: String, default: 'ECharge' },
    name: { type: String, required: true },
    desc: { type: String, default: '' },
    bannerKey: { type: String, default: 'default' },
    isPermanent: { type: Boolean, default: true },
    spanMinutes: { type: Number, default: 0 },
    sortOrder: { type: Number, default: 0, index: true },
    isActive: { type: Boolean, default: true, index: true },
    tasks: { type: [ActivityTaskSubSchema], default: [] },
  },
  { timestamps: true }
);

const SevenDayRewardSubSchema = new mongoose.Schema(
  {
    rewardType: { type: Number, default: 0 },
    rewardId: { type: Number, default: 1 },
    name: { type: String, default: 'Reward' },
    num: { type: Number, default: 1 },
    quality: { type: Number, default: 3 },
    iconKey: { type: String, default: '' },
    hasBlueFlame: { type: Boolean, default: false },
  },
  { _id: false }
);

const SevenDayGiftSchema = new mongoose.Schema(
  {
    day: { type: Number, required: true, unique: true, index: true },
    label: { type: String, default: 'Day 1' },
    rewards: { type: [SevenDayRewardSubSchema], default: [] },
  },
  { timestamps: true }
);

module.exports = {
  Player: mongoose.model('Player', PlayerSchema),
  GameEvent: mongoose.model('GameEvent', GameEventSchema),
  ActivityCategory: mongoose.model('ActivityCategory', ActivityCategorySchema),
  SevenDayGift: mongoose.model('SevenDayGift', SevenDayGiftSchema),
  Announcement: mongoose.model('Announcement', AnnouncementSchema),
  ServerMail: mongoose.model('ServerMail', ServerMailSchema),
  ShopGood: mongoose.model('ShopGood', ShopGoodSchema),
  ChatMessage: mongoose.model('ChatMessage', ChatMessageSchema),
};
