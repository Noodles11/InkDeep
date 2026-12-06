const HEADER = '#version 300 es\nprecision highp float;\n';

const NOISE = `
float hash(vec3 p) {
  p = fract(p * 0.3183099 + vec3(0.13, 0.74, 0.47));
  p *= 17.0;
  return fract(p.x * p.y * p.z * (p.x + p.y + p.z));
}
float noise(vec3 p) {
  vec3 i = floor(p);
  vec3 f = fract(p);
  f = f * f * (3.0 - 2.0 * f);
  return mix(
    mix(mix(hash(i), hash(i + vec3(1,0,0)), f.x), mix(hash(i + vec3(0,1,0)), hash(i + vec3(1,1,0)), f.x), f.y),
    mix(mix(hash(i + vec3(0,0,1)), hash(i + vec3(1,0,1)), f.x), mix(hash(i + vec3(0,1,1)), hash(i + vec3(1,1,1)), f.x), f.y), f.z);
}
float dither(vec2 pixel) {
  ivec2 p = ivec2(pixel) & 3;
  const float order[16] = float[16](0.,8.,2.,10.,12.,4.,14.,6.,3.,11.,1.,9.,15.,7.,13.,5.);
  return (order[p.x + p.y * 4] + 0.5) / 16.0;
}
`;

const SCENE = `
uniform mat4 uMatrix;
uniform float uDepthScale;
uniform float uLayer;
uniform float uStep;
uniform int uMode;
uniform vec3 uPlayer;
uniform vec3 uCamera;
uniform vec2 uCutNormal;
uniform vec2 uCutCenter;
uniform float uTime;
uniform float uLamp;
`;

export const backgroundVertex = HEADER + `
out vec2 vUv;
void main() {
  vec2 p = vec2((gl_VertexID << 1) & 2, gl_VertexID & 2);
  vUv = p;
  gl_Position = vec4(p * 2.0 - 1.0, 0.0, 1.0);
}`;

export const backgroundFragment = HEADER + NOISE + `
in vec2 vUv;
uniform float uTime;
uniform int uMode;
out vec4 outColor;
void main() {
  vec2 p = vUv - vec2(0.50, 0.52);
  float halo = exp(-dot(p * vec2(1.0, 1.14), p) * 5.2);
  float ray = pow(max(0.0, sin(p.x * 26.0 + p.y * 12.0 + uTime * 0.15)), 6.0);
  float band = noise(vec3(vUv * vec2(4.0, 8.0), 4.0));
  float grain = hash(vec3(gl_FragCoord.xy, 3.0));
  vec2 fleck = vUv * vec2(150.0, 90.0) + uTime * vec2(0.12, -0.07);
  float mote = step(0.993, hash(vec3(floor(fleck), 6.0))) * exp(-28.0 * dot(fract(fleck) - 0.5, fract(fleck) - 0.5));
  vec3 c = vec3(0.021, 0.037, 0.057) + vec3(0.012, 0.034, 0.043) * halo;
  c += ray * vUv.y * halo * vec3(0.006, 0.012, 0.013);
  c += (band - 0.5) * 0.014 + (grain - 0.5) * 0.009 + mote * vec3(0.10, 0.14, 0.17);
  if (uMode == 1) c *= 0.70;
  outColor = vec4(c, 1.0);
}`;

export const terrainVertex = HEADER + SCENE + `
layout(location=0) in vec3 aPosition;
layout(location=1) in vec3 aNormal;
layout(location=2) in vec3 aTint;
layout(location=3) in float aBoundary;
out vec3 vPosition;
out vec3 vNormal;
out vec3 vTint;
out float vBoundary;
void main() {
  vPosition = aPosition;
  vNormal = aNormal;
  vTint = aTint;
  vBoundary = aBoundary;
  gl_Position = uMatrix * vec4(aPosition * vec3(1.0, uDepthScale, 1.0), 1.0);
}`;

