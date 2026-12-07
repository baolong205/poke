const path = require('path');
require('dotenv').config({ path: path.resolve(__dirname, '../.env') });
const http = require('http');
const fs = require('fs');
const express = require('express');
const cors = require('cors');
const mongoose = require('mongoose');
const { WebSocketServer } = require('ws');

const {
  Player,
  GameEvent,
  ActivityCategory,
  SevenDayGift,
  Announcement,
  ServerMail,
  ShopGood,
  ChatMessage,
} = require('./models');

const PORT = Number(process.env.PORT || 5000);
const MONGODB_URI = process.env.MONGODB_URI;

if (!MONGODB_URI) {
  console.error('[FATAL] Missing MONGODB_URI in server/.env!');
  process.exit(1);
}

const app = express();
app.use(cors({ origin: process.env.CORS_ORIGIN || '*' }));
app.use(express.json({ limit: '5mb' }));

// Load Authentic Pokedaichien Reference Catalogs from Unity Resources/
const UNITY_RES_DIR = path.resolve(__dirname, '../../Assets/Resources');

function loadJsonSafe(relPath, fallback) {
  try {
    const full = path.join(UNITY_RES_DIR, relPath);
    if (fs.existsSync(full)) {
      return JSON.parse(fs.readFileSync(full, 'utf8'));
    }
  } catch (err) {
    console.warn(`[Catalog] Could not load ${relPath}:`, err.message);
  }
  return fallback;
}

const pokedexDb = loadJsonSafe('Pokedex/pokedex_database.json', { monsters: [], dynamax: [] });
const bagDb = loadJsonSafe('GameData/bag_database.json', { items: [], chests: [] });
const stickersDb = loadJsonSafe('GameData/stickers_database.json', { items: [] });
const menuDb = loadJsonSafe('GameData/menu_database.json', { events: [], mails: [], shopGoods: [] });
const activitiesDb = loadJsonSafe('GameData/activities_database.json', { activities: [] });
const sevenDayDb = loadJsonSafe('GameData/seven_day_gift_database.json', { days: [] });

function formatActivity(doc) {
  const o = doc.toObject ? doc.toObject() : doc;
  return {
    _id: String(o._id),
    serverId: String(o._id),
    id: Number(o.id || 0),
    type: o.type || 'ECharge',
    name: o.name || '',
    desc: o.desc || '',
    bannerKey: o.bannerKey || 'default',
    isPermanent: Boolean(o.isPermanent),
    spanMinutes: Number(o.spanMinutes || 0),
    sortOrder: Number(o.sortOrder || 0),
    isActive: o.isActive !== false,
    tasks: Array.isArray(o.tasks)
      ? o.tasks.map((t, idx) => ({
          taskId: Number(t.taskId || idx + 1),
          title: String(t.title || ''),
          cond1: Number(t.cond1 || 0),
          cond2: Number(t.cond2 || 0),
          target: Math.max(1, Number(t.target || 1)),
          rewards: Array.isArray(t.rewards)
            ? t.rewards.map((rw) => ({
                rewardType: Number(rw.rewardType ?? 2),
                rewardId: Number(rw.rewardId ?? 1),
                name: String(rw.name || 'Reward'),
                num: Math.max(1, Number(rw.num || 1)),
                quality: Number(rw.quality || 3),
                iconKey: String(rw.iconKey || 'icon_zuanshi'),
              }))
            : [],
        }))
      : [],
    createdAt: o.createdAt,
    updatedAt: o.updatedAt,
  };
}

// Serialization helpers ensuring Unity JsonUtility compatibility (serverId + formatted timestamps)
function formatEvent(doc) {
  const o = doc.toObject ? doc.toObject() : doc;
  return {
    _id: String(o._id),
    serverId: String(o._id),
    id: o.id || 0,
    name: o.name || '',
    desc: o.desc || '',
    type: o.type || 'ECarnival',
    bannerType: o.bannerType || 'Festival',
    rewardDiamonds: Number(o.rewardDiamonds || 0),
    rewardGold: Number(o.rewardGold || 0),
    rewardStamina: Number(o.rewardStamina || 0),
    rewardItemName: o.rewardItemName || '',
    rewardItemCount: Number(o.rewardItemCount || 0),
    startTime: o.startTime || '',
    endTime: o.endTime || '',
    isActive: Boolean(o.isActive),
    createdAt: o.createdAt,
    updatedAt: o.updatedAt,
  };
}

function formatMail(doc) {
  const o = doc.toObject ? doc.toObject() : doc;
  return {
    _id: String(o._id),
    serverId: String(o._id),
    id: o.id || 0,
    targetAccountCode: o.targetAccountCode || 'ALL',
    title: o.title || '',
    sender: o.sender || 'Dr.Syca',
    content: o.content || '',
    attSummary: o.attSummary || '',
    rewardExp: o.rewardExp || 0,
    rewardPetId: o.rewardPetId || 0,
    rewardPetName: o.rewardPetName || '',
    rewardDiamonds: Number(o.rewardDiamonds || 0),
    rewardGold: Number(o.rewardGold || 0),
    createdAt: o.createdAt,
  };
}

function formatChat(doc) {
  const o = doc.toObject ? doc.toObject() : doc;
  const dt = o.createdAt ? new Date(o.createdAt) : new Date();
  const hhmm = `${String(dt.getHours()).padStart(2, '0')}:${String(dt.getMinutes()).padStart(2, '0')}`;
  return {
    _id: String(o._id),
    accountCode: o.accountCode || '',
    channel: o.channel || 'World',
    senderName: o.senderName || 'Trainer',
    senderLevel: Number(o.senderLevel || 30),
    senderVip: Number(o.senderVip || 0),
    message: o.message || '',
    createdAt: hhmm,
    isoTime: o.createdAt,
  };
}

