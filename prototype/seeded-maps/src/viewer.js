import { buildTerrainMesh, rgb } from './terrain-mesh.js';
import * as shader from './viewer-shaders.js';

const MODES = { cone: 0, explore: 1, top: 2 };
const DIG = Math.PI / 180;
const DIVE_DISTANCE = 2.45;
const inkLight = [1.0, 0.88, 0.66];
const markers = {
  bubble: [0, '#9ccfe4', 0.64], lumen: [1, '#ffe4a0', 0.67], mob: [2, '#dc6466', 1.15],
  fauna: [3, '#90c5d0', 0.97], flora: [4, '#69b395', 1.33], decoration: [5, '#a18c9a', 1.09],
  dive: [6, '#77ded7', 3.0], entry: [6, '#8aadb2', 2.0], shop: [7, '#8fe0bc', 2.95],
  clam: [8, '#d4aabc', 2.85], cache: [9, '#e3b889', 2.4], shrine: [10, '#c2a8e4', 2.72],
  boss: [11, '#f08083', 5.3], player: [12, '#ffe0a6', 2.45], selected: [13, '#d4f5ef', 2.45],
};

const clamp = (n, low, high) => Math.max(low, Math.min(high, n));
const dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
const add = (a, b) => a.map((v, i) => v + b[i]);
const subtract = (a, b) => a.map((v, i) => v - b[i]);
const scale = (a, value) => a.map((v) => v * value);
const normalize = (a) => scale(a, 1 / Math.hypot(...a));
const cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];

export function occlusionWeight(position, player, eye) {
  if (position[1] <= player[1] + 0.1) return 0;
  const aim = subtract(eye, player);
  const lengthSquared = dot(aim, aim);
  if (!lengthSquared) return 0;
  const ratio = clamp(dot(subtract(position, player), aim) / lengthSquared, -0.04, 1);
  const nearest = add(player, scale(aim, ratio));
  const t = clamp((Math.hypot(...subtract(position, nearest)) - 3) / 4.2, 0, 1);
  return 1 - t * t * (3 - 2 * t);
}

function program(gl, vertex, fragment, name) {
  const result = gl.createProgram();
  const sources = [[gl.VERTEX_SHADER, vertex], [gl.FRAGMENT_SHADER, fragment]];
  for (const [type, source] of sources) {
    const compiled = gl.createShader(type);
    gl.shaderSource(compiled, source);
    gl.compileShader(compiled);
    if (!gl.getShaderParameter(compiled, gl.COMPILE_STATUS)) {
      const error = gl.getShaderInfoLog(compiled);
      gl.deleteShader(compiled);
      gl.deleteProgram(result);
      throw new Error(`${name} shader: ${error}`);
    }
    gl.attachShader(result, compiled);
    gl.deleteShader(compiled);
  }
  gl.linkProgram(result);
  if (!gl.getProgramParameter(result, gl.LINK_STATUS)) {
    const error = gl.getProgramInfoLog(result);
    gl.deleteProgram(result);
    throw new Error(`${name} program: ${error}`);
  }
  const uniforms = {};
  for (let i = 0; i < gl.getProgramParameter(result, gl.ACTIVE_UNIFORMS); i++) {
    const key = gl.getActiveUniform(result, i).name;
    uniforms[key.replace(/\[0\]$/, '')] = gl.getUniformLocation(result, key);
  }
  return { handle: result, uniforms };
}

function vertexArray(gl, data, sizes, elements) {
  const array = gl.createVertexArray();
  const buffer = gl.createBuffer();
  const stride = sizes.reduce((n, size) => n + size, 0);
  gl.bindVertexArray(array);
  gl.bindBuffer(gl.ARRAY_BUFFER, buffer);
  gl.bufferData(gl.ARRAY_BUFFER, data, gl.STATIC_DRAW);
  let offset = 0;
  for (const [index, size] of sizes.entries()) {
    gl.enableVertexAttribArray(index);
    gl.vertexAttribPointer(index, size, gl.FLOAT, false, stride * 4, offset * 4);
    offset += size;
  }
  let indexBuffer;
  if (elements) {
    indexBuffer = gl.createBuffer();
    gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, indexBuffer);
    gl.bufferData(gl.ELEMENT_ARRAY_BUFFER, elements, gl.STATIC_DRAW);
  }
  gl.bindVertexArray(null);
  return { array, buffer, indexBuffer, count: elements ? elements.length : data.length / stride };
}

function deleteMesh(gl, mesh) {
  if (!mesh) return;
  gl.deleteVertexArray(mesh.array);
  gl.deleteBuffer(mesh.buffer);
  if (mesh.indexBuffer) gl.deleteBuffer(mesh.indexBuffer);
}

