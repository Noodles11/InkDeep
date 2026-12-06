const WIDTH = 145;
const HEIGHT = 113;
const PLANE_SIZE = WIDTH * HEIGHT;
const DEPTH_STEP = 6;
const MIN_DEPTH = -4;
const MAX_DEPTH = 40;
const RADII = [[69, 53], [62, 47], [54, 41], [47, 35], [39, 29], [32, 24], [28, 21]];
const TAU = Math.PI * 2;

export const BIOMES = [
  { id: 'sunlit', name: 'Sunlit Shallows', rock: '#829985', water: '#24656d', accent: '#a4efcf', mob: 'Pufferling', flora: 'Ribbon grass', fauna: 'Lantern fry', decoration: 'Shell fan', poi: 'Sunken reliquary' },
  { id: 'kelp', name: 'Kelp Forest', rock: '#547965', water: '#194f50', accent: '#a3dc84', mob: 'Gloomvine', flora: 'Giant kelp', fauna: 'Needlefish', decoration: 'Kelp holdfast', poi: 'Kelp cradle' },
  { id: 'wreck', name: 'Silt Wreckage', rock: '#886e65', water: '#295267', accent: '#f0a86f', mob: 'Ruby Murkling', flora: 'Rust fern', fauna: 'Glass shrimp', decoration: 'Wreck timber', poi: 'Wreck lantern' },
  { id: 'sponge', name: 'Sponge Grottos', rock: '#777698', water: '#384963', accent: '#e5a9df', mob: 'Stinging Murkling', flora: 'Vase sponge', fauna: 'Moon jellies', decoration: 'Coral fan', poi: 'Sponge altar' },
  { id: 'trench', name: 'Twilight Trench', rock: '#52697d', water: '#19364f', accent: '#92daef', mob: 'Seeker', flora: 'Lantern coral', fauna: 'Ghost eels', decoration: 'Filament fan', poi: 'Trench beacon' },
  { id: 'bedrock', name: 'Bedrock', rock: '#54556c', water: '#18213a', accent: '#e494a5', mob: 'Deep Murkling', flora: 'Ash coral', fauna: 'Blind skates', decoration: 'Basalt splinter', poi: 'Basalt relic' },
];

const LAYER_NAMES = ['Lantern Shelf', 'Drowned Gardens', 'Grotto Ways', 'The Gloaming', 'Riven Trench', 'Last Sounding', 'Bedrock Arena'];
const NEIGHBORS = [[-1, 0], [1, 0], [0, -1], [0, 1]];
const DIRECTIONS = [...NEIGHBORS, [-1, -1], [1, -1], [-1, 1], [1, 1]];

const lerp = (a, b, t) => a + (b - a) * t;
const ease = t => t * t * (3 - 2 * t);
const point = (x, y) => ({ x, y });
const rounded = (x, y) => point(Math.round(x), Math.round(y));
const indexOf = (x, y) => y * WIDTH + x;
const distanceSquared = (a, b) => (a.x - b.x) ** 2 + (a.y - b.y) ** 2;
const distance = (a, b) => Math.sqrt(distanceSquared(a, b));
const magnitude = (x, y) => Math.sqrt(x * x + y * y);
const clamp = (n, min, max) => Math.max(min, Math.min(max, n));

function hashString(value) {
  let hash = 2166136261;
  for (let i = 0; i < value.length; i++) hash = Math.imul(hash ^ value.charCodeAt(i), 16777619);
  return hash >>> 0;
}

function mix32(value) {
  value = Math.imul(value ^ (value >>> 16), 0x7feb352d);
  value = Math.imul(value ^ (value >>> 15), 0x846ca68b);
  return (value ^ (value >>> 16)) >>> 0;
}

function stream(seed, name) {
  let state = mix32(seed ^ hashString(name)) || 1;
  return () => {
    state ^= state << 13;
    state ^= state >>> 17;
    state ^= state << 5;
    return (state >>> 0) / 4294967296;
  };
}

function lattice(seed, x, y, z) {
  return mix32(seed ^ Math.imul(x, 0x9e3779b1) ^ Math.imul(y, 0x85ebca77) ^ Math.imul(z, 0xc2b2ae3d)) / 2147483648 - 1;
}

function noise(seed, x, y, z) {
  const u = Math.floor(x), v = Math.floor(y), w = Math.floor(z);
  const tx = ease(x - u), ty = ease(y - v), tz = ease(z - w);
  const plane = k => lerp(
    lerp(lattice(seed, u, v, k), lattice(seed, u + 1, v, k), tx),
    lerp(lattice(seed, u, v + 1, k), lattice(seed, u + 1, v + 1, k), tx), ty);
  return lerp(plane(w), plane(w + 1), tz);
}

function lowerDensity(a, b) {
  const t = Math.max(0, 0.9 - Math.abs(a - b));
  return Math.min(a, b) - t * t / 3.6;
}

function forRect(minX, minY, maxX, maxY, visit) {
  const left = Math.max(0, Math.floor(minX)), top = Math.max(0, Math.floor(minY));
  const right = Math.min(WIDTH - 1, Math.ceil(maxX)), bottom = Math.min(HEIGHT - 1, Math.ceil(maxY));
  for (let y = top; y <= bottom; y++) {
    for (let x = left; x <= right; x++) visit(x, y, indexOf(x, y));
  }
}

function ellipseField(shape, x, y, wobble) {
  const u = (x - shape.x) / shape.rx;
  const v = (y - shape.y) / shape.ry;
  const skew = 0.13 * u * v * (u + v) + 0.08 * (u * u - v * v) * v;
  return u * u + v * v + skew + wobble * 0.13;
}

function makeShapes(seed) {
  const random = stream(seed, 'cone');
  let x = (WIDTH - 1) / 2;
  let y = (HEIGHT - 1) / 2;
  return RADII.map(([rx, ry], i) => {
    x += (random() - 0.5) * (i === 0 ? 2 : 5);
    y += (random() - 0.5) * (i === 0 ? 2 : 5);
    return { x, y, rx, ry };
  });
}

