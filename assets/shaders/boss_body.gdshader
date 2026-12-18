// A generated boss's body (docs/BOSS-GENERATOR.md §5, §13): its true colours drained toward ash while it is corrupted,
// and the Leak's ink spreading from the mutation sites like a stain under the skin — glossy, light-drinking black with a
// cold violet rim. The rig bakes per vertex: COLOR.r the stain (nearness to a mutation site or the pearl), COLOR.g the
// accent pattern (rings, bands, gonads), COLOR.b grooves (ribs, growth lines, furrows). `drained` 1 corrupted → 0 freed;
// `flash` tints it red on a hit; `shine` how wet its skin is (shell dry, slug wet).
shader_type spatial;
render_mode cull_disabled;

#include "res://assets/shaders/boss_paper_vertex.gdshaderinc"
#include "res://assets/shaders/paper_boss_skin.gdshaderinc"

instance uniform float drained = 1.0;
instance uniform float flash = 0.0;
instance uniform float shine = 0.3;
// Extra stain while a mutation advances or sacs swell (0..1).
instance uniform float surge = 0.0;
uniform vec3 body_color : source_color = vec3(0.8, 0.7, 0.6);
uniform vec3 accent_color : source_color = vec3(0.9, 0.85, 0.75);
uniform vec3 ink : source_color = vec3(0.022, 0.016, 0.03);
uniform vec3 rim_color : source_color = vec3(0.5, 0.32, 0.85);

varying vec3 baked;
varying vec3 wpos;

void vertex() {
	VERTEX = boss_position(VERTEX, CUSTOM0.x);
	baked = COLOR.rgb;
	wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec2 finish;
	boss_skin(baked, wpos, NORMAL, VIEW, vec4(body_color, drained), vec4(accent_color, 0.0),
		vec4(ink, flash), vec4(rim_color, surge), shine, ALBEDO, EMISSION, finish);
	ROUGHNESS = finish.x;
	SPECULAR = finish.y;
}
