# Art Direction
_Last updated: 2026-12-30 (CITY-001)_

## Visual target since CITY-001 (DR-119)
A playful, futuristic but believable city: curved white buildings, tall glass, planted roofs, sleek cars. White, grey, charcoal and beige carry the picture; orange and blue are the accents, turquoise is rare. Tables, nets, bats and people stay realistic. Colours come from the shared picture `Art/Textures/City/T_City.png` (`CityColour`). All twelve places, furniture and rooms are done; the older targets below only explain earlier decisions.
- Hall floor: one even colour, only a thin line along the walls.
- Rooms: smooth walls in the colour the player picks, white wall tops, rounded door and window frames (white with an orange rim), dark skirting with a line: orange for guests, blue for training and work, turquoise for water and health, gold at Crown Bay.
- Furniture: round corners, white bodies, wood tops, seats in blue with one orange among them. Same measurements as before.
- Village: timber fronts, planted oval roofs with a thick white rim, small round houses, lots of green. Blue line for the larger hall, orange for the small one.
- Town: three round tubes as roof, the middle one in the hall's accent colour (orange larger, blue small), light ribbed fronts, stacked round shop houses, paved streets with parks. Turquoise only on awnings.
- Suburb: glass band with two winding ribbons round an oval roof, one white, one in the accent colour (orange medium, blue large), glass fronts, curved villas in green gardens, white shopping halls and a dome. Turquoise only as a thin roof ring and the running lane.
- Campus: three shifted storeys with planted edges, dark glass behind timber slats, thin orange (medium) or turquoise (large) lines; terraced blocks, a round library, student homes with boxed-out rooms, blue running track.
- City: two white waves with dark glass between them and a round corner tower, thin blue (medium) or orange (large) lines; disc and leaf towers, stacked pods, monorail, canal.
- Crown Bay: one white petal roof with an orange line and leaf-shaped skylights, glass fronts, a bending white quay, blue-green sea, palms in white bowls, a big orange ring at the entrance, wavy hotels, leaf and ring towers. Turquoise floor.
- Limits (triangles): car 2,500, tree 500, street object 600, furniture 1,500, roof with wave 6,000, house or tower 800.

## Visual target
Realistic but clean sports-facility look, readable from an isometric management camera (~15–25 m away) and believable up close (future first-person). Natural daylight plus bright, even sports lighting.

## Readability rules
- Tables, nets and court boundaries must read instantly at isometric distance.
- Occupied vs free tables distinguishable (people, later a subtle highlight).
- Walls/ceiling never block the view: camera-facing walls and the ceiling are see-through from outside (cutaway).

## Palette (current blockout)
| Role | Colour | Used for |
|---|---|---|
| Table top | #0F337A (ITTF blue) | tables |
| Sports floor | #7A211A (red-brown) | court floor |
| Barriers | #0D1A42 (navy) | court surrounds |
| Wainscot | #1C263D | lower walls |
| Walls | #D6D1C7 | upper walls |
| Wood | #9E6E42 | border floor, benches, doors |
| Accent | #FF9426 (ball orange) | UI accent, balls |
| Club red | #B3121A | banner, highlights |

## Materials
URP Lit; matte sports floor (smoothness ~0.35), satin table top, painted metal frames. Shared material library in `Assets/Trainoro/Materials`.

## Lighting
Daylight through a window band + ceiling LED panels per court. Production: baked lightmaps for the hall, light probes for characters.

**Look since GFX-001 (DR-118):** ACES tone mapping, exposure +1.1, contrast -8, saturation +6, bloom 0.22 over 1.05, vignette 0.18 (`Assets/Settings/ClubLook.asset`). Sun 1.4, shadow strength 0.75. Haze from 45 m to 330 m in the colour of the sky's horizon. New glossy materials: keep smoothness at or below about 0.5, the first hall's floor uses 0.64 with a shine map, site floors 0.45; more looks wet, because the reflection picture has very bright lamps. All values are set by **Trainoro -> Build Look**.

## Characters
Realistic MPFB humans, diverse ages (juniors 10–17, adults, seniors), body types and skin tones; sportswear (shirts, shorts, track suits); coaches distinguishable (track jacket, clipboard).

## UI style
Dark translucent panels, white text, orange accent, green/red for money deltas. Large touch targets.

## Don't
No real brand logos (table/ball/clothing manufacturers), no copyrighted club crests.
