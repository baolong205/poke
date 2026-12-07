import React, { useState, useEffect } from 'react';
import { Gift, Save, RotateCcw, Plus, Trash2, Flame } from 'lucide-react';

const SDG_PRESETS = [
  { label: 'Mew (Pokémon)', rewardType: 1, rewardId: 20003, name: 'Mew (Pokémon)', num: 1, quality: 5, iconKey: 'Giai_Ma_Assets/Avatar_Nhan_Vat_Touxiang/677841761.png', hasBlueFlame: true },
  { label: 'Pikachu (Pokémon)', rewardType: 1, rewardId: 20001, name: 'Pikachu (Pokémon)', num: 1, quality: 5, iconKey: 'Giai_Ma_Assets/Avatar_Nhan_Vat_Touxiang/2221835717.png', hasBlueFlame: true },
  { label: 'Diamonds', rewardType: 2, rewardId: 1, name: 'Diamonds', num: 200, quality: 4, iconKey: 'icon_zuanshi', hasBlueFlame: true },
  { label: 'Mega Stone', rewardType: 0, rewardId: 14001, name: 'Mega Evolve Stone', num: 10, quality: 4, iconKey: 'Giai_Ma_Assets/Bieu_Tuong_Tui_Do_Bags/1385717746.png', hasBlueFlame: false },
  { label: 'Capsule Coupon', rewardType: 0, rewardId: 10020, name: 'Pokémon Capsule Coupon', num: 2, quality: 4, iconKey: 'Giai_Ma_Assets/Bieu_Tuong_Tui_Do_Bags/1676914775.png', hasBlueFlame: true },
  { label: 'Bread', rewardType: 0, rewardId: 10023, name: 'Bread', num: 2, quality: 2, iconKey: 'Giai_Ma_Assets/Bieu_Tuong_Tui_Do_Bags/1709885518.png', hasBlueFlame: false },
];

