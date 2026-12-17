// The wash under her painted light (LightTrails, light_stroke.gdshader's first pass): a warm amber glaze laid over the
// scene, not added to it — so on the Shallows' pale sand the light still has a painted edge to stand against, and in the
// dark depths it glows amber. Its breadth breathes along the stroke and it is a little blotchy. Vertex COLOR: rgb the
// light's colour, a its strength. UV: x across (0 → 1), y along it in metres; UV2.y a seed.
shader_type spatial;
render_mode blend_mix, unshaded, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;

#include "res://assets/shaders/light_wash_shared.gdshaderinc"