function mapTexture(gl, layer, width, height) {
  const texture = gl.createTexture();
  const packed = new Uint8Array(width * height * 4);
  for (let i = 0; i < width * height; i++) {
    const inside = layer.inside[i];
    // Outside remains masked and contributes no water when linearly filtered.
    packed[i * 4] = inside ? Math.round(clamp(layer.density[i] / 10 + 0.5, 0, 1) * 255) : 255;
    packed[i * 4 + 1] = inside ? 255 : 0;
    packed[i * 4 + 2] = layer.biome[i] || 0;
  }
  gl.bindTexture(gl.TEXTURE_2D, texture);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, gl.LINEAR);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE);
  gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, width, height, 0, gl.RGBA, gl.UNSIGNED_BYTE, packed);
  return texture;
}

function markerData(mark, layer, biome) {
  const [kind, tint, size] = markers[mark.kind] || markers.shrine;
  const entity = kind < 6;
  const color = (entity && kind >= 2 && biome?.accent) ? rgb(biome.accent) : rgb(tint);
  const lift = mark.kind === 'player' ? 0.40 : 0.14;
  return [mark.x, -(mark.z ?? layer.depth) + lift, mark.y, ...color, kind, size];
}

function layerEntityData(run, layer, collected) {
  const data = [];
  for (const entity of layer.entities) {
    if (!collected.has(entity.id)) data.push(...markerData(entity, layer, run.biomes[entity.biome]));
  }
  return new Float32Array(data);
}

const isNavigation = (marker) => marker.kind === 'dive' || marker.kind === 'boss';

function tileAt(layer, width, height, x, y) {
  const col = Math.round(x);
  const row = Math.round(y);
  if (col < 0 || col >= width || row < 0 || row >= height) return -1;
  const tile = row * width + col;
  return layer.open[tile] ? tile : -1;
}

function nearestTile(layer, width, height, point, search = 3) {
  let closest = tileAt(layer, width, height, point.x, point.y);
  if (closest >= 0) return closest;
  let value = Infinity;
  for (let y = Math.floor(point.y) - search; y <= Math.ceil(point.y) + search; y++) {
    for (let x = Math.floor(point.x) - search; x <= Math.ceil(point.x) + search; x++) {
      const distance = Math.hypot(x - point.x, y - point.y);
      if (distance >= value) continue;
      const tile = tileAt(layer, width, height, x, y);
      if (tile >= 0) {
        value = distance;
        closest = tile;
      }
    }
  }
  return closest;
}

function routeTree(layer, width, height, point) {
  const start = nearestTile(layer, width, height, point);
  const previous = new Int32Array(width * height).fill(-1);
  if (start < 0) return previous;
  const queue = new Int32Array(previous.length);
  queue[0] = start;
  previous[start] = start;
  let count = 1;
  for (let head = 0; head < count; head++) {
    const tile = queue[head];
    const x = tile % width;
    const y = Math.floor(tile / width);
    if (y > 0) enqueue(tile - width, tile);
    if (y < height - 1) enqueue(tile + width, tile);
    if (x > 0) enqueue(tile - 1, tile);
    if (x < width - 1) enqueue(tile + 1, tile);
  }
  return previous;

  function enqueue(next, origin) {
    if (previous[next] !== -1 || !layer.open[next]) return;
    previous[next] = origin;
    queue[count++] = next;
  }
}

function routeFromTree(tree, layer, width, height, target) {
  let tile = nearestTile(layer, width, height, target);
  if (tile < 0 || tree[tile] < 0) return [];
  const path = [];
  while (tree[tile] !== tile) {
    path.push({ x: tile % width, y: Math.floor(tile / width) });
    tile = tree[tile];
  }
  path.push({ x: tile % width, y: Math.floor(tile / width) });
  return path.reverse();
}

function lineData(path, depth, data = []) {
  let length = 0;
  for (let i = 1; i < path.length; i++) {
    const a = path[i - 1];
    const b = path[i];
    const d1 = a.z ?? depth;
    const d2 = b.z ?? depth;
    data.push(a.x, -d1 + 0.15, a.y, length);
    length += Math.hypot(a.x - b.x, a.y - b.y, d1 - d2);
    data.push(b.x, -d2 + 0.15, b.y, length);
  }
  return data;
}

function cameraDefaults() {
  return {
    cone: { yaw: 0.29, incline: 27 * DIG, zoom: 1, panX: 0, panY: 0 },
    explore: { yaw: 0, incline: 72 * DIG, zoom: 1, panX: 0, panY: 0 },
    top: { yaw: 0, incline: 89.99 * DIG, zoom: 1, panX: 0, panY: 0 },
  };
}

function initialPoint(layer) {
  return layer.start ?? layer.entries[0] ?? layer.center;
}

