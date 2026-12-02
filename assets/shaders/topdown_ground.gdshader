// The level's ground: the reef's skin (reef_surface.gdshaderinc) on the heightfield. The rock in front of Clementine
// is sliced off flat just over her plane (level_frame's lf_see_cut, the cutout of inkdeep-cubes); the cut shows the
// cap, a flat fill laid inside all the rock at that height at all times (its vertices' colour alpha 0.5:
// LevelView.Cap), inked dark with a fine-liner along its edge and bundles of hatching strokes inside it.
shader_type spatial;
render_mode cull_back;

#include "res://assets/shaders/reef_surface.gdshaderinc"

uniform bool debug_normals = false;
/// The outline the rock cut away in front of her keeps: the water's inverse (1 − reef_water_deep) times this.
uniform float reef_outline = 0.22;
/// The see floor (no longer laid: the cut never takes the floor).
instance uniform float see_floor = 0.0;

// The cap (the cutout's inside), as the old cave chart was inked: solid near-black (see_cap), a fine-liner along its
// edge, and bundles of long hatching strokes in a band inside it along the edge (see_line; see_band metres deep, the
// odd pebble past it). The cut's edge on the rock outlined in the same ink (see_line_width metres, or a couple of
// pixels). The cap's vertices carry how far into the rock they lie (colour red, in metres over CAP_DEPTH).
uniform vec3 see_cap = vec3(0.025, 0.028, 0.035);
uniform vec3 see_line = vec3(0.26, 0.27, 0.3);
// The hatching, in world metres: its band's depth into the rock, a bundle's size, the gap between its strokes; and a
// stroke's weight in pixels.
uniform float see_band = 1.3;
uniform float see_cell = 0.75;
uniform float see_gap = 0.2;
uniform float see_stroke_px = 0.6;
uniform float see_ink_px = 1.6;
uniform float see_line_width = 0.18;
const float CAP_DEPTH = 6.0;
// The cap's vertices are marked by their colour's alpha (LevelView.CapColour); how far into the rock (metres).
varying float is_cap;
varying float cap_in;
// The reef volume's cap (a tile's last quad, colour blue 1): laid at the height reef_view.y over her plane in the one
// band holding it, its rock read from the tile's density lattice (ReefMesher: 2 m cells, 7 m steps, 21 m a band;
// width Row, a row of Row texels a z, Row of those a step, from one before the tile's start), where it is ≥ 0.
uniform sampler2D density_field : filter_nearest, repeat_disable;
const float REEF_BAND = 21.0;
varying float is_volume_cap;
varying vec3 grid_position;

// The level's cave openings (LevelView.AddDoors, docs/DIVE.md §6): each one's threshold (xy, map metres) and
// the way into it (zw), and the passages' depth, open half-width and arch top. The deeper into one, the darker, until
// its back is black: the dark of the cave beyond.
uniform vec4 doors[8];
uniform int door_count = 0;
uniform vec3 door_size = vec3(4.5, 1.7, 2.8);

varying vec3 world;
varying vec3 world_normal;

void vertex() {
	is_cap = abs(COLOR.a - 0.5) < 0.1 ? 1.0 : 0.0;
	cap_in = COLOR.r * CAP_DEPTH;
	is_volume_cap = is_cap > 0.5 && COLOR.b > 0.75 ? 1.0 : 0.0;
	grid_position = vec3(0.0);
	if (is_volume_cap > 0.5) {
		float cut = reef_plane_y + reef_view.y - MODEL_MATRIX[3].y;
		// Only one band owns the cut, also on a plane two bands share; the others' caps collapse to nothing.
		if (cut > 0.0 || cut <= -REEF_BAND) VERTEX.xz = vec2(0.0);
		VERTEX.y = cut;
		grid_position = vec3(VERTEX.x / 2.0, -cut / 7.0, VERTEX.z / 2.0);
	}
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}