function shapeBetween(shapes, depth) {
  const position = clamp(depth / DEPTH_STEP, 0, shapes.length - 1);
  const index = Math.floor(position);
  const a = shapes[index], b = shapes[Math.min(shapes.length - 1, index + 1)];
  const t = position - index;
  const skirt = depth < 0 ? 1 + depth * 0.012 : 1 - Math.max(0, depth - (shapes.length - 1) * DEPTH_STEP) * 0.028;
  return { x: lerp(a.x, b.x, t), y: lerp(a.y, b.y, t), rx: lerp(a.rx, b.rx, t) * skirt, ry: lerp(a.ry, b.ry, t) * skirt };
}

function markFootprint(inside, shapes, wobble) {
  for (let z = MIN_DEPTH; z <= MAX_DEPTH; z++) {
    const shape = shapeBetween(shapes, z);
    const offset = (z - MIN_DEPTH) * PLANE_SIZE;
    forRect(Math.max(1, shape.x - shape.rx * 1.12), Math.max(1, shape.y - shape.ry * 1.12),
      Math.min(WIDTH - 2, shape.x + shape.rx * 1.12), Math.min(HEIGHT - 2, shape.y + shape.ry * 1.12), (x, y, at) => {
        inside[offset + at] = Number(ellipseField(shape, x, y, wobble[at]) <= 1);
      });
  }
}

function reserveBoundary(inside) {
  const across = new Uint8Array(inside.length);
  const clearance = new Uint8Array(inside.length);
  const boundary = new Uint8Array(inside.length);

  // The exterior frame around each slice lets these passes stop at row and slice edges.
  for (let i = 2; i < inside.length - 2; i++) {
    across[i] = inside[i - 2] & inside[i - 1] & inside[i] & inside[i + 1] & inside[i + 2];
  }
  for (let i = 2 * WIDTH; i < inside.length - 2 * WIDTH; i++) {
    clearance[i] = across[i - 2 * WIDTH] & across[i - WIDTH] & across[i] & across[i + WIDTH] & across[i + 2 * WIDTH];
  }
  // Protect the rim across neighboring depths as well, so sloping walls cannot open diagonally.
  for (let i = 0; i < inside.length; i++) {
    if (!inside[i]) continue;
    boundary[i] = Number(!clearance[i] || (i >= PLANE_SIZE && !clearance[i - PLANE_SIZE]) ||
      (i < inside.length - PLANE_SIZE && !clearance[i + PLANE_SIZE]));
  }
  return boundary;
}

function randomPoint(random, shape, scale = 1) {
  const angle = random() * TAU;
  const radius = Math.sqrt(random()) * scale;
  return rounded(shape.x + Math.cos(angle) * radius * shape.rx, shape.y + Math.sin(angle) * radius * shape.ry);
}

function makeDivePlans(seed, shapes) {
  const start = rounded(shapes[0].x - shapes[0].rx * 0.64, shapes[0].y + shapes[0].ry * 0.37);
  const plans = [];
  for (let i = 0; i < shapes.length - 1; i++) {
    const random = stream(seed, `dive:${i}`);
    const count = i < 3 ? 3 : 2;
    const arrivals = plans[i - 1] ?? [start];
    const selected = [];
    const minSpacing = Math.min(26, shapes[i + 1].rx * 0.73);
    for (let trial = 0; trial < 340 && selected.length < count; trial++) {
      const candidate = randomPoint(random, shapes[i + 1], 0.71);
      const arrivalSpacing = trial < 115 ? minSpacing * 0.71 : minSpacing * 0.30;
      const diveSpacing = trial < 175 ? minSpacing : minSpacing * 0.63;
      if (arrivals.every(other => distance(other, candidate) >= arrivalSpacing) && selected.every(other => distance(other, candidate) >= diveSpacing)) {
        selected.push({ ...candidate, radius: 2.45 + random() * 0.35 });
      }
    }
    while (selected.length < count) {
      const shape = shapes[i + 1];
      const reserved = [...arrivals, ...selected];
      let candidate = null, clearance = -1;
      forRect(shape.x - shape.rx * 0.63, shape.y - shape.ry * 0.63, shape.x + shape.rx * 0.63, shape.y + shape.ry * 0.63, (x, y) => {
        if (((x - shape.x) / shape.rx) ** 2 + ((y - shape.y) / shape.ry) ** 2 > 0.63 ** 2) return;
        const site = point(x, y);
        const score = Math.min(...reserved.map(other => distanceSquared(other, site)));
        if (score <= clearance) return;
        candidate = site;
        clearance = score;
      });
      selected.push({ ...candidate, radius: 2.45 + random() * 0.35 });
    }
    plans.push(selected);
  }
  return { start, plans };
}

function makeBiomeAnchors(seed, shape) {
  const random = stream(seed, 'biome');
  const rotation = (random() - 0.5) * 0.9;
  return [
    [-0.62, 0.17, 0], [-0.16, -0.57, 8], [0.61, 0.13, 9],
    [-0.46, 0.49, 18], [0.24, -0.29, 25], [-0.16, 0.22, 38],
  ].map(([u, v, z]) => {
    const a = Math.cos(rotation), b = Math.sin(rotation);
    return { x: shape.x + (u * a - v * b) * shape.rx + (random() - 0.5) * 12,
      y: shape.y + (u * b + v * a) * shape.ry + (random() - 0.5) * 12,
      z: z + (random() - 0.5) * 5 };
  });
}

// Warping one volume of biome cells lets a region continue through several swim planes.
function makeBiomeField(seed, anchors) {
  return (x, y, z) => {
    if (z >= (RADII.length - 1) * DEPTH_STEP) return BIOMES.length - 1;
    const warpX = noise(seed ^ 0x15d2, x / 43, y / 43, z / 32) * 16;
    const warpY = noise(seed ^ 0x40b7, x / 40, y / 40, z / 34) * 14;
    let best = Infinity, member = 0;
    for (let i = 0; i < anchors.length; i++) {
      const anchor = anchors[i];
      const score = ((x + warpX - anchor.x) / 1.18) ** 2 + (y + warpY - anchor.y) ** 2 + ((z - anchor.z) * 1.68) ** 2;
      if (score < best) {
        best = score;
        member = i;
      }
    }
    return member;
  };
}