async function buildRankingsList(limit = 50) {
  const players = await Player.find({ isBanned: { $ne: true } })
    .sort({ combatPower: -1, level: -1 })
    .limit(limit)
    .lean();

  return players.map((p, idx) => ({
    rank: idx + 1,
    accountCode: p.accountCode,
    trainerName: p.trainerName,
    level: p.level,
    vipLevel: p.vipLevel,
    combatPower: p.combatPower,
    pokedexCount: p.pokedexCount || 25,
    guildName: p.guildName || 'Hector League',
    signaturePokemon: p.signaturePokemon || 'Mega Charizard X',
  }));
}

// HTTP + WebSocket Server
const server = http.createServer(app);
const wss = new WebSocketServer({ server, path: '/ws' });

function broadcastWs(type, message = '') {
  const payload = JSON.stringify({ type, message, timestamp: new Date().toISOString() });
  for (const client of wss.clients) {
    if (client.readyState === 1) {
      client.send(payload);
    }
  }
}

wss.on('connection', (ws) => {
  ws.send(JSON.stringify({ type: 'connected', message: 'Connected to PokeMaster Game Server' }));
});

// Seed initial authentic Pokedaichien records into MongoDB if collections are empty
async function seedInitialDatabaseIfEmpty() {
  const eventCount = await GameEvent.countDocuments();
  if (eventCount === 0) {
    const seedEvents = (menuDb.events || []).slice(0, 12).map((ev, idx) => ({
      id: ev.id || idx + 1,
      name: ev.name || `Event #${idx + 1}`,
      desc: ev.desc || 'Authentic Pokedaichien server event.',
      type: ev.type || 'ECarnival',
      bannerType: idx % 2 === 0 ? 'Carnival' : 'Sprint',
      rewardDiamonds: 200 + (idx % 4) * 100,
      rewardGold: 25000 + (idx % 5) * 10000,
      rewardStamina: idx % 3 === 0 ? 60 : 0,
      rewardItemName: idx % 2 === 0 ? 'Mega Evolve Stone' : 'Breakthrough Card',
      rewardItemCount: 10,
      startTime: new Date().toISOString().slice(0, 10),
      endTime: '2027-12-31',
      isActive: true,
    }));
    if (seedEvents.length > 0) {
      await GameEvent.insertMany(seedEvents);
      console.log(`[Seed] Inserted ${seedEvents.length} authentic Events into MongoDB.`);
    }
  }

  const actCount = await ActivityCategory.countDocuments();
  if (actCount === 0 && Array.isArray(activitiesDb.activities) && activitiesDb.activities.length > 0) {
    const seedActs = activitiesDb.activities.map((a, idx) => ({
      id: Number(a.id || idx + 1),
      type: a.type || 'ECharge',
      name: a.name || `Activity #${idx + 1}`,
      desc: a.desc || '',
      bannerKey: a.bannerKey || 'default',
      isPermanent: Boolean(a.isPermanent),
      spanMinutes: Number(a.spanMinutes || 0),
      sortOrder: idx,
      isActive: true,
      tasks: Array.isArray(a.tasks) ? a.tasks : [],
    }));
    await ActivityCategory.insertMany(seedActs);
    console.log(`[Seed] Inserted ${seedActs.length} authentic Exciting Activities into MongoDB.`);
  }

  const sdgCount = await SevenDayGift.countDocuments();
  if (sdgCount === 0 && Array.isArray(sevenDayDb.days) && sevenDayDb.days.length > 0) {
    await SevenDayGift.insertMany(sevenDayDb.days);
    console.log(`[Seed] Inserted ${sevenDayDb.days.length} authentic 7-Days Gift days into MongoDB.`);
  }

  const annCount = await Announcement.countDocuments();
  if (annCount === 0) {
    await Announcement.insertMany([
      {
        title: 'Hector City & Neo Town Official Server Live',
        content: 'All 942 Pokémon, 50 Dynamax forms, 316 Overlord/Resonant Stickers, and 5,893 Bag items are synchronized live with MongoDB.',
        priority: 'Important',
        active: true,
      },
      {
        title: 'Dynamax & Synergy Resonance Awakening',
        content: 'Challenge Legend Bosses and participate in Carnival Events to awaken Overlord & Resonant Pokémon!',
        priority: 'Event',
        active: true,
      },
    ]);
    console.log('[Seed] Inserted default Announcements into MongoDB.');
  }

  const mailCount = await ServerMail.countDocuments();
  if (mailCount === 0) {
    const seedMails = (menuDb.mails || []).slice(0, 8).map((m) => ({
      id: m.id || 0,
      targetAccountCode: 'ALL',
      title: m.title || 'Professor Sycamore Gift',
      sender: m.sender || 'Dr.Syca',
      content: m.content || 'Welcome to the world of Pokémon! Claim your supplies.',
      attSummary: m.attSummary || 'Mega Evolve Stone x10',
      rewardDiamonds: 250,
      rewardGold: 30000,
    }));
    if (seedMails.length > 0) {
      await ServerMail.insertMany(seedMails);
      console.log(`[Seed] Inserted ${seedMails.length} authentic System Mails into MongoDB.`);
    }
  }

  const shopCount = await ShopGood.countDocuments();
  if (shopCount === 0) {
    const seedGoods = (menuDb.shopGoods || []).slice(0, 24).map((g) => ({
      id: g.id || 0,
      itemId: g.itemId || 10001,
      name: g.name || 'Item',
      coin: g.coin || 0,
      rmb: g.rmb || 0,
      pvp: g.pvp || 0,
      guild: g.guild || 0,
      iconKey: g.iconKey || '',
      isActive: true,
    }));
    if (seedGoods.length > 0) {
      await ShopGood.insertMany(seedGoods);
      console.log(`[Seed] Inserted ${seedGoods.length} authentic Shop Goods into MongoDB.`);
    }
  }

  const playerCount = await Player.countDocuments();
  if (playerCount === 0) {
    await Player.insertMany([
      {
        accountCode: 'CHAMP#0001',
        trainerName: 'Red_Champion',
        level: 85,
        vipLevel: 15,
        diamonds: 68500,
        gold: 2450000,
        combatPower: 1485200,
        pokedexCount: 612,
        guildName: 'Indigo Plateau',
        signaturePokemon: 'Dynamax Overlord Rayquaza',
      },
      {
        accountCode: 'CHAMP#0002',
        trainerName: 'Cynthia_Sinnoh',
        level: 82,
        vipLevel: 14,
        diamonds: 52400,
        gold: 1980000,
        combatPower: 1362940,
        pokedexCount: 548,
        guildName: 'Sinnoh Elite',
        signaturePokemon: 'Resonant White Kyurem',
      },
      {
        accountCode: 'CHAMP#0003',
        trainerName: 'Steven_Stone',
        level: 79,
        vipLevel: 12,
        diamonds: 41200,
        gold: 1650000,
        combatPower: 1210800,
        pokedexCount: 490,
        guildName: 'Devon Corp',
        signaturePokemon: 'Mega Aggron',
      },
    ]);
    console.log('[Seed] Inserted top Champion Trainers into MongoDB.');
  }
}