export default function SevenDayGiftManager({ days, apiFetch, onChanged, notify }) {
  const [selectedDay, setSelectedDay] = useState(1);
  const [draft, setDraft] = useState(null);
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    if (!days || days.length === 0) return;
    const found = days.find((d) => d.day === selectedDay) || days[0];
    if (found) {
      setSelectedDay(found.day);
      setDraft(JSON.parse(JSON.stringify(found)));
    }
  }, [days, selectedDay]);

  const handleSaveDay = async () => {
    if (!draft) return;
    setSaving(true);
    try {
      await apiFetch(`/seven-day-gift/${draft.day}`, {
        method: 'PUT',
        body: JSON.stringify({
          label: draft.label || `Day ${draft.day}`,
          rewards: draft.rewards || [],
        }),
      });
      notify(`Đã lưu quà 7-Days Gift (${draft.label}) vào MongoDB & đồng bộ tức thì tới Unity!`);
      onChanged();
    } catch (err) {
      notify(`Lỗi lưu 7-Days Gift: ${err.message}`);
    } finally {
      setSaving(false);
    }
  };

  const handleReset = async () => {
    if (!window.confirm('Khôi phục 7 ngày quà Claim Mew gốc từ UPK?')) return;
    try {
      await apiFetch('/seven-day-gift/reset-defaults', { method: 'POST' });
      notify('Đã khôi phục 7 ngày quà Claim Mew gốc từ UPK!');
      onChanged();
    } catch (err) {
      notify(`Lỗi khôi phục: ${err.message}`);
    }
  };

  const updateReward = (idx, patch) => {
    const next = [...(draft.rewards || [])];
    next[idx] = { ...next[idx], ...patch };
    setDraft({ ...draft, rewards: next });
  };

  const addReward = (preset) => {
    if ((draft.rewards || []).length >= 4) {
      notify('Mỗi ngày 7-Days Gift hiển thị tối đa 4 ô quà (lưới 2×2 như bản gốc).');
      return;
    }
    const item = preset
      ? { ...preset }
      : { rewardType: 2, rewardId: 1, name: 'Diamonds', num: 200, quality: 4, iconKey: 'icon_zuanshi', hasBlueFlame: true };
    delete item.label;
    setDraft({ ...draft, rewards: [...(draft.rewards || []), item] });
  };

  const removeReward = (idx) => {
    setDraft({ ...draft, rewards: (draft.rewards || []).filter((_, i) => i !== idx) });
  };

  return (
    <div className="bg-slate-900 border border-indigo-500/40 rounded-xl p-4 space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h3 className="text-base font-bold text-indigo-300 flex items-center gap-2">
            <Gift className="w-5 h-5" />
            Quản Lý 7-Days Gift (Nút Claim Mew — Sửa Quà 7 Ngày)
          </h3>
          <p className="text-xs text-slate-400 mt-0.5">
            Chỉnh sửa từng ngày (Day 1 → Day 7), số lượng, phẩm chất, icon và hiệu ứng lửa xanh — tự động đồng bộ live vào cửa sổ <b>Claim Mew</b> trên Unity.
          </p>
        </div>
        <button
          type="button"
          onClick={handleReset}
          className="flex items-center gap-1.5 bg-slate-800 hover:bg-slate-700 text-slate-200 px-3 py-1.5 rounded-lg text-xs"
        >
          <RotateCcw className="w-3.5 h-3.5" /> Khôi Phục Gốc UPK
        </button>
      </div>

      {/* Day 1..7 Selector */}
      <div className="flex flex-wrap gap-2">
        {(days || []).map((d) => (
          <button
            key={d.day}
            type="button"
            onClick={() => {
              setSelectedDay(d.day);
              setDraft(JSON.parse(JSON.stringify(d)));
            }}
            className={`px-3.5 py-2 rounded-lg text-xs font-bold border transition ${
              selectedDay === d.day
                ? 'bg-indigo-500 text-white border-indigo-300'
                : 'bg-slate-950 text-slate-300 border-slate-800 hover:border-slate-700'
            }`}
          >
            {d.label || `Day ${d.day}`} ({(d.rewards || []).length}/4)
          </button>
        ))}
      </div>

      {draft && (
        <div className="space-y-3 border-t border-slate-800 pt-3">
          <div className="flex flex-wrap items-end justify-between gap-3">
            <div className="w-60">
              <label className="text-xs text-slate-400">Nhãn Bục Hiển Thị</label>
              <input
                value={draft.label || ''}
                onChange={(e) => setDraft({ ...draft, label: e.target.value })}
                className="w-full mt-1 bg-slate-950 border border-slate-700 rounded-lg px-3 py-1.5 text-sm text-white"
              />
            </div>

            <div className="flex flex-wrap items-center gap-1.5">
              {SDG_PRESETS.map((pr) => (
                <button
                  key={pr.label}
                  type="button"
                  onClick={() => addReward(pr)}
                  className="text-[11px] px-2 py-1 rounded bg-slate-800 hover:bg-slate-700 text-indigo-200 border border-slate-700"
                >
                  + {pr.label}
                </button>
              ))}
              <button
                type="button"
                disabled={saving}
                onClick={handleSaveDay}
                className="flex items-center gap-1.5 bg-emerald-500 hover:bg-emerald-400 text-slate-950 font-bold px-4 py-1.5 rounded-lg text-xs"
              >
                <Save className="w-3.5 h-3.5" /> {saving ? 'Đang lưu...' : `Lưu ${draft.label}`}
              </button>
            </div>
          </div>

          <div className="space-y-2">
            {(draft.rewards || []).map((rw, idx) => (
              <div key={idx} className="grid grid-cols-12 gap-2 items-center bg-slate-950/90 border border-slate-800 p-2.5 rounded-lg text-xs">
                <select
                  value={rw.rewardType}
                  onChange={(e) => updateReward(idx, { rewardType: Number(e.target.value) })}
                  className="col-span-2 bg-slate-900 border border-slate-700 rounded px-1.5 py-1 text-white"
                >
                  <option value={1}>Pokémon</option>
                  <option value={2}>Tiền tệ</option>
                  <option value={0}>Vật phẩm</option>
                </select>
                <input
                  value={rw.name}
                  onChange={(e) => updateReward(idx, { name: e.target.value })}
                  placeholder="Tên phần thưởng"
                  className="col-span-3 bg-slate-900 border border-slate-700 rounded px-2 py-1 text-white"
                />
                <input
                  type="number"
                  min={1}
                  value={rw.num}
                  onChange={(e) => updateReward(idx, { num: Number(e.target.value) })}
                  placeholder="SL"
                  className="col-span-1 bg-slate-900 border border-slate-700 rounded px-2 py-1 text-white"
                />
                <input
                  value={rw.iconKey || ''}
                  onChange={(e) => updateReward(idx, { iconKey: e.target.value })}
                  placeholder="iconKey"
                  className="col-span-3 bg-slate-900 border border-slate-700 rounded px-2 py-1 text-slate-300"
                />
                <label className="col-span-2 flex items-center gap-1 text-sky-300 cursor-pointer">
                  <input
                    type="checkbox"
                    checked={Boolean(rw.hasBlueFlame)}
                    onChange={(e) => updateReward(idx, { hasBlueFlame: e.target.checked })}
                    className="accent-sky-400"
                  />
                  <Flame className="w-3.5 h-3.5" /> Lửa xanh
                </label>
                <button
                  type="button"
                  onClick={() => removeReward(idx)}
                  className="col-span-1 flex justify-center text-rose-400 hover:text-rose-300"
                >
                  <Trash2 className="w-4 h-4" />
                </button>
              </div>
            ))}
          </div>
        </div>
      )}
    </div>
  );
}