function stampEllipse(layer, center, rx, ry, angle = 0, roughness = 1) {
  const cr = Math.cos(angle), sr = Math.sin(angle);
  const reach = Math.max(rx, ry) + 3;
  forRect(center.x - reach, center.y - reach, center.x + reach, center.y + reach, (x, y, at) => {
    if (!layer.inside[at] || layer.boundary[at]) return;
    const u = x - center.x, v = y - center.y;
    const ax = (u * cr + v * sr) / rx, ay = (v * cr - u * sr) / ry;
    const cut = (magnitude(ax, ay) - 1) * Math.min(rx, ry) + layer.erosion[at] * roughness;
    layer.density[at] = lowerDensity(layer.density[at], cut);
  });
}

function stampPassage(layer, a, b, radiusA, radiusB, roughness = 0.82) {
  const dx = b.x - a.x, dy = b.y - a.y;
  const lengthSquared = dx * dx + dy * dy;
  const reach = Math.max(radiusA, radiusB) + 3;
  forRect(Math.min(a.x, b.x) - reach, Math.min(a.y, b.y) - reach,
    Math.max(a.x, b.x) + reach, Math.max(a.y, b.y) + reach, (x, y, at) => {
    if (!layer.inside[at] || layer.boundary[at]) return;
      const t = lengthSquared ? clamp(((x - a.x) * dx + (y - a.y) * dy) / lengthSquared, 0, 1) : 0;
      const cut = magnitude(x - a.x - t * dx, y - a.y - t * dy) - lerp(radiusA, radiusB, t) + layer.erosion[at] * roughness;
      layer.density[at] = lowerDensity(layer.density[at], cut);
    });
}

function waterAt(layer, x, y) {
  if (x < 0 || y < 0 || x >= WIDTH || y >= HEIGHT) return false;
  const cell = indexOf(x, y);
  return !!layer.inside[cell] && layer.density[cell] <= 0;
}

function rockAt(layer, x, y) {
  if (x < 0 || y < 0 || x >= WIDTH || y >= HEIGHT) return false;
  const cell = indexOf(x, y);
  return !!layer.inside[cell] && layer.density[cell] > 0;
}

function marker(layer, kind, label, site, suffix) {
  const x = Math.round(site.x), y = Math.round(site.y);
  return { id: `${layer.index}:${kind}:${suffix}`, kind, label, x, y, z: layer.depth, biome: layer.biome[indexOf(x, y)] };
}

function addLayerGraph(layer, sites, shape, random) {
  const nodes = [...sites];
  const startCount = nodes.length;
  const target = Math.round(shape.rx * shape.ry / 134) + 4;
  const spacing = layer.index <= 2 ? 11 : 9;
  for (let trial = 0; trial < 550 && nodes.length < target; trial++) {
    const candidate = randomPoint(random, shape, 0.87);
    const at = indexOf(candidate.x, candidate.y);
    if (!layer.inside[at] || layer.boundary[at]) continue;
    if (nodes.every(node => distanceSquared(node, candidate) > spacing * spacing)) nodes.push(candidate);
  }

  // The spanning tree keeps every arrival and shaft accessible; short extra edges add loops.
  const edges = [];
  const connected = new Uint8Array(nodes.length);
  const connectedTo = new Int16Array(nodes.length).fill(-1);
  const best = new Float32Array(nodes.length).fill(Infinity);
  best[0] = 0;
  for (let i = 0; i < nodes.length; i++) {
    let next = -1;
    for (let j = 0; j < nodes.length; j++) {
      if (!connected[j] && (next < 0 || best[j] < best[next])) next = j;
    }
    connected[next] = 1;
    if (connectedTo[next] >= 0) edges.push([connectedTo[next], next]);
    for (let j = 0; j < nodes.length; j++) {
      const score = distanceSquared(nodes[next], nodes[j]);
      if (!connected[j] && score < best[j]) {
        best[j] = score;
        connectedTo[j] = next;
      }
    }
  }

  const extra = [];
  for (let a = 0; a < nodes.length; a++) {
    for (let b = a + 1; b < nodes.length; b++) {
      const separation = distance(nodes[a], nodes[b]);
      if (separation < 11 || separation > 32 || connectedTo[a] === b || connectedTo[b] === a) continue;
      const crossesClearing = nodes.some((node, id) => id !== a && id !== b &&
        distance(node, nodes[a]) + distance(node, nodes[b]) < separation + 1.9);
      if (!crossesClearing) extra.push({ a, b, score: separation + random() * 20 });
    }
  }
  extra.sort((a, b) => a.score - b.score);
  const added = extra.slice(0, Math.max(3, Math.round(nodes.length * 0.40)));
  for (const edge of added) edges.push([edge.a, edge.b]);
  const degree = new Uint8Array(nodes.length);
  const passages = [];
  for (const [a, b] of edges) {
    const first = nodes[a], last = nodes[b];
    const span = distance(first, last);
    const dx = last.x - first.x, dy = last.y - first.y;
    const curve = (random() < 0.5 ? -1 : 1) * Math.min(5.5, span * (0.13 + random() * 0.14));
    const p = point(first.x + dx * 0.30 - dy / span * curve, first.y + dy * 0.30 + dx / span * curve);
    const q = point(first.x + dx * 0.65 - dy / span * curve * 0.7, first.y + dy * 0.65 + dx / span * curve * 0.7);
    const radius = 1.75 + random() * 1.06;
    stampPassage(layer, first, p, radius + 0.65, radius + 0.25);
    stampPassage(layer, p, q, radius + 0.25, radius);
    stampPassage(layer, q, last, radius, radius + 0.65);
    const axis = point(dx / span, dy / span);
    passages.push({ center: rounded((p.x + q.x) / 2, (p.y + q.y) / 2), axis });
    passages.push({ center: rounded(p.x, p.y), axis });
    passages.push({ center: rounded(q.x, q.y), axis });
    degree[a]++;
    degree[b]++;
  }
  const clearings = [];
  for (let i = 0; i < nodes.length; i++) {
    const site = nodes[i];
    const chamber = (i < startCount || random() < 0.5) ? 4.1 + random() * 4.9 : 2.5 + random() * 2.0;
    stampEllipse(layer, site, chamber, chamber * (0.70 + random() * 0.35), random() * TAU);
    if (chamber >= 5.3) clearings.push(site);
  }
  layer.routeLoops = added.length;
  layer.deadEnds = [...degree].filter(count => count === 1).length;
  layer.clearings = clearings.length;
  return passages;
}