// An art direction under study (reef_art.gdshaderinc): the reef painted another way.
void art(inout ReefSkin s, vec3 local, float hw, float px) {
	if (reef_art <= 0) return;
	vec3 w = lf_pattern(local);
	s.albedo = art_paint(s.albedo, w, local, s.normal, reef_water_deep, reef_rock, reef_sand);
	s.albedo = mix(s.albedo, s.albedo * 0.4 + vec3(0.85, 0.82, 0.74) * 0.6, art_rim(local, s.normal, hw));
	vec2 ink = art_ink(w, local, s.normal, hw, px);
	s.albedo = mix(s.albedo, art_beyond(reef_water_deep), ink.y);
	s.albedo = mix(s.albedo, art_ink_colour(reef_water_deep), ink.x);
	s.caustic = art_caustic(s.caustic);
}

float see_hash(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return fract(p.x * p.y);
}

// The cap's ink at a point (w: world metres; d: metres into the rock from its edge; ppm: pixels a metre): bundles of
// long parallel strokes in a band along the edge, each bundle (a cell see_cell metres across) at its own angle, a few
// left bare, each stopping at its own depth; past the band the odd pebble. All of it laid in world metres, fixed to the
// rock as the camera moves; only the strokes' weight is in pixels (see_stroke_px).
float see_hatch(vec2 w, float d, float ppm) {
	float band = see_band * (1.0 + 0.28 * sin(w.x * 0.21 + w.y * 0.13) + 0.18 * sin(w.y * 0.37 - w.x * 0.11));
	if (d > band + 0.8) return 0.0;
	if (d > band + 0.1) {
		float pc = see_cell * 0.7;
		vec2 id = floor(w / pc);
		if (see_hash(id + 5.3) > 0.12) return 0.0;
		vec2 c = (id + 0.3 + 0.4 * vec2(see_hash(id + 1.7), see_hash(id + 8.2))) * pc;
		float r = see_cell * (0.08 + 0.06 * see_hash(id + 2.9));
		return 1.0 - smoothstep(0.35, 0.9, abs(length(w - c) - r) * ppm);
	}
	vec2 g = w / see_cell, gi = floor(g);
	float best = 1e9;
	vec2 seed = vec2(0.0), id = vec2(0.0);
	for (int y = -1; y <= 1; y++)
	for (int x = -1; x <= 1; x++) {
		vec2 n = gi + vec2(float(x), float(y));
		vec2 s = n + 0.15 + 0.7 * vec2(see_hash(n), see_hash(n + 17.1));
		float dd = length(g - s);
		if (dd < best) { best = dd; seed = s; id = n; }
	}
	if (see_hash(id + 9.1) < 0.1) return 0.0;
	float ang = see_hash(id + 3.7) * 3.14159;
	vec2 dir = vec2(cos(ang), sin(ang));
	float u = dot(w - seed * see_cell, dir) / see_gap;
	// (Its distance from the nearest stroke's middle, in pixels: the weight stays the same at any zoom.)
	float off_px = abs(fract(u) - 0.5) * see_gap * ppm;
	float stroke = 1.0 - smoothstep(see_stroke_px * 0.5, see_stroke_px * 0.5 + 0.55, off_px);
	float reach = band * (0.7 + 0.3 * see_hash(id + 1.3));
	return stroke * (1.0 - smoothstep(reach - 0.05, reach + 0.03, d));
}

float sample_grid(ivec3 cell, int row) {
	return texelFetch(density_field, ivec2(cell.x + 1, (cell.y + 1) * row + cell.z + 1), 0).r;
}

// The rock's density at a lattice point (cells), interpolated over the same tetrahedron as the wall mesh (ReefMesher):
// the largest to the smallest fractional axis picks it.
float section_density(vec3 point) {
	int row = textureSize(density_field, 0).x;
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
	return sample_grid(cell, row) * (1.0 - hi)
		+ sample_grid(cell + ivec3(first), row) * (hi - mid)
		+ sample_grid(cell + ivec3(vec3(1.0) - last), row) * (mid - lo)
		+ sample_grid(cell + ivec3(1), row) * lo;
}

