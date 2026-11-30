import "./globals.css";
import Navbar from "@/components/Navbar";

export const metadata = {
  title: "كيو ماركت | Q Market",
  description: "سوبر ماركت كيو ماركت — تسوق طازج يوصل لباب بيتك",
};

export default function RootLayout({ children }) {
  return (
    <html lang="ar" dir="rtl" suppressHydrationWarning>
      <head>
        <link rel="preconnect" href="https://fonts.googleapis.com" />
        <link rel="preconnect" href="https://fonts.gstatic.com" crossOrigin="anonymous" />
        <link href="https://fonts.googleapis.com/css2?family=Cairo:wght@400;700;900&display=swap" rel="stylesheet" />
      </head>
      <body className="min-h-screen font-sans">
        <Navbar />
        <main className="mx-auto max-w-6xl px-4 py-6">{children}</main>
        <footer className="mt-10 border-t border-brand-100 py-6 text-center text-sm text-brand-600 dark:border-brand-800 dark:text-brand-300">
          كيو ماركت © {new Date().getFullYear()} — تسوق طازج كل يوم
        </footer>
      </body>
    </html>
  );
}
