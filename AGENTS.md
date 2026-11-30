# Trainoro TTC: rules for Codex

Realistic 3D table tennis club management sim (Unity 6, URP, C#, Android first, landscape, offline). Two agents share this repo:

- **Codex (you): assets and graphics.** Blender / MPFB characters, props, textures, atlases, review renders, and the Blender scripts that make them.
- **Claude: code and lead.** It writes your tasks, reviews your output, imports it into Unity and does all C#, scenes, prefabs and docs.

Work only on tasks written in `Documentation/Handoffs/`. The handoff file is the contract: deliver exactly its outputs, at its paths.

## Before you start
1. Read `Documentation/ProjectStatus.md` (where the project is) and the handoff file you were given.
2. Set the handoff's `Status:` line to `In progress (Codex)`.

## Where you may write
- `ArtSource/**`: Blender sources, your scripts, exports, review renders.
- The **Result** section and the `Status:` line of your handoff file.

**Never edit:** `Assets/`, `ProjectSettings/`, `Packages/`, `CLAUDE.md`, `AGENTS.md`, any other doc, or any `.cs` file. Unity is often open on this folder (sometimes in Play Mode). Anything written into `Assets/` gets imported immediately and can break the user's session. Claude copies your reviewed exports into `Assets/`.

## Tools and paths
- Blender 5.2.3: `/media/hsn548/F2BAA4BCBAA47F2B/AI_Tools/Blender/blender-5.2.3-linux-x64/blender`
  - It uses its `portable/` config, where the **MPFB** extension is installed. Run headless as `blender -b [file.blend] --python-exit-code 1 -P script.py -- args`.
  - **Do not use `--factory-startup`**: it disables MPFB. If MPFB isn't loaded, enable it with `addon_utils.enable("bl_ext.user_default.mpfb", default_set=True)`.
  - MPFB Python API: `from bl_ext.user_default.mpfb.services.humanservice import HumanService` (also `targetservice.TargetService`, `assetservice.AssetService`).
- MakeHuman CC0 assets (skins, clothes, hair, eyes, eyebrows): `/media/hsn548/F2BAA4BCBAA47F2B/AI_Tools/makehuman_system_assets_cc0`
- Helper scripts you may run (read-only, don't edit): `/home/hsn548/.claude/plugins/cache/blender-agent-skills/blender-agent-skills/1.1.0/skills/`
  - `blender-core/scripts/run_in_blender.py`: runs a script headless and prints its JSON. Set `BLENDER_EXE` to the Blender path above. **Pass `--user-prefs` whenever the script needs MPFB.** Without it the runner adds `--factory-startup`, which turns MPFB off. QA/render/export of an already-built .blend works either way.
  - `blender-asset-qa/scripts/qa_check.py --profile game --objects <names>`: required QA gate.
  - `blender-asset-qa/scripts/review_shots.py`: multi-angle review renders.
  - `blender-export-pipelines/scripts/export_asset.py --preset unity_skeletal --objects <rig> --out <file.fbx> --no-anim`: Unity FBX export.

## Rules
- 1 Blender unit = 1 metre. Real-world sizes. Feet / object bottoms at Z = 0.
- **Mobile budgets** (Android first): character ≤ 10k triangles, 1 material, 1 atlas ≤ 1024², ≤ 4 bone weights per vertex. Props as stated in the handoff.
- Prefer the Blender data API (`bpy.data`, `bmesh`, numpy `foreach_get/set`) over operators. Headless mode has no 3D View.
- Make it **reproducible**: one script with a spec (JSON or CLI arguments) builds each asset from scratch. Don't do hand edits that can't be re-run.
- **Licences:** only the CC0 MakeHuman assets above, or things you model yourself. No downloads, no paid assets, and no AI generators or services that cost credits unless the user explicitly approves. List every source asset you used in the Result section (for `Documentation/AssetInventory.md`).
- **Be honest:** report only checks that actually ran, with their real output. If something failed or was skipped, say so. Give numbers (triangles, materials, texture size, dimensions, file sizes), not adjectives.
- **Git:** don't commit, push, branch or stash. Leave your files as uncommitted changes. The user decides when to commit.
- Don't delete or overwrite files you didn't create, except where the handoff says so.

## When you finish
1. Fill in the handoff's **Result** section:
   - files written
   - numbers table
   - QA output (summary plus any remaining warnings with the reason)
   - assets used
   - open issues / what you couldn't do
2. Set `Status:` to `Done (Codex), awaiting Claude review`.
