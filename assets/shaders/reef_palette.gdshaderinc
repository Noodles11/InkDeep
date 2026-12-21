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
// (0.388.0) How far she is under the overhang (0..1, TopDownMain: ReefStreamer.Overhead): the water and rock take the
// deepest depth's colours, and the sheets under her fade from the bottom up (reef_fog_end).
global uniform float reef_overhang;
float reef_tone() { return mix(reef_depth_tone, 1.0, reef_overhang); }
// (0.398.0) The overhang's shade by place (TopDownMain.StepOverhangShade: ReefStreamer.OverheadField, a map's point
// rect): at each point the share of the water round it the overhang covers, blurred over a few metres, so the dark
// deepens the further in under it a point lies and an opening in it (its mouth, a hole) lets a soft light down, seen
// from under it or from outside alike.
global uniform sampler2D reef_overhang_map : filter_linear, repeat_disable;
global uniform vec4 reef_overhang_rect;
global uniform bool reef_overhang_on;
float reef_overhang_at(vec2 at) {
	if (!reef_overhang_on) return 0.0;
	vec2 uv = (at - reef_overhang_rect.xy) / reef_overhang_rect.zw;
	if (any(lessThan(uv, vec2(0.0))) || any(greaterThan(uv, vec2(1.0)))) return 0.0;
	return texture(reef_overhang_map, uv).r;
}
const float REEF_TONE_PER_METRE = 0.1 / 8.0;
vec3 reef_by_tone(float tone, vec3 shallows, vec3 middle, vec3 bottom) {
	float t = clamp(tone, -0.6, 1.0);
	return t < 0.5 ? mix(shallows, middle, t * 2.0) : mix(middle, bottom, t * 2.0 - 1.0);
}
vec3 reef_by_depth(vec3 shallows, vec3 middle, vec3 bottom) { return reef_by_tone(reef_tone(), shallows, middle, bottom); }
// The cool rock at a tone (sand, slate sage, dusk indigo), and the gold it turns in her light (w), the same at every depth.
vec3 reef_cool_rock(float tone) { return clamp(reef_by_tone(tone, vec3(0.30, 0.43, 0.36), vec3(0.13, 0.26, 0.225), vec3(0.06, 0.035, 0.25)), 0.0, 1.0); }
#define REEF_PLANE_ROCK(w) mix(reef_cool_rock(reef_tone()), vec3(0.50, 0.36, 0.12), w)
// (0.339.0) The open deep, past the deepest drawn sheet: (0.368.0) its own sea navy, lighter where her light falls,
// never warm; (0.377.0) a deep turquoise in the first depths, a dark indigo at the bottom.
#define REEF_OPEN(w) mix(reef_by_depth(vec3(0.006, 0.055, 0.085), vec3(0.011, 0.036, 0.068), vec3(0.008, 0.005, 0.045)), reef_by_depth(vec3(0.016, 0.12, 0.16), vec3(0.026, 0.085, 0.14), vec3(0.022, 0.012, 0.13)), w)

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
// (0.388.0) Under the overhang only two sheets show under her: the fog ends at the third (3 × 1.75 m, REEF_SHEET_STEP),
// lifted from the bottom up as she swims under it.
float reef_fog_end() { return mix(REEF_FOG_END, 5.25, reef_overhang); }
float reef_layer_fog(float under) {
	float t = clamp(under / reef_fog_end(), 0.0, 1.0);
	// (0.368.0: t^1.1, was t^1.5: each sheet down a clear step nearer the water, aerial perspective.)
	// (0.376.0: 0.99 × t^0.85, the fog specks gone: the sheets fade on their own, a little faster, the deepest drawn
	// (18 m and under) 1% seen, so something is still felt there though it no longer shows.)
	// (0.390.0: 0.75 × t^0.85, the deepest (21 m; (0.394.0) 10.5 m) a quarter seen, a blurred backdrop to the rock over
	// it; under the overhang still 1%.)
	return mix(0.75, 0.99, reef_overhang) * pow(t, 0.85);
}

// (lit: how much light falls there, 0..1: reef_warm.)
vec3 reef_open(float lit) { return reef_drained(REEF_OPEN(reef_warm(lit))); }

// (0.367.0) A sheet lies REEF_SHEET_STEP m over the next (ReefField.Band / PaperReefMask.Sheets): a sheet's outline and
// hatching take the colour of the sheet under it (reef_layer_colour(under + REEF_SHEET_STEP)).
const float REEF_SHEET_STEP = 1.75;

vec3 reef_layer_colour(float under, float lit) {
	float w = reef_warm(lit);
	// (0.378.0) Each sheet the rock of its own depth (the run's pace, REEF_TONE_PER_METRE), gold in her light; under her
	// plane fading into the open deep the lower it lies.
	vec3 c = mix(reef_cool_rock(reef_tone() + under * REEF_TONE_PER_METRE), vec3(0.50, 0.36, 0.12), w);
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
