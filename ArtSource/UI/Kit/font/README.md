# Noto Sans

Based on version 2.004 from the installed distro fonts
`/usr/share/fonts/truetype/noto/NotoSans-Regular.ttf` and
`/usr/share/fonts/truetype/noto/NotoSans-Bold.ttf`. The installed copyright notice and font metadata
specify no Reserved Font Name.

The three static faces include two kit-drawn glyphs for the game's strings, the
true minus sign U+2212 and right arrow U+2192. Regular and Bold retain the distro
outlines for all original glyphs. Medium is derived from Regular and uses weight
class 500. The build thickens its outlines with FreeType, adjusts advances and
removes Regular's size-specific hinting from the modified face. It retains the
installed font's character map and shaping tables alongside the two added glyphs.

The open counters, distinguishable digits and clear punctuation work for dense
money and day readouts, including the 18 px lines in the specimen.

All three files are SIL Open Font License 1.1. The source faces confirm it in
their license metadata, and the distribution terms are in
`/usr/share/doc/fonts-noto-core/copyright`. The bundled notice and terms are in LICENSE.txt.
