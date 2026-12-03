// A bubble vault's film (VaultView): plane_bubble's film, drawn over the rock above her plane rather than tested against
// it. That rock is half-faded by a blue-noise dither (level_frame's lf_reef_dissolve), and a vault hangs right against it,
// so tested against it the film came out speckled where she lit it (0.150.0). Nothing over her plane is ever solid and a
// vault never lies inside the rock at her plane, so it hides nothing it should not.
shader_type spatial;
render_mode blend_mix, depth_draw_never, depth_test_disabled, cull_back, unshaded, shadows_disabled;

#include "res://assets/shaders/plane_bubble.gdshaderinc"