export class RunViewer {
  constructor(canvas, { onChange, onHover } = {}) {
    this.canvas = canvas;
    const gl = canvas.getContext('webgl2', { alpha: false, antialias: true, powerPreference: 'high-performance' });
    if (!gl) throw new Error('WebGL 2 is unavailable. Try a browser with hardware acceleration enabled.');
    this.gl = gl;
    this.programs = {
      background: program(gl, shader.backgroundVertex, shader.backgroundFragment, 'Water background'),
      terrain: program(gl, shader.terrainVertex, shader.terrainFragment, 'Rock'),
      plane: program(gl, shader.planeVertex, shader.planeFragment, 'Swim surface'),
      symbols: program(gl, shader.symbolVertex, shader.symbolFragment, 'Map entities'),
      lines: program(gl, shader.lineVertex, shader.lineFragment, 'Navigation overlay'),
    };
    this.blank = gl.createVertexArray();
    this.dynamic = vertexArray(gl, new Float32Array(16), [3, 3, 1, 1]);
    this.waypoints = vertexArray(gl, new Float32Array(), [3, 1]);
    this.callbacks = { onChange, onHover };
    this.cameras = cameraDefaults();
    this.options = { biomes: true, entities: true, routes: false, occlusion: true, section: true };
    this.layerIndex = 0;
    this.mode = 'cone';
    this.keyHeld = new Set();
    this.path = [];
    this.layers = [];
    this.lastTime = performance.now();
    this.clockStart = this.lastTime;
    this.lastUpdate = 0;
    this.listeners = [];
    this.bindInput();
    this.frame = this.frame.bind(this);
    this.animation = requestAnimationFrame(this.frame);
  }

  setRun(run, terrainMesh = run.terrainMesh) {
    this.clearRun();
    this.run = run;
    this.lumens = 0;
    this.bubbles = 0;
    this.collected = new Set();
    const gl = this.gl;
    const mesh = terrainMesh ?? buildTerrainMesh(run);
    this.terrain = vertexArray(gl, mesh.vertices, [3, 3, 3, 1], mesh.indices);
    this.terrainDepthRanges = mesh.depthRanges;
    this.waterPalette = new Float32Array(24);
    for (let i = 0; i < 8; i++) {
      this.waterPalette.set(rgb(run.biomes[i]?.water ?? '#153444'), i * 3);
    }
    const shaftLines = [];
    this.layers = run.layers.map((layer) => {
      const poiData = [];
      const navigationData = [];
      const points = [...layer.dives, ...layer.pois];
      for (const mark of points) {
        const data = isNavigation(mark) ? navigationData : poiData;
        data.push(...markerData(mark, layer, run.biomes[mark.biome]));
      }

      const access = routeTree(layer, run.width, run.height, initialPoint(layer));
      const localLines = [];
      const destinations = [...layer.dives, ...layer.pois.filter((mark) => mark.kind === 'boss')];
      for (const dive of destinations) {
        lineData(routeFromTree(access, layer, run.width, run.height, dive), layer.depth, localLines);
        if (dive.targetLayer === undefined) continue;
        const target = run.layers[dive.targetLayer];
        if (target) {
          lineData([dive, { x: dive.targetX ?? dive.x, y: dive.targetY ?? dive.y, z: target.depth }], layer.depth, shaftLines);
        }
      }
      return {
        texture: mapTexture(gl, layer, run.width, run.height), points,
        pois: vertexArray(gl, new Float32Array(poiData), [3, 3, 1, 1]),
        navigation: vertexArray(gl, new Float32Array(navigationData), [3, 3, 1, 1]),
        entities: vertexArray(gl, layerEntityData(run, layer, this.collected), [3, 3, 1, 1]),
        routes: vertexArray(gl, new Float32Array(localLines), [3, 1]),
      };
    });
    this.shafts = vertexArray(gl, new Float32Array(shaftLines), [3, 1]);
    this.cameras = cameraDefaults();
    this.setLayer(0);
  }

  setMode(mode) {
    if (!Object.hasOwn(MODES, mode)) throw new Error(`Unknown map view “${mode}”.`);
    if (mode === this.mode) return;
    this.mode = mode;
    this.keyHeld.clear();
    this.setWaypoint([]);
    this.emit();
  }

  setLayer(index) {
    if (!this.run?.layers[index]) return;
    const layer = this.run.layers[index];
    const start = initialPoint(layer);
    this.layerIndex = index;
    this.player = { x: start.x, y: start.y, z: layer.depth };
    this.selected = null;
    this.transition = null;
    this.cameras.top.panX = 0;
    this.cameras.top.panY = 0;
    this.cameras.top.zoom = 1;
    if (index === this.run.layers.length - 1) this.cameras.explore.zoom = Math.max(0.92, this.cameras.explore.zoom);
    this.setWaypoint([]);
    this.emit();
  }

  setOptions(changes) {
    Object.assign(this.options, changes);
    this.emit();
  }

  resetCamera() {
    this.cameras[this.mode] = cameraDefaults()[this.mode];
    this.emit();
  }