// ============================================================================
// REST API ROUTES
// ============================================================================

let activeMongoMode = 'Connecting';

app.get('/api/health', (req, res) => {
  res.json({
    ok: true,
    mongoConnected: mongoose.connection.readyState === 1,
    mongoMode: activeMongoMode,
    database: mongoose.connection.name,
    wsClients: wss.clients.size,
    uptimeSeconds: Math.round(process.uptime()),
  });
});

app.get('/api/stats/dashboard', async (req, res) => {
  try {
    const [
      totalPlayers,
      activeEvents,
      totalEvents,
      totalMails,
      totalShopGoods,
      totalAnnouncements,
      totalChatMessages,
      recentPlayers,
      liveEvents,
    ] = await Promise.all([
      Player.countDocuments(),
      GameEvent.countDocuments({ isActive: true }),
      GameEvent.countDocuments(),
      ServerMail.countDocuments(),
      ShopGood.countDocuments(),
      Announcement.countDocuments(),
      ChatMessage.countDocuments(),
      Player.find().sort({ updatedAt: -1 }).limit(8).lean(),
      GameEvent.find().sort({ createdAt: -1 }).limit(8).lean(),
    ]);

    res.json({
      ok: true,
      metrics: {
        totalPlayers,
        activeEvents,
        totalEvents,
        totalMails,
        totalShopGoods,
        totalAnnouncements,
        totalChatMessages,
        wsClients: wss.clients.size,
        catalogPokemon: (pokedexDb.monsters || []).length,
        catalogDynamax: (pokedexDb.dynamax || []).length,
        catalogBagItems: (bagDb.items || []).length,
        catalogStickers: (stickersDb.items || []).length,
      },
      recentPlayers,
      liveEvents: liveEvents.map(formatEvent),
    });
  } catch (err) {
    res.status(500).json({ ok: false, error: err.message });
  }
});

// --- Unity Client Bootstrap & Sync ---
app.post('/api/client/bootstrap', async (req, res) => {
  try {
    const b = req.body || {};
    const accountCode = String(b.accountCode || 'PM#DEFAULT').trim();

    let player = await Player.findOne({ accountCode });
    if (!player) {
      player = await Player.create({
        accountCode,
        trainerName: b.trainerName || 'AshKetchum',
        level: Number(b.level || 30),
        vipLevel: Number(b.vipLevel || 0),
        diamonds: Number(b.diamonds ?? 10435),
        gold: Number(b.gold ?? 47420),
        stamina: Number(b.stamina ?? 189),
        maxStamina: Number(b.maxStamina ?? 89),
        combatPower: Number(b.combatPower || 284650),
        guildName: b.guildName || 'Hector League',
      });
      broadcastWs('rankings_updated', '');
    }

    if (player.isBanned) {
      return res.status(403).json({ ok: false, error: 'Account is suspended by Administrator.' });
    }

    const [events, activities, announcements, mails, shopGoods, rankings, chatDocs] = await Promise.all([
      GameEvent.find({ isActive: true }).sort({ createdAt: -1 }).lean(),
      ActivityCategory.find({ isActive: true }).sort({ sortOrder: 1, id: 1 }).lean(),
      Announcement.find({ active: true }).sort({ createdAt: -1 }).lean(),
      ServerMail.find({ $or: [{ targetAccountCode: 'ALL' }, { targetAccountCode: accountCode }] })
        .sort({ createdAt: -1 })
        .limit(40)
        .lean(),
      ShopGood.find({ isActive: true }).sort({ createdAt: -1 }).limit(100).lean(),
      buildRankingsList(30),
      ChatMessage.find().sort({ createdAt: -1 }).limit(40).lean(),
    ]);

    res.json({
      ok: true,
      player,
      events: events.map(formatEvent),
      activities: activities.map(formatActivity),
      announcements,
      mails: mails.map(formatMail),
      shopGoods,
      rankings,
      chat: chatDocs.map(formatChat),
    });
  } catch (err) {
    res.status(500).json({ ok: false, error: err.message });
  }
});

