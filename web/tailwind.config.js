/** @type {import('tailwindcss').Config} */
module.exports = {
  darkMode: "class",
  content: ["./app/**/*.{js,jsx}", "./components/**/*.{js,jsx}", "./lib/**/*.{js,jsx}"],
  theme: {
    extend: {
      colors: {
        brand: {
          50: "#f2f8f5", 100: "#dcebe3", 200: "#b9d7c9", 300: "#8dbca7",
          400: "#5a9c81", 500: "#378065", 600: "#266650", 700: "#1f5242",
          800: "#14402f", 900: "#0B3D2E", 950: "#062017",
        },
        gold: { DEFAULT: "#C9A227", light: "#E3C65C", dark: "#A3861D" },
      },
      fontFamily: { sans: ["Cairo", "system-ui", "sans-serif"] },
    },
  },
  plugins: [],
};