  focusMarker(mark) {
    if (!this.run || !mark) return false;
    this.selected = mark;
    const layer = this.run.layers[this.layerIndex];
    if (this.mode === 'explore') {
      this.navigateTo(mark);
    } else if (this.mode === 'top') {
      this.cameras.top.panX = mark.x - layer.center.x;
      this.cameras.top.panY = mark.y - layer.center.y;
    }
    this.emit();
    return true;
  }

  dive() {
    if (this.mode !== 'explore' || this.transition) return false;
    const nearest = this.nearestDive();
    const next = this.run?.layers[nearest?.marker.targetLayer];
    if (!next || nearest.distance > DIVE_DISTANCE) return false;
    const marker = nearest.marker;
    this.setWaypoint([]);
    this.selected = null;
    this.transition = {
      elapsed: 0, from: this.layerIndex, to: next.index,
      start: { ...this.player },
      shaft: { x: marker.x, y: marker.y, z: this.player.z },
      target: { x: marker.targetX ?? marker.x, y: marker.targetY ?? marker.y, z: next.depth },
    };
    this.emit();
    return true;
  }

  getState() {
    const next = this.nearestDive();
    return {
      mode: this.mode, layerIndex: this.layerIndex, player: this.player ? { ...this.player } : null,
      nearestDive: next?.marker ?? null, diveDistance: next?.distance ?? null,
      diveReady: !!next && next.distance <= DIVE_DISTANCE && this.mode === 'explore' && !this.transition,
      transitioning: !!this.transition, selected: this.selected ?? null, zoom: 1 / this.cameras[this.mode].zoom,
      lumens: this.lumens ?? 0, bubbles: this.bubbles ?? 0,
    };
  }

  emit() {
    this.lastUpdate = performance.now();
    this.callbacks.onChange?.(this.getState());
  }

  nearestDive() {
    if (!this.player || !this.run) return null;
    let best = null;
    for (const marker of this.run.layers[this.layerIndex].dives) {
      const distance = Math.hypot(marker.x - this.player.x, marker.y - this.player.y);
      if (!best || distance < best.distance) best = { marker, distance };
    }
    return best;
  }

  listen(target, type, listener, options) {
    target.addEventListener(type, listener, options);
    this.listeners.push(() => target.removeEventListener(type, listener, options));
  }

  bindInput() {
    const canvas = this.canvas;
    this.listen(canvas, 'pointerdown', (event) => {
      if (event.button > 2) return;
      canvas.setPointerCapture(event.pointerId);
      this.drag = { id: event.pointerId, x: event.clientX, y: event.clientY, movement: 0, pan: event.button === 2 || event.shiftKey };
      canvas.style.cursor = 'grabbing';
    });
    this.listen(canvas, 'pointermove', (event) => {
      const drag = this.drag;
      if (!drag || drag.id !== event.pointerId) return this.hover(event);
      const dx = event.clientX - drag.x;
      const dy = event.clientY - drag.y;
      drag.x = event.clientX;
      drag.y = event.clientY;
      drag.movement += Math.abs(dx) + Math.abs(dy);
      if (drag.movement < 4) return;
      const camera = this.cameras[this.mode];
      if (this.mode === 'top' || (drag.pan && this.mode === 'cone')) {
        const pixel = (this.camera?.viewHeight ?? 100) / Math.max(1, canvas.clientHeight);
        camera.panX -= (Math.cos(camera.yaw) * dx + Math.sin(camera.yaw) * dy) * pixel;
        camera.panY += (Math.sin(camera.yaw) * dx - Math.cos(camera.yaw) * dy) * pixel;
      } else {
        const min = this.mode === 'cone' ? 8 * DIG : 32 * DIG;
        const max = this.mode === 'cone' ? 78 * DIG : 86 * DIG;
        camera.yaw -= dx * 0.007;
        camera.incline = clamp(camera.incline + dy * 0.007, min, max);
      }
    });
    this.listen(canvas, 'pointerup', (event) => {
      if (this.drag?.id !== event.pointerId) return;
      const drag = this.drag;
      this.drag = null;
      if (!drag.pan && drag.movement < 4) this.select(event);
      this.hover(event);
    });
    this.listen(canvas, 'pointercancel', () => {
      this.drag = null;
      canvas.style.cursor = '';
    });
    this.listen(canvas, 'pointerleave', () => this.callbacks.onHover?.(null));
    this.listen(canvas, 'contextmenu', (event) => event.preventDefault());
    this.listen(canvas, 'wheel', (event) => {
      event.preventDefault();
      const camera = this.cameras[this.mode];
      const min = this.mode === 'explore' ? (this.layerIndex === this.run?.layers.length - 1 ? 0.92 : 0.88) : 0.33;
      camera.zoom = clamp(camera.zoom * Math.exp(event.deltaY * 0.0013), min, 2.9);
      this.emit();
    }, { passive: false });
    this.listen(window, 'keydown', (event) => {
      if (event.target?.matches?.('input, textarea, select, [contenteditable=true]') || event.metaKey || event.ctrlKey || event.altKey) return;
      const key = event.key.toLowerCase();
      if (this.mode !== 'explore') return;
      if (key === 'shift' || key === 'e') {
        if (!event.repeat) this.dive();
      } else if (['w', 'a', 's', 'd', 'arrowup', 'arrowdown', 'arrowleft', 'arrowright'].includes(key)) {
        event.preventDefault();
        this.keyHeld.add(key);
        if (this.path.length) this.setWaypoint([]);
      }
    });
    this.listen(window, 'keyup', (event) => this.keyHeld.delete(event.key.toLowerCase()));
    this.listen(window, 'blur', () => this.keyHeld.clear());
  }

