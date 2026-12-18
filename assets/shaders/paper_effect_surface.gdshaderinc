#include "res://assets/shaders/paper_actor_occlusion.gdshaderinc"

// Each vertex carries local height and its normal beside the two coordinates on the canvas.
instance uniform vec4 surface_axes;
instance uniform vec2 surface_up;
instance uniform vec4 surface_height;
uniform bool projected_view = false;
uniform mat4 actor_view_projection;
uniform vec2 actor_view_pixels;
uniform vec3 effect_eye;
uniform vec3 effect_sight;
uniform bool effect_perspective = false;
varying vec3 effect_normal;
varying vec3 effect_position;
varying float effect_depth;

struct EffectProjection {
	vec2 canvas;
	vec3 normal;
	vec3 world;
	float depth;
};

EffectProjection effect_project(vec3 p, vec3 normal, vec2 origin) {
	EffectProjection result;
	vec2 horizontal = surface_axes.xy * p.x + surface_up * p.y + surface_axes.zw * p.z;
	result.world = vec3(origin.x + horizontal.x, surface_height.x + dot(p, surface_height.yzw), origin.y + horizontal.y);
	mat3 basis = mat3(
		vec3(surface_axes.x, surface_height.y, surface_axes.y),
		vec3(surface_up.x, surface_height.z, surface_up.y),
		vec3(surface_axes.z, surface_height.w, surface_axes.w));
	result.normal = abs(determinant(basis)) > 1e-8 ? transpose(inverse(basis)) * normal : normal;
	result.canvas = horizontal;
	result.depth = 0.0;
	if (projected_view) {
		vec4 clip = actor_view_projection * vec4(result.world, 1.0);
		float reciprocal = 1.0 / max(clip.w, 0.001);
		result.depth = clip.z * reciprocal;
		result.canvas = (clip.xy * reciprocal * vec2(0.5, -0.5) + 0.5) * actor_view_pixels - origin;
	}
	return result;
}

bool effect_hidden(vec2 uv, float margin) {
	if (projected_view) return effect_depth < 0.0 || effect_depth > 1.0 ||
		texture(paper_actor_scene_depth, uv).r > effect_depth + 0.00001;
	return (!paper_actor_use_scene_depth && paper_actor_hidden(uv, effect_position.y)) ||
		paper_actor_behind_scene(uv, effect_position.y, margin);
}

bool effect_hidden(vec2 uv) {
	return effect_hidden(uv, 0.035);
}

vec3 effect_eye_direction() {
	if (!projected_view) return vec3(0.0, 1.0, 0.0);
	return effect_perspective ? normalize(effect_eye - effect_position) : effect_sight;
}

// Canvas materials are two-sided. The projected triangles retain the source mesh's winding.
bool effect_back_face() {
	vec3 surface = cross(dFdx(effect_position), dFdy(effect_position));
	return dot(surface, effect_normal) > 0.0;
}