// How far into an opening's dark a point of the ground lies (0 outside, 1 black): along its passage, under its roof.
float door_dark(vec3 p) {
	float dark = 0.0;
	for (int i = 0; i < door_count; i++) {
		vec2 d = p.xz - doors[i].xy;
		vec2 into = doors[i].zw;
		float inward = dot(d, into);
		float off = abs(d.x * into.y - d.y * into.x);
		float k = smoothstep(-0.4, 2.2, inward)
			* (1.0 - smoothstep(door_size.y + 0.6, door_size.y + 1.4, off))
			* (1.0 - smoothstep(door_size.z + 0.2, door_size.z + 0.8, p.y))
			* (1.0 - smoothstep(door_size.x + 1.0, door_size.x + 1.6, inward));
		dark = max(dark, k);
	}
	return dark;
}

void fragment() {
	// (Not from the sun's eye: the rock's shadows stay as they are.)
	if (lf_portal_cut(world, FRAGCOORD.xy)) discard;
	// Cut away in front of her; in the reef volume the hidden rock keeps its outline (0.135.0, all round since 0.136.0):
	// its silhouette, where its walls turn edge-on to the eye and along its top cap's rim, a line about two pixels wide
	// in the water's inverse, toned down (ghost; reef_outline).
	// (How far from turning edge-on, in pixels: taken before any discard, so its derivatives hold.)
	float facing = dot(normalize(world_normal), normalize(CAMERA_POSITION_WORLD - world));
	float edge_px = abs(facing) / max(fwidth(facing), 1e-4);
	float ghost = 0.0;
	bool hidden = false;
	if (!IN_SHADOW_PASS && lf_see_cut(world, CAMERA_POSITION_WORLD, FRAGCOORD.xy)) {
		// (Only the cutout round her is outlined, not the high rock's half-fade; and only where water lies behind it,
		// which the post decides: topdown_post's OUTLINE_TAG.)
		if (reef_volume < 0.5 || lf_reef_dissolved(world, FRAGCOORD.xy) < 0.5) discard;
		hidden = true;
		if (is_cap < 0.5) {
			ghost = 1.0 - smoothstep(1.4, 2.6, edge_px);
			if (ghost < 0.2) discard;
		}
	}
	// The cap: unlit, inked, everywhere inside the rock at the cut's height (not from the sun's eye).
	if (is_cap > 0.5) {
		if (IN_SHADOW_PASS) discard;
		float ppm = 1.0 / max(length(fwidth(world.xz)) * 0.7071, 1e-4);
		float into = cap_in;
		// The volume cap's rock: its density, and its slope a metre (from the screen's, taken before the discard so the
		// derivatives hold along its edge; the branch is the whole mesh's).
		float density = 1.0;
		if (is_volume_cap > 0.5) {
			density = section_density(grid_position);
			float slope = length(vec2(dFdx(density), dFdy(density))) * ppm;
			if (density < 0.0) discard;
			into = min(density / max(slope, 1e-3), CAP_DEPTH);
		}
		float d_px = into * ppm;
		// Hidden: only its rim, the top of the hidden rock's outline.
		if (hidden) {
			if (is_volume_cap < 0.5) discard;
			ghost = 1.0 - smoothstep(1.6, 2.8, d_px);
			if (ghost < 0.2) discard;
		}
		// The fine-liner along its edge, wavering a little; the hatching inside.
		float liner = 1.0 - smoothstep(see_ink_px * (0.75 + 0.5 * see_hash(floor(world.xz * 0.5))) * 0.5, see_ink_px + 0.5, d_px);
		float ink = max(liner, 0.85 * see_hatch(world.xz, into, ppm));
		ALBEDO = vec3(0.0);
		EMISSION = mix(see_cap, see_line, ink);
		if (is_volume_cap > 0.5 && reef_volume > 0.5) {
			// Dissolved, murked toward the deep water with its contour dashed in (as the walls).
			float gone = lf_reef_dissolved(world, FRAGCOORD.xy);
			float dash = smoothstep(0.49, 0.59, sin(dot(FRAGCOORD.xy, vec2(0.36, 0.22))));
			float contour = 1.0 - smoothstep(0.0, 0.021, density);
			EMISSION = mix(EMISSION, mix(reef_water_deep * 0.4, EMISSION, 0.7) + see_line * contour * dash, gone);
		}
		BACKLIGHT = vec3(0.0);
		SPECULAR = 0.0;
		ROUGHNESS = 1.0;
		NORMAL = normalize((VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz);
		if (ghost > 0.0) {
			EMISSION = (vec3(1.0) - reef_water_deep) * reef_outline * ghost;
			// (Its tag for the post: topdown_post's OUTLINE_TAG.)
			ROUGHNESS = 94.0 / 255.0;
		}
	} else {
	// The reef volume's walls: only the band round her plane.
	if (reef_volume > 0.5 && (world.y < reef_plane_y - reef_view.x || world.y > reef_plane_y + reef_view.y)) discard;
	// The cut's edge on what is left of the rock: a sharp line along it.
	float line_width = max(see_line_width, 2.0 * length(fwidth(world.xz)));
	bool outline = false;
	if (!IN_SHADOW_PASS && see_through.w > 0.0) {
		float edge = lf_see_height() - world.y;
		outline = lf_see_column(world, CAMERA_POSITION_WORLD) && edge >= 0.0 && (edge < line_width || edge / max(fwidth(edge), 1e-4) < 2.0);
	}
	vec3 local = lf_local(world);
	float px = length(fwidth(world.xz));
	ReefSkin s = reef_surface(local, normalize(world_normal), TIME, px);
	ReefSkin nat = s;
	if (reef_art == 7) s.normal = normalize(world_normal);
	art(s, local, fwidth(local.y), px);
	// Watercolour (look 7): the simple wash is the reef as her light shows it (nat): no fine relief, no glow of its
	// own. All that lies under the walls' line is the water's dark wash. Out of her light the reef is held near the
	// water's tone (s), so reef and water part only faintly until she lights them.
	if (reef_art == 7) {
		vec3 w7 = lf_pattern(local);
		float wk = art_water(local);
		vec3 wash = art_wash(w7, reef_water_deep, reef_murk);
		s.rough = 0.95;
		nat = s;
		nat.albedo = mix(s.albedo, wash * 0.3, wk);
		s.albedo = mix(mix(wash * 1.5, s.albedo, 0.16) * 0.4, wash * 0.3, wk);
		s.emission = mix(mix(wash * 1.5, nat.albedo, 0.16) * 0.55, wash * 0.8, wk);
		nat.emission = s.emission;
	}
	float show = reef_show_skin(s, nat, world, rs_eye(world, CAMERA_POSITION_WORLD, INV_VIEW_MATRIX, PROJECTION_MATRIX));
	float dark = door_count > 0 ? door_dark(local) : 0.0;
	s.albedo *= 1.0 - 0.95 * dark;
	s.emission *= 1.0 - dark;
	s.caustic *= 1.0 - dark;
	// The caustics ride to light() in BACKLIGHT (this shader does its own lighting, so nothing else reads it).
	// (And how much the showcase shows it as it is, in .y: lit plainly there, not in the drawn look's steps.)
	// (.z: the see floor, lit as the open floor is, out of the rock's shadow over it.)
	// The deep under an open level's water: the volume's rock fading into the deep water over the view's lower half
	// (reef_volume), else what lies under a level's plane.
	float mist = reef_volume > 0.5 ? smoothstep(reef_plane_y - 4.0, reef_plane_y - reef_view.x, world.y) : smoothstep(-1.4, -6.0, world.y);
	s.albedo = mix(s.albedo, reef_water_deep * 0.6, mist * 0.85);
	s.emission = mix(s.emission, reef_water_deep * 0.4, mist * 0.8);
	s.caustic *= 1.0 - mist;
	if (reef_volume > 0.5 && !IN_SHADOW_PASS) {
		// The dissolved rock murked toward the deep water, its contour seen edge-on dashed in.
		float gone = lf_reef_dissolved(world, FRAGCOORD.xy);
		if (gone > 0.0) {
			float dash = smoothstep(0.49, 0.59, sin(dot(FRAGCOORD.xy, vec2(0.36, 0.22))));
			float contour = 1.0 - smoothstep(0.07, 0.29, abs(dot(normalize(world_normal), reef_camera_back)));
			vec3 murk = mix(reef_water_deep, s.albedo, 0.7) + reef_rock * 0.5 * contour * dash;
			s.albedo = mix(s.albedo, murk, gone);
			s.emission = mix(s.emission, mix(reef_water_deep * 0.4, s.emission, 0.7), gone);
		}
		// Her layer's line, over the murk: the rock a little brighter there, no hue of its own.
		float line = 0.6 * lf_reef_line(world);
		s.albedo = mix(s.albedo, reef_rock * 1.6, line);
		s.emission = mix(s.emission, reef_rock * 1.6, line);
	}
	BACKLIGHT = vec3(s.caustic * 1.5, reef_art == 7 ? 0.0 : show, see_floor);
	ALBEDO = s.albedo;
	EMISSION = s.emission;
	NORMAL = normalize((VIEW_MATRIX * vec4(s.normal, 0.0)).xyz);
	// (Lantern look: roughness 0 marks rock for the post, topdown_post's study_rock; light() adds no sheen there.)
	ROUGHNESS = passage_clear_water ? 0.0 : s.rough;
	// Matte: next to no reflection of the water's light.
	SPECULAR = passage_clear_water ? 0.0 : 0.06;
	if (outline) {
		// Unlit, flat: the cut's edge a line in the cap's ink.
		ALBEDO = vec3(0.0);
		EMISSION = see_line;
		BACKLIGHT = vec3(0.0);
		SPECULAR = 0.0;
		ROUGHNESS = passage_clear_water ? 0.0 : 1.0;
	}
	if (ghost > 0.0) {
		// (Unlit, flat; tagged for the post by its roughness, topdown_post's OUTLINE_TAG, which keeps it as drawn.)
		ALBEDO = vec3(0.0);
		EMISSION = (vec3(1.0) - reef_water_deep) * reef_outline * ghost;
		BACKLIGHT = vec3(0.0);
		SPECULAR = 0.0;
		ROUGHNESS = 94.0 / 255.0;
	}
	if (debug_normals) { ALBEDO = vec3(0.0); EMISSION = (s.normal * 0.5 + 0.5) * 0.6; }
	}
}

void light() {
	float plain = clamp(dot(NORMAL, LIGHT), 0.0, 1.0);
	float ndl = mix(art_light(plain), plain, BACKLIGHT.y);
	// The sun also brings the caustics; other lights (her glow) light the reef plainly.
	float extra = LIGHT_IS_DIRECTIONAL ? BACKLIGHT.x : 0.0;
	float att = LIGHT_IS_DIRECTIONAL && BACKLIGHT.z > 0.5 ? 1.0 : ATTENUATION;
	DIFFUSE_LIGHT += (ndl + extra) * att * LIGHT_COLOR / PI;
	// Her light (and other near lights) leaves only a faint dull sheen on the matte rock and sand.
	if (!LIGHT_IS_DIRECTIONAL && !passage_clear_water) {
		vec3 hv = normalize(LIGHT + VIEW);
		float spec = pow(clamp(dot(NORMAL, hv), 0.0, 1.0), 10.0) * (1.0 - ROUGHNESS) * ndl;
		SPECULAR_LIGHT += spec * ATTENUATION * LIGHT_COLOR * 0.4;
	}
}