  hover(event) {
    const hit = this.pick(event);
    this.canvas.style.cursor = hit ? 'pointer' : '';
    this.callbacks.onHover?.(hit ? { ...hit, clientX: event.clientX, clientY: event.clientY } : null);
  }

  pick(event) {
    if (!this.camera || !this.run) return null;
    const rect = this.canvas.getBoundingClientRect();
    const x = event.clientX - rect.left;
    const y = event.clientY - rect.top;
    const visible = this.mode === 'cone' ? this.layers : [this.layers[this.layerIndex]];
    let best = null;
    let closest = 16;
    for (const layer of visible) {
      for (const marker of layer.points) {
        if (!this.options.entities && !isNavigation(marker)) continue;
        const depth = marker.z ?? this.run.layers[this.layerIndex].depth;
        const [screenX, screenY] = this.project(marker.x, marker.y, depth - 0.14, rect.width, rect.height);
        const distance = Math.hypot(x - screenX, y - screenY);
        if (distance >= closest) continue;
        best = { marker, screenX, screenY };
        closest = distance;
      }
    }
    return best;
  }

  select(event) {
    if (!this.camera || !this.run || this.transition) return;
    const hit = this.pick(event);
    if (hit) {
      this.focusMarker(hit.marker);
      return;
    }
    this.selected = null;
    if (this.mode === 'explore') {
      const { left, top, width, height } = this.canvas.getBoundingClientRect();
      const point = this.unproject(event.clientX - left, event.clientY - top, width, height);
      this.navigateTo(point);
    }
    this.emit();
  }

  project(x, y, depth, width = this.canvas.clientWidth, height = this.canvas.clientHeight) {
    const camera = this.camera;
    if (!camera) return [0, 0];
    const relative = subtract([x, -depth * camera.depthScale, y], camera.target);
    return [width * (0.50 + dot(camera.right, relative) / camera.viewWidth), height * (0.50 - dot(camera.up, relative) / camera.viewHeight)];
  }

  unproject(x, y, width, height) {
    const { target, right, up, backward, viewWidth, viewHeight } = this.camera;
    const planeOffset = add(scale(right, (x / width - 0.5) * viewWidth), scale(up, (0.5 - y / height) * viewHeight));
    const point = add(target, planeOffset);
    const amount = (-this.player.z - point[1]) / backward[1];
    return { x: point[0] + backward[0] * amount, y: point[2] + backward[2] * amount };
  }

  navigateTo(point) {
    if (!this.run || !this.player || this.transition) return;
    const { width, height, layers } = this.run;
    const layer = layers[this.layerIndex];
    const tree = routeTree(layer, width, height, this.player);
    const path = routeFromTree(tree, layer, width, height, point);
    if (path.length) path[0] = { x: this.player.x, y: this.player.y };
    this.setWaypoint(path);
  }

  setWaypoint(path) {
    this.path = path;
    this.waypoint = path.length > 1 ? 1 : 0;
    const gl = this.gl;
    const data = this.player ? new Float32Array(lineData(path, this.player.z)) : new Float32Array();
    gl.bindBuffer(gl.ARRAY_BUFFER, this.waypoints.buffer);
    gl.bufferData(gl.ARRAY_BUFFER, data, gl.DYNAMIC_DRAW);
    this.waypoints.count = data.length / 4;
  }

