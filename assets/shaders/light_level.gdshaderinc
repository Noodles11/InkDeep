#ifndef LIGHT_LEVEL_INC
#define LIGHT_LEVEL_INC

// (0.417.0) How much light reaches a point of her plane, from every source, in one rule: the light from above (less under
// a roof and an overhang), the point lights, her beam. The water's paint (reveal_paint) and the light map (light_map)
// both read it here, so they cannot disagree. A source added here lights both.
#include "res://assets/shaders/reef_darkness.gdshaderinc"
#include "res://assets/shaders/reef_palette.gdshaderinc"

global uniform float reef_volume;
uniform bool beam_in_open_water = false;
uniform bool dark_arena = false;

// (0.388.0) Under the overhang what no light reaches keeps only 1 - OVERHANG_DARK of the half it keeps elsewhere.
const float OVERHANG_DARK = 0.85;
// (0.419.0) How far a lumen's plain light (reef_plain_lit) lifts the dark where it falls (0.361.0: it only brightened the
// paint).
const float LUMEN_LIFT = 0.4;
// (0.419.0) The other lights (a crystal, a coral, a spring) lift the dark no further than this, so nothing out-glows her.
const float POINT_LIFT = 0.4;

// (0.420.0) How far the light spring's hole's (reef_well, reef_darkness) daylight and the banked light (her own, so warm) lift the dark under it.
const float WELL_DAY = 0.4, WELL_LIFT = 0.8;
const vec3 WELL_GOLD = vec3(1.0, 0.89, 0.66);

// What falls through the hole at a point: x the day (0..1), y the banked light, only where the disc of
// light stands over the hole: an eclipse the other way round. (0.421.0) Both soft at the rim (WELL_SOFT m), the gonads
// left dark in the disc.
const float WELL_SOFT = 1.0;
vec2 reef_well_light(vec2 at) {
	if (reef_well.w <= 0.0) return vec2(0.0);
	float off = distance(at, reef_well.xy) - reef_well.z;
	if (off > 0.2) return vec2(0.0);
	vec2 in_disc = at - reef_well_moon.xy;
	float rim = 1.0 - smoothstep(0.2 - WELL_SOFT, 0.2, max(off, length(in_disc) - reef_well.z));
	return vec2((1.0 - smoothstep(0.2 - WELL_SOFT, 0.2, off)) * reef_well.w,
		rim * reef_well_moon.z * (1.0 - reef_well_gonads(in_disc / reef_well.z)));
}

// (0.349.0) How much of her light falls at a point of her plane for the reef's colour (0..1): her beam's, her glow's and
// the lumens' (Clementine's light; a crystal's does not warm it), (0.420.0) and what she has banked in the spring.
float reef_paint_lit(vec2 at, vec4 beam) {
	return max(max(reef_light_coverage(beam.a), reef_warm_lit(at)), WELL_LIFT * reef_well_light(at).y);
}

// (0.361.0) The lumens' plain light at a point (0..1, listed with a negative strength): it lifts the dark where it
// falls and does not warm the reef's colour.
float reef_plain_lit(vec2 at) {
	float lit = 0.0;
	for (int i = 0; i < reef_warm_count; i++) {
		vec4 l = texelFetch(reef_warm_lights, ivec2(i, 0), 0);
		if (l.w >= 0.0) continue;
		lit = max(lit, -l.w * (1.0 - smoothstep(0.35 * l.z, l.z, distance(at, l.xy))));
	}
	return lit;
}

struct ReefLight {
	vec3 gain; // the light and its colour, what the paint is multiplied by: 0 pitch dark, 1 the paint as it is, over 1 brighter
	vec3 haze; // the light seen in the water itself, added over the paint
	float direct; // how much of it is a light at her plane, not the light from above (0..1)
};

// (0.419.0) `day`: the light from above in the open there: reef_daylight() for what is painted evenly bright (the water,
// the reef, the map); 1 for a thing whose own paint already carries its depth's dark (the 3D pass's objects).
ReefLight reef_light_at(vec2 at, vec4 beam, vec3 beam_hue, float day) {
	// (0.398.0) The overhang's shade where the point lies (reef_overhang_at), no longer how far she is under it.
	float overhang = reef_overhang_at(at);
	vec4 point_light = reef_darkness_on ? reef_point_light(at) : vec4(0.0);
	float sky = reef_from_above(at);
	float other = POINT_LIFT * (1.0 - exp(-point_light.a)), strength = other + beam.a;
	vec3 hue = (point_light.rgb / max(point_light.a, 1e-4) * other + beam_hue * beam.a) / max(strength, 1e-4);
	// (0.419.0: her glow's and the lumens' own light lift the dark too, as every other light does.)
	float coloured = reef_light_coverage(strength);
	vec2 well = reef_well_light(at);
	float direct = max(max(coloured, WELL_LIFT * well.y), max(reef_warm_lit(at), LUMEN_LIFT * reef_plain_lit(at)));
	// (0.419.0: a light's colour tints all it lights, under the open sky as under a roof.)
	vec3 tint = mix(vec3(1.0), hue, (other * 0.75 * smoothstep(0.0, 0.2, other) + beam.a * 0.75 * coloured) / max(strength, 1e-4));
	tint *= mix(vec3(1.0), WELL_GOLD, well.y * (1.0 - reef_light_coverage(beam.a)));
	// (0.297.0) On the minimal reef the rock (only the rock: not the water, not a creature) is a little desaturated out of
	// her beam; the beam gives it back its full colour where it falls (0.349.0: and her glow and a lumen's light, as
	// reef_paint_lit tells the palette).
	// (0.368.0: no longer: the world is greyed once, in paper_water's three tiers.)
	// (The minimal reef keeps more of its unlit rock (0.297.0: half), so its contours still show, if barely, in the
	// darkest depths.)
	float above = day * mix(dark_arena ? 0.0 : 0.5 * (1.0 - OVERHANG_DARK * overhang), 1.0, sky);
	above = max(above, day * WELL_DAY * well.x);
	vec3 gain = mix(above, 1.0, direct) * tint;
	// (Look 8, 0.270.0: the lights mostly cut the dark away, the sheet seen as it is; a breath of their glow, half of
	// her beam's, so her light stays the warm one on the sea-green paper.)
	bool sheet = reef_volume > 0.5;
	// (0.419.0: her beam shows the bright paint as it is, no longer brightened by it; its haze 0.18, was 0.5 over a black
	// water.)
	return ReefLight(gain, beam.rgb * REEF_LIGHT_WARMTH * (sheet ? 0.18 : 1.0)
		+ point_light.rgb * (0.16 / (1.0 + 0.20 * point_light.a)) * (sheet ? 0.2 : 1.0)
		+ WELL_GOLD * (0.07 * well.y), direct);
}

#endif