export const terrainFragment = HEADER + NOISE + SCENE + `
in vec3 vPosition;
in vec3 vNormal;
in vec3 vTint;
in float vBoundary;
uniform bool uBiomes;
uniform bool uOcclusion;
uniform float uCutOffset;
out vec4 outColor;
void main() {
  float relativeDepth = -vPosition.y - uLayer;
  float cut = dot(vPosition.xz - uCutCenter, uCutNormal) - uCutOffset;
  float screenDither = dither(gl_FragCoord.xy);
  if (uMode == 0 && cut > 0.0) discard;
  if (uMode == 2 && abs(relativeDepth) > 0.85) discard;
  if (uMode == 1) {
    if (relativeDepth < -4.25 || relativeDepth > 6.25) discard;
    float depthFade = smoothstep(4.40, 6.25, relativeDepth);
    if (depthFade > screenDither) discard;
    if (uOcclusion && relativeDepth < -0.10) {
      // The same screen-pixel threshold applies through every foreground shell.
      // A pixel accepted through one roof stays open through stacked roofs.
      vec3 aim = uCamera - uPlayer;
      float along = clamp(dot(vPosition - uPlayer, aim) / dot(aim, aim), -0.04, 1.0);
      float lineDistance = length(vPosition - (uPlayer + along * aim));
      float cutStrength = (1.0 - smoothstep(3.0, 7.2, lineDistance));
      // Keep the rim at the swim plane solid even when its upper face occludes the swimmer.
      float boundaryLip = smoothstep(0.10, 0.45, vBoundary) * smoothstep(-1.75, -0.60, relativeDepth);
      cutStrength *= 1.0 - boundaryLip;
      if (cutStrength > screenDither) discard;
    }
  }

  vec3 n = normalize(vNormal + vec3(0.0, 0.001, 0.0));
  vec3 key = normalize(vec3(-0.49, 0.83, -0.26));
  float facing = dot(n, key) * 0.5 + 0.5;
  vec3 p = vPosition;
  float coarse = noise(p * vec3(0.22, 0.55, 0.22));
  float stone = 0.52 * coarse + 0.29 * noise(p * vec3(0.58, 1.3, 0.51)) + 0.19 * noise(p * 2.10);
  float dryBrush = noise(p * vec3(1.1, 3.4, 2.7));
  float pore = noise(p * 8.7);
  float stratum = sin(p.y * 6.0 + coarse * 8.5 + p.x * 0.07 + p.z * 0.14);
  float seams = smoothstep(0.76, 0.98, stratum) * smoothstep(0.35, 0.83, dryBrush);
  vec3 slate = mix(vec3(0.037, 0.058, 0.083), vec3(0.22, 0.31, 0.36), facing * 0.73 + stone * 0.27);
  slate += (stone - 0.45) * vec3(0.17, 0.19, 0.21);
  slate += (dryBrush - 0.5) * vec3(0.040, 0.046, 0.060) + (pore - 0.5) * 0.024;
  slate -= seams * vec3(0.020, 0.025, 0.026);
  if (uBiomes) slate = mix(slate, vTint * (0.36 + facing * 0.40 + (stone - 0.5) * 0.45), 0.51);

  if (uMode == 0) {
    float band = 1.0 - smoothstep(0.02, 0.56, abs(mod(-p.y + uStep * 0.50, uStep) - uStep * 0.50));
    float lip = exp(-abs(cut) * 0.76);
    slate += band * vec3(0.035, 0.072, 0.080) * (0.35 + lip * 0.65);
    slate += lip * vec3(0.018, 0.038, 0.048);
    slate *= 1.02 - 0.32 * smoothstep(0.0, 39.0, -p.y);
  } else if (uMode == 1) {
    float playerDistance = length((p - uPlayer) * vec3(1.0, 1.15, 1.0));
    float glow = exp(-playerDistance * playerDistance * 0.016 / uLamp) * mix(1.0, uLamp, 0.35);
    float wallLight = 0.48 + 0.52 * max(0.0, dot(n, normalize(uPlayer + vec3(0.0, 0.27, 0.0) - p)));
    slate *= 0.57 + glow * 0.46;
    slate += glow * wallLight * vec3(0.155, 0.146, 0.111);
    float depthMist = smoothstep(0.9, 6.2, relativeDepth);
    slate = mix(slate, vec3(0.045, 0.085, 0.119), depthMist * 0.54);
  } else {
    slate *= 0.84 + max(0.0, n.y) * 0.22;
  }
  float pixelGrain = hash(vec3(gl_FragCoord.xy, 13.0));
  outColor = vec4(max(vec3(0.006), slate + (pixelGrain - 0.5) * 0.026), 1.0);
}`;

