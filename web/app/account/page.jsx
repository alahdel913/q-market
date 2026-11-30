"use client";
import { useEffect, useState } from "react";
import { useRouter } from "next/navigation";
import { apiFetch, formatPrice, formatDate, getSession, ORDER_STATUSES } from "@/lib/api";

function Stars({ value, onChange }) {
  return (
    <span className="text-2xl" dir="ltr">
      {[1, 2, 3, 4, 5].map((s) => (
        <button key={s} type="button" onClick={() => onChange(s)} className={s <= value ? "text-gold" : "text-brand-300"}>★</button>
      ))}
    </span>
  );
}

export default function AccountPage() {
  const router = useRouter();
  const [orders, setOrders] = useState([]);
  const [statement, setStatement] = useState(null);
  const [error, setError] = useState("");
  const [rating, setRating] = useState(null); // الطلب الجاري تقييمه
  const [stars, setStars] = useState({ order: 5, courier: 5, comment: "" });
  const [msg, setMsg] = useState("");

  async function load() {
    try {
      const [o, st] = await Promise.all([
        apiFetch("/api/customers/me/orders"),
        apiFetch("/api/customers/me/statement"),
      ]);
      setOrders(o || []);
      setStatement(st);
    } catch (e) { setError(e.message); }
  }
  useEffect(() => {
    if (!getSession()) { router.push("/login"); return; }
    load();
  }, []);

  async function reorder(id) {
    try { await apiFetch(`/api/orders/${id}/reorder`, { method: "POST" }); setMsg("أُنشئ طلب جديد بنفس الأصناف ✓"); load(); }
    catch (e) { setError(e.message); }
  }
  async function submitRating(e) {
    e.preventDefault();
    try {
      await apiFetch(`/api/orders/${rating.id}/rate`, {
        method: "POST",
        body: { orderStars: stars.order, courierStars: stars.courier, comment: stars.comment },
      });
      setRating(null); setMsg("شكراً لتقييمك ✓");
    } catch (e2) { setError(e2.message); }
  }

  return (
    <div className="space-y-6">
      <h1 className="text-2xl font-black">حسابي</h1>
      {error && <p className="font-bold text-red-600">{error}</p>}
      {msg && <p className="font-bold text-green-700 dark:text-gold">{msg}</p>}

      {statement && (
        <div className="card grid grid-cols-3 gap-3 p-4 text-center">
          <div><div className="text-sm text-brand-500">إجمالي الحركات</div><div className="text-xl font-black">{formatPrice(statement.totalDebit)}</div></div>
          <div><div className="text-sm text-brand-500">المدفوع</div><div className="text-xl font-black">{formatPrice(statement.totalCredit)}</div></div>
          <div><div className="text-sm text-brand-500">المتبقي</div><div className="text-xl font-black text-gold-dark dark:text-gold">{formatPrice(statement.balance)}</div></div>
        </div>
      )}

      <section>
        <h2 className="mb-3 text-xl font-black">طلباتي</h2>
        {orders.length === 0 && <p>لا توجد طلبات بعد.</p>}
        <div className="space-y-3">
          {orders.map((o) => (
            <div key={o.id} className="card p-4">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <div>
                  <span className="font-black">طلب #{o.id}</span>{" "}
                  <span className="text-sm text-brand-500">{formatDate(o.orderDate)}</span>
                </div>
                <span className="badge bg-brand-100 text-brand-800 dark:bg-brand-800 dark:text-brand-100">{ORDER_STATUSES[o.status] || o.status}</span>
              </div>
              <div className="mt-2 text-sm text-brand-600 dark:text-brand-300">
                {o.details.map((d) => `${d.productName} × ${d.quantity}`).join("، ")}
              </div>
              <div className="mt-2 flex flex-wrap items-center justify-between gap-2">
                <div className="font-black">{formatPrice(o.total)}{o.fulfillmentType === "Pickup" && <span className="mr-2 text-xs font-normal">(استلام من المحل)</span>}</div>
                <div className="flex gap-2">
                  <button className="btn-ghost !py-1 text-sm" onClick={() => reorder(o.id)}>اطلب مرة ثانية</button>
                  {o.status === "Delivered" && (
                    <button className="btn-gold !py-1 text-sm" onClick={() => setRating(o)}>قيّم الطلب</button>
                  )}
                </div>
              </div>
            </div>
          ))}
        </div>
      </section>

      {rating && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/50 p-4">
          <form onSubmit={submitRating} className="card w-full max-w-md space-y-4 p-6">
            <h3 className="text-lg font-black">تقييم الطلب #{rating.id}</h3>
            <div><label className="label">الطلب</label><Stars value={stars.order} onChange={(v) => setStars({ ...stars, order: v })} /></div>
            <div><label className="label">المندوب</label><Stars value={stars.courier} onChange={(v) => setStars({ ...stars, courier: v })} /></div>
            <div><label className="label">تعليق (اختياري)</label>
              <input className="input" value={stars.comment} onChange={(e) => setStars({ ...stars, comment: e.target.value })} /></div>
            <div className="flex gap-2">
              <button className="btn-primary flex-1">إرسال التقييم</button>
              <button type="button" className="btn-ghost" onClick={() => setRating(null)}>إلغاء</button>
            </div>
          </form>
        </div>
      )}
    </div>
  );
}
