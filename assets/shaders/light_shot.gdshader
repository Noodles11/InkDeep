// Clementine's shot (docs/archive/LIGHT-BUBBLES.md): light itself, no bubble. A small hot mote on a camera-facing quad: a
// white-hot core, a warm glow (her gold, whiter with warmth).
// Since 0.219.0 it is light painting's pen: one glowing particle, a white-hot heart in a saturated halo of its colour,
// nothing else; the long-exposure line it leaves is LightTrails' neon afterimage.
// lantern is its brightness (dimming included); ink sinks a violet heart into it.
// Its pearls show in it (CombatView): motion (xyz its heading in the world, w how far it is drawn out along it: the
// Piercing lance), twin (Split Rounds: two cores circling each other),
// pearl (the Charge Rifle's charge: a ring of nacre round the light, pink and gold).
shader_type spatial;
render_mode blend_add, unshaded, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;

#include "res://assets/shaders/light_shot_shared.gdshaderinc"
