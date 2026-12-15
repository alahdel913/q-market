"use client";
import { useEffect, useRef, useState } from "react";
import { getCart, clearCart, cartTotal } from "@/lib/cart";
import { apiFetch, formatPrice, newGuid, getSession } from "@/lib/api";

import MapPicker from "@/components/MapPicker";
import { classifyMapsLink, looksLikeLocationLink } from "@/lib/maps-link.mjs";

const locationHint = "حدد موقع المنزل على الخريطة، أو الصق رابط خرائط جوجل واضغط استخدام الرابط.";
const invalidLink = "لم نجد دبوسًا محددًا في هذا الرابط. انسخ رابط المشاركة بعد تحديد المنزل في خرائط جوجل، أو اضغط مكانه على الخريطة أدناه.";

export default function CheckoutPage() {
  const [items, setItems] = useState([]);
  const isYemeniPhone = (v) => /^(\+?967|0)?7[0-9]{8}$/.test(v.trim());

  const [form, setForm] = useState({ name: "", phone: "", address: "", notes: "", fulfillmentType: "Delivery", paymentMethod: "CashOnDelivery" });
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [done, setDone] = useState(null);
  const [pin, setPin] = useState(null);
  const [mapsLink, setMapsLink] = useState("");
  const [linkError, setLinkError] = useState("");
  const [resolving, setResolving] = useState(false);
  const [fee, setFee] = useState(null);
  const revision = useRef(0);
  const linkInput = useRef(null);
  const submitting = useRef(false);

  function updateMapsLink(next) {
    ++revision.current;
    setResolving(false);
    setMapsLink(next);
    setLinkError("");
    if (pin?.source === "link") setPin(null);
  }

  function selectManual(next) {
    ++revision.current;
    setResolving(false);
    setLinkError("");
    setError("");
    setPin({ source: "map", ...next });
  }

  async function useMapsLink(raw, { clearAddress = false } = {}) {
    const id = ++revision.current;
    setError("");
    setLinkError("");
    const parsed = classifyMapsLink(raw);
    if (!parsed) {
      setLinkError(invalidLink);
      return;
    }
    setResolving(true);
    try {
      let coords = parsed.pin;
      if (parsed.kind === "short") {
        const res = await fetch("/location/resolve", {
          method: "POST", headers: { "Content-Type": "application/json" },
          body: JSON.stringify({ link: parsed.url }), cache: "no-store",
          signal: AbortSignal.timeout ? AbortSignal.timeout(7000) : undefined,
        });
        if (res.status === 422 || res.status === 400) throw new Error(invalidLink);
        if (!res.ok) throw new Error();
        coords = await res.json();
      }
      if (id !== revision.current) return;
      if (!coords || !Number.isFinite(coords.lat) || !Number.isFinite(coords.lng) || Math.abs(coords.lat) > 90 || Math.abs(coords.lng) > 180) throw new Error(invalidLink);
      setPin({ lat: coords.lat, lng: coords.lng, source: "link" });
      if (clearAddress) setForm((f) => ({ ...f, address: f.address === raw ? "" : f.address }));
    } catch (e) {
      if (id === revision.current) setLinkError(e.message === invalidLink ? invalidLink : "تعذر فتح الرابط الآن. حاول مرة أخرى أو حدد المنزل على الخريطة.");
    } finally {
      if (id === revision.current) setResolving(false);
    }
  }

  useEffect(() => {
    if (form.fulfillmentType !== "Delivery" || !pin) return;
    let active = true;
    apiFetch(`/api/delivery/price?lat=${pin.lat}&lng=${pin.lng}`, { auth: false })
      .then((data) => {
        if (active) setFee({ pin, amount: typeof data?.totalPrice === "number" ? data.totalPrice : null });
      })
      .catch(() => { if (active) setFee({ pin, amount: null }); });
    return () => { active = false; };
  }, [pin, form.fulfillmentType]);

  useEffect(() => {
    setItems(getCart());
    const s = getSession();
    if (s?.fullName) setForm((f) => ({ ...f, name: s.fullName }));
  }, []);

  async function submit(e) {
    e.preventDefault();
    if (submitting.current || resolving) return;
    setError("");
    if (items.length === 0) { setError("السلة فارغة"); return; }
    if (!isYemeniPhone(form.phone)) { setError("أدخل رقم جوال يمني صحيح مثل 7xxxxxxxx أو 07xxxxxxxx"); return; }
    if (form.fulfillmentType === "Delivery" && looksLikeLocationLink(form.address)) {
      // Support links pasted in the old address field. Preview before making an order.
      updateMapsLink(form.address);
      linkInput.current?.focus();
      await useMapsLink(form.address, { clearAddress: true });
      return;
    }
    if (form.fulfillmentType === "Delivery" && !pin && mapsLink.trim()) {
      linkInput.current?.focus();
      await useMapsLink(mapsLink);
      return;
    }
    if (form.fulfillmentType === "Delivery" && !pin) {
      setError(locationHint);
      linkInput.current?.focus();
      return;
    }
    submitting.current = true;
    setBusy(true);
    try {
      const session = getSession();
      const body = {
        orderGuid: newGuid(),
        name: form.name, phone: form.phone.trim(), notes: form.notes,
        ...(form.fulfillmentType === "Delivery" ? { address: form.address.trim() || null, latitude: pin.lat, longitude: pin.lng } : {}),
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
    finally { submitting.current = false; setBusy(false); }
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
            <input className="input" required dir="ltr" placeholder="7xxxxxxxx" inputMode="tel" value={form.phone} onChange={(e) => setForm({ ...form, phone: e.target.value })} /></div>
        </div>
        <div>
          <label className="label">طريقة الاستلام</label>
          <div className="flex gap-2">
            <button type="button" disabled={busy || resolving} onClick={() => setForm({ ...form, fulfillmentType: "Delivery" })}
              className={form.fulfillmentType === "Delivery" ? "btn-primary flex-1" : "btn-ghost flex-1"}>توصيل للبيت</button>
            <button type="button" disabled={busy || resolving} onClick={() => { setError(""); setForm({ ...form, fulfillmentType: "Pickup" }); }}
              className={form.fulfillmentType === "Pickup" ? "btn-primary flex-1" : "btn-ghost flex-1"}>استلام من المحل</button>
          </div>
        </div>
        {form.fulfillmentType === "Delivery" && (
          <>
            <div><label htmlFor="delivery-address" className="label">الحي أو أقرب معلم (اختياري)</label>
              <input id="delivery-address" className="input" maxLength={300} disabled={busy} placeholder="مثال: الحي، قرب المدرسة" value={form.address} onChange={(e) => setForm({ ...form, address: e.target.value })}
                onPaste={(e) => {
                  const pasted = e.clipboardData.getData("text").trim();
                  if (!looksLikeLocationLink(pasted)) return;
                  e.preventDefault();
                  updateMapsLink(pasted.slice(0, 4096));
                  linkInput.current?.focus();
                }} />
            </div>
            <div>
              <label htmlFor="delivery-maps-link" className="label">رابط خرائط جوجل</label>
              <div className="flex flex-wrap items-center gap-2">
                <input id="delivery-maps-link" ref={linkInput} className="input min-w-0 flex-[1_1_12rem]" type="text" inputMode="url" dir="ltr" autoComplete="off" maxLength={4096}
                  value={mapsLink} placeholder="https://maps.app.goo.gl/…" disabled={busy} onChange={(e) => updateMapsLink(e.target.value)}
                  onKeyDown={(e) => { if (e.key === "Enter") { e.preventDefault(); if (!busy && !resolving && mapsLink.trim()) useMapsLink(mapsLink); } }} />
                <button type="button" className="btn-ghost shrink-0" disabled={busy || resolving || !mapsLink.trim()} onClick={() => useMapsLink(mapsLink)}>
                  {resolving ? "جارٍ فتح الرابط…" : "استخدام الرابط"}
                </button>
              </div>
              <p className="mt-1 text-xs text-brand-600 dark:text-brand-300">انسخ رابط مشاركة الدبوس من خرائط جوجل. بعد استخدامه راجع مكان الدبوس أدناه ثم أكّد الطلب.</p>
              {linkError && <p role="alert" className="mt-1 text-sm text-red-600">{linkError}</p>}
            </div>
            <MapPicker value={pin} onChange={selectManual} disabled={busy || resolving} />
          </>
        )}
        <div><label className="label">ملاحظات (اختياري)</label>
          <input className="input" value={form.notes} onChange={(e) => setForm({ ...form, notes: e.target.value })} /></div>
        <div><label className="label">طريقة الدفع</label>
          <input className="input" value="الدفع عند الاستلام" disabled /></div>
        <div className="flex items-center justify-between border-t border-brand-100 pt-3 dark:border-brand-800">
          <span className="font-bold">إجمالي المنتجات</span>
          <span className="font-black text-gold-dark dark:text-gold">{formatPrice(cartTotal(items))}</span>
        </div>
        {form.fulfillmentType === "Delivery" && (
          fee?.pin === pin && pin && fee.amount !== null
            ? <div className="text-sm"><div className="flex justify-between"><span>رسوم التوصيل</span><span>{formatPrice(fee.amount)}</span></div><div className="mt-1 flex justify-between font-bold"><span>الإجمالي التقديري</span><span>{formatPrice(cartTotal(items) + fee.amount)}</span></div></div>
            : <p className="text-xs text-brand-600 dark:text-brand-300">{!pin ? "تظهر رسوم التوصيل بعد تحديد الموقع." : fee?.pin === pin ? "تعذر عرض تقدير رسوم التوصيل الآن." : "جارٍ تقدير رسوم التوصيل…"}</p>
        )}
        {error && <p role="alert" className="text-sm font-bold text-red-600">{error}</p>}
        <button className="btn-gold w-full" disabled={busy || resolving}>{busy ? "جاري إرسال الطلب…" : "تأكيد الطلب"}</button>
      </form>
    </div>
  );
}