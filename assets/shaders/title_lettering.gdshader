shader_type canvas_item;
render_mode blend_premul_alpha;

// (0.380.0) The title's beams keep their even light (beam_reach is the reef's).
#define BEAM_NO_REACH
#include "res://assets/shaders/reef_beam_contact.gdshaderinc"
#include "res://assets/shaders/murkling_wake.gdshaderinc"
#include "res://assets/shaders/menu_dissolve.gdshaderinc"

uniform sampler2D glyph : filter_linear, repeat_disable;
uniform vec4 ink : source_color;
uniform vec4 outline : source_color;
uniform vec3 plane_origin;
uniform vec3 plane_x;
uniform vec3 plane_y;
uniform float screen_scale = 1.0;
uniform float contact_scale = 1.0;
uniform float ring_width = 1.0;
uniform vec3 ring_spread;
uniform vec3 ring_alpha;
varying vec2 screen_at;
varying vec4 ui_tint;

void vertex() {
	screen_at = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
	ui_tint = COLOR;
}

vec2 on_plane(vec2 screen) {
	vec3 point = plane_origin + plane_x * screen.x + plane_y * screen.y;
	return point.xy / point.z;
}

vec3 menu_srgb(vec3 rgb) {
	return 1.055 * pow(max(rgb, vec3(0.0)), vec3(1.0 / 2.4)) - 0.055;
}

vec4 coat(vec4 under, vec3 tint, float alpha) {
	return under * (1.0 - alpha) + vec4(tint, 1.0) * alpha;
}

void fragment() {
	vec2 mask = texture(glyph, UV).rg;
	float edge = mask.r;
	float past = menu_dissolve(screen_at);
	if (past > 0.0) discard;
	float outside = abs(edge);
	float aa = max(fwidth(edge) * 0.65, 0.28);
	float border = (1.0 - smoothstep(1.55 - aa, 1.55 + aa, edge)) * outline.a;
	vec4 paint = coat(vec4(outline.rgb * border, border), ink.rgb, mask.g * ink.a);

	if (reef_beam_count > 0 && outside < 10.0) {
		vec2 texel = 1.0 / vec2(textureSize(glyph, 0));
		vec2 slope = vec2(texture(glyph, UV + vec2(texel.x, 0.0)).r - texture(glyph, UV - vec2(texel.x, 0.0)).r,
			texture(glyph, UV + vec2(0.0, texel.y)).r - texture(glyph, UV - vec2(0.0, texel.y)).r);
		vec2 normal = slope / max(length(slope), 0.001);
		vec2 edge_at = on_plane(screen_at - normal * (edge * screen_scale));
		vec2 point = on_plane(screen_at);
		vec2 outward = normalize(on_plane(screen_at + normal * screen_scale) - point + vec2(1e-6, 0.0));
		vec2 contact = edge_at + outward * 0.085;
		float distance_to_wall = distance(point, edge_at) / contact_scale;
		if (reef_beam_in_bounds(contact)) {
			vec3 tint = vec3(0.0);
			float total = 0.0;
			for (int row = 0; row < reef_beam_count; row++) {
				vec2 source = texelFetch(reef_beam_field, ivec2(0, row), 0).xy;
				float facing = smoothstep(0.05, 0.40, dot(outward, normalize(source - edge_at)));
				float half_height;
				vec4 beam = reef_beam_sample(contact, row, true, half_height);
				if (beam.a <= 0.005 || facing <= 0.0) continue;
				half_height /= contact_scale;
				vec2 profile = reef_beam_contact_profile(distance_to_wall, half_height);
				// The type's shallow sides spread the contact into the ink and the water on either side.
				float face = 1.0 - smoothstep(0.08, 1.0, distance_to_wall / max(0.08, half_height * 0.47));
				float strength = reef_beam_contact_strength(beam.a, half_height);
				float light = reef_beam_contact_reflection(profile, face, strength);
				float rim = (1.0 - smoothstep(0.35, 1.5 + aa, outside)) * beam.a;
				float weight = facing * (1.7 * light + 0.94 * rim);
				tint += mix(clamp(menu_srgb(beam.rgb), 0.0, 1.0), vec3(1.0), profile.x * 0.25) * weight;
				total += weight;
			}
			paint = coat(paint, tint / max(total, 1e-4), min(total, 1.0));
		}
	}

	float rings = 0.0;
	for (int i = 0; i < 3; i++) {
		float trace = 1.0 - smoothstep(ring_width * 0.35, ring_width * 0.6 + aa, abs(edge - ring_spread[i]));
		rings = max(rings, trace * ring_alpha[i]);
	}
	paint = coat(paint, clamp(menu_srgb(murkling_wake_gold), 0.0, 1.0), rings);
	paint.rgb = mix(paint.rgb, burn * 1.6 * paint.a, menu_burning_edge(past));
	COLOR = paint * vec4(ui_tint.rgb, 1.0) * ui_tint.a;
}
