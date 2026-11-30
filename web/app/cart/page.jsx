"use client";
import Link from "next/link";
import { useEffect, useState } from "react";
import { getCart, setQty, clearCart, cartTotal } from "@/lib/cart";
import { formatPrice } from "@/lib/api";

export default function CartPage() {
  const [items, setItems] = useState([]);
  useEffect(() => {
    const sync = () => setItems(getCart());
    sync();
    window.addEventListener("qm_cart", sync);
    return () => window.removeEventListener("qm_cart", sync);
  }, []);

  if (items.length === 0)
    return (
      <div className="card mx-auto max-w-lg p-8 text-center">
        <p className="text-lg font-bold">سلتك فارغة</p>
        <Link href="/" className="btn-primary mt-4">تصفح المتجر</Link>
      </div>
    );

  return (
    <div className="mx-auto max-w-2xl space-y-4">
      <h1 className="text-2xl font-black">سلة المشتريات</h1>
      {items.map((i) => (
        <div key={i.id} className="card flex items-center justify-between gap-3 p-4">
          <div>
            <div className="font-bold">{i.name}</div>
            <div className="text-sm text-brand-500">{formatPrice(i.price)}</div>
          </div>
          <div className="flex items-center gap-2">
            <button className="btn-ghost !px-3" onClick={() => setQty(i.id, i.qty - 1)}>−</button>
            <span className="w-8 text-center font-bold">{i.qty}</span>
            <button className="btn-ghost !px-3" onClick={() => setQty(i.id, i.qty + 1)}>+</button>
          </div>
          <div className="font-black">{formatPrice(i.price * i.qty)}</div>
        </div>
      ))}
      <div className="card flex items-center justify-between p-4 text-lg">
        <span className="font-bold">الإجمالي (بدون التوصيل)</span>
        <span className="font-black text-gold-dark dark:text-gold">{formatPrice(cartTotal(items))}</span>
      </div>
      <div className="flex gap-2">
        <Link href="/checkout" className="btn-gold flex-1">إتمام الطلب</Link>
        <button className="btn-ghost" onClick={() => clearCart()}>تفريغ السلة</button>
      </div>
    </div>
  );
}
