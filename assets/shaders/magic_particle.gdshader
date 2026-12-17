// A magic particle (MagicParticles): a tiny drawing in fine-tip white or ecru — a "+" or a "*" — as a comic panel marks a
// sparkle: thin strokes tapering to their tips, a hair of dark edge so they read on bright sand. Camera-facing quads;
// the instance colour is its ink, INSTANCE_CUSTOM.x its shape (0 "+", 1 "*"; the ink's own dark marks: 2 "(", 3 ")",
// 4 "[", 5 "]", violet with a pale edge so they read on the dark).
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;

#include "res://assets/shaders/magic_particle_shared.gdshaderinc"
