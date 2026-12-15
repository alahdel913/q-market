'use client';
import { useEffect, useRef, useState } from 'react';
import 'leaflet/dist/leaflet.css';

const center = [13.5795, 44.0209]; // Initial viewport only, never used as the delivery pin.
const point = ({ lat, lng }) => ({ lat: +lat.toFixed(6), lng: +lng.toFixed(6) });

export default function MapPicker({ value, onChange, disabled }) {
  const host = useRef(null);
  const view = useRef(null);
  const latest = useRef({ onChange, disabled });
  latest.current = { onChange, disabled };
  const [ready, setReady] = useState(false);
  const [mapError, setMapError] = useState(false);
  const [locating, setLocating] = useState(false);
  const [locationError, setLocationError] = useState('');
  const locationRequest = useRef(0);

  useEffect(() => {
    let cancelled = false;
    import('leaflet').then(({ default: L }) => {
      if (cancelled || !host.current) return;
      const map = L.map(host.current, { scrollWheelZoom: false }).setView(center, 14);
      const tiles = L.tileLayer('https://tile.openstreetmap.org/{z}/{x}/{y}.png', {
        maxZoom: 19, attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a>',
      }).addTo(map);
      tiles.on('tileerror', () => setMapError(true));
      tiles.on('load', () => setMapError(!host.current?.querySelector('.leaflet-tile-loaded')));
      const icon = L.divIcon({ className: '', html: '<span style="display:block;width:23px;height:23px;border-radius:50% 50% 50% 0;transform:rotate(-45deg);background:#b21c29;border:2px solid white;box-shadow:0 1px 4px #333"></span>', iconSize: [23, 23], iconAnchor: [11, 22] });
      view.current = { map, marker: null, L, icon };
      map.on('click', (e) => {
        if (!latest.current.disabled) {
          ++locationRequest.current;
          setLocating(false);
          setLocationError('');
          latest.current.onChange(point(map.wrapLatLng(e.latlng)));
        }
      });
      setReady(true);
    }).catch(() => { if (!cancelled) setMapError(true); });
    return () => {
      cancelled = true;
      ++locationRequest.current;
      view.current?.map.remove();
      view.current = null;
    };
  }, []);

  useEffect(() => {
    if (!ready || !view.current) return;
    const v = view.current;
    if (!value) {
      v.marker?.remove();
      v.marker = null;
      return;
    }
    if (!v.marker) {
      v.marker = v.L.marker(value, { icon: v.icon, draggable: true, alt: 'دبوس موقع التوصيل' }).addTo(v.map);
      v.marker.on('dragend', () => {
        if (!latest.current.disabled) latest.current.onChange(point(v.map.wrapLatLng(v.marker.getLatLng())));
      });
    } else v.marker.setLatLng(value);
    if (disabled) v.marker.dragging.disable();
    else v.marker.dragging.enable();
    if (value.source !== 'map') v.map.setView(value, 17);
  }, [ready, value, disabled]);

  function locateMe() {
    setLocationError('');
    if (!navigator.geolocation) {
      setLocationError('المتصفح لا يدعم تحديد موقعك. استخدم الخريطة أو رابط خرائط جوجل.');
      return;
    }
    const id = ++locationRequest.current;
    setLocating(true);
    navigator.geolocation.getCurrentPosition(
      (pos) => {
        if (id !== locationRequest.current) return;
        setLocating(false);
        if (!latest.current.disabled) latest.current.onChange({ ...point({ lat: pos.coords.latitude, lng: pos.coords.longitude }), source: 'gps' });
      },
      () => {
        if (id !== locationRequest.current) return;
        setLocating(false);
        setLocationError('لم نستطع تحديد موقعك. اسمح بالوصول إلى الموقع أو استخدم الخريطة.');
      },
      { enableHighAccuracy: true, timeout: 10000 }
    );
  }

  return (
    <div>
      <div className="flex flex-wrap items-center justify-between gap-2">
        <p className="label mb-0">موقع المنزل (مطلوب للتوصيل)</p>
        <button type="button" onClick={locateMe} disabled={disabled || locating} className="btn-ghost px-3 py-1 text-xs">
          {locating ? 'جارٍ تحديد موقعك…' : 'موقعي الحالي'}
        </button>
      </div>
      <p className="my-2 text-xs text-brand-600 dark:text-brand-300">اضغط مكان المنزل على الخريطة أدناه، أو استخدم رابط خرائط جوجل أعلاه. يمكنك سحب الدبوس للتعديل.</p>
      <div ref={host} aria-label="خريطة تحديد موقع المنزل" style={{ height: 205, borderRadius: 12, zIndex: 0 }} className="border border-brand-200 dark:border-brand-700" />
      {locationError && <p role="status" className="mt-1 text-xs text-red-600">{locationError}</p>}
      {mapError && <p role="status" className="mt-1 text-xs text-brand-600 dark:text-brand-300">تعذر تحميل جزء من الخريطة. يمكنك استخدام رابط خرائط جوجل أو زر موقعي الحالي.</p>}
      {value && <p role="status" className="mt-2 text-sm font-bold text-brand-700 dark:text-brand-200">{value.source === 'link' ? 'تم تحديد الموقع من الرابط.' : 'تم تحديد موقع المنزل.'}</p>}
    </div>
  );
}
