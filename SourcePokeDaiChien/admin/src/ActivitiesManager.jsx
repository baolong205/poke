import React, { useState, useEffect } from 'react';
import {
  Plus,
  Trash2,
  Save,
  RotateCcw,
  Sparkles,
  Image as ImageIcon,
  Gift,
  ListChecks,
  Clock,
  CheckCircle2,
  XCircle,
} from 'lucide-react';

const ACTIVITY_TYPES = [
  { value: 'ECharge', label: 'Cumulative Recharge (Tích Nạp)' },
  { value: 'Eshouji', label: 'Collecting Fun (Sưu Tập Pokémon)' },
  { value: 'ELevels', label: 'Level Benefit (Phúc Lợi Cấp Độ)' },
  { value: 'EVipmianfei', label: 'VIP Gift (Quà VIP Miễn Phí)' },
  { value: 'EGrowthFund', label: 'General Benefit (Quỹ Trưởng Thành)' },
  { value: 'Epikaqiu', label: "Pikachu's Friendship (Nhận Thể Lực)" },
  { value: 'TTLJchongzhi', label: 'Daily Sale! (Ưu Đãi Ngày)' },
  { value: 'ELotteryRMB', label: 'Adv-Capsule Gift! (Quà Gacha)' },
  { value: 'EWelfareCard', label: 'Daily Diamonds Rewards (Thẻ Tháng)' },
  { value: 'EConsumption', label: 'Diamonds Burning (Tiêu Kim Cương)' },
  { value: 'EVIPPackage', label: 'VIP Value Set (Gói VIP)' },
  { value: 'ETop', label: 'Supreme VIP Title (Danh Hiệu VIP)' },
  { value: 'ECustom', label: 'Custom Event (Sự Kiện Tùy Chỉnh)' },
];

const BANNER_PRESETS = [
  { key: 'default', label: 'Mặc định bản gốc (Bulbasaur / Charmander / Squirtle)' },
  { key: 'banner_ash_hoopa', label: 'Ash & Hoopa Adventure (Hinh_Nen_BG)' },
  { key: 'banner_mega_battle', label: 'Mega Lucario & Blaziken Sky (Hinh_Nen_BG)' },
  { key: 'banner_pikachu_friends', label: 'Ash & Pikachu Friends (Hinh_Nen_BG)' },
  { key: 'banner_legendary_clash', label: 'Solgaleo vs Lunala Clash (Hinh_Nen_BG)' },
];

const REWARD_PRESETS = [
  { label: 'Diamonds', rewardType: 2, rewardId: 1, name: 'Diamonds', num: 500, quality: 4, iconKey: 'icon_zuanshi' },
  { label: 'Gold', rewardType: 2, rewardId: 2, name: 'Gold', num: 50000, quality: 3, iconKey: 'icon_jinbi' },
  { label: 'VIT Stamina', rewardType: 2, rewardId: 6, name: 'VIT', num: 100, quality: 2, iconKey: 'icon_xin' },
  { label: 'Mega Stone', rewardType: 0, rewardId: 14001, name: 'Mega Evolve Stone', num: 20, quality: 4, iconKey: 'icon_qianghuashi' },
  { label: 'Breakthrough', rewardType: 0, rewardId: 79001, name: 'Breakthrough Card', num: 10, quality: 4, iconKey: 'icon_TupoKa' },
  { label: 'Gift Box', rewardType: 0, rewardId: 17004, name: 'Growth Chest', num: 2, quality: 5, iconKey: 'icon_dalibao' },
  { label: 'Title #1019', rewardType: 4, rewardId: 1019, name: 'Supreme VIP Title', num: 1, quality: 5, iconKey: 'icon_chenghao' },
];

const emptyDraft = (sortOrder = 0) => ({
  _id: null,
  id: 5000 + Math.floor(Math.random() * 40000),
  type: 'ECharge',
  name: '',
  desc: '',
  bannerKey: 'default',
  isPermanent: false,
  spanMinutes: 4320,
  sortOrder,
  isActive: true,
  tasks: [
    {
      taskId: 1,
      title: 'Totally top up 1000 Diamonds',
      cond1: 1000,
      cond2: 0,
      target: 1000,
      rewards: [
        { rewardType: 2, rewardId: 1, name: 'Diamonds', num: 500, quality: 4, iconKey: 'icon_zuanshi' },
      ],
    },
  ],
});

