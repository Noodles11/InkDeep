import assert from 'node:assert/strict';
import { createHash } from 'node:crypto';
import { parseArgs } from 'node:util';
import { generateRun } from './src/generator.js';
import { occlusionWeight } from './src/viewer.js';

const camera = {
  regularMinimumRadius: 9.2,
  bossMinimumRadius: 7.82,
  bossHeight: 17,
  bossWidth: 24,
};
const gridAllowance = Math.SQRT1_2;
const compass = [[-1, 0], [1, 0], [0, -1], [0, 1]];
const sampleAngles = Array.from({ length: 8 }, (_, i) => i * Math.PI / 4);

function cellAt(run, x, y) {
  return Math.round(y) * run.width + Math.round(x);
}

function fingerprint(run) {
  const hash = createHash('sha256');
  hash.update(run.field);
  hash.update(run.inside);
  for (const layer of run.layers) {
    hash.update(layer.open);
    hash.update(layer.biome);
    hash.update(JSON.stringify([layer.start, layer.entries, layer.dives, layer.pois, layer.entities, layer.arches]));
  }
  return hash.digest('hex');
}

function floodWater(run, layer) {
  const start = cellAt(run, layer.start.x, layer.start.y);
  assert.ok(layer.open[start], 'initial spawn is in navigable water');
  const visited = new Uint8Array(layer.open.length);
  const queue = new Int32Array(layer.open.length);
  visited[start] = 1;
  queue[0] = start;
  let tail = 1;
  for (let head = 0; head < tail; head++) {
    const pos = queue[head];
    const x = pos % run.width;
    const y = Math.floor(pos / run.width);
    for (const [dx, dy] of compass) {
      const nx = x + dx;
      const ny = y + dy;
      if (nx < 0 || nx >= run.width || ny < 0 || ny >= run.height) continue;
      const next = ny * run.width + nx;
      if (visited[next] || !layer.open[next]) continue;
      visited[next] = 1;
      queue[tail++] = next;
    }
  }
  return { visited, count: tail };
}

function rockOffsets(radius) {
  const offsets = [];
  const min = -Math.ceil(radius);
  const max = Math.ceil(radius);
  for (let dy = min; dy <= max; dy++) {
    for (let dx = min; dx <= max; dx++) {
      const distance2 = dx * dx + dy * dy;
      if (distance2 <= radius * radius) offsets.push({ dx, dy, distance2 });
    }
  }
  return offsets.sort((a, b) => a.distance2 - b.distance2);
}

const regularOffsets = rockOffsets(camera.regularMinimumRadius - gridAllowance);
const bossOffsets = rockOffsets(camera.bossMinimumRadius - gridAllowance);

function nearestRockDistance(run, layer, x, y, offsets) {
  for (const { dx, dy, distance2 } of offsets) {
    const nx = x + dx;
    const ny = y + dy;
    if (nx < 0 || nx >= run.width || ny < 0 || ny >= run.height) continue;
    const idx = ny * run.width + nx;
    if (layer.inside[idx] && layer.density[idx] > 0) return Math.sqrt(distance2);
  }
  return Infinity;
}

function verifySlice(run, layer, isBoss) {
  const { visited, count } = floodWater(run, layer);
  const exportedSlice = run.densitySlice(layer.depth);
  assert.equal(layer.density.buffer, run.field.buffer, 'plane reads from the shared volume');
  assert.equal(layer.density.byteOffset, exportedSlice.byteOffset, 'plane and volume use an identical slice');
  const offsets = isBoss ? bossOffsets : regularOffsets;
  let area = 0;
  let water = 0;
  let open = 0;
  let solid = 0;
  let farthestRock = 0;
  for (let index = 0; index < layer.open.length; index++) {
    if (layer.inside[index]) area++;
    if (layer.inside[index] && layer.density[index] > 0) solid++;
    if (layer.inside[index] && layer.density[index] <= 0) water++;
    if (!layer.open[index]) continue;
    open++;
    const x = index % run.width;
    const y = Math.floor(index / run.width);
    assert.ok(layer.inside[index] && layer.density[index] <= 0, `water mask agrees with volume at (${x}, ${y})`);
    const distance = nearestRockDistance(run, layer, x, y, offsets);
    assert.ok(Number.isFinite(distance), `depth ${layer.index + 1} gameplay view at (${x}, ${y}) includes a rock sample`);
    farthestRock = Math.max(farthestRock, distance);
  }
  assert.equal(count, open, 'every navigable water cell is reachable');
  assert.equal(count, water, 'no isolated pockets of water on the swim plane');
  assert.ok(solid > 0 && open > 0, 'each plane contains rock and water');
  return { area, open, visited, farthestRock };
}

