import { attachSampling } from './generator.js';
import { RunViewer } from './viewer.js';

const byId = (id) => document.getElementById(id);
const canvas = byId('scene');
const viewport = byId('viewport');
const status = byId('status');
const seedInput = byId('seed');
const chart = byId('layer-list');
const diveButton = byId('dive');
const modeButtons = [...document.querySelectorAll('[data-mode]')];
const panelButtons = [...document.querySelectorAll('[data-panel]')];
const overlayInputs = {
  biomes: byId('show-biomes'), routes: byId('show-routes'),
  entities: byId('show-entities'), section: byId('show-section'), occlusion: byId('show-occlusion'),
};
const mini = byId('minimap');
const miniCtx = mini.getContext('2d');
const miniBase = document.createElement('canvas');
miniBase.width = mini.width;
miniBase.height = mini.height;
let miniProject;
let run;
let viewer;
let worker;
let requestId = 0;
let currentMode = 'cone';
let layerIndex = 0;
let activePanel = 'run';
let currentMarker;
let readyState = '';
let lastMinimapUpdate = 0;

const style = {
  cone: { kicker: 'Run overview', controls: [['Drag', 'Orbit'], ['Wheel', 'Zoom'], ['Right drag', 'Pan']] },
  explore: { kicker: 'Swim view', controls: [['WASD', 'Swim'], ['Click water', 'Chart a path'], ['Shift', 'Dive'], ['Drag', 'Orbit']] },
  top: { kicker: 'Layer map', controls: [['Right drag', 'Pan'], ['Wheel', 'Zoom'], ['Click marker', 'Inspect']] },
};

function node(tag, className, value) {
  const element = document.createElement(tag);
  if (className) element.className = className;
  if (value !== undefined) element.textContent = value;
  return element;
}

function biomeInfo(index) {
  return run.biomes[index] ?? run.biomes[0];
}

function biomeColor(biome) {
  const color = biome.accent ?? biome.color ?? biome.tint;
  if (Array.isArray(color)) {
    const scale = Math.max(...color) <= 1 ? 255 : 1;
    return `rgb(${color.slice(0, 3).map((component) => Math.round(component * scale)).join(' ')})`;
  }
  return color ?? '#9ee7d6';
}

function layerBiomes(layer) {
  const counts = Array(run.biomes.length).fill(0);
  for (let i = 0; i < layer.biome.length; i++) {
    if (layer.open[i]) counts[layer.biome[i]]++;
  }
  return counts.map((count, index) => ({ biome: biomeInfo(index), count }))
    .filter((entry) => entry.count > 0).sort((a, b) => b.count - a.count);
}

function seedCode() {
  const alphabet = '23456789ABCDEFGHJKLMNPQRSTUVWXYZ';
  const bits = crypto.getRandomValues(new Uint8Array(8));
  const token = Array.from(bits, (byte) => alphabet[byte % alphabet.length]).join('');
  return `${token.slice(0, 4)}-${token.slice(4)}`;
}

function setStatus(message = '', failed = false) {
  status.hidden = !message;
  status.classList.toggle('error', failed);
  status.textContent = message;
  viewport.setAttribute('aria-busy', Boolean(message) && !failed ? 'true' : 'false');
}

function generate(seed) {
  seed = seed.trim();
  if (!worker || !seed) return;
  seedInput.value = seed;
  setStatus('Surveying the reef…');
  worker.postMessage({ id: ++requestId, seed });
}

function renderChart() {
  const maximumArea = run.layers[0].metrics.area;
  byId('layer-total').textContent = `${run.layers.length} LAYERS`;
  const rows = run.layers.map((layer) => {
    const [{ biome }] = layerBiomes(layer);
    const row = node('li');
    row.style.setProperty('--biome', biomeColor(biome));
    row.style.setProperty('--area', `${100 * layer.metrics.area / maximumArea}%`);
    const button = node('button');
    button.type = 'button';
    button.dataset.layer = layer.index;
    const number = node('span', 'layer-number', `${layer.index + 1}`.padStart(2, '0'));
    const title = node('span', 'layer-name', layer.name);
    const bar = node('span', 'layer-bar');
    bar.setAttribute('aria-hidden', 'true');
    title.append(bar);
    const depth = node('span', 'layer-depth', layer.depth ? `−${layer.depth} m` : '0 m');
    button.append(number, title, depth);
    button.addEventListener('click', () => {
      viewer.setLayer(layer.index);
      if (currentMode === 'cone') viewer.setMode('top');
      showPanel('layer');
    });
    row.append(button);
    return row;
  });
  chart.replaceChildren(...rows);
  const key = run.biomes.map((biome) => {
    const item = node('span');
    const dot = node('i', 'dot');
    dot.style.setProperty('--dot', biomeColor(biome));
    item.append(dot, ` ${biome.name}`);
    return item;
  });
  byId('biome-key').replaceChildren(...key);
}

