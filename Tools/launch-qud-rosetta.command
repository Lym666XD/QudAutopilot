#!/bin/zsh
set -euo pipefail

APP="/Users/lym666/Library/Application Support/Steam/steamapps/common/Caves of Qud/CoQ.app"
EXE="$APP/Contents/MacOS/CoQ"
LOG="/Users/lym666/Library/Logs/Freehold Games/CavesOfQud/Player.log"

if [[ ! -x "$EXE" ]]; then
  echo "Caves of Qud executable not found:"
  echo "$EXE"
  read -r "?Press Enter to close."
  exit 1
fi

echo "Launching Caves of Qud through Rosetta/x86_64..."
echo "$EXE"
echo
echo "After the title screen loads, check this log for Qud Autopilot:"
echo "$LOG"
echo

cd "$APP/Contents/MacOS"
exec /usr/bin/arch -x86_64 "$EXE" "$@"