function verifyMarker(run, layer, shape, marker) {
  assert.ok(marker.x >= 0 && marker.x < run.width && marker.y >= 0 && marker.y < run.height, 'marker lies within the grid');
  const pos = cellAt(run, marker.x, marker.y);
  assert.ok(shape.visited[pos], `${marker.label ?? marker.kind} is reachable from the layer spawn`);
  assert.ok(run.sampleRock(marker.x, marker.y, layer.depth) <= 0, `${marker.label ?? marker.kind} sits in water`);
}

function verifyDive(run, layer, shape, dive) {
  verifyMarker(run, layer, shape, dive);
  const target = run.layers[dive.targetLayer];
  assert.equal(target.index, layer.index + 1, 'a dive leads to the next layer');
  assert.equal(dive.x, dive.targetX, 'dive exit lines up vertically on the x axis');
  assert.equal(dive.y, dive.targetY, 'dive exit lines up vertically on the y axis');
  assert.ok(target.open[cellAt(run, dive.targetX, dive.targetY)], 'dive lands in swim space');
  assert.ok(target.entries.some(entry => entry.x === dive.targetX && entry.y === dive.targetY), 'dive exit appears among lower entry points');

  for (let depth = layer.depth; depth <= target.depth; depth += 0.25) {
    assert.ok(run.sampleInside(dive.x, dive.y, depth) > 0.5, `dive stays within the run at depth ${depth}`);
    assert.ok(run.sampleRock(dive.x, dive.y, depth) <= 0, `dive center has water at depth ${depth}`);
    const clearance = Math.min(dive.radius / 2, 1);
    for (const angle of sampleAngles) {
      const x = dive.x + Math.cos(angle) * clearance;
      const y = dive.y + Math.sin(angle) * clearance;
      assert.ok(run.sampleRock(x, y, depth) <= 0, `dive has water across its core at depth ${depth}`);
    }
  }
}

function verifySeam(run, top, bottom) {
  assert.equal(bottom.depth - top.depth, run.depthStep, 'bands use a common world depth step');
  for (let y = 0; y < run.height; y += 7) {
    for (let x = 0; x < run.width; x += 7) {
      const depth = bottom.depth;
      const planeValue = bottom.density[y * run.width + x];
      assert.equal(run.sampleRock(x, y, depth), planeValue, 'both bands query the same seam density');
      for (const side of [-1, 1]) {
        const adjacentValue = run.sampleRock(x, y, depth + side);
        const nearPlane = run.sampleRock(x, y, depth + side / 4);
        const interpolated = 0.75 * planeValue + 0.25 * adjacentValue;
        assert.ok(Math.abs(nearPlane - interpolated) < 1e-5, 'volume blends continuously into both sides of the seam');
      }
    }
  }
}

function verifyEnclosure(run) {
  const { width, height, depthSamples, minDepth, maxDepth, field, inside } = run;
  assert.equal(depthSamples, maxDepth - minDepth + 1, 'sampled depth includes both caps');
  const plane = width * height;
  const wallThickness = 2;

  for (let z = 0; z < depthSamples; z++) {
    for (let y = 0; y < height; y++) {
      for (let x = 0; x < width; x++) {
        const cell = z * plane + y * width + x;
        if (!inside[cell] || field[cell] > 0) continue;
        if (z === 0 || z === depthSamples - 1) {
          assert.fail(`water at (${x}, ${y}, ${minDepth + z}) opens through a cap`);
        }
        if (x < wallThickness || y < wallThickness || x + wallThickness >= width || y + wallThickness >= height) {
          assert.fail(`water at (${x}, ${y}, ${minDepth + z}) reaches the edge of the sampled run`);
        }

        // Check the adjacent slices as well as this one. Any interpolation cell
        // touching the exterior must have solid interior corners, which closes
        // leaks through shared faces, edges, and corners between sampled depths.
        for (let dz = -1; dz <= 1; dz++) {
          for (let dy = -wallThickness; dy <= wallThickness; dy++) {
            const row = cell + dz * plane + dy * width;
            for (let dx = -wallThickness; dx <= wallThickness; dx++) {
              if (!inside[row + dx]) {
                assert.fail(`water at (${x}, ${y}, ${minDepth + z}) is too close to the exterior at (${x + dx}, ${y + dy}, ${minDepth + z + dz})`);
              }
            }
          }
        }
      }
    }
  }
}