function renderChecks() {
  const m = run.metrics;
  const boss = run.layers.at(-1);
  const checks = [
    ['Shared rock at every seam', m.seamsMatch, `${run.layers.length - 1} seams`],
    ['Sealed outer rock wall', m.boundaryClosed, 'all depths'],
    ['Clear, reachable descents', m.allDivesClear && m.allWaterConnected, `${m.diveLinks} dives`],
    ['Rock in gameplay view', m.allViewsHaveRock, 'all layers'],
    ['POI terrain rules', m.allPoiRules, `${run.layers.reduce((n, layer) => n + layer.pois.length, 0)} sites`],
    ['Footprint tapers with depth', m.areaShrinks, 'all layers'],
    ['Boss-only finale reachable', m.reachableBoss && m.bossOnly, `${boss.metrics.screenAreaEquivalent.toFixed(1)} screens`],
  ];
  const list = node('ul', 'checks');
  for (const [label, passed, measure] of checks) {
    const check = node('li', passed ? '' : 'fail');
    const icon = node('i', '', passed ? '✓' : '×');
    icon.setAttribute('aria-label', passed ? 'Pass' : 'Fail');
    check.append(icon, node('span', '', label), node('small', '', measure));
    list.append(check);
  }
  byId('run-panel').replaceChildren(list);
}

function countKinds(layer) {
  const counts = {};
  for (const entity of layer.entities) counts[entity.kind] = (counts[entity.kind] ?? 0) + 1;
  return counts;
}

function markerInfo(marker) {
  const biome = biomeInfo(marker.biome);
  if (marker.targetLayer !== undefined) return `Leads to ${run.layers[marker.targetLayer].name}`;
  const notes = {
    clam: 'Attached to a rock edge with a shelf carved beneath it.',
    shop: 'Chamber carved into rock with an irregular entrance.',
    boss: 'Final encounter in the Bedrock arena.',
  };
  return marker.description ?? notes[marker.kind] ?? biome?.name ?? '';
}

function renderLayerDetails() {
  const layer = run.layers[layerIndex];
  const m = layer.metrics;
  const c = countKinds(layer);
  const facts = [
    ['Navigable area', `${m.openCells.toLocaleString()} m²`],
    ['Water share', `${Math.round(m.waterRatio * 100)}%`],
    ['Farthest swim cell from rock', `${m.maxRockDistance.toFixed(1)} m`],
    ['Connected swim regions', m.components],
    ['Dive sites', layer.dives.length],
  ];
  if (layerIndex < run.layers.length - 1) {
    facts.push(['Chambers / arches / dead ends', `${m.chambers} / ${m.arches} / ${m.deadEnds}`]);
    facts.push(['Bubbles / lumens / mobs', `${c.bubble ?? 0} / ${c.lumen ?? 0} / ${c.mob ?? 0}`]);
  } else {
    facts.push(['Arena at boss zoom', `${m.screenAreaEquivalent.toFixed(1)} screens`]);
  }
  const list = node('dl', 'data-list');
  for (const [label, value] of facts) {
    const row = node('div');
    row.append(node('dt', '', label), node('dd', '', value));
    list.append(row);
  }
  const body = byId('layer-panel');
  body.replaceChildren(list);
  const biomes = layerBiomes(layer);
  const mix = node('div', 'biome-mix');
  for (const { biome, count } of biomes) {
    const share = `${Math.round(100 * count / m.openCells)}%`;
    const label = node('span');
    const color = node('i', 'dot');
    color.style.setProperty('--dot', biomeColor(biome));
    label.append(color, ` ${biome.name} ${share}`);
    mix.append(label);
  }
  body.append(mix);
  if (layer.pois.length || layer.dives.length) {
    const pois = node('div', 'poi-list');
    for (const poi of [...layer.dives, ...layer.pois]) {
      const button = node('button', '', poi.label);
      button.type = 'button';
      button.title = markerInfo(poi);
      if (poi.targetLayer !== undefined) button.classList.add('dive-site');
      button.addEventListener('click', () => {
        if (currentMode === 'cone') viewer.setMode('top');
        viewer.focusMarker(poi);
      });
      pois.append(button);
    }
    body.append(pois);
  }
  renderSelection();
}

