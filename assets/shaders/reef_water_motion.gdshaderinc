/// Swells in the water where she set off, turned or dashed (WaterSwells): x, z (world), age 0 â†’ 1, strength; and the
/// way she was going (x, z; none for a ring) and its reach (a share of 2.6 m; 0 for 1). A faint spreading ring of
/// refraction at her plane, strongest behind her.
uniform vec4 swells[16];
uniform vec4 swell_dirs[16];
uniform vec4 swell_shapes[64];
uniform float swell_bases[16];
uniform int swell_count = 0;

// The currents (CurrentView): over her plane, how far along its course each point lies (m), how far off to its side (m),
// how strongly it shows and which current it is; and each current's roll along its course (m) and strength.
uniform sampler2D current_map : filter_linear, repeat_disable;
uniform sampler2D current_ids : filter_nearest, repeat_disable;
uniform vec2 current_flows[6];
uniform int current_count = 0;
// How many metres a side the currents' map covers (the level's size).
uniform float current_span = 110.0;
// Movement wakes (WakeField): outward water push, packed around byte 128 (still).
uniform sampler2D wake_map : filter_linear, repeat_disable;
uniform vec2 wake_origin = vec2(0.0);
uniform float wake_span = 64.0;
uniform float wake_gain = 0.0;
// The leaks (AdventureView): where each is on her plane (x, z) and how open (0..1).
uniform vec3 leaks[8];
uniform int leak_count = 0;
// The elite murklings drawing her in (BlightView.Pulls, 0.154.0): where (x, z), how far they reach (m) and how hard (0..1).
uniform vec4 pulls[4];
uniform vec2 pull_directions[4];
uniform int pull_count = 0;
// The bubble vaults dissolving as they rise past her (VaultView.Heats, 0.169.0): where (x, z), how far (m), how hot (0..1).
uniform vec4 heats[4];
// Dive shaft centres, outer radii and strengths, with the destination biome's tint.
uniform int dive_current_count = 0;
uniform vec4 dive_currents[4];
uniform int heat_count = 0;
// (0.412.0) Her whirl (PlaneWhirl): where she is (x, z), how far the water she turns reaches (m) and how hard (0..1); and
// how far its arms have turned (rad) and which way (+1 or -1).
uniform vec4 her_whirl = vec4(0.0);
uniform vec2 her_whirl_turn = vec2(0.0, 1.0);
uniform vec4 oral_arm_heat = vec4(0.0);
uniform vec2 oral_arm_heading = vec2(0.0, -1.0);
uniform float wobble = 1.0;

// The water's bending of the picture at a point of the screen (uv offset): her swells, the leaks' hot air (times
// hot_gain), the currents and the wakes. The pull and shaft waves also refract the swimplane's lighting.
// The exit funnels' spiral (0.246.0), as water_bend turns it: its crests over every funnel (0 off them), fading in
// from the throat and out at the rim.
float funnel_spiral(vec2 p) {
	float f = 0.0;
	for (int i = 0; i < dive_current_count; i++) {
		vec4 shaft = dive_currents[i];
		vec2 delta = p - shaft.xy;
		float r = length(delta) / shaft.z;
		if (r >= 1.0) continue;
		float phase = 3.0 * atan(delta.y, delta.x + 0.00001) + 16.0 * r + 6.0 * TIME * wobble;
		f += (0.5 + 0.5 * cos(phase)) * smoothstep(0.08, 0.3, r) * (1.0 - smoothstep(0.75, 1.0, r)) * shaft.w;
	}
	return f;
}

// Her whirl's spiral, the funnels' run the other way: three arms trailing her turn, thrown outward as they go round.
float whirl_phase(vec2 delta, float r) {
	return 3.0 * atan(delta.y, delta.x + 0.00001) * her_whirl_turn.y + 14.0 * r - her_whirl_turn.x;
}

float whirl_mask(float r) {
	return smoothstep(0.08, 0.22, r) * (1.0 - smoothstep(0.55, 1.0, r)) * her_whirl.w;
}

float whirl_spiral(vec2 p) {
	vec2 delta = p - her_whirl.xy;
	float r = length(delta) / max(her_whirl.z, 0.01);
	return r >= 1.0 ? 0.0 : (0.5 + 0.5 * cos(whirl_phase(delta, r))) * whirl_mask(r);
}

