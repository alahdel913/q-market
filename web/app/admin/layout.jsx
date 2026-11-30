"use client";
import Link from "next/link";
import { useEffect, useState } from "react";
import { useRouter, usePathname } from "next/navigation";
import { getSession } from "@/lib/api";

const LINKS = [
  ["/admin", "الرئيسية"],
  ["/admin/orders", "الطلبات"],
  ["/admin/products", "المنتجات"],
  ["/admin/offers", "العروض"],
  ["/admin/inventory", "المخزون والتنبيهات"],
];

export default function AdminLayout({ children }) {
  const router = useRouter();
  const pathname = usePathname();
  const [ok, setOk] = useState(false);
  useEffect(() => {
    const s = getSession();
    if (!s || !["Admin", "Cashier"].includes(s.role)) { router.push("/login"); return; }
    setOk(true);
  }, []);
  if (!ok) return <p className="py-10 text-center">جاري التحقق…</p>;
  return (
    <div className="space-y-4">
      <nav className="flex flex-wrap gap-2">
        {LINKS.map(([href, label]) => (
          <Link key={href} href={href} className={pathname === href ? "btn-primary !py-1.5 text-sm" : "btn-ghost !py-1.5 text-sm"}>{label}</Link>
        ))}
      </nav>
      {children}
    </div>
  );
}
