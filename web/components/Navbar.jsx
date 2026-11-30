"use client";
import Link from "next/link";
import { useEffect, useState } from "react";
import ThemeToggle from "./ThemeToggle";
import Logo from "./Logo";
import { getCart, cartCount } from "@/lib/cart";
import { getSession, clearSession, getToken, API_URL, refreshSettings } from "@/lib/api";

export default function Navbar() {
  const [count, setCount] = useState(0);
  const [session, setSession] = useState(null);
  const [toast, setToast] = useState(null);

  useEffect(() => {
    refreshSettings();
    setCount(cartCount(getCart()));
    setSession(getSession());
    const onCart = () => setCount(cartCount(getCart()));
    window.addEventListener("qm_cart", onCart);
    return () => window.removeEventListener("qm_cart", onCart);
  }, []);

  // إشعارات فورية عبر SignalR (عروض جديدة وغيرها)
  useEffect(() => {
    const token = getToken();
    if (!token) return;
    let conn;
    let stopped = false;
    (async () => {
      try {
        const { HubConnectionBuilder, LogLevel, HttpTransportType } = await import("@microsoft/signalr");
        // عبر بروكسي Vercel (نفس الأصل) لا تتوفر WebSockets — نستخدم LongPolling مباشرة
        const sameOriginProxy = !API_URL;
        conn = new HubConnectionBuilder()
          .withUrl(`${API_URL}/hubs/notifications`, {
            accessTokenFactory: () => token,
            ...(sameOriginProxy ? { transport: HttpTransportType.LongPolling } : {}),
          })
          .withAutomaticReconnect()
          .configureLogging(LogLevel.None)
          .build();
        conn.on("NotificationReceived", (n) => {
          setToast(`${n.title}: ${n.body}`);
          setTimeout(() => setToast(null), 6000);
        });
        await conn.start();
        if (stopped) await conn.stop();
      } catch { /* الاتصال الفوري اختياري */ }
    })();
    return () => { stopped = true; conn?.stop().catch(() => {}); };
  }, []);

  const isStaff = session && ["Admin", "Cashier", "Delivery"].includes(session.role);

  return (
    <header className="sticky top-0 z-40 bg-brand-900 text-white shadow">
      <div className="mx-auto flex max-w-6xl items-center justify-between gap-3 px-4 py-3">
        <Link href="/"><Logo /></Link>
        <nav className="flex items-center gap-2 text-sm font-bold">
          <Link className="rounded-lg px-3 py-2 hover:bg-brand-800" href="/">المتجر</Link>
          <Link className="relative rounded-lg px-3 py-2 hover:bg-brand-800" href="/cart">
            السلة
            {count > 0 && <span className="absolute -top-1 -left-1 rounded-full bg-gold px-1.5 text-xs text-brand-950">{count}</span>}
          </Link>
          {session ? (
            <>
              {isStaff ? (
                <Link className="rounded-lg px-3 py-2 hover:bg-brand-800" href="/admin">لوحة التحكم</Link>
              ) : (
                <Link className="rounded-lg px-3 py-2 hover:bg-brand-800" href="/account">حسابي</Link>
              )}
              <button className="rounded-lg px-3 py-2 hover:bg-brand-800" onClick={() => { clearSession(); location.href = "/"; }}>خروج</button>
            </>
          ) : (
            <Link className="rounded-lg px-3 py-2 hover:bg-brand-800" href="/login">دخول</Link>
          )}
          <ThemeToggle />
        </nav>
      </div>
      {toast && <div className="bg-gold px-4 py-2 text-center text-sm font-bold text-brand-950">{toast}</div>}
    </header>
  );
}
