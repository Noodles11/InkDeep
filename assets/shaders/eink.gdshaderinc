#ifndef EINK_INC
#define EINK_INC

// (0.430.0) E-ink: what none of Clementine's light falls on (her beam, her glow, the lumens) is shown as electronic paper
// shows a picture: no colour, a few greys from ink to a dim matt paper, the steps between them dotted. Her light alone
// brings the colours out. With no colour left, depth is told by light and shade: a tone for each sheet
// (eink_sheet), the shadow a higher sheet throws on a lower one and the lit rim that faces the light (eink_relief,
// paper_water), and dots that lie on their own sheet, so the sheets still slide over each other (eink_threshold).
// Every shader that draws the reef reads its look here.
#include "res://assets/shaders/reef_palette.gdshaderinc"

// Blue noise: no two dots clump, no pattern shows.
#ifndef REEF_DISSOLVE_NOISE
#define REEF_DISSOLVE_NOISE
global uniform sampler2D reef_dissolve_noise : filter_nearest, repeat_enable;
#endif

// (Linear.) The paper is dim: nothing out-glows her.
const vec3 EINK_INK = vec3(0.0085, 0.009, 0.0098), EINK_PAPER = vec3(0.40, 0.395, 0.37);
// How many steps of grey from ink to paper.
const float EINK_STEPS = 8.0;
// The tone (0 ink .. 1 paper, as the eye sees it) of her plane's rock, of the lowest sheet drawn, of the open deep.
const float EINK_NEAR = 0.94, EINK_FAR = 0.50, EINK_OPEN = 0.43;
// How much of another light's colour (a crystal's, a coral's) the paper takes on.
const float EINK_TINT = 0.35;

// How much of a point is e-ink by her light there (0..1).
float eink_share(float her_light) { return 1.0 - smoothstep(0.03, 0.4, her_light); }

// A sheet's own tone, `under` metres under her plane (over it, negative): each a clear step darker the lower it lies.
float eink_sheet(float under) {
	return mix(EINK_NEAR, EINK_FAR, pow(clamp(under / REEF_FOG_END, 0.0, 1.0), 0.75));
}

// What the light there (linear, 1 the paint as it is) leaves of a tone. The eye's own curve and never nothing: the reef
// stays legible in the dark, as a page does.
float eink_light(vec3 light) {
	return mix(0.30, 1.0, pow(clamp(dot(light, vec3(0.2126, 0.7152, 0.0722)), 0.0, 1.0), 0.6));
}

// A pixel's threshold for the dots (0..1). `shift`: whole pixels its sheet has slid on the screen.
float eink_threshold(vec2 frag, vec2 shift) {
	vec2 size = vec2(textureSize(reef_dissolve_noise, 0));
	// (Never 0 or 1: a cover of nothing draws no dot, a full one leaves no hole.)
	return clamp(texelFetch(reef_dissolve_noise, ivec2(mod(floor(frag) + shift, size)), 0).r, 0.004, 0.996);
}

// A tone in ink on paper (linear).
vec3 eink(float tone, float threshold) {
	float level = floor(clamp(tone, 0.0, 1.0) * EINK_STEPS + threshold) / EINK_STEPS;
	return mix(EINK_INK, EINK_PAPER, pow(level, 2.2));
}

// Another light's colour as the paper takes it on.
vec3 eink_tint(vec3 light) {
	float most = max(light.r, max(light.g, light.b));
	return most > 1e-4 ? mix(vec3(1.0), light / most, EINK_TINT) : vec3(1.0);
}

// A thing on the reef with a colour of its own (a fish, a strand of kelp), as e-ink: its lightness alone, smooth (dots
// would crawl over what moves).
vec3 eink_body(vec3 colour, vec3 light) {
	float tone = pow(clamp(dot(colour, vec3(0.2126, 0.7152, 0.0722)) * 1.6, 0.0, 1.0), 1.0 / 2.2) * eink_light(light);
	return mix(EINK_INK, EINK_PAPER, pow(tone, 2.2)) * eink_tint(light);
}

// The least a solid thing that stands on the reef (a wreck's hull, a shell) shows out of her light: a tone of paper by
// which way it faces (a normal in the world), so it is a form in the dark and not a hole.
vec3 eink_solid(vec3 normal, vec3 light) {
	float facing = clamp(dot(normal, normalize(vec3(-0.5, 0.75, -0.45))), 0.0, 1.0);
	return mix(EINK_INK, EINK_PAPER, pow(mix(0.4, 0.95, facing) * eink_light(light), 2.2)) * eink_tint(light);
}

// A linear colour as the screen shows it, for what is drawn after the world's tone curve (as paper_actor_display).
vec3 eink_display(vec3 linear_colour) {
	vec3 c = max(linear_colour * 0.84, vec3(0.0));
	c = clamp((c * (2.51 * c + 0.03)) / (c * (2.43 * c + 0.59) + 0.14), vec3(0.0), vec3(1.0));
	return mix(12.92 * c, 1.055 * pow(c, vec3(1.0 / 2.4)) - 0.055, step(vec3(0.00313), c));
}

#endif
