"""Exports table tennis technique from the user's own Trainoro app as solved 3D frames (25 fps).

Reads (never writes) the app's pose data and its forward kinematics, runs them with plain Dart in a
temporary folder, and writes ../technique/trainoro_strokes.json: joints, racket and free palm per frame,
in metres for a 1.75 m figure, X = the player's left, Y = up, Z = towards the table, feet centred on 0.

    python3 export_trainoro_poses.py [path to the app]
"""
import re, subprocess, sys, tempfile
from pathlib import Path

APP = Path(sys.argv[1] if len(sys.argv) > 1 else Path(__file__).resolve().parents[6] / "2026/ai_projs/28-5-26/trainoro")
OUT = Path(__file__).resolve().parents[1] / "technique/trainoro_strokes.json"
DART = Path.home() / "flutter/flutter/bin/dart"

MAIN = r"""
import 'dart:convert';
import 'dart:io';
import 'exercise_pose.dart';
import 'frame_analysis.dart';
import 'stroke_pose_data.dart';
import 'game_stroke_pose_data.dart';
import 'serve_pose_data.dart';

const fps = 25;
List<double> v(V3 p, [double s = 1.75]) => [for (final d in [p.x * s, p.y * s, p.z * s]) double.parse(d.toStringAsFixed(5))];

Map<String, Object> clip(double seconds, double contact, List<(double, RigPose, PoseEase)> keys, {double? release}) {
  final c = PoseClip(seconds: seconds, keys: [for (final k in keys) PoseKey(k.$1 / seconds, k.$2, ease: k.$3)]);
  final frames = <Object>[];
  for (int i = 0; i <= (seconds * fps).round(); i++) {
    final f = c.sample(i / fps / seconds);
    final l = f.grip(left: true), r = f.grip(left: false);
    frames.add({
      'hips': [v(f.at(PoseIdx.leftHip)), v(f.at(PoseIdx.rightHip))],
      'shoulders': [v(f.at(PoseIdx.leftShoulder)), v(f.at(PoseIdx.rightShoulder))],
      'elbows': [v(f.at(PoseIdx.leftElbow)), v(f.at(PoseIdx.rightElbow))],
      'wrists': [v(f.at(PoseIdx.leftWrist)), v(f.at(PoseIdx.rightWrist))],
      'knees': [v(f.at(PoseIdx.leftKnee)), v(f.at(PoseIdx.rightKnee))],
      'ankles': [v(f.at(PoseIdx.leftAnkle)), v(f.at(PoseIdx.rightAnkle))],
      'toes': [v(f.at(poseLeftToe)), v(f.at(poseRightToe))],
      'head': v(f.head), 'nose': v(f.at(PoseIdx.nose)),
      'axis': [v(l.axis, 1), v(r.axis, 1)], 'palm': [v(l.palm, 1), v(r.palm, 1)], 'elbowAxis': [v(l.elbow, 1), v(r.elbow, 1)],
      'bat': v(f.racketCentre(left: false)), 'ballPalm': v(f.palmPoint(left: true)),
    });
  }
  return {'seconds': seconds, 'contact': contact, if (release != null) 'release': release, 'frames': frames};
}

void main(List<String> args) {
  const io = PoseEase.inOut, lin = PoseEase.linear, into = PoseEase.in_, out = PoseEase.out;
  final all = {...strokePoseData, ...gameStrokePoseData};
  final ready = strokePoseData['ready']![0];
  final result = <String, Object>{'ready': clip(0.04, 0, [(0, ready, lin), (0.04, ready, lin)])};
  for (final kind in all.keys) {
    if (kind == 'ready' || kind == 'feed') continue;
    final p = all[kind]!;
    const c = 0.84; // the clip's contact; the app's own timing around it (drill_scene.dart)
    result[kind] = clip(1.6, c, [
      (0, ready, lin), (c - 0.60, ready, lin), (c - 0.24, p[0], io), (c - 0.05, p[1], into), (c, p[2], lin),
      (c + 0.05, p[3], lin), (c + 0.26, p[4], out), (c + 0.60, ready, io), (1.6, ready, lin),
    ]);
  }
  for (final id in servePoseData.keys) {
    final p = servePoseData[id]!, f = serveFlowData[id]!;
    RigPose on(RigPose q) => q.pinned(PosePin.leftFoot);
    const c = 1.40;
    result[id] = clip(2.2, c, release: c - 0.68, [
      (0, on(p[0]), lin), (c - 1.05, on(p[0]), lin), (c - 0.62, on(p[1]), io), (c - 0.28, on(p[2]), io),
      (c - 0.13, on(f[0]), into), (c - 0.045, on(p[3]), lin), (c, on(p[4]), lin), (c + 0.045, on(p[5]), lin),
      (c + 0.13, on(f[1]), lin), (c + 0.28, on(p[6]), out), (c + 0.54, on(f[2]), io), (c + 0.80, on(f[3]), io),
    ]);
  }
  File(args[0]).writeAsStringSync(jsonEncode(result));
}
"""

def main():
    models = APP / "lib/models"
    OUT.parent.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory() as tmp:
        tmp = Path(tmp)
        for name in ("exercise_pose", "stroke_pose_data", "game_stroke_pose_data", "serve_pose_data"):
            (tmp / f"{name}.dart").write_text((models / f"{name}.dart").read_text())
        source = (models / "frame_analysis.dart").read_text()
        idx = re.search(r"(abstract final |abstract )?class PoseIdx \{.*?\n\}", source, re.S).group(0)
        (tmp / "frame_analysis.dart").write_text(idx)
        (tmp / "main.dart").write_text(MAIN)
        subprocess.run([str(DART), str(tmp / "main.dart"), str(OUT)], check=True)
    print(OUT, OUT.stat().st_size)

main()
