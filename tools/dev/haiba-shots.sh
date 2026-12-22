# Plays a short street match on screen and saves pictures and a report: bash tools/dev/haiba-shots.sh OUTDIR [seconds] [extra flags]
cd "$(dirname "$0")/../.." || exit 1
O="captures/tmp/$1"; mkdir -p "$O"; S="${2:-40}"; shift; shift
W="$(cygpath -w "$PWD/$O")"
timeout 150 game/Builds/Haiba/Haiba.exe -shots "$W" -seconds "$S" -screen-width 1920 -screen-height 1080 -logFile "$W\\player.log" "$@"
echo "exit $?"; cat "$O/report.txt"; grep -E "Exception|Error|error|HADAF_STREET" "$O/player.log" | sort | uniq -c | head; ls "$O"
