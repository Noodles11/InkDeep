// A ruby murkling's shell (murkling_ruby.gdshader), and a ripple of its outline (murkling_ripple.gdshader, RIPPLE):
// black, light-drinking, with a faint line round its silhouette in the reef border's hue, turning the red of its core
// as it wakes (`red`, 0.154.0). Its core is not drawn here: a light mote of its own (light_mote.gdshader).
// Its body bends as the liquid murklings' did (0.154.0, as murkling.gdshaderinc bends them):
// - `pull` (aim, a unit way in the water's plane): its wind-up, the slingshot. Below naught it bends back away from its
//   aim into a C, its middle hauled back, its tips left reaching toward her, trembling; above naught the snap forward.
// - `tear` (swim, its way): flung at her, a tear drop, round and thick at the front toward her, drawn out behind into a
//   tapering tail whose end dissolves in an ordered dither (a 4x4 Bayer grid) as it flies.
// A ripple is the same body grown a little (its scale) drawn only as its outline in red, fading out (`fade`).

instance uniform vec3 aim = vec3(0.0, 0.0, 1.0);
instance uniform float pull = 0.0;
instance uniform vec3 swim = vec3(0.0, 0.0, 1.0);
instance uniform float tear = 0.0;
instance uniform float seed = 0.0;
instance uniform float red = 0.0;
instance uniform float fade = 1.0;
// Struck by her light (0.155.0): the shell filled with her light's colour for a beat (1 → 0); the core is not.
instance uniform float hit = 0.0;
global uniform vec3 her_light;
uniform float outline = 0.4;
uniform float outline_bright = 0.62;
uniform float dither_cell = 2.0;
global uniform vec3 reef_grade;

varying float v_tail;

float bayer4(vec2 p) {
	ivec2 i = ivec2(mod(p, 4.0));
	int b[16] = int[](0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5);
	return (float(b[i.y * 4 + i.x]) + 0.5) / 16.0;
}

void vertex() {
	vec3 p = normalize(VERTEX);
	v_tail = 0.0;
	if (pull != 0.0) {
		vec3 A = normalize(aim);
		float a = dot(p, A);
		vec3 P = normalize(vec3(-A.z, 0.0, A.x));
		float l = clamp(dot(VERTEX, P), -1.0, 1.0);
		float arch = 1.0 - l * l;
		float back = max(-pull, 0.0), fwd = max(pull, 0.0);
		VERTEX -= A * back * arch * (0.8 + 1.5 * max(a, 0.0));
		VERTEX -= A * dot(VERTEX, A) * back * 0.3;
		VERTEX += P * l * back * 0.3;
		VERTEX.y *= 1.0 - 0.15 * back;
		VERTEX += NORMAL * sin(TIME * 70.0 + seed * 9.0 + dot(p, vec3(5.0, 3.0, 4.0))) * 0.08 * back * back;
		VERTEX += A * fwd * arch * (0.8 + 1.4 * max(-a, 0.0));
		VERTEX -= A * dot(VERTEX, A) * fwd * 0.2;
		VERTEX += P * l * fwd * 0.12;
	}
	if (tear > 0.0) {
		vec3 S = normalize(swim);
		float behind = dot(p, -S);
		float k = smoothstep(-0.1, 1.0, behind);
		vec3 lat = VERTEX - S * dot(VERTEX, S);
		VERTEX -= S * tear * 1.7 * k * k;
		VERTEX -= lat * tear * 0.8 * k;
		VERTEX.y *= 1.0 - 0.4 * tear * k;
		v_tail = tear * k;
	}
}

void fragment() {
	// Its tail's end dissolves as it flies.
	if (v_tail > 0.0 && bayer4(floor(FRAGCOORD.xy / dither_cell)) < smoothstep(0.35, 0.95, v_tail)) discard;
	float facing = max(dot(normalize(NORMAL), VIEW), 0.0);
	vec3 hue = mix(reef_grade / max(max(reef_grade.r, max(reef_grade.g, reef_grade.b)), 1e-3) * outline_bright * outline,
		vec3(1.0, 0.12, 0.16) * 1.3, red);
#ifdef RIPPLE
	float sil = 1.0 - smoothstep(1.0, 3.0, facing / max(fwidth(facing), 1e-4));
	if (sil < 0.05) discard;
	ALBEDO = hue;
	ALPHA = sil * fade;
#else
	float sil = 1.0 - smoothstep(0.8, 2.0, facing / max(fwidth(facing), 1e-4));
	ALBEDO = mix(hue * sil, her_light, clamp(hit, 0.0, 1.0));
	ALPHA = 1.0;
#endif
}
