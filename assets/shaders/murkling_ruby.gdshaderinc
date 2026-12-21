// A ruby murkling's shell (murkling_ruby.gdshader), and a ripple of its outline (murkling_ripple.gdshader, RIPPLE):
// black, light-drinking, with a faint line round its silhouette in the reef border's hue, turning the red of its core
// as it wakes. The core's growing light is clipped to the shell. Its small bright heart is a separate light mote.
// The original liquid shell bends and stretches with its attack. Contoured shells carry their shape in the mesh.
// - `pull` (aim, a unit way in the water's plane): its wind-up, the slingshot. Below naught it bends back away from its
//   aim into a C, its middle hauled back, its tips left reaching toward her, trembling; above naught the snap forward.
// - `tear` (swim, its way): flung at her, a tear drop, round and thick at the front toward her, drawn out behind into a
//   tapering tail whose end dissolves in an ordered dither (a 4x4 Bayer grid) as it flies.
// A ripple is the same body grown a little (its scale) drawn only as its outline in red, fading out (`fade`); an elite's
// outline (0.358.0) is a ripple held still in the colour its `rating` gives (violet).

#ifndef PAPER_CANVAS
instance uniform vec3 aim = vec3(0.0, 0.0, 1.0);
#else
#include "res://assets/shaders/paper_actor_occlusion.gdshaderinc"
instance uniform vec3 actor_pose = vec3(0.0, 1.0, 0.0); // height, rim scale, morph weight
#endif
instance uniform float pull = 0.0;
instance uniform vec3 swim = vec3(0.0, 0.0, 1.0);
instance uniform float tear = 0.0;
instance uniform float seed = 0.0;
instance uniform float red = 0.0;
// (0.229.0) Being woken by her light (Aware): its outline in the ripples' gold, all round (0..1).
instance uniform float wake = 0.0;
// (0.259.0) Its threat band's colour (green, red, burgundy-purple), a its strength: its outline, asleep or woken.
instance uniform vec4 rating = vec4(0.0);
instance uniform float fade = 1.0;
// Struck by her light (0.155.0): the shell filled with her light's colour for a beat (1 → 0); the core is not.
instance uniform float hit = 0.0;
instance uniform float backwake = 0.0;
// Its shell's form (0.259.0, one slot for the two flags it was): 0 liquid, 1 contoured, 2 contoured and tetrahedral.
#ifndef PAPER_CANVAS
instance uniform float form = 0.0;
#define contoured step(0.5, form)
#define tetrahedral step(1.5, form)
// An elite's open side ripples and frays as it pulls.
instance uniform float suck = 0.0;
#endif
// Damage fill, core arrangement (feeding, single, magnet, dividing), and scale relative to the shell.
instance uniform vec3 core_look = vec3(0.0, 0.0, 1.0);
instance uniform vec4 core_spots = vec4(0.0);
instance uniform vec4 dash_cue = vec4(0.0);
uniform float outline = 0.4;
uniform float outline_bright = 0.62;
uniform float dither_cell = 2.0;
global uniform vec3 reef_grade;
// (0.201.0) In her light its outline kindles as the reef's line does (reef_plane_line): lit_rim_px wider and lit_rim
// times brighter, in its own colour, fading in over her light's edge, so its shape reads against the dark water.
uniform float lit_rim = 1.6;
uniform float lit_rim_px = 1.2;
// (0.354.0) Its outline drawn this much wider (pixels), so every shell reads clearly.
uniform float edge_px = 1.4;
#include "res://assets/shaders/her_burn.gdshaderinc"
#include "res://assets/shaders/murkling_wake.gdshaderinc"
#include "res://assets/shaders/reef_beam_contact.gdshaderinc"

varying float v_tail;
varying float v_ang;
varying float v_pole;
varying vec2 v_core_plane;
varying vec3 v_shell_point;

float bayer4(vec2 p) {
	ivec2 i = ivec2(mod(p, 4.0));
	int b[16] = int[](0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5);
	return (float(b[i.y * 4 + i.x]) + 0.5) / 16.0;
}

