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

#endif
