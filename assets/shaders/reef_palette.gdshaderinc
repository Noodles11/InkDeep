#ifndef REEF_PALETTE_INC
#define REEF_PALETTE_INC

// (0.368.0) The view's palette in one place (docs/superpowers/specs/2026-12-19-cool-water-gold-light-palette-design.md):
// the reef's colour by depth and light, and the named roles every pass reads. reef_drained needs reef_menace declared by
// the includer.

// (0.281.0) The minimal reef's colour by its depth under her plane (linear): her plane's rock a muted green; under it
// the layers run from a sea green through teal to a deep blue 18 m down, past which the open deep is darker still.
// Flat colour (no flecks since a later 0.281.0 pass); the corruption drains it toward grey.
// (0.339.0) Two palettes: warm (ochre rock at her plane, rust, rose and plum down to 18 m) and cool (the sea green to
// deep blue above). (0.349.0) Mixed by the light (w: 1 warm): where her glow, her beam or a lumen's light falls the reef
// is warm, out of it cool. The F1 menu (the reef_palette global, DebugMenu) can hold one: 0 by her light (the
// default), 1 cool, 2 warm.
global uniform int reef_palette;
float reef_warm(float lit) { return reef_palette == 1 ? 0.0 : reef_palette == 2 ? 1.0 : clamp(lit, 0.0, 1.0); }
// (0.368.0) Cool water, gold light: out of her light an analogous cool run (slate-sage rock at her plane, slate-teal
// under it sinking into a sea-navy water; a pale cool sage over her); in her light the rock turns gold (her light is the
// one warm colour, the complement of the water's blue), the deeper sheets less so, and the water only a lighter navy.
// (0.377.0) The cool run by the dive's depth (reef_depth_tone, TopDownMain.ApplyLook: 0 at Depth 1, 1 at the deepest):
// in the first depths underwater sand under clear turquoise water (her plane's rock a pale sea-lit sand, the sheets
// under it sinking through turquoise); halfway down the 0.368.0 slate-sage and sea navy; at the bottom a darker indigo.
// (0.378.0) The dive drawn whole by depth in metres: tone is a depth's (TopDownMain.SetDepthTone, eased through a dive),
// and a sheet `under` metres down is the rock of the depth that many metres deeper, the run's own pace:
// REEF_TONE_PER_METRE, a depth's step (1/10) over the LevelDrop (8 m) between two depths. Over her plane the same pace
// runs upward, past the first depths' sand toward a paler one.
global uniform float reef_depth_tone;
// (0.388.0) How far she is under the overhang (0..1, TopDownMain: ReefStreamer.Overhead): it fades from over her
// (passage_frame). (0.416.0) Nothing else follows it: the water past the overhang keeps its colours and its sheets, so
// it shines in from under it; only the overhang's own shade darkens, where it lies (reef_overhang_at).
global uniform float reef_overhang;
const float REEF_TONE_PER_METRE = 0.1 / 8.0;
vec3 reef_by_tone(float tone, vec3 shallows, vec3 middle, vec3 bottom) {
	float t = clamp(tone, -0.6, 1.0);
	return t < 0.5 ? mix(shallows, middle, t * 2.0) : mix(middle, bottom, t * 2.0 - 1.0);
}
vec3 reef_by_depth(vec3 shallows, vec3 middle, vec3 bottom) { return reef_by_tone(reef_depth_tone, shallows, middle, bottom); }
// The cool rock at a tone (sand, slate sage, dusk indigo), and the gold it turns in her light (w), the same at every depth.
// (0.419.0) Painted evenly bright, as under full light, at every depth: how dark a depth is, a sheet under her or the open
// deep is the light's to say (reef_daylight, reef_day_under; light_level.gdshaderinc), never the paint's.
const vec3 REEF_GOLD_ROCK = vec3(0.68, 0.50, 0.19);
vec3 reef_cool_rock(float tone) { return clamp(reef_by_tone(tone, vec3(0.42, 0.59, 0.50), vec3(0.29, 0.54, 0.47), vec3(0.27, 0.19, 0.78)), 0.0, 1.0); }
// (0.339.0) The open deep, past the deepest drawn sheet: (0.368.0) its own sea navy, lighter where her light falls,
// never warm; (0.377.0) a deep turquoise in the first depths, a dark indigo at the bottom.
// (0.419.0: a bright one; in her light as bright, only warmer, so her beam does not turn blue over it.)
#define REEF_OPEN(w) mix(reef_by_depth(vec3(0.045, 0.34, 0.48), vec3(0.10, 0.33, 0.58), vec3(0.14, 0.09, 0.62)), reef_by_depth(vec3(0.21, 0.27, 0.21), vec3(0.23, 0.25, 0.22), vec3(0.23, 0.18, 0.31)), w)

// (0.419.0) The light from above at her plane by the dive's depth (0..1, 1 the paint as it is): the whole of a depth's
// darkness. Under her plane the water takes more of it, the lower a sheet lies (reef_day_under), and the open deep keeps
// only REEF_DAY_OPEN of it.
float reef_daylight() { return reef_by_depth(vec3(0.72), vec3(0.50), vec3(0.32)).x; }
const float REEF_DAY_SHEETS = 0.5, REEF_DAY_OPEN = 0.2;

