"use client";
import { useEffect, useState } from "react";
import { apiFetch } from "@/lib/api";

const LEVEL_STYLE = {
  "عاجل": "bg-red-100 text-red-800",
  "قريب": "bg-orange-100 text-orange-800",
  "تنبيه مبكر": "bg-yellow-100 text-yellow-800",
};

export default function AdminInventory() {
  const [data, setData] = useState(null);
  const [error, setError] = useState("");
  useEffect(() => {
    (async () => {
      try {
        const [low, expiring, stagnant] = await Promise.all([
          apiFetch("/api/inventory/low-stock"),
          apiFetch("/api/inventory/expiring-soon"),
          apiFetch("/api/inventory/stagnant"),
        ]);
        setData({ low, expiring, stagnant });
      } catch (e) { setError(e.message); }
    })();
  }, []);
  if (error) return <p className="font-bold text-red-600">{error}</p>;
  if (!data) return <p>جاري التحميل…</p>;
  return (
    <div className="space-y-6">
      <h1 className="text-2xl font-black">المخزون والتنبيهات</h1>

      <section>
        <h2 className="mb-2 text-lg font-black text-red-700 dark:text-red-400">تنبيهات تاريخ الانتهاء (30/14/7 يوم)</h2>
        {data.expiring.length === 0 ? <p className="text-sm">لا توجد أصناف قريبة الانتهاء.</p> : (
          <div className="card overflow-x-auto"><table className="w-full text-sm">
            <thead><tr className="border-b border-brand-100 text-right dark:border-brand-800">
              <th className="p-3">المنتج</th><th className="p-3">الباركود</th><th className="p-3">الانتهاء</th><th className="p-3">الأيام المتبقية</th><th className="p-3">الكمية</th><th className="p-3">المستوى</th>
            </tr></thead>
            <tbody>{data.expiring.map((p) => (
              <tr key={p.id} className="border-b border-brand-50 dark:border-brand-800/50">
                <td className="p-3 font-bold">{p.name}</td><td className="p-3" dir="ltr">{p.barcode}</td>
                <td className="p-3" dir="ltr">{p.expiryDate?.slice(0, 10)}</td><td className="p-3">{p.daysLeft}</td><td className="p-3">{p.quantity}</td>
                <td className="p-3"><span className={`badge ${LEVEL_STYLE[p.alertLevel] || "bg-brand-100"}`}>{p.alertLevel}</span></td>
              </tr>))}
            </tbody></table></div>
        )}
      </section>

      <section>
        <h2 className="mb-2 text-lg font-black text-orange-700 dark:text-orange-400">أصناف شارفت على النفاد</h2>
        {data.low.length === 0 ? <p className="text-sm">لا يوجد.</p> : (
          <div className="grid grid-cols-2 gap-2 sm:grid-cols-3 lg:grid-cols-4">
            {data.low.map((p) => <div key={p.id} className="card p-3"><b>{p.name}</b><div className="text-sm text-brand-500">المتبقي: {p.quantity}</div></div>)}
          </div>
        )}
      </section>

      <section>
        <h2 className="mb-2 text-lg font-black text-brand-700 dark:text-brand-300">أصناف راكدة (30 يوم بدون بيع)</h2>
        {data.stagnant.length === 0 ? <p className="text-sm">لا يوجد.</p> : (
          <div className="grid grid-cols-2 gap-2 sm:grid-cols-3 lg:grid-cols-4">
            {data.stagnant.map((p) => (
              <div key={p.id} className="card p-3"><b>{p.name}</b>
                <div className="text-sm text-brand-500">الكمية: {p.quantity}</div>
                <div className="text-xs text-brand-400">آخر بيع: {p.lastSoldAt ? p.lastSoldAt.slice(0, 10) : "لم يُبع أبداً"}</div>
              </div>))}
          </div>
        )}
      </section>
    </div>
  );
}
