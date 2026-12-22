# Targeted .NET tests: bash tools/dev/test-some.sh "FullyQualifiedName~SaveTests" [lines of output]
cd "$(dirname "$0")/../.." || exit 1
"$USERPROFILE/Tools/dotnet/dotnet.exe" test sim/Hadaf.Simulation.Tests --filter "$1" 2>&1 | tail -"${2:-40}"
exit "${PIPESTATUS[0]}"
