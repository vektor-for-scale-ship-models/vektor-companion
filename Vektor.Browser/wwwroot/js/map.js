// Online-only OSM slippy map for the Avalonia browser host. No bulk tile downloads,
// native SQLite cache, MBTiles access, or background fetches.
// OpenStreetMap tile usage policy: https://operations.osmfoundation.org/policies/tiles/
const KEY = 'vektor.browser.map.position.v1';
const MAX_LAT = 85.05112878;
let overlay = null;
let state = { lat: 50.08, lon: 14.42, zoom: 11 };
let vessel = null, target = null, targetRadius = NaN;
let vesselHeading = NaN, targetHeading = NaN, crossTrack = null, crossTrackMetres = NaN;
let viewport, tiles, coordinates, navigation, centerVessel, crossTrackToggle, crossTrackReadout;
let dragging = null, frame = 0;
const clamp = (n, lo, hi) => Math.min(hi, Math.max(lo, n));
const wrapLon = lon => ((lon + 180) % 360 + 360) % 360 - 180;
const world = (lat, lon, z) => {
  const size = 256 * 2 ** z;
  const r = clamp(lat, -MAX_LAT, MAX_LAT) * Math.PI / 180;
  return { x: (lon + 180) / 360 * size, y: (1 - Math.asinh(Math.tan(r)) / Math.PI) / 2 * size };
};
const geo = (x, y, z) => {
  const size = 256 * 2 ** z;
  return { lon: wrapLon(x / size * 360 - 180),
    lat: Math.atan(Math.sinh(Math.PI * (1 - 2 * clamp(y, 0, size) / size))) * 180 / Math.PI };
};
function store() {
  try { localStorage.setItem(KEY, JSON.stringify(state)); } catch { /* private mode */ }
}
function load() {
  try {
    const p = JSON.parse(localStorage.getItem(KEY) || 'null');
    if (p && Number.isFinite(p.lat) && Number.isFinite(p.lon) && Number.isFinite(p.zoom))
      state = { lat: clamp(p.lat, -MAX_LAT, MAX_LAT), lon: wrapLon(p.lon), zoom: clamp(Math.round(p.zoom), 1, 18) };
  } catch { /* invalid old map state */ }
}
function draw() {
  frame = 0;
  if (!overlay || !viewport) return;
  const w = viewport.clientWidth, h = viewport.clientHeight;
  if (!w || !h) return;
  const center = world(state.lat, state.lon, state.zoom);
  const cols = 2 ** state.zoom;
  const left = center.x - w / 2, top = center.y - h / 2;
  const x0 = Math.floor(left / 256), x1 = Math.floor((left + w) / 256);
  const y0 = Math.max(0, Math.floor(top / 256)), y1 = Math.min(cols - 1, Math.floor((top + h) / 256));
  const used = new Set();
  for (let ty = y0; ty <= y1; ty++) for (let tx = x0; tx <= x1; tx++) {
    const wrapped = ((tx % cols) + cols) % cols;
    const key = `${state.zoom}/${wrapped}/${ty}/${tx}`;
    used.add(key);
    let img = tiles.querySelector(`img[data-key="${key}"]`);
    if (!img) {
      img = document.createElement('img');
      img.dataset.key = key;
      img.alt = '';
      img.draggable = false;
      img.decoding = 'async';
      img.loading = 'eager';
      img.src = `https://tile.openstreetmap.org/${state.zoom}/${wrapped}/${ty}.png`;
      tiles.append(img);
    }
    img.style.left = `${tx * 256 - left}px`;
    img.style.top = `${ty * 256 - top}px`;
  }
  tiles.querySelectorAll('img').forEach(img => { if (!used.has(img.dataset.key)) img.remove(); });
  drawNavigation(left, top);
  coordinates.textContent = `${state.lat.toFixed(5)}°, ${state.lon.toFixed(5)}° · z${state.zoom}`;
}
function drawNavigation(left, top) {
  const worldWidth = 256 * 2 ** state.zoom;
  const centerX = left + viewport.clientWidth / 2;
  const screen = (point, nearX = centerX) => {
    const p = world(point.lat, point.lon, state.zoom);
    return { x: p.x + Math.round((nearX - p.x) / worldWidth) * worldWidth - left, y: p.y - top };
  };
  const actual = vessel ? screen(vessel) : null;
  const captured = target ? screen(target, actual ? left + actual.x : centerX) : null;
  navigation.replaceChildren();
  if (actual && captured)
    navigation.append(svg('line', { x1: actual.x, y1: actual.y, x2: captured.x, y2: captured.y, stroke: '#f5af35', 'stroke-width': 2 }));
  if (captured && targetRadius > 0) {
    const metresPerPixel = 2 * Math.PI * 6378137 * Math.cos(target.lat * Math.PI / 180) / worldWidth;
    navigation.append(svg('circle', { cx: captured.x, cy: captured.y, r: targetRadius / metresPerPixel,
      fill: 'none', stroke: '#f5af35', 'stroke-width': 2 }));
  }
  if (crossTrackToggle.checked && actual && captured && crossTrack) {
    const foot = screen(crossTrack, left + actual.x);
    navigation.append(svg('line', { x1: captured.x, y1: captured.y, x2: foot.x, y2: foot.y,
      stroke: '#f5af35', 'stroke-width': 1, 'stroke-dasharray': '4 4' }));
    navigation.append(svg('line', { x1: actual.x, y1: actual.y, x2: foot.x, y2: foot.y,
      stroke: '#c487ef', 'stroke-width': 2.5, 'stroke-dasharray': '5 4' }));
  }
  crossTrackReadout.hidden = !crossTrackToggle.checked;
  crossTrackReadout.textContent = Number.isFinite(crossTrackMetres) ? `XTD ${crossTrackMetres.toFixed(2)} m` : 'XTD —';
  if (captured)
    navigation.append(svg('circle', { cx: captured.x, cy: captured.y, r: 10, fill: 'none', stroke: '#f5af35', 'stroke-width': 2 }));
  if (actual)
    navigation.append(svg('circle', { cx: actual.x, cy: actual.y, r: 6, fill: '#35aef2', stroke: '#16202b', 'stroke-width': 2 }));
  drawHeading(captured, targetHeading, '#f5af35', 50, 11);
  drawHeading(actual, vesselHeading, '#35aef2', 38, 7);
}
function drawHeading(point, heading, color, length, markerRadius) {
  if (!point || !Number.isFinite(heading)) return;
  const radians = heading * Math.PI / 180;
  const east = Math.sin(radians), south = -Math.cos(radians);
  const tip = { x: point.x + east * length, y: point.y + south * length };
  const shoulder = { x: tip.x - east * 9, y: tip.y - south * 9 };
  const start = `${point.x + east * markerRadius} ${point.y + south * markerRadius}`;
  const path = `M ${start} L ${tip.x} ${tip.y} M ${shoulder.x - south * 5} ${shoulder.y + east * 5} L ${tip.x} ${tip.y} L ${shoulder.x + south * 5} ${shoulder.y - east * 5}`;
  navigation.append(svg('path', { d: path, stroke: color, fill: 'none', 'stroke-width': 2.5 }));
}
function svg(name, attributes) {
  const el = document.createElementNS('http://www.w3.org/2000/svg', name);
  for (const [key, value] of Object.entries(attributes)) el.setAttribute(key, value);
  return el;
}
function coordinate(latitude, longitude) {
  return Number.isFinite(latitude) && Number.isFinite(longitude) &&
    Math.abs(latitude) <= 90 && Math.abs(longitude) <= 180
    ? { lat: clamp(latitude, -MAX_LAT, MAX_LAT), lon: wrapLon(longitude) } : null;
}
export function updateNavigation(vesselLat, vesselLon, targetLat, targetLon, radiusMeters,
  actualHeading, desiredHeading, footLat, footLon, distance) {
  vessel = coordinate(vesselLat, vesselLon);
  target = coordinate(targetLat, targetLon);
  targetRadius = radiusMeters;
  vesselHeading = actualHeading;
  targetHeading = desiredHeading;
  crossTrack = coordinate(footLat, footLon);
  crossTrackMetres = distance;
  if (overlay) {
    centerVessel.disabled = !vessel;
    redraw();
  }
}
function redraw() { if (!frame) frame = requestAnimationFrame(draw); }
function move(dx, dy) {
  const p = world(state.lat, state.lon, state.zoom);
  const next = geo(p.x - dx, p.y - dy, state.zoom);
  state.lat = next.lat; state.lon = next.lon;
  redraw();
}
function zoomBy(delta) {
  const z = clamp(state.zoom + delta, 1, 18);
  if (z !== state.zoom) { state.zoom = z; store(); redraw(); }
}
function button(label, action, title) {
  const el = document.createElement('button');
  el.type = 'button'; el.textContent = label; el.title = title || label;
  el.addEventListener('click', action);
  return el;
}
function hide() {
  if (!overlay) return;
  window.removeEventListener('resize', redraw);
  store();
  overlay.remove(); overlay = null;
  viewport = tiles = coordinates = navigation = centerVessel = null; dragging = null;
  crossTrackToggle = crossTrackReadout = null;
  if (frame) cancelAnimationFrame(frame);
  frame = 0;
}
export function show(language, dark = true) {
  const german = language === 'de';
  hide(); load();
  overlay = document.createElement('section');
  overlay.className = dark ? 'vektor-map-overlay dark-map' : 'vektor-map-overlay';
  overlay.setAttribute('role', 'dialog');
  overlay.setAttribute('aria-label', 'Vektor online map');
  const bar = document.createElement('header');
  bar.className = 'vektor-map-bar';
  const title = document.createElement('strong'); title.textContent = german ? 'VEKTOR · Online-DP-Karte' : 'VEKTOR · Online DP Map';
  const actions = document.createElement('div'); actions.className = 'vektor-map-actions';
  centerVessel = button(german ? 'Schiff zentrieren' : 'Center on vessel', () => {
    if (!vessel) return;
    state.lat = vessel.lat; state.lon = vessel.lon; store(); redraw();
  });
  centerVessel.disabled = !vessel;
  actions.append(centerVessel);
  const crossTrackLabel = document.createElement('label');
  crossTrackLabel.title = german ? 'Senkrechter Abstand zur Linie durch das Ziel in Sollrichtung' : 'Perpendicular distance to the line through the target along its heading';
  crossTrackToggle = document.createElement('input');
  crossTrackToggle.type = 'checkbox';
  crossTrackToggle.addEventListener('change', redraw);
  crossTrackLabel.append(crossTrackToggle, german ? ' XTD anzeigen' : ' Show XTD');
  actions.append(crossTrackLabel);
  actions.append(button('−', () => zoomBy(-1), german ? 'Verkleinern' : 'Zoom out'),
    button('+', () => zoomBy(1), german ? 'Vergrößern' : 'Zoom in'),
    button(german ? 'Schließen ✕' : 'Close ✕', hide, german ? 'Zurück zu Vektor' : 'Return to Vektor'));
  bar.append(title, actions);
  viewport = document.createElement('div'); viewport.className = 'vektor-map-viewport';
  tiles = document.createElement('div'); tiles.className = 'vektor-map-tiles';
  const cross = document.createElement('div'); cross.className = 'vektor-map-crosshair'; cross.textContent = '+';
  navigation = svg('svg', { width: '100%', height: '100%', 'aria-hidden': 'true' });
  navigation.style.cssText = 'position:absolute;inset:0;pointer-events:none';
  viewport.append(tiles, navigation, cross);
  const foot = document.createElement('footer'); foot.className = 'vektor-map-footer';
  coordinates = document.createElement('span');
  crossTrackReadout = document.createElement('span');
  const note = document.createElement('span');
  const attribution = document.createElement('a');
  attribution.href = 'https://www.openstreetmap.org/copyright';
  attribution.target = '_blank'; attribution.rel = 'noopener noreferrer';
  attribution.textContent = german ? '© OpenStreetMap-Mitwirkende' : '© OpenStreetMap contributors';
  note.append(german ? 'Blau: Schiff ? Gold: Ziel ? Online-Kacheln · ' : 'Online tiles · ', attribution, german ? ' · Kein Offline-Download' : ' · No offline downloads');
  foot.append(coordinates, crossTrackReadout, note);
  overlay.append(bar, viewport, foot);
  document.body.append(overlay);
  viewport.addEventListener('pointerdown', e => {
    if (e.button !== 0) return;
    dragging = { id: e.pointerId, x: e.clientX, y: e.clientY };
    viewport.setPointerCapture?.(e.pointerId);
  });
  viewport.addEventListener('pointermove', e => {
    if (!dragging || dragging.id !== e.pointerId) return;
    move(e.clientX - dragging.x, e.clientY - dragging.y);
    dragging.x = e.clientX; dragging.y = e.clientY;
  });
  function endDrag() { if (dragging) { dragging = null; store(); } }
  viewport.addEventListener('pointerup', endDrag);
  viewport.addEventListener('pointercancel', endDrag);
  viewport.addEventListener('wheel', e => {
    e.preventDefault(); zoomBy(e.deltaY < 0 ? 1 : -1);
  }, { passive: false });
  overlay.addEventListener('keydown', e => { if (e.key === 'Escape') { e.stopPropagation(); hide(); } });
  overlay.tabIndex = -1; overlay.focus();
  window.addEventListener('resize', redraw, { passive: true });
  draw();
}
