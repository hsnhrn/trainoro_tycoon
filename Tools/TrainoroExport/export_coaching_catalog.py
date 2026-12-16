"""TECH-001: exports the coaching knowledge of the user's own Trainoro app as JSON for the game.

Reads (never writes) the app's drill, serve, receive and skill-check catalogs, runs them with plain Dart in a
temporary folder, and reads the metric cue texts of frame_metrics_engine.dart (it needs dart:ui, so it is parsed,
not run). Writes Assets/Trainoro/Resources/Technique/coaching_catalog.json.

    python3 export_coaching_catalog.py [path to the app]
"""
import json, re, shutil, subprocess, sys, tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
APP = Path(sys.argv[1]) if len(sys.argv) > 1 else ROOT.parents[1] / "2026/ai_projs/28-5-26/trainoro"
OUT = ROOT / "Assets/Trainoro/Resources/Technique/coaching_catalog.json"
DART = Path.home() / "flutter/flutter/bin/dart"
MODELS = ["drill_catalog.dart", "drill_definition.dart", "serve_catalog.dart", "serve_definition.dart",
          "serve_cues.dart", "receive_catalog.dart", "receive_definition.dart", "exercise_definition.dart",
          "kill_time_skill_check.dart", "kill_time_skill_check_catalog.dart"]

MAIN = r"""
import 'dart:convert';
import 'dart:io';
import 'drill_catalog.dart';
import 'drill_definition.dart';
import 'serve_catalog.dart';
import 'serve_cues.dart';
import 'receive_catalog.dart';
import 'kill_time_skill_check_catalog.dart';

void main(List<String> args) {
  final drills = [
    for (final d in DrillCatalog.all)
      {
        'id': d.id, 'name': d.name, 'description': d.description, 'difficulty': d.difficulty.name,
        'minutes': d.durationMinutes, 'focus': [for (final f in d.focusAreas) f.name], 'type': d.drillType.name,
        'setup': d.setup.name, 'instructions': d.instructions, 'mistakes': d.commonMistakes,
        'strokes': [
          for (final s in d.strokeSequence)
            {'by': s.by.name, 'kind': s.kind.name, 'toX': s.toX, 'toY': s.toY, 'fromX': s.fromX ?? -1, 'altX': s.altX}
        ],
      }
  ];
  final serves = [
    for (final s in ServeCatalog.all)
      {
        'id': s.id, 'name': s.name, 'description': s.description, 'family': s.family.name,
        'difficulty': s.difficulty.name, 'spins': [for (final x in s.spins) x.name], 'instructions': s.instructions,
        'reading': s.reading, 'returning': s.returning, 'mistakes': s.commonMistakes, 'cues': serveCues[s.id] ?? [],
      }
  ];
  final receives = [
    for (final r in ReceiveCatalog.all)
      {
        'id': r.id, 'name': r.name, 'description': r.description, 'family': r.family.name,
        'difficulty': r.difficulty.name, 'incoming': [for (final x in r.incoming) x.name],
        'outgoing': [for (final x in r.outgoing) x.name], 'answers': r.answers, 'answerWhen': r.answerWhen,
        'answerHow': r.answerHow, 'instructions': r.instructions, 'cues': r.cues, 'whenToUse': r.whenToUse,
        'mistakes': r.commonMistakes,
      }
  ];
  final questions = [
    for (final q in KillTimeSkillCheckCatalog.all)
      {
        'id': q.id, 'stimulus': q.stimulus.name,
        'options': [
          for (final o in q.options)
            {'id': o.id, 'technique': o.technique.name, 'outcome': o.outcome.name, 'explanation': o.explanation}
        ],
      }
  ];
  stdout.write(jsonEncode({'drills': drills, 'serves': serves, 'receives': receives, 'skillChecks': questions}));
}
"""


def dart_string_map(source: str, name: str) -> list:
    """The entries of `static const Map<String, String> name = {...};` as [{key, text}]."""
    body = re.search(name + r"\s*=\s*\{(.*?)\n\s*\};", source, re.S).group(1)
    out = []
    for m in re.finditer(r"'(\w+)'\s*:\s*((?:'(?:[^'\\]|\\.)*'\s*)+),", body):
        text = "".join(re.findall(r"'((?:[^'\\]|\\.)*)'", m.group(2))).replace("\\'", "'")
        out.append({"key": m.group(1), "text": text})
    return out


def main():
    models = APP / "lib/models"
    with tempfile.TemporaryDirectory() as tmp:
        tmp = Path(tmp)
        for f in MODELS: shutil.copy(models / f, tmp / f)
        (tmp / "main.dart").write_text(MAIN)
        data = json.loads(subprocess.run([str(DART), "run", str(tmp / "main.dart")], cwd=tmp, check=True,
                                         capture_output=True, text=True).stdout)
    engine = (APP / "lib/services/frame_metrics_engine.dart").read_text()
    data["cues"] = dart_string_map(engine, "cueTextEn")
    data["metricLabels"] = dart_string_map(engine, "metricLabelEn")
    # TECH-005: the skill checks' stimulus and technique names, as the app shows them in English.
    arb = json.loads((APP / "lib/l10n/app_en.arb").read_text())
    data["skillCheckLabels"] = []
    for prefix in ("killTimeSkillCheckStimulus", "killTimeSkillCheckTechnique"):
        for key, text in arb.items():
            if key.startswith(prefix) and not key.startswith("@"):
                name = key[len(prefix):]
                data["skillCheckLabels"].append({"key": name[0].lower() + name[1:], "text": text.rstrip("!").strip()})
    data["source"] = "Trainoro app (user's own), exported by Tools/TrainoroExport/export_coaching_catalog.py"
    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_text(json.dumps(data, ensure_ascii=False, indent=1))
    print(f"{OUT}: {len(data['drills'])} drills, {len(data['serves'])} serves, {len(data['receives'])} receives, "
          f"{len(data['skillChecks'])} skill checks, {len(data['cues'])} cues, {len(data['metricLabels'])} labels, {len(data['skillCheckLabels'])} skill-check labels")


if __name__ == "__main__":
    main()
