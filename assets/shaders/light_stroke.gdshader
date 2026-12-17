// Her light painted (LightTrails: a shot's afterlight, a strike's bolt; SurgeView: the lightning round Firefly Squid's
// surge): a stroke laid in passes like paint. The wash under it is light_wash.gdshader (a glaze, mixed over the scene);
// this draws the light added on top: a body with a ragged, wandering edge and dry-brush bristle streaks, then a broken
// white-hot core line. (Pass 0 here is a soft additive wash, kept for strokes that want one.) Passes 3–5 are neon
// (since 0.219.0, her shots' long-exposure afterimage, a pierce line, a hit's streaks): a smooth glow, a saturated
// tube and a white-hot thread, all clean-edged. Vertex COLOR: rgb the
// light's colour, a its strength (fading with age). UV: x across the stroke (0 to 1), y along it in metres. UV2: x the
// pass (0 wash, 1 body, 2 core), y a seed for its brush.
shader_type spatial;
render_mode blend_add, unshaded, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;

#include "res://assets/shaders/light_stroke_shared.gdshaderinc"