function renderSelection() {
  const area = byId('layer-panel');
  area.querySelector('.selection')?.remove();
  if (!currentMarker) return;
  const card = node('div', 'selection');
  card.append(node('strong', '', currentMarker.label ?? currentMarker.kind), document.createTextNode(markerInfo(currentMarker)));
  area.append(card);
}

function showPanel(panel) {
  activePanel = panel;
  for (const button of panelButtons) button.setAttribute('aria-pressed', `${button.dataset.panel === panel}`);
  byId('run-panel').hidden = panel !== 'run';
  byId('layer-panel').hidden = panel !== 'layer';
}

function rebuildMiniMap(layer) {
  const ctx = miniBase.getContext('2d');
  const { width, height } = run;
  const { minX = 0, minY = 0, maxX = width - 1, maxY = height - 1 } = layer.bounds;
  const scale = Math.min((mini.width - 15) / (maxX - minX + 1), (mini.height - 14) / (maxY - minY + 1));
  const offsetX = (mini.width - scale * (maxX - minX + 1)) / 2 - minX * scale;
  const offsetY = (mini.height - scale * (maxY - minY + 1)) / 2 - minY * scale;
  miniProject = (x, y) => [offsetX + x * scale, offsetY + y * scale];
  ctx.fillStyle = '#09141c';
  ctx.fillRect(0, 0, mini.width, mini.height);
  for (let y = minY; y <= maxY; y++) {
    for (let x = minX; x <= maxX; x++) {
      const i = y * width + x;
      if (!layer.inside[i]) continue;
      const [px, py] = miniProject(x, y);
      ctx.fillStyle = layer.open[i] ? '#28616a' : '#20323e';
      ctx.fillRect(px, py, Math.ceil(scale), Math.ceil(scale));
    }
  }
  for (const marker of [...layer.pois, ...layer.dives]) {
    const [x, y] = miniProject(marker.x, marker.y);
    ctx.beginPath();
    ctx.fillStyle = marker.targetLayer === undefined ? '#e6bb77' : '#88e9db';
    ctx.arc(x, y, marker.targetLayer === undefined ? 2 : 2.8, 0, Math.PI * 2);
    ctx.fill();
  }
}

function drawMiniMap(player) {
  miniCtx.drawImage(miniBase, 0, 0);
  if (!player || !miniProject) return;
  const [x, y] = miniProject(player.x, player.y);
  miniCtx.beginPath();
  miniCtx.arc(x, y, 4, 0, Math.PI * 2);
  miniCtx.fillStyle = '#fff1b1';
  miniCtx.strokeStyle = '#182a33';
  miniCtx.lineWidth = 2;
  miniCtx.stroke();
  miniCtx.fill();
}

function renderView() {
  const layer = run.layers[layerIndex];
  for (const button of modeButtons) button.setAttribute('aria-pressed', `${button.dataset.mode === currentMode}`);
  for (const button of chart.querySelectorAll('button')) button.setAttribute('aria-current', `${Number(button.dataset.layer) === layerIndex}`);
  const camera = style[currentMode];
  byId('view-kicker').textContent = currentMode === 'cone' ? camera.kicker : `${camera.kicker} · Depth ${layerIndex + 1}`;
  byId('view-title').textContent = currentMode === 'cone' ? 'The descent' : layer.name;
  byId('view-subtitle').textContent = currentMode === 'cone'
    ? `${run.layers.length} layers · ${run.metrics.diveLinks} dive sites · Bedrock Leviathan at the floor`
    : `${layerBiomes(layer)[0].biome.name} · ${layer.dives.length ? `${layer.dives.length} descents to find` : 'Final arena'}`;
  byId('controls').replaceChildren(...camera.controls.map(([key, action]) => {
    const item = node('span');
    item.append(node('kbd', '', key), ` ${action}`);
    return item;
  }));
  byId('mini-wrap').hidden = currentMode !== 'explore';
  byId('swim-stats').hidden = currentMode !== 'explore';
  overlayInputs.routes.disabled = currentMode === 'explore';
  overlayInputs.section.disabled = currentMode !== 'cone';
  overlayInputs.occlusion.disabled = currentMode !== 'explore';
  byId('hover').hidden = true;
  rebuildMiniMap(layer);
  renderLayerDetails();
}