function shoreCandidates(layer, random) {
  const candidates = [];
  const { minX, minY, maxX, maxY } = layer.bounds;
  forRect(minX + 3, minY + 3, maxX - 3, maxY - 3, (x, y, at) => {
    if (layer.density[at] > 0 || !layer.inside[at] || !NEIGHBORS.some(([dx, dy]) => rockAt(layer, x + dx, y + dy))) return;
    candidates.push({ x, y, order: random() });
  });
  return candidates.sort((a, b) => a.order - b.order);
}

function across(site, direction, forward, sideways = 0) {
  return rounded(site.x + direction.x * forward - direction.y * sideways, site.y + direction.y * forward + direction.x * sideways);
}

function rockAtSite(layer, site) {
  return rockAt(layer, site.x, site.y);
}

function* findAlcoves(layer, candidates, reserved, kind, compact) {
  const isShop = kind === 'shop';
  const depth = isShop ? (compact ? 5.3 : 7) : 2.35;
  const radius = isShop ? (compact ? 2.58 : 3.1) : 2.25;
  for (const mouth of candidates) {
    if (reserved.some(other => distance(mouth, other) < (isShop && !compact ? 10 : 7))) continue;
    for (const [dx, dy] of DIRECTIONS) {
      const norm = Math.hypot(dx, dy);
      const direction = point(dx / norm, dy / norm);
      const throat = across(mouth, direction, 1.4);
      const inside = across(mouth, direction, depth);
      const front = across(mouth, direction, -1.6);
      const support = across(mouth, direction, depth + radius + 1.0);
      if (!waterAt(layer, mouth.x, mouth.y) || !waterAt(layer, front.x, front.y) ||
          !rockAtSite(layer, throat) || !rockAtSite(layer, inside) || !rockAtSite(layer, support)) continue;

      const walls = [];
      const side = isShop && !compact ? 4.35 : 3.60;
      for (const forward of isShop ? [depth * 0.46, depth * 0.85, depth * 1.17] : [2.4]) {
        walls.push(across(mouth, direction, forward, -side), across(mouth, direction, forward, side));
      }
      walls.push(support);
      if (!walls.every(site => rockAtSite(layer, site))) continue;
      if (isShop && ![0.5, 0.71, 0.93, 1.21].every(t => rockAtSite(layer, across(mouth, direction, depth * t)))) continue;
      if (reserved.some(other => distance(inside, other) < (isShop && !compact ? 8 : 6))) continue;
      yield { x: inside.x, y: inside.y, mouth: point(mouth.x, mouth.y), direction, radius, depth, support, walls };
    }
  }
}

function addPoi(layer, candidates, reserved, random, kind, suffix) {
  for (const compact of kind === 'shop' ? [false, true] : [false]) {
    for (const found of findAlcoves(layer, candidates, reserved, kind, compact)) {
      const poi = carvePoi(layer, found, random, kind, suffix);
      if (!poi) continue;
      layer.pois.push(poi);
      reserved.push(poi, poi.mouth);
      return;
    }
  }
}

function layerDensityAt(layer, x, y) {
  const left = Math.floor(x), top = Math.floor(y);
  return lerp(lerp(layer.density[indexOf(left, top)], layer.density[indexOf(left + 1, top)], x - left),
    lerp(layer.density[indexOf(left, top + 1)], layer.density[indexOf(left + 1, top + 1)], x - left), y - top);
}

function clearCenterline(layer, centerline) {
  return centerline.slice(1).every((b, i) => {
    const a = centerline[i];
    const steps = Math.ceil(distance(a, b) * 4);
    for (let step = 0; step <= steps; step++) {
      const t = steps ? step / steps : 0;
      if (layerDensityAt(layer, lerp(a.x, b.x, t), lerp(a.y, b.y, t)) > -0.06) return false;
    }
    return true;
  });
}

function carvePoi(layer, found, random, kind, suffix) {
  const { mouth, direction, radius, depth } = found;
  const angle = Math.atan2(direction.y, direction.x);
  const site = point(found.x, found.y);
  const bend = random() < 0.5 ? -1 : 1;
  const isShop = kind === 'shop';
  const centerline = [mouth];
  // A candidate can be rejected without affecting the shoreline or any earlier host rock.
  const snapshot = [];
  forRect(Math.min(site.x, mouth.x) - 7, Math.min(site.y, mouth.y) - 7,
    Math.max(site.x, mouth.x) + 7, Math.max(site.y, mouth.y) + 7,
    (x, y, at) => snapshot.push([at, layer.density[at]]));
  if (isShop) {
    const knee = across(mouth, direction, depth * 0.5, bend * 0.55);
    centerline.push(knee);
    stampPassage(layer, mouth, knee, 1.60, 1.48, 0.46);
    stampPassage(layer, knee, site, 1.48, 1.85, 0.46);
    stampEllipse(layer, site, radius + 0.52, radius, angle + bend * 0.32, 0.78);
  } else {
    stampPassage(layer, mouth, site, 1.34, 1.27, 0.38);
    stampEllipse(layer, site, radius * 0.89, radius * 1.11, angle + 0.16, 0.55);
  }
  centerline.push(site);
  const walls = [...found.walls, ...layer.pois.flatMap(existing => existing.cut.walls)];
  if (!clearCenterline(layer, centerline) || !walls.every(wall => rockAtSite(layer, wall)) ||
      !flood(layer, mouth).connected[indexOf(site.x, site.y)]) {
    for (const [at, density] of snapshot) layer.density[at] = density;
    return null;
  }
  return { ...marker(layer, kind, isShop ? 'Rock-cut shop' : 'Shelf clam', site, suffix),
    mouth, direction, radius, clearance: isShop ? 1.35 : 1.2,
    cut: { depth, centerline, support: found.support, walls: found.walls, style: isShop ? 'curved chamber' : 'tidal shelf', roof: isShop, ledge: !isShop },
    rule: { originallyRock: true, reachedFromWater: true, retainedHostRock: true } };
}

