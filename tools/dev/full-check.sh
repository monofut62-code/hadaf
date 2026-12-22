# Every suite, one after the other (30 to 40 minutes): bash tools/dev/full-check.sh [parts, default: settings saves credits]
# The first part builds the player; the others use that build. Do not edit C# while it runs.
cd "$(dirname "$0")/../.." || exit 1
skip=""; bad=0
run() { echo "== $*"; powershell -ExecutionPolicy Bypass -File tools/ci/"$@" 2>&1 | grep -v "^PASS " | cut -c1-250 | tail -16; local c=${PIPESTATUS[0]}; echo "exit $c"; [ "$c" -eq 0 ] || bad=1; }
[ $# -gt 0 ] || set -- settings saves credits
for p in "$@"; do run run-shell.ps1 -Part "$p" $skip; skip="-SkipBuild"; done
run run-shell.ps1 -SkipBuild -Width 1280 -Height 800
run run-shell.ps1 -SkipBuild -Width 1920 -Height 1080
run run-match.ps1 -SkipBuild; run run-match-characters.ps1 -SkipBuild; run run-ui-shots.ps1; run run-tests.ps1
[ $bad -eq 0 ] && echo "ALL PASS" || echo "SOMETHING FAILED"; exit $bad