#ifdef PAPER_SHELL
varying vec3 paper_world;
varying vec2 paper_outward;
varying float paper_rim;
varying vec2 paper_point;
void vertex() {
	float morph = backwake > 0.0 ? smoothstep(0.0, 1.0, tear) : (core_look.y == 2.0 ? pull : 0.0);
#ifdef PAPER_CANVAS
	VERTEX += CUSTOM0.zw * actor_pose.z;
	if (core_look.y == 1.0) VERTEX.y += abs(UV.x) * (UV.x < 0.0 ? swim.x : swim.y);
	vec2 world_xz = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
	paper_world = vec3(world_xz.x, actor_pose.x, world_xz.y);
	mat2 basis = mat2(MODEL_MATRIX[0].xy, MODEL_MATRIX[1].xy);
	paper_outward = transpose(inverse(basis)) * normalize(CUSTOM0.xy + CUSTOM1.xy * actor_pose.z + vec2(1e-6));
	paper_rim = mix(CUSTOM1.z, CUSTOM1.w, morph) * actor_pose.y;
	paper_point = VERTEX;
#else
	// The same paddle offsets are applied to the outline used by the CPU beam trace.
	if (core_look.y == 1.0) {
		float fin = UV.x < 0.0 ? swim.x : swim.y;
		VERTEX.z += abs(UV.x) * fin;
	}
	paper_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	paper_outward = (MODEL_NORMAL_MATRIX * NORMAL).xz;
	paper_rim = mix(UV2.x, UV2.y, morph) * length(MODEL_MATRIX[1].xyz);
	paper_point = VERTEX.xz;
#endif
	v_tail = backwake > 0.0 ? UV.x * morph : 0.0;
}
#else
void vertex() {
	if (core_look.y == 1.0) {
		// In the tube, swim.xy is the two paddle offsets. The mesh supplies flex and its slope.
		float fin = UV.x < 0.0 ? swim.x : swim.y;
		VERTEX.z += abs(UV.x) * fin;
		NORMAL = normalize(NORMAL - vec3(UV.y * fin * NORMAL.z, 0.0, 0.0));
	}
	vec3 p = normalize(VERTEX);
	v_tail = 0.0;
	v_ang = atan(p.z, p.x);
	v_pole = smoothstep(0.06, 0.38, VERTEX.z);
	if (suck > 0.0) {
		float w = 0.6 * sin(v_ang * 7.0 + TIME * 9.0 + seed * 4.0) + 0.4 * sin(v_ang * 11.0 - TIME * 13.0 + seed);
		VERTEX += NORMAL * w * 0.035 * suck * v_pole;
	}
	if (backwake > 0.0 && tear > 0.0) {
		// The resting shell is round. Its tail forms on the side opposite its motion.
		vec3 axis = normalize(swim);
		float along = dot(p, axis);
		float behind = smoothstep(0.0, 1.0, -along);
		vec3 flank = VERTEX - axis * dot(VERTEX, axis);
		vec3 drop = axis * along * (0.85 + 1.65 * behind) + flank * (0.74 - 0.6 * behind);
		drop.y *= 0.78;
		float stretch = smoothstep(0.0, 1.0, tear);
		VERTEX = mix(VERTEX, drop, stretch);
		v_tail = behind * 0.88 * stretch;
	}
	if (contoured == 0.0 && pull != 0.0) {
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
	if (contoured == 0.0 && backwake == 0.0 && tear > 0.0) {
		vec3 S = normalize(swim);
		float behind = dot(p, -S);
		float k = smoothstep(-0.1, 1.0, behind);
		vec3 lat = VERTEX - S * dot(VERTEX, S);
		VERTEX -= S * tear * 1.7 * k * k;
		VERTEX -= lat * tear * 0.8 * k;
		VERTEX.y *= 1.0 - 0.4 * tear * k;
		v_tail = tear * k;
	}
	v_core_plane = VERTEX.xz;
	if (tetrahedral > 0.0) {
		// Keep the glowing center round in the view while the facets roll around it.
		v_core_plane = (MODELVIEW_MATRIX * vec4(VERTEX, 0.0)).xy / length(MODELVIEW_MATRIX[0].xyz);
	}
	v_shell_point = VERTEX;
}

#endif

void fragment() {
#ifdef PAPER_CANVAS
	if (paper_actor_hidden(SCREEN_UV, paper_world.y)) discard;
#endif
	// The moving tear frays at the tip in either projection.
	if (v_tail > 0.0 && bayer4(floor(FRAGCOORD.xy / dither_cell)) < smoothstep(0.35, 0.95, v_tail)) discard;
#ifdef PAPER_SHELL
	vec3 world = paper_world;
	vec2 shell_plane = paper_point;
	vec3 shell_point = vec3(paper_point.x, 0.0, paper_point.y);
	// A derivative keeps the line sharp as the view zooms.
	float rim_pixels = paper_rim / max(fwidth(paper_rim), 1e-4);
#else
	float facing = max(dot(normalize(NORMAL), VIEW), 0.0);
	// Pulling: only the edge around the poles frays into the dither.
	if (suck > 0.0) {
		float fray = smoothstep(0.45, 0.95, 1.0 - facing + 0.18 * sin(v_ang * 9.0 + TIME * 12.0 + seed * 3.0));
		if (bayer4(floor(FRAGCOORD.xy / dither_cell)) < suck * v_pole * fray * 0.55) discard;
	}
	vec3 world = (INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).xyz;
	vec2 shell_plane = v_core_plane;
	vec3 shell_point = v_shell_point;
	float bevel_rim = COLOR.r * (1.0 - smoothstep(0.0, 0.14, facing));
#endif
	vec3 rest = mix(reef_grade / max(max(reef_grade.r, max(reef_grade.g, reef_grade.b)), 1e-3) * outline_bright * outline,
		rating.rgb * 0.85, rating.a);
	vec3 hue = mix(rest, mix(vec3(1.0, 0.12, 0.16), rating.rgb, rating.a) * 1.3, red);
	vec3 line_hue = mix(hue, murkling_wake_gold, wake * (1.0 - red));

#ifdef RIPPLE
#ifdef PAPER_SHELL
	float sil = 1.0 - smoothstep(0.35, 2.2, rim_pixels);
#else
	float sil = 1.0 - smoothstep(1.0, 3.0, facing / max(fwidth(facing), 1e-4));
	sil = mix(sil, bevel_rim * 0.8, tetrahedral);
#endif
	if (sil < 0.05) discard;
	vec3 ripple_hue = mix(murkling_alert_red, rating.rgb, rating.a);
#ifdef PAPER_CANVAS
	COLOR = vec4(paper_actor_display(ripple_hue), sil * fade);
#else
	ALBEDO = ripple_hue;
	ALPHA = sil * fade;
#endif
#else
	if (fade < 1.0 && bayer4(floor(FRAGCOORD.xy / dither_cell)) > fade) discard;
	float lit = clamp(max(her_reveal(world), her_reach(world)), 0.0, 1.0);
	// Its rim just outside the shell (Murkling.Hull: the unit shell's scale, a faceted one's 0.8), where her rays stop.
#ifdef PAPER_SHELL
	vec2 outward = paper_outward / max(length(paper_outward), 1e-4);
	vec2 edge_at = world.xz + outward * paper_rim;
	float to_rim = paper_rim;
#else
	vec3 centre = MODEL_MATRIX[3].xyz;
	float hull = length(MODEL_MATRIX[1].xyz) * (tetrahedral > 0.0 ? 0.8 : 1.0);
	vec2 from_centre = world.xz - centre.xz;
	float rho = length(from_centre);
	vec2 outward = from_centre / max(rho, 1e-4);
	vec2 edge_at = centre.xz + outward * hull;
	float to_rim = max(hull - rho, 0.0);
#endif
	vec2 contact = edge_at + outward * 0.085;
	// (0.278.0) With her traced rays (ReefBeamField), the rim brightens only where one of them lands: the cone and aura
	// above ignore what stops her light, so a big shell's flanks past where the beam ended glowed too.
	float shone = 1.0;
	if (reef_beam_count > 0) {
		float landed = 0.0;
		if (reef_beam_in_bounds(contact))
			for (int row = 0; row < reef_beam_count; row++) {
				float half_height;
				landed = max(landed, reef_beam_sample(contact, row, true, half_height).a);
			}
		shone = smoothstep(0.005, 0.15, landed);
		lit = min(lit, shone);
	}
	float px = lit_rim_px * lit;
#ifdef PAPER_SHELL
	float sil = 1.0 - smoothstep(0.35 + px + edge_px, 1.65 + px + edge_px, rim_pixels);
	vec2 her_way = her_light_at.xz - edge_at;
	float toward_light = dot(outward, normalize(her_way + vec2(1e-5)));
	sil *= mix(0.32, 1.0, max(wake, smoothstep(-0.15, 0.45, toward_light)));
#else
	float sil = 1.0 - smoothstep(0.8 + px, 2.0 + px, facing / max(fwidth(facing), 1e-4));
	// (0.273.0) Its outline on the side toward her only, fading round its flanks: seen from above in perspective, a big
	// shell's far flank turns from the eye in a wide band, which glowed as if her light shone out of it from inside.
	vec2 rim_way = world.xz - MODEL_MATRIX[3].xz;
	vec2 her_way = her_light_at.xz - MODEL_MATRIX[3].xz;
	sil *= smoothstep(-0.15, 0.45, dot(rim_way, her_way) / max(length(rim_way) * length(her_way), 1e-4));
#endif
	// (And only a faint trace of it where none of her rays lands.)
	sil *= mix(0.2, 1.0, shone);
	vec3 body = line_hue * sil * (1.0 + lit_rim * lit);
#ifndef PAPER_SHELL
	if (tetrahedral > 0.0) {
		float reflected = pow(1.0 - facing, 2.0);
		body = hue * (0.035 + 0.19 * reflected + 0.10 * COLOR.r) + line_hue * 0.48 * bevel_rim * (1.0 + lit_rim * lit);
	}
#endif
	float core_fill = core_look.x;
	if (core_fill > 0.0) {
		float first = distance(shell_plane, core_spots.xy);
		float second = distance(shell_plane, core_spots.zw);
		float distance_to_core = core_look.y > 0.0 ? min(first, second) : first;
		float core_scale = core_look.z;
		float radius = mix(0.12, 1.06, pow(core_fill, 1.45)) * core_scale;
		float glow = 1.0 - smoothstep(radius - 0.10 * core_scale, radius + 0.13 * core_scale, distance_to_core);
		glow = mix(glow, 1.0, smoothstep(0.92, 1.0, core_fill)) * smoothstep(0.0, 0.18, core_fill);
		glow = floor(glow * 5.0 + bayer4(floor(FRAGCOORD.xy / dither_cell))) / 5.0;
		vec3 ruby = mix(vec3(0.64, 0.34, 0.16), vec3(0.64, 0.05, 0.11), red);
		vec3 light = core_look.y == 1.0 ? mix(ruby, vec3(0.19, 0.12, 0.61), smoothstep(-0.15, 0.15, first - second)) : ruby;
		float heart = 1.0 - smoothstep(0.0, radius, distance_to_core);
		body = mix(body, light * (0.50 + 0.50 * heart), glow * 0.88);
	}
	if (core_look.y < 0.0) {
		vec2 way = core_spots.xy - core_spots.zw;
		vec2 offset = shell_plane - core_spots.zw;
		float along = clamp(dot(offset, way) / max(dot(way, way), 1e-4), 0.0, 1.0);
		float stream = 1.0 - smoothstep(0.01, 0.095, length(offset - along * way) / core_look.z);
		float pulse = 0.5 + 0.5 * cos(along * 17.0 - TIME * 13.0 + seed);
		float shine = stream * pulse * pulse * smoothstep(0.0, 0.12, along) * (1.0 - smoothstep(0.78, 1.0, along));
		body += her_light * floor(shine * 4.0 + bayer4(floor(FRAGCOORD.xy / dither_cell))) * 0.20;
	}
	// (0.234.0) Her beam meets the shell as it meets the reef (reef_plane_line, title_lettering): her rays stop at its rim
	// (ReefBeamField), so the rim facing each beam takes its tapered contact, the spindle, and the side away from her none.
	if (reef_beam_count > 0) {
		if (reef_beam_in_bounds(contact)) {
			vec3 tint = vec3(0.0);
			float total = 0.0;
			for (int row = 0; row < reef_beam_count; row++) {
				vec2 source = texelFetch(reef_beam_field, ivec2(0, row), 0).xy;
				float toward = smoothstep(0.05, 0.40, dot(outward, normalize(source - edge_at)));
				float half_height;
				vec4 beam = reef_beam_sample(contact, row, true, half_height);
				if (beam.a <= 0.005 || toward <= 0.0) continue;
				vec2 profile = reef_beam_contact_profile(to_rim, half_height);
				float face = 1.0 - smoothstep(0.08, 1.0, to_rim / max(0.08, half_height * 0.47));
				float strength = reef_beam_contact_strength(beam.a, half_height);
				float light = reef_beam_contact_reflection(profile, face, strength) * toward;
#ifdef PAPER_SHELL
				// (0.321.0) Flat on paper: only its rim catches her beam, a few pixels in, never the shell's face (no 3D fill).
				light *= 1.0 - smoothstep(0.6 + px, 2.0 + px, rim_pixels);
#endif
				tint += mix(beam.rgb, vec3(1.0), profile.x * 0.25) * light;
				total += light;
			}
			body = mix(body, tint / max(total, 1e-4), min(total, 1.0));
		}
	}
	if (dash_cue.w > 0.0) {
		float cue = 1.0 - smoothstep(0.13, 0.36, distance(shell_point, dash_cue.xyz));
		body = mix(body, vec3(1.0, 0.48, 0.42), cue * dash_cue.w);
	}
	// (0.334.0) Struck: tinted red for a beat.
	vec3 colour = mix(body, vec3(1.0, 0.12, 0.1), 0.75 * clamp(hit, 0.0, 1.0));
#ifdef PAPER_CANVAS
	COLOR = vec4(paper_actor_display(colour), 1.0);
#else
	ALBEDO = colour;
	ALPHA = 1.0;
#endif
#endif
}
