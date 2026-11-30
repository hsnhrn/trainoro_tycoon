# Table Tennis Club Tycoon (Trainoro TTC)

Realistic 3D table tennis club management sim. Unity 6 (6000.3.29f1) · URP 17.3 · C# · Android first, iOS later · landscape · offline single-player.

## How to work here
- Use the **`game-development-director`** skill (global, `~/.claude/skills/`) for all development work.
- **Start every session by reading `Documentation/ProjectStatus.md`.** Update it at the end of every task.
- Game-specific design/tech/economy facts live in `Documentation/`. Don't duplicate them here.

## Team (Claude + Codex)
- **Codex makes assets/graphics** (Blender, MPFB, textures, renders) under `ArtSource/` only, following `AGENTS.md`. **Claude does all code**, leads, reviews Codex's output and integrates it into `Assets/`.
- Tasks for Codex are handoff files in `Documentation/Handoffs/` (process + template in its README). Whenever a Codex task is ready, give the user a paste-ready Codex prompt. When the user says Codex is done: review (re-run QA, look at renders), write the Review section, then integrate.

## Paths
- Unity project (this folder): `/media/hsn548/c1672abb-e148-4b5c-9e64-f24aa94a8aa6/hsn/UnityProjects/TrainoroUnity`
- Game code/assets: `Assets/Trainoro/` · Art sources (future): `ArtSource/`
- Blender 5.2.3: `/media/hsn548/F2BAA4BCBAA47F2B/AI_Tools/Blender/blender-5.2.3-linux-x64/blender`
- MakeHuman CC0 assets: `/media/hsn548/F2BAA4BCBAA47F2B/AI_Tools/makehuman_system_assets_cc0`

## MCP servers
- Unity MCP (HTTP 127.0.0.1:8080): Unity → Window → MCP for Unity → Start Server.
- Blender MCP (localhost:9876): start Blender → 3D Viewport sidebar → MCP for Blender → Connect.
- MPFB MCP (127.0.0.1:9877): in Blender, enable MPFB Bridge add-on and start its command server (add-on preferences).

## Rules
- 1 Unity unit = 1 m. Table: 2.74 × 1.525 m, top at 0.76 m, net 0.1525 m.
- Gameplay first; placeholders until a mechanic is proven. Deferred features (first-person mode, leagues, sponsors, iOS…) only on explicit request.
- Mobile is the target: label performance numbers *measured* or *estimated*.
- Never claim tests/visual checks/device tests happened unless they did.
- **Git:** repo initialised by the user (`.gitignore` in root). Commit or push only when the user asks.
- Never publish, buy services/assets, or spend generation credits without approval.
