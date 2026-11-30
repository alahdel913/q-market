// عميل الـ API المركزي — الموقع لا يتصل بقاعدة البيانات إطلاقاً
// في الإنتاج على Vercel: نفس الأصل ("") — تمر الطلبات عبر rewrite في vercel.json إلى الـ API (https دائمًا).
// في التطوير المحلي: عيّن NEXT_PUBLIC_API_URL=http://localhost:5111 في .env.local
export const API_URL = process.env.NEXT_PUBLIC_API_URL || "";

export function getToken() {
  if (typeof window === "undefined") return null;
  return localStorage.getItem("qm_token");
}
export function getSession() {
  if (typeof window === "undefined") return null;
  try { return JSON.parse(localStorage.getItem("qm_session") || "null"); } catch { return null; }
}
export function saveSession(token, fullName, role, customerId) {
  localStorage.setItem("qm_token", token);
  localStorage.setItem("qm_session", JSON.stringify({ fullName, role, customerId }));
}
export function clearSession() {
  localStorage.removeItem("qm_token");
  localStorage.removeItem("qm_session");
}

export async function apiFetch(path, { method = "GET", body, auth = true } = {}) {
  const headers = { "Content-Type": "application/json" };
  const token = getToken();
  if (auth && token) headers.Authorization = `Bearer ${token}`;
  const res = await fetch(`${API_URL}${path}`, {
    method, headers, body: body ? JSON.stringify(body) : undefined, cache: "no-store",
  });
  if (res.status === 401 && auth) {
    clearSession();
    if (typeof window !== "undefined" && !path.startsWith("/api/auth")) window.location.href = "/login";
    throw new Error("انتهت الجلسة، سجل الدخول من جديد");
  }
  const text = await res.text();
  const data = text ? JSON.parse(text) : null;
  if (!res.ok) throw new Error(data?.message || `خطأ ${res.status}`);
  return data;
}

// مسمى العملة يُقرأ من إعدادات المتجر (API) مع افتراضي الريال اليمني
let currencyLabel = "ريال";
export function getCurrencyLabel() {
  if (typeof window !== "undefined") {
    const cached = localStorage.getItem("qm_currency");
    if (cached) currencyLabel = cached;
  }
  return currencyLabel;
}
export async function refreshSettings() {
  try {
    const s = await apiFetch("/api/settings", { auth: false });
    if (s?.currencyLabel) {
      currencyLabel = s.currencyLabel;
      localStorage.setItem("qm_currency", s.currencyLabel);
    }
  } catch { /* الافتراضي: ريال */ }
}
export function formatPrice(n) {
  return `${Number(n ?? 0).toLocaleString("ar-YE", { maximumFractionDigits: 2 })} ${getCurrencyLabel()}`;
}
export function formatDate(d) {
  try { return new Date(d).toLocaleString("ar-SA", { dateStyle: "medium", timeStyle: "short" }); }
  catch { return d; }
}
export function newGuid() {
  return crypto.randomUUID();
}

export const ORDER_STATUSES = {
  New: "جديد", Preparing: "قيد التجهيز", Ready: "جاهز",
  OutForDelivery: "في الطريق", Delivered: "تم التوصيل", Cancelled: "ملغي",
};
export const PAYMENT_METHODS = { CashOnDelivery: "الدفع عند الاستلام" };