function addPlaces(layer, sites, random) {
  const reserved = [...sites];
  const candidates = shoreCandidates(layer, random);
  addPoi(layer, candidates, reserved, random, 'shop', 0);
  const clams = layer.index < 3 ? 2 : 1;
  for (let i = 0; i < clams; i++) addPoi(layer, candidates, reserved, random, 'clam', i);

  for (const kind of ['cache', 'shrine', 'biome-poi']) {
    const seen = new Set();
    let count = 0;
    const target = kind === 'cache' ? (layer.index < 3 ? 2 : 1) : kind === 'biome-poi' ? 2 : 1;
    for (const candidate of candidates) {
      const member = layer.biome[indexOf(candidate.x, candidate.y)];
      if (!waterAt(layer, candidate.x, candidate.y) || distance(candidate, layer.start) < 11 ||
          reserved.some(other => distance(other, candidate) < 7)) continue;
      if (kind === 'shrine' && member < 2) continue;
      if (kind === 'biome-poi' && seen.has(member)) continue;
      const label = kind === 'cache' ? 'Shell cache' : kind === 'shrine' ? 'Forgotten shrine' : BIOMES[member].poi;
      layer.pois.push(marker(layer, kind, label, candidate, count));
      reserved.push(candidate);
      seen.add(member);
      if (++count === target) break;
    }
  }
}

function chooseArches(layer, passages, sites, random) {
  const target = layer.index < 3 ? 4 : 3;
  const candidates = passages.map(passage => ({ ...passage, order: random() })).sort((a, b) => a.order - b.order);
  for (const { center, axis } of candidates) {
    if (!waterAt(layer, center.x, center.y) || [...sites, ...layer.pois].some(other => distance(center, other) < 5.5) ||
        layer.arches.some(other => distance(center, other) < 7)) continue;
    const normal = point(-axis.y, axis.x);
    const supports = [];
    for (const sign of [-1, 1]) {
      for (let span = 2.2; span <= 6.0; span += 0.6) {
        const side = across(center, normal, span * sign);
        if (rockAtSite(layer, side)) {
          supports.push(side);
          break;
        }
      }
    }
    if (supports.length < 2) continue;
    layer.arches.push({ ...marker(layer, 'arch', 'Stone arch', center, layer.arches.length), supports, span: distance(...supports) });
    if (layer.arches.length === target) break;
  }
}

function flood(layer, start) {
  const connected = new Uint8Array(PLANE_SIZE);
  const queue = new Int32Array(PLANE_SIZE);
  const source = indexOf(start.x, start.y);
  if (!waterAt(layer, start.x, start.y)) return { connected, count: 0 };
  connected[source] = 1;
  queue[0] = source;
  let count = 1;
  for (let head = 0; head < count; head++) {
    const cell = queue[head];
    const x = cell % WIDTH;
    const east = x < WIDTH - 1 ? cell + 1 : -1;
    const west = x > 0 ? cell - 1 : -1;
    for (const next of [east, west, cell - WIDTH, cell + WIDTH]) {
      if (next < 0 || next >= PLANE_SIZE || connected[next] || !layer.inside[next] || layer.density[next] > 0) continue;
      connected[next] = 1;
      queue[count++] = next;
    }
  }
  return { connected, count };
}

function nearestRock(layer) {
  const toRock = new Uint16Array(PLANE_SIZE);
  toRock.fill(1000);
  for (let i = 0; i < PLANE_SIZE; i++) {
    if (layer.inside[i] && layer.density[i] > 0) toRock[i] = 0;
    else {
      if (i % WIDTH > 0) toRock[i] = Math.min(toRock[i], toRock[i - 1] + 1);
      if (i >= WIDTH) toRock[i] = Math.min(toRock[i], toRock[i - WIDTH] + 1);
    }
  }
  for (let i = PLANE_SIZE - 1; i >= 0; i--) {
    if (i % WIDTH < WIDTH - 1) toRock[i] = Math.min(toRock[i], toRock[i + 1] + 1);
    if (i < PLANE_SIZE - WIDTH) toRock[i] = Math.min(toRock[i], toRock[i + WIDTH] + 1);
  }
  return toRock;
}

function controlOpenWater(layer, protectedSites, maximum, random) {
  // The two-pass distance transform detects only the chambers that need another rock feature.
  const columns = [];
  let toRock = nearestRock(layer);
  for (let pass = 0; pass < 30; pass++) {
    let worst = maximum;
    let hole = null;
    for (let i = 0; i < PLANE_SIZE; i++) {
      if (!layer.inside[i] || layer.density[i] > 0 || toRock[i] <= worst) continue;
      hole = point(i % WIDTH, Math.floor(i / WIDTH));
      worst = toRock[i];
    }
    if (!hole) break;

    let center = null, bestScore = -Infinity;
    forRect(hole.x - 4, hole.y - 4, hole.x + 4, hole.y + 4, (x, y, at) => {
      const site = point(x, y);
      const offset = distance(hole, site);
      if (offset > 4 || toRock[at] < 5 || !waterAt(layer, x, y)) return;
      const clearance = Math.min(12, ...protectedSites.map(other => distance(site, other) - (other.radius ? 0.38 : 0)));
      if (clearance < 2.95) return;
      const score = toRock[at] + Math.min(clearance, 5) * 0.28 - offset * 1.22;
      if (score <= bestScore) return;
      center = { ...site, clearance, waterClearance: toRock[at] };
      bestScore = score;
    });
    if (!center) break;
    const radius = Math.min(1.48 + random() * 1.12, center.clearance - 1.75, center.waterClearance * 0.40);
    forRect(center.x - radius - 1, center.y - radius - 1, center.x + radius + 1, center.y + radius + 1, (x, y, at) => {
      if (!layer.inside[at]) return;
      const rock = radius - magnitude(x - center.x, y - center.y) + layer.erosion[at] * 0.37;
      layer.density[at] = Math.max(layer.density[at], rock);
    });
    columns.push({ ...center, radius });
    toRock = nearestRock(layer);
  }
  return { toRock, columns };
}

function closeIsolatedWater(layer, reachable) {
  let removed = 0;
  for (let at = 0; at < PLANE_SIZE; at++) {
    if (layer.inside[at] && !reachable[at] && layer.density[at] <= 0) {
      layer.density[at] = 0.68 - layer.density[at] * 0.17;
      removed++;
    }
  }
  return removed;
}