export const planeVertex = HEADER + SCENE + `
uniform vec2 uSize;
uniform float uSurface;
out vec2 vUv;
out vec3 vPosition;
void main() {
  vec2 corner = vec2(gl_VertexID & 1, (gl_VertexID >> 1) & 1);
  vUv = (corner * uSize + 0.5) / (uSize + 1.0);
  vPosition = vec3(corner.x * uSize.x, -uSurface, corner.y * uSize.y);
  gl_Position = uMatrix * vec4(vPosition * vec3(1.0, uDepthScale, 1.0), 1.0);
}`;

export const planeFragment = HEADER + NOISE + SCENE + `
in vec2 vUv;
in vec3 vPosition;
uniform float uSelectedPlane;
uniform bool uBiomes;
uniform sampler2D uMap;
uniform vec3 uWater[8];
out vec4 outColor;
void main() {
  vec4 cell = texture(uMap, vUv);
  if (cell.g < 0.40) discard;
  float rock = (cell.r - 0.5) * 10.0;
  if (rock > 0.22) discard;
  float edge = 1.0 - smoothstep(0.08, 0.55, abs(rock));
  int id = clamp(int(cell.b * 255.0 + 0.5), 0, 7);
  vec3 v = vPosition;
  float grain = noise(v * 2.0 + vec3(0.10 * uTime, 2.0, 0.03 * uTime));
  float eddies = noise(v * 0.29 + vec3(0.04 * uTime, 0.0, 0.03 * uTime));
  float ripples = pow(0.5 + 0.5 * sin(v.x * 1.36 - v.z * 0.94 + eddies * 5.0 + uTime * 0.22), 6.0);
  vec3 tint = uBiomes ? uWater[id] : vec3(0.050, 0.160, 0.206);
  vec3 color = mix(vec3(0.042, 0.096, 0.119), tint, 0.53);
  color += vec3(0.012, 0.043, 0.048) * (ripples * 0.44 + grain * 0.66);
  float alpha = 0.27;
  if (uMode == 0) {
    color *= 0.68 + uSelectedPlane * 0.52;
    color += edge * vec3(0.12, 0.29, 0.30) * (0.41 + 0.59 * uSelectedPlane);
    alpha = 0.24 + 0.20 * uSelectedPlane + edge * 0.24;
  } else if (uMode == 1) {
    float distanceFromLamp = distance(v.xz, uPlayer.xz);
    float lamp = exp(-distanceFromLamp * distanceFromLamp * 0.027 / uLamp) * mix(1.0, uLamp, 0.25);
    color *= 0.67 + 0.33 * lamp;
    color += lamp * vec3(0.074, 0.081, 0.053) + edge * lamp * vec3(0.30, 0.43, 0.46);
    float fleck = step(0.993, hash(vec3(floor((v.xz + vec2(uTime * 0.08, uTime * 0.024)) * 6.2), 8.0)));
    color += fleck * lamp * vec3(0.14, 0.17, 0.18);
    alpha = 0.20 + 0.28 * lamp + edge * 0.31 * lamp;
  } else {
    color += edge * vec3(0.077, 0.224, 0.235);
    alpha = 0.72 + edge * 0.24;
  }
  outColor = vec4(color, alpha);
}`;

export const symbolVertex = HEADER + SCENE + `
layout(location=0) in vec3 aPosition;
layout(location=1) in vec3 aTint;
layout(location=2) in float aKind;
layout(location=3) in float aSize;
uniform float uPixelsPerUnit;
flat out vec3 vTint;
flat out int vKind;
void main() {
  vKind = int(aKind + 0.5);
  vTint = aTint;
  vec3 p = aPosition;
  if (vKind <= 4 && uMode == 1) p.y += sin(uTime * 1.3 + p.x * 0.34 + p.z * 0.2) * 0.13;
  gl_Position = uMatrix * vec4(p * vec3(1.0, uDepthScale, 1.0), 1.0);
  float size = aSize * uPixelsPerUnit;
  if (vKind > 5 && uMode != 1) size = max(size, 10.0);
  gl_PointSize = clamp(size, 1.0, 120.0);
}`;