app.post('/api/client/sync', async (req, res) => {
  try {
    const b = req.body || {};
    if (!b.accountCode) return res.status(400).json({ ok: false, error: 'Missing accountCode' });

    const update = {
      trainerName: b.trainerName,
      vipLevel: Number(b.vipLevel || 0),
      diamonds: Number(b.diamonds ?? 0),
      gold: Number(b.gold ?? 0),
      stamina: Number(b.stamina ?? 0),
      maxStamina: Number(b.maxStamina || 89),
      arenaCoins: Number(b.arenaCoins ?? 0),
      guildCoins: Number(b.guildCoins ?? 0),
      flashCoins: Number(b.flashCoins ?? 0),
      combatPower: Number(b.combatPower || 0),
      guildName: b.guildName || 'Hector League',
    };
    if (Array.isArray(b.claimedKeys)) {
      update.claimedKeys = b.claimedKeys;
    }

    // Legacy clients may send level alone. Never let pre-claim snapshots undo an EXP gift.
    if (Number.isSafeInteger(b.level) && b.level > 0) {
      const revision = b.expRevision ?? 0;
      if (Number.isSafeInteger(revision) && revision >= 0) {
        const progression = { level: b.level };
        if (Number.isSafeInteger(b.exp) && b.exp >= 0 && b.exp <= 2147483647 && Number.isSafeInteger(b.expMax) && b.expMax > 0 && b.expMax <= 2147483647) Object.assign(progression, { exp: b.exp, expMax: b.expMax });
        await Player.updateOne({ accountCode: b.accountCode, expRevision: revision === 0 ? { $in: [0, null] } : revision }, { $set: progression });
      }
    }
    const player = await Player.findOneAndUpdate(
      { accountCode: b.accountCode },
      { $set: update },
      { new: true, upsert: true }
    );
    res.json({ ok: true, player });
  } catch (err) {
    res.status(500).json({ ok: false, error: err.message });
  }
});

app.post('/api/client/chat', async (req, res) => {
  try {
    const b = req.body || {};
    if (!b.message || !String(b.message).trim()) {
      return res.status(400).json({ ok: false, error: 'Empty message' });
    }
    const created = await ChatMessage.create({
      accountCode: b.accountCode || '',
      channel: b.channel || 'World',
      senderName: b.senderName || 'Trainer',
      senderLevel: Number(b.senderLevel || 30),
      senderVip: Number(b.senderVip || 0),
      message: String(b.message).trim(),
    });
    broadcastWs('chat_message', '');
    res.json({ ok: true, chatMessage: formatChat(created) });
  } catch (err) {
    res.status(500).json({ ok: false, error: err.message });
  }
});

// --- Events CRUD (Web Admin <-> MongoDB <-> Unity Client) ---
app.get('/api/events', async (req, res) => {
  try {
    const filter = req.query.all === 'true' ? {} : { isActive: true };
    const docs = await GameEvent.find(filter).sort({ createdAt: -1 }).lean();
    res.json({ ok: true, events: docs.map(formatEvent) });
  } catch (err) {
    res.status(500).json({ ok: false, error: err.message });
  }
});

app.post('/api/events', async (req, res) => {
  try {
    const b = req.body || {};
    if (!b.name || !String(b.name).trim()) {
      return res.status(400).json({ ok: false, error: 'Event name is required' });
    }
    const doc = await GameEvent.create({
      id: Number(b.id || Date.now() % 100000),
      name: String(b.name).trim(),
      desc: String(b.desc || '').trim(),
      type: b.type || 'ECarnival',
      bannerType: b.bannerType || 'Festival',
      rewardDiamonds: Number(b.rewardDiamonds ?? 300),
      rewardGold: Number(b.rewardGold ?? 50000),
      rewardStamina: Number(b.rewardStamina ?? 0),
      rewardItemName: b.rewardItemName || '',
      rewardItemCount: Number(b.rewardItemCount ?? 0),
      startTime: b.startTime || new Date().toISOString().slice(0, 10),
      endTime: b.endTime || '2027-12-31',
      isActive: b.isActive !== undefined ? Boolean(b.isActive) : true,
    });
    broadcastWs('events_updated', `New Server Event Live: ${doc.name}!`);
    res.status(201).json({ ok: true, event: formatEvent(doc) });
  } catch (err) {
    res.status(500).json({ ok: false, error: err.message });
  }
});

app.put('/api/events/:id', async (req, res) => {
  try {
    const doc = await GameEvent.findByIdAndUpdate(req.params.id, { $set: req.body }, { new: true });
    if (!doc) return res.status(404).json({ ok: false, error: 'Event not found' });
    broadcastWs('events_updated', `Server Event Updated: ${doc.name}`);
    res.json({ ok: true, event: formatEvent(doc) });
  } catch (err) {
    res.status(500).json({ ok: false, error: err.message });
  }
});

app.delete('/api/events/:id', async (req, res) => {
  try {
    await GameEvent.findByIdAndDelete(req.params.id);
    broadcastWs('events_updated', '');
    res.json({ ok: true });
  } catch (err) {
    res.status(500).json({ ok: false, error: err.message });
  }
});