function verifyPoiGeometry(run, layer, shape, poi) {
  verifyMarker(run, layer, shape, poi);
  if (poi.kind !== 'clam' && poi.kind !== 'shop') return;
  assert.ok(poi.mouth && poi.direction, `${poi.kind} records its terrain attachment`);
  const { mouth, direction } = poi;
  assert.ok(Math.hypot(direction.x, direction.y) > 0, `${poi.kind} has a facing direction`);
  assert.ok(shape.visited[cellAt(run, mouth.x, mouth.y)], `${poi.kind} entrance opens into reachable water`);
  assert.ok(poi.rule.originallyRock && poi.rule.reachedFromWater, `${poi.kind} was carved into original rock from open water`);
  for (const { x, y } of poi.cut.walls) {
    assert.ok(run.sampleInside(x, y, layer.depth) > 0.5 && run.sampleRock(x, y, layer.depth) > 0, `${poi.kind} retains its host rock at (${x}, ${y})`);
  }

  if (poi.kind === 'shop') {
    assert.ok(run.sampleRock(poi.x, poi.y, layer.depth - 2) > 0, 'the shop keeps a rock roof above its carved room');
    const centerline = poi.cut.centerline;
    assert.ok(centerline.length >= 3, 'the shop records its curved approach');
    assert.deepEqual(centerline[0], mouth, 'the passage starts at its entrance');
    assert.deepEqual(centerline.at(-1), { x: poi.x, y: poi.y }, 'the passage terminates in the room');
    for (let i = 1; i < centerline.length; i++) {
      const start = centerline[i - 1];
      const end = centerline[i];
      for (let t = 0; t <= 1; t += 0.125) {
        const x = start.x + (end.x - start.x) * t;
        const y = start.y + (end.y - start.y) * t;
        assert.ok(run.sampleRock(x, y, layer.depth) <= 0, 'the shop has an open passage to its room');
      }
    }
  } else {
    assert.ok(run.sampleRock(poi.x, poi.y, layer.depth + 1) > 0, 'the clam sits on a rock shelf');
  }
}

function verifyRun(run) {
  assert.ok(run.layers.length >= 3, 'run has multiple exploration layers and a finale');
  assert.equal(run.field.length, run.width * run.height * run.depthSamples);
  assert.equal(run.inside.length, run.field.length);
  verifyEnclosure(run);
  const last = run.layers.length - 1;
  const biomeIds = new Set();
  const stats = { links: 0, archCount: 0, deadEnds: 0, farthestRock: 0, arenaScreens: 0 };
  let previousArea = Infinity;
  for (const [index, layer] of run.layers.entries()) {
    const boss = index === last;
    const shape = verifySlice(run, layer, boss);
    assert.equal(layer.index, index);
    assert.ok(shape.area < previousArea, 'layer footprint shrinks strictly with depth');
    previousArea = shape.area;
    stats.farthestRock = Math.max(stats.farthestRock, shape.farthestRock);

    for (const entry of layer.entries) verifyMarker(run, layer, shape, entry);
    for (const poi of layer.pois) verifyPoiGeometry(run, layer, shape, poi);
    for (const arch of layer.arches) {
      verifyMarker(run, layer, shape, arch);
      const [a, b] = arch.supports;
      const x = (a.x + b.x) / 2;
      const y = (a.y + b.y) / 2;
      assert.ok(run.sampleRock(x, y, layer.depth - 2) > 0, 'an arch spans the water overhead');
    }
    stats.archCount += layer.arches.length;
    stats.deadEnds += layer.metrics.deadEnds;
    for (let cell = 0; cell < layer.open.length; cell++) {
      if (!layer.open[cell]) continue;
      const biome = layer.biome[cell];
      assert.ok(run.biomes[biome], 'swim space uses a registered biome');
      biomeIds.add(biome);
    }

    if (boss) {
      assert.deepEqual(layer.pois.map(poi => poi.kind), ['boss'], 'only the endgame boss occupies the final layer');
      assert.equal(layer.entities.length, 0, 'no regular pickups, mobs or decorations spawn in the finale');
      assert.equal(layer.dives.length, 0, 'no dives lead out of the finale');
      assert.equal(layer.metrics.frame.width, camera.bossWidth, 'boss sizing uses the nominal camera width');
      assert.equal(layer.metrics.frame.height, camera.bossHeight, 'boss sizing uses the nominal camera height');
      stats.arenaScreens = shape.open / (camera.bossHeight * camera.bossWidth);
      assert.ok(stats.arenaScreens >= 2.3 && stats.arenaScreens <= 3.7, `arena spans roughly three camera footprints (${stats.arenaScreens.toFixed(2)})`);
      continue;
    }

    assert.ok(layer.dives.length >= 2, 'each exploration layer offers multiple ways down');
    assert.ok(new Set(layer.dives.map(dive => `${dive.x},${dive.y}`)).size === layer.dives.length, 'all descents are distinct');
    assert.ok(layer.metrics.routeLoops > 0 && layer.metrics.chambers > 0, 'exploration offers loop routes and chambers');
    const poiKinds = new Set(layer.pois.map(poi => poi.kind));
    for (const kind of ['clam', 'shop', 'cache', 'shrine', 'biome-poi']) {
      assert.ok(poiKinds.has(kind), `exploration layer has a ${kind} location`);
    }
    const kinds = new Set(layer.entities.map(entity => entity.kind));
    for (const kind of ['bubble', 'lumen', 'mob', 'fauna', 'flora', 'decoration']) assert.ok(kinds.has(kind), `exploration layer has ${kind} spawns`);
    for (const entity of layer.entities) {
      verifyMarker(run, layer, shape, entity);
      const biome = run.biomes[layer.biome[cellAt(run, entity.x, entity.y)]];
      if (biome[entity.kind]) assert.equal(entity.label, biome[entity.kind], 'biome determines its inhabitants and decorations');
    }
    for (const dive of layer.dives) verifyDive(run, layer, shape, dive);
    stats.links += layer.dives.length;

    const lower = run.layers[index + 1];
    verifySeam(run, layer, lower);
    assert.ok(layer.open.some((open, cell) => open && lower.open[cell] && layer.biome[cell] === lower.biome[cell]), 'a biome extends through each adjacent pair of layers');
  }
  assert.ok(stats.archCount >= 3 && stats.deadEnds > 0, 'the run contains arches and dead ends');
  assert.ok(biomeIds.size >= 3, 'multiple biomes are present in navigable terrain');
  return stats;
}

