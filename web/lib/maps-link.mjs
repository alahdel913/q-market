const coord = '[+-]?\\d{1,3}(?:\\.\\d{1,16})?';
const pair = new RegExp(`^(?:loc:)?\\s*(${coord})\\s*,\\s*(${coord})\\s*$`, 'i');
const pinned = new RegExp(`!3d(${coord})!4d(${coord})(?=!|/|$)`, 'g');
const googleMaps = (u) => ((['www.google.com', 'google.com'].includes(u.hostname) && /^\/maps(?:\/|$)/.test(u.pathname)) || (u.hostname === 'maps.google.com' && /^\/(?:maps(?:\/|$)|$)/.test(u.pathname)));
const shortPath = /^\/[A-Za-z0-9]{5,40}\/?$/;
const legacyPath = /^\/maps\/[A-Za-z0-9]{5,40}\/?$/;

function coordinate(lat, lng) {
  const x = Number(lat), y = Number(lng);
  return Number.isFinite(x) && Math.abs(x) <= 90 && Number.isFinite(y) && Math.abs(y) <= 180
    ? { lat: +x.toFixed(6), lng: +y.toFixed(6) } : null;
}

export function classifyMapsLink(raw) {
  if (typeof raw !== 'string' || raw.length > 4096) return null;
  const text = raw.trim();
  const normalized = /^(?:maps\.app\.goo\.gl|goo\.gl)\//i.test(text) ? `https://${text}` : text;
  let u;
  try { u = new URL(normalized); } catch { return null; }
  if (u.protocol !== 'https:' || u.username || u.password || u.port) return null;
  if ((u.hostname === 'maps.app.goo.gl' && shortPath.test(u.pathname)) || (u.hostname === 'goo.gl' && legacyPath.test(u.pathname))) {
    return { kind: 'short', url: `${u.origin}${u.pathname}` };
  }
  if (!googleMaps(u)) return null;
  try {
    const path = decodeURIComponent(u.pathname);
    // A directions route or a map viewport does not identify a selected home pin.
    if (/^\/maps\/dir(?:\/|$)/.test(path)) return null;
    for (const key of ['query', 'q']) {
      const m = (u.searchParams.get(key) ?? '').match(pair);
      if (m) {
        const pin = coordinate(m[1], m[2]);
        if (pin) return { kind: 'pin', pin };
      }
    }
    const place = path.match(/^\/maps\/(?:place|search)\/([^/]+)/);
    const explicit = place?.[1].replace(/\+/g, ' ').match(pair);
    if (explicit) {
      const pin = coordinate(explicit[1], explicit[2]);
      if (pin) return { kind: 'pin', pin };
    }
    const data = path.match(/\/data=([^/]+)/)?.[1] ?? u.searchParams.get('data') ?? '';
    const matches = [...data.matchAll(pinned)];
    if (matches.length === 1) {
      const pin = coordinate(matches[0][1], matches[0][2]);
      if (pin) return { kind: 'pin', pin };
    }
  } catch { /* malformed encoding */ }
  return null;
}

export function looksLikeLocationLink(value) {
  return /^(?:https?:\/\/|(?:maps\.app\.goo\.gl|goo\.gl|(?:www\.|maps\.)?google\.com)\/)/i.test(value.trim());
}