// --- Exciting Activities Full CRUD (Categories, Banners, Tasks & Rewards) ---
app.get('/api/activities', async (req, res) => {
  try {
    const filter = req.query.all === 'true' ? {} : { isActive: true };
    const docs = await ActivityCategory.find(filter).sort({ sortOrder: 1, id: 1 }).lean();
    res.json({ ok: true, activities: docs.map(formatActivity) });
  } catch (err) {
    res.status(500).json({ ok: false, error: err.message });
  }
});

app.post('/api/activities', async (req, res) => {
  try {
    const b = req.body || {};
    if (!b.name || !String(b.name).trim()) {
      return res.status(400).json({ ok: false, error: 'Activity category name is required' });
    }
    const count = await ActivityCategory.countDocuments();
    const doc = await ActivityCategory.create({
      id: Number(b.id || (5000 + (Date.now() % 40000))),
      type: String(b.type || 'ECharge'),
      name: String(b.name).trim(),
      desc: String(b.desc || '').trim(),
      bannerKey: String(b.bannerKey || 'default'),
      isPermanent: b.isPermanent !== undefined ? Boolean(b.isPermanent) : true,
      spanMinutes: Number(b.spanMinutes || 0),
      sortOrder: b.sortOrder !== undefined ? Number(b.sortOrder) : count,
      isActive: b.isActive !== undefined ? Boolean(b.isActive) : true,
      tasks: Array.isArray(b.tasks) ? b.tasks : [],
    });
    broadcastWs('activities_updated', `Exciting Activity Added: ${doc.name}`);
    res.status(201).json({ ok: true, activity: formatActivity(doc) });
  } catch (err) {
    res.status(500).json({ ok: false, error: err.message });
  }
});

app.put('/api/activities/:id', async (req, res) => {
  try {
    const b = req.body || {};
    const update = {};
    if (b.name !== undefined) update.name = String(b.name).trim();
    if (b.type !== undefined) update.type = String(b.type);
    if (b.desc !== undefined) update.desc = String(b.desc);
    if (b.bannerKey !== undefined) update.bannerKey = String(b.bannerKey || 'default');
    if (b.isPermanent !== undefined) update.isPermanent = Boolean(b.isPermanent);
    if (b.spanMinutes !== undefined) update.spanMinutes = Number(b.spanMinutes || 0);
    if (b.sortOrder !== undefined) update.sortOrder = Number(b.sortOrder || 0);
    if (b.isActive !== undefined) update.isActive = Boolean(b.isActive);
    if (Array.isArray(b.tasks)) update.tasks = b.tasks;

    const doc = await ActivityCategory.findByIdAndUpdate(req.params.id, { $set: update }, { new: true });
    if (!doc) return res.status(404).json({ ok: false, error: 'Activity not found' });
    broadcastWs('activities_updated', `Exciting Activity Updated: ${doc.name}`);
    res.json({ ok: true, activity: formatActivity(doc) });
  } catch (err) {
    res.status(500).json({ ok: false, error: err.message });
  }
});

app.delete('/api/activities/:id', async (req, res) => {
  try {
    await ActivityCategory.findByIdAndDelete(req.params.id);
    broadcastWs('activities_updated', 'Exciting Activity Removed');
    res.json({ ok: true });
  } catch (err) {
    res.status(500).json({ ok: false, error: err.message });
  }
});

app.post('/api/activities/reset-defaults', async (req, res) => {
  try {
    await ActivityCategory.deleteMany({});
    const seedActs = (activitiesDb.activities || []).map((a, idx) => ({
      id: Number(a.id || idx + 1),
      type: a.type || 'ECharge',
      name: a.name || `Activity #${idx + 1}`,
      desc: a.desc || '',
      bannerKey: a.bannerKey || 'default',
      isPermanent: Boolean(a.isPermanent),
      spanMinutes: Number(a.spanMinutes || 0),
      sortOrder: idx,
      isActive: true,
      tasks: Array.isArray(a.tasks) ? a.tasks : [],
    }));
    if (seedActs.length > 0) await ActivityCategory.insertMany(seedActs);
    const docs = await ActivityCategory.find().sort({ sortOrder: 1, id: 1 }).lean();
    broadcastWs('activities_updated', 'Exciting Activities restored to defaults');
    res.json({ ok: true, activities: docs.map(formatActivity) });
  } catch (err) {
    res.status(500).json({ ok: false, error: err.message });
  }
});

// --- 7-Days Gift (Claim Mew) CRUD ---
app.get('/api/seven-day-gift', async (req, res) => {
  try {
    const docs = await SevenDayGift.find().sort({ day: 1 }).lean();
    res.json({ ok: true, days: docs });
  } catch (err) {
    res.status(500).json({ ok: false, error: err.message });
  }
});

app.put('/api/seven-day-gift/:day', async (req, res) => {
  try {
    const dayNum = Number(req.params.day);
    const b = req.body || {};
    const update = {
      day: dayNum,
      label: String(b.label || `Day ${dayNum}`).trim(),
      rewards: Array.isArray(b.rewards)
        ? b.rewards.map((rw) => ({
            rewardType: Number(rw.rewardType ?? 0),
            rewardId: Number(rw.rewardId ?? 1),
            name: String(rw.name || 'Reward'),
            num: Math.max(1, Number(rw.num || 1)),
            quality: Math.min(5, Math.max(1, Number(rw.quality || 3))),
            iconKey: String(rw.iconKey || ''),
            hasBlueFlame: Boolean(rw.hasBlueFlame),
          }))
        : [],
    };
    const doc = await SevenDayGift.findOneAndUpdate(
      { day: dayNum },
      { $set: update },
      { new: true, upsert: true }
    );
    broadcastWs('seven_day_gift_updated', `7-Days Gift (Day ${dayNum}) Updated!`);
    res.json({ ok: true, day: doc });
  } catch (err) {
    res.status(500).json({ ok: false, error: err.message });
  }
});

