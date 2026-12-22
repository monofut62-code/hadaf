# Runs one editor method headless: bash tools/dev/unity.sh Hadaf.EditorTools.StreetBuild.Build [log name]
cd "$(dirname "$0")/../.." || exit 1
V=$(sed -n 's/m_EditorVersion: //p' game/ProjectSettings/ProjectVersion.txt | tr -d '\r')
mkdir -p captures/tmp; L="captures/tmp/${2:-unity}.log"
"/c/Program Files/Unity/Hub/Editor/$V/Editor/Unity.exe" -batchmode -quit -projectPath "$(cygpath -w "$PWD/game")" -executeMethod "$1" -logFile "$(cygpath -w "$PWD/$L")"
code=$?
grep -E "error CS|HADAF_STREET|HADAF_BUILD|Exception:" "$L" | sort -u | head -40
echo "exit $code"; exit $code
