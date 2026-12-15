import { classifyMapsLink } from '@/lib/maps-link.mjs';

export const runtime = 'nodejs';
export const maxDuration = 10;

const headers = { 'Cache-Control': 'no-store' };
const failure = (status) => Response.json({ ok: false }, { status, headers });

export async function POST(request) {
  const type = request.headers.get('content-type')?.split(';')[0];
  if (type !== 'application/json') return failure(415);
  const length = Number(request.headers.get('content-length'));
  if (length > 4600) return failure(413);
  let link;
  try { ({ link } = await request.json()); } catch { return failure(400); }
  let parsed = classifyMapsLink(link);
  if (parsed?.kind !== 'short') return failure(400);
  // Follow only allowlisted Maps shorteners. A full Google Maps URL is parsed,
  // not fetched. Never send customer credentials, query strings or a referrer.
  const signal = AbortSignal.timeout(4500);
  const visited = new Set();
  try {
    for (let hops = 0; hops < 3 && parsed?.kind === 'short'; hops++) {
      if (visited.has(parsed.url)) break;
      visited.add(parsed.url);
      const res = await fetch(parsed.url, { redirect: 'manual', cache: 'no-store', signal });
      const location = res.headers.get('location');
      if (res.body) await res.body.cancel();
      if (res.status < 300 || res.status >= 400 || !location) break;
      parsed = classifyMapsLink(new URL(location, parsed.url).href);
      if (parsed?.kind === 'pin') return Response.json({ ok: true, ...parsed.pin }, { headers });
    }
    return failure(422);
  } catch {
    return failure(502);
  }
}
