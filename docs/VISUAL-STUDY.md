# Lantern Passage

Double-click **Play Lantern Passage.cmd** in the project root. Lantern Passage is the default when this copy runs from the Godot editor. Run `.\godot.cmd -- --visual-style=original` from PowerShell to open the project's original renderer. The copy has its own save and settings folder.

The reef keeps the crossover's camera (since 0.114.0, merged into inkdeep-crossover): its tilt and its zoom, north up, no yaw, following Clementine and never her beam. The crisp band tracks Clementine across the middle of the frame, with progressive blur toward the top and bottom. Rock ribs and drifting ash define the near edges, while the clear water opens onto darker chasms below the swim plane. The water below the swim plane and the open deep take the water's colour (`study_sea`, since 0.116.0): turquoise on the first depths, darkening to deep blue as the menace grows with each depth down. The HUD stays sharp.

Press **Ctrl** or the **right bumper** to cycle Clementine’s lamp through **Glow**, **Beam**, and **Lance**. Glow is a soft, short-radius light. Beam is the longer cone, and Lance concentrates the light into one narrow line. Aim either directed mode with the mouse or right stick. The cone and lance light the water and any rock directly in their path above the swim plane. The soft pool under Clementine belongs to Glow. The three modes can reveal reef colors, charge stones, and wake Murklings.

Unspent light specks strengthen the lamp with diminishing returns. Using or changing modes does not spend them. At a light spring, confirming a growth upgrade spends only the amount allocated. **Power** raises the lamp’s permanent minimum, even with zero spare specks.

Abyssal ink and cold slate fill the shadows. Clementine’s lamp picks out bone, ash and traces of sea-green in the dry brushwork. The terrain shaders use full roughness, zero specular and procedural pore normals. The lamp uses terrain and creature occlusion with shadows from solid geometry. Deeper biomes narrow the penumbra and tighten the vignette. Bloom is driven by high-intensity light cores above a luminance threshold. A cool one-pixel shoreline marks the rock boundary only where her light falls on it (since 0.114.1: her glow round her, or her beam's or lance's path, the reef's own `reef_lit`); a wall no light touches shows none, so with the beam on only what it reaches is outlined.

Direct gun shots use short tracers and travel at 3.2 times the prior speed and 2.5 times the prior range, with the same damage and rate of fire. Their endpoint uses two brief sparks. Pearls that steer a shot keep their existing flight. Mirrors, optical walls, charge, spread and piercing still use their existing rules.

Murklings stay hidden until gameplay light reaches them. A matte-black sphere appears and its ruby core brightens for one second of continuous exposure. Breaking the light early resets the charge. Once awake, a Murkling stays visible in darkness and pursues the source that woke it. Its target stays locked through changes in illumination and is released when the source is drained or disappears. An awake Murkling needs a fresh second of exposure before pursuing another source.

The new artwork and effects are generated in Godot code. The [screenshot gallery](../Screenshots/index.html) shows the revision in play.