  step(dt) {
    if (!this.player || this.mode !== 'explore') return;
    if (this.transition) {
      const t = this.transition;
      t.elapsed += dt;
      const centering = t.elapsed < 0.23;
      const amount = clamp(centering ? t.elapsed / 0.23 : (t.elapsed - 0.23) / 0.76, 0, 1);
      const easing = amount * amount * (3 - 2 * amount);
      const from = centering ? t.start : t.shaft;
      const to = centering ? t.shaft : t.target;
      this.player.x = from.x + (to.x - from.x) * easing;
      this.player.y = from.y + (to.y - from.y) * easing;
      this.player.z = from.z + (to.z - from.z) * easing;
      if (!centering && amount > 0.5) this.layerIndex = t.to;
      if (amount >= 1) {
        this.transition = null;
        this.cameras.explore.zoom = 1;
        this.emit();
      }
    } else {
      const held = this.keyHeld;
      const left = Number(held.has('a') || held.has('arrowleft'));
      const right = Number(held.has('d') || held.has('arrowright'));
      const up = Number(held.has('w') || held.has('arrowup'));
      const down = Number(held.has('s') || held.has('arrowdown'));
      let moveX = right - left;
      let moveY = down - up;
      const speed = 10.2;
      if (moveX || moveY) {
        const yaw = this.cameras.explore.yaw;
        const worldX = moveX * Math.cos(yaw) + moveY * Math.sin(yaw);
        const worldY = moveY * Math.cos(yaw) - moveX * Math.sin(yaw);
        const size = speed * dt / Math.hypot(worldX, worldY);
        this.swim(worldX * size, worldY * size);
      } else if (this.path.length > this.waypoint) {
        const target = this.path[this.waypoint];
        moveX = target.x - this.player.x;
        moveY = target.y - this.player.y;
        const size = Math.hypot(moveX, moveY);
        const rate = Math.min(1, speed * dt / Math.max(0.001, size));
        this.swim(moveX * rate, moveY * rate);
        if (size <= speed * dt + 0.01) this.waypoint++;
        if (this.waypoint >= this.path.length) {
          this.setWaypoint([]);
          this.emit();
        }
      }
    }
    if ((this.keyHeld.size || this.path.length || this.transition) && performance.now() - this.lastUpdate > 120) this.emit();
  }

  swim(dx, dy) {
    const { width, height, layers } = this.run;
    const layer = layers[this.layerIndex];
    const { x, y } = this.player;
    if (tileAt(layer, width, height, x + dx, y) >= 0) this.player.x += dx;
    if (tileAt(layer, width, height, this.player.x, y + dy) >= 0) this.player.y += dy;
    if (this.player.x !== x || this.player.y !== y) this.collectPickups(layer);
  }

  collectPickups(layer) {
    let updated = false;
    for (const item of layer.entities) {
      if (item.kind !== 'lumen' && item.kind !== 'bubble') continue;
      if (this.collected.has(item.id) || Math.hypot(item.x - this.player.x, item.y - this.player.y) > 0.88) continue;
      this.collected.add(item.id);
      updated = true;
      if (item.kind === 'lumen') this.lumens++;
      else this.bubbles++;
    }
    if (!updated) return;
    const data = layerEntityData(this.run, layer, this.collected);
    const mesh = this.layers[layer.index].entities;
    this.gl.bindBuffer(this.gl.ARRAY_BUFFER, mesh.buffer);
    this.gl.bufferData(this.gl.ARRAY_BUFFER, data, this.gl.DYNAMIC_DRAW);
    mesh.count = data.length / 8;
    this.emit();
  }

  createCamera(width, height) {
    const path = this.cameras[this.mode];
    const layer = this.run.layers[this.layerIndex];
    const aspect = width / height;
    const depthScale = this.mode === 'cone' ? 1.96 : 1;
    let viewHeight;
    let target;
    if (this.mode === 'cone') {
      const cover = this.run.layers[0].bounds;
      const sizeX = cover.maxX - cover.minX;
      const sizeY = cover.maxY - cover.minY;
      const depth = this.run.layers.at(-1).depth * depthScale;
      viewHeight = Math.max(depth * 1.26 + sizeY * 0.38, Math.hypot(sizeX, sizeY) * 0.91 / aspect);
      target = [this.run.layers[0].center.x + path.panX, -depth * 0.41, this.run.layers[0].center.y + path.panY];
    } else if (this.mode === 'explore') {
      viewHeight = (this.layerIndex === this.run.layers.length - 1 ? 17 : 21) / Math.min(1, aspect);
      target = [this.player.x, -this.player.z, this.player.y];
    } else {
      const { minX, minY, maxX, maxY } = layer.bounds;
      viewHeight = Math.max((maxY - minY) * 1.21, (maxX - minX) * 1.16 / aspect);
      target = [layer.center.x + path.panX, -layer.depth, layer.center.y + path.panY];
    }

    viewHeight *= path.zoom;
    const viewWidth = viewHeight * aspect;
    const backward = [Math.sin(path.yaw) * Math.cos(path.incline), Math.sin(path.incline), Math.cos(path.yaw) * Math.cos(path.incline)];
    const eye = add(target, scale(backward, this.mode === 'cone' ? 205 : 130));
    const right = normalize(cross([0, 1, 0], backward));
    const up = cross(backward, right);
    const radiusZ = 265;
    const translationZ = (265 - dot(backward, eye)) / radiusZ;
    const matrix = new Float32Array([
      2 * right[0] / viewWidth, 2 * up[0] / viewHeight, -backward[0] / radiusZ, 0,
      2 * right[1] / viewWidth, 2 * up[1] / viewHeight, -backward[1] / radiusZ, 0,
      2 * right[2] / viewWidth, 2 * up[2] / viewHeight, -backward[2] / radiusZ, 0,
      -2 * dot(right, eye) / viewWidth, -2 * dot(up, eye) / viewHeight, -translationZ, 1,
    ]);
    const layerCenter = this.run.layers[0].center;
    return {
      matrix, eye: [eye[0], eye[1] / depthScale, eye[2]], right, up, backward, target,
      cutNormal: [Math.sin(path.yaw), Math.cos(path.yaw)], cutCenter: [layerCenter.x, layerCenter.y],
      depthScale, viewWidth, viewHeight,
    };
  }

