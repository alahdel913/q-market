"use client";
import { useEffect, useState } from "react";
import { apiFetch, formatPrice, formatDate, ORDER_STATUSES } from "@/lib/api";

const FLOW = ["New", "Preparing", "Ready", "OutForDelivery", "Delivered", "Cancelled"];

export default function AdminOrders() {
  const [orders, setOrders] = useState([]);
  const [filter, setFilter] = useState("");
  const [error, setError] = useState("");

  async function load() {
    try { setOrders(await apiFetch(`/api/orders${filter ? `?status=${filter}` : ""}`)); }
    catch (e) { setError(e.message); }
  }
  useEffect(() => { load(); }, [filter]);

  async function setStatus(id, status) {
    try { await apiFetch(`/api/orders/${id}/status`, { method: "PUT", body: { status } }); load(); }
    catch (e) { setError(e.message); }
  }

  return (
    <div className="space-y-4">
      <div className="flex items-center justify-between">
        <h1 className="text-2xl font-black">الطلبات</h1>
        <select className="input max-w-40" value={filter} onChange={(e) => setFilter(e.target.value)}>
          <option value="">كل الحالات</option>
          {FLOW.map((s) => <option key={s} value={s}>{ORDER_STATUSES[s]}</option>)}
        </select>
      </div>
      {error && <p className="font-bold text-red-600">{error}</p>}
      {orders.length === 0 && <p>لا توجد طلبات.</p>}
      <div className="space-y-3">
        {orders.map((o) => (
          <div key={o.id} className="card p-4">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <div><b>#{o.id}</b> — {o.customerName} <span dir="ltr" className="text-sm text-brand-500">{o.customerPhone}</span></div>
              <span className="text-sm text-brand-500">{formatDate(o.orderDate)}</span>
            </div>
            <div className="mt-1 text-sm text-brand-600 dark:text-brand-300">
              {o.details.map((d) => `${d.productName} × ${d.quantity}`).join("، ")}
            </div>
            {o.address && <div className="mt-1 text-xs text-brand-500">📍 {o.address}</div>}
            <div className="mt-3 flex flex-wrap items-center justify-between gap-2">
              <div className="font-black">{formatPrice(o.total)}
                <span className="mr-2 text-xs font-normal text-brand-500">
                  {o.fulfillmentType === "Pickup" ? "استلام من المحل" : "توصيل"} · {o.paymentMethod === "CashOnDelivery" ? "عند الاستلام" : o.paymentMethod}
                </span>
              </div>
              <select className="input max-w-44 !py-1.5" value={o.status} onChange={(e) => setStatus(o.id, e.target.value)}>
                {FLOW.map((s) => <option key={s} value={s}>{ORDER_STATUSES[s]}</option>)}
              </select>
            </div>
          </div>
        ))}
      </div>
    </div>
  );
}
