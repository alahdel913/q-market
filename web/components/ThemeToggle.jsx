"use client";
import { useEffect, useState } from "react";

export default function ThemeToggle() {
  const [dark, setDark] = useState(false);
  useEffect(() => {
    const saved = localStorage.getItem("qm_theme");
    const isDark = saved ? saved === "dark" : window.matchMedia("(prefers-color-scheme: dark)").matches;
    setDark(isDark);
    document.documentElement.classList.toggle("dark", isDark);
  }, []);
  function toggle() {
    const next = !dark;
    setDark(next);
    document.documentElement.classList.toggle("dark", next);
    localStorage.setItem("qm_theme", next ? "dark" : "light");
  }
  return (
    <button onClick={toggle} className="btn-ghost !px-3" title={dark ? "الوضع الفاتح" : "الوضع الداكن"} aria-label="تبديل المظهر">
      {dark ? "☀️" : "🌙"}
    </button>
  );
}
