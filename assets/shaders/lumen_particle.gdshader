// A lumen's particle (LumenClouds, 0.311.0): one of the magic particles' fine-tip "+" or "*" drawings, glowing on its own
// in its lumen's colour (white or ecru for a loose cloud, red, green or blue for a freed creature's). Its ink is HDR-bright,
// so the scene's glow blooms round it; since 0.348.0 each also has its own big soft halo (shape 2).
// (0.348.0) Premultiplied, so a particle's halo (shape 2, LumenClouds) only adds light; each pulses on its own phase (LumenClouds).
// (Before: steady, no twinkle and no pulse in her light.) Camera-facing quads; the instance colour is its ink and alpha,
// INSTANCE_CUSTOM.x its shape (0 "+", 1 "*").
shader_type spatial;
render_mode unshaded, blend_premul_alpha, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;

#include "res://assets/shaders/lumen_particle_shared.gdshaderinc"
