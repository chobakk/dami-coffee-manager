// Small browser helpers called from C# (printing, file download, clipboard, theme).
window.cafe = {
  // resolves after the dialog closes, so the next queued document waits its turn
  print: () => new Promise(r => setTimeout(() => { window.print(); r(); }, 150)),
  download: (name, content, mime) => {
    const a = document.createElement('a');
    a.href = URL.createObjectURL(new Blob([content], { type: mime || 'text/plain' }));
    a.download = name; a.click();
    setTimeout(() => URL.revokeObjectURL(a.href), 1000);
  },
  copy: (text) => navigator.clipboard?.writeText(text),
  theme: (dark) => document.documentElement.classList.toggle('dark', !!dark),
  confirm: (msg) => window.confirm(msg),
  prompt: (msg) => window.prompt(msg),
  scrollTo: (id) => document.getElementById(id)?.scrollIntoView({ behavior: 'smooth', block: 'start' }),
  origin: () => location.origin,
  // map pin picker (Leaflet + OpenStreetMap tiles; needs internet for the map pictures)
  maps: {},
  map: (id, lat, lng, ref) => {
    const el = document.getElementById(id);
    if (!el || !window.L) return false;
    if (cafe.maps[id]) { cafe.maps[id].remove(); delete cafe.maps[id]; }
    const has = lat != null && lng != null;
    const m = L.map(el, { attributionControl: true }).setView(has ? [lat, lng] : [32.4, 53.7], has ? 16 : 5);
    L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', { maxZoom: 19, attribution: '© OpenStreetMap' }).addTo(m);
    const mk = L.marker(has ? [lat, lng] : m.getCenter(), { draggable: true, opacity: has ? 1 : 0 }).addTo(m);
    const pick = (ll) => { mk.setLatLng(ll); mk.setOpacity(1); ref.invokeMethodAsync('SetPos', ll.lat, ll.lng); };
    m.on('click', e => pick(e.latlng));
    mk.on('dragend', () => pick(mk.getLatLng()));
    m._dami = { mk };
    cafe.maps[id] = m;
    setTimeout(() => m.invalidateSize(), 200);
    return true;
  },
  mapMove: (id, lat, lng) => { const m = cafe.maps[id]; if (!m) return; m.setView([lat, lng], 16); m._dami.mk.setLatLng([lat, lng]).setOpacity(1); },
  mapDispose: (id) => { const m = cafe.maps[id]; if (m) { m.remove(); delete cafe.maps[id]; } },
  myLocation: () => new Promise(res => {
    if (!navigator.geolocation) return res(null);
    navigator.geolocation.getCurrentPosition(p => res([p.coords.latitude, p.coords.longitude]), () => res(null), { enableHighAccuracy: true, timeout: 10000 });
  }),
  // print one element on its own (e.g. the QR table stand)
  printEl: (id) => {
    const el = document.getElementById(id); if (!el) return;
    const w = window.open('', '_blank', 'width=480,height=640');
    w.document.write(`<html dir="rtl"><head><link rel="stylesheet" href="${location.origin}/app.css"></head><body style="display:grid;place-items:center;min-height:100vh;margin:0">${el.outerHTML}</body></html>`);
    w.document.close(); w.onload = () => { w.focus(); w.print(); };
  },
};