function addLife(layer, random, toRock) {
  const sites = [];
  const area = layer.metrics.openCells;
  for (let at = 0; at < PLANE_SIZE; at++) {
    if (layer.open[at]) sites.push({ x: at % WIDTH, y: Math.floor(at / WIDTH), order: random(), edge: toRock[at] });
  }
  sites.sort((a, b) => a.order - b.order);
  const reserved = [...layer.pois, ...layer.entries, ...layer.dives];
  const groups = [
    { kind: 'lumen', rate: 118, spacing: 4, limit: 6 },
    { kind: 'bubble', rate: 245, spacing: 6, limit: 4 },
    { kind: 'mob', rate: 156, spacing: 9, limit: 4 },
    { kind: 'fauna', rate: 210, spacing: 7, limit: 3 },
    { kind: 'flora', rate: 68, spacing: 3.8, edge: 2, limit: 8 },
    { kind: 'decoration', rate: 61, spacing: 3.3, edge: 2, limit: 8 },
  ];
  for (const { kind, rate, spacing, edge, limit } of groups) {
    const chosen = [];
    const target = Math.max(limit, Math.round(area / rate));
    for (const site of sites) {
      if (edge && site.edge > edge) continue;
      if (kind === 'mob' && distance(site, layer.start) < 12) continue;
      if (reserved.some(other => distanceSquared(site, other) < (kind === 'mob' ? 6 : 3) ** 2) ||
          chosen.some(other => distanceSquared(site, other) < spacing ** 2)) continue;
      const biome = BIOMES[layer.biome[indexOf(site.x, site.y)]];
      const label = kind === 'lumen' ? 'Lumen' : kind === 'bubble' ? 'Air bubble' : biome[kind];
      layer.entities.push({ ...marker(layer, kind, label, site, chosen.length), phase: random() * TAU });
      chosen.push(site);
      if (chosen.length >= target) break;
    }
    reserved.push(...chosen);
  }
}

function makeLayer(seed, shape, index, entries, dives, surfaceStart, biomeAt, volume) {
  const depth = index * DEPTH_STEP;
  const offset = (depth - MIN_DEPTH) * PLANE_SIZE;
  const isBoss = index === RADII.length - 1;
  const slice = data => data.subarray(offset, offset + PLANE_SIZE);
  const layer = { index, depth, name: LAYER_NAMES[index], center: point(shape.x, shape.y),
    density: slice(volume.field), inside: slice(volume.inside), boundary: slice(volume.boundary),
    biome: new Uint8Array(PLANE_SIZE), erosion: new Float32Array(PLANE_SIZE), entries: [], dives: [], pois: [], entities: [], arches: [],
    bounds: { minX: WIDTH - 1, maxX: 0, minY: HEIGHT - 1, maxY: 0 }, routeLoops: 0, deadEnds: 0, clearings: 0 };
  let area = 0;
  forRect(shape.x - shape.rx * 1.12, shape.y - shape.ry * 1.12, shape.x + shape.rx * 1.12, shape.y + shape.ry * 1.12, (x, y, at) => {
    if (!layer.inside[at]) return;
    const broad = noise(seed ^ 0x6bb2, x / 15, y / 15, depth / 17);
    const grain = noise(seed ^ 0x47f3, x / 4.5, y / 4.5, depth / 8);
    layer.erosion[at] = broad * 1.05 + grain * 0.78;
    layer.density[at] = 3.35 + broad * 1.25 + grain * 0.59;
    layer.biome[at] = biomeAt(x, y, depth);
    layer.bounds.minX = Math.min(layer.bounds.minX, x);
    layer.bounds.maxX = Math.max(layer.bounds.maxX, x);
    layer.bounds.minY = Math.min(layer.bounds.minY, y);
    layer.bounds.maxY = Math.max(layer.bounds.maxY, y);
    area++;
  });

  layer.entries = entries.map((site, i) => ({ ...marker(layer, 'entry', `Arrival ${i + 1}`, site, i), sourceLayer: index - 1 }));
  layer.start = layer.entries[0] ?? marker(layer, 'start', 'Clementine', surfaceStart, 0);
  layer.dives = dives.map((site, i) => ({ ...marker(layer, 'dive', `Dive ${String.fromCharCode(65 + i)}`, site, i),
    radius: site.radius, targetLayer: index + 1, targetX: site.x, targetY: site.y }));
  const sites = [...entries, ...dives];
  if (!entries.length) sites.unshift(surfaceStart);

  let passages = [];
  const terrainRandom = stream(seed, `terrain:${index}`);
  if (isBoss) {
    const boss = rounded(shape.x + 0.9, shape.y - 0.7);
    stampEllipse(layer, boss, shape.rx * 0.87, shape.ry * 0.86, 0.05, 2.1);
    stampEllipse(layer, point(boss.x - 3, boss.y + 3), shape.rx * 0.67, shape.ry * 0.79, 0.22, 1.45);
    layer.pois.push(marker(layer, 'boss', 'Bedrock Leviathan', boss, 0));
    layer.clearings = 1;
  } else {
    passages = addLayerGraph(layer, sites, shape, terrainRandom);
  }

  for (const site of [...entries, ...dives]) stampEllipse(layer, site, site.radius + 1.0, site.radius + 0.85, 0, 0.42);
  const before = flood(layer, layer.start);
  closeIsolatedWater(layer, before.connected);
  if (!isBoss) addPlaces(layer, sites, stream(seed, `poi:${index}`));

  const rockLimit = isBoss ? 7 : 8;
  const protectedSites = [...sites, ...layer.pois, ...layer.pois.flatMap(poi => poi.cut?.centerline ?? [])];
  const coverage = controlOpenWater(layer, protectedSites, rockLimit, terrainRandom);
  const after = flood(layer, layer.start);
  const toRock = closeIsolatedWater(layer, after.connected) ? nearestRock(layer) : coverage.toRock;
  layer.open = after.connected;
  if (!isBoss) chooseArches(layer, passages, sites, terrainRandom);
  layer.columns = coverage.columns;

  let openCells = 0, maxRockDistance = 0;
  for (let at = 0; at < PLANE_SIZE; at++) {
    if (layer.inside[at] && layer.density[at] <= 0) {
      openCells++;
      maxRockDistance = Math.max(maxRockDistance, toRock[at]);
    }
  }
  const frame = isBoss ? { width: 24, height: 17 } : { width: 32, height: 21 };
  const poiChecks = layer.pois.map(poi => ({ id: poi.id, kind: poi.kind,
    reachable: !!layer.open[indexOf(poi.x, poi.y)],
    rulesMet: !poi.cut || (clearCenterline(layer, poi.cut.centerline) && poi.cut.walls.every(site => rockAtSite(layer, site))) }));
  for (const poi of layer.pois) {
    if (poi.rule) poi.rule.retainedHostRock = poi.cut.walls.every(site => rockAtSite(layer, site));
  }
  layer.metrics = { area, openCells, rockCells: area - openCells, waterRatio: openCells / area,
    components: openCells === after.count ? 1 : 2, reachableWater: after.count, maxRockDistance, rockLimit,
    viewportHasRock: maxRockDistance <= rockLimit, screenAreaEquivalent: openCells / (frame.width * frame.height), frame,
    routeLoops: layer.routeLoops, deadEnds: layer.deadEnds, chambers: layer.clearings, arches: layer.arches.length,
    poiChecks };
  if (!isBoss) addLife(layer, stream(seed, `life:${index}`), toRock);
  delete layer.erosion;
  return layer;
}