function verifyCutout() {
  const swimmer = [0, 0, 0];
  const camera = [0, 18, 8];
  const closer = occlusionWeight([0, 9, 4], swimmer, camera);
  const farther = occlusionWeight([0, 13.5, 6], swimmer, camera);
  const fringe = occlusionWeight([5, 9, 4], swimmer, camera);
  assert.equal(closer, 1, 'foreground rock on the view line opens completely');
  assert.equal(farther, closer, 'stacked rock on the view line opens together');
  assert.ok(fringe > 0 && fringe < 1, 'the cutout softens toward its edge');
  assert.equal(occlusionWeight([8, 9, 4], swimmer, camera), 0, 'distant foreground rock stays visible');
  assert.equal(occlusionWeight([0, 0, 0], swimmer, camera), 0, 'the swim-plane cap stays visible');
  assert.equal(occlusionWeight([0, -2, 0], swimmer, camera), 0, 'rock below the swim plane stays visible');
}

const { values, positionals } = parseArgs({
  options: { count: { type: 'string', default: '24' } },
  allowPositionals: true,
});
const count = Number(values.count);
assert.ok(Number.isInteger(count) && count > 0, '--count must be a positive integer');
verifyCutout();
const seeds = positionals.length ? positionals : Array.from({ length: count }, (_, i) => `survey-${i.toString(36)}`);
const fingerprints = new Set();
const durations = [];
let totalLinks = 0;
let totalSlices = 0;
let maxRockDistance = 0;
let minArena = Infinity;
let maxArena = 0;

for (const seed of seeds) {
  const started = performance.now();
  const run = generateRun(seed);
  durations.push(performance.now() - started);
  try {
    const digest = fingerprint(run);
    assert.ok(!fingerprints.has(digest), 'distinct seeds create different terrain or populations');
    fingerprints.add(digest);
    const { links, farthestRock, arenaScreens } = verifyRun(run);
    totalLinks += links;
    totalSlices += run.depthSamples;
    maxRockDistance = Math.max(maxRockDistance, farthestRock);
    minArena = Math.min(minArena, arenaScreens);
    maxArena = Math.max(maxArena, arenaScreens);
    if (positionals.length || seed === seeds[0]) {
      assert.equal(fingerprint(generateRun(seed)), digest, 'identical seeds reproduce the complete run');
      console.log(`${seed}: ${digest.slice(0, 12)}, ${links} verified dives, ${arenaScreens.toFixed(2)} arena screens`);
    }
  } catch (error) {
    throw new Error(`Seed ${JSON.stringify(seed)} failed: ${error.message}`, { cause: error });
  }
}

durations.sort((a, b) => a - b);
const percentile = fraction => durations[Math.ceil(durations.length * fraction) - 1].toFixed(1);
console.log(`Passed ${seeds.length} seeds, ${totalLinks} dives, ${totalSlices} enclosed depth slices, and cutout geometry checks.`);
console.log(`Widest rock gap was ${maxRockDistance.toFixed(2)} world units to a sampled rock center. Boss arenas spanned ${minArena.toFixed(2)}–${maxArena.toFixed(2)} camera footprints.`);
console.log(`Generation time in this Node process: ${percentile(0.5)} ms median, ${percentile(0.95)} ms p95, ${percentile(1)} ms max.`);