  frame(now) {
    this.animation = requestAnimationFrame(this.frame);
    const dt = clamp((now - this.lastTime) / 1000, 0, 0.05);
    this.lastTime = now;
    this.seconds = (now - this.clockStart) / 1000;
    this.step(dt);
    const ratio = Math.min(1.55, window.devicePixelRatio || 1);
    const width = Math.max(1, Math.round(this.canvas.clientWidth * ratio));
    const height = Math.max(1, Math.round(this.canvas.clientHeight * ratio));
    if (this.canvas.width !== width || this.canvas.height !== height) {
      this.canvas.width = width;
      this.canvas.height = height;
    }
    const gl = this.gl;
    gl.viewport(0, 0, width, height);
    gl.disable(gl.DEPTH_TEST);
    gl.disable(gl.BLEND);
    gl.clear(gl.DEPTH_BUFFER_BIT);
    gl.bindVertexArray(this.blank);
    const background = this.programs.background;
    gl.useProgram(background.handle);
    gl.uniform1f(background.uniforms.uTime, this.seconds);
    gl.uniform1i(background.uniforms.uMode, MODES[this.mode]);
    gl.drawArrays(gl.TRIANGLES, 0, 3);
    if (!this.run) return;

    this.camera = this.createCamera(width, height);
    gl.enable(gl.DEPTH_TEST);
    gl.depthFunc(gl.LEQUAL);
    this.drawTerrain();

    gl.enable(gl.BLEND);
    gl.blendFunc(gl.SRC_ALPHA, gl.ONE_MINUS_SRC_ALPHA);
    gl.depthMask(false);
    this.drawWater();
    this.drawRoutes();
    this.drawSymbols();
    gl.depthMask(true);
    gl.bindVertexArray(null);
  }

  setProgram(shaderProgram) {
    const gl = this.gl;
    const u = shaderProgram.uniforms;
    const { matrix, depthScale, eye, cutNormal, cutCenter } = this.camera;
    const layer = this.run.layers[this.layerIndex];
    gl.useProgram(shaderProgram.handle);
    gl.uniformMatrix4fv(u.uMatrix ?? null, false, matrix);
    gl.uniform1f(u.uDepthScale ?? null, depthScale);
    gl.uniform1f(u.uLayer ?? null, this.mode === 'explore' ? this.player.z : layer.depth);
    gl.uniform1f(u.uStep ?? null, this.run.depthStep);
    gl.uniform1i(u.uMode ?? null, MODES[this.mode]);
    gl.uniform3f(u.uPlayer ?? null, this.player.x, -this.player.z, this.player.y);
    gl.uniform3fv(u.uCamera ?? null, eye);
    gl.uniform2fv(u.uCutNormal ?? null, cutNormal);
    gl.uniform2fv(u.uCutCenter ?? null, cutCenter);
    gl.uniform1f(u.uTime ?? null, this.seconds);
    gl.uniform1f(u.uLamp ?? null, 1 + 0.88 * (1 - Math.exp(-this.lumens / 5)));
    return u;
  }

  drawTerrain() {
    const gl = this.gl;
    const u = this.setProgram(this.programs.terrain);
    gl.uniform1i(u.uBiomes, this.options.biomes);
    gl.uniform1i(u.uOcclusion, this.options.occlusion);
    gl.uniform1f(u.uCutOffset, this.options.section ? 4.25 : 1e4);
    gl.bindVertexArray(this.terrain.array);
    let from = 0;
    let to = this.terrain.count;
    const ranges = this.terrainDepthRanges;
    if (this.mode !== 'cone' && ranges) {
      const depth = this.mode === 'explore' ? this.player.z : this.run.layers[this.layerIndex].depth;
      const minDepth = depth - (this.mode === 'explore' ? 4.25 : 0.85);
      const maxDepth = depth + (this.mode === 'explore' ? 6.25 : 0.85);
      from = ranges[clamp(Math.floor(minDepth - this.run.minDepth), 0, ranges.length - 1)];
      to = ranges[clamp(Math.ceil(maxDepth - this.run.minDepth + 3), 0, ranges.length - 1)];
    }
    gl.drawElements(gl.TRIANGLES, to - from, gl.UNSIGNED_INT, from * 4);
  }

