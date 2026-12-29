#!/bin/bash
# previews.sh [--final] SCRIPT... : three at a time
cd "$(dirname "$0")"; F=; [ "$1" = --final ] && { F=--final; shift; }
printf '%s\n' "$@" | xargs -P 3 -I{} sh -c "./run.sh {} $F 2>&1 | grep -v HIPEW | sed 's/^/{}: /'"
python3 scripts/compose.py $F