app.post('/api/seven-day-gift/reset-defaults', async (req, res) => {
  try {
    await SevenDayGift.deleteMany({});
    if (Array.isArray(sevenDayDb.days) && sevenDayDb.days.length > 0) {
      await SevenDayGift.insertMany(sevenDayDb.days);
    }
    const docs = await SevenDayGift.find().sort({ day: 1 }).lean();
    broadcastWs('seven_day_gift_updated', '7-Days Gift restored to UPK defaults');
    res.json({ ok: true, days: docs });
  } catch (err) {
    res.status(500).json({ ok: false, error: err.message });
  }
});

// --- Players Management (Web Admin <-> MongoDB <-> Unity Client) ---
app.get('/api/players', async (req, res) => {
  try {
    const q = String(req.query.q || '').trim();
    const filter = q
      ? {
          $or: [
            { trainerName: { $regex: q, $options: 'i' } },
            { accountCode: { $regex: q, $options: 'i' } },
            { guildName: { $regex: q, $options: 'i' } },
          ],
        }
      : {};
    const players = await Player.find(filter).sort({ updatedAt: -1 }).limit(200).lean();
    res.json({ ok: true, players });
  } catch (err) {
    res.status(500).json({ ok: false, error: err.message });
  }
});

app.put('/api/players/:id', async (req, res) => {
  try {
    const doc = await Player.findByIdAndUpdate(req.params.id, { $set: req.body }, { new: true });
    if (!doc) return res.status(404).json({ ok: false, error: 'Player not found' });
    broadcastWs('player_updated', `Trainer profile synced by Admin (${doc.trainerName})`);
    res.json({ ok: true, player: doc });
  } catch (err) {
    res.status(500).json({ ok: false, error: err.message });
  }
});

app.delete('/api/players/:id', async (req, res) => {
  try {
    await Player.findByIdAndDelete(req.params.id);
    broadcastWs('rankings_updated', '');
    res.json({ ok: true });
  } catch (err) {
    res.status(500).json({ ok: false, error: err.message });
  }
});

// --- Announcements CRUD ---
app.get('/api/announcements', async (req, res) => {
  try {
    const filter = req.query.all === 'true' ? {} : { active: true };
    const announcements = await Announcement.find(filter).sort({ createdAt: -1 }).lean();
    res.json({ ok: true, announcements });
  } catch (err) {
    res.status(500).json({ ok: false, error: err.message });
  }
});

app.post('/api/announcements', async (req, res) => {
  try {
    const b = req.body || {};
    const doc = await Announcement.create({
      title: String(b.title || 'System Notice').trim(),
      content: String(b.content || '').trim(),
      priority: b.priority || 'Important',
      active: b.active !== undefined ? Boolean(b.active) : true,
    });
    broadcastWs('announcements_updated', `Notice: ${doc.title}`);
    res.status(201).json({ ok: true, announcement: doc });
  } catch (err) {
    res.status(500).json({ ok: false, error: err.message });
  }
});

app.put('/api/announcements/:id', async (req, res) => {
  try {
    const doc = await Announcement.findByIdAndUpdate(req.params.id, { $set: req.body }, { new: true });
    broadcastWs('announcements_updated', '');
    res.json({ ok: true, announcement: doc });
  } catch (err) {
    res.status(500).json({ ok: false, error: err.message });
  }
});

app.delete('/api/announcements/:id', async (req, res) => {
  try {
    await Announcement.findByIdAndDelete(req.params.id);
    broadcastWs('announcements_updated', '');
    res.json({ ok: true });
  } catch (err) {
    res.status(500).json({ ok: false, error: err.message });
  }
});

// --- Server Mails CRUD ---
app.get('/api/mails', async (req, res) => {
  try {
    const acct = String(req.query.accountCode || '').trim();
    const filter =
      req.query.all === 'true' || !acct
        ? {}
        : { $or: [{ targetAccountCode: 'ALL' }, { targetAccountCode: acct }] };
    const docs = await ServerMail.find(filter).sort({ createdAt: -1 }).limit(100).lean();
    res.json({ ok: true, mails: docs.map(formatMail) });
  } catch (err) {
    res.status(500).json({ ok: false, error: err.message });
  }
});

app.get('/api/catalog/gift-pets', (req, res) => {
  res.json({ ok: true, items: (pokedexDb.monsters || []).filter(m => Number(m.petId) > 0).map(m => ({ petId: Number(m.petId), name: m.name })) });
});

app.post('/api/client/pet-mails/:id/claim', async (req, res) => {
  try {
    const accountCode = typeof req.body?.accountCode === 'string' ? req.body.accountCode.trim() : '';
    if (!accountCode || accountCode === 'ALL' || !mongoose.isObjectIdOrHexString(req.params.id)) return res.status(400).json({ ok: false, error: 'Invalid account or mail' });
    const mail = await ServerMail.findOne({ _id: req.params.id, rewardPetId: { $gt: 0 }, targetAccountCode: { $in: ['ALL', accountCode] } }).lean();
    if (!mail) return res.status(404).json({ ok: false, error: 'Gift unavailable for this account' });
    const receipt = String(mail._id);
    const updated = await Player.updateOne({ accountCode, isBanned: { $ne: true }, petMailReceipts: { $ne: receipt } }, { $addToSet: { petMailReceipts: receipt, giftedPetIds: mail.rewardPetId } });
    if (!updated.modifiedCount && !await Player.exists({ accountCode, isBanned: { $ne: true }, petMailReceipts: receipt })) return res.status(403).json({ ok: false, error: 'Account unavailable' });
    res.json({ ok: true, petId: mail.rewardPetId, alreadyClaimed: !updated.modifiedCount });
  } catch (err) { res.status(500).json({ ok: false, error: err.message }); }
});

