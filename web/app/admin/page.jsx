"use client";
import { useEffect, useState } from "react";
import { apiFetch, formatPrice } from "@/lib/api";

export default function AdminHome() {
  const [data, setData] = useState(null);
  const [error, setError] = useState("");
  useEffect(() => {
    (async () => {
      try {
        const today = new Date().toISOString().slice(0, 10);
        const [sales, profits, orders, low, expiring, stagnant] = await Promise.all([
          apiFetch(`/api/reports/sales?from=${today}&to=${today}`),
          apiFetch(`/api/reports/profits?from=${today}&to=${today}`),
          apiFetch("/api/orders"),
          apiFetch("/api/inventory/low-stock"),
          apiFetch("/api/inventory/expiring-soon"),
          apiFetch("/api/inventory/stagnant"),
        ]);
        setData({ sales, profits, orders, low, expiring, stagnant });
      } catch (e) { setError(e.message); }
    })();
  }, []);
  if (error) return <p className="font-bold text-red-600">{error}</p>;
  if (!data) return <p>جاري التحميل…</p>;
  const newOrders = data.orders.filter((o) => o.status === "New").length;
  const cards = [
    ["مبيعات اليوم", formatPrice(data.sales.total)],
    ["صافي ربح اليوم", formatPrice(data.profits.netProfit)],
    ["طلبات جديدة", newOrders],
    ["أصناف شارفت على النفاد", data.low.length],
    ["أصناف قرب انتهاؤها", data.expiring.length],
    ["أصناف راكدة (30 يوم بدون بيع)", data.stagnant.length],
  ];
  return (
    <div>
      <h1 className="mb-4 text-2xl font-black">لوحة التحكم</h1>
      <div className="grid grid-cols-2 gap-3 lg:grid-cols-3">
        {cards.map(([label, value]) => (
          <div key={label} className="card p-4 text-center">
            <div className="text-sm text-brand-500">{label}</div>
            <div className="mt-1 text-2xl font-black text-brand-900 dark:text-gold">{value}</div>
          </div>
        ))}
      </div>
    </div>
  );
}
