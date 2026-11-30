export default function Logo({ size = 40 }) {
  return (
    <span className="inline-flex items-center gap-2">
      <svg width={size} height={size} viewBox="0 0 100 100" aria-label="شعار كيو ماركت">
        <circle cx="50" cy="50" r="48" fill="#0B3D2E" />
        <text x="50" y="68" fontSize="52" fontWeight="bold" fill="#C9A227" textAnchor="middle" fontFamily="Cairo, sans-serif">Q</text>
      </svg>
      <span className="text-xl font-black text-brand-900 dark:text-white">كيو <span className="text-gold">ماركت</span></span>
    </span>
  );
}
