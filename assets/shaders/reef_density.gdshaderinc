#ifndef REEF_DENSITY_INC
#define REEF_DENSITY_INC

// The green channel restores rock removed for the secret. Unaffected tiles only carry red.
global uniform float reef_secret_open_y;
const float REEF_VERTICAL_CELL = 7.0;

float reef_density_sample(sampler2D field, ivec3 cell, int row, float tile_y) {
	vec2 density = texelFetch(field, ivec2(cell.x + 1, (cell.y + 1) * row + cell.z + 1), 0).rg;
	float covered = step(0.25, abs(tile_y - float(cell.y) * REEF_VERTICAL_CELL - reef_secret_open_y));
	return density.r + density.g * covered;
}

// Interpolate the same tetrahedron as the wall mesh (ReefMesher).
float reef_section_density(sampler2D field, vec3 point, float tile_y) {
	int row = textureSize(field, 0).x;
	ivec3 cell = ivec3(floor(point));
	vec3 f = fract(point);
	float xy = step(f.y, f.x);
	float xz = step(f.z, f.x);
	float yz = step(f.z, f.y);
	vec3 first = vec3(xy * xz, (1.0 - xy) * yz, (1.0 - xz) * (1.0 - yz));
	vec3 last = vec3((1.0 - xy) * (1.0 - xz), xy * (1.0 - yz), xz * yz);
	float hi = dot(f, first);
	float lo = dot(f, last);
	float mid = dot(f, vec3(1.0) - first - last);
	return reef_density_sample(field, cell, row, tile_y) * (1.0 - hi)
		+ reef_density_sample(field, cell + ivec3(first), row, tile_y) * (hi - mid)
		+ reef_density_sample(field, cell + ivec3(vec3(1.0) - last), row, tile_y) * (mid - lo)
		+ reef_density_sample(field, cell + ivec3(1), row, tile_y) * lo;
}

// (0.276.0) The same field, smooth across: Catmull-Rom through the 4x4 lattice points round it on each of the two levels
// about it (as ReefLightContour draws her plane's shoreline and stops her beam), linear between the levels. The paper
// reef's sheets are cut by it, so the rock's edge lies on that rounded shoreline rather than on the lattice's facets.
float reef_cubic(float a, float b, float c, float d, float t) {
	return b + 0.5 * t * (c - a + t * (2.0 * a - 5.0 * b + 4.0 * c - d + t * (3.0 * (b - c) + d - a)));
}

float reef_level_smooth(sampler2D field, ivec3 cell, vec2 f, int row, float tile_y) {
	float rows[4];
	for (int j = 0; j < 4; j++) {
		ivec3 at = cell + ivec3(-1, 0, j - 1);
		rows[j] = reef_cubic(reef_density_sample(field, at, row, tile_y), reef_density_sample(field, at + ivec3(1, 0, 0), row, tile_y),
			reef_density_sample(field, at + ivec3(2, 0, 0), row, tile_y), reef_density_sample(field, at + ivec3(3, 0, 0), row, tile_y), f.x);
	}
	return reef_cubic(rows[0], rows[1], rows[2], rows[3], f.y);
}

float reef_section_density_smooth(sampler2D field, vec3 point, float tile_y) {
	int row = textureSize(field, 0).x;
	ivec3 cell = ivec3(floor(point));
	vec3 f = fract(point);
	float here = reef_level_smooth(field, cell, f.xz, row, tile_y);
	// (On a level itself, as her plane is: that level alone.)
	if (f.y < 1e-4) return here;
	return mix(here, reef_level_smooth(field, cell + ivec3(0, 1, 0), f.xz, row, tile_y), f.y);
}

#endif
