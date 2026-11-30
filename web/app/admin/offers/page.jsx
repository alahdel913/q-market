"use client";
import { useEffect, useState } from "react";
import { apiFetch, formatPrice } from "@/lib/api";

export default function AdminOffers() {
  const [offers, setOffers] = useState([]);
  const [products, setProducts] = useState([]);
  const [form, setForm] = useState({ productId: "", oldPrice: "", newPrice: "", startDate: "", endDate: "" });
  const [error, setError] = useState("");
  const [msg, setMsg] = useState("");

  async function load() {
    try {
      const [o, p] = await Promise.all([apiFetch("/api/offers?all=true"), apiFetch("/api/products")]);
      setOffers(o || []); setProducts(p || []);
    } catch (e) { setError(e.message); }
  }
  useEffect(() => { load(); }, []);

  function pickProduct(id) {
    const p = products.find((x) => x.id === Number(id));
    setForm({ ...form, productId: id, oldPrice: p ? String(p.salePrice) : "" });
  }
  async function save(e) {
    e.preventDefault(); setError(""); setMsg("");
    try {
      await apiFetch("/api/offers", {
        method: "POST",
        body: {
          productId: Number(form.productId), oldPrice: Number(form.oldPrice), newPrice: Number(form.newPrice),
          startDate: form.startDate, endDate: form.endDate, isActive: true,
        },
      });
      setMsg("أُنشئ العرض وأُرسل إشعار تلقائي لكل الزبائن ✓");
      setForm({ productId: "", oldPrice: "", newPrice: "", startDate: "", endDate: "" });
      load();
    } catch (e2) { setError(e2.message); }
  }
  async function remove(id) {
    if (!confirm("حذف هذا العرض؟")) return;
    try { await apiFetch(`/api/offers/${id}`, { method: "DELETE" }); load(); } catch (e) { setError(e.message); }
  }

  return (
    <div className="space-y-4">
      <h1 className="text-2xl font-black">العروض</h1>
      <form onSubmit={save} className="card grid grid-cols-2 gap-3 p-4 lg:grid-cols-6">
        <select className="input col-span-2" required value={form.productId} onChange={(e) => pickProduct(e.target.value)}>
          <option value="">اختر المنتج…</option>
          {products.map((p) => <option key={p.id} value={p.id}>{p.name}</option>)}
        </select>
        <input className="input" type="number" step="0.01" dir="ltr" placeholder="السعر القديم" required value={form.oldPrice} onChange={(e) => setForm({ ...form, oldPrice: e.target.value })} />
        <input className="input" type="number" step="0.01" dir="ltr" placeholder="سعر العرض" required value={form.newPrice} onChange={(e) => setForm({ ...form, newPrice: e.target.value })} />
        <input className="input" type="date" dir="ltr" required value={form.startDate} onChange={(e) => setForm({ ...form, startDate: e.target.value })} />
        <input className="input" type="date" dir="ltr" required value={form.endDate} onChange={(e) => setForm({ ...form, endDate: e.target.value })} />
        <button className="btn-gold col-span-2 lg:col-span-6">إنشاء العرض + إشعار الزبائن</button>
      </form>
      {error && <p className="font-bold text-red-600">{error}</p>}
      {msg && <p className="font-bold text-green-700 dark:text-gold">{msg}</p>}
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-3">
        {offers.map((o) => (
          <div key={o.id} className="card p-4">
            <div className="flex items-center justify-between">
              <b>{o.productName}</b>
              <span className={`badge ${o.isActive ? "bg-green-100 text-green-800" : "bg-brand-100 text-brand-500"}`}>{o.isActive ? "فعّال" : "منتهي"}</span>
            </div>
            <div className="mt-1 text-sm"><span className="line-through text-brand-400">{formatPrice(o.oldPrice)}</span> ← <b className="text-gold-dark dark:text-gold">{formatPrice(o.newPrice)}</b></div>
            <div className="mt-1 text-xs text-brand-500" dir="ltr">{o.startDate?.slice(0, 10)} → {o.endDate?.slice(0, 10)}</div>
            <button className="btn-ghost mt-2 !py-1 text-xs text-red-600" onClick={() => remove(o.id)}>حذف</button>
          </div>
        ))}
      </div>
    </div>
  );
}
