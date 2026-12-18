shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;

#include "res://assets/shaders/paper_boss_skin.gdshaderinc"
#include "res://assets/shaders/clam_shell_paint.gdshaderinc"

uniform sampler2D opaque_surface : filter_nearest, repeat_disable;
uniform sampler2D opaque_marks : filter_nearest, repeat_disable;
uniform sampler2D opaque_styles : filter_nearest, repeat_disable;
uniform vec4 opaque_rect = vec4(0.0, 0.0, 1.0, 1.0);
uniform vec4 opaque_sample = vec4(0.0, 0.0, 1.0, 1.0);

void vertex() {
	vec2 screen = mix(opaque_rect.xy, opaque_rect.zw, UV);
	POSITION = vec4(screen * 2.0 - 1.0, 1.0, 1.0);
}

void fragment() {
	vec2 uv = SCREEN_UV * opaque_sample.zw + opaque_sample.xy;
	vec4 marks = texture(opaque_marks, uv);
	int row = int(marks.a + 0.5) - 1;
	if (row < 0) discard;
	vec4 surface = texture(opaque_surface, uv);
	if (surface.w <= 0.0 || surface.w >= 1.0) discard;
	vec4 clip = vec4(SCREEN_UV * 2.0 - 1.0, surface.w, 1.0);
	vec4 view = INV_PROJECTION_MATRIX * clip;
	vec3 point = view.xyz / view.w;
	vec3 world = (INV_VIEW_MATRIX * vec4(point, 1.0)).xyz;
	DEPTH = surface.w;
	LIGHT_VERTEX = point;
	NORMAL = normalize(surface.xyz);

	vec4 a = texelFetch(opaque_styles, ivec2(0, row), 0);
	vec4 b = texelFetch(opaque_styles, ivec2(1, row), 0);
	vec4 c = texelFetch(opaque_styles, ivec2(2, row), 0);
	vec4 d = texelFetch(opaque_styles, ivec2(3, row), 0);
	vec4 style = texelFetch(opaque_styles, ivec2(4, row), 0);
	if (style.y > 1.5) {
		ALBEDO = clam_shell_paint(marks.rgb, a.rgb, b.rgb, c.rgb, style.x, a.a, c.a);
		ROUGHNESS = mix(0.55, 0.75, a.a);
		SPECULAR = 0.35;
		EMISSION = vec3(1.0, 0.12, 0.1) * c.a * 0.6;
	} else if (style.y > 0.5) {
		vec2 finish;
		boss_skin(marks.rgb, world, NORMAL, -normalize(point), a, b, c, d, style.x, ALBEDO, EMISSION, finish);
		ROUGHNESS = finish.x;
		SPECULAR = finish.y;
	} else {
		ALBEDO = a.rgb * mix(vec3(1.0), marks.rgb, a.a);
		ROUGHNESS = b.x;
		METALLIC = b.y;
		SPECULAR = b.z;
		RIM = b.w;
		RIM_TINT = d.x;
		EMISSION = c.rgb * c.a;
	}
}
