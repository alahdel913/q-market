"use client";
import { useEffect, useState } from "react";
import { getCart, clearCart, cartTotal } from "@/lib/cart";
import { apiFetch, formatPrice, newGuid, getSession } from "@/lib/api";

export default function CheckoutPage() {
  const [items, setItems] = useState([]);
  const [form, setForm] = useState({ name: "", phone: "", address: "", notes: "", fulfillmentType: "Delivery", paymentMethod: "CashOnDelivery" });
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [done, setDone] = useState(null);

  useEffect(() => {
    setItems(getCart());
    const s = getSession();
    if (s?.fullName) setForm((f) => ({ ...f, name: s.fullName }));
  }, []);

  async function submit(e) {
    e.preventDefault();
    setError("");
    if (items.length === 0) { setError("السلة فارغة"); return; }
    setBusy(true);
    try {
      const session = getSession();
      const body = {
        orderGuid: newGuid(),
        name: form.name, phone: form.phone, address: form.address, notes: form.notes,
        fulfillmentType: form.fulfillmentType, paymentMethod: form.paymentMethod,
        items: items.map((i) => ({ productId: i.id, quantity: i.qty })),
      };
      // الزبون المسجل يطلب بحسابه، والضيف عبر نقطة نهاية الضيوف
      const order = session?.role === "Customer"
        ? await apiFetch("/api/orders", { method: "POST", body })
        : await apiFetch("/api/orders/guest", { method: "POST", body, auth: false });
      clearCart();
      setDone(order);
    } catch (e2) { setError(e2.message); }
    finally { setBusy(false); }
  }

  if (done)
    return (
      <div className="card mx-auto max-w-lg p-8 text-center">
        <div className="text-5xl">✅</div>
        <h1 className="mt-3 text-2xl font-black">استلمنا طلبك رقم {done.id}</h1>
        <p className="mt-2">الإجمالي: <span className="font-black text-gold-dark dark:text-gold">{formatPrice(done.total)}</span>
          {done.fulfillmentType === "Delivery" ? " شامل التوصيل" : " — استلام من المحل"}</p>
        <p className="mt-1 text-sm text-brand-500">الدفع عند الاستلام. سنتواصل معك على جوالك.</p>
        <a href="/" className="btn-primary mt-4 inline-flex">متابعة التسوق</a>
      </div>
    );

  return (
    <div className="mx-auto max-w-xl">
      <h1 className="mb-4 text-2xl font-black">إتمام الطلب</h1>
      <form onSubmit={submit} className="card space-y-4 p-6">
        <div className="grid grid-cols-2 gap-3">
          <div><label className="label">الاسم</label>
            <input className="input" required value={form.name} onChange={(e) => setForm({ ...form, name: e.target.value })} /></div>
          <div><label className="label">رقم الجوال</label>
            <input className="input" required dir="ltr" placeholder="05xxxxxxxx" value={form.phone} onChange={(e) => setForm({ ...form, phone: e.target.value })} /></div>
        </div>
        <div>
          <label className="label">طريقة الاستلام</label>
          <div className="flex gap-2">
            <button type="button" onClick={() => setForm({ ...form, fulfillmentType: "Delivery" })}
              className={form.fulfillmentType === "Delivery" ? "btn-primary flex-1" : "btn-ghost flex-1"}>توصيل للبيت</button>
            <button type="button" onClick={() => setForm({ ...form, fulfillmentType: "Pickup" })}
              className={form.fulfillmentType === "Pickup" ? "btn-primary flex-1" : "btn-ghost flex-1"}>استلام من المحل</button>
          </div>
        </div>
        {form.fulfillmentType === "Delivery" && (
          <div><label className="label">العنوان</label>
            <input className="input" required value={form.address} onChange={(e) => setForm({ ...form, address: e.target.value })} /></div>
        )}
        <div><label className="label">ملاحظات (اختياري)</label>
          <input className="input" value={form.notes} onChange={(e) => setForm({ ...form, notes: e.target.value })} /></div>
        <div><label className="label">طريقة الدفع</label>
          <input className="input" value="الدفع عند الاستلام" disabled /></div>
        <div className="flex items-center justify-between border-t border-brand-100 pt-3 dark:border-brand-800">
          <span className="font-bold">إجمالي المنتجات</span>
          <span className="font-black text-gold-dark dark:text-gold">{formatPrice(cartTotal(items))}</span>
        </div>
        {form.fulfillmentType === "Delivery" && <p className="text-xs text-brand-500">يُحسب سعر التوصيل حسب المسافة ويُضاف عند تأكيد الطلب.</p>}
        {error && <p className="text-sm font-bold text-red-600">{error}</p>}
        <button className="btn-gold w-full" disabled={busy}>{busy ? "جاري إرسال الطلب…" : "تأكيد الطلب"}</button>
      </form>
    </div>
  );
}
