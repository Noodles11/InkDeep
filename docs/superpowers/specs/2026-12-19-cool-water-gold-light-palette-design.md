# Cool water, gold light: a colour pass over the top-down view

Approved 2026-12-19 ("zrób tak jak proponujesz").

## Intent

Colour builds the view's hierarchy: her plane reads first, everything else quietly gives context and orientation, and
exploring is simply pretty. It is most beautiful in her beam. Built on colour theory, not taste per element.

## Goals

- Value as hierarchy: the water darkest; her plane's rock mid-value with the strongest contrast against it; each sheet
  under her a step closer to the water (contrast, saturation and hue: aerial perspective); the sheets over her a cool,
  light haze, never dark blots.
- Hue: an analogous cool base (sea-navy water, slate/sage rock); the only warm, saturated accent is her gold light,
  complementary to the blue, so it stands out most where it falls.
- Saturation in three tiers: low out of her light (the world greyed once, not twice), moderate in her bubble, full in
  her beam, where the rock turns warm gold, has the most contrast and its rims catch gold light.
- The beam's upgrade colour (LightHue: any of seven) only tints the beam itself, more lightly than now; the rock it
  lights always warms to gold, so every beam colour looks right.
- Extras: outlines and hatching keep the colour of the sheet under them (0.367.0) but always darker than the rock out
  of her light, gold rims in it; shadows deep navy, not black; the grain stays the fog; cave mouths a cool white (an
  opening, not a light); ink stays black.
- The final screen pass no longer pushes the image toward indigo; the vignette darkens toward the water, not black.

## Non-goals and anti-goals

- No new effects; no change to the corruption's look (ink black, the menace still drains colour to grey).
- Nothing may out-glow Clementine; no warm colour anywhere but her light (the lumens keep their plain light).
- Not a per-element retint that drifts: the roles live in one file.

## Approaches

1. Retune the constants where they are (six shaders): least work, the palette stays scattered.
2. **One palette file with named roles** (water, rock ramp, line, shadow, haze, rim gold, cave mouth) that every shader
   reads; tuned in one place. Chosen: it keeps the scheme coherent and ends the duplicate-global workarounds.
3. A colour-grading LUT: flexible, but poor per-element control and needs its own tooling.

## Calls left to the builder (made)

- Per-depth water hue: the paper palette has none today (all depths share one water); kept so, the depth's hue still
  reaches the lines' grade and the water's pressure tint.
- Exact values tuned against captures in three states (out of light, in her bubble, in her beam), aiming at the
  approved swatches (water #0b1a26 / #10283a / #1d3e52; her rock #3a514e / #4a6b5f / #b0995f; sheets under her
  #34504f to #142534; haze #5b7a80, shadow #06121c, rim #e8c98a, cave mouth #cfe6ea, her light #ffcf7a).