// A receipt and its progression update are committed to one player document together.
app.post('/api/client/exp-mails/:id/claim', async (req, res) => {
  try {
    const accountCode = typeof req.body?.accountCode === 'string' ? req.body.accountCode.trim() : '';
    if (!accountCode || accountCode === 'ALL' || !mongoose.isObjectIdOrHexString(req.params.id)) return res.status(400).json({ ok: false, error: 'Invalid account or mail' });
    const mail = await ServerMail.findOne({ _id: req.params.id, rewardExp: { $gt: 0 }, targetAccountCode: { $in: ['ALL', accountCode] } }).lean();
    if (!mail) return res.status(404).json({ ok: false, error: 'EXP gift unavailable' });
    const receipt = String(mail._id);
    for (let attempt = 0; attempt < 8; attempt++) {
      const p = await Player.findOne({ accountCode, isBanned: { $ne: true } }).lean();
      if (!p) return res.status(403).json({ ok: false, error: 'Account unavailable' });
      if (p.expMailReceipts?.includes(receipt)) return res.json({ ok: true, alreadyClaimed: true, level: p.level, exp: p.exp, expMax: p.expMax, expRevision: p.expRevision });
      let level = p.level, exp = (p.exp ?? 1180) + mail.rewardExp, expMax = p.expMax ?? 2200;
      if (!Number.isSafeInteger(level) || level < 1 || !Number.isSafeInteger(expMax) || expMax < 1) throw new Error('Invalid trainer progression');
      while (exp >= expMax) { exp -= expMax; expMax = 200 + (++level) * 80; }
      const updated = await Player.updateOne({ _id: p._id, isBanned: { $ne: true }, level: p.level, exp: p.exp ?? null, expMax: p.expMax ?? null, expRevision: p.expRevision ?? null, expMailReceipts: { $ne: receipt } }, { $set: { level, exp, expMax }, $inc: { expRevision: 1 }, $addToSet: { expMailReceipts: receipt } });
      if (updated.modifiedCount) return res.json({ ok: true, alreadyClaimed: false, level, exp, expMax, expRevision: (p.expRevision || 0) + 1 });
    }
    res.status(409).json({ ok: false, error: 'Trainer is busy; retry claim' });
  } catch (err) { res.status(500).json({ ok: false, error: err.message }); }
});

app.post('/api/mails', async (req, res) => {
  try {
    const b = req.body || {};
    const petId = Number(b.rewardPetId ?? 0);
    const pet = petId === 0 ? null : (pokedexDb.monsters || []).find(m => Number(m.petId) === petId);
    if (petId !== 0 && !pet) return res.status(400).json({ ok: false, error: 'Pokémon không có trong Pokédex' });
    const rewardExp = b.rewardExp ?? 0;
    if (!Number.isSafeInteger(rewardExp) || rewardExp < 0 || rewardExp > 1000000 || (rewardExp && pet)) return res.status(400).json({ ok: false, error: 'EXP phải là số nguyên 0–1.000.000; gửi pet bằng thư riêng.' });
    const gift = pet ? { rewardPetId: petId, rewardPetName: pet.name } : {};
    const doc = await ServerMail.create({
      ...gift, rewardExp,
      id: Date.now() % 100000,
      targetAccountCode: String(b.targetAccountCode || 'ALL').trim() || 'ALL',
      title: String(b.title || 'System Reward Mail').trim(),
      sender: String(b.sender || 'Administrator').trim(),
      content: String(b.content || '').trim(),
      attSummary: pet || rewardExp ? '' : String(b.attSummary || '').trim(),
      rewardDiamonds: pet || rewardExp ? 0 : Number(b.rewardDiamonds ?? 200),
      rewardGold: pet || rewardExp ? 0 : Number(b.rewardGold ?? 25000),
    });
    broadcastWs('mails_updated', `New Mail Arrived: ${doc.title}`);
    res.status(201).json({ ok: true, mail: formatMail(doc) });
  } catch (err) {
    res.status(500).json({ ok: false, error: err.message });
  }
});

app.delete('/api/mails/:id', async (req, res) => {
  try {
    await ServerMail.findByIdAndDelete(req.params.id);
    broadcastWs('mails_updated', '');
    res.json({ ok: true });
  } catch (err) {
    res.status(500).json({ ok: false, error: err.message });
  }
});

// --- Shop Goods CRUD ---
app.get('/api/shop', async (req, res) => {
  try {
    const filter = req.query.all === 'true' ? {} : { isActive: true };
    const shopGoods = await ShopGood.find(filter).sort({ createdAt: -1 }).limit(200).lean();
    res.json({ ok: true, shopGoods });
  } catch (err) {
    res.status(500).json({ ok: false, error: err.message });
  }
});

app.post('/api/shop', async (req, res) => {
  try {
    const b = req.body || {};
    const doc = await ShopGood.create({
      id: Date.now() % 1000000,
      itemId: Number(b.itemId || 10001),
      name: String(b.name || 'New Shop Item').trim(),
      coin: Number(b.coin || 0),
      rmb: Number(b.rmb || 0),
      pvp: Number(b.pvp || 0),
      guild: Number(b.guild || 0),
      iconKey: b.iconKey || '',
      isActive: b.isActive !== undefined ? Boolean(b.isActive) : true,
    });
    broadcastWs('shop_updated', '');
    res.status(201).json({ ok: true, shopGood: doc });
  } catch (err) {
    res.status(500).json({ ok: false, error: err.message });
  }
});