  visibleLayers() {
    if (this.mode === 'cone') return this.run.layers.map((layer) => layer.index).reverse();
    if (this.transition) return [this.transition.to, this.transition.from];
    return [this.layerIndex];
  }

  drawWater() {
    const gl = this.gl;
    const u = this.setProgram(this.programs.plane);
    gl.bindVertexArray(this.blank);
    gl.uniform2f(u.uSize, this.run.width - 1, this.run.height - 1);
    gl.uniform3fv(u.uWater, this.waterPalette);
    gl.uniform1i(u.uBiomes, this.options.biomes);
    gl.activeTexture(gl.TEXTURE0);
    gl.uniform1i(u.uMap, 0);
    for (const index of this.visibleLayers()) {
      const offset = this.mode === 'explore' ? 0.18 : -0.015;
      gl.uniform1f(u.uSurface, this.run.layers[index].depth + offset);
      gl.uniform1f(u.uSelectedPlane, Number(index === this.layerIndex));
      gl.bindTexture(gl.TEXTURE_2D, this.layers[index].texture);
      gl.drawArrays(gl.TRIANGLE_STRIP, 0, 4);
    }
  }

  drawRoutes() {
    const showSurveyRoutes = this.options.routes && this.mode !== 'explore';
    const showWaypoints = this.mode === 'explore' && this.waypoints.count;
    if (!showSurveyRoutes && !showWaypoints) return;
    const gl = this.gl;
    const u = this.setProgram(this.programs.lines);
    if (showSurveyRoutes) {
      gl.uniform4f(u.uColor, 0.43, 0.82, 0.80, 0.53);
      for (const index of this.visibleLayers()) {
        const routes = this.layers[index].routes;
        gl.bindVertexArray(routes.array);
        gl.drawArrays(gl.LINES, 0, routes.count);
      }
      if (this.mode === 'cone') {
        gl.uniform4f(u.uColor, 0.60, 0.92, 0.89, 0.70);
        gl.bindVertexArray(this.shafts.array);
        gl.drawArrays(gl.LINES, 0, this.shafts.count);
      }
    }
    if (showWaypoints) {
      gl.uniform4f(u.uColor, ...inkLight, 0.51);
      gl.bindVertexArray(this.waypoints.array);
      gl.drawArrays(gl.LINES, 0, this.waypoints.count);
    }
  }

  drawSymbols() {
    const gl = this.gl;
    const u = this.setProgram(this.programs.symbols);
    gl.uniform1f(u.uPixelsPerUnit, this.canvas.height / this.camera.viewHeight);
    for (const index of this.visibleLayers()) {
      const layer = this.layers[index];
      if (this.options.entities) {
        if (this.mode !== 'cone') {
          gl.bindVertexArray(layer.entities.array);
          gl.drawArrays(gl.POINTS, 0, layer.entities.count);
        }
        gl.bindVertexArray(layer.pois.array);
        gl.drawArrays(gl.POINTS, 0, layer.pois.count);
      }
      gl.bindVertexArray(layer.navigation.array);
      gl.drawArrays(gl.POINTS, 0, layer.navigation.count);
    }

    const symbols = [];
    const layer = this.run.layers[this.layerIndex];
    if (this.mode === 'explore') symbols.push(...markerData({ ...this.player, kind: 'player' }, layer));
    if (this.selected) symbols.push(...markerData({ ...this.selected, kind: 'selected' }, layer));
    if (symbols.length) {
      gl.bindBuffer(gl.ARRAY_BUFFER, this.dynamic.buffer);
      gl.bufferSubData(gl.ARRAY_BUFFER, 0, new Float32Array(symbols));
      gl.bindVertexArray(this.dynamic.array);
      gl.drawArrays(gl.POINTS, 0, symbols.length / 8);
    }
  }

  clearRun() {
    const gl = this.gl;
    deleteMesh(gl, this.terrain);
    deleteMesh(gl, this.shafts);
    for (const layer of this.layers) {
      gl.deleteTexture(layer.texture);
      deleteMesh(gl, layer.pois);
      deleteMesh(gl, layer.navigation);
      deleteMesh(gl, layer.entities);
      deleteMesh(gl, layer.routes);
    }
    this.layers = [];
    this.terrain = null;
    this.shafts = null;
  }

  dispose() {
    cancelAnimationFrame(this.animation);
    for (const remove of this.listeners) remove();
    this.clearRun();
    deleteMesh(this.gl, this.dynamic);
    deleteMesh(this.gl, this.waypoints);
    this.gl.deleteVertexArray(this.blank);
    for (const definition of Object.values(this.programs)) this.gl.deleteProgram(definition.handle);
  }
}