// The funnels' shading at a pixel (0.246.0), so they read over the open water's dark too: x its spiral's relief (+ the
// crest's side facing the north-west light, − the side in its shadow), y how deep into a throat (darker toward it).
vec2 funnel_shade_at(vec2 p) {
	const vec2 L = vec2(-0.7071, -0.7071) * 0.14;
	float relief = her_whirl.w > 0.0 ? whirl_spiral(p + L) - whirl_spiral(p - L) : 0.0;
	if (dive_current_count == 0) return vec2(relief, 0.0);
	float depth = 0.0;
	for (int i = 0; i < dive_current_count; i++) {
		float r = length(p - dive_currents[i].xy) / dive_currents[i].z;
		depth = max(depth, (1.0 - smoothstep(0.0, 1.0, r)) * dive_currents[i].w);
	}
	return vec2(relief + funnel_spiral(p + L) - funnel_spiral(p - L), depth);
}

// A blast's pressure ring as a faint blurred band (0.252.0), so it shows on open water where there is nothing for it
// to bend: the swells with a blast's snap (5: BlastView's ring, CombatView.Shockwave), running out and fading as
// they spend their energy (as water_bend's).
float blast_ring_at(vec2 p) {
	if (swell_count == 0) return 0.0;
	float shade = 0.0;
	for (int i = 0; i < swell_count; i++) {
		float snap = swell_dirs[i].w;
		if (snap < 4.5) continue;
		vec4 s = swells[i];
		float reach = 2.6 * swell_dirs[i].z, start = swell_bases[i];
		float front = mix(start, reach, 1.0 - pow(1.0 - s.z, snap));
		float width = (0.45 + 0.9 * s.z) * sqrt(swell_dirs[i].z);
		float ahead = length(p - s.xy) - front;
		float fade = (1.0 - s.z) * exp(-1.6 * max(front - start, 0.0) / reach);
		shade += exp(-pow(ahead / width, 2.0)) * fade * min(s.w, 1.6) / 1.6;
	}
	return min(shade, 1.0);
}

vec3 water_pressure_shade(vec3 colour, vec3 water_hue, vec2 at) {
	if (dive_current_count == 0 && swell_count == 0 && her_whirl.w <= 0.0) return colour;
	vec3 tint = mix(vec3(0.3, 0.4, 0.45), water_hue, 0.4);
	vec2 funnel = funnel_shade_at(at);
	if (funnel.y > 0.0 || her_whirl.w > 0.0) {
		colour *= max(0.0, 1.0 - 0.8 * funnel.y * funnel.y - 0.6 * max(-funnel.x, 0.0));
		colour += tint * 0.09 * max(funnel.x, 0.0);
	}
	float ring = blast_ring_at(at);
	return colour * (1.0 - 0.1 * ring) + tint * 0.4 * ring;
}

void sample_water_eddy(vec2 at, inout bool sampled, inout float big, inout vec2 eddy) {
	if (sampled) return;
	sampled = true;
	big = value_noise(at * 0.42 + vec2(0.0, TIME * 0.22));
	float ea = value_noise(at * 1.1 + vec2(big * 1.5, TIME * 0.55) + 3.7);
	float eb = value_noise(at * 0.95 + vec2(-TIME * 0.45, big * 1.5) + 19.1);
	float fine = value_noise(at * 2.8 + vec2(TIME * 0.9, -TIME * 0.7) + 41.3);
	eddy = vec2(ea - 0.5, eb - 0.5) + (fine - 0.5) * vec2(0.55, -0.55);
}

