// Clementine's bell (THEME-BIBLE §5, §6.3): a dome of living glass, nearly clear — only a faint warm light at its heart
// and its edge catching the light. What glows is hers: the four gonad horseshoes (bioluminescent, clear inside, a soft
// halo round each line), the rim — a bright line round the margin and eight rim organs in its notches — and a scatter
// of tiny twinkling specks. A light wave runs base→rim on every contraction. Unshaded: she is her own light and never
// changes hue with depth.
// Her vitals live on the bell (DESIGN-TOPDOWN §2.5): the four gonad rings are her health, a quarter each (warm gold,
// fading out — ever more transparent — as their quarters go, the last one pulsing slowly when it is all she has
// left); the rim is her
// active pearl's charge, a light sweeping clockwise from the top of the screen, breathing gold when ready.
// She spends light to shoot (docs/archive/LIGHT-BUBBLES.md): `breath` dims her a little as she throws bubbles and rekindles it
// as she rests. Never dark: she is always the warm light.
//   UV: x runs apex (0) → margin (1), y is the angle (0..1). UV2: the bell's plan, unit disk.
// The contraction (`pulse`) is matched on the CPU by BellView.MarginAt, which anchors the tentacles to the margin.
shader_type spatial;
render_mode unshaded, cull_back, blend_mix, depth_draw_never, depth_test_disabled;

#include "res://assets/shaders/clementine_glass.gdshaderinc"

void vertex() {
	VERTEX = bell_pulse(VERTEX, UV);
}

void fragment() {
	vec4 glass = bell_glass(UV2, UV.x, dot(NORMAL, VIEW));
	ALBEDO = glass.rgb;
	ALPHA = glass.a;
}
