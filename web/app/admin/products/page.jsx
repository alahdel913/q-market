"use client";
import { useEffect, useState } from "react";
import { apiFetch, formatPrice } from "@/lib/api";

const EMPTY = { name: "", barcode: "", categoryId: "", purchasePrice: "", salePrice: "", quantity: "", expiryDate: "", isActive: true };

export default function AdminProducts() {
  const [products, setProducts] = useState([]);
  const [categories, setCategories] = useState([]);
  const [q, setQ] = useState("");
  const [editing, setEditing] = useState(null); // null | {id?, ...form}
  const [error, setError] = useState("");

  async function load() {
    try {
      const [p, c] = await Promise.all([
        apiFetch(`/api/products${q ? `?q=${encodeURIComponent(q)}` : ""}`),
        apiFetch("/api/categories"),
      ]);
      setProducts(p || []); setCategories(c || []);
    } catch (e) { setError(e.message); }
  }
  useEffect(() => { load(); }, [q]);

  async function save(e) {
    e.preventDefault(); setError("");
    const body = {
      name: editing.name, barcode: editing.barcode,
      categoryId: editing.categoryId ? Number(editing.categoryId) : null,
      purchasePrice: Number(editing.purchasePrice), salePrice: Number(editing.salePrice),
      quantity: Number(editing.quantity), expiryDate: editing.expiryDate || null, isActive: !!editing.isActive,
    };
    try {
      if (editing.id) await apiFetch(`/api/products/${editing.id}`, { method: "PUT", body });
      else await apiFetch("/api/products", { method: "POST", body });
      setEditing(null); load();
    } catch (e2) { setError(e2.message); }
  }
  async function remove(id) {
    if (!confirm("حذف هذا المنتج؟")) return;
    try { await apiFetch(`/api/products/${id}`, { method: "DELETE" }); load(); }
    catch (e) { setError(e.message); }
  }

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h1 className="text-2xl font-black">المنتجات</h1>
        <div className="flex gap-2">
          <input className="input max-w-56" placeholder="بحث…" value={q} onChange={(e) => setQ(e.target.value)} />
          <button className="btn-primary" onClick={() => setEditing({ ...EMPTY })}>+ منتج جديد</button>
        </div>
      </div>
      {error && <p className="font-bold text-red-600">{error}</p>}
      <div className="card overflow-x-auto">
        <table className="w-full text-sm">
          <thead><tr className="border-b border-brand-100 text-right dark:border-brand-800">
            <th className="p-3">الاسم</th><th className="p-3">الباركود</th><th className="p-3">سعر البيع</th>
            <th className="p-3">سعر الشراء</th><th className="p-3">الكمية</th><th className="p-3">الحالة</th><th className="p-3"></th>
          </tr></thead>
          <tbody>
            {products.map((p) => (
              <tr key={p.id} className="border-b border-brand-50 dark:border-brand-800/50">
                <td className="p-3 font-bold">{p.name}</td>
                <td className="p-3" dir="ltr">{p.barcode}</td>
                <td className="p-3">{formatPrice(p.salePrice)}</td>
                <td className="p-3">{formatPrice(p.purchasePrice)}</td>
                <td className="p-3">{p.quantity}</td>
                <td className="p-3">{p.isActive ? <span className="badge bg-green-100 text-green-800">فعّال</span> : <span className="badge bg-red-100 text-red-800">موقوف</span>}</td>
                <td className="p-3 whitespace-nowrap">
                  <button className="btn-ghost !px-2 !py-1 text-xs" onClick={() => setEditing({ ...p, categoryId: p.categoryId ?? "", expiryDate: p.expiryDate?.slice(0, 10) ?? "" })}>تعديل</button>{" "}
                  <button className="btn-ghost !px-2 !py-1 text-xs text-red-600" onClick={() => remove(p.id)}>حذف</button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>

      {editing && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/50 p-4">
          <form onSubmit={save} className="card w-full max-w-lg space-y-3 p-6">
            <h3 className="text-lg font-black">{editing.id ? `تعديل: ${editing.name}` : "منتج جديد"}</h3>
            <div className="grid grid-cols-2 gap-3">
              <div><label className="label">الاسم</label><input className="input" required value={editing.name} onChange={(e) => setEditing({ ...editing, name: e.target.value })} /></div>
              <div><label className="label">الباركود</label><input className="input" required dir="ltr" value={editing.barcode} onChange={(e) => setEditing({ ...editing, barcode: e.target.value })} /></div>
              <div><label className="label">التصنيف</label>
                <select className="input" value={editing.categoryId} onChange={(e) => setEditing({ ...editing, categoryId: e.target.value })}>
                  <option value="">بدون</option>
                  {categories.map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
                </select></div>
              <div><label className="label">تاريخ الانتهاء</label><input className="input" type="date" dir="ltr" value={editing.expiryDate} onChange={(e) => setEditing({ ...editing, expiryDate: e.target.value })} /></div>
              <div><label className="label">سعر الشراء</label><input className="input" type="number" step="0.01" dir="ltr" required value={editing.purchasePrice} onChange={(e) => setEditing({ ...editing, purchasePrice: e.target.value })} /></div>
              <div><label className="label">سعر البيع</label><input className="input" type="number" step="0.01" dir="ltr" required value={editing.salePrice} onChange={(e) => setEditing({ ...editing, salePrice: e.target.value })} /></div>
              <div><label className="label">الكمية</label><input className="input" type="number" step="0.01" dir="ltr" required value={editing.quantity} onChange={(e) => setEditing({ ...editing, quantity: e.target.value })} /></div>
              <label className="mt-6 flex items-center gap-2"><input type="checkbox" checked={!!editing.isActive} onChange={(e) => setEditing({ ...editing, isActive: e.target.checked })} /> فعّال</label>
            </div>
            <div className="flex gap-2">
              <button className="btn-primary flex-1">حفظ</button>
              <button type="button" className="btn-ghost" onClick={() => setEditing(null)}>إلغاء</button>
            </div>
          </form>
        </div>
      )}
    </div>
  );
}