export default function ActivitiesManager({ activities, apiFetch, onChanged, notify }) {
  const [selectedId, setSelectedId] = useState(null);
  const [draft, setDraft] = useState(null);
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    if (!activities || activities.length === 0) return;
    if (selectedId === '__NEW__') return;
    const found = activities.find((a) => a._id === selectedId) || activities[0];
    if (found) {
      setSelectedId(found._id);
      setDraft(JSON.parse(JSON.stringify(found)));
    }
  }, [activities, selectedId]);

  const handleSelect = (act) => {
    setSelectedId(act._id);
    setDraft(JSON.parse(JSON.stringify(act)));
  };

  const handleStartCreate = () => {
    setSelectedId('__NEW__');
    setDraft(emptyDraft(activities.length));
  };

  const handleSave = async () => {
    if (!draft || !draft.name.trim()) {
      notify('Vui lòng nhập Tên danh mục / Event!');
      return;
    }
    setSaving(true);
    try {
      const payload = {
        id: Number(draft.id || 0),
        type: draft.type,
        name: draft.name.trim(),
        desc: draft.desc,
        bannerKey: draft.bannerKey || 'default',
        isPermanent: Boolean(draft.isPermanent),
        spanMinutes: draft.isPermanent ? 0 : Number(draft.spanMinutes || 0),
        sortOrder: Number(draft.sortOrder || 0),
        isActive: Boolean(draft.isActive),
        tasks: (draft.tasks || []).map((t, idx) => ({
          taskId: Number(t.taskId || idx + 1),
          title: String(t.title || `Task #${idx + 1}`).trim(),
          cond1: Number(t.cond1 || 0),
          cond2: Number(t.cond2 || 0),
          target: Math.max(1, Number(t.target || 1)),
          rewards: (t.rewards || []).map((rw) => ({
            rewardType: Number(rw.rewardType ?? 2),
            rewardId: Number(rw.rewardId ?? 1),
            name: String(rw.name || 'Reward'),
            num: Math.max(1, Number(rw.num || 1)),
            quality: Math.min(5, Math.max(1, Number(rw.quality || 3))),
            iconKey: String(rw.iconKey || 'icon_zuanshi'),
          })),
        })),
      };

      if (draft._id) {
        const res = await apiFetch(`/activities/${draft._id}`, {
          method: 'PUT',
          body: JSON.stringify(payload),
        });
        setSelectedId(res.activity._id);
        setDraft(JSON.parse(JSON.stringify(res.activity)));
        notify(`Đã cập nhật "${res.activity.name}" vào MongoDB & đồng bộ tức thì tới Unity!`);
      } else {
        const res = await apiFetch('/activities', {
          method: 'POST',
          body: JSON.stringify(payload),
        });
        setSelectedId(res.activity._id);
        setDraft(JSON.parse(JSON.stringify(res.activity)));
        notify(`Đã thêm danh mục mới "${res.activity.name}" vào Exciting Activities!`);
      }
      onChanged();
    } catch (err) {
      notify(`Lỗi lưu Activity: ${err.message}`);
    } finally {
      setSaving(false);
    }
  };

  const handleDeleteCategory = async () => {
    if (!draft || !draft._id) {
      setSelectedId(activities[0]?._id || null);
      return;
    }
    if (!window.confirm(`Xóa danh mục "${draft.name}" khỏi Exciting Activities?`)) return;
    try {
      await apiFetch(`/activities/${draft._id}`, { method: 'DELETE' });
      notify(`Đã xóa danh mục "${draft.name}" khỏi MongoDB & Unity!`);
      setSelectedId(null);
      onChanged();
    } catch (err) {
      notify(`Lỗi xóa: ${err.message}`);
    }
  };

  const handleResetDefaults = async () => {
    if (!window.confirm('Khôi phục lại 12 danh mục Exciting Activities gốc từ UPK?')) return;
    try {
      await apiFetch('/activities/reset-defaults', { method: 'POST' });
      notify('Đã khôi phục 12 danh mục Exciting Activities gốc từ UPK!');
      setSelectedId(null);
      onChanged();
    } catch (err) {
      notify(`Lỗi khôi phục: ${err.message}`);
    }
  };

  const addTask = () => {
    const nextId = (draft.tasks?.reduce((m, t) => Math.max(m, Number(t.taskId || 0)), 0) || 0) + 1;
    setDraft({
      ...draft,
      tasks: [
        ...(draft.tasks || []),
        {
          taskId: nextId,
          title: `New Task #${nextId}`,
          cond1: 0,
          cond2: 0,
          target: 1,
          rewards: [{ rewardType: 2, rewardId: 1, name: 'Diamonds', num: 200, quality: 4, iconKey: 'icon_zuanshi' }],
        },
      ],
    });
  };

  const updateTask = (tIdx, patch) => {
    const next = [...draft.tasks];
    next[tIdx] = { ...next[tIdx], ...patch };
    setDraft({ ...draft, tasks: next });
  };

  const deleteTask = (tIdx) => {
    setDraft({ ...draft, tasks: draft.tasks.filter((_, i) => i !== tIdx) });
  };

  const addReward = (tIdx, preset = null) => {
    const next = [...draft.tasks];
    const base = preset
      ? {
          rewardType: preset.rewardType,
          rewardId: preset.rewardId,
          name: preset.name,
          num: preset.num,
          quality: preset.quality,
          iconKey: preset.iconKey,
        }
      : { rewardType: 2, rewardId: 1, name: 'Diamonds', num: 100, quality: 4, iconKey: 'icon_zuanshi' };
    next[tIdx] = { ...next[tIdx], rewards: [...(next[tIdx].rewards || []), base] };
    setDraft({ ...draft, tasks: next });
  };

  const updateReward = (tIdx, rIdx, patch) => {
    const next = [...draft.tasks];
    const nextRew = [...next[tIdx].rewards];
    nextRew[rIdx] = { ...nextRew[rIdx], ...patch };
    next[tIdx] = { ...next[tIdx], rewards: nextRew };
    setDraft({ ...draft, tasks: next });
  };

  const deleteReward = (tIdx, rIdx) => {
    const next = [...draft.tasks];
    next[tIdx] = { ...next[tIdx], rewards: next[tIdx].rewards.filter((_, i) => i !== rIdx) };
    setDraft({ ...draft, tasks: next });
  };

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-3 bg-slate-900 border border-slate-800 rounded-xl p-4">
        <div>
          <h3 className="text-base font-bold text-amber-400 flex items-center gap-2">
            <Sparkles className="w-5 h-5" />
            Quản Lý Exciting Activities (Danh Mục, Banner, Nhiệm Vụ & Phần Thưởng)
          </h3>
          <p className="text-xs text-slate-400 mt-0.5">
            Mọi thay đổi lưu xuống MongoDB và tự động đẩy qua WebSocket vào cửa sổ <b>Event → Exciting activities</b> trên Unity Client.
          </p>
        </div>
        <div className="flex items-center gap-2">
          <button
            type="button"
            onClick={handleStartCreate}
            className="flex items-center gap-1.5 bg-cyan-500 hover:bg-cyan-400 text-slate-950 font-bold px-3.5 py-2 rounded-lg text-xs transition"
          >
            <Plus className="w-4 h-4" /> Thêm Danh Mục / Event
          </button>
          <button
            type="button"
            onClick={handleResetDefaults}
            className="flex items-center gap-1.5 bg-slate-800 hover:bg-slate-700 text-slate-200 px-3 py-2 rounded-lg text-xs transition"
          >
            <RotateCcw className="w-3.5 h-3.5" /> Khôi Phục Gốc UPK
          </button>
        </div>
      </div>

      <div className="grid grid-cols-1 lg:grid-cols-12 gap-4">
        {/* LEFT: Category List */}
        <div className="lg:col-span-4 bg-slate-900 border border-slate-800 rounded-xl p-3 space-y-2 max-h-[760px] overflow-y-auto">
          <div className="text-xs font-semibold text-slate-400 uppercase px-1 pb-1">
            Danh Sách Danh Mục ({activities.length})
          </div>
          {activities.map((act) => {
            const active = selectedId === act._id;
            return (
              <button
                key={act._id}
                type="button"
                onClick={() => handleSelect(act)}
                className={`w-full text-left p-3 rounded-lg border transition ${
                  active
                    ? 'bg-amber-500/15 border-amber-400 text-white'
                    : 'bg-slate-950/60 border-slate-800 text-slate-300 hover:border-slate-700'
                }`}
              >
                <div className="flex items-center justify-between gap-2">
                  <span className="font-semibold text-sm truncate">{act.name}</span>
                  {act.isActive ? (
                    <CheckCircle2 className="w-4 h-4 text-emerald-400 shrink-0" />
                  ) : (
                    <XCircle className="w-4 h-4 text-slate-500 shrink-0" />
                  )}
                </div>
                <div className="flex items-center gap-2 mt-1 text-[11px] text-slate-400">
                  <span className="px-1.5 py-0.5 rounded bg-slate-800 text-cyan-300">{act.type}</span>
                  <span>{(act.tasks || []).length} mốc</span>
                  <span>• {act.isPermanent ? 'Permanent' : `${Math.round((act.spanMinutes || 0) / 60)}h`}</span>
                </div>
              </button>
            );
          })}
        </div>

        {/* RIGHT: Full Category + Banner + Tasks + Rewards Editor */}
        <div className="lg:col-span-8 bg-slate-900 border border-slate-800 rounded-xl p-4 space-y-5">
          {!draft ? (
            <div className="text-center text-slate-400 py-16 text-sm">
              Chọn một danh mục bên trái để chỉnh sửa, hoặc nhấn <b>+ Thêm Danh Mục / Event</b>.
            </div>
          ) : (
            <>
              {/* Section 1: Category & Banner Info */}
              <div className="space-y-3 border-b border-slate-800 pb-4">
                <div className="flex items-center justify-between">
                  <h4 className="text-sm font-bold text-white flex items-center gap-2">
                    <ImageIcon className="w-4 h-4 text-cyan-400" />
                    {draft._id ? `Chỉnh Sửa Danh Mục: ${draft.name}` : 'Tạo Danh Mục Exciting Activities Mới'}
                  </h4>
                  <div className="flex items-center gap-2">
                    {draft._id && (
                      <button
                        type="button"
                        onClick={handleDeleteCategory}
                        className="flex items-center gap-1 bg-rose-600/20 hover:bg-rose-600/40 text-rose-300 border border-rose-500/40 px-3 py-1.5 rounded-lg text-xs font-semibold"
                      >
                        <Trash2 className="w-3.5 h-3.5" /> Xóa Danh Mục
                      </button>
                    )}
                    <button
                      type="button"
                      disabled={saving}
                      onClick={handleSave}
                      className="flex items-center gap-1.5 bg-emerald-500 hover:bg-emerald-400 disabled:opacity-50 text-slate-950 font-bold px-4 py-1.5 rounded-lg text-xs transition"
                    >
                      <Save className="w-3.5 h-3.5" /> {saving ? 'Đang lưu...' : 'Lưu & Đồng Bộ Unity'}
                    </button>
                  </div>
                </div>

                <div className="grid grid-cols-1 md:grid-cols-2 gap-3">
                  <div>
                    <label className="text-xs text-slate-400">Tên Danh Mục / Tab *</label>
                    <input
                      value={draft.name}
                      onChange={(e) => setDraft({ ...draft, name: e.target.value })}
                      placeholder="VD: Cumulative recharge / Summer Event"
                      className="w-full mt-1 bg-slate-950 border border-slate-700 rounded-lg px-3 py-2 text-sm text-white"
                    />
                  </div>
                  <div>
                    <label className="text-xs text-slate-400">Loại Sự Kiện (Type)</label>
                    <select
                      value={draft.type}
                      onChange={(e) => setDraft({ ...draft, type: e.target.value })}
                      className="w-full mt-1 bg-slate-950 border border-slate-700 rounded-lg px-3 py-2 text-sm text-white"
                    >
                      {ACTIVITY_TYPES.map((t) => (
                        <option key={t.value} value={t.value}>
                          {t.label}
                        </option>
                      ))}
                    </select>
                  </div>
                </div>

                <div className="grid grid-cols-1 md:grid-cols-2 gap-3">
                  <div>
                    <label className="text-xs text-slate-400">Banner Hiển Thị Trong Cửa Sổ</label>
                    <select
                      value={draft.bannerKey || 'default'}
                      onChange={(e) => setDraft({ ...draft, bannerKey: e.target.value })}
                      className="w-full mt-1 bg-slate-950 border border-slate-700 rounded-lg px-3 py-2 text-sm text-white"
                    >
                      {BANNER_PRESETS.map((b) => (
                        <option key={b.key} value={b.key}>
                          {b.label}
                        </option>
                      ))}
                    </select>
                  </div>
                  <div>
                    <label className="text-xs text-slate-400">Mô Tả Trên Banner</label>
                    <input
                      value={draft.desc || ''}
                      onChange={(e) => setDraft({ ...draft, desc: e.target.value })}
                      placeholder="VD: Cumulative recharge to receive amazing rewards."
                      className="w-full mt-1 bg-slate-950 border border-slate-700 rounded-lg px-3 py-2 text-sm text-white"
                    />
                  </div>
                </div>

                <div className="flex flex-wrap items-center gap-4 pt-1 text-xs">
                  <label className="flex items-center gap-2 text-slate-200 cursor-pointer">
                    <input
                      type="checkbox"
                      checked={Boolean(draft.isActive)}
                      onChange={(e) => setDraft({ ...draft, isActive: e.target.checked })}
                      className="accent-emerald-500"
                    />
                    Hiển thị trong Game (Active)
                  </label>

                  <label className="flex items-center gap-2 text-slate-200 cursor-pointer">
                    <input
                      type="checkbox"
                      checked={Boolean(draft.isPermanent)}
                      onChange={(e) => setDraft({ ...draft, isPermanent: e.target.checked })}
                      className="accent-amber-500"
                    />
                    Vĩnh viễn (Permanent)
                  </label>

                  {!draft.isPermanent && (
                    <div className="flex items-center gap-1.5">
                      <Clock className="w-3.5 h-3.5 text-amber-400" />
                      <span className="text-slate-400">Đếm ngược (phút):</span>
                      <input
                        type="number"
                        min={1}
                        value={draft.spanMinutes || 1440}
                        onChange={(e) => setDraft({ ...draft, spanMinutes: Number(e.target.value) })}
                        className="w-24 bg-slate-950 border border-slate-700 rounded px-2 py-1 text-white"
                      />
                    </div>
                  )}

                  <div className="flex items-center gap-1.5 ml-auto">
                    <span className="text-slate-400">Thứ tự:</span>
                    <input
                      type="number"
                      value={draft.sortOrder ?? 0}
                      onChange={(e) => setDraft({ ...draft, sortOrder: Number(e.target.value) })}
                      className="w-16 bg-slate-950 border border-slate-700 rounded px-2 py-1 text-white"
                    />
                  </div>
                </div>
              </div>

              {/* Section 2: Tasks & Rewards Editor */}
              <div className="space-y-3">
                <div className="flex items-center justify-between">
                  <h4 className="text-sm font-bold text-white flex items-center gap-2">
                    <ListChecks className="w-4 h-4 text-amber-400" />
                    Nhiệm Vụ / Mốc Thưởng ({(draft.tasks || []).length})
                  </h4>
                  <button
                    type="button"
                    onClick={addTask}
                    className="flex items-center gap-1 bg-amber-500 hover:bg-amber-400 text-slate-950 font-bold px-3 py-1.5 rounded-lg text-xs"
                  >
                    <Plus className="w-3.5 h-3.5" /> Thêm Nhiệm Vụ / Mốc
                  </button>
                </div>

                <div className="space-y-3 max-h-[460px] overflow-y-auto pr-1">
                  {(draft.tasks || []).map((task, tIdx) => (
                    <div key={tIdx} className="bg-slate-950/80 border border-slate-800 rounded-xl p-3 space-y-2.5">
                      <div className="grid grid-cols-1 md:grid-cols-12 gap-2 items-end">
                        <div className="md:col-span-6">
                          <label className="text-[11px] text-slate-400">Tiêu Đề Nhiệm Vụ #{tIdx + 1}</label>
                          <input
                            value={task.title}
                            onChange={(e) => updateTask(tIdx, { title: e.target.value })}
                            className="w-full mt-0.5 bg-slate-900 border border-slate-700 rounded px-2.5 py-1.5 text-xs text-white"
                          />
                        </div>
                        <div className="md:col-span-2">
                          <label className="text-[11px] text-slate-400">Mục Tiêu (Target)</label>
                          <input
                            type="number"
                            min={1}
                            value={task.target}
                            onChange={(e) => updateTask(tIdx, { target: Number(e.target.value) })}
                            className="w-full mt-0.5 bg-slate-900 border border-slate-700 rounded px-2 py-1.5 text-xs text-white"
                          />
                        </div>
                        <div className="md:col-span-2">
                          <label className="text-[11px] text-slate-400">Cond1 (Lv/VIP)</label>
                          <input
                            type="number"
                            value={task.cond1 ?? 0}
                            onChange={(e) => updateTask(tIdx, { cond1: Number(e.target.value) })}
                            className="w-full mt-0.5 bg-slate-900 border border-slate-700 rounded px-2 py-1.5 text-xs text-white"
                          />
                        </div>
                        <div className="md:col-span-2 flex justify-end">
                          <button
                            type="button"
                            onClick={() => deleteTask(tIdx)}
                            className="flex items-center gap-1 text-rose-400 hover:text-rose-300 text-xs px-2 py-1.5 rounded bg-rose-950/40 border border-rose-800/40"
                          >
                            <Trash2 className="w-3.5 h-3.5" /> Xóa
                          </button>
                        </div>
                      </div>

                      {/* Rewards List inside this Task */}
                      <div className="pl-2 border-l-2 border-amber-500/40 space-y-2">
                        <div className="flex flex-wrap items-center gap-1.5">
                          <span className="text-[11px] font-semibold text-amber-300 flex items-center gap-1 mr-1">
                            <Gift className="w-3.5 h-3.5" /> Phần thưởng ({(task.rewards || []).length}):
                          </span>
                          {REWARD_PRESETS.map((pr) => (
                            <button
                              key={pr.label}
                              type="button"
                              onClick={() => addReward(tIdx, pr)}
                              className="text-[10px] px-2 py-0.5 rounded bg-slate-800 hover:bg-slate-700 text-cyan-200 border border-slate-700"
                            >
                              + {pr.label}
                            </button>
                          ))}
                        </div>

                        {(task.rewards || []).map((rw, rIdx) => (
                          <div key={rIdx} className="grid grid-cols-12 gap-1.5 items-center bg-slate-900/90 p-2 rounded-lg text-xs">
                            <select
                              value={rw.rewardType}
                              onChange={(e) => updateReward(tIdx, rIdx, { rewardType: Number(e.target.value) })}
                              className="col-span-2 bg-slate-950 border border-slate-700 rounded px-1.5 py-1 text-white"
                            >
                              <option value={2}>Tiền tệ</option>
                              <option value={0}>Vật phẩm</option>
                              <option value={4}>Danh hiệu</option>
                            </select>
                            <input
                              type="number"
                              value={rw.rewardId}
                              onChange={(e) => updateReward(tIdx, rIdx, { rewardId: Number(e.target.value) })}
                              placeholder="ID"
                              title="Reward ID (1=Diamond, 2=Gold, 6=VIT, or Bag Item ID)"
                              className="col-span-2 bg-slate-950 border border-slate-700 rounded px-2 py-1 text-white"
                            />
                            <input
                              value={rw.name}
                              onChange={(e) => updateReward(tIdx, rIdx, { name: e.target.value })}
                              placeholder="Tên"
                              className="col-span-3 bg-slate-950 border border-slate-700 rounded px-2 py-1 text-white"
                            />
                            <input
                              type="number"
                              min={1}
                              value={rw.num}
                              onChange={(e) => updateReward(tIdx, rIdx, { num: Number(e.target.value) })}
                              placeholder="SL"
                              className="col-span-2 bg-slate-950 border border-slate-700 rounded px-2 py-1 text-white"
                            />
                            <input
                              value={rw.iconKey}
                              onChange={(e) => updateReward(tIdx, rIdx, { iconKey: e.target.value })}
                              placeholder="iconKey"
                              className="col-span-2 bg-slate-950 border border-slate-700 rounded px-2 py-1 text-slate-300"
                            />
                            <button
                              type="button"
                              onClick={() => deleteReward(tIdx, rIdx)}
                              className="col-span-1 flex justify-center text-rose-400 hover:text-rose-300"
                              title="Xóa phần thưởng"
                            >
                              <Trash2 className="w-3.5 h-3.5" />
                            </button>
                          </div>
                        ))}
                      </div>
                    </div>
                  ))}
                </div>
              </div>
            </>
          )}
        </div>
      </div>
    </div>
  );
}
