"use client";
import { useEffect, useState } from "react";
import { apiFetch, API_URL, formatPrice } from "@/lib/api";
import { addToCart } from "@/lib/cart";

export default function StorePage() {
  const [products, setProducts] = useState([]);
  const [offers, setOffers] = useState([]);
  const [q, setQ] = useState("");
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [added, setAdded] = useState(null);

  useEffect(() => {
    (async () => {
      try {
        const [prods, offs] = await Promise.all([
          apiFetch("/api/products/public", { auth: false }),
          apiFetch("/api/offers", { auth: false }).catch(() => []),
        ]);
        setProducts(prods || []);
        setOffers(offs || []);
      } catch (e) { setError(e.message); }
      finally { setLoading(false); }
    })();
  }, []);

  const filtered = q.trim()
    ? products.filter((p) => p.name.includes(q.trim()) || p.barcode.includes(q.trim()))
    : products;

  return (
    <div className="space-y-6">
      <section className="card overflow-hidden bg-gradient-to-l from-brand-900 to-brand-700 p-8 text-white dark:from-brand-900 dark:to-brand-950">
        <h1 className="text-3xl font-black">أهلاً بك في <span className="text-gold">كيو ماركت</span></h1>
        <p className="mt-2 text-brand-100">تسوق طازج يوصل لباب بيتك، أو استلم طلبك من المحل.</p>
        <input className="input mt-4 max-w-md" placeholder="ابحث عن منتج بالاسم أو الباركود…" value={q} onChange={(e) => setQ(e.target.value)} />
      </section>

      {offers.length > 0 && (
        <section>
          <h2 className="mb-3 text-xl font-black text-gold-dark dark:text-gold">العروض الحالية</h2>
          <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-3">
            {offers.map((o) => (
              <div key={o.id} className="card flex items-center justify-between p-4 border-r-4 !border-r-gold">
                <div>
                  <div className="font-black">{o.productName}</div>
                  <div className="text-sm"><span className="line-through text-brand-400">{formatPrice(o.oldPrice)}</span>{" "}
                    <span className="font-black text-gold-dark dark:text-gold">{formatPrice(o.newPrice)}</span></div>
                </div>
                <span className="badge bg-gold text-brand-950">عرض</span>
              </div>
            ))}
          </div>
        </section>
      )}

      <section>
        <h2 className="mb-3 text-xl font-black">المنتجات</h2>
        {loading && <p>جاري التحميل…</p>}
        {error && <p className="text-red-600">{error}</p>}
        {!loading && !error && filtered.length === 0 && <p>لا توجد منتجات مطابقة.</p>}
        <div className="grid grid-cols-2 gap-3 sm:grid-cols-3 lg:grid-cols-4">
          {filtered.map((p) => (
            <div key={p.id} className="card flex flex-col p-4">
              {p.imageUrl ? (
                <img src={`${API_URL}${p.imageUrl}`} alt={p.name} className="mb-2 h-28 w-full rounded-xl object-cover" />
              ) : (
                <div className="mb-2 flex h-28 items-center justify-center rounded-xl bg-brand-100 text-3xl dark:bg-brand-800">🛒</div>
              )}
              <div className="font-bold">{p.name}</div>
              {p.categoryName && <div className="text-xs text-brand-500">{p.categoryName}</div>}
              <div className="mt-1">
                {p.offerPrice != null ? (
                  <><span className="ml-2 text-sm line-through text-brand-400">{formatPrice(p.salePrice)}</span>
                  <span className="font-black text-gold-dark dark:text-gold">{formatPrice(p.offerPrice)}</span></>
                ) : (
                  <span className="font-black">{formatPrice(p.salePrice)}</span>
                )}
              </div>
              {p.averageRating != null && <div className="text-xs text-gold-dark">★ {Number(p.averageRating).toFixed(1)}</div>}
              <button
                className="btn-primary mt-3"
                disabled={!p.inStock}
                onClick={() => { addToCart(p); setAdded(p.id); setTimeout(() => setAdded(null), 1200); }}
              >
                {p.inStock ? (added === p.id ? "أُضيف ✓" : "أضف للسلة") : "نفدت الكمية"}
              </button>
            </div>
          ))}
        </div>
      </section>
    </div>
  );
}
