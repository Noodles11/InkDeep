# Shell cracks (shelved, 2026-12-10)

An idea, not built. Every shot of hers that lands on a Murkling cracks its shell where it went in, and the red light
of its core shows through the cracks, more of them with each hit until it bursts.

## The way it would be built

- **One crack pattern per Murkling, worked out in its shader** (not a pool of painted crack masks): a 3D cellular
  pattern's cell edges in the shell's own space (`v_shell_point`, so the cracks turn and roll with it), seeded by the
  Murkling's `seed`. The shells have no texture coordinates and come in five shapes, some of which bend, so stamping
  masks would need a projection on each and would stretch; the pattern needs neither.
- **Where the shots landed:** each hit's entry point is kept in the shell's space (`BlightView.Hit` already gets the
  hit and its direction). Cracks show within a radius round each one, the radius spreading out over about 0.1 s.
  As its corruption falls, a reveal over the whole shell widens too, so by the last shot it is crazed all over.
- **The light:** the cracks glow with the core's red (a hit already turns it red), brightest near the core.
- **The catch:** `murkling_ruby.gdshaderinc` already has 16 instance uniforms, the engine's most. The hit points would
  live in a small shared data texture (a row per Murkling, its hits along it), and two of the floats would be packed
  into one to free a slot for the row.
- **Not on the liquid shells** (the soft unsized ones and Backwake): a jelly does not crack.

## Open

Whether the cracks' light shows while the Murkling is in the dark (its shell otherwise hidden): that would let her
keep track of one she has hit.
