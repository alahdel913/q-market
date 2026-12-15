"use client";
import { useEffect, useRef, useState } from "react";
import { useRouter } from "next/navigation";
import { apiFetch, saveSession } from "@/lib/api";

const GOOGLE_CLIENT_ID = process.env.NEXT_PUBLIC_GOOGLE_CLIENT_ID || "";

export default function LoginPage() {
  const router = useRouter();
  const [mode, setMode] = useState("customer"); // customer للزبون | staff للموظف
  const [phone, setPhone] = useState("");
  const isYemeniPhone = (v) => /^(\+?967|0)?7[0-9]{8}$/.test(v.trim());
  const [password, setPassword] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [needsPhone, setNeedsPhone] = useState(false);
  const [newPhone, setNewPhone] = useState("");
  const googleBtn = useRef(null);

  // زر Google الرسمي للزبون
  useEffect(() => {
    if (mode !== "customer" || needsPhone || !GOOGLE_CLIENT_ID || !googleBtn.current) return;
    const s = document.createElement("script");
    s.src = "https://accounts.google.com/gsi/client";
    s.async = true;
    s.onload = () => {
      /* global google */
      google.accounts.id.initialize({
        client_id: GOOGLE_CLIENT_ID,
        callback: async (resp) => {
          setError(""); setBusy(true);
          try {
            const r = await apiFetch("/api/auth/google", { method: "POST", body: { idToken: resp.credential }, auth: false });
            saveSession(r.token, r.fullName, r.role, r.customerId);
            if (r.needsPhone) setNeedsPhone(true);
            else router.push("/account");
          } catch (e2) { setError(e2.message); } finally { setBusy(false); }
        },
      });
      google.accounts.id.renderButton(googleBtn.current, { theme: "outline", size: "large", width: 280, text: "signin_with", locale: "ar" });
    };
    document.body.appendChild(s);
    return () => { try { document.body.removeChild(s); } catch {} };
  }, [mode, needsPhone]);

  async function submitPhone(e) {
    e.preventDefault(); setError("");
    if (!isYemeniPhone(newPhone)) { setError("أدخل رقم جوال يمني صحيح مثل 7xxxxxxxx أو 07xxxxxxxx"); return; }
    setBusy(true);
    try {
      await apiFetch("/api/auth/me/phone", { method: "PUT", body: { phone: newPhone } });
      router.push("/account");
    } catch (e2) { setError(e2.message); } finally { setBusy(false); }
  }

  async function staffLogin(e) {
    e.preventDefault(); setError(""); setBusy(true);
    try {
      const r = await apiFetch("/api/auth/login", { method: "POST", body: { phone, password }, auth: false });
      saveSession(r.token, r.fullName, r.role, r.customerId);
      router.push(["Admin", "Cashier", "Delivery"].includes(r.role) ? "/admin" : "/account");
    } catch (e2) { setError(e2.message); } finally { setBusy(false); }
  }

  if (needsPhone)
    return (
      <div className="mx-auto max-w-md">
        <form onSubmit={submitPhone} className="card space-y-4 p-6">
          <h2 className="text-lg font-black">أكمل رقم جوالك</h2>
          <p className="text-sm text-stone-600">نحتاجه للتوصيل والطلبات — مرة واحدة فقط.</p>
          <div><label className="label">رقم الجوال</label>
            <input className="input" dir="ltr" placeholder="7xxxxxxxx" inputMode="tel" required value={newPhone} onChange={(e) => setNewPhone(e.target.value)} /></div>
          {error && <p className="text-sm font-bold text-red-600">{error}</p>}
          <button className="btn-primary w-full" disabled={busy}>{busy ? "…" : "حفظ ومتابعة"}</button>
        </form>
      </div>
    );

  return (
    <div className="mx-auto max-w-md">
      <div className="mb-4 flex gap-2">
        <button onClick={() => setMode("customer")} className={mode === "customer" ? "btn-primary flex-1" : "btn-ghost flex-1"}>دخول الزبون</button>
        <button onClick={() => setMode("staff")} className={mode === "staff" ? "btn-primary flex-1" : "btn-ghost flex-1"}>دخول الموظفين</button>
      </div>
      <div className="card p-6">
        {mode === "customer" ? (
          <div className="space-y-4 text-center">
            <p className="text-sm text-stone-600">سجّل بحساب Google — بلا رموز ولا انتظار رسائل.</p>
            <div className="flex justify-center" ref={googleBtn}></div>
            {!GOOGLE_CLIENT_ID && <p className="text-sm font-bold text-red-600">دخول Google غير مفعّل بعد في هذا النشر</p>}
            {error && <p className="text-sm font-bold text-red-600">{error}</p>}
            {busy && <p>…</p>}
          </div>
        ) : (
          <form onSubmit={staffLogin} className="space-y-4">
            <div><label className="label">رقم الجوال</label>
              <input className="input" dir="ltr" placeholder="7xxxxxxxx" inputMode="tel" required value={phone} onChange={(e) => setPhone(e.target.value)} /></div>
            <div><label className="label">كلمة المرور</label>
              <input className="input" type="password" dir="ltr" required value={password} onChange={(e) => setPassword(e.target.value)} /></div>
            {error && <p className="text-sm font-bold text-red-600">{error}</p>}
            <button className="btn-primary w-full" disabled={busy}>{busy ? "…" : "دخول"}</button>
          </form>
        )}
      </div>
    </div>
  );
}