// (0.368.0) The view's named roles (linear), every pass reading them here.
const vec3 REEF_RIM_GOLD = vec3(0.80, 0.57, 0.25);    // a rim catching her light (her plane's and the sheets' lines)
const vec3 REEF_CAVE_MOUTH = vec3(0.62, 0.79, 0.82);  // a cave's mouth: a cool white, an opening, not a light
const vec3 REEF_SHADOW = vec3(0.002, 0.0065, 0.012);  // what the sheets over her cast and veil: deep navy, not black
const vec3 REEF_HAZE = vec3(0.35, 0.48, 0.53);        // the fog's grain over her plane: a pale cool haze
const vec3 REEF_LIGHT_WARMTH = vec3(1.0, 0.88, 0.66); // her beam's own light warmed toward her gold (#ffcf7a), any hue
const vec3 REEF_VIGNETTE = vec3(0.002, 0.007, 0.013); // the screen's edges darken into the water, not into black

// (A level's menace drains the reef's colour toward grey: (0.377.0) at most half as much as before, 0.6 × it, so the
// deep depths keep their indigo.)
vec3 reef_drained(vec3 c) {
	return mix(c, vec3(dot(c, vec3(0.2126, 0.7152, 0.0722))), clamp(reef_menace * 0.6, 0.0, 1.0));
}

// (0.341.0) A fog thickening with the depth (t: under her plane over the fog's end), the deepest sheet all but gone into
// the open deep's colour (0.338.0: the last stretch sinks into it whole, so a sheet entering the view does not pop in).
// (0.345.0: back to 0.341.0's 18 m after 0.344.0's 8.75 m hid what lay under the fourth sheet; those are blurred instead.)
// (0.390.0: 21 m, the twelfth sheet under her; (0.394.0) 10.5 m, the sixth.)
const float REEF_FOG_END = 10.5;
float reef_layer_fog(float under) {
	float t = clamp(under / REEF_FOG_END, 0.0, 1.0);
	// (0.368.0: t^1.1, was t^1.5: each sheet down a clear step nearer the water, aerial perspective.)
	// (0.376.0: 0.99 × t^0.85, the fog specks gone: the sheets fade on their own, a little faster, the deepest drawn
	// (18 m and under) 1% seen, so something is still felt there though it no longer shows.)
	// (0.390.0: 0.75 × t^0.85, the deepest (21 m; (0.394.0) 10.5 m) a quarter seen, a blurred backdrop to the rock over
	// it.)
	return 0.75 * pow(t, 0.85);
}

// (lit: how much light falls there, 0..1: reef_warm.)
vec3 reef_open(float lit) { return reef_drained(REEF_OPEN(reef_warm(lit))); }
// (0.419.0) What is left of the light from above `under` metres under her plane (1 at and over it), and a light at her
// plane (direct, 0..1) lights whole.
float reef_day_under(float under, float direct) {
	return mix(mix(1.0, REEF_DAY_SHEETS, pow(clamp(under / REEF_FOG_END, 0.0, 1.0), 0.85)), 1.0, direct);
}
// (0.419.0) What hangs in the water (a fish, a strand) `under` metres under her plane, sinking into the open deep behind
// it as that is lit.
vec3 reef_sunk(vec3 col, float under, float direct) {
	return mix(col * reef_day_under(under, direct), REEF_OPEN(reef_warm(direct)) * mix(REEF_DAY_OPEN, 1.0, direct), reef_layer_fog(under));
}

// (0.367.0) A sheet lies REEF_SHEET_STEP m over the next (ReefField.Band / PaperReefMask.Sheets): a sheet's outline and
// hatching take the colour of the sheet under it (reef_layer_colour(under + REEF_SHEET_STEP)).
const float REEF_SHEET_STEP = 1.75;

vec3 reef_layer_colour(float under, float lit) {
	float w = reef_warm(lit);
	// (0.378.0) Each sheet the rock of its own depth (the run's pace, REEF_TONE_PER_METRE), gold in her light; under her
	// plane fading into the open deep the lower it lies.
	vec3 c = mix(reef_cool_rock(reef_depth_tone + under * REEF_TONE_PER_METRE), REEF_GOLD_ROCK, w);
	if (under <= 0.0) return reef_drained(c);
	return reef_drained(mix(c, REEF_OPEN(w), reef_layer_fog(under)));
}

// (0.349.0) Her glow and the lumens near her (ReefWarmLights: each x, z, reach, strength), on every level.
global uniform sampler2D reef_warm_lights : filter_nearest, repeat_disable;
global uniform int reef_warm_count;

// (0.368.0) How much of her own light (her glow, the lumens' warm lights: ReefWarmLights) falls at a point of her plane.
float reef_warm_lit(vec2 at) {
	float lit = 0.0;
	for (int i = 0; i < reef_warm_count; i++) {
		vec4 l = texelFetch(reef_warm_lights, ivec2(i, 0), 0);
		if (l.w <= 0.0) continue;
		lit = max(lit, l.w * (1.0 - smoothstep(0.35 * l.z, l.z, distance(at, l.xy))));
	}
	return lit;
}

#endif
