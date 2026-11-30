// سلة الشراء — تخزين محلي
const KEY = "qm_cart";

export function getCart() {
  if (typeof window === "undefined") return [];
  try { return JSON.parse(localStorage.getItem(KEY) || "[]"); } catch { return []; }
}
export function saveCart(items) {
  localStorage.setItem(KEY, JSON.stringify(items));
  window.dispatchEvent(new Event("qm_cart"));
}
export function addToCart(product, qty = 1) {
  const items = getCart();
  const found = items.find((i) => i.id === product.id);
  if (found) found.qty += qty;
  else items.push({ id: product.id, name: product.name, price: product.offerPrice ?? product.salePrice, imageUrl: product.imageUrl, qty });
  saveCart(items);
}
export function setQty(id, qty) {
  let items = getCart();
  if (qty <= 0) items = items.filter((i) => i.id !== id);
  else items = items.map((i) => (i.id === id ? { ...i, qty } : i));
  saveCart(items);
}
export function clearCart() { saveCart([]); }
export function cartTotal(items) {
  return items.reduce((s, i) => s + i.price * i.qty, 0);
}
export function cartCount(items) {
  return items.reduce((s, i) => s + i.qty, 0);
}