app.put('/api/shop/:id', async (req, res) => {
  try {
    const doc = await ShopGood.findByIdAndUpdate(req.params.id, { $set: req.body }, { new: true });
    broadcastWs('shop_updated', '');
    res.json({ ok: true, shopGood: doc });
  } catch (err) {
    res.status(500).json({ ok: false, error: err.message });
  }
});

app.delete('/api/shop/:id', async (req, res) => {
  try {
    await ShopGood.findByIdAndDelete(req.params.id);
    broadcastWs('shop_updated', '');
    res.json({ ok: true });
  } catch (err) {
    res.status(500).json({ ok: false, error: err.message });
  }
});

// --- Rankings & Chat ---
app.get('/api/rankings', async (req, res) => {
  try {
    const rankings = await buildRankingsList(50);
    res.json({ ok: true, rankings });
  } catch (err) {
    res.status(500).json({ ok: false, error: err.message });
  }
});

app.get('/api/chat', async (req, res) => {
  try {
    const docs = await ChatMessage.find().sort({ createdAt: -1 }).limit(60).lean();
    res.json({ ok: true, chat: docs.map(formatChat) });
  } catch (err) {
    res.status(500).json({ ok: false, error: err.message });
  }
});

app.delete('/api/chat/:id', async (req, res) => {
  try {
    await ChatMessage.findByIdAndDelete(req.params.id);
    broadcastWs('chat_message', '');
    res.json({ ok: true });
  } catch (err) {
    res.status(500).json({ ok: false, error: err.message });
  }
});

// --- Authentic Game Reference Catalogs (PokéDex, Bag Items, Stickers) ---
app.get('/api/catalog/pokedex', (req, res) => {
  const q = String(req.query.q || '').trim().toLowerCase();
  const mode = req.query.mode === 'dynamax' ? 'dynamax' : 'monsters';
  const src = mode === 'dynamax' ? pokedexDb.dynamax || [] : pokedexDb.monsters || [];
  const filtered = q
    ? src.filter(
        (m) =>
          String(m.name || '').toLowerCase().includes(q) ||
          String(m.petId || '').includes(q) ||
          String(m.rarity || '').toLowerCase().includes(q)
      )
    : src;
  res.json({ ok: true, total: filtered.length, items: filtered.slice(0, 120) });
});

app.get('/api/catalog/bag', (req, res) => {
  const q = String(req.query.q || '').trim().toLowerCase();
  const tab = String(req.query.tab || '').trim();
  let src = bagDb.items || [];
  if (tab) src = src.filter((x) => x.bagTab === tab);
  if (q) {
    src = src.filter(
      (x) =>
        String(x.name || '').toLowerCase().includes(q) ||
        String(x.uid || '').toLowerCase().includes(q) ||
        String(x.category || '').toLowerCase().includes(q)
    );
  }
  res.json({ ok: true, total: src.length, items: src.slice(0, 120) });
});

// Serve compiled React Web Admin at / so http://localhost:5000 also hosts Web Admin directly
const ADMIN_DIST_DIR = path.resolve(__dirname, '../../admin/dist');
if (fs.existsSync(ADMIN_DIST_DIR)) {
  app.use(express.static(ADMIN_DIST_DIR));
  app.get(/^\/(?!api|ws).*/, (req, res) => {
    res.sendFile(path.join(ADMIN_DIST_DIR, 'index.html'));
  });
}

// Connect to MongoDB (Primary: .env MONGODB_URI Atlas; Fallback if IP not yet whitelisted: Persistent Local mongod)
async function startServer() {
  try {
    console.log('[MongoDB] Connecting to MONGODB_URI from server/.env...');
    await mongoose.connect(MONGODB_URI, { serverSelectionTimeoutMS: 6500 });
    activeMongoMode = 'MongoDB Atlas Cloud';
    console.log(`[MongoDB] Connected directly to MongoDB Atlas ("${mongoose.connection.name}")!`);
  } catch (atlasErr) {
    console.warn(`[MongoDB] Atlas connection blocked (${atlasErr.message.split('\n')[0]}).`);
    console.log('[MongoDB] Starting real persistent local MongoDB (WiredTiger) while Atlas IP whitelist is pending...');
    const { MongoMemoryServer } = require('mongodb-memory-server');
    const localDbDir = path.resolve(__dirname, '../mongodb_data');
    fs.mkdirSync(localDbDir, { recursive: true });
    const mongod = await MongoMemoryServer.create({
      instance: {
        dbName: 'pokemon',
        dbPath: localDbDir,
        storageEngine: 'wiredTiger',
      },
    });
    const localUri = mongod.getUri('pokemon');
    await mongoose.connect(localUri);
    activeMongoMode = 'Local MongoDB (mongod WiredTiger)';
    console.log(`[MongoDB] Connected to persistent local MongoDB at ${localUri}`);
  }

  await seedInitialDatabaseIfEmpty();
  server.listen(PORT, '127.0.0.1', () => {
    console.log(`[GameServer] Listening on http://localhost:${PORT} (WebSocket: ws://localhost:${PORT}/ws)`);
  });
}

startServer().catch((err) => {
  console.error('[FATAL] Failed starting server:', err);
  process.exit(1);
});
