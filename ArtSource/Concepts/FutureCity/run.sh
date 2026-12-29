#!/bin/bash
# run.sh SCRIPT [--final]
cd "$(dirname "$0")"; /media/hsn548/F2BAA4BCBAA47F2B/AI_Tools/Blender/blender-5.2.3-linux-x64/blender -b -noaudio --python-exit-code 1 -P scripts/$1.py -- $2 2>&1 | grep -E "Error|File \"|Saved|Trace|^[A-Z][A-Za-z]*(Iteration|Exception):?" | tail -12
