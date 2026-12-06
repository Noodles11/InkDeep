import { generateRun } from './generator.js';
import { buildTerrainMesh } from './terrain-mesh.js';

function transferBuffers(value, buffers = new Set()) {
  if (ArrayBuffer.isView(value)) buffers.add(value.buffer);
  else if (value && typeof value === 'object') {
    for (const child of Object.values(value)) transferBuffers(child, buffers);
  }
  return buffers;
}

self.onmessage = ({ data: { id, seed } }) => {
  const started = performance.now();
  try {
    const generated = generateRun(seed);
    const dataMs = performance.now() - started;
    const mesh = buildTerrainMesh(generated);
    const run = Object.fromEntries(Object.entries(generated).filter(([, value]) => typeof value !== 'function'));
    const timings = { dataMs, meshMs: performance.now() - started - dataMs };
    self.postMessage({ id, run, mesh, timings }, [...transferBuffers(mesh, transferBuffers(run))]);
  } catch (error) {
    self.postMessage({ id, error: error.message });
  }
};
