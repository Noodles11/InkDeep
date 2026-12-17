// A lumen's particle (LumenClouds, 0.311.0): one of the magic particles' fine-tip "+" or "*" drawings, glowing on its own
// in its lumen's colour (white or ecru for a loose cloud, red, green or blue for a freed creature's). No halo (0.312.0): its
// ink is HDR-bright, so the scene's glow blooms round it.
// Steady: no twinkle and no pulse in her light. Camera-facing quads; the instance colour is its ink and alpha,
// INSTANCE_CUSTOM.x its shape (0 "+", 1 "*").
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;

#include "res://assets/shaders/lumen_particle_shared.gdshaderinc"
