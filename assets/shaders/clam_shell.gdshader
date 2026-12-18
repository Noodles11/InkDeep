// Queen Clam's valves (docs/CORRUPTION.md, art rules in CLAUDE.md): a real giant clam's shell, no face. Heavy radial
// ribs fanning from the hinge (local x = -1 on the unit hemisphere), fine concentric growth lines, a wavy scalloped
// lip, calcified bone-cream between the ribs. `drained` (per instance) is the corruption in her: the colour drained to
// ash and ink settled into every groove; freed, it washes out. `flash` tints her red on a hit.
shader_type spatial;
render_mode cull_disabled;

#include "res://assets/shaders/boss_paper_vertex.gdshaderinc"
#include "res://assets/shaders/clam_shell_paint.gdshaderinc"

instance uniform float drained = 1.0;
instance uniform bool paper_scenery = false;
instance uniform float flash = 0.0;
// The shared boss skin's ink surge (boss_body.gdshader); a clam's shell does not show it.
instance uniform float surge = 0.0;
uniform vec3 color_a : source_color = vec3(0.86, 0.81, 0.72);
uniform vec3 color_b : source_color = vec3(0.55, 0.49, 0.43);
uniform vec3 ink : source_color = vec3(0.025, 0.02, 0.03);
uniform float ribs = 7.0;

varying vec3 lp;

void vertex() {
	VERTEX = paper_scenery ? vec3(VERTEX.x, CUSTOM0.x, VERTEX.y) : boss_position(VERTEX, CUSTOM0.x);
	lp = VERTEX;
	// The ribs stand proud of the shell, and the lip waves with them.
	vec2 h = lp.xz - vec2(-1.0, 0.0);
	float ang = atan(h.y, h.x);
	float rib = cos(ang * ribs * 2.0);
	float reach = length(h) * 0.5;
	VERTEX += NORMAL * rib * 0.05 * smoothstep(0.1, 0.6, reach);
}

void fragment() {
	ALBEDO = clam_shell_paint(lp, color_a, color_b, ink, ribs, drained, flash);
	ROUGHNESS = mix(0.55, 0.75, drained);
	SPECULAR = 0.35;
	EMISSION = vec3(1.0, 0.12, 0.1) * flash * 0.6;
}