function carveShaft({ field, inside, boundary }, z, site, seed) {
  const radius = site.radius - 0.35 + noise(seed, site.x / 12, site.y / 12, z / 2.8) * 0.39;
  const offset = (z - MIN_DEPTH) * PLANE_SIZE;
  forRect(site.x - radius - 1, site.y - radius - 1, site.x + radius + 1, site.y + radius + 1, (x, y, at) => {
    if (!inside[offset + at] || boundary[offset + at]) return;
    const cut = magnitude(x - site.x, y - site.y) - radius;
    field[offset + at] = lowerDensity(field[offset + at], cut);
  });
}

function raiseRock(field, inside, z, center, rx, ry, height, angle = 0) {
  const offset = (z - MIN_DEPTH) * PLANE_SIZE;
  const cr = Math.cos(angle), sr = Math.sin(angle);
  const reach = Math.max(rx, ry);
  forRect(center.x - reach, center.y - reach, center.x + reach, center.y + reach, (x, y, at) => {
    const global = offset + at;
    if (!inside[global]) return;
    const u = x - center.x, v = y - center.y;
    const radial = magnitude((u * cr + v * sr) / rx, (v * cr - u * sr) / ry);
    if (radial < 1) field[global] = Math.max(field[global], (1 - radial) * 1.9 - height);
  });
}

function buildVolume(seed, shapes, layers, plans, wobble, volume) {
  const { field, inside, boundary } = volume;
  // Each walkable plane already views its exact slice in the shared array. Fill the samples between it and its neighbors.
  for (let z = MIN_DEPTH; z <= MAX_DEPTH; z++) {
    const layerLocation = z / DEPTH_STEP;
    if (Number.isInteger(layerLocation) && layerLocation >= 0 && layerLocation < layers.length) continue;
    const lower = clamp(Math.floor(layerLocation), 0, layers.length - 1);
    const upper = Math.min(lower + 1, layers.length - 1);
    const mix = ease(clamp(layerLocation - lower, 0, 1));
    const stratum = Math.sin(mix * Math.PI);
    const a = layers[lower].density, b = layers[upper].density;
    const shape = shapeBetween(shapes, z);
    const offset = (z - MIN_DEPTH) * PLANE_SIZE;
    forRect(shape.x - shape.rx * 1.12, shape.y - shape.ry * 1.12, shape.x + shape.rx * 1.12, shape.y + shape.ry * 1.12, (x, y, at) => {
      const sample = offset + at;
      if (!inside[sample]) return;
      const sourceA = layers[lower].inside[at] ? a[at] : 2.7;
      const sourceB = layers[upper].inside[at] ? b[at] : 2.7;
      const seamVariation = (wobble[at] * 1.18 + lattice(seed, x >> 3, y >> 3, z) * 0.1) * stratum;
      let density = lerp(sourceA, sourceB, mix) + seamVariation + stratum * (0.96 + wobble[at] * 0.46);
      if (z < 0) density -= Math.abs(z) * (0.62 + wobble[at] * 0.28);
      if (z > layers.at(-1).depth) density += (z - layers.at(-1).depth) * 0.86;
      field[sample] = boundary[sample] || z === MIN_DEPTH || z === MAX_DEPTH ? Math.max(2.2, density) : density;
    });
  }

  for (const layer of layers) {
    for (const arch of layer.arches) {
      const [a, b] = arch.supports;
      const angle = Math.atan2(b.y - a.y, b.x - a.x);
      const midpoint = point((a.x + b.x) / 2, (a.y + b.y) / 2);
      raiseRock(field, inside, layer.depth - 2, midpoint, arch.span / 2 + 1.4, 2.3, 0.13, angle);
      raiseRock(field, inside, layer.depth - 3, midpoint, arch.span / 2 + 0.75, 1.65, 0.48, angle);
      for (const support of arch.supports) raiseRock(field, inside, layer.depth - 1, support, 2.0, 2.0, 0.22);
    }
    for (const poi of layer.pois) {
      if (poi.kind === 'shop') {
        const direction = Math.atan2(poi.direction.y, poi.direction.x);
        const ceiling = across(poi, poi.direction, -0.55);
        raiseRock(field, inside, layer.depth - 2, ceiling, 4.9, 3.8, 0.17, direction + 0.15);
        raiseRock(field, inside, layer.depth - 3, ceiling, 4.15, 3.1, 0.34, direction - 0.25);
      }
      if (poi.kind === 'clam') {
        const direction = Math.atan2(poi.direction.y, poi.direction.x);
        const ledge = across(poi, poi.direction, 0.32);
        raiseRock(field, inside, layer.depth + 1, ledge, 2.2, 2.6, 0.16, direction);
        raiseRock(field, inside, layer.depth + 2, ledge, 2.35, 2.75, 0.05, direction - 0.25);
      }
    }
  }

  for (let layer = 0; layer < plans.length; layer++) {
    for (const dive of plans[layer]) {
      for (let z = layer * DEPTH_STEP + 1; z < (layer + 1) * DEPTH_STEP; z++) carveShaft(volume, z, dive, seed);
    }
  }
}

