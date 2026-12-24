# ART-021: Luxury cars
Status: Integrated (training-hall car park; site scenes not rebuilt yet) · Owner: Claude (built in Blender because Codex was unavailable, 2026-12-24) · Written by Claude 2026-12-21 · Extends ART-005 (SITE-001, DR-037)

## Goal
The car parks and streets show only the three everyday ART-005 cars (hatchback, saloon, estate). Add **four original luxury cars**. Claude will mix them into the parked and moving cars. They will be more common when the club rating is high and at the city and suburb sites, so a successful club visibly attracts wealthier visitors.

The cars are seen from the game's orbit camera, about 45° down and 10–30 m away, on a phone. The silhouette and proportions must say "luxury" at that distance: long bonnet, low roof, big wheels, chrome accents and a wide stance. Close-up detail doesn't matter.

## Inputs
- **The existing cars to match:** `ArtSource/Environment/scripts/build_environment.py` (the `Car_*` builders) and `ArtSource/Environment/export/Car_*.fbx`. Use the same build approach, child naming, export settings and pivot convention, so the new cars drop into the same code path.
- **Conventions:**
  - one child mesh per material, named exactly `<Model>_<Material>`;
  - FBX export with `axis_forward='-Z'`, `axis_up='Y'`, unit scale and the root at `(0,0,0)`;
  - pivot on the ground at the base centre;
  - front of the car along **Blender −Y**.
- **Material names Unity maps (use only these):**
  - `CarPaint`: the body, neutral grey, because Unity tints it per car;
  - `CarGlass`: windows, tyres and dark trim, a dark colour;
  - `Metal`: optional;
  - **new: `CarChrome`**, for the grille surround, window line, wheel rims and exhaust tips. Keep it to a few thin parts.
- **Real sizes (Blender X × Y × Z in metres, body without mirrors):**

| Model | Look | Size |
|---|---|---|
| `Car_LuxurySaloon` | long executive saloon, long bonnet, short rear overhang | about 1.95 × 5.20 × 1.48 |
| `Car_LuxuryCoupe` | 2-door grand tourer, fastback roof, very low | about 1.95 × 4.75 × 1.30 |
| `Car_LuxurySUV` | large premium SUV, upright grille, high bonnet | about 2.00 × 5.05 × 1.78 |
| `Car_Roadster` | 2-seat open sports car, roof down, visible seats and windscreen frame | about 1.90 × 4.40 × 1.25 |

## Outputs (exact paths, all under ArtSource/)
1. `ArtSource/Environment/export/`: `Car_LuxurySaloon.fbx`, `Car_LuxuryCoupe.fbx`, `Car_LuxurySUV.fbx`, `Car_Roadster.fbx`.
2. **The scripts:** extend `build_environment.py`, or add `build_luxury_cars.py` next to it. They must be headless and reproducible. Also save `ArtSource/Environment/blend/luxury_cars.blend`.
3. **`ArtSource/Environment/export/metrics_art021.json`:** triangles, material names, part names and bounding box per model.
4. **Review renders in `ArtSource/Environment/review/art021/`:**
   - a front, side and 3/4 view of each car, with `CarPaint` shown in 3 sample tints (black, pearl white, deep blue);
   - **a car-park shot:** the 4 luxury cars and 2 of the ART-005 cars in 2.5 × 5 m bays, about 45° down from 15 m, so we can check that the luxury cars stand out and the scale matches;
   - a QA summary image or text.

## Specs and budgets (mobile: up to 14 cars on screen)
| Item | Max triangles | Max materials | Notes |
|---|---|---|---|
| Each car | 1,800 | 4 (`CarPaint`, `CarGlass`, `CarChrome`, optional `Metal`) | 12-sided wheels with a simple spoked or multi-spoke rim face in `CarChrome`; wheels 19–21″ look (about 0.70–0.74 m diameter) |

- **Original designs only:** no real car makes, no logos, badges, emblems or brand-typical shapes such as signature grilles or famous silhouettes. No number plates with text; a blank plate panel is fine.
- **The look comes from proportions:**
  - wheels pushed out to the corners, shallow glass, flush surfaces;
  - a crisp shoulder line, slim lamp strips (in `CarGlass` or `CarChrome`);
  - a wide track: tyres flush with the body.
- **Roadster:** an open cockpit with 2 seats (seats in `CarGlass`, dark), a windscreen frame and roll hoops. Its interior must be closed, with no holes or see-through faces from above, because the camera looks down.
- **Clean mesh:**
  - applied scale, outward normals, no floating parts and no z-fighting;
  - closed shapes wherever they are visible;
  - run the `blender-asset-qa` checks, with 0 issues.
- **Process:** headless Blender, **one process at a time**, and make sure every process exits. Unity may be open and the machine has little free memory; Unity has been OOM-killed before.
- Write nothing in `Assets/`.