vec2 water_bend_at(vec2 at, vec2 vp, float hot_gain, float squash, out float swell_density, out float wake_glint, out vec2 wave_shift) {
	vec2 shift = vec2(0.0);
	wave_shift = vec2(0.0);
	swell_density = 0.0;
	wake_glint = 0.0;
	if (swell_count > 0 || current_count > 0 || leak_count > 0 || pull_count > 0 || heat_count > 0 || dive_current_count > 0 || her_whirl.w > 0.0 || oral_arm_heat.w > 0.0 || wake_gain > 0.0) {
		// Evaluate noise once, only where a local disturbance can use it.
		bool sampled_eddy = false;
		float big = 0.0;
		vec2 eddy = vec2(0.0);
		vec2 bend = vec2(0.0);
		for (int i = 0; i < swell_count; i++) {
			vec4 s = swells[i];
			vec2 d = at - s.xy;
			float r = length(d);
			if (r > 2.6 * swell_dirs[i].z + 3.0) continue;
			sample_water_eddy(at, sampled_eddy, big, eddy);
			float patch = mix(0.5, 1.0, smoothstep(0.25, 0.7, big));
			vec2 out_dir = d / max(r, 1e-3);
			float age = s.z;
			// Out to about 2.6 m (times its reach, z), quick at first (sharper still with a snap, w), easing; widening as
			// it goes; fading out.
			float reach = swell_dirs[i].z > 0.0 ? swell_dirs[i].z : 1.0;
			// (A snap below naught: drawn in toward its middle rather than out: a murkling regrowing.)
			bool inward = swell_dirs[i].w < 0.0;
			float snap = abs(swell_dirs[i].w) > 0.0 ? abs(swell_dirs[i].w) : 2.0;
			float sample_at = mod(atan(d.y, d.x + 0.00001) * (16.0 / TAU), 16.0);
			int start_sample = int(sample_at);
			int next_sample = (start_sample + 1) % 16;
			float start = mix(swell_shapes[i * 4 + start_sample / 4][start_sample % 4],
				swell_shapes[i * 4 + next_sample / 4][next_sample % 4], fract(sample_at));
			float end = 2.6 * reach + (start - swell_bases[i]) * 0.62;
			float front = inward ? mix(2.6 * reach, 0.05, pow(age, 1.0 / snap)) : mix(start, end, 1.0 - pow(1.0 - age, snap));
			if (inward && snap >= 8.0) {
				// The Teleporter's inward ripple springs past its endpoint and settles at the centre.
				float left = age - 1.0;
				float spring = 1.0 + left * left * (2.55 * left + 1.55);
				front = abs(mix(2.6 * reach, 0.0, spring)) + 0.05;
			}
			float width = (0.35 + 0.55 * age) * sqrt(reach);
			// A sharp leading edge, a softer wake behind it.
			float ahead = r - front;
			float band = exp(-pow(ahead / (ahead > 0.0 ? width * 0.6 : width * 1.3), 2.0));
			// Strongest behind her (the water she pushed), still there ahead of her; a ring with no way, even.
			float behind = dot(swell_dirs[i].xy, swell_dirs[i].xy) > 0.25 ? 0.45 + 0.55 * max(0.0, dot(out_dir, -swell_dirs[i].xy)) : 1.0;
			// (0.252.0) The water takes its energy as it runs: out at its reach a fifth is left (WaterRipple.Damping).
			float spent = inward ? 1.0 : exp(-1.6 * max(front - start, 0.0) / (2.6 * reach));
			float k = s.w * band * behind * patch * spent * (inward ? sin(3.14159 * age) : (1.0 - age) * (1.0 - age));
			bend += ((inward ? -out_dir : out_dir) * 0.6 + eddy) * k;
			swell_density += k;
		}

		// Metres on her plane to the screen (east is right, south, +z, is down): the framing shows about 25.6 m top to
		// bottom.
		shift += bend * 2.5 / 25.6 * vec2(vp.y / vp.x, 1.0) * wobble;
		// The leaks: hot air over each one's disc, where the ink comes through (the framing's 60Â° tilt taken out of its
		// height).
		for (int i = 0; i < leak_count; i++) {
			vec2 d = (at - leaks[i].xy) * vec2(1.0, squash);
			if (dot(d, d) > 4.0) continue;
			float hot = (1.0 - smoothstep(0.35, 1.1, length(d))) * leaks[i].z;
			if (hot <= 0.0) continue;
			sample_water_eddy(at, sampled_eddy, big, eddy);
			shift += (d / max(length(d), 0.06) * 0.28 + eddy * 0.9) * hot * 0.6 * hot_gain / 25.6 * vec2(vp.y / vp.x, 1.0);
		}
		// An elite murkling's pull: inward waves on the open side of its horseshoe, fading toward its flanks.
		for (int i = 0; i < pull_count; i++) {
			vec4 pl = pulls[i];
			vec2 d = at - pl.xy;
			float r = length(d);
			if (r > pl.z || pl.w <= 0.0) continue;
			vec2 out_dir = d / max(r, 1e-3);
			float forward = dot(out_dir, pull_directions[i]);
			float front = smoothstep(0.05, 0.78, forward);
			if (front <= 0.0) continue;
			float age = TIME * wobble;
			vec2 m = out_dir * (r + age * 1.8) * 1.4;
			float pa = value_noise(m * 0.9 + 3.7 + vec2(0.0, age * 0.3));
			float pb = value_noise(m * 1.05 + 19.1 - vec2(age * 0.3, 0.0));
			float pf = value_noise(m * 2.6 + 41.3);
			float arc = r + min(r, 6.0) * (1.0 - forward * forward) * 0.18;
			float crest = 0.5 + 0.5 * sin((arc + age * 3.2) * 2.2);
			float wave = crest * crest;
			vec2 pbend = vec2(pa - 0.5, pb - 0.5) * 0.42 + (pf - 0.5) * vec2(0.24, -0.24) - out_dir * 0.50;
			float mask = front * (1.0 - smoothstep(pl.z * 0.55, pl.z, r)) * smoothstep(0.25, 0.85, r) * pl.w;
			wave_shift += pbend * 0.76 * mask * wave * wobble / 25.6 * vec2(vp.y / vp.x, 1.0);
		}
		// A bubble vault dissolving (0.169.0): a quick breath of hot air over it, a fast fine shimmer rising through it.
		for (int i = 0; i < heat_count; i++) {
			vec4 h = heats[i];
			float r = length(at - h.xy);
			if (r > h.z || h.w <= 0.0) continue;
			sample_water_eddy(at, sampled_eddy, big, eddy);
			vec2 hq = at * 3.2 + vec2(0.0, TIME * 3.5);
			vec2 hb = vec2(value_noise(hq + 7.3) - 0.5, value_noise(hq * 1.15 + 23.9) - 0.5);
			float hot = (1.0 - smoothstep(h.z * 0.35, h.z, r)) * h.w;
			vec2 expansion = (at - h.xy) / max(r, 0.05);
			shift += (expansion * 0.36 + hb * 1.4 + eddy * 0.4) * hot / 25.6 * vec2(vp.y / vp.x, 1.0);
		}
		// The phase advances as the wave travels to smaller radii, drawing the water down the shaft.
		for (int i = 0; i < dive_current_count; i++) {
			vec4 shaft = dive_currents[i];
			vec2 delta = at - shaft.xy;
			float distance_to_center = length(delta);
			float r = distance_to_center / shaft.z;
			if (r >= 1.0) continue;
			sample_water_eddy(at, sampled_eddy, big, eddy);
			vec2 radial = delta / max(distance_to_center, 0.001);
			vec2 tangent = vec2(-radial.y, radial.x);
			float angle = atan(radial.y, radial.x + 0.00001);
			float phase = 3.0 * angle + 16.0 * r + 6.0 * TIME * wobble + big * 0.6;
			float crest = 0.5 + 0.5 * cos(phase);
			float gradient = (1.0 - smoothstep(0.05, 1.0, r)) * shaft.w;
			float wave = crest * crest * smoothstep(0.10, 0.30, r);
			vec2 swirl = 0.32 * radial + 0.65 * tangent + 0.26 * eddy;
			wave_shift += swirl * 0.46 * wave * gradient * wobble / 25.6 * vec2(vp.y / vp.x, 1.0);
		}
		// Her whirl: the same waves thrown outward and round the way she turns.
		if (her_whirl.w > 0.0) {
			vec2 delta = at - her_whirl.xy;
			float distance_to_her = length(delta);
			float r = distance_to_her / her_whirl.z;
			if (r < 1.0) {
				sample_water_eddy(at, sampled_eddy, big, eddy);
				vec2 radial = delta / max(distance_to_her, 0.001);
				float crest = 0.5 + 0.5 * cos(whirl_phase(delta, r) + big * 0.6);
				vec2 swirl = 0.4 * radial + 0.65 * her_whirl_turn.y * vec2(-radial.y, radial.x) + 0.26 * eddy;
				wave_shift += swirl * 0.46 * crest * crest * whirl_mask(r) * wobble / 25.6 * vec2(vp.y / vp.x, 1.0);
			}
		}
		// The oral arm sheds a thin cone of shimmering water along the strike.
		if (oral_arm_heat.w > 0.0 && oral_arm_heat.z > 0.05) {
			vec2 q = at - oral_arm_heat.xy;
			float along = dot(q, oral_arm_heading);
			float across = dot(q, vec2(-oral_arm_heading.y, oral_arm_heading.x));
			float progress = clamp(along / oral_arm_heat.z, 0.0, 1.0);
			float width = 0.09 + progress * oral_arm_heat.z * 0.21;
			float cone = smoothstep(0.0, 0.18, progress) * (1.0 - smoothstep(0.76, 1.0, progress));
			cone *= (1.0 - smoothstep(width * 0.15, width, abs(across))) * oral_arm_heat.w;
			if (cone > 0.0) {
				vec2 hq = vec2(along * 5.2 - TIME * 23.0, across * 8.5);
				vec2 jitter = vec2(value_noise(hq) - 0.5, value_noise(hq + vec2(11.0, 4.0)) - 0.5);
				shift += (jitter + oral_arm_heading * 0.28) * cone * 0.085 * vec2(vp.y / vp.x, 1.0);
			}
		}
		// The currents: the picture wavers, like the air over a hot road, bent by eddies of denser water rolling down the
		// course with the flow and boiling as they go. It only bends: the water stays as bright as it is.
		if (current_count > 0) {
			vec2 cuv = at / current_span;
			vec4 cm = texture(current_map, cuv);
			vec2 flow = current_flows[clamp(int(texture(current_ids, cuv).a + 0.5), 0, 5)];
			if (cm.b * flow.y > 0.001 && cuv.x > 0.0 && cuv.y > 0.0 && cuv.x < 1.0 && cuv.y < 1.0) {
				vec2 m = vec2(cm.r - flow.x, cm.g);
				float t = TIME;
				float cbig = value_noise(m * vec2(0.32, 0.42) + vec2(0.0, t * 0.22));
				float ca = value_noise(m * vec2(0.9, 1.25) + vec2(cbig * 1.5, t * 0.55) + 3.7);
				float cb = value_noise(m * vec2(1.05, 0.85) + vec2(-t * 0.45, cbig * 1.5) + 19.1);
				float cfine = value_noise(m * vec2(2.6, 3.1) + vec2(t * 0.9, -t * 0.7) + 41.3);
				vec2 cbend = vec2(ca - 0.5, cb - 0.5) + (cfine - 0.5) * vec2(0.55, -0.55);
				float cmask = cm.b * flow.y * mix(0.35, 1.0, smoothstep(0.25, 0.7, cbig));
				shift += cbend * 0.5 * cmask / 25.6 * vec2(vp.y / vp.x, 1.0);
			}
		}
		// The two sides of the trail push in opposite directions, with fine shivers in the disturbed water.
		if (wake_gain > 0.0) {
			vec2 wuv = (at - wake_origin) / wake_span;
			if (wuv.x > 0.0 && wuv.y > 0.0 && wuv.x < 1.0 && wuv.y < 1.0) {
				vec2 push = (texture(wake_map, wuv).rg * 255.0 - 128.0) / 127.0;
				float wk = min(length(push), 1.0);
				if (wk > 0.008) {
					sample_water_eddy(at, sampled_eddy, big, eddy);
					float shiver = value_noise(at * 3.5 + eddy * 2.0 + vec2(TIME * 2.4, -TIME * 1.5));
					vec2 shimmer = push * mix(0.56, 1.02, shiver) + eddy * wk * 0.82;
					shift += shimmer * (0.016 * wake_gain) * vec2(vp.y / vp.x, 1.0);
					wake_glint = wk * wake_gain * mix(0.30, 0.90, smoothstep(0.34, 0.73, shiver));
				}
			}
		}
	}
	return shift + wave_shift;
}

