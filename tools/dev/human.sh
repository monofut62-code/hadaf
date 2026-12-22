# How an ordinary person fares at each level: bash tools/dev/human.sh
cd "$(dirname "$0")/../.." || exit 1
"$USERPROFILE/Tools/dotnet/dotnet.exe" test sim/Hadaf.Simulation.Tests -c Release --filter "FullyQualifiedName~StreetHumanTests" --logger "console;verbosity=detailed" 2>&1 | grep -E "error|level|Réussi |Échoué |Expected|But was" | sort -u
