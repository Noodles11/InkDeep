#ifndef PAPER_ACTOR_OCCLUSION
#define PAPER_ACTOR_OCCLUSION

global uniform sampler2D paper_sheet_canvas : filter_nearest, repeat_disable;
global uniform sampler2D paper_actor_scene_depth : filter_nearest, repeat_disable;
global uniform vec2 paper_actor_scene_range;
global uniform bool paper_actor_use_scene_depth;
global uniform sampler2D paper_actor_opaque_depth : filter_nearest, repeat_disable;
global uniform bool paper_actor_use_opaque_depth;
global uniform vec4 paper_actor_opaque_rect;
global uniform vec4 paper_actor_opaque_sample;
global uniform float reef_plane_y;
global uniform vec2 reef_view;

bool paper_actor_behind_scene(vec2 uv, float height, float margin) {
	float depth = texture(paper_actor_scene_depth, uv).r;
	float surface_y = paper_actor_scene_range.x + depth * paper_actor_scene_range.y;
	return depth > 0.000001 && surface_y > height + margin;
}

bool paper_actor_behind_scene(vec2 uv, float height) {
	return paper_actor_behind_scene(uv, height, 0.035);
}

bool paper_actor_hidden(vec2 uv, float height) {
	if (paper_actor_use_scene_depth) return paper_actor_behind_scene(uv, height);
	if (paper_actor_use_opaque_depth && all(greaterThanEqual(uv, paper_actor_opaque_rect.xy)) &&
		all(lessThan(uv, paper_actor_opaque_rect.zw))) {
		vec2 sample_uv = uv * paper_actor_opaque_sample.zw + paper_actor_opaque_sample.xy;
		float depth = texture(paper_actor_opaque_depth, sample_uv).a;
		if (depth > 0.000001 && paper_actor_scene_range.x + depth * paper_actor_scene_range.y > height + 0.035) return true;
	}
	vec4 sheet = texture(paper_sheet_canvas, uv);
	return sheet.a > 0.5 && reef_plane_y + (sheet.b - sheet.r) * reef_view.x > height + 0.035;
}

bool paper_actor_billboard_hidden(vec2 uv, float plane, bool projected) {
	if (!projected) return paper_actor_hidden(uv, plane);
	return plane < 0.0 || plane > 1.0 || texture(paper_actor_scene_depth, uv).r > plane + 0.00001;
}

vec3 paper_actor_linear(vec3 srgb) {
	vec3 value = max(srgb, vec3(0.0));
	return mix(value / 12.92, pow((value + 0.055) / 1.055, vec3(2.4)), step(vec3(0.04045), value));
}

// Match the legacy exposure on the display canvas, which sits after the HDR world pass.
vec3 paper_actor_display(vec3 linear_colour) {
	vec3 c = max(linear_colour * 0.84, vec3(0.0));
	c = clamp((c * (2.51 * c + 0.03)) / (c * (2.43 * c + 0.59) + 0.14), vec3(0.0), vec3(1.0));
	return mix(12.92 * c, 1.055 * pow(c, vec3(1.0 / 2.4)) - 0.055, step(vec3(0.00313), c));
}

#endif