function onViewChange(state) {
  if (!run) return;
  if (state.layerIndex !== layerIndex || state.mode !== currentMode) {
    layerIndex = state.layerIndex;
    currentMode = state.mode;
    currentMarker = undefined;
    renderView();
  }
  if (state.selected?.id !== currentMarker?.id) {
    currentMarker = state.selected ?? undefined;
    renderSelection();
    if (state.selected && activePanel !== 'layer') showPanel('layer');
  }
  const prompt = currentMode === 'explore' && !state.transitioning && state.diveReady;
  const target = state.nearestDive && run.layers[state.nearestDive.targetLayer];
  const nextStatus = prompt && target ? `Ready to descend to ${target.name}` : '';
  if (nextStatus !== readyState) {
    readyState = nextStatus;
    const arrival = byId('arrival');
    arrival.hidden = !readyState;
    arrival.textContent = readyState;
  }
  diveButton.hidden = !prompt;
  const now = performance.now();
  if (currentMode === 'explore' && now - lastMinimapUpdate > 45) {
    drawMiniMap(state.player);
    byId('lumen-total').textContent = state.lumens ?? 0;
    byId('bubble-total').textContent = state.bubbles ?? 0;
    lastMinimapUpdate = now;
  }
}

function onHover(hit) {
  const card = byId('hover');
  if (!hit?.marker || !Number.isFinite(hit.clientX) || !Number.isFinite(hit.clientY)) {
    card.hidden = true;
    return;
  }
  const bounds = canvas.getBoundingClientRect();
  const x = hit.clientX - bounds.left;
  const y = hit.clientY - bounds.top;
  card.textContent = hit.marker.label;
  card.hidden = false;
  card.style.left = `${Math.max(4, Math.min(x + 13, canvas.clientWidth - card.offsetWidth - 8))}px`;
  card.style.top = `${Math.max(5, y - 33)}px`;
}

function setOptions() {
  viewer?.setOptions(Object.fromEntries(Object.entries(overlayInputs).map(([key, input]) => [key, input.checked])));
}

function loadRun({ data }) {
  if (data.id !== requestId) return;
  if (data.error) {
    setStatus(`Unable to generate this run. ${data.error}`, true);
    return;
  }
  run = attachSampling(data.run);
  currentMarker = undefined;
  currentMode = 'cone';
  layerIndex = 0;
  try {
    viewer.setRun(run, data.mesh);
    viewer.setMode('cone');
    viewer.setLayer(0);
    viewer.resetCamera();
    setOptions();
  } catch (error) {
    setStatus(`Unable to draw the terrain. ${error.message}`, true);
    console.error(error);
    return;
  }
  renderChart();
  renderChecks();
  renderView();
  showPanel('run');
  setStatus();
  const url = new URL(location.href);
  url.searchParams.set('seed', run.seed);
  history.replaceState(null, '', url.href);
  byId('footer-run').textContent = `Seed ${run.seed} · Map ${run.metrics.hash}`;
  const { dataMs, meshMs } = data.timings;
  byId('world-status').textContent = `Worker ${Math.round(dataMs + meshMs)} ms`;
  byId('world-status').title = `Terrain and placement ${Math.round(dataMs)} ms · Mesh ${Math.round(meshMs)} ms`;
}

function start() {
  try {
    viewer = new RunViewer(canvas, { onChange: onViewChange, onHover });
    worker = new Worker(new URL('./worker.js', import.meta.url), { type: 'module' });
  } catch (error) {
    setStatus(`Reef Survey needs WebGL 2 and a local preview server. ${error.message}`, true);
    return;
  }
  worker.addEventListener('message', loadRun);
  worker.addEventListener('error', (event) => setStatus(`Unable to start the terrain worker. ${event.message ?? ''}`, true));
  byId('seed-form').addEventListener('submit', (event) => {
    event.preventDefault();
    generate(seedInput.value);
  });
  byId('random').addEventListener('click', () => generate(seedCode()));
  byId('reset-camera').addEventListener('click', () => viewer.resetCamera());
  diveButton.addEventListener('click', () => viewer.dive());
  for (const button of modeButtons) {
    button.addEventListener('click', () => {
      viewer.setMode(button.dataset.mode);
      showPanel(button.dataset.mode === 'cone' ? 'run' : 'layer');
    });
  }
  for (const button of panelButtons) button.addEventListener('click', () => showPanel(button.dataset.panel));
  for (const input of Object.values(overlayInputs)) input.addEventListener('change', setOptions);
  canvas.addEventListener('webglcontextlost', () => setStatus('The renderer lost its graphics context. Reload to continue.', true));
  const requested = new URL(location.href).searchParams.get('seed');
  generate(requested?.trim().slice(0, 64) || seedCode());
}

start();