## Done when
- [ ] The 4 FBX files exist, with the root and child names as specified and only the listed materials.
- [ ] Triangles ≤ 1,800 and materials ≤ 4 per car, shown in a table in the Result.
- [ ] Dimensions are within ±5 % of the table above.
- [ ] Review renders exist, including the car-park shot. At game distance the luxury cars read clearly as premium next to the ART-005 cars, and no real brand shapes them.
- [ ] QA is clean, and every Blender process has exited.

## Integration plan (Claude, after review)
- **Import:** copy the FBX files to `Assets/Trainoro/Art/Models/Environment/` and give the `CarChrome` material a bright, low-roughness metal look.
- **Paints:** add luxury paints `CarBlack`, `CarPearl`, `CarGraphite` and `CarDeepGreen`. Luxury cars use only these; everyday cars keep red, blue and silver.
- **Where they appear:** parked cars (`SiteBuilder.Car`, `SurroundingsBuilder.Car`) and moving cars (`CarParkLife`) pick their model from a weighted pool. The luxury share is about 10 % + 40 % × club rating, plus 15 % at city and suburb sites. This is tuned in data, not hardcoded.
- **Checks:**
  - draw calls are measured in the editor before and after, with the change noted as *measured in the editor*;
  - EditMode tests for the pool weights;
  - a Play Mode screenshot of a car park on a copy of the user's save.

## Result (built by Claude, 2026-12-24; no Codex subscription at the time)
- **Script:** `ArtSource/Environment/scripts/build_luxury_cars.py` (reuses the ART-005 helpers in `build_environment.py`); launcher `run_blender_art021.py build review verify` (headless Blender 5.2.3, each stage waited for, timed out at 120 / 180 s).
- **Outputs:** `export/Car_LuxurySaloon.fbx`, `Car_LuxuryCoupe.fbx`, `Car_LuxurySUV.fbx`, `Car_Roadster.fbx`; `export/metrics_art021.json`; `blend/luxury_cars.blend`; reviews and `qa.json`, `fbx_roundtrip.json` in `review/art021/`.
- **Budgets:**

  | Model | Tris | Size vs target (X / Y / Z) |
  |---|---|---|
  | Car_LuxurySaloon | 1,248 | +3.4 / +2.1 / +0.1 % |
  | Car_LuxuryCoupe | 1,224 | +3.4 / +2.3 / +0.2 % |
  | Car_LuxurySUV | 1,316 | +3.3 / +2.2 / +1.5 % |
  | Car_Roadster | 1,368 | +3.5 / +2.5 / −1.7 % |

  Sizes are measured without the mirrors; the +3 % width is the wheel caps. Each car has 3 materials: `CarPaint`, `CarGlass` and `CarChrome` (no `Metal`).
- **Design:** long bonnet, low glasshouse with a chrome belt line and a full-width tail strip, a grille with 5 vertical chrome slats (so it never reads as a plate), slim lamp strips, 12-sided tyres with chrome 5-spoke rims, twin exhausts and a dark underbody and sills. The SUV has chrome roof rails. The roadster is open: raked windscreen in a chrome frame, two dark seats in a dark tub, two roll hoops, closed when seen from above. No brands, badges, plates or text.
- **QA:** `qa_check` (game profile) passes on all 4. Warnings only: hidden back-to-back faces where trim boxes sit inside one another, which costs a few tris. The FBX read-back matches names, materials and tri counts.

## Review (Claude, 2026-12-24)
- **Renders checked:** front, side and 3/4 views in black, pearl and blue, plus `car_park.png` (4 luxury cars next to the ART-005 hatchback and saloon, 45° from 15 m). The luxury cars read as longer, lower and with more chrome. The first grille read as a number plate, so slats were added. The body sides were first triangulated across the tapered ends (slanted panels): each side is now a flat middle panel plus two end panels. On the coupé and roadster the wheel arches first rose above the bonnet line, so the outline crossed itself (z-fighting): the bonnet was raised and the arches lowered.
- **Integrated:** see the integration notes under DR-072. The FBX files are in `Assets/Trainoro/Art/Models/Environment/`. EditMode 497/497 (batch mode).
- **Scene:** Trainoro → Build Surroundings rebuilt, TrainingHall saved. Car-park renderers went from 4 to 16 active (*measured in the editor*, renderer count; all on the same shader, so SRP-batched). There are 4 luxury templates for moving cars.
- **Play Mode** (copy of the user's save, restored and byte-compared): rating 0.40 at home → share 0.26 → 3 luxury cars parked, 0 console errors. Screenshots: `Captures/art021_park_wide.png` and `art021_park_close.png`.
- **Not done:** the site scenes (their street cars) are not rebuilt; no phone check.
