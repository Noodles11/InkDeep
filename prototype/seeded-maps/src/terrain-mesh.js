const CUBE_EDGES = [
  [0, 1], [0, 2], [0, 4], [1, 3], [1, 5], [2, 3],
  [2, 6], [3, 7], [4, 5], [4, 6], [5, 7], [6, 7],
];

export function rgb(hex) {
  if (typeof hex !== 'string' || !/^#[\da-f]{6}$/i.test(hex)) return [0.30, 0.39, 0.46];
  const packed = Number.parseInt(hex.slice(1), 16);
  return [(packed >> 16) / 255, ((packed >> 8) & 255) / 255, (packed & 255) / 255];
}

// Surface nets use one smoothed vertex per crossed voxel. The shared field is
// sampled once, so a shaft roof and the underside seen below use the same mesh.
export function buildTerrainMesh(run) {
  const { width, height, field, boundary, layers, depthSamples, minDepth = 0 } = run;
  const stride = width + 2;
  const plane = stride * (height + 2);
  const padded = new Float32Array(plane * (depthSamples + 2)).fill(-3);
  const paddedBoundary = new Uint8Array(padded.length);
  for (let z = 0; z < depthSamples; z++) {
    for (let y = 0; y < height; y++) {
      const source = (z * height + y) * width;
      const target = (z + 1) * plane + (y + 1) * stride + 1;
      padded.set(field.subarray(source, source + width), target);
      if (boundary) paddedBoundary.set(boundary.subarray(source, source + width), target);
    }
  }

  const vertices = [];
  const indices = [];
  const depthRanges = new Uint32Array(depthSamples + 2);
  const previous = new Uint32Array(plane);
  const current = new Uint32Array(plane);
  const cornerOffset = [0, 1, stride, stride + 1, plane, plane + 1, plane + stride, plane + stride + 1];
  const values = new Float32Array(8);
  const palette = run.biomes.map((biome) => rgb(biome.rock));

  for (let z = 0; z <= depthSamples; z++) {
    depthRanges[z] = indices.length;
    const depth = z + minDepth - 1;
    const layerIndex = Math.max(0, Math.min(layers.length - 1, Math.round(depth / run.depthStep)));
    const biomes = layers[layerIndex].biome;
    current.fill(0);
    for (let y = 0; y <= height; y++) {
      for (let x = 0; x <= width; x++) {
        const rowIndex = y * stride + x;
        const fieldIndex = z * plane + rowIndex;
        let mask = 0;
        for (let corner = 0; corner < 8; corner++) {
          const value = padded[fieldIndex + cornerOffset[corner]];
          values[corner] = value;
          if (value > 0) mask |= 1 << corner;
        }
        if (mask === 0 || mask === 255) continue;

        let sumX = 0;
        let sumY = 0;
        let sumZ = 0;
        let crossings = 0;
        let boundaryCrossings = 0;
        for (const [a, b] of CUBE_EDGES) {
          if (((mask >> a) & 1) === ((mask >> b) & 1)) continue;
          const ratio = values[a] / (values[a] - values[b]);
          const opposite = 1 - ratio;
          sumX += (a & 1) * opposite + (b & 1) * ratio;
          sumY += ((a >> 1) & 1) * opposite + ((b >> 1) & 1) * ratio;
          sumZ += ((a >> 2) & 1) * opposite + ((b >> 2) & 1) * ratio;
          const rockCorner = values[a] > 0 ? a : b;
          boundaryCrossings += paddedBoundary[fieldIndex + cornerOffset[rockCorner]];
          crossings++;
        }

        const px = x - 1 + sumX / crossings;
        const py = y - 1 + sumY / crossings;
        const pz = depth + sumZ / crossings;
        const dx = values[0] + values[2] + values[4] + values[6] - values[1] - values[3] - values[5] - values[7];
        const dy = values[4] + values[5] + values[6] + values[7] - values[0] - values[1] - values[2] - values[3];
        const dz = values[0] + values[1] + values[4] + values[5] - values[2] - values[3] - values[6] - values[7];
        const length = Math.hypot(dx, dy, dz);
        const mapX = Math.max(0, Math.min(width - 1, Math.round(px)));
        const mapY = Math.max(0, Math.min(height - 1, Math.round(py)));
        const biome = run.sampleBiome?.(px, py, pz) ?? biomes[mapY * width + mapX];
        const tint = palette[biome] || palette[0];
        const vertex = vertices.length / 10;
        vertices.push(px, -pz, py, length ? dx / length : 0, length ? dy / length : 1, length ? dz / length : 0,
          ...tint, boundaryCrossings / crossings);
        current[rowIndex] = vertex + 1;

        // Every crossed lattice edge is shared by four voxel vertices. Its
        // quadrilateral is emitted once, when all four vertices exist.
        if (y && z && ((mask & 1) !== ((mask >> 1) & 1))) {
          connect(vertex, current[rowIndex - stride], previous[rowIndex - stride], previous[rowIndex]);
        }
        if (x && z && ((mask & 1) !== ((mask >> 2) & 1))) {
          connect(vertex, previous[rowIndex], previous[rowIndex - 1], current[rowIndex - 1]);
        }
        if (x && y && ((mask & 1) !== ((mask >> 4) & 1))) {
          connect(vertex, current[rowIndex - 1], current[rowIndex - stride - 1], current[rowIndex - stride]);
        }
      }
    }
    previous.set(current);
  }
  depthRanges[depthSamples + 1] = indices.length;

  return { vertices: new Float32Array(vertices), indices: new Uint32Array(indices), depthRanges };

  function connect(a, b, c, d) {
    if (b && c && d) indices.push(a, b - 1, c - 1, a, c - 1, d - 1);
  }
}