export const symbolFragment = HEADER + `
flat in vec3 vTint;
flat in int vKind;
uniform float uTime;
out vec4 outColor;
float stroke(float value, float size) { return 1.0 - smoothstep(size, size + 0.037, abs(value)); }
void main() {
  vec2 p = gl_PointCoord * 2.0 - 1.0;
  float r = length(p);
  float a = atan(p.y, p.x);
  float body = 0.0;
  float glow = 0.0;
  vec3 c = vTint;
  if (vKind == 0) {
    body = 0.54 * stroke(r - 0.64, 0.025) + 0.82 * exp(-length(p - vec2(-0.29,-0.43)) * 17.0);
  } else if (vKind == 1) {
    body = exp(-r * r * 9.0) + 0.35 * exp(-abs(p.x * p.y) * 140.0 - r * 5.2);
    glow = exp(-r * 3.3) * 0.66;
  } else if (vKind == 2) {
    body = 1.0 - smoothstep(0.46, 0.53, r + sin(a * 5.0) * 0.08);
    float eye = exp(-length(p - vec2(0.06, -0.05)) * 9.0);
    c *= 0.12 + eye * 1.35 + stroke(r - 0.51, 0.018) * 0.11;
  } else if (vKind == 3) {
    body = 1.0 - smoothstep(0.89, 1.0, length((p + vec2(0.20,0)) * vec2(1.85, 3.4)));
    float tail = smoothstep(0.02, 0.105, p.x) * (1.0 - smoothstep(0.55,0.65,p.x)) * (1.0 - smoothstep(0.0,0.10,abs(p.y) - p.x * 0.43));
    body = max(body, tail * 0.80);
  } else if (vKind == 4) {
    float y = p.y * -0.5 + 0.46;
    for (int i = 0; i < 5; i++) {
      float offset = (float(i) - 2.0) * 0.24;
      float leaf = p.x - offset * y - sin(y * 7.0 + float(i) + 0.6 * uTime) * y * 0.23;
      body = max(body, stroke(leaf, 0.075 * (1.0 - y)) * smoothstep(0.0, 0.12, y) * (1.0 - smoothstep(0.58,0.90 - abs(offset) * 0.27,y)));
    }
    c *= 0.56 + y * 0.54;
  } else if (vKind == 5) {
    body = stroke(r + 0.12 * sin(a * 5.0) - 0.53, 0.14) * (0.63 + 0.35 * cos(a - 1.0));
    body += 0.23 * (1.0 - smoothstep(0.12, 0.60, r));
  } else if (vKind == 6) {
    float spiral = stroke(r - 0.51 + 0.08 * sin(a * 2.0 - uTime * 1.25), 0.028);
    body = spiral * (0.58 + 0.40 * sin(a * 2.0 - uTime * 1.25)) + 0.55 * stroke(r - 0.74, 0.013);
    body += 0.58 * (1.0 - smoothstep(0.12, 0.18, abs(p.y + 0.02) + abs(p.x) * 0.8));
    glow = exp(-r * 2.9) * 0.63;
  } else if (vKind == 7) {
    float gate = length(vec2(p.x, min(p.y + 0.12, 0.0)));
    body = stroke(gate - 0.52, 0.045) * (1.0 - smoothstep(0.44, 0.49, p.y));
    body += 0.17 * (1.0 - smoothstep(0.47, 0.51, gate)) * (1.0 - smoothstep(0.42, 0.49, p.y));
    body += stroke(p.y - 0.48, 0.025) * (1.0 - smoothstep(0.51, 0.61, abs(p.x)));
    glow = exp(-r * 3.3) * 0.44;
  } else if (vKind == 8) {
    vec2 fan = vec2(p.x, (p.y - 0.32) * 1.25);
    float shell = length(fan) + 0.054 * cos(13.0 * atan(fan.y,fan.x));
    float outline = (1.0 - smoothstep(0.69,0.77,shell)) * (1.0 - smoothstep(0.32,0.43,p.y));
    body = outline * (0.66 + 0.32 * cos(13.0 * atan(fan.y,fan.x)));
    c *= 0.61 + 0.42 * max(0.0, -p.y) + 0.21 * sin(a * 3.0);
    glow = exp(-r * 2.8) * 0.28;
  } else if (vKind == 9) {
    float outline = abs(p.x) + abs(p.y);
    body = stroke(outline - 0.66, 0.045) + 0.56 * (1.0 - smoothstep(0.19, 0.28, outline));
    glow = exp(-r * 3.2) * 0.39;
  } else if (vKind == 10) {
    float halo = r + sin(a * 6.0) * 0.08;
    body = stroke(halo - 0.54, 0.040) + 0.59 * stroke(abs(p.x) + abs(p.y) - 0.23, 0.035);
    glow = exp(-r * 3.1) * 0.44;
  } else if (vKind == 11) {
    vec2 hood = vec2(p.x, (p.y + 0.12) * 1.24);
    float ridge = length(hood) + 0.07 * sin(11.0 * atan(hood.y, hood.x));
    float mask = 1.0 - smoothstep(0.54, 0.60, ridge);
    float pulse = 0.76 + 0.24 * sin(uTime * 2.1);
    float eye = exp(-length(vec2(p.x * 0.67, (p.y + 0.17) * 1.40)) * 9.0);
    body = mask * (0.37 + 0.17 * cos(a * 10.0)) + eye * pulse + stroke(ridge - 0.53, 0.034) * 0.76;
    for (int i = 0; i < 5; i++) {
      float w = float(i) - 2.0;
      float tendon = p.x - w * 0.16 - p.y * sin(p.y * 7.0 + uTime * 1.5 + w) * 0.22;
      float end = 0.89 - abs(w) * 0.075;
      body += stroke(tendon, 0.025) * smoothstep(0.10, 0.32, p.y) * (1.0 - smoothstep(end - 0.16, end, p.y));
    }
    c *= clamp(0.39 + 0.19 * cos(a * 4.0) + 1.58 * eye * pulse, 0.18, 1.0);
    glow = exp(-r * 2.6) * 0.78;
  } else if (vKind == 12) {
    glow = exp(-r * 4.0) * 0.84;
    vec2 bell = vec2(p.x * 1.25, (p.y + 0.23) * 1.85);
    float bellEdge = length(bell);
    body = (0.20 * (1.0 - smoothstep(0.39, 0.47, bellEdge)) + stroke(bellEdge - 0.47, 0.036)) * (1.0 - smoothstep(-0.02, 0.038, p.y));
    body += 0.81 * stroke(p.y + 0.007, 0.029) * (1.0 - smoothstep(0.34, 0.38, abs(p.x)));
    for (int i = 0; i < 4; i++) {
      float w = float(i) - 1.5;
      float tail = p.x - w * 0.17 - sin(9.0 * p.y + uTime * 4.0 + w) * p.y * 0.22;
      float end = 0.68 - abs(w) * 0.09;
      body += 0.67 * stroke(tail, 0.023) * smoothstep(-0.04, 0.05, p.y) * (1.0 - smoothstep(end - 0.12, end, p.y));
    }
    body += 0.87 * exp(-length(p + vec2(0.0,0.17)) * 11.0);
  } else {
    body = stroke(r - 0.69, 0.021) * step(0.15, cos(a * 4.0));
  }
  if (body + glow < 0.025) discard;
  float alpha = min(1.0, body + glow);
  c *= (0.49 * glow + body) / max(alpha, 0.01);
  outColor = vec4(c, alpha);
}`;

export const lineVertex = HEADER + SCENE + `
layout(location=0) in vec3 aPosition;
layout(location=1) in float aDistance;
out float vDistance;
void main() {
  vDistance = aDistance;
  gl_Position = uMatrix * vec4(aPosition * vec3(1.0, uDepthScale, 1.0), 1.0);
}`;

export const lineFragment = HEADER + `
in float vDistance;
uniform vec4 uColor;
out vec4 outColor;
void main() {
  if (fract(vDistance * 0.30) > 0.57) discard;
  outColor = uColor;
}`;