function trilinear(run, data, x, y, z, fallback) {
  if (x < 0 || y < 0 || x > run.width - 1 || y > run.height - 1 || z < run.minDepth || z > run.maxDepth) return fallback;
  const x0 = Math.floor(x), y0 = Math.floor(y), z0 = Math.floor(z);
  const x1 = Math.min(x0 + 1, run.width - 1), y1 = Math.min(y0 + 1, run.height - 1), z1 = Math.min(z0 + 1, run.maxDepth);
  const tx = x - x0, ty = y - y0;
  const slice = d => {
    const base = (d - run.minDepth) * run.height * run.width;
    return lerp(
      lerp(data[base + y0 * run.width + x0], data[base + y0 * run.width + x1], tx),
      lerp(data[base + y1 * run.width + x0], data[base + y1 * run.width + x1], tx), ty);
  };
  return lerp(slice(z0), slice(z1), z - z0);
}

export function attachSampling(run) {
  run.densitySlice = z => {
    if (!Number.isInteger(z) || z < run.minDepth || z > run.maxDepth) return null;
    const size = run.width * run.height;
    const offset = (z - run.minDepth) * size;
    return run.field.subarray(offset, offset + size);
  };
  run.sampleRock = (x, y, depth) => trilinear(run, run.field, x, y, depth, -3);
  run.sampleInside = (x, y, depth) => trilinear(run, run.inside, x, y, depth, 0);
  run.sampleBiome = makeBiomeField(hashString(run.seed), run.biomeAnchors);
  return run;
}

function getMetrics(run, beganAt) {
  const links = run.layers.flatMap(layer => layer.dives);
  const allDivesClear = links.every(dive => {
    for (let z = dive.z; z <= dive.z + DEPTH_STEP; z += 0.5) {
      if (![[0, 0], ...NEIGHBORS].every(([x, y]) => run.sampleInside(dive.x + x, dive.y + y, z) > 0.5 && run.sampleRock(dive.x + x, dive.y + y, z) <= 0)) return false;
    }
    return true;
  });
  const allWaterConnected = run.layers.every(layer => layer.metrics.components === 1 && layer.metrics.reachableWater > 0);
  const reachableBoss = allDivesClear && run.layers.every(layer => [...layer.dives, ...layer.entries, ...layer.pois.filter(poi => poi.kind === 'boss')]
    .every(site => layer.open[indexOf(site.x, site.y)])) && run.layers.slice(0, -1).every(layer => layer.dives.length >= 2);
  const arena = run.layers.at(-1);
  let fingerprint = hashString(run.seed);
  const volumeWords = new Uint32Array(run.field.buffer);
  const lastSlice = run.field.length - PLANE_SIZE;
  let boundaryClosed = true;
  for (let i = 0; i < volumeWords.length; i++) {
    fingerprint = Math.imul(fingerprint ^ volumeWords[i], 16777619);
    if (run.inside[i] && (run.boundary[i] || i < PLANE_SIZE || i >= lastSlice) && run.field[i] <= 0) boundaryClosed = false;
  }
  for (const layer of run.layers) {
    for (const site of [...layer.pois, ...layer.entities, ...layer.dives]) fingerprint = Math.imul(fingerprint ^ hashString(`${site.kind}:${site.x}:${site.y}`), 16777619);
  }
  return { generatedMs: performance.now() - beganAt, hash: (fingerprint >>> 0).toString(16).padStart(8, '0'),
    reachableBoss, allWaterConnected, boundaryClosed, seamsMatch: run.layers.every(layer => run.densitySlice(layer.depth).byteOffset === layer.density.byteOffset && layer.density.buffer === run.field.buffer),
    diveLinks: links.length, allDivesClear, allViewsHaveRock: run.layers.every(layer => layer.metrics.viewportHasRock),
    areaShrinks: run.layers.every((layer, i) => !i || layer.metrics.area < run.layers[i - 1].metrics.area),
    bossOnly: arena.pois.length === 1 && arena.pois[0].kind === 'boss' && arena.entities.length === 0 && arena.dives.length === 0,
    allPoiRules: run.layers.every(layer => layer.metrics.poiChecks.every(check => check.reachable && check.rulesMet)),
    bossScreenArea: arena.metrics.screenAreaEquivalent };
}

export function generateRun(inputSeed) {
  const beganAt = performance.now();
  const seed = String(inputSeed ?? '').trim() || 'LANTERN-07';
  const key = hashString(seed);
  const shapes = makeShapes(key);
  const { start, plans } = makeDivePlans(key, shapes);
  const depthSamples = MAX_DEPTH - MIN_DEPTH + 1;
  const field = new Float32Array(depthSamples * PLANE_SIZE).fill(-3);
  const inside = new Uint8Array(field.length);
  const wobble = new Float32Array(PLANE_SIZE);
  forRect(0, 0, WIDTH - 1, HEIGHT - 1, (x, y, at) => {
    wobble[at] = noise(key ^ 0x4ab7, x / 16, y / 16, 0) * 0.78 + noise(key ^ 0x90b3, x / 5.9, y / 5.9, 1) * 0.25;
  });
  markFootprint(inside, shapes, wobble);
  const volume = { field, inside, boundary: reserveBoundary(inside) };
  const biomeAnchors = makeBiomeAnchors(key, shapes[0]);
  const biomeAt = makeBiomeField(key, biomeAnchors);
  const layers = shapes.map((shape, i) => makeLayer(key, shape, i, plans[i - 1] ?? [], plans[i] ?? [], start, biomeAt, volume));
  buildVolume(key, shapes, layers, plans, wobble, volume);
  const run = attachSampling({ seed, width: WIDTH, height: HEIGHT, depthStep: DEPTH_STEP, minDepth: MIN_DEPTH,
    maxDepth: MAX_DEPTH, depthSamples, ...volume, layers, biomes: BIOMES, biomeAnchors });
  run.metrics = getMetrics(run, beganAt);
  return run;
}
