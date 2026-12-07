import React, { useEffect, useState, useCallback } from 'react';
import ActivitiesManager from './ActivitiesManager';
import SevenDayGiftManager from './SevenDayGiftManager';
import {
  Activity,
  Bell,
  Calendar,
  Database,
  Gift,
  Mail,
  MessageSquare,
  Plus,
  RefreshCw,
  Search,
  Send,
  ShieldAlert,
  ShoppingBag,
  Sparkles,
  Trash2,
  Users,
  Edit3,
  CheckCircle2,
  XCircle,
} from 'lucide-react';

const API_BASE = import.meta.env.VITE_API_BASE_URL || 'http://localhost:5000/api';
const WS_URL = import.meta.env.VITE_WS_URL || 'ws://localhost:5000/ws';

export default function App() {
  const [activeTab, setActiveTab] = useState('dashboard');
  const [serverOnline, setServerOnline] = useState(false);
  const [wsConnected, setWsConnected] = useState(false);
  const [toast, setToast] = useState('');

  // Live MongoDB States (100% fetched from Game Server — zero mock data)
  const [dashboard, setDashboard] = useState(null);
  const [events, setEvents] = useState([]);
  const [activities, setActivities] = useState([]);
  const [sevenDayGift, setSevenDayGift] = useState([]);
  const [players, setPlayers] = useState([]);
  const [mails, setMails] = useState([]);
  const [giftPets, setGiftPets] = useState([]);
  const [shopGoods, setShopGoods] = useState([]);
  const [announcements, setAnnouncements] = useState([]);
  const [chatList, setChatList] = useState([]);
  const [pokedexCatalog, setPokedexCatalog] = useState({ total: 0, items: [] });
  const [bagCatalog, setBagCatalog] = useState({ total: 0, items: [] });

  // Filters & Forms
  const [playerQuery, setPlayerQuery] = useState('');
  const [editingPlayer, setEditingPlayer] = useState(null);

  const [eventForm, setEventForm] = useState({
    name: '',
    type: 'ECarnival',
    desc: '',
    rewardDiamonds: 500,
    rewardGold: 50000,
    rewardStamina: 60,
    rewardItemName: 'Mega Evolve Stone',
    rewardItemCount: 10,
    startTime: new Date().toISOString().slice(0, 10),
    endTime: '2027-12-31',
    isActive: true,
  });

  const [mailForm, setMailForm] = useState({
    rewardPetId: 0, rewardExp: 0,
    targetAccountCode: 'ALL',
    sender: 'Dr.Syca (Admin)',
    title: '',
    content: '',
    attSummary: 'Breakthrough Card x20',
    rewardDiamonds: 300,
    rewardGold: 50000,
  });

  const [shopForm, setShopForm] = useState({
    itemId: 10005,
    name: '',
    rmb: 120,
    coin: 0,
    pvp: 0,
    guild: 0,
  });

  const [annForm, setAnnForm] = useState({
    title: '',
    content: '',
    priority: 'Important',
    active: true,
  });

  const [adminBroadcastMsg, setAdminBroadcastMsg] = useState('');
  const [catalogMode, setCatalogMode] = useState('monsters');
  const [catalogSearch, setCatalogSearch] = useState('');

  const notify = (msg) => {
    setToast(msg);
    setTimeout(() => setToast(''), 3800);
  };

  const apiFetch = useCallback(async (path, options = {}) => {
    const res = await fetch(`${API_BASE}${path}`, {
      headers: { 'Content-Type': 'application/json' },
      ...options,
    });
    const data = await res.json();
    if (!res.ok || data.ok === false) {
      throw new Error(data.error || `HTTP ${res.status}`);
    }
    return data;
  }, []);

  const loadAllLiveData = useCallback(async () => {
    try {
      const [dashRes, evRes, actRes, sdgRes, plRes, mlRes, shRes, annRes, chRes] = await Promise.all([
        apiFetch('/stats/dashboard'),
        apiFetch('/events?all=true'),
        apiFetch('/activities?all=true'),
        apiFetch('/seven-day-gift'),
        apiFetch(`/players?q=${encodeURIComponent(playerQuery)}`),
        apiFetch('/mails?all=true'),
        apiFetch('/shop?all=true'),
        apiFetch('/announcements?all=true'),
        apiFetch('/chat'),
      ]);
      setServerOnline(true);
      setDashboard(dashRes);
      setEvents(evRes.events || []);
      setActivities(actRes.activities || []);
      setSevenDayGift(sdgRes.days || []);
      setPlayers(plRes.players || []);
      setMails(mlRes.mails || []);
      setShopGoods(shRes.shopGoods || []);
      setAnnouncements(annRes.announcements || []);
      setChatList(chRes.chat || []);
    } catch {
      setServerOnline(false);
    }
  }, [apiFetch, playerQuery]);

  const loadCatalog = useCallback(async () => {
    try {
      if (catalogMode === 'bag') {
        const res = await apiFetch(`/catalog/bag?q=${encodeURIComponent(catalogSearch)}`);
        setBagCatalog({ total: res.total, items: res.items || [] });
      } else {
        const res = await apiFetch(
          `/catalog/pokedex?mode=${catalogMode}&q=${encodeURIComponent(catalogSearch)}`
        );
        setPokedexCatalog({ total: res.total, items: res.items || [] });
      }
    } catch {
      // ignore if server offline
    }
  }, [apiFetch, catalogMode, catalogSearch]);

  useEffect(() => {
    loadAllLiveData();
  }, [loadAllLiveData]);

  useEffect(() => {
    if (activeTab === 'catalog') {
      loadCatalog();
    }
  }, [activeTab, loadCatalog]);

  // Real-time WebSocket subscription to Game Server
  useEffect(() => {
    let ws;
    let retryTimer;

    const connect = () => {
      try {
        ws = new WebSocket(WS_URL);
        ws.onopen = () => setWsConnected(true);
        ws.onmessage = () => {
          loadAllLiveData();
        };
        ws.onclose = () => {
          setWsConnected(false);
          retryTimer = setTimeout(connect, 4000);
        };
        ws.onerror = () => {
          ws.close();
        };
      } catch {
        retryTimer = setTimeout(connect, 4000);
      }
    };

    connect();
    return () => {
      clearTimeout(retryTimer);
      if (ws) ws.close();
    };
  }, [loadAllLiveData]);

  // --- Handlers ---
  const handleCreateEvent = async (e) => {
    e.preventDefault();
    try {
      await apiFetch('/events', {
        method: 'POST',
        body: JSON.stringify(eventForm),
      });
      setEventForm({ ...eventForm, name: '', desc: '' });
      notify('Đã tạo Sự Kiện vào MongoDB và đồng bộ trực tiếp tới Unity Game Client!');
      loadAllLiveData();
    } catch (err) {
      notify(`Lỗi: ${err.message}`);
    }
  };

  const handleToggleEvent = async (ev) => {
    try {
      await apiFetch(`/events/${ev._id}`, {
        method: 'PUT',
        body: JSON.stringify({ isActive: !ev.isActive }),
      });
      notify(`Đã cập nhật trạng thái sự kiện "${ev.name}"`);
      loadAllLiveData();
    } catch (err) {
      notify(`Lỗi: ${err.message}`);
    }
  };

  const handleDeleteEvent = async (id) => {
    try {
      await apiFetch(`/events/${id}`, { method: 'DELETE' });
      notify('Đã xóa sự kiện khỏi MongoDB.');
      loadAllLiveData();
    } catch (err) {
      notify(`Lỗi: ${err.message}`);
    }
  };

  const handleSavePlayer = async (e) => {
    e.preventDefault();
    if (!editingPlayer) return;
    try {
      await apiFetch(`/players/${editingPlayer._id}`, {
        method: 'PUT',
        body: JSON.stringify({
          trainerName: editingPlayer.trainerName,
          level: Number(editingPlayer.level),
          vipLevel: Number(editingPlayer.vipLevel),
          diamonds: Number(editingPlayer.diamonds),
          gold: Number(editingPlayer.gold),
          stamina: Number(editingPlayer.stamina),
          guildName: editingPlayer.guildName,
          isBanned: Boolean(editingPlayer.isBanned),
        }),
      });
      setEditingPlayer(null);
      notify('Đã lưu dữ liệu Trainer vào MongoDB và đồng bộ tới Game Client!');
      loadAllLiveData();
    } catch (err) {
      notify(`Lỗi: ${err.message}`);
    }
  };

  const handleSendMail = async (e) => {
    e.preventDefault();
    try {
      await apiFetch('/mails', {
        method: 'POST',
        body: JSON.stringify(mailForm),
      });
      setMailForm({ ...mailForm, title: '', content: '', rewardPetId: 0, rewardExp: 0 });
      notify('Đã gửi Thư Hệ Thống vào MongoDB và thông báo tới Game Client!');
      loadAllLiveData();
    } catch (err) {
      notify(`Lỗi: ${err.message}`);
    }
  };

  useEffect(() => {
    if (activeTab === 'mails') apiFetch('/catalog/gift-pets').then(data => setGiftPets(data.items)).catch(err => setToast(err.message));
  }, [activeTab, apiFetch]);

  const handleCreateShopGood = async (e) => {
    e.preventDefault();
    try {
      await apiFetch('/shop', {
        method: 'POST',
        body: JSON.stringify(shopForm),
      });
      setShopForm({ ...shopForm, name: '' });
      notify('Đã thêm vật phẩm Cửa Hàng vào MongoDB!');
      loadAllLiveData();
    } catch (err) {
      notify(`Lỗi: ${err.message}`);
    }
  };

  const handleCreateAnnouncement = async (e) => {
    e.preventDefault();
    try {
      await apiFetch('/announcements', {
        method: 'POST',
        body: JSON.stringify(annForm),
      });
      setAnnForm({ ...annForm, title: '', content: '' });
      notify('Đã đăng Thông Báo Server trực tiếp vào Game Client!');
      loadAllLiveData();
    } catch (err) {
      notify(`Lỗi: ${err.message}`);
    }
  };

  const handleSendBroadcastChat = async (e) => {
    e.preventDefault();
    if (!adminBroadcastMsg.trim()) return;
    try {
      await apiFetch('/client/chat', {
        method: 'POST',
        body: JSON.stringify({
          accountCode: 'ADMIN#001',
          channel: 'System',
          senderName: 'GM_System',
          senderLevel: 100,
          senderVip: 20,
          message: adminBroadcastMsg.trim(),
        }),
      });
      setAdminBroadcastMsg('');
      notify('Đã phát thông báo lên Kênh Chat Thế Giới trong Game!');
      loadAllLiveData();
    } catch (err) {
      notify(`Lỗi: ${err.message}`);
    }
  };

  const navItems = [
    { id: 'dashboard', label: 'Tổng Quan Hệ Thống', icon: Activity },
    { id: 'events', label: 'Quản Lý Sự Kiện (Live)', icon: Calendar },
    { id: 'players', label: 'Người Chơi (Trainers)', icon: Users },
    { id: 'mails', label: 'Gửi Thư & Phát Quà', icon: Mail },
    { id: 'shop', label: 'Cửa Hàng Vật Phẩm', icon: ShoppingBag },
    { id: 'announcements', label: 'Thông Báo & Kênh Chat', icon: Bell },
    { id: 'catalog', label: 'Dữ Liệu Gốc PokéDex & Bag', icon: Database },
  ];

  const m = dashboard?.metrics || {};

  return (
    <div className="min-h-screen flex bg-slate-950 text-slate-100">
      {/* Left Sidebar */}
      <aside className="w-72 bg-slate-900 border-r border-slate-800 flex flex-col">
        <div className="p-5 border-b border-slate-800">
          <div className="flex items-center gap-3">
            <div className="w-10 h-10 rounded-xl bg-gradient-to-br from-cyan-400 to-blue-600 flex items-center justify-center shadow-lg shadow-cyan-500/20">
              <Sparkles className="w-6 h-6 text-slate-950" />
            </div>
            <div>
              <h1 className="font-bold text-lg tracking-wide text-white">PokéMaster Admin</h1>
              <p className="text-xs text-cyan-400">Node.js • MongoDB • Unity Live</p>
            </div>
          </div>

          <div className="mt-4 flex flex-col gap-1.5 text-xs bg-slate-950/70 p-3 rounded-lg border border-slate-800">
            <div className="flex items-center justify-between">
              <span className="text-slate-400">MongoDB & API:</span>
              <span className={serverOnline ? 'text-emerald-400 font-semibold' : 'text-rose-400 font-semibold'}>
                {serverOnline ? 'Connected' : 'Offline'}
              </span>
            </div>
            <div className="flex items-center justify-between">
              <span className="text-slate-400">WebSocket Sync:</span>
              <span className={wsConnected ? 'text-cyan-400 font-semibold' : 'text-amber-400 font-semibold'}>
                {wsConnected ? 'Live Push Active' : 'Reconnecting'}
              </span>
            </div>
          </div>
        </div>

        <nav className="flex-1 p-3 space-y-1">
          {navItems.map((item) => {
            const Icon = item.icon;
            const active = activeTab === item.id;
            return (
              <button
                key={item.id}
                onClick={() => setActiveTab(item.id)}
                className={`w-full flex items-center gap-3 px-3.5 py-2.5 rounded-lg text-sm font-medium transition ${
                  active
                    ? 'bg-cyan-500/15 text-cyan-300 border border-cyan-500/40'
                    : 'text-slate-400 hover:bg-slate-800/70 hover:text-slate-200'
                }`}
              >
                <Icon className="w-4 h-4" />
                {item.label}
              </button>
            );
          })}
        </nav>

        <div className="p-4 border-t border-slate-800">
          <button
            onClick={loadAllLiveData}
            className="w-full flex items-center justify-center gap-2 py-2 px-3 rounded-lg bg-slate-800 hover:bg-slate-700 text-xs font-semibold text-cyan-300 transition"
          >
            <RefreshCw className="w-3.5 h-3.5" />
            Đồng Bộ Dữ Liệu MongoDB
          </button>
        </div>
      </aside>

      {/* Main Content */}
      <main className="flex-1 p-8 overflow-y-auto">
        {toast && (
          <div className="fixed top-5 right-6 z-50 bg-emerald-500/20 border border-emerald-400/60 text-emerald-200 px-4 py-3 rounded-xl shadow-2xl backdrop-blur-md text-sm font-medium">
            {toast}
          </div>
        )}

        {/* TAB 1: DASHBOARD */}
        {activeTab === 'dashboard' && (
          <div className="space-y-6">
            <div>
              <h2 className="text-2xl font-bold text-white">Bảng Điều Khiển Hệ Thống Trực Tuyến</h2>
              <p className="text-sm text-slate-400 mt-1">
                Quản lý dữ liệu thực tế lưu trên MongoDB Atlas và đồng bộ thời gian thực với Unity Game Client.
              </p>
            </div>

            <div className="grid grid-cols-2 lg:grid-cols-4 gap-4">
              {[
                { label: 'Người Chơi (MongoDB)', val: m.totalPlayers ?? 0, sub: `WebSocket Clients: ${m.wsClients ?? 0}`, col: 'text-cyan-400' },
                { label: 'Sự Kiện Đang Mở', val: m.activeEvents ?? 0, sub: `Tổng sự kiện: ${m.totalEvents ?? 0}`, col: 'text-emerald-400' },
                { label: 'Thư Hệ Thống & Quà', val: m.totalMails ?? 0, sub: `Cửa hàng: ${m.totalShopGoods ?? 0} món`, col: 'text-amber-400' },
                { label: 'Dữ Liệu Gốc PokéMaster', val: `${(m.catalogPokemon ?? 942) + (m.catalogDynamax ?? 50)}`, sub: `${m.catalogBagItems ?? 5893} Vật phẩm • ${m.catalogStickers ?? 316} Sticker`, col: 'text-purple-400' },
              ].map((card, i) => (
                <div key={i} className="bg-slate-900 border border-slate-800 rounded-xl p-5">
                  <p className="text-xs text-slate-400 font-medium">{card.label}</p>
                  <p className={`text-3xl font-bold mt-2 ${card.col}`}>{card.val}</p>
                  <p className="text-xs text-slate-500 mt-1">{card.sub}</p>
                </div>
              ))}
            </div>

            <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
              <div className="bg-slate-900 border border-slate-800 rounded-xl p-5">
                <h3 className="font-semibold text-white mb-4 flex items-center gap-2">
                  <Users className="w-4 h-4 text-cyan-400" />
                  Người Chơi Hoạt Động Gần Nhất
                </h3>
                <div className="space-y-2.5">
                  {(dashboard?.recentPlayers || []).map((p) => (
                    <div key={p._id} className="flex items-center justify-between bg-slate-950/70 px-4 py-2.5 rounded-lg border border-slate-800/80 text-sm">
                      <div>
                        <span className="font-semibold text-white">{p.trainerName}</span>
                        <span className="text-xs text-slate-400 ml-2">({p.accountCode})</span>
                        <p className="text-xs text-cyan-400">Lv.{p.level} • VIP {p.vipLevel} • CP {Number(p.combatPower || 0).toLocaleString()}</p>
                      </div>
                      <div className="text-right text-xs">
                        <p className="text-amber-300">{Number(p.diamonds || 0).toLocaleString()} Diamonds</p>
                        <p className="text-slate-400">{Number(p.gold || 0).toLocaleString()} Gold</p>
                      </div>
                    </div>
                  ))}
                </div>
              </div>

              <div className="bg-slate-900 border border-slate-800 rounded-xl p-5">
                <h3 className="font-semibold text-white mb-4 flex items-center gap-2">
                  <Calendar className="w-4 h-4 text-emerald-400" />
                  Sự Kiện Đang Đồng Bộ Trong Game
                </h3>
                <div className="space-y-2.5">
                  {(dashboard?.liveEvents || []).map((ev) => (
                    <div key={ev._id} className="flex items-center justify-between bg-slate-950/70 px-4 py-2.5 rounded-lg border border-slate-800/80 text-sm">
                      <div>
                        <span className="font-semibold text-white">{ev.name}</span>
                        <span className="ml-2 text-xs px-2 py-0.5 rounded bg-cyan-500/20 text-cyan-300">{ev.type}</span>
                        <p className="text-xs text-slate-400 line-clamp-1 mt-0.5">{ev.desc}</p>
                      </div>
                      <span className={`text-xs font-semibold ${ev.isActive ? 'text-emerald-400' : 'text-slate-500'}`}>
                        {ev.isActive ? 'Đang Mở' : 'Đã Tắt'}
                      </span>
                    </div>
                  ))}
                </div>
              </div>
            </div>
          </div>
        )}

        {/* TAB 2: EVENTS & EXCITING ACTIVITIES MANAGER */}
        {activeTab === 'events' && (
          <div className="space-y-6">
            <div>
              <h2 className="text-2xl font-bold text-white">Quản Lý Sự Kiện & Exciting Activities (Đồng Bộ Unity Trực Tiếp)</h2>
              <p className="text-sm text-slate-400 mt-1">
                Thêm, sửa, xóa danh mục, banner, nhiệm vụ và phần thưởng ngay tại đây — dữ liệu lưu vào MongoDB và phát sóng qua WebSocket tới cửa sổ Event của Unity Client tức thì.
              </p>
            </div>

            <ActivitiesManager
              activities={activities}
              apiFetch={apiFetch}
              onChanged={loadAllLiveData}
              notify={notify}
            />

            <SevenDayGiftManager
              days={sevenDayGift}
              apiFetch={apiFetch}
              onChanged={loadAllLiveData}
              notify={notify}
            />

            <form onSubmit={handleCreateEvent} className="bg-slate-900 border border-slate-800 rounded-xl p-6 space-y-4">
              <h3 className="font-semibold text-cyan-300 flex items-center gap-2">
                <Plus className="w-4 h-4" /> Tạo Sự Kiện Mới Trên Server
              </h3>
              <div className="grid grid-cols-1 md:grid-cols-3 gap-4">
                <div>
                  <label className="text-xs text-slate-400">Tên Sự Kiện *</label>
                  <input
                    required
                    value={eventForm.name}
                    onChange={(e) => setEventForm({ ...eventForm, name: e.target.value })}
                    placeholder="VD: Lễ Hội Cộng Hưởng Dynamax"
                    className="w-full mt-1 bg-slate-950 border border-slate-700 rounded-lg px-3 py-2 text-sm"
                  />
                </div>
                <div>
                  <label className="text-xs text-slate-400">Loại Sự Kiện (UPK Type)</label>
                  <select
                    value={eventForm.type}
                    onChange={(e) => setEventForm({ ...eventForm, type: e.target.value })}
                    className="w-full mt-1 bg-slate-950 border border-slate-700 rounded-lg px-3 py-2 text-sm"
                  >
                    <option value="ECarnival">ECarnival (Lễ Hội Server)</option>
                    <option value="ELevelUp">ELevelUp (Đua Cấp)</option>
                    <option value="ELogin">ELogin (Đăng Nhập Nhận Quà)</option>
                    <option value="EWorldBoss">EWorldBoss (Săn Boss Thế Giới)</option>
                  </select>
                </div>
                <div className="grid grid-cols-2 gap-2">
                  <div>
                    <label className="text-xs text-slate-400">Ngày Bắt Đầu</label>
                    <input
                      type="date"
                      value={eventForm.startTime}
                      onChange={(e) => setEventForm({ ...eventForm, startTime: e.target.value })}
                      className="w-full mt-1 bg-slate-950 border border-slate-700 rounded-lg px-2.5 py-2 text-sm"
                    />
                  </div>
                  <div>
                    <label className="text-xs text-slate-400">Ngày Kết Thúc</label>
                    <input
                      type="date"
                      value={eventForm.endTime}
                      onChange={(e) => setEventForm({ ...eventForm, endTime: e.target.value })}
                      className="w-full mt-1 bg-slate-950 border border-slate-700 rounded-lg px-2.5 py-2 text-sm"
                    />
                  </div>
                </div>
              </div>

              <div>
                <label className="text-xs text-slate-400">Mô Tả Chi Tiết Hiển Thị Trong Game *</label>
                <input
                  required
                  value={eventForm.desc}
                  onChange={(e) => setEventForm({ ...eventForm, desc: e.target.value })}
                  placeholder="Nội dung chi tiết sự kiện sẽ hiển thị trong mục Event của Game Client..."
                  className="w-full mt-1 bg-slate-950 border border-slate-700 rounded-lg px-3 py-2 text-sm"
                />
              </div>

              <div className="grid grid-cols-2 md:grid-cols-5 gap-3">
                <div>
                  <label className="text-xs text-slate-400">Thưởng Kim Cương</label>
                  <input
                    type="number"
                    value={eventForm.rewardDiamonds}
                    onChange={(e) => setEventForm({ ...eventForm, rewardDiamonds: Number(e.target.value) })}
                    className="w-full mt-1 bg-slate-950 border border-slate-700 rounded-lg px-3 py-2 text-sm"
                  />
                </div>
                <div>
                  <label className="text-xs text-slate-400">Thưởng Vàng (Gold)</label>
                  <input
                    type="number"
                    value={eventForm.rewardGold}
                    onChange={(e) => setEventForm({ ...eventForm, rewardGold: Number(e.target.value) })}
                    className="w-full mt-1 bg-slate-950 border border-slate-700 rounded-lg px-3 py-2 text-sm"
                  />
                </div>
                <div>
                  <label className="text-xs text-slate-400">Thưởng Thể Lực (VIT)</label>
                  <input
                    type="number"
                    value={eventForm.rewardStamina}
                    onChange={(e) => setEventForm({ ...eventForm, rewardStamina: Number(e.target.value) })}
                    className="w-full mt-1 bg-slate-950 border border-slate-700 rounded-lg px-3 py-2 text-sm"
                  />
                </div>
                <div>
                  <label className="text-xs text-slate-400">Tên Vật Phẩm Kèm</label>
                  <input
                    value={eventForm.rewardItemName}
                    onChange={(e) => setEventForm({ ...eventForm, rewardItemName: e.target.value })}
                    className="w-full mt-1 bg-slate-950 border border-slate-700 rounded-lg px-3 py-2 text-sm"
                  />
                </div>
                <div>
                  <label className="text-xs text-slate-400">Số Lượng Vật Phẩm</label>
                  <input
                    type="number"
                    value={eventForm.rewardItemCount}
                    onChange={(e) => setEventForm({ ...eventForm, rewardItemCount: Number(e.target.value) })}
                    className="w-full mt-1 bg-slate-950 border border-slate-700 rounded-lg px-3 py-2 text-sm"
                  />
                </div>
              </div>

              <button
                type="submit"
                className="bg-cyan-500 hover:bg-cyan-400 text-slate-950 font-bold px-5 py-2.5 rounded-lg text-sm transition"
              >
                Lưu Vào MongoDB & Phát Tới Game Client
              </button>
            </form>

            <div className="bg-slate-900 border border-slate-800 rounded-xl overflow-hidden">
              <table className="w-full text-sm text-left">
                <thead className="bg-slate-950 text-slate-400 text-xs uppercase">
                  <tr>
                    <th className="px-4 py-3">Sự Kiện</th>
                    <th className="px-4 py-3">Loại</th>
                    <th className="px-4 py-3">Phần Thưởng</th>
                    <th className="px-4 py-3">Thời Gian</th>
                    <th className="px-4 py-3">Trạng Thái</th>
                    <th className="px-4 py-3 text-right">Thao Tác</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-800">
                  {events.map((ev) => (
                    <tr key={ev._id} className="hover:bg-slate-800/40">
                      <td className="px-4 py-3">
                        <p className="font-semibold text-white">{ev.name}</p>
                        <p className="text-xs text-slate-400 line-clamp-1">{ev.desc}</p>
                      </td>
                      <td className="px-4 py-3 text-xs text-cyan-300">{ev.type}</td>
                      <td className="px-4 py-3 text-xs text-amber-300">
                        +{ev.rewardDiamonds} Dia • +{Number(ev.rewardGold).toLocaleString()} Gold
                        {ev.rewardItemName ? ` • ${ev.rewardItemName} x${ev.rewardItemCount}` : ''}
                      </td>
                      <td className="px-4 py-3 text-xs text-slate-400">
                        {ev.startTime || 'Now'} → {ev.endTime || 'Permanent'}
                      </td>
                      <td className="px-4 py-3">
                        <button
                          onClick={() => handleToggleEvent(ev)}
                          className={`inline-flex items-center gap-1 text-xs font-semibold px-2.5 py-1 rounded-full ${
                            ev.isActive
                              ? 'bg-emerald-500/20 text-emerald-300 border border-emerald-500/40'
                              : 'bg-slate-800 text-slate-400'
                          }`}
                        >
                          {ev.isActive ? <CheckCircle2 className="w-3.5 h-3.5" /> : <XCircle className="w-3.5 h-3.5" />}
                          {ev.isActive ? 'Active' : 'Disabled'}
                        </button>
                      </td>
                      <td className="px-4 py-3 text-right">
                        <button
                          onClick={() => handleDeleteEvent(ev._id)}
                          className="text-rose-400 hover:text-rose-300 p-1.5"
                          title="Xóa sự kiện"
                        >
                          <Trash2 className="w-4 h-4" />
                        </button>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>
        )}

        {/* TAB 3: PLAYERS MANAGER */}
        {activeTab === 'players' && (
          <div className="space-y-6">
            <div className="flex items-center justify-between">
              <div>
                <h2 className="text-2xl font-bold text-white">Quản Lý Người Chơi (Trainers)</h2>
                <p className="text-sm text-slate-400 mt-1">
                  Chỉnh sửa cấp độ, VIP, Kim cương, Vàng, Thể lực của người chơi và đồng bộ trực tiếp vào Unity Client.
                </p>
              </div>
              <div className="flex items-center gap-2 bg-slate-900 border border-slate-700 rounded-lg px-3 py-2">
                <Search className="w-4 h-4 text-slate-400" />
                <input
                  value={playerQuery}
                  onChange={(e) => setPlayerQuery(e.target.value)}
                  placeholder="Tìm tên / mã tài khoản..."
                  className="bg-transparent text-sm outline-none w-56"
                />
              </div>
            </div>

            {editingPlayer && (
              <form onSubmit={handleSavePlayer} className="bg-slate-900 border border-cyan-500/50 rounded-xl p-5 space-y-4">
                <h3 className="font-semibold text-cyan-300">
                  Chỉnh Sửa Người Chơi: {editingPlayer.trainerName} ({editingPlayer.accountCode})
                </h3>
                <div className="grid grid-cols-2 md:grid-cols-6 gap-3">
                  <div>
                    <label className="text-xs text-slate-400">Tên Trainer</label>
                    <input
                      value={editingPlayer.trainerName}
                      onChange={(e) => setEditingPlayer({ ...editingPlayer, trainerName: e.target.value })}
                      className="w-full mt-1 bg-slate-950 border border-slate-700 rounded px-2.5 py-1.5 text-sm"
                    />
                  </div>
                  <div>
                    <label className="text-xs text-slate-400">Level</label>
                    <input
                      type="number"
                      value={editingPlayer.level}
                      onChange={(e) => setEditingPlayer({ ...editingPlayer, level: e.target.value })}
                      className="w-full mt-1 bg-slate-950 border border-slate-700 rounded px-2.5 py-1.5 text-sm"
                    />
                  </div>
                  <div>
                    <label className="text-xs text-slate-400">VIP (0-20)</label>
                    <input
                      type="number"
                      value={editingPlayer.vipLevel}
                      onChange={(e) => setEditingPlayer({ ...editingPlayer, vipLevel: e.target.value })}
                      className="w-full mt-1 bg-slate-950 border border-slate-700 rounded px-2.5 py-1.5 text-sm"
                    />
                  </div>
                  <div>
                    <label className="text-xs text-slate-400">Kim Cương</label>
                    <input
                      type="number"
                      value={editingPlayer.diamonds}
                      onChange={(e) => setEditingPlayer({ ...editingPlayer, diamonds: e.target.value })}
                      className="w-full mt-1 bg-slate-950 border border-slate-700 rounded px-2.5 py-1.5 text-sm"
                    />
                  </div>
                  <div>
                    <label className="text-xs text-slate-400">Vàng (Gold)</label>
                    <input
                      type="number"
                      value={editingPlayer.gold}
                      onChange={(e) => setEditingPlayer({ ...editingPlayer, gold: e.target.value })}
                      className="w-full mt-1 bg-slate-950 border border-slate-700 rounded px-2.5 py-1.5 text-sm"
                    />
                  </div>
                  <div>
                    <label className="text-xs text-slate-400">VIT Stamina</label>
                    <input
                      type="number"
                      value={editingPlayer.stamina}
                      onChange={(e) => setEditingPlayer({ ...editingPlayer, stamina: e.target.value })}
                      className="w-full mt-1 bg-slate-950 border border-slate-700 rounded px-2.5 py-1.5 text-sm"
                    />
                  </div>
                </div>
                <div className="flex items-center gap-3">
                  <button type="submit" className="bg-emerald-500 hover:bg-emerald-400 text-slate-950 font-bold px-4 py-2 rounded-lg text-sm">
                    Lưu & Đồng Bộ Tới Unity
                  </button>
                  <button
                    type="button"
                    onClick={() => setEditingPlayer(null)}
                    className="bg-slate-800 hover:bg-slate-700 text-slate-300 px-4 py-2 rounded-lg text-sm"
                  >
                    Hủy
                  </button>
                </div>
              </form>
            )}

            <div className="bg-slate-900 border border-slate-800 rounded-xl overflow-hidden">
              <table className="w-full text-sm text-left">
                <thead className="bg-slate-950 text-slate-400 text-xs uppercase">
                  <tr>
                    <th className="px-4 py-3">Trainer</th>
                    <th className="px-4 py-3">Lv / VIP</th>
                    <th className="px-4 py-3">Chiến Lực (CP)</th>
                    <th className="px-4 py-3">Tài Nguyên</th>
                    <th className="px-4 py-3">Bang Hội</th>
                    <th className="px-4 py-3 text-right">Chỉnh Sửa</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-800">
                  {players.map((p) => (
                    <tr key={p._id} className="hover:bg-slate-800/40">
                      <td className="px-4 py-3">
                        <p className="font-semibold text-white">{p.trainerName}</p>
                        <p className="text-xs text-slate-500">{p.accountCode}</p>
                      </td>
                      <td className="px-4 py-3 text-xs">
                        Lv.{p.level} • <span className="text-amber-300 font-semibold">VIP {p.vipLevel}</span>
                      </td>
                      <td className="px-4 py-3 font-semibold text-cyan-300">
                        {Number(p.combatPower || 0).toLocaleString()}
                      </td>
                      <td className="px-4 py-3 text-xs">
                        <span className="text-cyan-300">{Number(p.diamonds || 0).toLocaleString()} Dia</span> •{' '}
                        <span className="text-amber-300">{Number(p.gold || 0).toLocaleString()} Gold</span> •{' '}
                        <span className="text-emerald-300">{p.stamina} VIT</span>
                      </td>
                      <td className="px-4 py-3 text-xs text-slate-300">{p.guildName}</td>
                      <td className="px-4 py-3 text-right">
                        <button
                          onClick={() => setEditingPlayer({ ...p })}
                          className="inline-flex items-center gap-1 text-xs bg-cyan-500/20 text-cyan-300 px-3 py-1.5 rounded-lg hover:bg-cyan-500/30"
                        >
                          <Edit3 className="w-3.5 h-3.5" /> Sửa
                        </button>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>
        )}

        {/* TAB 4: SERVER MAILS */}
        {activeTab === 'mails' && (
          <div className="space-y-6">
            <h2 className="text-2xl font-bold text-white">Gửi Thư Hệ Thống & Phát Quà Toàn Server</h2>
            <form onSubmit={handleSendMail} className="bg-slate-900 border border-slate-800 rounded-xl p-6 space-y-4">
              <div className="grid grid-cols-1 md:grid-cols-3 gap-4">
                <div>
                  <label className="text-xs text-slate-400">Người Nhận (ALL = Toàn Server hoặc Mã Account)</label>
                  <input
                    value={mailForm.targetAccountCode}
                    onChange={(e) => setMailForm({ ...mailForm, targetAccountCode: e.target.value })}
                    className="w-full mt-1 bg-slate-950 border border-slate-700 rounded-lg px-3 py-2 text-sm"
                  />
                </div>
                <div>
                  <label className="text-xs text-slate-400">Người Gửi</label>
                  <input
                    value={mailForm.sender}
                    onChange={(e) => setMailForm({ ...mailForm, sender: e.target.value })}
                    className="w-full mt-1 bg-slate-950 border border-slate-700 rounded-lg px-3 py-2 text-sm"
                  />
                </div>
                <div>
                  <label className="text-xs text-slate-400">Tiêu Đề Thư *</label>
                  <input
                    required
                    value={mailForm.title}
                    onChange={(e) => setMailForm({ ...mailForm, title: e.target.value })}
                    placeholder="VD: Quà Bảo Trì & Tri Ân Huấn Luyện Viên"
                    className="w-full mt-1 bg-slate-950 border border-slate-700 rounded-lg px-3 py-2 text-sm"
                  />
                </div>
              </div>
              <div>
                <label className="text-xs text-slate-400">Nội Dung Thư *</label>
                <input
                  required
                  value={mailForm.content}
                  onChange={(e) => setMailForm({ ...mailForm, content: e.target.value })}
                  placeholder="Nội dung thư gửi vào Mailbox của người chơi..."
                  className="w-full mt-1 bg-slate-950 border border-slate-700 rounded-lg px-3 py-2 text-sm"
                />
              </div>
              <div className="grid grid-cols-1 md:grid-cols-3 gap-4">
                <div>
                  <label className="text-xs text-slate-400">Đính Kèm Kim Cương</label>
                  <input
                    type="number"
                    disabled={!!(mailForm.rewardPetId || mailForm.rewardExp)} value={mailForm.rewardPetId || mailForm.rewardExp ? 0 : mailForm.rewardDiamonds}
                    onChange={(e) => setMailForm({ ...mailForm, rewardDiamonds: Number(e.target.value) })}
                    className="w-full mt-1 bg-slate-950 border border-slate-700 rounded-lg px-3 py-2 text-sm"
                  />
                </div>
                <div>
                  <label className="text-xs text-slate-400">Đính Kèm Vàng (Gold)</label>
                  <input
                    type="number"
                    disabled={!!(mailForm.rewardPetId || mailForm.rewardExp)} value={mailForm.rewardPetId || mailForm.rewardExp ? 0 : mailForm.rewardGold}
                    onChange={(e) => setMailForm({ ...mailForm, rewardGold: Number(e.target.value) })}
                    className="w-full mt-1 bg-slate-950 border border-slate-700 rounded-lg px-3 py-2 text-sm"
                  />
                </div>
                <div>
                  <label className="text-xs text-slate-400">Ghi Chú Vật Phẩm Đính Kèm</label>
                  <input
                    disabled={!!(mailForm.rewardPetId || mailForm.rewardExp)} value={mailForm.rewardPetId || mailForm.rewardExp ? '' : mailForm.attSummary}
                    onChange={(e) => setMailForm({ ...mailForm, attSummary: e.target.value })}
                    className="w-full mt-1 bg-slate-950 border border-slate-700 rounded-lg px-3 py-2 text-sm"
                  />
                </div>
              </div>
              <label className="block text-sm">EXP nhân vật (0–1.000.000; thư EXP chỉ tặng kinh nghiệm)
                <input type="number" min="0" max="1000000" step="1" disabled={!!mailForm.rewardPetId} value={mailForm.rewardExp} onChange={e => setMailForm({ ...mailForm, rewardExp: Number(e.target.value) })} className="block w-full bg-slate-950 p-2" />
              </label>
              <label className="block text-sm">Pokémon tặng (thư pet không kèm vàng, kim cương hoặc vật phẩm)
                <select className="block w-full bg-slate-950 p-2" disabled={!!mailForm.rewardExp} value={mailForm.rewardPetId} onChange={e => setMailForm({ ...mailForm, rewardPetId: Number(e.target.value) })}>
                  <option value={0}>Không tặng Pokémon</option>
                  {giftPets.map(p => <option key={p.petId} value={p.petId}>{p.name} (#{p.petId})</option>)}
                </select>
              </label>
              <button type="submit" className="bg-amber-400 hover:bg-amber-300 text-slate-950 font-bold px-5 py-2.5 rounded-lg text-sm flex items-center gap-2">
                <Gift className="w-4 h-4" /> Phát Thư Vào Hộp Thư Game Client
              </button>
            </form>

            <div className="space-y-2.5">
              {mails.map((ml) => (
                <div key={ml._id} className="bg-slate-900 border border-slate-800 rounded-xl p-4 flex items-center justify-between">
                  <div>
                    <p className="font-semibold text-white">
                      <span className="text-cyan-400 text-xs mr-2">[{ml.targetAccountCode}]</span>
                      {ml.title} {ml.rewardExp > 0 && ` • +${ml.rewardExp.toLocaleString()} EXP nhân vật`} {ml.rewardPetId > 0 && ` • Pokémon: ${ml.rewardPetName} (#${ml.rewardPetId})`} <span className="text-xs text-slate-400">— từ {ml.sender}</span>
                    </p>
                    <p className="text-xs text-slate-300 mt-1">{ml.content}</p>
                    <p className="text-xs text-amber-300 mt-1">
                      Đính kèm: +{ml.rewardDiamonds} Diamonds, +{Number(ml.rewardGold).toLocaleString()} Gold {ml.attSummary ? `• ${ml.attSummary}` : ''}
                    </p>
                  </div>
                  <button
                    onClick={async () => {
                      await apiFetch(`/mails/${ml._id}`, { method: 'DELETE' });
                      loadAllLiveData();
                    }}
                    className="text-rose-400 hover:text-rose-300 p-2"
                  >
                    <Trash2 className="w-4 h-4" />
                  </button>
                </div>
              ))}
            </div>
          </div>
        )}

        {/* TAB 5: SHOP MANAGER */}
        {activeTab === 'shop' && (
          <div className="space-y-6">
            <h2 className="text-2xl font-bold text-white">Quản Lý Cửa Hàng Vật Phẩm (Department Store)</h2>
            <form onSubmit={handleCreateShopGood} className="bg-slate-900 border border-slate-800 rounded-xl p-6 grid grid-cols-1 md:grid-cols-5 gap-4 items-end">
              <div>
                <label className="text-xs text-slate-400">Item ID (Bag Gốc)</label>
                <input
                  type="number"
                  value={shopForm.itemId}
                  onChange={(e) => setShopForm({ ...shopForm, itemId: Number(e.target.value) })}
                  className="w-full mt-1 bg-slate-950 border border-slate-700 rounded-lg px-3 py-2 text-sm"
                />
              </div>
              <div className="md:col-span-2">
                <label className="text-xs text-slate-400">Tên Vật Phẩm Bán *</label>
                <input
                  required
                  value={shopForm.name}
                  onChange={(e) => setShopForm({ ...shopForm, name: e.target.value })}
                  placeholder="VD: Super Exp Shard Pack"
                  className="w-full mt-1 bg-slate-950 border border-slate-700 rounded-lg px-3 py-2 text-sm"
                />
              </div>
              <div>
                <label className="text-xs text-slate-400">Giá Kim Cương (RMB)</label>
                <input
                  type="number"
                  value={shopForm.rmb}
                  onChange={(e) => setShopForm({ ...shopForm, rmb: Number(e.target.value) })}
                  className="w-full mt-1 bg-slate-950 border border-slate-700 rounded-lg px-3 py-2 text-sm"
                />
              </div>
              <button type="submit" className="bg-cyan-500 hover:bg-cyan-400 text-slate-950 font-bold py-2 px-4 rounded-lg text-sm">
                Thêm Vào Shop
              </button>
            </form>

            <div className="grid grid-cols-1 md:grid-cols-3 gap-4">
              {shopGoods.map((g) => (
                <div key={g._id} className="bg-slate-900 border border-slate-800 rounded-xl p-4 flex items-center justify-between">
                  <div>
                    <p className="font-semibold text-white">{g.name}</p>
                    <p className="text-xs text-slate-400">Item ID: {g.itemId}</p>
                    <p className="text-xs text-amber-300 mt-1">
                      {g.rmb > 0 ? `${g.rmb} Diamonds ` : ''}
                      {g.coin > 0 ? `${Number(g.coin).toLocaleString()} Gold` : ''}
                    </p>
                  </div>
                  <button
                    onClick={async () => {
                      await apiFetch(`/shop/${g._id}`, { method: 'DELETE' });
                      loadAllLiveData();
                    }}
                    className="text-rose-400 hover:text-rose-300 p-2"
                  >
                    <Trash2 className="w-4 h-4" />
                  </button>
                </div>
              ))}
            </div>
          </div>
        )}

        {/* TAB 6: ANNOUNCEMENTS & WORLD CHAT */}
        {activeTab === 'announcements' && (
          <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
            <div className="space-y-4">
              <h2 className="text-xl font-bold text-white">Thông Báo Máy Chủ (Server Notices)</h2>
              <form onSubmit={handleCreateAnnouncement} className="bg-slate-900 border border-slate-800 rounded-xl p-5 space-y-3">
                <input
                  required
                  value={annForm.title}
                  onChange={(e) => setAnnForm({ ...annForm, title: e.target.value })}
                  placeholder="Tiêu đề thông báo..."
                  className="w-full bg-slate-950 border border-slate-700 rounded-lg px-3 py-2 text-sm"
                />
                <textarea
                  required
                  rows={3}
                  value={annForm.content}
                  onChange={(e) => setAnnForm({ ...annForm, content: e.target.value })}
                  placeholder="Nội dung thông báo hiển thị trong Game Client..."
                  className="w-full bg-slate-950 border border-slate-700 rounded-lg px-3 py-2 text-sm"
                />
                <button type="submit" className="bg-cyan-500 hover:bg-cyan-400 text-slate-950 font-bold px-4 py-2 rounded-lg text-sm">
                  Đăng Thông Báo
                </button>
              </form>

              <div className="space-y-2.5">
                {announcements.map((a) => (
                  <div key={a._id} className="bg-slate-900 border border-slate-800 rounded-xl p-4 flex justify-between">
                    <div>
                      <p className="font-semibold text-cyan-300">[{a.priority}] {a.title}</p>
                      <p className="text-xs text-slate-300 mt-1">{a.content}</p>
                    </div>
                    <button
                      onClick={async () => {
                        await apiFetch(`/announcements/${a._id}`, { method: 'DELETE' });
                        loadAllLiveData();
                      }}
                      className="text-rose-400 hover:text-rose-300 p-1"
                    >
                      <Trash2 className="w-4 h-4" />
                    </button>
                  </div>
                ))}
              </div>
            </div>

            <div className="space-y-4">
              <h2 className="text-xl font-bold text-white flex items-center gap-2">
                <MessageSquare className="w-5 h-5 text-emerald-400" /> Kênh Chat Trực Tiếp Trong Game
              </h2>
              <form onSubmit={handleSendBroadcastChat} className="flex gap-2">
                <input
                  value={adminBroadcastMsg}
                  onChange={(e) => setAdminBroadcastMsg(e.target.value)}
                  placeholder="Phát thông báo GM trực tiếp vào Kênh Chat..."
                  className="flex-1 bg-slate-900 border border-slate-700 rounded-lg px-3 py-2 text-sm"
                />
                <button type="submit" className="bg-emerald-500 hover:bg-emerald-400 text-slate-950 font-bold px-4 py-2 rounded-lg text-sm flex items-center gap-1.5">
                  <Send className="w-4 h-4" /> Gửi
                </button>
              </form>

              <div className="bg-slate-900 border border-slate-800 rounded-xl p-4 space-y-2 max-h-[480px] overflow-y-auto">
                {chatList.map((c) => (
                  <div key={c._id} className="bg-slate-950/80 border border-slate-800 rounded-lg px-3 py-2 flex justify-between items-center text-xs">
                    <div>
                      <span className="text-cyan-400 font-semibold">[{c.channel}] {c.senderName}</span>
                      <span className="text-slate-500 ml-1.5">(Lv.{c.senderLevel})</span>
                      <p className="text-slate-200 mt-0.5">{c.message}</p>
                    </div>
                    <button
                      onClick={async () => {
                        await apiFetch(`/chat/${c._id}`, { method: 'DELETE' });
                        loadAllLiveData();
                      }}
                      className="text-rose-400 hover:text-rose-300 p-1"
                    >
                      <Trash2 className="w-3.5 h-3.5" />
                    </button>
                  </div>
                ))}
              </div>
            </div>
          </div>
        )}

        {/* TAB 7: AUTHENTIC CATALOG */}
        {activeTab === 'catalog' && (
          <div className="space-y-5">
            <div className="flex flex-wrap items-center justify-between gap-4">
              <div>
                <h2 className="text-2xl font-bold text-white">Cơ Sở Dữ Liệu Gốc Pokédaichien (UPK)</h2>
                <p className="text-sm text-slate-400">
                  Tra cứu trực tiếp 942 Pokémon thường, 50 Dynamax và 5.893 Vật phẩm Túi đồ gốc từ GameData.
                </p>
              </div>
              <div className="flex items-center gap-2">
                {['monsters', 'dynamax', 'bag'].map((md) => (
                  <button
                    key={md}
                    onClick={() => setCatalogMode(md)}
                    className={`px-3.5 py-2 rounded-lg text-xs font-semibold ${
                      catalogMode === md ? 'bg-cyan-500 text-slate-950' : 'bg-slate-900 text-slate-300 border border-slate-800'
                    }`}
                  >
                    {md === 'monsters' ? '942 Monsters' : md === 'dynamax' ? '50 Dynamax' : '5,893 Bag Items'}
                  </button>
                ))}
                <input
                  value={catalogSearch}
                  onChange={(e) => setCatalogSearch(e.target.value)}
                  placeholder="Tìm tên hoặc ID..."
                  className="bg-slate-900 border border-slate-700 rounded-lg px-3 py-2 text-sm w-56"
                />
              </div>
            </div>

            {catalogMode === 'bag' ? (
              <div className="grid grid-cols-1 md:grid-cols-3 gap-3">
                {bagCatalog.items.map((it) => (
                  <div key={it.uid} className="bg-slate-900 border border-slate-800 rounded-xl p-3.5 text-xs">
                    <div className="flex justify-between">
                      <span className="font-bold text-white text-sm">{it.name}</span>
                      <span className="text-cyan-400">ID: {it.uid}</span>
                    </div>
                    <p className="text-amber-300 mt-0.5">Tab: {it.bagTab} • {it.category} • Q{it.quality}</p>
                    <p className="text-slate-400 mt-1 line-clamp-2">{it.desc}</p>
                  </div>
                ))}
              </div>
            ) : (
              <div className="grid grid-cols-1 md:grid-cols-3 gap-3">
                {pokedexCatalog.items.map((pk) => (
                  <div key={pk.uid} className="bg-slate-900 border border-slate-800 rounded-xl p-3.5 text-xs">
                    <div className="flex justify-between">
                      <span className="font-bold text-white text-sm">{pk.name}</span>
                      <span className="text-amber-300 font-semibold">{pk.rarity}</span>
                    </div>
                    <p className="text-cyan-400 mt-0.5">PetID: {pk.petId} • Model: {pk.modelKey}</p>
                    <p className="text-slate-300 mt-1">
                      HP {pk.hp} | P.ATK {pk.patk} | P.DEF {pk.pdef} | SP.ATK {pk.spatk} | SPD {pk.speed}
                    </p>
                  </div>
                ))}
              </div>
            )}
          </div>
        )}
      </main>
    </div>
  );
}
