// Loose lumens and sleeping Murkling cores share a smooth, round dot. Woken and exposed cores use ordered dither.
// The camera-facing quad takes the heart radius in metres. Clip trims the light at a core's shell.
// Red changes the hue from gold-white to ruby. Bright scales the pulse and fade.
shader_type spatial;
render_mode unshaded, blend_premul_alpha, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

#include "res://assets/shaders/light_mote_shared.gdshaderinc"
